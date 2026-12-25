using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Zakończenia. Sceny są skryptami (IEnumerator zwraca sekundy do odczekania), a epilog to osobny, krótki poziom:
/// gracz stoi przy tablicy i łapie następcę z ostatniej ławki.
public partial class Finale : Node3D, IModule
{
    // Do strojenia epilogu
    const float WriteTime = 36f;                 // sekundy pisania na całą tablicę
    const float TurnTime = 0.32f, Eye = 1.66f, StandZ = -3.8f;
    const float SeeVape = 1.2f, SeeSmoke = 0.6f;  // pewność na sekundę, gdy patrzysz na urządzenie albo dym
    const float VapeAngle = 9f, SmokeAngle = 16f;

    static readonly string[] Ord = { "Zastępstwo", "Rzuciłem", "Wrzesień" };

    public Camera3D Cam = null!;
    internal Game G_ = null!;

    IEnumerator<float>? _script;
    float _wait;
    bool _skip;
    EndingKind _kind;
    float _time;

    // kamera scen: skąd i dokąd, wygładzana
    Vector3 _at = Layout.PlayerEye, _atGoal = Layout.PlayerEye, _look = Layout.BoardCenter, _lookGoal = Layout.BoardCenter;
    float _fov = 56f, _fovGoal = 56f, _camRate = 2.2f;
    float _fadeGoal, _fadeRate = 1.6f, _bigGoal, _barsGoal, _musicGoal;

    // epilog
    enum Kid { Write, Inhale, Hold, Exhale, Innocent }
    Kid _kid;
    float _kidT, _kidFor, _react, _cloud, _sure, _turn, _aimX, _aimY, _board, _writeX, _smokeLeft, _missed;
    bool _spotted;
    int _turns;
    HandModel _hand = null!;
    Node3D _arm = null!;                         // od łokcia do barku, żeby rękaw nie kończył się w powietrzu
    static readonly Vector3 ChalkEnd = new(-0.034f, -0.050f, -0.125f);
    Vector3 _handAt;

    // wybór A/D
    int _picked;
    float _choiceLeft;

    public bool Running => _script != null;

    public void Build()
    {
        Cam = new Camera3D { Name = "KameraFinalu", Near = 0.03f, Far = 90f, Fov = 56f };
        AddChild(Cam);
        _hand = new HandModel(this, 1f, Palette.Skin[0], new Color("3d4f6b"), Palette.Paper, "DlonZKreda");
        MeshKit.Cyl(_hand.Root, 0.0085f, 0.0085f, 0.085f, Palette.Chalk, ChalkEnd + new Vector3(0f, 0f, 0.0425f), new Vector3(90f, 0f, 0f), 12);
        _hand.Snap(0.55f, 0.66f, 0.85f, 0.7f, 0f);
        _arm = MeshKit.Pivot(this, Vector3.Zero, "Ramie");
        MeshKit.Cyl(_arm, 0.048f, 0.062f, 1f, new Color("3d4f6b"), new Vector3(0f, 0f, -0.5f), new Vector3(90f, 0f, 0f), 20);
        ShowHand(false);
    }

    /// Każdy reset gry przerywa scenę. Własne resety robi wewnątrz skryptu przez Reset().
    public void ResetForLevel(LevelConfig cfg)
    {
        if (_ownReset) return;
        _script = null;
        ShowHand(false);
        G.F.Reset();
        _fadeGoal = _bigGoal = _barsGoal = _musicGoal = 0f;
        Bus.RaiseFinaleChoice(null, 0f);
    }

    bool _ownReset;

    void Reset(LevelConfig cfg)
    {
        _ownReset = true;
        G_.ResetFor(cfg);
        _ownReset = false;
    }

    // ================= start i pętla =================

    public void Play(EndingKind kind)
    {
        _kind = kind;
        _skip = false;
        _wait = 0f;
        G.F.Reset();
        G.F.Fade = _fadeGoal = 1f;
        G.F.Bars = _barsGoal = 1f;
        _bigGoal = _musicGoal = 0f;
        ShowHand(false);
        _script = kind switch
        {
            EndingKind.Rzucilem => Quit(),
            EndingKind.Wrzesien => September(),
            _ => Substitute(),
        };
        G_.SetPhase(GamePhase.Ending);
        Cam.Current = true;
    }

