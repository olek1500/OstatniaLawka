using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Czym zajmuje się bibliotekarka. Stamp i Shelve: głowa w robocie, nie patrzy. Look: rozgląda się. Carry, Back, Round: chodzi po sali.
/// Hunt, Stare: idzie sprawdzić hałas i stoi nad graczem. Fetch, Pick: idzie po rzuconą książkę i ją podnosi. Mind: zajęta zdarzeniem.
public enum LibTask { Stamp, Tell, Turn, Look, Carry, Shelve, Back, Hunt, Stare, Fetch, Pick, Mind, Round, Catch, Rest }

public enum BookStage { Shelf, Hand, Flying, Falling, Lying, Gone }

/// Książka z regalika przy ławce gracza.
public struct LooseBook
{
    public BookStage Stage;
    public Vector3 From, Vel, Pos;
    public BookFlight Flight;
    public float T;             // czas w bieżącym etapie
}

/// Stan czytelni. Zapisuje go tylko Library, a Raise i AimVel PlayerRig.
public sealed class LibraryState
{
    public const int MaxBooks = 5;
    public const float HearAt = 0.5f;            // od tylu hałasu podnosi głowę
    public const float BubblesFrom = 0.55f;      // od tylu dymu w płucach vape bulgocze
    public bool On;                              // ta lekcja jest w czytelni
    public float Noise;                          // 0..1; 1 = wstaje i idzie do gracza
    public float Loud;                           // 0..1 jak głośno gracz jest teraz (do obrazu)
    public LibTask Task;
    public float Time, Length;                   // ile trwa zajęcie i ile potrwa
    public float Yaw, Sight;                     // obrót tułowia i kierunek wzroku: 0 = w stronę regału za ladą, Pi = do sali
    public float Stamp;                          // sekundy od uderzenia pieczątki
    public int Books, Lent;                      // ile zostało na regaliku i ile było na początku
    public int Tricks;                           // ile razy poszła sprawdzać rzuconą książkę
    public int Visits;                           // ile razy hałas przywołał ją do ławki
    public Vector3 Target;                       // na co patrzy albo dokąd idzie
    public int Carried;                          // ile książek niesie
    public readonly LooseBook[] Loose = new LooseBook[MaxBooks];
    public float Raise;                          // (PlayerRig) 0..1 książka uniesiona do rzutu
    public Vector3 AimFrom, AimVel;              // (PlayerRig) rzut, który wyszedłby teraz
    /// Idzie do gracza albo już nad nim stoi.
    public bool After => Task is LibTask.Hunt or LibTask.Stare;
    /// Zajęta rzuconą książką.
    public bool Lured => Task is LibTask.Fetch or LibTask.Pick;
}

/// Logika czytelni, bez obrazu: bibliotekarka, hałas i rzucone książki.
/// Pisze w pola prowadzącego (Gaze, Teacher, TeacherPos, TeacherHead), bo Teacher ma tu wolne, tak jak na WF.
public sealed class Library : IModule
{
    const float Pi = Mathf.Pi;
    const float HeadY = 1.5f;
    const float Cone = 1.12f, FetchCone = 0.7f;           // połowa pola widzenia w radianach
    const float Breath = 0.03f, Bubbles = 1.0f;   // wdech: na początku cichy, przy pełnych płucach bulgocze
    const float ExhaleNoise = 0.04f, FanNoise = 0.10f, Calm = 0.055f;
    const float CoughNoise = 0.55f, WindowNoise = 0.35f, HiccupNoise = 0.12f, CloseNoise = 0.45f;
    public const float CloseBy = 2.0f;                     // książka spadła tak blisko ławki gracza, że wiadomo, skąd
    public const float InSight = 3.3f;                     // idąc po książkę bliżej niż tyle, widzi też gracza
    const float CatchTime = 1.25f, Jolt = 0.16f;
    static readonly Vector3 CatchPos = new(-2.28f, 0f, 2.98f), StarePos = new(-1.68f, 0f, 2.96f);

