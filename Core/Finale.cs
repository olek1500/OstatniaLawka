using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Zakończenia i sceny między lekcjami. Każda to skrypt: iterator zwraca sekundy do odczekania. Gracz tylko wybiera (A/D) i przewija.
/// Profesor proponuje, żeby zostać, dopiero od średniej SaveData.StayFrom. Z gorszą zostaje piwo.
public partial class Finale : Node3D, IModule
{
    /// Kto w scenie wciąga i wypuszcza dym: pod niego idzie dźwięk (G.F.RookIn, RookOut).
    enum Breath { None, Prof, Rookie }

    const float WriteTime = 26f;                 // sekundy pisania na całą tablicę
    const float TurnTime = 1.5f, Eye = 1.66f, StandZ = -3.8f;
    const string Keys = "Spacja: dalej, Esc: menu";

    // po egzaminie: oczy gracza, wychylenie zza profesora, drzwi ze znajomymi
    static readonly Vector3 Seat = Layout.PlayerEye + new Vector3(0.05f, 0.02f, 0.08f), Peek = new(-1.9f, 1.3f, 4.5f);
    static readonly Vector3 DoorFace = new(3.6f, 1.2f, -3.9f);
    // pięć lat później: droga od tablicy do ławki, przy której kiedyś stał profesor
    static readonly Vector3 AisleTop = new(-1.22f, 1.64f, -2.5f), BySide = new(-1.3f, 1.6f, 2.62f);

    static readonly string[] PalNames = { "Kumpela", "Śpioch", "Obrończyni", "Kapuś" };   // numery jak w PubRoom.Say

    static string TitleOf(EndingKind k) => k switch { EndingKind.Zastepstwo => "Zastępstwo", EndingKind.Rzucilem => "Rzuciłem", EndingKind.Wytrzezwialka => "Wytrzeźwiałka", _ => "Nowy vape" };

    public Camera3D Cam = null!;
    internal Game G_ = null!;

    IEnumerator<float>? _script;
    float _wait;
    bool _skip, _skipSeen;                       // _skipSeen: przewinięto od ostatniego sprawdzenia
    float _lastSkip;
    EndingKind _kind;
    float _time;

    // Kamera: stan i cele, dociągane tłumioną sprężyną. Kąty w stopniach, + w lewo i w górę.
    Vector3 _at = Seat, _atV, _atGoal = Seat, _lookGoal = Layout.BoardCenter;
    float _yaw, _yawV, _pitch, _pitchV, _roll, _rollV, _fov = 56f, _fovV, _fovGoal = 56f;
    float _camRate = 2.2f, _posRate = 2.2f, _sway = 1f;
    Vector3[] _route = Array.Empty<Vector3>();   // spacer: _atGoal idzie po punktach
    int _leg;
    float _pace, _walked;

    float _fadeGoal, _fadeRate = 1.6f, _bigGoal, _barsGoal, _musicGoal;

    // pięć lat później: gracz prowadzi zajęcia
    bool _teach, _writing;                       // _teach: kamerą rządzi PoseTeaching
    bool _lead;                                  // prowadzącym jest kamera: sala patrzy na nią, słychać jej kroki
    float _turn, _turnTo, _board, _writeX;
    HandModel _hand = null!;
    Node3D _arm = null!;                         // od łokcia do barku, żeby rękaw nie kończył się w powietrzu
    static readonly Vector3 ChalkEnd = new(-0.034f, -0.050f, -0.125f);
    Vector3 _handAt;

    Breath _breath;
    bool _profWatches;                           // profesor patrzy w kamerę
    float _smokeLeft, _smokeRate = 1f;           // dym następcy: ile zostało i ile na sekundę

    // wybór A/D
    int _picked;
    float _choiceLeft;

    public bool Running => _script != null;
    /// Karta z wyborem A/D czeka na odpowiedź.
    public bool Choosing => _choiceLeft > 0f;

    public void Build()
    {
        Cam = new Camera3D { Name = "KameraFinalu", Near = 0.03f, Far = FarInside, Fov = 56f };
        AddChild(Cam);
        _hand = new HandModel(this, 1f, Palette.Skin[0], new Color("3d4f6b"), Palette.Paper, "DlonZKreda");
        MeshKit.Cyl(_hand.Root, 0.0085f, 0.0085f, 0.085f, Palette.Chalk, ChalkEnd + new Vector3(0f, 0f, 0.0425f), new Vector3(90f, 0f, 0f), 12);
        _hand.Snap(0.55f, 0.66f, 0.85f, 0.7f, 0f);
        _arm = MeshKit.Pivot(this, Vector3.Zero, "Ramie");
        MeshKit.Cyl(_arm, 0.048f, 0.062f, 1f, new Color("3d4f6b"), new Vector3(0f, 0f, -0.5f), new Vector3(90f, 0f, 0f), 20);
        ShowHand(false);
    }

