using System;
using System.Collections.Generic;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Reszta sali: stała obsada, idle, reakcje na nauczyciela i dym, kumpel obok gracza i kapuś.
/// Mechanika (kaszel, kapuś) idzie przez G.Rand; animacja ma własny generator, więc nie rusza losowości gry.
public partial class Students : Node3D, IModule
{
    enum Act { Write, Listen, Sway, Doze, Phone, PenSpin }
    enum SnitchStep { Idle, Tell, Watch, Report }

    const float TellTime = 0.5f, ReportTime = 2.4f, SnitchCooldown = 14f, SeenLimit = 0.7f;
    const float SmokeBad = 0.45f, CoughGap = 6f, CoughTime = 1.2f;
    const int SnitchCol = 1, SnitchRow = 2;

    sealed class Actor
    {
        public StudentModel M = null!;
        public Act[] Habits = Array.Empty<Act>();
        public bool Buddy, Snitch, Music, Low; // Low = nisko nad ławką, nie zasłania tablicy
        public int Seed;
        public Vector3 Pos;
        public float YawToPlayer, Dist;       // stopnie (+ w lewo), metry
        public int Near = 99;                 // kolejność odległości od gracza

        public Act Doing;
        public float T, Dur, Clock;
        public bool Glance; public float GlanceIn;
        public bool Alert, WantAlert; public float Delay, AlertT, Jolt, Relief;
        public float WaveT, WaveGap, CoughT, EndDelay;
    }

    readonly List<Actor> _all = new();
    Actor _buddy = null!, _snitch = null!, _snitchStandIn = null!;
    Random _vis = new(5);
    bool _headless;

    GamePhase _phase = GamePhase.Menu;
    float _phaseT;
    bool _facing;

    // kumpel
    float _thumbWait, _thumbT, _coverT, _hintT, _curiousT;
    bool _covering;

    // kaszel
    float _coughCd, _coughRoll;

    // kapuś
    SnitchStep _step;
    float _stepT, _seen;
    bool _snitchOn, _snitchDebug;

    // ---------- budowa ----------

    public void Build()
    {
        _headless = DisplayServer.GetName() == "headless";
        var c = Palette.Clothes;
        var h = Palette.Hair;
        var k = Palette.Skin;

        Seat(0, 1, new() { Style = StudentHair.Bun, Cut = StudentTop.Pattern, Skin = k[0], Hair = h[5], Top = c[7], Accent = c[5], Trousers = c[1], Bag = c[0], Wide = 0.92f, Tall = 0.97f },
            new[] { Act.Write, Act.Listen, Act.PenSpin, Act.Write }, -0.05f);
        var sleeper = Seat(0, 2, new() { Style = StudentHair.HoodUp, Skin = k[1], Hair = h[4], Top = c[4], Accent = c[5], Trousers = c[6], Bag = c[2], Wide = 0.95f, Tall = 0.92f },
            new[] { Act.Doze, Act.Doze, Act.Phone, Act.Write }, -0.06f);
        sleeper.Low = true;
        Seat(1, 1, new() { Style = StudentHair.Short, Cut = StudentTop.Crew, Skin = k[2], Hair = h[0], Top = c[1], Accent = c[5], Trousers = c[6], Bag = c[3], Tall = 1.03f, BagSide = -1f, BackText = "SESJA TOUR", BackSmall = "STYCZEŃ · CZERWIEC · WRZESIEŃ" },
            new[] { Act.PenSpin, Act.Write, Act.Listen, Act.Phone });
        Seat(2, 0, new() { Style = StudentHair.Short, Cut = StudentTop.Plaid, Skin = k[0], Hair = h[2], Top = c[3], Accent = c[5], Trousers = c[1], Bag = c[6], Wide = 1.2f, Tall = 1.04f, Beard = true },
            new[] { Act.Write, Act.Doze, Act.Listen, Act.Sway });
        var dj = Seat(2, 1, new() { Style = StudentHair.Short, Skin = k[3], Hair = h[4], Top = c[6], Accent = c[2], Trousers = c[1], Bag = c[0], Headphones = true, BagSide = -1f },
            new[] { Act.Sway, Act.Sway, Act.Phone, Act.Write });
        dj.Music = true;
        Seat(2, 2, new() { Style = StudentHair.Curly, Cut = StudentTop.Crew, Skin = k[1], Hair = h[1], Top = c[5], Accent = c[0], Trousers = c[3], Bag = c[1], Tall = 1.02f, Wide = 0.96f, BagSide = -1f },
            new[] { Act.Phone, Act.Listen, Act.Doze, Act.PenSpin });

        _snitchStandIn = Seat(SnitchCol, SnitchRow, new() { Style = StudentHair.Long, Cut = StudentTop.Crew, Skin = k[0], Hair = h[3], Top = c[3], Accent = c[2], Trousers = c[1], Bag = c[7], Wide = 0.93f, Tall = 0.98f },
            new[] { Act.Write, Act.Phone, Act.Listen, Act.Sway });
        _snitch = Seat(SnitchCol, SnitchRow, new() { Style = StudentHair.Slick, Cut = StudentTop.Vest, Skin = k[0], Hair = h[4], Top = new Color("2c3a5a"), Accent = Palette.Paper, Trousers = c[6], Bag = Palette.WoodDark, Wide = 0.93f, Tall = 1.02f, Glasses = true, Brow = 0.8f },
            new[] { Act.Write, Act.Write, Act.Listen });
        _snitch.Snitch = true;

        _buddy = Seat(1, 3, new() { Style = StudentHair.Beanie, Skin = k[1], Hair = h[1], Top = c[0], Accent = c[2], Trousers = c[6], Bag = c[1], Beard = true, Brow = 1.55f, BagSide = -1f, Wide = 1.05f },
            new[] { Act.PenSpin, Act.Listen, Act.Phone, Act.Write });
        _buddy.Buddy = true;

        var byDist = new List<Actor>(_all);
        byDist.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        int near = 0;
        foreach (var a in byDist) if (a != _snitch) a.Near = near++;
        _snitch.Near = _snitchStandIn.Near;

        Bus.Puffed += OnPuffed;
    }