    public const string Hush = "Ciii!";                    // jedyna kwestia bez głosu: samo powietrze
    static readonly string[] HushLines = { Hush, "Ciszej tam.", "To jest czytelnia.", "Słyszę oddech. Głośny." };
    static readonly string[] HuntLines = { "Proszę o ciszę. Już idę.", "No nie. Idę tam.", "Kto tak bulgocze?" };
    static readonly string[] StareLines = { "Tu się czyta. Nie charczy.", "Kto szepcze, ten sprząta kurz.", "Mam bardzo dobry słuch." };
    static readonly string[] ThudLines = { "Co to spadło?", "Halo? Kto tam?", "Moje książki!", "Znowu ta półka..." };
    static readonly string[] PickLines = { "Sama spadła. Biedna.", "Drugi raz? Dziwne.", "Trzecia. Grawitacja nie jest aż tak silna.", "Ktoś tu rzuca literaturą." };

    readonly Game _g;
    readonly List<Vector3> _path = new();
    int _step;
    float _gaze, _speed, _alarm, _calm, _stampIn, _sayCd, _stareLeft;
    Vector3 _pos;
    float _sightTo, _yawTo;
    int _aisle, _pick = -1;
    bool _alert, _said, _fake, _hot;
    LibTask _then;                                         // co po dojściu
    int _line;

    public Library(Game g) => _g = g;

    static LibraryState L => G.L;

    public void Build()
    {
        Bus.Noise += OnNoise;
        Bus.BookThrown += OnThrown;
        Bus.PhaseChanged += OnPhase;
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        L.On = cfg.Where == Place.Library;
        L.Noise = L.Loud = L.Raise = 0f;
        L.Tricks = L.Visits = L.Carried = 0;
        L.Stamp = 9f;
        L.Lent = L.Books = Mode.Books;
        for (int i = 0; i < L.Loose.Length; i++) L.Loose[i] = new LooseBook { Stage = i < L.Books ? BookStage.Shelf : BookStage.Gone };
        _pos = LibraryPlan.Post;
        L.Yaw = L.Sight = _yawTo = _sightTo = Pi;
        _path.Clear();
        _step = 0;
        _gaze = _speed = _alarm = _calm = _sayCd = _stareLeft = 0f;
        _alert = _said = _fake = _hot = false;
        _pick = -1;
        _stampIn = 0.6f;
        Begin(LibTask.Stamp, G.L.On ? G.Rand(cfg.WriteMin, cfg.WriteMax) : 1f);
        if (L.On) Publish();
    }

    void Begin(LibTask t, float length)
    {
        L.Task = t;
        L.Time = 0f;
        L.Length = length;
    }

    // ---------- hałas ----------

    /// Hałas gracza. mask: ksero albo radiowęzeł zagłusza.
    void Hear(float amount)
    {
        amount *= Mode.Loud * (1f - G.S.Mod.NoiseMask);
        if (amount <= 0f) return;
        L.Noise = Mathf.Min(1f, L.Noise + amount);
        _calm = 0f;
    }

    void OnNoise(float strength, string cause)
    {
        if (!L.On || G.S.Phase != GamePhase.Playing) return;
        Hear(cause switch { "cough" => CoughNoise, "window" => WindowNoise, "hiccup" => HiccupNoise, _ => 0f });
    }

    void TickNoise(float dt)
    {
        var s = G.S;
        float rate = 0f;
        if (s.Inhaling) rate += Breath + Bubbles * Smooth(LibraryState.BubblesFrom, 1f, s.Lung);
        if (s.Exhaling) rate += ExhaleNoise;
        if (s.Fanning) rate += FanNoise;
        L.Loud = MeshKit.Damp(L.Loud, s.Coughing ? 1f : Mathf.Clamp(rate * 3f, 0f, 1f), 12f, dt);
        if (rate > 0f) Hear(rate * dt);
        _calm += dt;
        if (_calm > 0.25f || rate > 0f && rate <= Breath) L.Noise = Mathf.Max(0f, L.Noise - Calm * dt * (s.Mod.NoiseMask > 0.5f ? 2.5f : 1f));

        if (L.Noise < 0.4f) _hot = false;
        if (L.Task is LibTask.Hunt or LibTask.Stare or LibTask.Fetch or LibTask.Pick or LibTask.Mind or LibTask.Catch) return;
        if (L.Noise >= 1f) { Hunt(); return; }
        if (L.Noise < LibraryState.HearAt || _hot) return;
        _hot = true;                                       // na jeden hałas podnosi głowę raz
        _alert = true;
        if (L.Task is LibTask.Stamp or LibTask.Shelve) Begin(LibTask.Tell, 0.5f * G.Level.TellTime);
        else if (L.Task == LibTask.Tell) { _fake = false; L.Length = Mathf.Min(L.Length, L.Time + 0.3f); }
        else if (L.Task == LibTask.Look) L.Length = Mathf.Max(L.Length, L.Time + 1.4f);
    }