    /// Każdy reset gry przerywa scenę. Własne resety robi wewnątrz skryptu przez Reset().
    /// Knajpę, sklepik, salę i obsadę sprzątają ich własne resety.
    public void ResetForLevel(LevelConfig cfg)
    {
        if (_ownReset) return;
        ClearKapus();
        _script = null;
        Calm();
        ComeInside();
        NightOver();
        _choiceLeft = _wait = 0f;
        _picked = 0;
        _skip = _skipSeen = false;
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

    /// Kończy wszystko, co trwa między kwestiami: pisanie, spacer, oddech, dym.
    void Calm()
    {
        _teach = _writing = _lead = _profWatches = false;
        _breath = Breath.None;
        _smokeLeft = 0f;
        _route = Array.Empty<Vector3>();
        _leg = 0;
        ShowHand(false);
    }

    // ================= start i pętla =================

    public void Play(EndingKind kind)
    {
        _kind = kind;
        Calm();
        _choiceLeft = _wait = 0f;
        _picked = 0;
        _skip = _skipSeen = false;
        G.F.Reset();
        G.F.Fade = _fadeGoal = 1f;
        G.F.Bars = _barsGoal = 1f;
        _bigGoal = _musicGoal = 0f;
        var scene = kind switch
        {
            EndingKind.Rzucilem => Quit(),
            EndingKind.Piwo => Table(),
            _ => SaveData.MayStay ? Substitute() : TooLow(),
        };
        _script = scene.GetEnumerator();
        G_.SetPhase(GamePhase.Ending);
        Cam.Current = true;
    }

    /// Spacja, Enter albo klik: następna kwestia. Wybór A/D czeka na odpowiedź, jego nie da się przewinąć.
    public void Skip()
    {
        if (G.S.Phase == GamePhase.Ending && _time - _lastSkip > 0.25f) { _skip = true; _lastSkip = _time; }
    }

    public void Tick(float dt)
    {
        if (_script == null || !Phases.Away(G.S.Phase) || G.S.Phase == GamePhase.Shop) return;
        _time += dt;
        if (_teach) TickTeaching(dt);
        TickChoice(dt);

        _wait -= dt;
        if (_skip && _choiceLeft <= 0f) { _wait = 0f; _skipSeen = true; }
        _skip = false;
        if (_wait <= 0f)
        {
            var script = _script;
            if (script.MoveNext()) _wait = script.Current;
            else if (_script == script) { _script = null; return; }
            if (_script == null) return;         // skrypt wrócił do menu
        }

        var f = G.F;
        f.Fade = Mathf.MoveToward(f.Fade, _fadeGoal, _fadeRate * dt);
        f.Bars = Mathf.MoveToward(f.Bars, _barsGoal, 2.5f * dt);
        f.BigA = Mathf.MoveToward(f.BigA, _bigGoal, 2.4f * dt);
        f.Music = Mathf.MoveToward(f.Music, _musicGoal, 0.6f * dt);
        TickArrival();
        if (!_teach) PoseCamera(dt);
        G.S.CameraPos = Cam.GlobalPosition;
        G.S.CameraForward = -Cam.GlobalBasis.Z;
        if (_profWatches) G_.Teacher.StageLook = Cam.GlobalPosition;
        TickCloak();
        TickKapus(dt);
        if (_lead)
        {
            G.S.TeacherHead = Cam.GlobalPosition;
            G.S.TeacherPos = new Vector3(_at.X, 0f, _at.Z);
            G.S.Teacher = OnFoot ? TeacherState.Walking : TeacherState.Writing;
        }
        TickBreath(dt);
    }

    // ================= kamera =================

    bool OnFoot => _leg < _route.Length;

    /// Ruch tłumionej sprężyny po czasie dt. Dokładny dla każdego dt, bez szarpnięcia przy zmianie celu.
    static float Follow(float x, ref float v, float goal, float rate, float dt)
    {
        float d = x - goal, e = Mathf.Exp(-rate * dt), t = (v + rate * d) * dt;
        v = (v - rate * t) * e;
        return goal + (d + t) * e;
    }

    static Vector3 Follow(Vector3 x, ref Vector3 v, Vector3 goal, float rate, float dt)
    {
        float e = Mathf.Exp(-rate * dt);
        Vector3 d = x - goal, t = (v + d * rate) * dt;
        v = (v - t * rate) * e;
        return goal + (d + t) * e;
    }

    /// Kierunek z punktu w punkt: (obrót w lewo, uniesienie) w stopniach.
    static (float yaw, float pitch) Aim(Vector3 from, Vector3 to)
    {
        var d = to - from;
        return (Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), Mathf.RadToDeg(Mathf.Atan2(d.Y, Mathf.Sqrt(d.X * d.X + d.Z * d.Z))));
    }