    public override void _ExitTree() => Bus.Puffed -= OnPuffed;

    Actor Seat(int col, int row, StudentLook look, Act[] habits, float shiftX = 0f)
    {
        var pos = new Vector3(Layout.DeskX[col] + shiftX, 0f, Layout.DeskZ[row] + Layout.SeatBehindDesk);
        var m = new StudentModel { Name = $"Student_{col}_{row}_{_all.Count}", Position = pos };
        AddChild(m);
        m.Build(look);
        var a = new Actor { M = m, Habits = habits, Seed = 11 + _all.Count * 7, Pos = pos };
        var d = Layout.PlayerEye - pos;
        a.Dist = new Vector2(d.X, d.Z).Length();
        // siedzący dokładnie przed graczem ogląda się przez prawe ramię, od strony przejścia
        a.YawToPlayer = Mathf.Abs(d.X) < 0.2f ? -172f : YawTo(a, Layout.PlayerEye);
        _all.Add(a);
        return a;
    }

    static float YawTo(Actor a, Vector3 world) => Mathf.RadToDeg(Mathf.Atan2(a.Pos.X - world.X, a.Pos.Z - world.Z));

    float V(float a, float b) => a + (float)_vis.NextDouble() * (b - a);

    public void ResetForLevel(LevelConfig cfg)
    {
        _vis = new Random(100 + cfg.Index);
        _phase = G.S.Phase; _phaseT = 0f; _facing = false;
        _thumbWait = _thumbT = _coverT = _hintT = _curiousT = 0f;
        _covering = false;
        _coughCd = 0f; _coughRoll = 0.8f;

        ShowSnitch(cfg.Snitch);
        _step = SnitchStep.Idle;
        _stepT = G.Rand(7f, 13f);
        _seen = 0f;
        _snitchDebug = false;
        G.S.SnitchWatching = false;

        foreach (var a in _all)
        {
            a.Alert = a.WantAlert = a.Glance = false;
            a.Delay = a.AlertT = a.Jolt = a.Relief = a.WaveT = a.WaveGap = a.CoughT = a.EndDelay = 0f;
            a.Clock = V(0f, 20f);
            Start(a, a.Habits[0]);
            a.T = V(0f, a.Doing == Act.Doze ? 2.5f : 0.6f * a.Dur);
            a.M.ResetPose(a.Seed);
        }
    }

    void ShowSnitch(bool on)
    {
        _snitchOn = on;
        _snitch.M.Visible = on;
        _snitchStandIn.M.Visible = !on;
    }

    /// Do zrzutów testowych: kapuś zaraz się odwróci (0.5 s zapowiedzi, potem 2.6 s patrzenia), także poza Playing.
    public void DebugSnitch()
    {
        if (!_snitchOn) ShowSnitch(true);
        _snitchDebug = true;
        G.S.SnitchWatching = false;
        _seen = 0f;
        Go(SnitchStep.Tell, TellTime);
    }

    // ---------- pętla ----------

    public void Tick(float dt)
    {
        var s = G.S;
        if (s.Phase != _phase) { EnterPhase(s.Phase); _phase = s.Phase; _phaseT = 0f; }
        _phaseT += dt;

        TickCough(dt);
        TickSnitch(dt);
        if (_headless) return;                    // boty liczą tylko mechanikę

        bool facing = s.Teacher is TeacherState.Turning or TeacherState.Scanning or TeacherState.Walking or TeacherState.Investigating or TeacherState.Catching;
        if (facing != _facing)
        {
            _facing = facing;
            foreach (var a in _all)
            {
                a.WantAlert = facing;
                a.Delay = facing
                    ? V(0.05f, 0.30f) + (a.Doing == Act.Doze ? 0.30f : 0f) + (a.Doing == Act.Phone ? 0.08f : 0f)
                    : V(0.35f, 1.3f);
            }
        }
        TickBuddy(dt);
        foreach (var a in _all)
        {
            if (!a.M.Visible) continue;
            Pose(a, dt);
            a.M.Animate(dt);
        }
    }

    void EnterPhase(GamePhase to)
    {
        if (to is not (GamePhase.Caught or GamePhase.TimeUp or GamePhase.Won)) return;
        foreach (var a in _all)
        {
            a.EndDelay = to == GamePhase.TimeUp ? V(0.05f, 0.7f) + (a.Low ? 1.1f : 0f) : V(0.04f, 0.45f) + (a.Low ? 0.25f : 0f);
            a.CoughT = a.WaveT = 0f;
        }
    }

    // ---------- mechanika ----------

    void TickCough(float dt)
    {
        _coughCd -= dt;
        if (_phase != GamePhase.Playing || G.S.Smoke <= SmokeBad) { _coughRoll = 0.8f; return; }
        if (_coughCd > 0f || (_coughRoll -= dt) > 0f) return;
        _coughRoll = 0.5f;
        if (!G.Chance(0.3f)) return;
        _coughCd = CoughGap;
        // kaszle ktoś z trójki najbliższych
        int who = _vis.Next(3);
        if (_step != SnitchStep.Idle && who == _snitch.Near) who = 0;
        foreach (var a in _all) if (a.Near == who) a.CoughT = CoughTime;
        Bus.RaiseCoughed(false);
        Bus.RaiseNoise(0.35f, "student");
    }