    /// Sam epilog od początku (z pauzy).
    public void RestartEpilogue()
    {
        _kind = EndingKind.Zastepstwo;
        _wait = 0f;
        G.F.Reset();
        _bigGoal = _musicGoal = 0f;
        G.F.Fade = 1f;
        _script = Teaching();
        G_.SetPhase(GamePhase.Ending);
        Cam.Current = true;
    }

    /// Spacja, Enter albo klik: następna kwestia. Nie działa w trakcie grania.
    public void Skip()
    {
        if (G.S.Phase == GamePhase.Ending && _time - _lastSkip > 0.25f) { _skip = true; _lastSkip = _time; }
    }

    public void Tick(float dt)
    {
        if (_script == null || !Phases.Away(G.S.Phase) || G.S.Phase == GamePhase.Shop) return;
        _time += dt;
        if (G.S.Phase == GamePhase.Epilogue) TickTeaching(dt); else Leak(dt);
        TickChoice(dt);

        _wait -= dt;
        if (_skip && _choiceLeft <= 0f) { _wait = 0f; _skipSeen = true; }
        _skip = false;
        if (_wait <= 0f)
        {
            var script = _script;
            if (script.MoveNext()) _wait = script.Current;
            else if (_script == script) { _script = null; return; }
            if (_script == null) return;
        }

        var f = G.F;
        f.Fade = Mathf.MoveToward(f.Fade, _fadeGoal, _fadeRate * dt);
        f.Bars = Mathf.MoveToward(f.Bars, _barsGoal, 2.5f * dt);
        f.BigA = Mathf.MoveToward(f.BigA, _bigGoal, 2.4f * dt);
        f.Music = Mathf.MoveToward(f.Music, _musicGoal, 0.6f * dt);
        if (G.S.Phase == GamePhase.Ending) PoseCamera(dt);
        G.S.CameraPos = Cam.GlobalPosition;
        G.S.CameraForward = -Cam.GlobalBasis.Z;
    }

    void PoseCamera(float dt)
    {
        _at = MeshKit.Damp(_at, _atGoal, _camRate, dt);
        _look = MeshKit.Damp(_look, _lookGoal, _camRate * 1.4f, dt);
        _fov = MeshKit.Damp(_fov, _fovGoal, _camRate, dt);
        var sway = new Vector3(0.010f * Mathf.Sin(_time * 0.61f), 0.007f * Mathf.Sin(_time * 0.87f + 1f), 0f);
        Cam.Fov = _fov;
        Cam.LookAtFromPosition(_at + sway, _look + sway * 0.4f, Vector3.Up);
    }

    void Shot(Vector3 at, Vector3 look, float fov, bool cut = false, float rate = 2.2f)
    {
        _atGoal = at; _lookGoal = look; _fovGoal = fov; _camRate = rate;
        if (cut) { _at = at; _look = look; _fov = fov; }
    }

    void Fade(float to, float seconds)
    {
        _fadeGoal = to;
        _fadeRate = 1f / Mathf.Max(0.05f, seconds);
    }

    void Big(string big, string small)
    {
        G.F.Big = big;
        G.F.Small = small;
        _bigGoal = 1f;
    }

    static float Read(string s) => 1.5f + s.Length * 0.055f;

    /// Kwestia prowadzącego: napis, mamrotanie i ruch ust.
    static float Prof(string what)
    {
        Bus.RaiseFinaleSaid("prof. Komisja", what);
        Bus.RaiseTeacherSaid(what);
        return Read(what);
    }

    static float Kid_(string what)
    {
        Bus.RaiseFinaleSaid("Ostatnia ławka", what);
        Bus.RaiseStudentSaid(what);
        return Read(what);
    }

    static float You(string what)
    {
        Bus.RaiseFinaleSaid("Ty", what);
        return Read(what);
    }

    float Krysia(string what)
    {
        Bus.RaiseFinaleSaid("pani Krysia", what);
        float t = Read(what);
        G_.Shop.StageSay(what, t);
        return t;
    }