    void PoseCamera(float dt)
    {
        float step = _pace * dt;
        while (OnFoot && step > 0f)
        {
            var d = _route[_leg] - _atGoal;
            float len = d.Length();
            if (len <= step) { _atGoal = _route[_leg++]; step -= len; }
            else { _atGoal += d * (step / len); step = 0f; }
        }
        var was = _at;
        _at = Follow(_at, ref _atV, _atGoal, _posRate, dt);
        var (yaw, pitch) = Aim(_at, _lookGoal);
        _yaw = Follow(_yaw, ref _yawV, _yaw + Mathf.Wrap(yaw - _yaw, -180f, 180f), _camRate * 1.3f, dt);
        _pitch = Follow(_pitch, ref _pitchV, pitch, _camRate * 1.3f, dt);
        _roll = Follow(_roll, ref _rollV, _tilt + _dizzy * 5f * Mathf.Sin(_time * 0.9f), 4f, dt);
        _fov = Follow(_fov, ref _fovV, _fovGoal, _camRate, dt);
        _sway = Mathf.MoveToward(_sway, 1f, dt);

        // w marszu kadr kołysze się w rytm kroków, w miejscu tylko oddycha
        float gone = new Vector2(_at.X - was.X, _at.Z - was.Z).Length(), speed = dt > 0f && _route.Length > 0 ? gone / dt : 0f;
        _walked += gone;
        float bob = Mathf.Clamp(speed / 1.4f, 0f, 1f), foot = _walked / 0.62f * Mathf.Pi, zoom = _sway * _fov / 50f;
        PlaceCamera(new Vector3(0.008f * _sway * Mathf.Sin(_time * 0.61f), 0.006f * _sway * Mathf.Sin(_time * 0.87f + 1f) - 0.020f * bob * Mathf.Abs(Mathf.Sin(foot)), 0f),
            0.22f * zoom * Mathf.Sin(_time * 0.53f) + _dizzy * 2.6f * Mathf.Sin(_time * 1.3f), 0.16f * zoom * Mathf.Sin(_time * 0.79f + 2f) + _dizzy * 1.7f * Mathf.Sin(_time * 1.9f + 1f), 0.35f * bob * Mathf.Sin(foot));
    }

    void PlaceCamera(Vector3 shift, float yaw, float pitch, float roll)
    {
        Cam.Fov = _fov;
        Cam.Position = _at + shift + _carry;
        Cam.RotationDegrees = new Vector3(_pitch + pitch, _yaw + yaw, _roll + roll);
    }

    /// Nowy cel kamery. rate: im większe, tym szybciej (ruch trwa mniej więcej 5 / rate sekund).
    void Shot(Vector3 at, Vector3 look, float fov, float rate = 2.2f)
    {
        _atGoal = at; _lookGoal = look; _fovGoal = fov;
        _camRate = _posRate = rate;
        _route = Array.Empty<Vector3>();
        _leg = 0;
    }

    /// Cięcie: kamera od razu stoi w nowym miejscu.
    void Cut(Vector3 at, Vector3 look, float fov)
    {
        Shot(at, look, fov);
        Settle();
    }

    void Settle()
    {
        if (OnFoot) { _atGoal = _route[^1]; _leg = _route.Length; }
        _at = _atGoal;
        _fov = _fovGoal;
        (_yaw, _pitch) = Aim(_at, _lookGoal);
        _atV = Vector3.Zero;
        _yawV = _pitchV = _rollV = _fovV = 0f;
        _roll = _tilt;
    }

    /// Kamera idzie po podłodze przez podane punkty, patrząc tam, gdzie kazał ostatni Shot.
    void Walk(float speed, params Vector3[] route)
    {
        _route = route;
        _leg = 0;
        _pace = speed;
        _posRate = 5f;                           // sprężyna zaokrągla zakręty, rozbieg i zatrzymanie
        _walked = 0f;
    }

    // ================= klocki scen =================

    void Fade(float to, float seconds)
    {
        _fadeGoal = to;
        _fadeRate = 1f / Mathf.Max(0.05f, seconds);
    }