    void Go(SnitchStep step, float time) { _step = step; _stepT = time; }

    void TickSnitch(float dt)
    {
        var s = G.S;
        if (!_snitchOn || (_phase != GamePhase.Playing && !_snitchDebug))
        {
            s.SnitchWatching = false;
            if (_step != SnitchStep.Idle) Go(SnitchStep.Idle, G.Rand(7f, 13f));
            return;
        }
        _stepT -= dt;
        switch (_step)
        {
            case SnitchStep.Idle:
                if (_stepT <= 0f) Go(SnitchStep.Tell, TellTime);
                break;
            case SnitchStep.Tell:
                if (_stepT > 0f) break;
                Go(SnitchStep.Watch, _snitchDebug ? 2.6f : G.Rand(1.6f, 2.6f));
                _seen = 0f;
                s.SnitchWatching = true;
                break;
            case SnitchStep.Watch:
                if (_phase == GamePhase.Playing && ((s.VapeRaise > 0.4f && s.Duck < 0.5f) || s.Smoke > 0.4f)) _seen += dt;
                if (_seen >= SeenLimit)
                {
                    Go(SnitchStep.Report, ReportTime);
                    s.SnitchWatching = false;
                    _snitchDebug = false;
                    Bus.RaiseStudentSaid("Proszę pana, a on...");
                    Bus.RaiseNoise(1f, "snitch");
                }
                else if (_stepT <= 0f)
                {
                    Go(SnitchStep.Idle, G.Rand(7f, 13f));
                    s.SnitchWatching = false;
                    _snitchDebug = false;
                }
                break;
            case SnitchStep.Report:
                if (_stepT <= 0f) Go(SnitchStep.Idle, SnitchCooldown);
                break;
        }
    }

    void OnPuffed(float mass, float cloud)
    {
        if (G.S.Phase == GamePhase.Playing && mass > 0.3f) _thumbWait = 5f;
    }

    // ---------- wybór pozy ----------

    void Start(Actor a, Act act)
    {
        a.Doing = act;
        a.T = 0f;
        a.Dur = act switch
        {
            Act.Doze => V(8f, 13f),
            Act.Write => V(5f, 10f),
            Act.PenSpin => V(4f, 7f),
            _ => V(5f, 9f),
        };
        a.Glance = false;
        a.GlanceIn = V(1.2f, 3f);
    }

    void NextAct(Actor a)
    {
        var next = a.Habits[_vis.Next(a.Habits.Length)];
        if (next == a.Doing) next = a.Habits[_vis.Next(a.Habits.Length)];
        Start(a, next);
    }

    void Pose(Actor a, float dt)
    {
        var m = a.M;
        a.Clock += dt;
        a.T += dt;
        a.Jolt = Mathf.Max(0f, a.Jolt - dt);
        a.Relief = Mathf.Max(0f, a.Relief - dt);
        a.CoughT = Mathf.Max(0f, a.CoughT - dt);
        if ((a.GlanceIn -= dt) <= 0f)
        {
            a.Glance = !a.Glance;
            a.GlanceIn = a.Glance ? V(0.8f, 1.6f) : V(2f, 4.5f);
        }
        if (a.Alert != a.WantAlert && (a.Delay -= dt) <= 0f)
        {
            a.Alert = a.WantAlert;
            a.AlertT = 0f;
            if (a.Alert) a.Jolt = a.Doing == Act.Doze ? 0.75f : 0f;
            else { a.Relief = 0.9f; NextAct(a); }
        }
        if (a.Alert) a.AlertT += dt;

        m.Neutral();
        bool crouch = a.Low;
        if (_phase == GamePhase.Caught && _phaseT > a.EndDelay) { Stare(a); crouch = false; }
        else if (_phase == GamePhase.TimeUp && _phaseT > a.EndDelay) { Pack(a, _phaseT - a.EndDelay); crouch = false; }
        else if (_phase == GamePhase.Won && a.Buddy) Applaud(a);
        else if (a.Snitch && _step != SnitchStep.Idle) SnitchPose(a);
        else if (a.CoughT > 0f) Cough(a, CoughTime - a.CoughT);
        else if (a.Buddy && BuddyPose(a)) { }
        else if (a.Jolt > 0f) Startle(a, 0.75f - a.Jolt);
        else if (a.Alert) Pretend(a);
        else if (Wave(a, dt)) { }
        else if (a.Relief > 0f) Sigh(a);
        else if (Idle(a)) crouch = false;

        if (a.Snitch) m.Put(Ch.Lean, Mathf.Min(m.Aim(Ch.Lean), 6f));
        if (crouch) Crouch(m);
    }

    /// Głowa i tułów w stronę yaw (stopnie, + w lewo); czego szyja nie dociągnie, dociągają źrenice.
    static void Turn(StudentModel m, float yaw, float pitch, float share = 0.3f)
    {
        float twist = Mathf.Clamp(yaw * share, -62f, 62f), look = Mathf.Clamp(yaw, twist - 84f, twist + 84f);
        m.Put(Ch.Twist, twist);
        m.Put(Ch.LookYaw, look);
        m.Put(Ch.LookPitch, pitch);
        m.Put(Ch.PupX, Mathf.Clamp((look - yaw) / 20f, -1f, 1f));
    }

    static void Spring(StudentModel m, float omega, float zeta) { m.Omega = omega; m.Zeta = zeta; }

    static float TeacherYaw(Actor a) => Mathf.Clamp(YawTo(a, G.S.TeacherHead), -65f, 65f);