    void Grant()
    {
        SaveData.Endings |= 1 << (int)_kind;
        SaveData.Save();
    }

    static int Count()
    {
        int n = 0;
        for (int i = 0; i < 3; i++) if ((SaveData.Endings >> i & 1) != 0) n++;
        return n;
    }

    void EndCard(string note)
    {
        Grant();
        Big(Ord[(int)_kind], $"{note}\nZakończenia: {Count()} z 3");
        G.F.Hint = "Spacja: menu";
    }

    // ================= 1. zastępstwo =================

    IEnumerator<float> Substitute()
    {
        const string hint = "Spacja: dalej, Esc: menu";
        Reset(Levels.All[4]);
        G_.Students.StageCast(false, false, false);
        G_.Teacher.StageLook = Layout.PlayerEye;
        G_.Teacher.Stage(TeacherStage.Linger);
        Vector3 seat = Layout.PlayerEye + new Vector3(0.05f, 0.02f, 0.08f), head = new(Layout.AisleX - 0.12f, 1.62f, 2.72f);
        Shot(seat, new Vector3(3.9f, 1.2f, -4f), 50f, true);
        yield return 0.4f;
        G.F.Hint = hint;
        G_.Room.SetDoor(true);
        Fade(0f, 1.2f);
        yield return 1.7f;
        G_.Room.SetDoor(false);
        yield return 1.2f;
        Shot(seat, head, 44f, false, 3.2f);
        yield return Prof("Pan zostanie.") + 0.4f;
        yield return Prof("Czterdzieści lat w tym zawodzie.");
        G_.Teacher.Stage(TeacherStage.Vape);
        Shot(seat + new Vector3(-0.08f, 0f, 0.1f), head + new Vector3(0f, 0.02f, 0f), 38f, false, 1.4f);
        yield return 4.6f;
        yield return Prof("Myśli pan, że ja tego nie znam?");
        yield return Prof("Ma pan najlepszy słuch na tym wydziale. I najgorsze płuca.");
        yield return Prof("Potrzebujemy kogoś na zastępstwo. Od jutra.") + 0.8f;
        Fade(1f, 1.1f);
        yield return 1.3f;
        Big("Pięć lat później", "Ta sama sala. Inna strona tablicy.");
        yield return 3.2f;
        _bigGoal = 0f;
        yield return 0.5f;
        var next = Teaching();
        while (next.MoveNext()) yield return next.Current;
    }

    // ================= epilog: gracz prowadzi zajęcia =================