    void Hunt()
    {
        L.Noise = 0.62f;
        L.Visits++;
        _hot = true;
        _g.Rules.Blame(0.05f, Rules.Loud);
        Go(LibTask.Hunt, LibraryPlan.Spot(Layout.PlayerDesk));
        _path.Add(StarePos);
        Say(HuntLines);
    }

    // ---------- rzucone książki ----------

    void OnThrown(Vector3 from, Vector3 vel)
    {
        if (!L.On || L.Books <= 0) return;
        L.Books--;
        int i = Array.FindIndex(L.Loose, b => b.Stage is BookStage.Hand or BookStage.Shelf);
        if (i < 0) return;
        L.Loose[i] = new LooseBook { Stage = BookStage.Flying, From = from, Vel = vel, Pos = from, Flight = LibraryPlan.Fly(from, vel, _pos) };
        if (G.S.Watch > 0.2f) _g.Rules.Blame(0.22f, Rules.BookSeen);
    }

    void TickBooks(float dt)
    {
        for (int i = 0; i < L.Loose.Length; i++)
        {
            ref var b = ref L.Loose[i];
            b.T += dt;
            if (b.Stage == BookStage.Flying)
            {
                b.Pos = LibraryPlan.At(b.From, b.Vel, Mathf.Min(b.T, b.Flight.Time));
                if (b.T < b.Flight.Time) continue;
                b.Stage = BookStage.Falling;
                b.T = 0f;
                Landed(i);
            }
            else if (b.Stage == BookStage.Falling)
            {
                float fall = FallTime(b.Flight), k = Mathf.Clamp(b.T / fall, 0f, 1f);
                Vector3 a = b.Flight.Hit, z = b.Flight.Rest;
                b.Pos = new Vector3(Mathf.Lerp(a.X, z.X, k), a.Y > z.Y + 0.1f ? Mathf.Lerp(a.Y, z.Y, k * k) : Mathf.Lerp(a.Y, z.Y, k) + 0.09f * 4f * k * (1f - k), Mathf.Lerp(a.Z, z.Z, k));
                if (k >= 1f) { b.Stage = BookStage.Lying; b.Pos = z; }
            }
        }
    }

    static float FallTime(in BookFlight f) => Mathf.Max(0.22f, Mathf.Sqrt(2f * Mathf.Max(0f, f.Hit.Y - f.Rest.Y) / LibraryPlan.Gravity));

    void Landed(int i)
    {
        var f = L.Loose[i].Flight;
        Bus.RaiseBookLanded(f.Hit, f.Kind);
        if (G.S.Phase != GamePhase.Playing) return;
        if (f.Kind == BookHit.Boss)
        {
            _g.Rules.Blame(0.45f, Rules.BookBoss);
            L.Noise = 1f;
            if (!L.After && L.Task != LibTask.Catch) Hunt();
            return;
        }
        if (f.Kind == BookHit.Student)
        {
            Bus.RaiseStudentSaid("Ała!");
            _g.Rules.Blame(0.10f, Rules.BookSeen);
        }
        Vector3 d = f.Rest - Layout.PlayerDesk;
        if (new Vector2(d.X, d.Z).Length() < CloseBy)
        {
            Hear(CloseNoise);
            Bus.RaiseToast("Za blisko. Słychać, skąd to.");
            return;
        }
        if (L.Task is LibTask.Stare or LibTask.Catch or LibTask.Mind) return;    // stoi nad graczem i już wie, kogo pilnuje
        bool first = !L.Lured;
        _pick = i;
        L.Target = f.Rest;
        if (first)
        {
            L.Tricks++;
            G.S.Score += 25;
            Bus.RaiseToast(L.After ? "Zawróciła! +25" : "Poszła sprawdzić. +25");
            L.Noise = Mathf.Min(L.Noise, 0.4f);
        }
        _alert = false;
        Go(LibTask.Fetch, LibraryPlan.Spot(f.Rest));
        _speed = 0f;
        if (first) Say(ThudLines);
    }