    /// Niska osoba przed graczem: mocno pochylona i odsunięta w stronę okna, czubek głowy pod dolną krawędzią tablicy.
    static void Crouch(StudentModel m)
    {
        m.Put(Ch.Lean, Mathf.Clamp(38f + 0.5f * m.Aim(Ch.Lean), 40f, 52f));
        m.Put(Ch.Side, m.Aim(Ch.Side) + 6f);
        m.Put(Ch.LookPitch, Mathf.Max(m.Aim(Ch.LookPitch), 10f));
        m.Put(Ch.Sink, 0.01f);
        if (m.Aim(Ch.LY) is > 0.76f and < 0.82f) m.Put(Ch.LZ, m.Aim(Ch.LZ) - 0.09f);
        if (m.Aim(Ch.RY) is > 0.76f and < 0.82f) m.Put(Ch.RZ, m.Aim(Ch.RZ) - 0.09f);
    }

    // ---------- idle ----------

    /// Zwraca true, gdy poza ma własne pochylenie i nie wolno jej poprawiać (śpioch na ławce).
    bool Idle(Actor a)
    {
        if (a.T > a.Dur) NextAct(a);
        var m = a.M;
        switch (a.Doing)
        {
            case Act.Write:
                Writing(a, 1f);
                if (a.Glance) Turn(m, TeacherYaw(a), -4f, 0.15f);
                break;

            case Act.Listen:
                if (a.Snitch)
                {
                    // wzorowo: dłonie splecione, potakuje
                    Turn(m, TeacherYaw(a), -3f + 5f * Mathf.Max(0f, Mathf.Sin(a.Clock * 4.5f)) * (a.Glance ? 1f : 0f), 0.1f);
                    m.HandL(new Vector3(-0.03f, 0.786f, -0.44f), new Vector3(-4f, -62f, 0f), 0.4f);
                    m.HandR(new Vector3(0.04f, 0.800f, -0.44f), new Vector3(-4f, 62f, 0f), 0.4f);
                    m.Pen = false;
                    m.Face(0.35f, 0f, 0.35f);
                    break;
                }
                // broda na dłoni, wzrok w tablicę albo w okno
                m.Put(Ch.Lean, 29f);
                Turn(m, a.Glance && a.Pos.X < -2f ? 58f : TeacherYaw(a) * 0.8f, 2f, 0.1f);
                m.Put(Ch.LookRoll, 9f);
                m.HandL(m.HeadPoint(new Vector3(-0.090f, -0.150f, -0.045f)), new Vector3(82f, m.Now(Ch.LookYaw) - 78f, 0f), 0.35f);
                m.AddR = new Vector3(0f, 0.012f * Mathf.Max(0f, Mathf.Sin(a.Clock * 9f)), 0f);
                m.Face(-0.15f, 0f, 0f, -0.1f, 0.62f);
                break;

            case Act.Sway:
                Sway(a);
                break;

            case Act.Doze:
                if (a.T > a.Dur - 1.5f)
                {
                    Startle(a, a.T - (a.Dur - 1.5f));
                    break;
                }
                if (a.Low) { SleepOnDesk(a); return true; }
                Doze(a);
                break;

            case Act.Phone:
                m.Put(Ch.Lean, 17f);
                m.Put(Ch.LookPitch, 52f);
                m.Put(Ch.LookYaw, 6f);
                m.Phone = true; m.Pen = false;
                m.HandL(new Vector3(-0.03f, 0.655f, -0.150f), new Vector3(28f, -14f, 180f), 0.35f);
                m.HandR(new Vector3(0.085f, 0.650f, -0.165f), new Vector3(24f, 26f, 60f), 0.8f);
                m.AddR = new Vector3(0f, 0f, 0.014f * Mathf.Max(0f, Mathf.Sin(a.Clock * 7f)) * Mathf.Max(0f, Mathf.Sin(a.Clock * 1.1f)));
                m.Face(a.Glance ? 0.8f : 0.05f, 0f, a.Glance ? 0.5f : 0f, 0f, 0.8f);
                if (a.Glance) m.AddLean = 1.6f * Mathf.Sin(a.Clock * 17f);       // cichy chichot
                break;

            case Act.PenSpin:
            {
                float beat = Mathf.PosMod(a.Clock, 1.25f), k = Mathf.Clamp(beat / 0.7f, 0f, 1f);
                Turn(m, TeacherYaw(a), a.Glance ? 26f : 0f, 0.15f);
                m.Put(Ch.Lean, 3f);
                m.HandR(new Vector3(0.19f, 0.905f, -0.33f), new Vector3(22f, 18f, 0f), 0.45f);
                m.PenSpin = 0.001f + 720f * k * k * (3f - 2f * k);
                m.AddR = new Vector3(0f, 0.018f * Mathf.Sin(k * Mathf.Pi), 0f);
                m.Face(0.1f, 0f, 0f, 0f, 0.72f);
                break;
            }
        }
        return false;
    }

    static void Writing(Actor a, float speed)
    {
        var m = a.M;
        float c = a.Clock * speed, line = Mathf.PosMod(c * 0.42f, 1f);
        float sweep = line < 0.88f ? line / 0.88f : 1f - (line - 0.88f) / 0.12f;
        m.Put(Ch.Lean, 14f);
        m.Put(Ch.LookYaw, 4f - 8f * sweep);
        m.Put(Ch.LookPitch, 32f);
        m.Put(Ch.LookRoll, 4f);
        m.HandL(new Vector3(-0.15f, 0.786f, -0.46f), new Vector3(-4f, -34f, 0f));
        m.HandR(new Vector3(0.02f + 0.13f * sweep, 0.788f, -0.44f), new Vector3(-6f, 24f, 0f), 0.75f);
        m.AddR = new Vector3(0.0045f * Mathf.Sin(c * 23f), 0.004f * Mathf.Abs(Mathf.Sin(c * 11f)), 0.006f * Mathf.Cos(c * 17f));
        m.Face(-0.05f, 0f, -0.1f, 0.15f, 0.8f);
    }