    IEnumerator<float> Teaching()
    {
        Reset(Levels.Epilogue);
        var s = G.S;
        G_.Teacher.Stage(TeacherStage.Off);
        G_.Students.StageCast(true, false, true);
        _kid = Kid.Write; _kidT = 0f; _kidFor = G.Rand(3.5f, 5f);
        _smokeLeft = _react = _cloud = _sure = _turn = _aimX = _aimY = _board = _missed = 0f;
        _spotted = false;
        _turns = 0;
        _writeX = Layout.BoardCenter.X - 1.6f;
        _handAt = Vector3.Zero;
        s.BoardProgress = 0f;
        G.F.Hint = "";
        _barsGoal = 0f;
        ShowHand(true);
        PoseTeaching(0f);
        G_.SetPhase(GamePhase.Epilogue);
        Cam.Current = true;
        Fade(0f, 1f);
        yield return 0.1f;
        while (!_spotted && s.TimeLeft > 0f) yield return 0f;

        G.F.RookIn = G.F.RookOut = 0f;
        bool caught = _spotted;
        _barsGoal = 1f;
        G.F.Hint = "Spacja: dalej, Esc: menu";
        ShowHand(false);
        _at = Cam.GlobalPosition;
        _look = G_.Students.RookieHead;
        _fov = Cam.Fov;
        G_.SetPhase(GamePhase.Ending);
        Cam.Current = true;
        Vector3 desk = new(-1.35f, 1.55f, 2.75f);

        if (!caught)
        {
            Bus.RaiseFinaleCue("dzwonek");
            G_.Students.Rookie = RookieAct.Innocent;
            Shot(new Vector3(-0.6f, 1.6f, -1.6f), G_.Students.RookieHead, 34f, false, 1.6f);
            yield return 1.6f;
            yield return You("Na dziś to wszystko.");
            G_.Students.Rookie = RookieAct.Relief;
            yield return Kid_("Do widzenia, panie doktorze.");
            _smokeLeft = 0.5f;                                 // resztka ucieka z niego razem ze słowami
            yield return 1.4f;
            yield return You("...Dobry jest. Lepszy ode mnie.") + 0.4f;
        }
        else
        {
            Bus.RaiseFinaleCue("wpadka");
            G_.Students.Rookie = RookieAct.Caught;
            Shot(desk, G_.Students.RookieHead, 46f, false, 1.9f);
            yield return 1.9f;
            yield return Kid_("Panie doktorze, ja tylko...") * 0.8f;
            _picked = 0;
            G.F.Hint = "";
            _choiceLeft = 15f;
            Bus.RaiseFinaleChoice(new Question("Co robisz?", "Uwaga do dzienniczka", "Nic nie widziałem", 0), _choiceLeft);
            while (_choiceLeft > 0f) yield return 0f;
            Bus.RaiseFinaleChoice(null, 0f);
            G.F.Hint = "Spacja: dalej, Esc: menu";
            if (_picked == 1)
            {
                yield return You("Uwaga do dzienniczka.");
                yield return Kid_("Na studiach nie ma dzienniczków.");
                yield return You("Są. Mam ich pięć.") + 0.5f;
            }
            else
            {
                yield return You("Nic nie widziałem.");
                G_.Students.Rookie = RookieAct.Relief;
                yield return Kid_("Serio?");
                yield return You("Okno otwieraj szerzej. I nie rób tego, kiedy piszę.");
                yield return You("A najlepiej rzuć to w cholerę.") + 0.5f;
            }
        }
        Fade(1f, 1f);
        yield return 1.3f;
        var credits = Credits(caught ? _picked == 1 ? "Teraz to Ty wpisujesz uwagi." : "Ktoś kiedyś też nic nie widział." : "Uczeń przerósł mistrza.");
        while (credits.MoveNext()) yield return credits.Current;
    }

    void TickChoice(float dt)
    {
        if (_choiceLeft <= 0f) return;
        _choiceLeft -= dt;
        if (G.In.Answer != 0) { _picked = G.In.Answer; _choiceLeft = 0f; }
        else if (_choiceLeft <= 0f) _picked = 2;               // milczenie też jest odpowiedzią
    }

    static float Smooth(float t) { t = Mathf.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }

    void TickTeaching(float dt)
    {
        var s = G.S;
        s.TimeLeft = Mathf.Max(0f, s.TimeLeft - dt);
        if (_spotted) return;

        // Obrót: przytrzymany PPM. Celowanie zostaje między obrotami, więc można się ustawić zawczasu.
        bool want = G.In.Exhale || G.In.Duck;
        if (want && _turn <= 0f) _turns++;
        _turn = Mathf.MoveToward(_turn, want ? 1f : 0f, dt / TurnTime);
        float sens = G_.Player.MouseSensitivity * (_turn > 0.5f ? 0.7f : 0.35f);
        if (_turn > 0.5f)
        {
            _aimX = Mathf.Clamp(_aimX + G.In.Look.X * sens, -48f, 48f);
            _aimY = Mathf.Clamp(_aimY - G.In.Look.Y * sens, -22f, 14f);
        }

        // Pisanie
        bool writing = G.In.Inhale && _turn < 0.15f && _board < 1f;
        if (writing) _board = Mathf.Min(1f, _board + dt / WriteTime);
        s.BoardProgress = _board;
        s.Goal = _board;
        s.TeacherHead = Cam.GlobalPosition;
        s.TeacherPos = new Vector3(Cam.GlobalPosition.X, 0f, Cam.GlobalPosition.Z);
        G_.Students.StageFacing = _turn > 0.4f;

        TickKid(dt, _turn > 0.35f);
        PoseTeaching(dt);

        // Czy widzę go na gorącym uczynku?
        Vector3 to = G_.Students.RookieHead - Cam.GlobalPosition;
        float off = Mathf.RadToDeg((-Cam.GlobalBasis.Z).AngleTo(to));
        bool facing = _turn > 0.8f;
        bool vape = _kid is Kid.Inhale or Kid.Hold or Kid.Exhale;
        s.Watch = facing ? Mathf.Clamp(1f - (off - VapeAngle) / 25f, 0f, 1f) : 0f;
        float gain = 0f;
        if (facing && vape && off < VapeAngle) gain += SeeVape;
        if (facing && _cloud > 0.2f && off < SmokeAngle) gain += SeeSmoke * _cloud;
        _sure = Mathf.Clamp(_sure + (gain > 0f ? gain : -0.02f) * dt, 0f, 1f);
        s.Suspicion = _sure;
        if (_sure >= 1f) _spotted = true;

        G.F.Hint = _turn > 0.5f ? "Mysz: celuj wzrokiem w ostatnią ławkę przy oknie"
            : _board >= 1f ? "Tablica pełna. Teraz tylko słuchaj. PPM: odwróć się"
            : _turns == 0 && _missed == 0f ? "LPM: pisz   PPM: odwróć się, kiedy usłyszysz syk" : "LPM: pisz   PPM: odwróć się";
    }