    /// Ściemnienie do końca. Przewinięte tylko przyspiesza, więc scena nigdy nie zmienia się na oczach gracza.
    IEnumerable<float> Dark(float seconds)
    {
        Fade(1f, seconds);
        _skipSeen = false;
        while (G.F.Fade < 0.999f)
        {
            if (_skipSeen) _fadeRate = Mathf.Max(_fadeRate, 6f);
            yield return 0f;
        }
        Hush();
    }

    /// Plansza z napisem na czarnym tle. Znika do końca, zanim ruszy następna scena.
    IEnumerable<float> Card(string big, string small, float seconds)
    {
        Hush();
        Big(big, small);
        yield return seconds;
        _bigGoal = 0f;
        while (G.F.BigA > 0.01f) yield return 0f;
    }

    /// Czeka, aż coś się skończy, albo do przewinięcia.
    IEnumerable<float> Until(Func<bool> done, float limit = 8f)
    {
        float end = _time + limit;
        _skipSeen = false;
        while (!done() && !_skipSeen && _time < end) yield return 0f;
    }

    void Big(string big, string small)
    {
        G.F.Big = big;
        G.F.Small = small;
        _bigGoal = 1f;
    }

    /// Dym następcy: tyle masy przez tyle sekund. Syk trwa dokładnie tak długo jak dym.
    void Puff(float mass, float seconds)
    {
        _smokeLeft = mass;
        _smokeRate = mass / seconds;
    }

    static float Read(string s) => 1.5f + s.Length * 0.055f;

    static void Hush() => Bus.RaiseFinaleSaid("", "");

    /// Kwestia prowadzącego: napis, mamrotanie i ruch ust.
    static float Prof(string what)
    {
        Bus.RaiseFinaleSaid("prof. Komisja", what);
        Bus.RaiseTeacherSaid(what);
        return Mathf.Max(Read(what), Voices.Length(Voices.Teacher(what)) + 0.6f);
    }

    /// Ktoś ze studentów. Głos dochodzi z G.F.RookAt.
    static float Student(string who, string what)
    {
        Bus.RaiseFinaleSaid(who, what);
        Bus.RaiseStudentSaid(what);
        return Mathf.Max(Read(what), Voices.Length(Voices.Student(what)) + 0.4f);
    }

    static float Heir(string what) => Student("Ostatnia ławka", what);
    static float Friends(string what) => Student("Znajomi", what);

    static float You(string what)
    {
        Bus.RaiseFinaleSaid("Ty", what);
        return Mathf.Max(Read(what), Voices.Length(Voices.You(what)) + 0.4f);
    }

    float Krysia(string what)
    {
        Bus.RaiseFinaleSaid("pani Krysia", what);
        float t = Mathf.Max(Read(what), Voices.Length(Voices.Shop(what)) + 0.4f);
        G_.Shop.StageSay(what, t);
        return t;
    }

    /// Ktoś przy stole w knajpie: kamera odwraca się do niego, zanim skończy.
    float Pal(int who, string what, float fov = 38f)
    {
        var head = G_.Pub.HeadOf(who);
        Shot(G_.Pub.Seat, head.Lerp(G_.Pub.Look, 0.12f), fov, 3.6f);
        G.F.RookAt = head;
        float t = Student(PalNames[who], what);
        G_.Pub.Say(who, t);
        return t;
    }

    static Vector3 ProfFace => G.S.TeacherHead - new Vector3(0f, 0.05f, 0f);

    // ================= po egzaminie: zostaje albo idzie =================

    /// Znajomi wołają od drzwi, a profesor staje nad ławką. Wspólny początek obu scen po egzaminie.
    IEnumerable<float> Called()
    {
        Reset(Levels.All[^1]);
        G_.Students.StageCast(false, false, false);
        G_.Students.StageDoor(Students.DoorAct.Call);
        G_.Room.SetDoor(true);
        Bus.RaiseFinaleCue("drzwi");
        G_.Teacher.StageLook = DoorFace;
        G_.Teacher.Stage(TeacherStage.Linger);
        G_.Teacher.StageAway();
        G.F.RookAt = DoorFace;
        Cut(Seat, DoorFace, 54f);
        yield return 0.6f;                       // drzwi zdążą się otworzyć po ciemku
        G.F.Hint = Keys;
        Fade(0f, 1.1f);
        yield return 1.2f;
        Shot(Seat, DoorFace, 34f, 1.5f);
        yield return 1.1f;

        // Znajomi wołają, a profesor idzie przejściem, aż zasłoni ich marynarką.
        yield return Friends("Zdane! Idziemy na piwo. Idziesz?") - 1.4f;
        G_.Teacher.StageLook = Seat;
        G_.Teacher.StageCome(2.3f);
        yield return 1.5f;
        Friends("Chodź, stolik już czeka!");
        foreach (float t in Until(() => G_.Teacher.StageHere)) yield return t;
        if (!G_.Teacher.StageHere)
        {
            G_.Teacher.StageArrive();
            yield return 0f;                     // głowa staje na miejscu w następnej klatce
        }
        _profWatches = true;
        Hush();
        yield return 0.5f;
        Shot(Seat, ProfFace, 44f, 2.8f);
        yield return 0.8f;
    }