    static void Sway(Actor a)
    {
        var m = a.M;
        float w = a.Clock * (a.Music ? 6.6f : 2.3f);     // w słuchawkach do rytmu, reszta buja się w przód i w tył
        if (a.Music)
        {
            m.Put(Ch.Side, 5f * Mathf.Sin(w * 0.5f));
            m.Put(Ch.LookRoll, 9f * Mathf.Sin(w * 0.5f + 0.5f));
            m.Put(Ch.LookPitch, 8f);
            m.AddPitch = 7f * Mathf.Abs(Mathf.Sin(w * 0.5f));
            m.Put(Ch.Lean, 5f);
            m.AddR = new Vector3(0f, 0.022f * Mathf.Max(0f, Mathf.Sin(w)), 0f);
            m.AddL = new Vector3(0f, 0.016f * Mathf.Max(0f, Mathf.Sin(w * 0.5f + 1f)), 0f);
            m.Face(0.35f, 0f, 0.3f, 0f, a.Glance ? 0.05f : 0.6f);
        }
        else
        {
            m.Put(Ch.Lean, 4f + 9f * Mathf.Sin(w));
            m.Put(Ch.LookPitch, 4f - 5f * Mathf.Sin(w - 0.5f));
            m.Put(Ch.LookYaw, TeacherYaw(a) * 0.6f);
            m.Face(-0.1f, 0f, 0f, 0f, 0.7f);
        }
    }

    static void Doze(Actor a)
    {
        var m = a.M;
        float k = Mathf.Clamp(a.T / (a.Dur - 1.5f), 0f, 1f);
        // głowa opada falami: kiwnięcie, próba ratunku, niżej
        float nod = Mathf.PosMod(a.T, 1.7f) / 1.7f, saw = nod < 0.75f ? nod / 0.75f : 1f - (nod - 0.75f) / 0.25f;
        float drop = Mathf.Clamp(k * k * 0.85f + 0.28f * saw * (1f - 0.7f * k), 0f, 1f);
        Spring(m, 5f, 0.9f);
        m.Put(Ch.Lean, 7f + 13f * drop);
        m.Put(Ch.LookPitch, 8f + 58f * drop);
        m.Put(Ch.LookRoll, 16f * drop * (a.Seed % 2 == 0 ? 1f : -1f));
        m.Put(Ch.Sink, 0.02f * k);
        m.HandR(new Vector3(0.16f, 0.788f, -0.38f), new Vector3(-4f, 12f, 0f), 0.4f);
        m.Face(-0.1f, 0.25f * k, 0.3f * saw * (1f - k), -0.3f, Mathf.Lerp(0.65f, 0.03f, Mathf.Clamp(k * 1.8f, 0f, 1f)) + 0.2f * (1f - saw) * (1f - k));
    }

    static void SleepOnDesk(Actor a)
    {
        var m = a.M;
        Spring(m, 5f, 1f);
        m.Pen = false;
        m.Put(Ch.Lean, 48f);
        m.Put(Ch.Side, 5f);
        m.Put(Ch.LookPitch, 64f);
        m.Put(Ch.LookYaw, 26f);
        m.Put(Ch.LookRoll, 18f);
        m.HandL(new Vector3(0.10f, 0.792f, -0.50f), new Vector3(0f, -82f, 0f), 0.2f);
        m.HandR(new Vector3(-0.10f, 0.804f, -0.56f), new Vector3(0f, 80f, 0f), 0.2f);
        m.AddLean = 1.3f * Mathf.Sin(a.Clock * 1.6f);
        m.Face(0.1f, 0.2f, 0f, -0.2f, 0.03f);
    }

    /// Nagłe przebudzenie: wyrzut w górę z przestrzałem, potem czujne rozglądanie.
    static void Startle(Actor a, float t)
    {
        var m = a.M;
        Spring(m, t < 0.4f ? 22f : 13f, 0.42f);
        m.Put(Ch.Lean, -3f);
        m.Put(Ch.LookPitch, t < 0.3f ? -14f : 2f);
        m.Put(Ch.LookYaw, t < 0.35f ? 0f : 30f * Mathf.Sin((t - 0.35f) * 8f));
        m.HandL(new Vector3(-0.20f, 0.788f, -0.42f), new Vector3(0f, -4f, 0f), 0f);
        m.HandR(new Vector3(0.20f, 0.788f, -0.42f), new Vector3(0f, 4f, 0f), 0.4f);
        m.Face(-0.3f, t < 0.5f ? 0.45f : 0.1f, 1f, -0.4f, 1.28f);
    }

    static void Sigh(Actor a)
    {
        var m = a.M;
        Spring(m, 7f, 0.7f);
        m.Put(Ch.Lean, -2f);
        m.Put(Ch.Sink, 0.018f);
        m.Put(Ch.LookPitch, 6f);
        m.Put(Ch.LookRoll, a.Seed % 2 == 0 ? 7f : -7f);
        m.Face(0.2f, 0.3f, 0.2f, -0.4f, 0.45f);
    }