    /// Następca gracza: pisze, wdycha, trzyma, wydycha. Widząc obrót, chowa wszystko po czasie reakcji.
    void TickKid(float dt, bool watched)
    {
        _kidT += dt;
        _cloud = Mathf.Max(0f, _cloud - _cloud * 0.55f * dt - 0.02f * dt);
        var st = G_.Students;
        bool busy = _kid is Kid.Inhale or Kid.Hold or Kid.Exhale;
        if (watched && busy)
        {
            if (_react <= 0f) _react = G.Rand(0.4f, 0.65f);
            _react -= dt;
            if (_react <= 0f)
            {
                if (_kid is Kid.Hold or Kid.Exhale) _smokeLeft = Mathf.Max(_smokeLeft, 0.25f);  // coś mu jednak ucieknie nosem
                GoKid(Kid.Innocent, G.Rand(1.6f, 2.6f));
            }
        }
        else _react = 0f;

        switch (_kid)
        {
            case Kid.Write:
                if (watched) _kidT = Mathf.Min(_kidT, _kidFor - 0.9f);     // przy patrzącym nie zacznie
                else if (_kidT >= _kidFor) GoKid(Kid.Inhale, G.Rand(1.3f, 2.1f));
                break;
            case Kid.Inhale: if (_kidT >= _kidFor) GoKid(Kid.Hold, G.Rand(0.5f, 1.1f)); break;
            case Kid.Hold: if (_kidT >= _kidFor) { GoKid(Kid.Exhale, 1f); _smokeLeft = 0.8f; } break;
            case Kid.Exhale: if (_kidT >= _kidFor) { _missed++; GoKid(Kid.Innocent, 0.9f); } break;
            case Kid.Innocent:
                if (watched) _kidT = Mathf.Min(_kidT, _kidFor - 0.3f);
                else if (_kidT >= _kidFor) GoKid(Kid.Write, G.Rand(2.4f, 5.2f));
                break;
        }
        st.Rookie = _kid switch
        {
            Kid.Inhale => RookieAct.Inhale, Kid.Hold => RookieAct.Hold, Kid.Exhale => RookieAct.Exhale, Kid.Innocent => RookieAct.Innocent, _ => RookieAct.Write,
        };
        G.F.RookAt = st.RookieMouth;
        G.F.RookIn = _kid == Kid.Inhale ? Mathf.Clamp(0.45f + 0.55f * _kidT / _kidFor, 0f, 1f) : 0f;
        G.F.RookOut = _kid == Kid.Exhale ? 1f - 0.5f * _kidT : 0f;
        Leak(dt);
    }

    void GoKid(Kid k, float time) { _kid = k; _kidT = 0f; _kidFor = time; _react = 0f; }