    IEnumerable<float> Substitute()
    {
        foreach (float t in Called()) yield return t;
        yield return 0.7f;                       // przyszedł i patrzy, o średniej ani słowa
        yield return Prof("Pan zostanie.") + 0.3f;
        G_.Students.StageDoor(Students.DoorAct.Worry);
        Shot(Peek, new Vector3(-0.15f, 1.5f, 1.6f), 48f, 2.4f);
        yield return 0.9f;
        yield return Friends("To on idzie czy nie?");

        _picked = 0;
        G.F.Hint = "";
        _choiceLeft = 20f;
        Bus.RaiseFinaleChoice(new Question("Co robisz?", "Zostaję", "Idę na piwo ze znajomymi", 0), _choiceLeft);
        while (_choiceLeft > 0f) yield return 0f;
        Bus.RaiseFinaleChoice(null, 0f);
        Hush();
        G.F.Hint = Keys;
        foreach (float t in _picked == 2 ? Beer() : Stay()) yield return t;
    }

    /// Średnia za niska na etat: profesor podchodzi, patrzy, puszcza i gracz idzie ze znajomymi. O średniej nie mówi.
    IEnumerable<float> TooLow()
    {
        _kind = EndingKind.Piwo;
        foreach (float t in Called()) yield return t;
        yield return 0.7f;
        yield return Prof("Pan może iść.") + 0.2f;
        G_.Students.StageDoor(Students.DoorAct.Call);
        yield return You("Dziękuję. Już idę.");
        Shot(new Vector3(-1.8f, 1.6f, 4.4f), DoorFace, 40f, 2f);
        yield return Friends("No to na piwo!");
        foreach (float t in Dark(0.9f)) yield return t;
        foreach (float t in Table()) yield return t;
    }

    void TickChoice(float dt)
    {
        if (_choiceLeft <= 0f) return;
        _choiceLeft -= dt;
        if (G.In.Answer != 0) { _picked = G.In.Answer; _choiceLeft = 0f; }
        else if (_choiceLeft <= 0f) _picked = 1;               // milczenie znaczy, że został
    }

    // ================= 1. zastępstwo =================

    IEnumerable<float> Stay()
    {
        _kind = EndingKind.Zastepstwo;
        G_.Students.StageDoor(Students.DoorAct.Leave);
        Shot(Seat, ProfFace, 42f, 2.4f);
        yield return Friends("Dobra, to pisz potem!") + 0.3f;
        G_.Students.StageDoor(Students.DoorAct.Off);
        G_.Room.SetDoor(false);
        yield return Prof("Telefon widziałem od pierwszego pytania. Dym od października.") + 0.3f;
        yield return Prof("Czterdzieści lat w tym zawodzie.");
        _breath = Breath.Prof;
        G_.Teacher.Stage(TeacherStage.Vape);
        Shot(Seat + new Vector3(-0.08f, 0f, 0.1f), ProfFace, 32f, 0.9f);
        yield return 4.8f;
        Shot(Seat, ProfFace, 40f, 1.4f);
        yield return Prof("Myśli pan, że ja tego nie znam?");
        yield return Prof("Ma pan najlepszy słuch na tym wydziale. I najgorsze płuca.");
        G_.Teacher.StageChalk();
        Shot(Seat + new Vector3(0f, 0f, 0.2f), ProfFace - new Vector3(0f, 0.22f, 0f), 48f, 1.6f);
        yield return Prof("Potrzebujemy kogoś na zastępstwo. Od jutra.");
        yield return You("Na długo?");
        yield return Prof("Na chwilę.") + 0.4f;
        foreach (float t in Dark(1.1f)) yield return t;
        Calm();
        foreach (float t in Card("Pięć lat później", "Ta sama sala. Inna strona tablicy.", 3f)) yield return t;
        foreach (float t in Later()) yield return t;
    }