    /// Nauczyciel patrzy: plecy proste, gorliwe notowanie, tylko źrenice sprawdzają, co się dzieje.
    static void Pretend(Actor a)
    {
        var m = a.M;
        float t = a.AlertT;
        Writing(a, 1.7f);
        Spring(m, t < 0.5f ? 20f : 11f, t < 0.5f ? 0.5f : 0.8f);
        if (t < 0.09f)
        {
            m.Put(Ch.Lean, 19f);                           // krótki zamach w dół przed wyprostem
            m.Face(-0.2f, 0.1f, 1f, 0f, 1.25f);
            return;
        }
        m.Put(Ch.Lean, 4f);
        m.Put(Ch.LookPitch, 23f);
        m.Put(Ch.LookRoll, 0f);
        bool peek = a.Glance || t < 0.5f;
        m.Put(Ch.PupY, peek ? 1f : -0.3f);
        m.Put(Ch.PupX, peek ? Mathf.Clamp(-YawTo(a, G.S.TeacherHead) / 40f, -1f, 1f) : 0f);
        m.Face((a.Seed / 7 % 3) switch { 0 => 0.3f, 1 => -0.35f, _ => 0f }, 0f, peek ? 0.9f : 0.3f, -0.15f, peek ? 1.1f : 0.85f);
    }

    // ---------- dym ----------

    bool Wave(Actor a, float dt)
    {
        if (a.WaveT > 0f) a.WaveT -= dt;
        else
        {
            a.WaveGap -= dt;
            float limit = SmokeBad + 0.12f * Mathf.Max(0, a.Near - 1);
            if (a.Near > 3 || a.WaveGap > 0f || G.S.Smoke <= limit) return false;
            a.WaveT = V(1.5f, 2.4f);
            a.WaveGap = V(0.8f, 2.6f);
        }
        var m = a.M;
        // ucieka głową od dymu i macha dłonią przed nosem
        float away = -Mathf.Sign(a.YawToPlayer);
        Spring(m, 11f, 0.7f);
        m.Pen = false;
        m.Put(Ch.Lean, 5f);
        m.Put(Ch.Side, away * 4f);
        m.Put(Ch.LookYaw, away * 16f);
        m.Put(Ch.LookPitch, 4f);
        m.Put(Ch.LookRoll, away * 9f);
        float yaw = m.Now(Ch.LookYaw), rad = Mathf.DegToRad(yaw), sway = 0.055f * Mathf.Sin(a.Clock * 24f);
        m.HandR(m.HeadPoint(new Vector3(0.02f, -0.095f, -0.205f)), new Vector3(78f, yaw, 180f), 0.05f);
        m.AddR = new Vector3(Mathf.Cos(rad) * sway, 0f, -Mathf.Sin(rad) * sway);
        m.Face(-0.8f, 0f, -0.3f, 0.7f, 0.45f);
        return true;
    }

    static void Cough(Actor a, float t)
    {
        var m = a.M;
        float hit = t < 0.12f ? 0f : Mathf.Exp(-7f * Mathf.PosMod(t - 0.12f, 0.34f));    // trzy kaszlnięcia
        Spring(m, 15f, 0.6f);
        m.Pen = false;
        m.Put(Ch.Lean, t < 0.12f ? -3f : 13f);
        m.Put(Ch.LookPitch, t < 0.12f ? -10f : 22f);
        m.AddLean = 7f * hit;
        m.AddPitch = 10f * hit;
        m.HandR(m.HeadPoint(new Vector3(0.045f, -0.125f, -0.165f)), new Vector3(52f, m.Now(Ch.LookYaw) + 58f, 0f), 1f);
        m.Face(-0.4f, 0.25f + 0.6f * hit, -0.2f, 0.4f, 0.05f);
    }

    // ---------- kumpel ----------

    void TickBuddy(float dt)
    {
        var s = G.S;
        bool play = _phase == GamePhase.Playing;
        // źle: zasłania twarz, z histerezą i minimalnym czasem
        _coverT -= dt;
        if (play && s.Suspicion > 0.62f) { if (!_covering) _coverT = 1.1f; _covering = true; }
        else if (!play || (s.Suspicion < 0.45f && _coverT <= 0f)) _covering = false;

        _hintT = play && s.Teacher == TeacherState.Pausing ? _hintT + dt : 0f;

        _thumbWait -= dt;
        _thumbT -= dt;
        if (_thumbWait > 0f && _thumbT <= 0f && play && !_facing && _hintT <= 0f && !_covering) { _thumbT = 1.8f; _thumbWait = 0f; }

        _curiousT = play && !_facing && (s.VapeRaise > 0.5f || s.Exhaling) ? _curiousT + dt : 0f;
    }

    bool BuddyPose(Actor a)
    {
        var m = a.M;
        if (_covering) { CoverFace(a); return true; }
        if (_hintT > 0f) { Hint(a); return true; }
        if (_facing) return false;
        if (_thumbT > 0f) { ThumbUp(a, 1.8f - _thumbT); return true; }
        if (_curiousT > 0.2f)
        {
            // kibicuje: raz na gracza, raz na tablicę
            bool check = Mathf.PosMod(_curiousT, 1.9f) > 1.4f;
            Turn(m, check ? TeacherYaw(a) : a.YawToPlayer, 0f, 0.28f);
            m.Face(check ? 0f : 0.45f, 0f, check ? 0.2f : 0.9f, 0f, 1.1f);
            return true;
        }
        return false;
    }

    /// Obie dłonie na twarzy, głowa kręci "nie", potem jedno oko między palcami.
    static void CoverFace(Actor a)
    {
        var m = a.M;
        bool peek = Mathf.PosMod(a.Clock, 2.6f) > 1.5f;
        Spring(m, 14f, 0.65f);
        m.Pen = false;
        m.Put(Ch.Lean, 10f);
        Turn(m, a.YawToPlayer * 0.78f, 16f, 0.25f);
        m.AddYaw = peek ? 0f : 7f * Mathf.Sin(a.Clock * 9f);
        float yaw = m.Now(Ch.LookYaw) + m.AddYaw;
        m.HandL(m.HeadPoint(new Vector3(-0.040f, peek ? -0.135f : -0.085f, -0.150f)), new Vector3(86f, yaw, 176f), 0.05f);
        m.HandR(m.HeadPoint(new Vector3(0.040f, -0.085f, -0.158f)), new Vector3(86f, yaw, 184f), 0.05f);
        m.Face(-0.9f, 0.1f, 0.6f, -0.9f, peek ? 1.2f : 0.05f);
        m.Put(Ch.PupX, peek ? -0.6f : 0f);
    }