    /// Dym następcy: ten sam system co u gracza, a _cloud liczy, ile go jeszcze widać.
    void Leak(float dt)
    {
        if (_smokeLeft <= 0f) return;
        float m = Mathf.Min(_smokeLeft, 0.85f * dt);
        _smokeLeft -= m;
        _cloud = Mathf.Min(1f, _cloud + m);
        Bus.RaiseSmoke(m, G_.Students.RookieMouth, new Vector3(0.12f, 0.5f, -0.85f).Normalized(), false);
    }

    void PoseTeaching(float dt)
    {
        Vector3 tip = G_.Room.ChalkTip();
        _writeX = dt <= 0f ? tip.X : MeshKit.Damp(_writeX, tip.X, 3.5f, dt);
        float k = Smooth(_turn);
        float yaw = Mathf.Lerp(0f, 180f - _aimX, k);           // przy obrocie lewą stroną do okien
        float pitch = Mathf.Lerp(-1.5f, -7f + _aimY, k);
        float bob = 0.012f * Mathf.Sin(k * Mathf.Pi);
        Cam.Position = new Vector3(Mathf.Clamp(_writeX + 0.28f, -1.9f, 1.9f), Eye - bob + 0.004f * Mathf.Sin(_time * 1.7f), StandZ);
        Cam.RotationDegrees = new Vector3(pitch, yaw, -4f * Mathf.Sin(k * Mathf.Pi));
        Cam.Fov = Mathf.Lerp(62f, 40f, k);                     // odwrócony mruży oczy

        bool writing = G.In.Inhale && _turn < 0.15f && _board < 1f && G.S.Phase == GamePhase.Epilogue;
        // _handAt to koniec kredy, dłoń i ręka układają się za nim
        Vector3 at = tip + new Vector3(0f, 0f, 0.004f), idle = Cam.Position + new Vector3(0.30f, -0.42f, -0.62f);
        Vector3 want = writing ? at : k < 0.5f && _board < 1f ? idle.Lerp(at + new Vector3(0.05f, -0.05f, 0.08f), 0.55f) : idle;
        _handAt = dt <= 0f || _handAt == Vector3.Zero ? want : MeshKit.Damp(_handAt, want, writing ? 26f : 9f, dt);
        var basis = HandModel.Frame(Vector3.Zero, new Vector3(-0.58f, 0.40f, -0.71f), new Vector3(-0.75f, -0.62f, 0.1f), 1f).Basis;
        _hand.Root.Transform = new Transform3D(basis, _handAt - basis * ChalkEnd);
        Vector3 elbow = _hand.Elbow, up = Cam.Position + new Vector3(0.34f, -0.52f, -0.08f) - elbow;
        _arm.Transform = new Transform3D(Basis.LookingAt(up, Vector3.Up) * Basis.FromScale(new Vector3(1f, 1f, up.Length())), elbow);
        ShowHand(k < 0.55f);
    }

    void ShowHand(bool on)
    {
        if (_hand.Root.Visible != on) _hand.Root.Visible = on;
        if (_arm.Visible != on) _arm.Visible = on;
    }

    // ================= napisy końcowe =================

    IEnumerator<float> Credits(string note)
    {
        G_.Students.StageCast(false, false, false);
        G_.Teacher.Stage(TeacherStage.Off);
        _musicGoal = 1f;
        _barsGoal = 0f;
        Shot(new Vector3(-0.35f, 1.58f, -1.75f), Layout.BoardCenter + new Vector3(-0.3f, 0f, 0f), 46f, true);
        for (int i = 0; i < Levels.Credits.Length; i++)
        {
            G_.Room.SetBoard(Levels.Credits[i]);
            G.S.BoardProgress = 0f;
            if (i == 0) { G.F.Hint = "Spacja: dalej"; Fade(0f, 1f); yield return 0.8f; }
            Shot(new Vector3(0.35f, 1.6f, -1.95f), Layout.BoardCenter + new Vector3(0.1f, 0f, 0f), 44f, false, 0.12f);
            float t = 0f;
            bool cut = false;
            _skipSeen = false;
            while (t < 4.6f && !cut)
            {
                float before = _time;
                yield return 0f;
                float step = _time - before;
                cut = _skipSeen;
                _skipSeen = false;
                t += step;
                G.S.BoardProgress = cut ? 1f : Mathf.Clamp(t / 4.6f, 0f, 1f);
            }
            G.S.BoardProgress = 1f;
            yield return 3.2f;
        }
        Fade(1f, 1.2f);
        yield return 1.4f;
        EndCard(note);
        yield return 60f;
        G_.ToMenu();
    }