    /// Gracz prowadzi zajęcia: pisze, słyszy za plecami wdech, odwraca się i podchodzi do swojej dawnej ławki.
    IEnumerable<float> Later()
    {
        var sala = G_.Students;
        Reset(Levels.Later);
        G_.Teacher.Stage(TeacherStage.Off);
        sala.StageCast(true, false, true);
        _turn = _turnTo = _board = 0f;
        _handAt = Vector3.Zero;
        _teach = _writing = _lead = true;
        _breath = Breath.Rookie;
        ShowHand(true);
        PoseTeaching(0f);
        Fade(0f, 1f);
        yield return 1.2f;
        yield return You("Robot to czujniki, napęd i głowa. Z głową bywa różnie.") - 0.8f;

        // Wdech za plecami. Kreda staje w pół litery, on też nie rusza się z miejsca.
        sala.Rookie = RookieAct.Inhale;
        yield return 0.8f;
        _writing = false;
        Hush();
        yield return 0.7f;
        sala.Rookie = RookieAct.Hold;
        yield return 1.2f;
        sala.StageFacing = true;
        _turnTo = 1f;
        foreach (float t in Until(() => _turn >= 1f)) yield return t;

        // Od teraz zwykła kamera. Rusza z tej pozy, w której była, także przewinięta w pół obrotu.
        _teach = _writing = false;
        ShowHand(false);
        Shot(_at, sala.RookieHead, 46f, 3f);
        yield return 0.45f;
        Bus.RaiseFinaleCue("wpadka");
        Shot(_at, sala.RookieHead - new Vector3(0f, 0.05f, 0f), 13f, 5.5f);
        yield return 1.2f;
        sala.Rookie = RookieAct.Innocent;        // on nic, tylko z ust mu leci
        Puff(0.45f, 1.9f);
        yield return 2.1f;
        sala.LookAtPoint(sala.RookieHead, 6f);
        Shot(_at, sala.RookieHead, 34f, 1.8f);
        yield return 0.9f;
        sala.Rookie = RookieAct.Caught;
        yield return 1.3f;

        Shot(_at, sala.RookieHead - new Vector3(0f, 0.06f, 0f), 42f, 1.6f);
        Walk(1.75f, AisleTop, BySide);
        foreach (float t in Until(() => !OnFoot)) yield return t;
        if (OnFoot) Settle();                    // przewinięte: cięcie prosto do ławki
        yield return 0.7f;
        yield return Heir("Panie doktorze, ja tylko...") - 0.4f;
        sala.Rookie = RookieAct.Exhale;
        Puff(0.3f, 0.8f);
        yield return 1.2f;
        sala.Rookie = RookieAct.Caught;
        yield return 0.5f;
        yield return You("Nic nie widziałem.") + 0.2f;
        sala.Rookie = RookieAct.Relief;
        yield return Heir("Serio?");
        yield return You("Okno otwieraj szerzej. I nie rób tego, kiedy piszę.");
        yield return Heir("Skąd pan wiedział?");
        yield return You("Siedziałem w tej ławce. Rzuć to, zanim dadzą ci etat.") + 0.3f;

        // Wraca do tablicy. Do końca nie dochodzi.
        sala.Rookie = RookieAct.Write;
        Shot(_at, Layout.BoardCenter, 50f, 2f);
        Walk(1.4f, new Vector3(-1.25f, 1.64f, -1.6f));
        yield return 1.1f;
        foreach (float t in Dark(1.2f)) yield return t;
        yield return 0.5f;
        sala.Rookie = RookieAct.Inhale;
        yield return 1f;
        sala.Rookie = RookieAct.Hold;
        yield return 0.5f;
        yield return You("Słyszałem.") + 0.3f;
        foreach (float t in Credits("Na chwilę. Czyli do emerytury.")) yield return t;
    }

    // ================= 2. na piwo =================

    IEnumerable<float> Beer()
    {
        _kind = EndingKind.Piwo;
        Shot(Seat, ProfFace, 42f, 2.6f);
        yield return 0.5f;
        yield return You("Przepraszam, panie profesorze. Jestem umówiony.");
        yield return Prof("Szkoda. Miałem dla pana etat.") + 0.2f;
        G_.Students.StageDoor(Students.DoorAct.Call);
        Shot(new Vector3(-1.8f, 1.6f, 4.4f), DoorFace, 40f, 2f);   // wstaje od ławki
        yield return Friends("No i to jest decyzja!");
        foreach (float t in Dark(0.9f)) yield return t;
        foreach (float t in Table()) yield return t;
    }