    /// Kreda ucichła: twarz do gracza, wzrok i broda skaczą w stronę tablicy.
    void Hint(Actor a)
    {
        var m = a.M;
        float jab = _hintT < 0.16f ? 0f : Mathf.Abs(Mathf.Sin((_hintT - 0.16f) * Mathf.Pi / 0.36f));
        Spring(m, 19f, 0.6f);
        Turn(m, a.YawToPlayer * 0.70f - 34f * jab, 2f + 5f * jab, 0.3f);
        m.Put(Ch.LookRoll, -9f * jab);
        m.Put(Ch.PupX, 0.25f + 0.75f * jab);
        m.Put(Ch.PupY, 0.2f);
        m.Face(-0.25f, 0.18f, 1f, -0.2f, 1.25f);
    }

    static void ThumbUp(Actor a, float t)
    {
        var m = a.M;
        bool both = G.S.Combo >= 3;
        float pump = 0.030f * Mathf.Sin(Mathf.Max(0f, t - 0.25f) * 13f) * Mathf.Exp(-2.2f * t);
        Spring(m, 15f, 0.5f);
        Turn(m, a.YawToPlayer, 0f, 0.28f);
        m.Put(Ch.LookRoll, 6f);
        m.HandL(new Vector3(-0.40f, 1.045f, -0.10f), new Vector3(8f, a.YawToPlayer, 90f), 2f);
        m.AddL = new Vector3(0f, pump, 0f);
        if (both)
        {
            m.Pen = false;
            m.HandR(new Vector3(-0.27f, 1.075f, -0.27f), new Vector3(8f, a.YawToPlayer, -90f), 2f);
            m.AddR = new Vector3(0f, -pump, 0f);
        }
        m.Face(1f, both ? 0.45f : 0.12f, 0.9f);
        m.Put(Ch.Wink, t > 0.55f && t < 0.95f ? 1f : 0f);
    }

    /// Wygrana: małe, ciche brawa pod brodą, z zerkaniem na prowadzącego.
    void Applaud(Actor a)
    {
        var m = a.M;
        float t = _phaseT;
        bool check = Mathf.PosMod(t, 3.4f) > 2.7f;
        Spring(m, 11f, 0.65f);
        m.Pen = false;
        Turn(m, check ? TeacherYaw(a) : a.YawToPlayer, check ? 0f : 4f, 0.3f);
        float gap = check ? 0.018f : 0.020f + 0.038f * (0.5f + 0.5f * Mathf.Cos(t * 19f));
        float ease = Mathf.Clamp(t * 2.5f, 0f, 1f), rad = Mathf.DegToRad(m.Now(Ch.Twist));
        var mid = new Vector3(-0.11f, 0.93f, -0.27f);
        var side = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
        float yaw = m.Now(Ch.Twist);
        m.HandL(mid - side * 0.045f, new Vector3(48f, yaw - 8f, 90f), 0.05f);
        m.HandR(mid + side * 0.045f, new Vector3(48f, yaw + 8f, -90f), 0.05f);
        m.AddL = side * (0.045f - gap) * ease;
        m.AddR = -m.AddL;
        m.Face(1f, 0.15f, check ? 0.2f : 0.8f, 0f, check ? 1.1f : 0.75f);
    }

    // ---------- kapuś ----------