    bool _skipSeen;
    float _lastSkip;

    // ================= 2. rzuciłem =================

    IEnumerator<float> Quit()
    {
        Reset(Levels.All[4]);
        G_.Students.StageCast(false, false, false);
        G_.Teacher.Stage(TeacherStage.Off);
        SaveData.ExamFails = 0;
        SaveData.Record(4, 1000, 3);
        Big("Egzamin zdany", "Bez jednego bucha. Trzeba było się po prostu uczyć.");
        Bus.RaiseFinaleCue("dzwonek");
        yield return 3.6f;
        _bigGoal = 0f;
        yield return 0.5f;
        G_.Shop.Stage(true);
        G.F.Hint = "Spacja: dalej, Esc: menu";
        Fade(0f, 0.9f);
        yield return 1.6f;
        yield return Krysia("To, co zawsze?");
        yield return You("Nie. Dzisiaj tylko coś wyrzucę.");
        G_.Shop.StageToss();
        while (!G_.Shop.Tossed) yield return 0f;
        Bus.RaiseFinaleCue("kosz");
        yield return 1.5f;
        yield return Krysia("No, wreszcie.");
        G_.Shop.StageGift();
        yield return Krysia("Drożdżówka na koszt firmy. Wczorajsza.") + 0.6f;
        _musicGoal = 1f;
        Fade(1f, 1.2f);
        yield return 1.4f;
        G_.Shop.Stage(false);
        Cam.Current = true;
        Bus.RaiseFinaleCue("akord");
        EndCard("Najtrudniejszy poziom w tej grze.");
        yield return 60f;
        G_.ToMenu();
    }

    // ================= 3. wrzesień =================

    IEnumerator<float> September()
    {
        Reset(Levels.All[4] with { Index = 0, Snitch = true, Board = new[] { "Termin poprawkowy" } });
        G_.Room.SetSummer();
        G_.Students.StageCast(false, true, false);
        G_.Teacher.StageLook = Layout.PlayerEye;
        G_.Teacher.Stage(TeacherStage.Front);
        G.S.BoardProgress = 1f;
        SaveData.ExamFails = 0;
        Vector3 seat = Layout.PlayerEye + new Vector3(0.05f, 0.03f, 0.1f);
        Shot(seat, new Vector3(-3.9f, 1.6f, -1.5f), 58f, true);
        Big("Wrzesień", "Trzydzieści cztery stopnie. Trzy osoby na sali.");
        yield return 3.4f;
        _bigGoal = 0f;
        G.F.Hint = "Spacja: dalej, Esc: menu";
        Fade(0f, 1.2f);
        yield return 1.2f;
        Shot(seat, new Vector3(0.4f, 1.3f, -3.6f), 48f, false, 1.1f);
        yield return 1.6f;
        yield return Prof("Proszę usiąść co drugą ławkę.") + 0.6f;
        Shot(seat, new Vector3(0.1f, 1.15f, 2.2f), 44f, false, 2.6f);
        yield return 0.7f;
        G_.Students.StageSnitchTalk(true);
        yield return 0.6f;
        Bus.RaiseFinaleSaid("Kapuś", "Donosiłem zamiast notować.");
        Bus.RaiseStudentSaid("Donosiłem zamiast notować.");
        yield return 3.2f;
        G_.Students.StageSnitchTalk(false);
        Shot(seat, new Vector3(0.9f, 1.45f, -3.2f), 40f, false, 2.6f);
        yield return 0.8f;
        yield return Prof("Pytanie pierwsze. Czym pachnie w tej sali?");
        yield return You("...Kredą.");
        yield return Prof("Proszę. Jak pan chce, to pan potrafi.") + 0.6f;
        Fade(1f, 1.1f);
        yield return 1.3f;
        Bus.RaiseFinaleCue("akord");
        EndCard("Od jutra podchodzisz do egzaminu jeszcze raz.");
        yield return 60f;
        G_.ToMenu();
    }
}