    /// Knajpa. Wszystko, co się przez semestr działo, wychodzi przy stole. Potem przychodzi Gufer i reszta zależy od gracza.
    IEnumerable<float> Table()
    {
        Calm();
        G_.Teacher.Stage(TeacherStage.Off);
        G_.Students.StageCast(false, false, false);
        G_.Room.SetDoor(false);
        var pub = G_.Pub;
        pub.Stage(true);
        Cam.Current = true;
        Cut(pub.Seat, pub.Look, 60f);
        Bus.RaiseFinaleCue("knajpa_start");
        G.F.Hint = Keys;
        Fade(0f, 1.2f);
        Shot(pub.Seat, pub.Look, 54f, 1.2f);
        yield return 1.5f;
        Pal(0, "No to za egzamin!", 50f);
        yield return 0.9f;
        pub.Toast();
        Shot(pub.Seat, pub.Look, 52f, 3f);
        foreach (float t in Until(() => pub.Clinked, 1.2f)) yield return t;
        Bus.RaiseFinaleCue("kufle");
        yield return 1.8f;

        yield return Pal(1, "Kujon z czatu to ja. Pisałeś, że mnie kochasz.");
        yield return You("Byłem pod presją.");
        yield return Pal(2, "Na bramce byłeś spokojny. Nawet jak wpadało.") + 0.2f;
        yield return Pal(3, "Bez obaw, ja nikomu nie powiem.");
        yield return Pal(0, "Zapiszcie sobie datę.") + 0.3f;
        yield return Pal(2, "To co, idziemy na dymka?");

        // Wszyscy patrzą na gracza, a on najpierw pije.
        Shot(pub.Seat, pub.Look, 54f, 2.6f);
        pub.Sip();
        yield return 2f;
        yield return You("Idźcie. Tu nikt nie patrzy, to żadna zabawa.") + 0.2f;
        yield return Pal(3, "Ja mogę popatrzeć.");
        foreach (float t in Stronger()) yield return t;
    }

    // ================= 3. rzuciłem =================

    IEnumerable<float> Quit()
    {
        Reset(Levels.All[^1]);
        G_.Students.StageCast(false, false, false);
        G_.Teacher.Stage(TeacherStage.Off);
        Bus.RaiseFinaleCue("dzwonek");
        foreach (float t in Card("Egzamin zdany", "Komplet. I ani jednego bucha.", 3.6f)) yield return t;
        G_.Shop.Stage(true);
        G.F.Hint = Keys;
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
        foreach (float t in Dark(1.2f)) yield return t;
        G_.Shop.Stage(false);
        Cam.Current = true;
        foreach (float t in Credits("Najtrudniejszy poziom w tej grze.", "akord")) yield return t;
    }

    // ================= napisy końcowe =================

    /// Wspólne dla wszystkich zakończeń: lista na tablicy, a po niej karta z tytułem i licznikiem. Wołać na czarnym ekranie.
    IEnumerable<float> Credits(string note, string cue = "")
    {
        SaveData.Endings |= 1 << (int)_kind;     // scena obejrzana, liczy się także wtedy, gdy ktoś ucieknie z napisów
        SaveData.Finished = true;
        SaveData.Save();
        Calm();
        Hush();
        G_.Pub.Stage(false);
        Bus.RaiseFinaleCue("knajpa_stop");
        NightOver();
        G_.Students.StageCast(false, false, false);
        G_.Teacher.Stage(TeacherStage.Off);
        G_.Room.SetDoor(false);
        G.S.Teacher = TeacherState.Writing;
        _musicGoal = 1f;
        _barsGoal = 0f;
        Cut(new Vector3(-0.35f, 1.58f, -1.75f), Layout.BoardCenter + new Vector3(-0.3f, 0f, 0f), 46f);
        for (int i = 0; i < Levels.Credits.Length; i++)
        {
            G_.Room.SetBoard(Levels.Credits[i]);
            G.S.BoardProgress = 0f;
            if (i == 0) { G.F.Hint = "Spacja: dalej"; Fade(0f, 1f); yield return 0.8f; }
            Shot(new Vector3(0.35f, 1.6f, -1.95f), Layout.BoardCenter + new Vector3(0.1f, 0f, 0f), 44f, 0.2f);
            float t = 0f;
            _skipSeen = false;
            while (t < 4.6f && !_skipSeen)
            {
                float before = _time;
                yield return 0f;
                t += _time - before;
                G.S.BoardProgress = Mathf.Clamp(t / 4.6f, 0f, 1f);
            }
            G.S.BoardProgress = 1f;              // przewinięta strona dopisuje się do końca
            yield return 3.2f;
        }
        foreach (float t in Dark(1.2f)) yield return t;
        if (cue != "") Bus.RaiseFinaleCue(cue);
        Big(TitleOf(_kind), $"{note}\nZakończenia: {SaveData.EndingsSeen} z {SaveData.EndingsAll}");
        G.F.Hint = "Spacja: menu";
        yield return 60f;
        G_.ToMenu();
    }