    void SnitchPose(Actor a)
    {
        var m = a.M;
        float yaw = a.YawToPlayer;
        switch (_step)
        {
            case SnitchStep.Tell:
            {
                // zapowiedź: najpierw źrenice, potem powolny obrót głowy
                float k = 1f - Mathf.Clamp(_stepT / TellTime, 0f, 1f);
                Spring(m, 11f, 0.9f);
                Turn(m, yaw * (0.10f + 0.45f * k * k), 6f, 0.2f);
                m.Put(Ch.PupX, -1f);
                m.Face(-0.15f, 0f, 0.1f, 0.35f, Mathf.Lerp(0.95f, 0.6f, k));
                break;
            }
            case SnitchStep.Watch:
            {
                bool caught = _seen > 0.05f;
                Spring(m, 15f, 0.62f);
                Turn(m, yaw, 3f, 0.42f);
                OverChair(a, yaw);
                m.Glint = 0.55f + 0.45f * Mathf.Sin(a.Clock * 5f);
                if (caught) m.Face(0.5f, 0.35f * Mathf.Min(1f, _seen / SeenLimit), 1f, 0f, 1.25f);
                else m.Face(-0.3f, 0f, -0.2f, 0.6f, 0.58f);
                break;
            }
            case SnitchStep.Report:
            {
                float t = ReportTime - _stepT;
                Spring(m, 15f, 0.5f);
                Turn(m, TeacherYaw(a), -8f, 0.2f);
                m.Put(Ch.Lean, -2f);
                m.Put(Ch.Sink, -0.035f);
                m.Put(Ch.Side, 6f);
                m.Pen = false;
                m.HandR(new Vector3(0.23f, 1.42f, -0.02f), new Vector3(86f, 0f, 0f), 0f);
                m.AddR = new Vector3(0.028f * Mathf.Sin(t * 17f), 0.012f * Mathf.Abs(Mathf.Sin(t * 8.5f)), 0f);
                m.HandL(new Vector3(-0.47f, 0.93f, 0.24f), new Vector3(6f, yaw, 90f), 0.1f);   // drugą ręką wskazuje za siebie
                m.Face(0.6f, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(t * 13f)), 0.9f, 0f, 1.1f);
                m.Glint = Mathf.Clamp(1.5f - 2f * t, 0f, 1f);
                break;
            }
        }
    }

    /// Obrót przez ramię: ręka po stronie obrotu zwisa przez oparcie krzesła, druga zostaje na ławce.
    static void OverChair(Actor a, float yaw)
    {
        var m = a.M;
        if (yaw > 0f) m.HandL(new Vector3(-0.37f, 0.70f, 0.30f), new Vector3(-72f, 20f, 0f), 0.35f);
        else { m.HandR(new Vector3(0.37f, 0.70f, 0.30f), new Vector3(-72f, -20f, 0f), 0.35f); m.Pen = false; }
    }

    // ---------- zakończenia ----------

    /// Złapany: cała sala patrzy na gracza, każdy po swojemu.
    void Stare(Actor a)
    {
        var m = a.M;
        float t = _phaseT - a.EndDelay;
        Spring(m, t < 0.8f ? 12f : 7f, 0.62f);
        Turn(m, a.YawToPlayer, 2f, Mathf.Abs(a.YawToPlayer) > 100f ? 0.5f : 0.32f);
        m.Put(Ch.Lean, a.Low ? 14f : 2f);
        if (Mathf.Abs(a.YawToPlayer) > 100f) OverChair(a, a.YawToPlayer);
        if (a.Buddy)
        {
            // dłoń na czole i powolne kręcenie głową
            m.Pen = false;
            m.AddYaw = 6f * Mathf.Sin(t * 3.2f);
            m.Put(Ch.LookPitch, 14f);
            m.HandR(m.HeadPoint(new Vector3(0.055f, -0.045f, -0.150f)), new Vector3(80f, m.Now(Ch.LookYaw) + m.AddYaw + 28f, 180f), 0.1f);
            m.Face(-0.8f, 0f, 0.8f, -0.9f, 0.9f);
        }
        else if (a.Snitch)
        {
            m.Face(1f, 0f, 0.4f, 0.2f, 0.65f);
            m.Glint = 0.8f;
        }
        else switch (a.Seed / 7 % 3)
        {
            case 0: m.Face(-0.2f, 0.75f, 1f, -0.2f, 1.28f); break;
            case 1: m.Face(0.8f, 0f, 0.5f, 0f, 0.85f); break;
            default: m.Face(-0.7f, 0.1f, 0.6f, -0.9f, 1f); break;
        }
    }

    /// Dzwonek: zeszyt do plecaka, plecak na kolana, wzrok na drzwi.
    static void Pack(Actor a, float t)
    {
        var m = a.M;
        if (a.Low)
        {
            if (t < 0.8f) { Startle(a, t); return; }
            t -= 0.8f;
        }
        float bs = m.BagSide;
        m.Pen = false;
        Spring(m, 10f, 0.7f);
        if (t < 0.45f)
        {
            m.HandL(new Vector3(-0.14f, 0.788f, -0.50f), new Vector3(-6f, -20f, 0f), 0.3f);
            m.HandR(new Vector3(0.18f, 0.788f, -0.50f), new Vector3(-6f, 20f, 0f), 0.3f);
            m.Put(Ch.LookPitch, 30f);
            m.Face(0.3f, 0f, 0.6f);
        }
        else if (t < 1.8f)
        {
            bool inside = t > 1.3f;
            m.Notebook = inside ? StudentModel.Book.Gone : StudentModel.Book.Held;
            m.Put(Ch.Lean, 12f);
            m.Put(Ch.Side, -bs * 19f);
            m.Put(Ch.LookYaw, -bs * 52f);
            m.Put(Ch.LookPitch, 44f);
            var p = new Vector3(bs * 0.42f, inside ? 0.44f : 0.56f, 0.04f);
            var rot = new Vector3(-70f, -bs * 10f, 0f);
            if (bs < 0f) { m.HandL(p, rot, 0.4f); if (inside) m.AddL = Rummage(a); }
            else { m.HandR(p, rot, 0.4f); if (inside) m.AddR = Rummage(a); }
            m.Face(-0.1f, 0f, 0f, 0.2f, 0.8f);
        }
        else
        {
            bool hold = t > 2.4f;
            m.Notebook = StudentModel.Book.Gone;
            m.BagLift = 1f;
            m.Put(Ch.Lean, hold ? 1f : 7f);
            m.Put(Ch.LookPitch, hold ? -2f : 24f);
            // drzwi są po prawej z przodu; co jakiś czas zerknięcie na prowadzącego
            m.Put(Ch.LookYaw, !hold ? 0f : a.Glance ? TeacherYaw(a) : Mathf.Clamp(YawTo(a, new Vector3(Layout.HalfW, 1.2f, -3.8f)), -75f, 30f));
            m.HandL(new Vector3(0.03f, 0.83f, -0.315f), new Vector3(0f, -78f, 0f), 0.2f);
            m.HandR(new Vector3(-0.03f, 0.79f, -0.325f), new Vector3(0f, 78f, 0f), 0.2f);
            if (hold) m.AddLean = 0.8f * Mathf.Sin(a.Clock * 11f);            // noga chodzi ze zniecierpliwienia
            m.Face(0.45f, 0f, 0.5f);
        }
    }

    static Vector3 Rummage(Actor a) => new(0.018f * Mathf.Sin(a.Clock * 15f), 0.022f * Mathf.Sin(a.Clock * 19f), 0f);
}