    // ---------- chodzenie ----------

    /// Rusza do punktu; po dojściu TickX sam wybiera, co dalej.
    void Go(LibTask t, Vector3 to)
    {
        LibraryPlan.Route(_pos, to, _path);
        _step = 0;
        Begin(t, 99f);
    }

    /// Krok po ścieżce. true = na miejscu.
    bool Walk(float speed, float dt)
    {
        _speed = Mathf.MoveToward(_speed, speed, 5f * dt);
        float left = _speed * dt;
        while (_step < _path.Count)
        {
            var d = _path[_step] - _pos;
            float len = d.Length();
            if (len <= left + 0.001f) { _pos = _path[_step++]; left -= len; continue; }
            _pos += d / len * left;
            _yawTo = YawTo(_pos, _path[_step]);
            return false;
        }
        return true;
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z));

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    // ---------- wzrok ----------

    /// Ile gracza widzi: kąt od osi wzroku i regały po drodze.
    float Sees(float cone)
    {
        var eye = Layout.PlayerEye;
        float off = Mathf.Abs(Mathf.Wrap(YawTo(_pos, eye) - L.Sight, -Pi, Pi));
        float k = 1f - Smooth(0.6f * cone, cone, off);
        return k <= 0f || LibraryPlan.Hidden(_pos + new Vector3(0f, HeadY, 0f), eye) ? 0f : k;
    }

    /// Wpatrzona w punkt daleko od gracza nie widzi prawie nic poza nim.
    static float Tunnel(Vector3 at)
    {
        var d = at - Layout.PlayerEye;
        return Mathf.Lerp(1f, 0.08f, Smooth(CloseBy, InSight, new Vector2(d.X, d.Z).Length()));
    }

    // ---------- zajęcia ----------

    bool Home => _pos.DistanceTo(LibraryPlan.Post) < 0.3f;

    void ToWork()
    {
        _alert = false;
        if (Home) { L.Carried = 0; Begin(LibTask.Stamp, G.Rand(G.Level.WriteMin, G.Level.WriteMax)); _stampIn = 0.7f; }
        else Go(LibTask.Back, LibraryPlan.Post);
    }

    void Say(string[] lines)
    {
        if (_sayCd > 0f || lines.Length == 0) return;
        string line = lines[_line++ % lines.Length];
        _sayCd = Mathf.Max(2.2f, Voices.Length(Voices.Teacher(line)) + 0.4f);     // nie wchodzi sama sobie w słowo
        Bus.RaiseTeacherSaid(line);
    }

    /// Odkłada zwroty: bierze książki spod lady i idzie między regały.
    void Carry()
    {
        _aisle = G.Chance(0.4f) ? 0 : G.Chance(0.6f) ? 1 : 2;
        L.Carried = 3;
        float z = LibraryPlan.ShelfZ[_aisle] + 0.93f;
        Go(LibTask.Carry, new Vector3(G.Rand(2.3f, 3.4f), 0f, z));
        _speed = 0f;
    }

    void TickTask(float dt)
    {
        var s = G.S;
        var cfg = G.Level;
        float want = 0f;
        L.Time += dt;
        _sayCd = Mathf.Max(0f, _sayCd - dt);
        switch (L.Task)
        {
            case LibTask.Stamp:
                _yawTo = _sightTo = Pi;
                TickStamp(dt);
                float hurry = 1f - 0.4f * Mathf.Clamp(s.Smell + s.Suspicion, 0f, 1f);
                L.Time += dt * (1f / hurry - 1f);          // jak na innych lekcjach: im bardziej coś czuje, tym częściej patrzy
                if (L.Time < L.Length) break;
                _fake = !_alert && G.Chance(cfg.FakeChance);
                Begin(LibTask.Tell, cfg.TellTime);
                break;
            case LibTask.Tell:
                if (L.Time < L.Length) break;
                if (_fake) { _fake = false; ToWork(); break; }
                Begin(LibTask.Turn, cfg.TurnTime);
                if (Home) break;
                L.Target = Layout.PlayerEye;               // między regałami musi się dopiero odwrócić
                break;
            case LibTask.Turn:
                _sightTo = YawTo(_pos, Layout.PlayerEye);
                _yawTo = Home ? Pi : _sightTo;
                want = Sees(Cone) * Smooth(0.3f, 1f, L.Time / L.Length);
                if (L.Time < L.Length) break;
                Begin(LibTask.Look, G.Rand(cfg.ScanMin, cfg.ScanMax));
                if (_alert) Say(HushLines);
                else if (Home && G.Chance(0.4f)) Say(s.Suspicion > 0.45f && cfg.SuspectLines.Length > 0 ? cfg.SuspectLines : cfg.ScanLines);
                break;
            case LibTask.Look:
                _sightTo = YawTo(_pos, Layout.PlayerEye);
                want = Sees(Cone);
                if (L.Time < L.Length) break;
                bool walk = Home && !_alert && G.Chance(cfg.WalkChance);
                _alert = false;
                if (walk) Carry(); else ToWork();
                break;
            case LibTask.Carry:
                Ahead(0.55f);
                want = Sees(Cone);
                if (!Walk(cfg.WalkSpeed, dt)) break;
                Begin(LibTask.Shelve, G.Rand(0.8f * cfg.WriteMin, 0.8f * cfg.WriteMax));
                break;
            case LibTask.Shelve:
                _yawTo = _sightTo = 0f;                    // przodem do półki, tyłem do gracza
                _speed = 0f;
                if (L.Time < L.Length) break;
                L.Carried = 0;
                ToWork();
                break;
            case LibTask.Back:
                Ahead(0f);
                want = Sees(Cone);
                if (Walk(cfg.WalkSpeed * 1.1f, dt)) ToWork();
                break;
            case LibTask.Hunt:
                Ahead(1f);
                want = Mathf.Max(0.35f, Sees(Cone));
                if (!Walk(cfg.WalkSpeed * 1.25f, dt)) break;
                Begin(LibTask.Stare, 2.4f);
                Say(StareLines);
                break;
            case LibTask.Stare:
                _yawTo = _sightTo = YawTo(_pos, Layout.PlayerEye);
                want = 1f;
                if (L.Time < L.Length) break;
                L.Noise = Mathf.Min(L.Noise, 0.3f);
                Go(LibTask.Back, LibraryPlan.Post);
                _speed = 0f;
                break;
            case LibTask.Fetch:
                _sightTo = YawTo(_pos, L.Target);
                if (L.Time < 0.45f) { _yawTo = _sightTo; break; }       // najpierw głowa, potem nogi
                want = Sees(FetchCone) * Tunnel(L.Target);
                if (!Walk(cfg.WalkSpeed * 1.15f, dt)) break;
                Begin(LibTask.Pick, Mathf.Max(1.3f, 2.4f - 0.35f * L.Tricks));
                break;
            case LibTask.Pick:
                _yawTo = _sightTo = YawTo(_pos, L.Target);
                _speed = 0f;
                if (_pick >= 0 && L.Time > 0.75f)
                {
                    TakeNear();
                    _pick = -1;
                    Say(new[] { PickLines[Mathf.Clamp(L.Tricks - 1, 0, PickLines.Length - 1)] });
                }
                if (L.Time < L.Length) break;
                if (Next()) break;
                if (L.Tricks >= 2) { _alert = false; Begin(LibTask.Turn, cfg.TurnTime); break; }   // za drugim razem już się rozgląda
                Go(LibTask.Back, LibraryPlan.Post);
                break;
            case LibTask.Mind:
                _sightTo = YawTo(_pos, L.Target);
                _yawTo = Home ? Mathf.LerpAngle(Pi, _sightTo, 0.5f) : _sightTo;
                want = Sees(FetchCone) * Tunnel(L.Target);
                if (L.Time >= L.Length) ToWork();
                break;
            case LibTask.Round:
                Ahead(_pos.Z > 0.4f && _pos.X < 0f ? 1f : 0.35f);
                want = Sees(Cone);
                if (_stareLeft > 0f && _then == LibTask.Round && _step >= _path.Count)
                {
                    _stareLeft -= dt;                      // przystaje przy ławce gracza
                    _speed = 0f;
                    _yawTo = _sightTo = YawTo(_pos, Layout.PlayerEye);
                    want = 1f;
                    break;
                }
                if (Walk(cfg.WalkSpeed * 1.1f, dt)) { if (_then == LibTask.Back) ToWork(); else { _then = LibTask.Back; Go(LibTask.Round, LibraryPlan.Post); LapRight(); } }
                break;
        }
        float rate = L.Task is LibTask.Stamp or LibTask.Shelve ? 5f : 9f;
        L.Sight = Turn(L.Sight, _sightTo, rate, dt);
        L.Yaw = Turn(L.Yaw, _yawTo, 7f, dt);
        _gaze = MeshKit.Damp(_gaze, want, want > _gaze ? 11f : 15f, dt);
    }

    /// Z powrotem z obchodu wraca prawą stroną, przy regałach.
    void LapRight()
    {
        var back = new List<Vector3>();
        LibraryPlan.Route(_pos, new Vector3(1.25f, 0f, 2.95f), _path);
        LibraryPlan.Route(_path[^1], LibraryPlan.Post, back);
        _path.AddRange(back);
        _step = 0;
    }

    /// Wzrok w marszu: przed siebie, a z wagą player także na gracza.
    void Ahead(float player)
    {
        float me = YawTo(_pos, Layout.PlayerEye);
        bool lured = G.S.Smoke > 0.3f && Mathf.Abs(Mathf.Wrap(me - _yawTo, -Pi, Pi)) < 1.4f;
        _sightTo = Mathf.LerpAngle(_yawTo, me, lured ? 1f : player);
    }

    static float Turn(float a, float b, float rate, float dt) => MeshKit.Damp(a, a + Mathf.Wrap(b - a, -Pi, Pi), rate, dt);

    void TickStamp(float dt)
    {
        L.Stamp += dt;
        _stampIn -= dt;
        if (_stampIn > 0f) return;
        _stampIn = G.S.Phase == GamePhase.Playing ? 0.95f : 1.3f;
        L.Stamp = 0f;
        Bus.RaiseStamped();
    }

    void TakeNear()
    {
        for (int i = 0; i < L.Loose.Length; i++)
        {
            ref var b = ref L.Loose[i];
            if (b.Stage is not (BookStage.Lying or BookStage.Falling) || b.Pos.DistanceTo(L.Target) > 1.3f) continue;
            b.Stage = BookStage.Gone;
            L.Carried++;
        }
    }

    /// Leży jeszcze jedna rzucona książka: idzie i po nią.
    bool Next()
    {
        for (int i = 0; i < L.Loose.Length; i++)
        {
            var b = L.Loose[i];
            Vector3 d = b.Pos - Layout.PlayerDesk;
            if (b.Stage != BookStage.Lying || new Vector2(d.X, d.Z).Length() < CloseBy) continue;
            _pick = i;
            L.Target = b.Pos;
            Go(LibTask.Fetch, LibraryPlan.Spot(b.Pos));
            return true;
        }
        return false;
    }

    // ---------- zdarzenia losowe ----------

    /// Można jej przerwać: nie idzie właśnie do gracza ani po książkę.
    public bool Interruptible => G.S.Phase == GamePhase.Playing && L.Task is LibTask.Stamp or LibTask.Tell or LibTask.Turn or LibTask.Look or LibTask.Carry or LibTask.Shelve or LibTask.Back;

    public void Focus(Vector3 point, float seconds, string? line)
    {
        if (G.S.Phase != GamePhase.Playing || L.After || L.Lured || L.Task is LibTask.Catch) return;
        L.Target = point;
        Begin(LibTask.Mind, seconds);
        if (line != null) Bus.RaiseTeacherSaid(line);
    }

    public void MoveFocus(Vector3 point) { if (L.Task == LibTask.Mind) L.Target = point; }

    public void EndFocus() { if (L.Task is LibTask.Mind or LibTask.Round) ToWork(); }

    /// Obchód: przejściem między ławkami do gracza, postój i powrót przy regałach.
    public void Lap()
    {
        if (!Interruptible) return;
        Go(LibTask.Round, LibraryPlan.Spot(Layout.PlayerDesk));
        _path.Add(StarePos);
        _then = LibTask.Round;
        _stareLeft = 1.3f;
        _speed = 0f;
    }

    public void DebugForce(LibTask t)
    {
        switch (t)
        {
            case LibTask.Look: Begin(LibTask.Look, 60f); break;
            case LibTask.Carry: Carry(); break;
            case LibTask.Hunt: Hunt(); break;
            default: Begin(t, 60f); break;
        }
    }

    // ---------- pętla ----------

    void OnPhase(GamePhase from, GamePhase to)
    {
        if (!L.On) return;
        if (to == GamePhase.Playing && from != GamePhase.Paused) { if (L.Task == LibTask.Stamp) Begin(LibTask.Stamp, G.Rand(G.Level.WriteMin, G.Level.WriteMax)); }
        else if (to == GamePhase.Caught)
        {
            float len = LibraryPlan.Route(_pos, CatchPos, _path);
            _path.Add(CatchPos);
            _step = 0;
            _alarm = (len + 1.2f) / (CatchTime - Jolt);
            _said = false;
            Begin(LibTask.Catch, 99f);
        }
        else if (to is GamePhase.Won or GamePhase.TimeUp) Begin(LibTask.Rest, 99f);
    }

    public void Tick(float dt)
    {
        if (!L.On || dt <= 0f) return;
        var s = G.S;
        switch (s.Phase)
        {
            case GamePhase.Playing:
                TickNoise(dt);
                TickTask(dt);
                TickBooks(dt);
                break;
            case GamePhase.Caught:
                TickCatch(dt);
                TickBooks(dt);
                break;
            case GamePhase.Won or GamePhase.TimeUp:
                L.Time += dt;
                _gaze = 0f;
                _sightTo = _yawTo = YawTo(_pos, new Vector3(0f, 0f, 9f));
                L.Sight = Turn(L.Sight, _sightTo, 5f, dt);
                L.Yaw = Turn(L.Yaw, _yawTo, 5f, dt);
                TickBooks(dt);
                break;
            case GamePhase.Intro or GamePhase.Menu:
                TickStamp(dt);
                L.Yaw = L.Sight = Pi;
                _gaze = 0f;
                break;
        }
        Publish();
    }

    void TickCatch(float dt)
    {
        L.Time += dt;
        if (L.Time > Jolt && _step < _path.Count) { _speed = _alarm; Walk(_alarm, dt); }
        bool there = _step >= _path.Count;
        _sightTo = YawTo(_pos, Layout.PlayerEye);
        if (there) _yawTo = _sightTo;
        L.Sight = Turn(L.Sight, _sightTo, 16f, dt);
        L.Yaw = Turn(L.Yaw, _yawTo, 14f, dt);
        _gaze = 1f;
        if (_said || L.Time < CatchTime + 0.3f) return;
        _said = true;
        Bus.RaiseTeacherSaid(G.S.CaughtLine);
    }

    void Publish()
    {
        var s = G.S;
        var was = s.Teacher;
        s.Teacher = L.Task switch
        {
            LibTask.Tell => TeacherState.Pausing,
            LibTask.Turn => TeacherState.Turning,
            LibTask.Look => TeacherState.Scanning,
            LibTask.Carry or LibTask.Back or LibTask.Round => TeacherState.Walking,
            LibTask.Hunt or LibTask.Stare => TeacherState.Investigating,
            LibTask.Fetch or LibTask.Pick or LibTask.Mind => TeacherState.Distracted,
            LibTask.Catch => TeacherState.Catching,
            LibTask.Rest => TeacherState.TurningBack,
            _ => TeacherState.Writing,
        };
        s.Gaze = _gaze < 0.01f ? 0f : Mathf.Clamp(_gaze, 0f, 1f);
        s.TeacherPos = _pos;
        s.TeacherHead = _pos + new Vector3(0f, HeadY, 0f);
        if (was != s.Teacher) Bus.RaiseTeacher(was, s.Teacher);
    }
}