    // ================= gracz przy tablicy =================

    static float Smooth(float t) { t = Mathf.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }

    void TickTeaching(float dt)
    {
        _turn = Mathf.MoveToward(_turn, _turnTo, dt / TurnTime);
        if (_writing) _board = Mathf.Min(1f, _board + dt / WriteTime);
        G.S.BoardProgress = _board;
        PoseTeaching(dt);
    }

    /// Oddech słychać dokładnie wtedy, gdy ktoś go bierze: profesor według swojej pozy, następca według RookieAct i dymu.
    void TickBreath(float dt)
    {
        var f = G.F;
        f.RookIn = f.RookOut = 0f;
        if (_breath == Breath.Prof)
        {
            f.RookAt = G.S.TeacherHead;
            f.RookIn = G_.Teacher.StagePull;
            f.RookOut = G_.Teacher.StageBlow;
        }
        if (_breath != Breath.Rookie) return;
        Vector3 mouth = G_.Students.RookieMouth, ahead = mouth - G_.Students.RookieHead;
        f.RookAt = mouth;
        f.RookIn = G_.Students.Rookie == RookieAct.Inhale ? 1f : 0f;
        if (_smokeLeft <= 0f) return;
        f.RookOut = 1f;
        float m = Mathf.Min(_smokeLeft, _smokeRate * dt);
        _smokeLeft = _smokeLeft - m < 1e-4f ? 0f : _smokeLeft - m;
        ahead.Y = 0f;
        Bus.RaiseSmoke(m, mouth, (ahead.Normalized() + new Vector3(0f, 0.6f, 0f)).Normalized(), false);
    }

    /// Kamera i ręka piszącego. _turn 0..1 to powolny obrót lewą stroną, od okien, aż na dawną ławkę gracza.
    void PoseTeaching(float dt)
    {
        Vector3 tip = G_.Room.ChalkTip();
        _writeX = dt <= 0f ? tip.X : MeshKit.Damp(_writeX, tip.X, 3.5f, dt);
        float k = Smooth(_turn), arc = Mathf.Sin(k * Mathf.Pi);
        _at = _atGoal = new Vector3(Mathf.Clamp(_writeX + 0.28f, -1.9f, 1.9f), Eye - 0.012f * arc + 0.004f * Mathf.Sin(_time * 1.7f), StandZ);
        var (yaw, pitch) = Aim(_at, G_.Students.RookieHead);
        _yaw = Mathf.Lerp(0f, yaw, k);
        _pitch = Mathf.Lerp(-1.5f, pitch, k);
        _roll = -2.5f * arc;
        _fov = _fovGoal = Mathf.Lerp(62f, 46f, k);
        _atV = Vector3.Zero;
        _yawV = _pitchV = _rollV = _fovV = _sway = 0f;
        PlaceCamera(Vector3.Zero, 0f, 0f, 0f);

        // _handAt to koniec kredy, dłoń i ręka układają się za nim. Bez pisania kreda zostaje przy literze, aż do obrotu.
        bool atBoard = _turn < 0.1f && _board < 1f;
        Vector3 want = atBoard ? tip + new Vector3(0f, 0f, 0.004f) : _at + new Vector3(0.30f, -0.42f, -0.62f);
        _handAt = dt <= 0f || _handAt == Vector3.Zero ? want : MeshKit.Damp(_handAt, want, atBoard ? 26f : 7f, dt);
        PoseChalk(_at, _handAt);
        ShowHand(k < 0.55f);
    }

    internal void OnlineChalk(Vector3 eye, bool writing, Vector3 tip = default)
    {
        if (writing) PoseChalk(eye, tip);
        ShowHand(writing);
    }

    void PoseChalk(Vector3 eye, Vector3 tip)
    {
        var basis = HandModel.Frame(Vector3.Zero, new Vector3(-0.58f, 0.40f, -0.71f), new Vector3(-0.75f, -0.62f, 0.1f), 1f).Basis;
        _hand.Root.Transform = new Transform3D(basis, tip - basis * ChalkEnd);
        Vector3 elbow = _hand.Elbow, up = eye + new Vector3(0.34f, -0.52f, -0.08f) - elbow;
        _arm.Transform = new Transform3D(Basis.LookingAt(up, Vector3.Up) * Basis.FromScale(new Vector3(1f, 1f, up.Length())), elbow);
    }

    void ShowHand(bool on)
    {
        if (_hand.Root.Visible != on) _hand.Root.Visible = on;
        if (_arm.Visible != on) _arm.Visible = on;
    }
}
