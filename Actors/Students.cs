using System;
using System.Collections.Generic;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Reszta sali: stała obsada, idle, reakcje na nauczyciela i dym, kumpel obok gracza, kapuś, spóźnieni i zdarzenia losowe.
/// Mechanika (kaszel, kapuś) idzie przez G.Rand; animacja ma własny generator, więc nie rusza losowości gry.
public partial class Students : Node3D, IModule
{
    enum Act { Write, Listen, Sway, Doze, Phone, PenSpin }
    enum SnitchStep { Idle, Tell, Watch, Report, Stunned, Dazed }
    /// Co zajmuje salę oprócz prowadzącego. Każdy przejmuje się tym z własnym opóźnieniem (Actor.Mood).
    enum Eyes { None, Point, Late, Phone, Question, Radio, Quiz, Ask, Guest }

    const float TellTime = 0.5f, ReportTime = 2.4f, SnitchCooldown = 14f, SeenLimit = 0.7f;
    const float SmokeBad = 0.45f, CoughGap = 6f, CoughTime = 1.2f;
    const int SnitchCol = 1, SnitchRow = 2;
    const float DazeTime = 4f, HitTime = 2.1f;
    const float HeadHit = 0.20f, ChestHit = 0.19f;                    // promienie trafienia, głowa z zapasem dla gracza
    const float LateWalk = 5.6f, LateSit = 0.9f, LateStride = 0.31f;  // spóźniony: droga i siadanie w sekundach, pół kroku w metrach

    // trasy spóźnionych od drzwi: wokół biurka, przy prawej ścianie albo przed pierwszym rzędem
    static readonly Vector3[] RouteBack = { new(4.25f, 0f, -4f), new(3.72f, 0f, -3.98f), new(3.66f, 0f, -2.9f), new(3.56f, 0f, 3.70f), new(3.14f, 0f, 4.05f) };
    static readonly Vector3[] RouteFront = { new(4.25f, 0f, -4f), new(3.72f, 0f, -3.98f), new(3.68f, 0f, -2.8f), new(3.1f, 0f, -2.28f), new(-0.9f, 0f, -2.28f), new(-1.24f, 0f, -1.9f), new(-1.28f, 0f, -1f), new(-1.86f, 0f, -0.75f) };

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

        public Eyes Mood, NextMood; public float MoodIn, MoodT;
        public bool Points, Screen, Groggy;   // pokazuje palcem; po ciemku ma telefon; budzi go dopiero dzwonek
        public int Yawn = -1;                 // miejsce w fali ziewania, -1 = nie ziewa
        public float HitT;                    // właśnie oberwał kulką
        public bool Late, Walk; public float WalkT, WalkD, WalkYaw;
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
    float _stunT, _stunSay;                             // sekundy od trafienia

    // zdarzenia losowe
    Actor[] _readerCast = Array.Empty<Actor>();          // komu dzwoni telefon w czytelni: tam nie ma prawej kolumny ławek
    Actor[] _phoneCast = Array.Empty<Actor>(), _askCast = Array.Empty<Actor>(), _late = Array.Empty<Actor>();
    Actor? _phoneBy, _askBy, _walker;
    float _phoneT, _phoneFor, _askT, _askFor, _pointLeft, _darkT;
    Vector3 _phoneAt = new(2.2f, 1.1f, 0.3f), _askAt = new(2f, 1.2f, 0.3f), _pointAt, _latePos = Layout.DoorPos;
    /// Skąd dzwoni telefon i kto pyta (dla dźwięku).
    public Vector3 PhoneAt => _phoneAt;
    public Vector3 AskAt => _askAt;
    Eyes _eyes;
    OmniLight3D _screenLamp = null!;
    bool _lampOn;

    // ---------- budowa ----------

    public void Build()
    {
        _headless = DisplayServer.GetName() == "headless";
        var c = Palette.Clothes;
        var h = Palette.Hair;
        var k = Palette.Skin;

        var bun = Seat(0, 1, new() { Style = StudentHair.Bun, Cut = StudentTop.Pattern, Skin = k[0], Hair = h[5], Top = c[7], Accent = c[5], Trousers = c[1], Bag = c[0], Wide = 0.92f, Tall = 0.97f },
            new[] { Act.Write, Act.Listen, Act.PenSpin, Act.Write }, -0.05f);
        var sleeper = Seat(0, 2, new() { Style = StudentHair.HoodUp, Skin = k[1], Hair = h[4], Top = c[4], Accent = c[5], Trousers = c[6], Bag = c[2], Wide = 0.95f, Tall = 0.92f },
            new[] { Act.Doze, Act.Doze, Act.Phone, Act.Write }, -0.06f);
        sleeper.Low = true;
        var tour = Seat(1, 1, new() { Style = StudentHair.Short, Cut = StudentTop.Crew, Skin = k[2], Hair = h[0], Top = c[1], Accent = c[5], Trousers = c[6], Bag = c[3], Tall = 1.03f, BagSide = -1f, BackText = "SESJA TOUR", BackSmall = "STYCZEŃ · CZERWIEC · WRZESIEŃ" },
            new[] { Act.PenSpin, Act.Write, Act.Listen, Act.Phone });
        var plaid = Seat(2, 0, new() { Style = StudentHair.Short, Cut = StudentTop.Plaid, Skin = k[0], Hair = h[2], Top = c[3], Accent = c[5], Trousers = c[1], Bag = c[6], Wide = 1.2f, Tall = 1.04f, Beard = true },
            new[] { Act.Write, Act.Doze, Act.Listen, Act.Sway });
        var dj = Seat(2, 1, new() { Style = StudentHair.Short, Skin = k[3], Hair = h[4], Top = c[6], Accent = c[2], Trousers = c[1], Bag = c[0], Headphones = true, BagSide = -1f },
            new[] { Act.Sway, Act.Sway, Act.Phone, Act.Write });
        dj.Music = true;
        var curly = Seat(2, 2, new() { Style = StudentHair.Curly, Cut = StudentTop.Crew, Skin = k[1], Hair = h[1], Top = c[5], Accent = c[0], Trousers = c[3], Bag = c[1], Tall = 1.02f, Wide = 0.96f, BagSide = -1f },
            new[] { Act.Phone, Act.Listen, Act.Doze, Act.PenSpin });

        _snitchStandIn = Seat(SnitchCol, SnitchRow, new() { Style = StudentHair.Long, Cut = StudentTop.Crew, Skin = k[0], Hair = h[3], Top = c[3], Accent = c[2], Trousers = c[1], Bag = c[7], Wide = 0.93f, Tall = 0.98f },
            new[] { Act.Write, Act.Phone, Act.Listen, Act.Sway });
        _snitch = Seat(SnitchCol, SnitchRow, new() { Style = StudentHair.Slick, Cut = StudentTop.Vest, Skin = k[0], Hair = h[4], Top = new Color("2c3a5a"), Accent = Palette.Paper, Trousers = c[6], Bag = Palette.WoodDark, Wide = 0.93f, Tall = 1.02f, Glasses = true, Brow = 0.8f },
            new[] { Act.Write, Act.Write, Act.Listen });
        _snitch.Snitch = true;

        _buddy = Seat(1, 3, new() { Style = StudentHair.Beanie, Skin = k[1], Hair = h[1], Top = c[0], Accent = c[2], Trousers = c[6], Bag = c[1], Beard = true, Brow = 1.55f, BagSide = -1f, Wide = 1.05f },
            new[] { Act.PenSpin, Act.Listen, Act.Phone, Act.Write });
        _buddy.Buddy = true;

        // spóźnieni czekają zbudowani i schowani, żeby wejście nie szarpnęło klatką
        _late = new[]
        {
            Seat(Layout.LateCol, Layout.LateRow, new() { Style = StudentHair.Beanie, Cut = StudentTop.Coat, Skin = k[0], Hair = h[0], Top = c[2], Accent = c[0], Trousers = c[1], Bag = c[3], Tall = 1.02f, Snow = true },
                new[] { Act.Write, Act.Listen, Act.Phone, Act.Sway }),
            Seat(0, 0, new() { Style = StudentHair.Beanie, Cut = StudentTop.Coat, Skin = k[3], Hair = h[4], Top = c[1], Accent = c[5], Trousers = c[6], Bag = c[0], Tall = 0.97f, Wide = 1.05f, Glasses = true, Snow = true },
                new[] { Act.Listen, Act.Write, Act.PenSpin }),
        };
        foreach (var a in _late) { a.Late = true; a.M.Visible = false; }
        BuildRookie();

        _phoneCast = new[] { dj, plaid, curly, tour };
        _readerCast = new[] { tour, bun };
        _askCast = new[] { plaid, dj, tour };
        tour.Screen = curly.Screen = _snitchStandIn.Screen = _buddy.Screen = true;
        plaid.Yawn = 0; bun.Yawn = 1; dj.Yawn = 2; _buddy.Yawn = 3;
        _screenLamp = new OmniLight3D { OmniRange = 0.9f, LightEnergy = 0.35f, LightColor = new Color("9fd0ff"), ShadowEnabled = false, Visible = false, Name = "EkranKumpla" };
        AddChild(_screenLamp);

        var byDist = new List<Actor>(_all);
        byDist.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        int near = 0;
        foreach (var a in byDist) if (a != _snitch && !a.Late) a.Near = near++;
        _snitch.Near = _snitchStandIn.Near;

        Bus.Puffed += OnPuffed;
        Bus.TeacherSaid += HearTeacher;
        Bus.StudentSaid += HearStudent;
        Bus.BuddySaid += HearBuddy;
        Bus.Announced += HearRadio;
    }

    public override void _ExitTree()
    {
        Bus.Puffed -= OnPuffed;
        Bus.TeacherSaid -= HearTeacher;
        Bus.StudentSaid -= HearStudent;
        Bus.BuddySaid -= HearBuddy;
        Bus.Announced -= HearRadio;
    }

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
        _vis = new Random(100 + cfg.Set);
        _phase = G.S.Phase; _phaseT = 0f; _facing = false;
        _thumbWait = _thumbT = _coverT = _hintT = _curiousT = 0f;
        _covering = false;
        ResetWhisper();
        ResetRemarks();
        _coughCd = 0f; _coughRoll = 0.8f;

        ShowSnitch(cfg.Snitch);
        _snitch.M.Plaster = cfg.Snitch && SaveData.KapusPlaster(cfg.Index);
        _step = SnitchStep.Idle;
        _stepT = G.Rand(7f, 13f);
        _seen = 0f;
        _snitchDebug = false;
        G.S.SnitchWatching = false;
        G.S.SnitchStunned = 0f;
        _stunT = 0f;

        StageCast(true, true, false);
        if (cfg.Where == Place.Library) foreach (var a in _all) if (a.Pos.X > 1f) a.M.Visible = false;   // tam stoją regały
        _phoneBy = _askBy = _walker = null;
        _pointLeft = _darkT = 0f;
        _latePos = Layout.DoorPos;
        _eyes = Eyes.None;
        _screenLamp.Visible = _lampOn = false;
        foreach (var a in _late)
        {
            a.Walk = a.M.Visible = false;
            a.M.Position = a.Pos;
            a.M.Rotation = Vector3.Zero;
        }

        foreach (var a in _all)
        {
            a.Mood = a.NextMood = Eyes.None;
            a.MoodIn = a.MoodT = a.HitT = 0f;
            a.Points = a.Groggy = false;
            a.Alert = a.WantAlert = a.Glance = false;
            a.Delay = a.AlertT = a.Jolt = a.Relief = a.WaveT = a.WaveGap = a.CoughT = a.EndDelay = 0f;
            a.Clock = V(0f, 20f);
            Start(a, Suits(a, a.Habits[0]));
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

    internal StudentModel DebugSnitchModel => _snitch.M;

    /// Do zrzutów testowych: kapuś zaraz się odwróci (0.5 s zapowiedzi, potem 2.6 s patrzenia), także poza Playing.
    public void DebugSnitch()
    {
        if (!_snitchOn) ShowSnitch(true);
        _snitchDebug = true;
        G.S.SnitchWatching = false;
        G.S.SnitchStunned = 0f;
        _seen = 0f;
        Go(SnitchStep.Tell, TellTime);
    }

    // ---------- kulki z papieru ----------

    /// Pierwszy siedzący na drodze kulki: głowa (z zapasem) albo góra tułowia. point leży na postaci, nie na powiększonej kuli.
    public bool Raycast(Vector3 from, Vector3 dir, float maxDist, out int who, out Vector3 point)
    {
        who = -1;
        point = from;
        float len = dir.Length();
        if (!(len > 1e-5f) || !(maxDist > 0f)) return false;
        dir /= len;
        float best = maxDist, skin = 0f;
        var center = Vector3.Zero;
        for (int i = 0; i < _all.Count; i++)
        {
            var a = _all[i];
            if (!a.M.Visible || a.Walk) continue;
            var head = a.M.Position + a.M.HeadCenter;
            var chest = a.M.Position + a.M.ChestCenter;
            if (HitBall(from, dir, head, HeadHit, ref best)) { who = i; center = head; skin = 0.13f; }
            if (HitBall(from, dir, chest, ChestHit, ref best)) { who = i; center = chest; skin = 0.16f; }
        }
        if (who < 0) return false;
        var d = from + dir * best - center;
        point = center + d.Normalized() * Mathf.Min(d.Length(), skin);
        return true;
    }

    static bool HitBall(Vector3 from, Vector3 dir, Vector3 c, float r, ref float best)
    {
        var m = c - from;
        float along = m.Dot(dir), off = m.LengthSquared() - along * along;
        if (off > r * r) return false;
        float t = along - Mathf.Sqrt(r * r - off);
        if (t < 0f || t >= best) return false;
        best = t;
        return true;
    }

    public bool IsSnitch(int who) => _snitchOn && who >= 0 && who < _all.Count && _all[who].Snitch;

    public void HitByPellet(int who)
    {
        if (who < 0 || who >= _all.Count || G.S.Phase != GamePhase.Playing) return;
        var a = _all[who];
        if (!a.M.Visible || a.Walk) return;
        if (a.Snitch) { Stun(a); return; }
        a.HitT = HitTime;
        if (a.Buddy) return;
        if (a.Doing == Act.Doze) Start(a, Act.Write);
        Bus.RaiseStudentSaid("Ała!");
        Bus.RaiseNoise(0.35f, "student");
    }

    /// Przerywa patrzenie i donoszenie. Kolejna kulka w śpiącego tylko podbija głowę i liczy czas od nowa.
    void Stun(Actor a)
    {
        if (_step == SnitchStep.Stunned) a.M.Kick(Ch.LookPitch, -260f);
        else { _stunT = 0f; _stunSay = 1.1f; }          // najpierw gwiazdki, potem groźba
        Go(SnitchStep.Stunned, Inventory.StunTime);
        _seen = 0f;
        _snitchDebug = false;
        G.S.SnitchWatching = false;
        G.S.SnitchStunned = Inventory.StunTime;
        Bus.RaiseSnitchStunned(Inventory.StunTime);
    }

    // ---------- zdarzenia losowe ----------

    static Vector3 HeadRest(Actor a) => a.Pos + new Vector3(0f, 1.16f, -0.06f);

    /// Komuś dzwoni telefon. Zwraca, gdzie jest głowa winnego.
    public Vector3 StartPhone(float seconds)
    {
        _phoneBy ??= Draw(G.L.On ? _readerCast : _phoneCast, _askBy);
        _phoneT = 0f;
        _phoneFor = Mathf.Max(0.5f, seconds);
        return _phoneAt = _phoneBy == null ? Layout.DoorPos : HeadRest(_phoneBy);
    }

    public void StopPhone()
    {
        if (_phoneBy == null) return;
        _phoneBy.Relief = 0.9f;
        _phoneBy = null;
    }

    /// Ktoś zgłasza się z długim pytaniem. Zwraca, gdzie jest głowa pytającego.
    public Vector3 StartQuestion(float seconds)
    {
        _askBy ??= Draw(_askCast, _phoneBy);
        _askT = 0f;
        _askFor = Mathf.Max(0.5f, seconds);
        return _askAt = _askBy == null ? Layout.DoorPos : HeadRest(_askBy);
    }

    public void StopQuestion() => _askBy = null;

    static Actor? Draw(Actor[] cast, Actor? busy)
    {
        if (cast.Length == 0) return null;
        int i = G.Rng.Next(cast.Length);
        return cast[i] == busy ? cast[(i + 1) % cast.Length] : cast[i];
    }

    /// Wszyscy patrzą na punkt, część pokazuje palcem.
    public void LookAtPoint(Vector3 point, float seconds)
    {
        _pointAt = point;
        _pointLeft = Mathf.Max(0f, seconds);
    }

    /// Pierwszy spóźniony siada na LateCol/LateRow, drugi na (0,0). Więcej już nie przyjdzie.
    public void StartLatecomer()
    {
        if (_walker != null) return;
        _latePos = Layout.DoorPos;
        foreach (var a in _late)
        {
            if (a.M.Visible) continue;
            _walker = a;
            a.Walk = true;
            a.WalkT = a.WalkD = 0f;
            a.WalkYaw = 90f;
            a.M.ResetPose(a.Seed);
            a.M.HoldBag();
            a.M.Position = RouteBack[0];
            a.M.Rotation = new Vector3(0f, Mathf.Pi * 0.5f, 0f);
            a.M.Visible = true;
            return;
        }
    }

    public Vector3 LatecomerPos => _latePos;

    void TickEvents(float dt)
    {
        _pointLeft = Mathf.Max(0f, _pointLeft - dt);
        if (_phoneBy != null && (_phoneT += dt) > _phoneFor + 0.1f) StopPhone();
        if (_askBy != null && (_askT += dt) > _askFor + 0.1f) StopQuestion();
        if (_walker != null) TickLate(_walker, dt);
    }

    void TickLate(Actor a, float dt)
    {
        a.WalkT += dt;
        float k = Mathf.Clamp(a.WalkT / LateWalk, 0f, 1f), sit = Mathf.Clamp((a.WalkT - LateWalk) / LateSit, 0f, 1f);
        var route = a == _late[0] ? RouteBack : RouteFront;
        float len = 0f;
        for (int i = 1; i < route.Length; i++) len += route[i - 1].DistanceTo(route[i]);
        // zagląda, zamiera w progu, potem sunie
        a.WalkD = len * (k < 0.15f ? 0.055f * Mathf.SmoothStep(0f, 0.09f, k) : Mathf.Lerp(0.055f, 1f, (k - 0.15f) / 0.85f));

        Vector3 p = route[^1], dir = route[^1] - route[^2];
        float left = a.WalkD;
        for (int i = 1; i < route.Length; i++)
        {
            float seg = route[i - 1].DistanceTo(route[i]);
            if (left <= seg)
            {
                dir = route[i] - route[i - 1];
                p = route[i - 1] + dir * (left / seg);
                break;
            }
            left -= seg;
        }
        float ease = sit * sit * (3f - 2f * sit);
        p = p.Lerp(a.Pos, ease);
        a.WalkYaw = MeshKit.Damp(a.WalkYaw, (1f - ease) * Mathf.RadToDeg(Mathf.Atan2(-dir.X, -dir.Z)), 11f, dt);
        _latePos = new Vector3(Mathf.Min(p.X, Layout.DoorPos.X), Layout.DoorPos.Y, p.Z);
        bool seated = sit >= 1f;
        a.M.Position = seated ? a.Pos : p;
        a.M.Rotation = new Vector3(0f, seated ? 0f : Mathf.DegToRad(a.WalkYaw), 0f);
        if (!seated) return;
        a.Walk = false;
        a.Relief = 0.9f;
        a.Mood = a.NextMood = Eyes.None;
        Start(a, a.Habits[0]);
        _walker = null;
    }

    // ---------- pętla ----------

    public void Tick(float dt)
    {
        var s = G.S;
        if (s.Phase != _phase) { EnterPhase(s.Phase); _phase = s.Phase; _phaseT = 0f; }
        _phaseT += dt;

        TickCough(dt);
        TickSnitch(dt);
        TickEvents(dt);
        if (_headless) return;                    // boty liczą tylko mechanikę

        // Distracted: prowadzący zajęty czymś innym, więc sala odpuszcza
        bool facing = Phases.Away(_phase) ? StageFacing : s.Teacher is TeacherState.Turning or TeacherState.Scanning or TeacherState.Walking or TeacherState.Investigating or TeacherState.Catching or TeacherState.Asking;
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
        TickWhisper(dt);
        TickRemarks(dt);
        TickMood(dt);
        _lampOn = false;
        foreach (var a in _all)
        {
            if (!a.M.Visible) continue;
            Pose(a, dt);
            a.M.Animate(dt);
        }
        if (_screenLamp.Visible != _lampOn) _screenLamp.Visible = _lampOn;
        PoseRookieDevice();
    }

    void TickMood(float dt)
    {
        string id = G.Event?.Id ?? "";
        _eyes = G.H.Step == InspectStep.Enter && G.H.T < 3f ? Eyes.Guest
            : _pointLeft > 0f ? Eyes.Point
            : _walker != null ? Eyes.Late
            : _phoneBy != null ? Eyes.Phone
            : _askBy != null ? Eyes.Question
            : G.S.Teacher == TeacherState.Asking ? Eyes.Ask
            : id == "kartkowka" ? Eyes.Quiz
            : id == "radiowezel" && G.EventWarn <= 0f ? Eyes.Radio
            : Eyes.None;
        _darkT = G.S.Mod.Dark > 0.5f ? _darkT + dt : 0f;

        foreach (var a in _all)
        {
            if (!a.M.Visible) continue;
            var want = Wants(a);
            if (want != a.NextMood)
            {
                a.NextMood = want;
                a.MoodIn = want switch
                {
                    Eyes.None => V(0.15f, 0.9f),
                    Eyes.Question => V(0.5f, 1.8f),
                    Eyes.Late => V(0.25f, 1.1f),
                    _ => V(0.05f, 0.75f),
                };
            }
            a.MoodT += dt;
            if (a.Mood == a.NextMood || (a.MoodIn -= dt) > 0f) continue;
            a.Mood = a.NextMood;
            a.MoodT = 0f;
            a.Points = V(0f, 1f) < 0.4f;
            if (a.Mood != Eyes.None && a.Doing == Act.Doze) { a.Jolt = 0.75f; Start(a, Act.Write); }
        }
    }

    Eyes Wants(Actor a)
    {
        if (a.Walk || a == _phoneBy || a == _askBy) return Eyes.None;
        if (a.Low && _eyes != Eyes.Quiz) return Eyes.None;                                              // śpiocha rusza tylko kartkówka
        if (_eyes == Eyes.Phone && !a.Buddy && a.Pos.DistanceTo(_phoneBy!.Pos) > 3f) return Eyes.None;  // sąsiedzi, no i kumpel
        return _eyes;
    }

    void EnterPhase(GamePhase to)
    {
        if (to is not (GamePhase.Caught or GamePhase.TimeUp or GamePhase.Won)) return;
        if (to == GamePhase.TimeUp && _step == SnitchStep.Stunned)
        {
            _snitch.Groggy = true;                // dzwonek budzi każdego
            G.S.SnitchStunned = 0f;
            Go(SnitchStep.Idle, SnitchCooldown);
        }
        foreach (var a in _all)
        {
            a.EndDelay = to == GamePhase.TimeUp ? V(0.05f, 0.7f) + (a.Low || a.Groggy ? 1.1f : 0f) : V(0.04f, 0.45f) + (a.Low ? 0.25f : 0f);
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
        if (G.S.Mod.NoiseMask > 0.5f) return;     // radiowęzeł i tak wszystko zagłusza
        Bus.RaiseCoughed(false);
        Bus.RaiseNoise(0.35f, "student");
    }

    void Go(SnitchStep step, float time) { _step = step; _stepT = time; }

    void TickSnitch(float dt)
    {
        if (_net) return;                         // multiplayer: kapusiem steruje gospodarz (Students.Online.cs)
        var s = G.S;
        if (_snitchOn && _step == SnitchStep.Stunned)
        {
            s.SnitchWatching = false;
            _stunT += dt;
            s.SnitchStunned = Mathf.Max(0f, s.SnitchStunned - dt);
            if (_stunSay > 0f && (_stunSay -= dt) <= 0f && _phase == GamePhase.Playing) Bus.RaiseStudentSaid("To pójdzie do dziekana!");
            if (s.SnitchStunned <= 0f) Go(SnitchStep.Dazed, DazeTime);
            return;
        }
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
                bool phone = G.X.On && s.PhoneRaise > 0.4f, vape = (s.VapeRaise > 0.4f && s.Duck < 0.5f) || s.Smoke > 0.4f;
                if (_phase == GamePhase.Playing && (phone || vape)) _seen += dt;
                if (_seen >= SeenLimit)
                {
                    Go(SnitchStep.Report, ReportTime);
                    s.SnitchWatching = false;
                    _snitchDebug = false;
                    Bus.RaiseStudentSaid(!G.X.On ? s.Smoke > 0.4f && G.Chance(0.5f) ? "Proszę pana, a tam z tyłu mgła." : "Proszę pana, a on..."
                        : phone && vape ? "Panie profesorze, a on ściąga i jeszcze dymi!"
                        : phone ? "Panie profesorze, a on ma telefon!" : "Panie profesorze, a on tu dymi!");
                    Bus.RaiseNoise(1f, "snitch");
                    RemarkAfterReport();
                }
                else if (_stepT <= 0f)
                {
                    Go(SnitchStep.Idle, G.Rand(7f, 13f));
                    s.SnitchWatching = false;
                    _snitchDebug = false;
                    RemarkAfterBlank();
                }
                break;
            case SnitchStep.Report:
                if (_stepT <= 0f) Go(SnitchStep.Idle, SnitchCooldown);
                break;
            case SnitchStep.Dazed:
                if (_stepT <= 0f) Go(SnitchStep.Idle, G.Rand(7f, 13f));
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
        Start(a, Suits(a, next));
    }

    /// Na egzaminie sala siedzi nad kartkami: telefony i bujanie czekają do dzwonka, tylko śpioch dalej śpi.
    static Act Suits(Actor a, Act act)
    {
        if (!G.X.On || (a.Low && act == Act.Doze)) return act;
        return act is Act.Phone or Act.Sway or Act.Doze ? Act.Write : act;
    }

    void Pose(Actor a, float dt)
    {
        var m = a.M;
        a.Clock += dt;
        a.T += dt;
        a.Jolt = Mathf.Max(0f, a.Jolt - dt);
        a.Relief = Mathf.Max(0f, a.Relief - dt);
        a.CoughT = Mathf.Max(0f, a.CoughT - dt);
        a.HitT = Mathf.Max(0f, a.HitT - dt);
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
        bool crouch = a.Low, knocked = a.Snitch && _step == SnitchStep.Stunned;
        if (a == _rookie) { RookiePose(a); return; }
        if (_door != DoorAct.Off && Array.IndexOf(Pals, a) >= 0) { DoorPose(a, dt); return; }
        if (a.Walk) Sneak(a);
        else if (_phase == GamePhase.Caught && _phaseT > a.EndDelay && !knocked) { Stare(a); crouch = false; }
        else if (_phase == GamePhase.TimeUp && _phaseT > a.EndDelay) { Pack(a, _phaseT - a.EndDelay); crouch = false; }
        else if (_phase == GamePhase.Won && a.Buddy) Applaud(a);
        else if (a.Snitch && _step != SnitchStep.Idle) SnitchPose(a);
        else if (a.Snitch && _remarkT > 0f) RemarkPose(a);
        else if (a == _phoneBy) PhonePanic(a);
        else if (a == _askBy) LongQuestion(a);
        else if (a.HitT > 0f) { if (a.Buddy) Wag(a); else Ouch(a); }
        else if (a.CoughT > 0f) Cough(a, CoughTime - a.CoughT);
        else if (a.Buddy && a.Mood == Eyes.Ask) Prompt(a);
        else if (a.Buddy && BuddyPose(a)) { }
        else if (a.Jolt > 0f) Startle(a, 0.75f - a.Jolt);
        else if (MoodPose(a)) { }
        else if (a.Alert) Pretend(a);
        else if (Wave(a, dt)) { }
        else if (a.Relief > 0f) Sigh(a);
        else if (_darkT > 0.4f && DarkPose(a)) { }
        else if (Idle(a)) crouch = false;

        if (a.Snitch && _step is not (SnitchStep.Stunned or SnitchStep.Dazed)) m.Put(Ch.Lean, Mathf.Min(m.Aim(Ch.Lean), 6f));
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

    // ---------- nastroje sali ----------

    /// Głowa w stronę punktu; daleko za siebie z ręką przez oparcie.
    static void LookTo(Actor a, Vector3 at)
    {
        float dx = a.Pos.X - at.X, dz = a.Pos.Z - at.Z;
        float yaw = Mathf.Abs(dx) < 0.25f && dz < 0f ? -172f : Mathf.RadToDeg(Mathf.Atan2(dx, dz));
        float far = Mathf.Max(0.6f, Mathf.Sqrt(dx * dx + dz * dz));
        bool behind = Mathf.Abs(yaw) > 100f;
        Turn(a.M, yaw, -Mathf.RadToDeg(Mathf.Atan2(at.Y - 1.15f, far)), behind ? 0.5f : 0.32f);
        if (behind) OverChair(a, yaw);
    }

    /// Trzy temperamenty: zdumiony, rozbawiony, zatroskany.
    static void Temper(Actor a)
    {
        switch (a.Seed / 7 % 3)
        {
            case 0: a.M.Face(0f, 0.45f, 1f, -0.1f, 1.25f); break;
            case 1: a.M.Face(0.85f, 0f, 0.6f, 0f, 0.9f); break;
            default: a.M.Face(-0.35f, 0.12f, 0.8f, -0.6f, 1.05f); break;
        }
    }

    bool MoodPose(Actor a)
    {
        var m = a.M;
        bool check = a.Glance && a.MoodT > 1.2f;      // co jakiś czas zerknięcie gdzie indziej
        switch (a.Mood)
        {
            case Eyes.Point:
                Spring(m, a.MoodT < 0.5f ? 15f : 10f, 0.6f);
                LookTo(a, _pointAt);
                m.Put(Ch.Sink, -0.015f);
                Temper(a);
                if (a.Points && a.MoodT > 0.3f) PointAt(a, _pointAt);
                return true;

            case Eyes.Late:
                Spring(m, 10f, 0.7f);
                LookTo(a, new Vector3(_latePos.X, 1.35f, _latePos.Z));
                Temper(a);
                return true;

            case Eyes.Phone:
                Spring(m, 12f, 0.65f);
                if (check) Turn(m, TeacherYaw(a), 0f, 0.15f);
                else LookTo(a, _phoneAt);
                m.AddLean = 1.5f * Mathf.Sin(a.Clock * 17f) * Mathf.Max(0f, Mathf.Sin(a.Clock * 1.7f));
                m.Face(0.9f, 0.18f, 0.8f, -0.1f, check ? 1.1f : 0.75f);
                return true;

            case Eyes.Question:
                RollEyes(a);
                return true;

            case Eyes.Radio:
                Spring(m, 9f, 0.75f);
                m.Put(Ch.Lean, 1f);
                if (check)
                {
                    // spojrzenie na sąsiada i wzruszenie ramion
                    Turn(m, a.Pos.X > 1f ? 62f : a.Pos.X < -1f ? -62f : a.Seed % 2 == 0 ? 60f : -60f, 2f, 0.2f);
                    m.Pen = false;
                    m.Put(Ch.Sink, -0.022f);
                    m.HandL(new Vector3(-0.30f, 0.90f, -0.32f), new Vector3(12f, 24f, 150f), 0.1f);
                    m.HandR(new Vector3(0.30f, 0.90f, -0.32f), new Vector3(12f, -24f, -150f), 0.1f);
                    m.Face(-0.35f, 0f, 1f, -0.3f, 0.9f);
                    return true;
                }
                LookTo(a, Layout.SpeakerPos);
                m.Put(Ch.LookRoll, a.Seed / 7 % 3 == 1 ? 9f : a.Seed / 7 % 3 == 2 ? -8f : 0f);
                m.Face(-0.1f, a.Seed / 7 % 3 == 0 ? 0.3f : 0f, 0.7f, a.Seed / 7 % 3 == 1 ? 0.4f : -0.2f, 1.05f);
                return true;

            case Eyes.Quiz:
                Quiz(a);
                return true;

            case Eyes.Guest:
                // hospitacja: wszyscy na drzwi i plecy proste, a po chwili nagle bardzo pilnie notują
                if (a.MoodT < 1.5f)
                {
                    LookTo(a, new Vector3(G.H.Pos.X, 1.6f, G.H.Pos.Z));
                    m.Face(-0.2f, a.Seed / 7 % 3 == 0 ? 0.3f : 0f, 1f, -0.3f, 1.25f);
                }
                else
                {
                    Writing(a, 1.8f);
                    m.Put(Ch.LookPitch, 22f);
                    m.Face(-0.1f, 0f, 0.6f, -0.2f, 1f);
                }
                Spring(m, a.MoodT < 0.5f ? 18f : 11f, 0.55f);
                m.Put(Ch.Lean, -3f);
                m.Put(Ch.Sink, -0.022f);
                return true;

            case Eyes.Ask:
                // odpytywany jest gracz: ulga, że to nie oni
                Spring(m, a.MoodT < 0.6f ? 12f : 8f, 0.65f);
                if (check && !a.Snitch) Turn(m, TeacherYaw(a), 0f, 0.2f);
                else
                {
                    Turn(m, a.YawToPlayer, 2f, Mathf.Abs(a.YawToPlayer) > 100f ? 0.5f : 0.32f);
                    if (Mathf.Abs(a.YawToPlayer) > 100f) OverChair(a, a.YawToPlayer);
                }
                if (a.Snitch) { m.Face(1f, 0f, 0.3f, 0.3f, 0.6f); m.Glint = 0.6f; }
                else Temper(a);
                return true;
        }
        return false;
    }

    static void PointAt(Actor a, Vector3 at)
    {
        var m = a.M;
        float yaw = YawTo(a, at);
        if (Mathf.Abs(yaw) > 125f) return;
        float s = yaw > 0f ? -1f : 1f, rad = Mathf.DegToRad(yaw), twist = Mathf.DegToRad(m.Now(Ch.Twist));
        var shoulder = new Vector3(s * 0.178f * Mathf.Cos(twist), 0.905f, 0.02f - s * 0.178f * Mathf.Sin(twist));
        var dir = new Vector3(-Mathf.Sin(rad), 0f, -Mathf.Cos(rad));
        var jab = dir * (0.025f * Mathf.Sin(a.MoodT * 9f) * Mathf.Exp(-0.8f * a.MoodT));
        var hand = shoulder + dir * 0.45f + new Vector3(0f, 0.10f, 0f);
        var rot = new Vector3(6f, yaw, 0f);
        if (s < 0f) { m.HandL(hand, rot, 1f); m.AddL = jab; m.Put(Ch.LIndex, 1f); }
        else { m.HandR(hand, rot, 1f); m.AddR = jab; m.Put(Ch.RIndex, 1f); m.Pen = false; }
    }

    /// Czyjeś długie pytanie: źrenice i cała głowa zataczają łuk po suficie, potem broda ląduje na dłoni.
    void RollEyes(Actor a)
    {
        var m = a.M;
        float t = Mathf.PosMod(a.MoodT + a.Seed * 0.37f, 3.4f + 0.2f * (a.Seed / 7 % 4));
        if (t < 1.35f)
        {
            float k = t / 1.35f, arc = Mathf.Sin(k * Mathf.Pi), side = a.Seed % 2 == 0 ? 1f : -1f;
            Spring(m, 11f, 0.75f);
            m.Put(Ch.Lean, 1f);
            m.Put(Ch.Sink, 0.018f * k);
            m.Put(Ch.LookYaw, TeacherYaw(a) * 0.4f + side * 24f * Mathf.Cos(k * Mathf.Pi));
            m.Put(Ch.LookPitch, 8f - 32f * arc);
            m.Put(Ch.LookRoll, -side * 13f * Mathf.Cos(k * Mathf.Pi));
            m.Put(Ch.PupX, -side * Mathf.Cos(k * Mathf.Pi));
            m.Put(Ch.PupY, arc);
            m.Face(-0.6f, 0.25f * arc, 0.5f * arc, 0.1f, 1f);
            return;
        }
        Spring(m, 7f, 0.8f);
        m.Put(Ch.Lean, 27f);
        Turn(m, a.Glance ? Mathf.Clamp(YawTo(a, _askAt), -80f, 80f) : TeacherYaw(a) * 0.7f, 4f, 0.1f);
        m.Put(Ch.LookRoll, 10f);
        m.HandL(m.HeadPoint(new Vector3(-0.090f, -0.150f, -0.045f)), new Vector3(82f, m.Now(Ch.LookYaw) - 78f, 0f), 0.35f);
        m.AddR = new Vector3(0f, 0.014f * Mathf.Max(0f, Mathf.Sin(a.Clock * 11f)), 0f);     // stuka długopisem
        m.Face(-0.45f, 0f, -0.3f, 0.2f, 0.45f);
    }

    /// Kartkówka: pisze jak najęty, zasłania kartkę i zerka do sąsiada (kumpel do gracza).
    static void Quiz(Actor a)
    {
        var m = a.M;
        float beat = Mathf.PosMod(a.MoodT + a.Seed * 0.23f, 2.3f + 0.17f * (a.Seed / 7 % 4));
        float side = a.Buddy || a.Pos.X > 1f ? 1f : a.Pos.X < -1f ? -1f : a.Seed % 2 == 0 ? 1f : -1f;   // + = w lewo
        bool peek = beat < 0.75f;
        Writing(a, peek ? 0.7f : 2.4f);
        Spring(m, 14f, 0.65f);
        m.Put(Ch.Lean, 22f);
        m.HandL(new Vector3(-0.12f, 0.790f, -0.555f), new Vector3(-2f, -72f, 0f), 0.1f);
        m.AddLean = 0.7f * Mathf.Sin(a.Clock * 14f);                                       // trzęsie się noga
        if (peek)
        {
            m.Put(Ch.LookYaw, side * 58f);
            m.Put(Ch.LookPitch, 14f);
            m.Put(Ch.Side, side * 5f);
            m.Put(Ch.PupX, -side);
            m.Put(Ch.PupY, -0.5f);
            m.Face(-0.3f, 0.1f, 1f, -0.6f, 1.28f);
        }
        else m.Face(-0.5f, 0f, 0.3f, -0.7f, 1f);
    }

    /// Awaria prądu albo slajdy: jedni świecą sobie w twarz telefonem (na egzaminie nikt się nie odważy), przez salę idzie fala ziewania.
    bool DarkPose(Actor a)
    {
        if (a.Low) return false;
        if (a.Yawn >= 0 && _darkT > 1f + 0.8f * a.Yawn)
        {
            float t = Mathf.PosMod(_darkT - 1f - 0.8f * a.Yawn, 8.6f);
            if (t < 2.5f) { Yawning(a, t / 2.5f); return true; }
        }
        if (!a.Screen || G.X.On || _darkT < 0.5f + 0.15f * (a.Seed / 7 % 5)) return false;

        var m = a.M;
        m.Phone = true; m.Pen = false;
        m.Put(Ch.Lean, 15f);
        m.Put(Ch.LookYaw, 3f);
        m.Put(Ch.LookPitch, 27f);
        m.HandL(new Vector3(-0.045f, 0.870f, -0.300f), new Vector3(52f, -8f, 180f), 0.35f);
        m.HandR(new Vector3(0.070f, 0.875f, -0.315f), new Vector3(46f, 26f, 60f), 0.8f);
        m.AddR = new Vector3(0f, 0.012f * Mathf.Max(0f, Mathf.Sin(a.Clock * 6f)) * Mathf.Max(0f, Mathf.Sin(a.Clock * 1.3f)), 0f);
        float flick = 0.86f + 0.14f * Mathf.Sin(a.Clock * 2.9f) * Mathf.Sin(a.Clock * 7.3f);   // przewija
        m.Glow = 0.6f * flick;
        m.Face(a.Glance ? 0.7f : 0f, 0f, a.Glance ? 0.4f : 0f, 0f, 0.85f);
        if (a.Buddy)
        {
            _lampOn = true;
            _screenLamp.Position = a.Pos + new Vector3(-0.03f, 1.00f, -0.32f);
            _screenLamp.LightEnergy = 0.35f * flick;
        }
        return true;
    }

    static void Yawning(Actor a, float k)
    {
        var m = a.M;
        float wide = Mathf.Sin(Mathf.Clamp(k * 1.05f, 0f, 1f) * Mathf.Pi);
        Spring(m, 6f, 0.85f);
        m.Pen = false;
        m.Put(Ch.Lean, 8f - 14f * wide);
        m.Put(Ch.LookPitch, 10f - 32f * wide);
        m.Put(Ch.LookRoll, a.Seed % 2 == 0 ? 7f * wide : -7f * wide);
        m.HandR(m.HeadPoint(new Vector3(0.045f, -0.115f, -0.185f)), new Vector3(52f, m.Now(Ch.LookYaw) + 58f, 0f), 0.2f);
        m.HandL(new Vector3(-0.30f - 0.06f * wide, 0.86f + 0.50f * wide, -0.20f + 0.16f * wide), new Vector3(30f + 50f * wide, 20f, 0f), 1f);
        m.Face(0f, wide, 0.7f * wide, -0.5f, Mathf.Lerp(0.8f, 0.05f, Mathf.Min(1f, wide * 1.7f)));
    }

    /// Odpytywanie: kumpel rusza ustami bez głosu, osłania je dłonią od strony tablicy, drugą ręką popędza.
    static void Prompt(Actor a)
    {
        var m = a.M;
        float t = a.MoodT;
        bool say = Mathf.PosMod(t, 2.2f) < 1.7f;
        Spring(m, 14f, 0.6f);
        m.Pen = false;
        Turn(m, a.YawToPlayer, 2f, 0.35f);
        m.Put(Ch.Side, 10f);
        m.AddPitch = say ? 5f * Mathf.Sin(t * 6.5f) : 0f;
        m.HandR(m.HeadPoint(new Vector3(0.105f, -0.150f, -0.105f)), new Vector3(80f, m.Now(Ch.LookYaw) + 78f, 0f), 0f);
        m.HandL(new Vector3(-0.42f, 0.95f, -0.15f), new Vector3(24f, a.YawToPlayer, 180f), 0.30f + 0.30f * Mathf.Sin(t * 9f));
        m.AddL = new Vector3(0f, 0.022f * Mathf.Sin(t * 9f), 0f);
        m.Face(say ? 0.6f * Mathf.Sin(t * 4.1f) : -0.4f, say ? 0.15f + 0.8f * Mathf.Abs(Mathf.Sin(t * 6.5f)) : 0f, 1f, -0.3f, 1.25f);
    }

    // ---------- trafieni kulką ----------

    /// Zwykły student: łapie się za tył głowy i szuka winnego po obu stronach.
    static void Ouch(Actor a)
    {
        var m = a.M;
        float t = HitTime - a.HitT;
        m.Pen = false;
        if (t < 0.2f)
        {
            Spring(m, 24f, 0.45f);
            m.Put(Ch.Lean, 19f);
            m.Put(Ch.LookPitch, 30f);
            m.Face(-0.6f, 0.8f, 0.6f, -0.5f, 0.05f);
            return;
        }
        Spring(m, 12f, 0.6f);
        Turn(m, 84f * Mathf.Sin((t - 0.2f) * 3.3f), 1f, 0.38f);
        m.Put(Ch.Lean, 2f);
        m.HandR(m.HeadPoint(new Vector3(0.080f, -0.010f, 0.125f)), new Vector3(24f, m.Now(Ch.LookYaw) + 62f, 0f), 0.2f);
        m.AddR = new Vector3(0f, 0.012f * Mathf.Sin(a.Clock * 14f), 0f);
        m.Face(-0.75f, t < 0.7f ? 0.5f : 0.05f, -0.4f, 0.8f, 1.1f);
    }

    /// Kumpel: "no, no, no" palcem i cichy śmiech.
    static void Wag(Actor a)
    {
        var m = a.M;
        float t = HitTime - a.HitT, rad = Mathf.DegToRad(a.YawToPlayer);
        Spring(m, 15f, 0.55f);
        Turn(m, a.YawToPlayer, 0f, 0.3f);
        m.Put(Ch.LookRoll, 7f * Mathf.Sin(t * 7f));
        m.HandL(new Vector3(-0.39f, 1.08f, -0.13f), new Vector3(80f, a.YawToPlayer, 0f), 1f);
        m.Put(Ch.LIndex, 1f);
        m.AddL = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad)) * (0.045f * Mathf.Sin(t * 14f));
        m.AddLean = 2f * Mathf.Sin(t * 18f);
        m.Face(1f, 0.25f + 0.3f * Mathf.Abs(Mathf.Sin(t * 9f)), 0.8f, 0f, 0.7f);
    }

    // ---------- telefon i pytanie ----------

    /// Telefon podskakuje na ławce, ucieka spod dłoni, lata z ręki do ręki i ląduje na podłodze. Rozpisane na 6 s.
    void PhonePanic(Actor a)
    {
        var m = a.M;
        float t = _phoneT * 6f / _phoneFor, side = -m.BagSide;             // spada tam, gdzie nie ma plecaka
        float buzz = t < 5.2f && Mathf.PosMod(t, 1f) < 0.72f ? 1f : 0f, hop = buzz * Mathf.Abs(Mathf.Sin(t * 21f));
        var floor = new Vector3(side * 0.56f, 0.010f, -0.02f);
        var p = new Vector3(0.33f, 0.747f, -0.45f);
        float yaw = -12f, tip = 0f;
        m.Pen = false;
        m.Ring = true;
        m.RingGlow = buzz;

        if (t < 2f)
        {
            float slip = Mathf.SmoothStep(1.15f, 1.45f, t);
            p = new Vector3(Mathf.Lerp(0.33f, 0.06f, slip), 0.747f + 0.040f * hop, Mathf.Lerp(-0.45f, -0.41f, slip));
            yaw += 70f * slip + 9f * buzz * Mathf.Sin(t * 43f);
            tip = 11f * buzz * Mathf.Sin(t * 31f);
            bool frozen = t < 0.4f;
            Spring(m, frozen ? 20f : 16f, 0.5f);
            m.Put(Ch.Lean, frozen ? -3f : 14f);
            m.Put(Ch.LookYaw, -Mathf.RadToDeg(Mathf.Atan2(p.X, 0.38f)));
            m.Put(Ch.LookPitch, frozen ? 26f : 42f);
            if (frozen) m.HandR(new Vector3(0.27f, 0.93f, -0.27f), new Vector3(40f, 0f, 0f), 0f);
            else m.HandR(p + new Vector3(0.01f, 0.05f + 0.08f * Mathf.Abs(Mathf.Sin(t * 9f)), 0.075f), new Vector3(-8f, 4f, 0f), 0.1f);
            if (t < 1.4f) m.HandL(new Vector3(-0.25f, 0.95f, -0.29f), new Vector3(42f, 0f, 0f), 0f);
            else m.HandL(p + new Vector3(-0.03f, 0.05f + 0.08f * Mathf.Abs(Mathf.Cos(t * 9f)), 0.075f), new Vector3(-8f, -14f, 0f), 0.1f);
            m.Face(-0.7f, 0.35f, 1f, -0.9f, 1.32f);
        }
        else if (t < 3.3f)
        {
            // cztery podrzuty z ręki do ręki, coraz wyżej
            float j = Mathf.Min((t - 2f) / 1.3f * 4f, 3.999f), f = j - Mathf.Floor(j);
            float start = (int)j % 2 == 0 ? -0.15f : 0.15f, x = side * Mathf.Lerp(start, -start, f);
            var air = new Vector3(x, 0.96f + 0.035f * j + 0.62f * f * (1f - f), -0.32f);
            p = new Vector3(0.06f, 0.747f, -0.41f).Lerp(air, Mathf.SmoothStep(2f, 2.2f, t));
            yaw = 58f; tip = 360f * f * side;
            Spring(m, 18f, 0.55f);
            m.Put(Ch.Lean, 3f);
            m.Put(Ch.LookYaw, -x * 110f);
            m.Put(Ch.LookPitch, 22f - 60f * f * (1f - f));
            float l = x < 0f ? 0.05f : -0.03f;
            m.HandL(new Vector3(-0.17f, 0.90f + l + 0.03f * j, -0.29f), new Vector3(18f, -12f, 180f), 0.25f);
            m.HandR(new Vector3(0.17f, 0.92f - l + 0.03f * j, -0.29f), new Vector3(18f, 12f, 180f), 0.25f);
            m.Face(-0.4f, 0.6f, 1f, -0.7f, 1.35f);
        }
        else if (t < 3.85f)
        {
            float u = (t - 3.3f) / 0.55f;
            var top = new Vector3(side * 0.15f, 1.10f, -0.32f);
            p = top.Lerp(floor, u);
            p.Y = Mathf.Lerp(top.Y, floor.Y, u * u) + 0.12f * Mathf.Sin(u * Mathf.Pi);
            yaw = 58f - 90f * u; tip = 720f * u;
            Spring(m, 20f, 0.5f);
            m.Put(Ch.Lean, -2f);
            m.Put(Ch.LookYaw, -side * 55f * u);
            m.Put(Ch.LookPitch, 48f * u);
            m.HandL(new Vector3(-0.22f, 1.13f, -0.33f), new Vector3(50f, 0f, 0f), 0f);
            m.HandR(new Vector3(0.22f, 1.13f, -0.33f), new Vector3(50f, 0f, 0f), 0f);
            m.Face(-0.6f, 0.95f, 1f, -1f, 1.35f);
        }
        else if (t < 5.2f)
        {
            // maca podłogę, a telefon ucieka; w końcu wskakuje do ręki
            float got = Mathf.SmoothStep(5f, 5.15f, t);
            var reach = new Vector3(side * 0.50f, 0.32f + 0.05f * Mathf.Sin(t * 12f), 0.02f + 0.04f * Mathf.Cos(t * 9f));
            p = (floor + new Vector3(0.03f * Mathf.Sin(t * 5f), 0.055f * hop, 0.05f * Mathf.Sin(t * 3.3f))).Lerp(reach + new Vector3(0f, -0.06f, -0.03f), got);
            yaw = -32f + 14f * buzz * Mathf.Sin(t * 39f); tip = 12f * buzz * Mathf.Sin(t * 27f);
            Spring(m, 12f, 0.65f);
            m.Put(Ch.Lean, 17f);
            m.Put(Ch.Side, -side * 28f);
            m.Put(Ch.LookYaw, -side * 55f);
            m.Put(Ch.LookPitch, 50f);
            var rot = new Vector3(-72f, -side * 8f, 0f);
            var hold = new Vector3(-side * 0.20f, 0.788f, -0.36f);          // druga ręka trzyma się ławki
            if (side < 0f) { m.HandL(reach, rot, 0.15f); m.HandR(hold, new Vector3(-4f, 8f, 0f), 0.4f); }
            else { m.HandR(reach, rot, 0.15f); m.HandL(hold, new Vector3(-4f, -8f, 0f), 0.4f); }
            m.Face(-0.8f, 0.3f, 0.8f, -1f, 1.15f);
        }
        else
        {
            // zgaszony, pod ławkę, i niewinny uśmiech
            p = new Vector3(0f, 0.645f, -0.20f);
            yaw = 0f;
            m.Ring = t < 5.6f;
            Spring(m, 14f, 0.6f);
            m.Put(Ch.Lean, 4f);
            m.Put(Ch.Sink, 0.025f);
            Turn(m, TeacherYaw(a), 4f, 0.15f);
            m.HandL(new Vector3(-0.05f, 0.640f, -0.130f), new Vector3(10f, -24f, 0f), 0.3f);
            m.HandR(new Vector3(0.05f, 0.650f, -0.130f), new Vector3(10f, 24f, 0f), 0.3f);
            m.Face(0.95f, 0.12f, 1f, -0.7f, 1.2f);
        }
        m.RingAt = new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(tip), Mathf.DegToRad(yaw), 0f)), p);
    }

    /// Ręka w górze, potem pytanie z gestami: "o, takie", "tam, na tablicy", "no bo jak to?". Na koniec potakuje.
    void LongQuestion(Actor a)
    {
        var m = a.M;
        float t = _askT, left = _askFor - t;
        Spring(m, 12f, 0.6f);
        m.Pen = false;
        if (t < 1.1f)
        {
            Turn(m, TeacherYaw(a), -6f, 0.15f);
            m.Put(Ch.Lean, -3f);
            m.Put(Ch.Sink, -0.04f);
            m.Put(Ch.Side, 6f);
            m.HandR(new Vector3(0.23f, 1.42f, -0.02f), new Vector3(84f, 0f, 0f), 1f);
            m.Put(Ch.RIndex, 1f);
            m.AddR = new Vector3(0.030f * Mathf.Sin(t * 16f), 0.012f * Mathf.Abs(Mathf.Sin(t * 8f)), 0f);
            m.Face(0.4f, 0.2f, 1f, 0f, 1.2f);
            return;
        }
        if (left < 0.9f)
        {
            Turn(m, TeacherYaw(a), 2f, 0.1f);
            m.AddPitch = 9f * Mathf.Max(0f, Mathf.Sin(t * 10f));
            m.Pen = true;
            m.Face(0.7f, 0f, 0.6f, 0f, 1f);
            return;
        }
        float beat = Mathf.Sin(t * 5.2f), yaw = TeacherYaw(a);
        Turn(m, yaw + 5f * Mathf.Sin(t * 2.1f), -4f + 5f * Mathf.Sin(t * 3.3f), 0.2f);
        m.Put(Ch.LookRoll, 9f * Mathf.Sin(t * 1.6f));
        m.Put(Ch.Lean, 4f + 4f * beat);
        switch ((int)(t / 1.5f) % 3)
        {
            case 0:
                m.HandL(new Vector3(-0.18f - 0.08f * beat, 1.04f, -0.36f), new Vector3(24f, -6f, 90f), 0.05f);
                m.HandR(new Vector3(0.18f + 0.08f * beat, 1.04f, -0.36f), new Vector3(24f, 6f, -90f), 0.05f);
                break;
            case 1:
                m.HandR(new Vector3(0.20f, 1.13f + 0.03f * beat, -0.40f), new Vector3(14f, yaw, 0f), 1f);
                m.Put(Ch.RIndex, 1f);
                m.HandL(new Vector3(-0.28f, 0.92f, -0.30f), new Vector3(20f, -40f, 60f), 0.3f);
                break;
            default:
                m.HandL(new Vector3(-0.33f, 0.99f + 0.03f * beat, -0.27f), new Vector3(14f, 26f, 150f), 0.1f);
                m.HandR(new Vector3(0.33f, 0.99f + 0.03f * beat, -0.27f), new Vector3(14f, -26f, -150f), 0.1f);
                m.Put(Ch.Sink, -0.02f);
                break;
        }
        bool breath = Mathf.PosMod(t, 2.4f) > 2.05f;
        m.Face(0.1f, breath ? 0.05f : 0.12f + 0.5f * Mathf.Abs(Mathf.Sin(t * 8.5f)), 0.7f + 0.3f * beat, -0.3f, 1.1f);
    }

    // ---------- spóźniony ----------

    /// Na palcach, z plecakiem w objęciach i palcem na ustach; w połowie siadania odkłada plecak i kładzie ręce na ławce.
    void Sneak(Actor a)
    {
        var m = a.M;
        float t = a.WalkT, sit = Mathf.Clamp((t - LateWalk) / LateSit, 0f, 1f);
        float up = 1f - Mathf.SmoothStep(0.15f, 1f, sit), step = a.WalkD * Mathf.Tau / (4f * LateStride);
        Spring(m, 13f, 0.7f);
        m.Props = false;
        m.Pen = false;
        m.Stand = up;
        m.Gait = step;
        m.Stride = LateStride * up;
        m.Put(Ch.Lean, Mathf.Lerp(10f, 15f, up));
        m.Put(Ch.Twist, 7f * Mathf.Sin(step) * up);
        if (sit > 0.45f) { m.Put(Ch.LookPitch, 24f); m.Face(0.4f, 0.2f, 0.7f, -0.6f, 1f); return; }

        // wzrok: prosto, a co chwilę przez ramię na prowadzącego
        var p = a.M.Position;
        float back = Mathf.Wrap(Mathf.RadToDeg(Mathf.Atan2(p.X - G.S.TeacherHead.X, p.Z - G.S.TeacherHead.Z)) - a.WalkYaw, -180f, 180f);
        bool frozen = t > 0.35f && t < 0.95f, check = frozen || Mathf.PosMod(t, 1.9f) > 1.2f;
        m.Put(Ch.LookYaw, check ? Mathf.Clamp(back, -82f, 82f) : 0f);
        m.Put(Ch.LookPitch, check ? 0f : 12f);
        m.BagLift = 1f;
        m.HandL(new Vector3(0.03f, 0.940f, -0.350f), new Vector3(0f, -78f, 90f), 0.15f);
        if (t < 1.2f || (!check && Mathf.PosMod(t, 3.8f) > 1.9f))
        {
            m.HandR(m.HeadPoint(new Vector3(0.012f, -0.150f, -0.165f)), new Vector3(84f, m.Now(Ch.LookYaw) + 70f, 0f), 1f);
            m.Put(Ch.RIndex, 1f);
        }
        else
        {
            m.HandR(new Vector3(0.33f, 1.33f, -0.24f), new Vector3(72f, 6f, 0f), 0f);       // przeprasza otwartą dłonią
            m.AddR = new Vector3(0.025f * Mathf.Sin(t * 13f), 0f, 0f);
        }
        m.Face(frozen ? -0.6f : 0.25f, frozen ? 0.5f : 0f, 1f, -0.8f, frozen ? 1.35f : 1.15f);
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

        bool busy = s.VapeRaise > 0.5f || s.Exhaling || (G.X.On && s.PhoneRaise > 0.4f);
        _curiousT = play && !_facing && busy ? _curiousT + dt : 0f;
    }

    bool BuddyPose(Actor a)
    {
        var m = a.M;
        if (_hintT <= 0f && G.H.Step is InspectStep.Tell or InspectStep.Watch) { Duck(a); return true; }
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

    /// Hospitant podnosi głowę: kumpel nurkuje w zeszyt i tylko źrenice uciekają w prawo. Przy okazji odsłania hospitanta graczowi.
    static void Duck(Actor a)
    {
        var m = a.M;
        Writing(a, 1.9f);
        Spring(m, 17f, 0.6f);
        m.Put(Ch.Lean, 25f);
        m.Put(Ch.LookPitch, 34f);
        m.Put(Ch.PupX, 1f);
        m.Put(Ch.PupY, 0.4f);
        m.Face(-0.45f, 0f, 1f, -0.6f, 1.3f);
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
            case SnitchStep.Stunned: Stunned(a); break;
            case SnitchStep.Dazed: Dazed(a, DazeTime - _stepT); break;
        }
    }

    /// Oberwał: głowa odskakuje, chwilę się buja z zezem w stronę gracza, potem powoli kładzie czoło na zeszycie.
    void Stunned(Actor a)
    {
        var m = a.M;
        float t = _stunT;
        m.Pen = false;
        m.Put(Ch.Cross, 1f);
        m.Put(Ch.Specs, 1f);
        m.Stars = t > 0.2f ? 1f : 0f;
        if (t < 0.28f)
        {
            Spring(m, 25f, 0.42f);
            m.Put(Ch.Lean, -7f);
            m.Put(Ch.LookPitch, -32f);
            m.Put(Ch.LookYaw, 34f);
            m.Put(Ch.LookRoll, -14f);
            m.HandL(new Vector3(-0.29f, 0.97f, -0.31f), new Vector3(40f, 14f, 0f), 0f);
            m.HandR(new Vector3(0.29f, 1.00f, -0.29f), new Vector3(46f, -14f, 0f), 0f);
            m.Face(-0.3f, 0.7f, 1f, -0.2f, 1.32f);
            return;
        }
        // 0 = jeszcze siedzi i się kiwa, 1 = leży
        float down = Mathf.SmoothStep(1.7f, 3.7f, t), w = (t - 0.28f) * 4.6f, sway = 1f - down;
        Spring(m, Mathf.Lerp(8f, 6f, down), Mathf.Lerp(0.6f, 1f, down));
        m.Put(Ch.Lean, Mathf.Lerp(3f + 4f * Mathf.Cos(w), 46f, down));
        m.Put(Ch.Side, Mathf.Lerp(5f * Mathf.Sin(w), 3f, down));
        m.Put(Ch.Sink, -0.03f * down);
        m.Put(Ch.Twist, 36f * sway);
        m.Put(Ch.LookYaw, Mathf.Lerp(94f + 12f * Mathf.Cos(w), 16f, down));
        m.Put(Ch.LookPitch, Mathf.Lerp(4f + 7f * Mathf.Cos(w), 88f, down));
        m.Put(Ch.LookRoll, Mathf.Lerp(15f * Mathf.Sin(w), 8f, down));
        m.HandL(new Vector3(-0.27f, 0.790f, Mathf.Lerp(-0.23f, -0.53f, down)), new Vector3(-2f, 12f, 0f), 0.25f);
        m.HandR(new Vector3(0.24f, 0.790f, Mathf.Lerp(-0.38f, -0.51f, down)), new Vector3(-2f, -10f, 0f), 0.25f);
        m.AddLean = 1.2f * down * Mathf.Sin(a.Clock * 1.7f);     // pochrapuje
        m.Face(0.55f * sway, 0.30f, 0.5f * sway, -0.35f, Mathf.Lerp(0.85f, 0.05f, Mathf.Clamp(down * 1.6f, 0f, 1f)));
    }

    /// Pobudka: wyrzut w górę, masowanie głowy i szukanie winnego nie tam, gdzie trzeba, na koniec poprawia okulary.
    static void Dazed(Actor a, float t)
    {
        var m = a.M;
        if (t < 0.75f)
        {
            Startle(a, t);
            m.Pen = false;
            m.Put(Ch.Cross, 0.8f);
            m.Put(Ch.Specs, 1f);
            return;
        }
        if (t > 3.4f) { Writing(a, 0.6f); m.Face(-0.4f, 0f, 0.3f, -0.5f, 0.6f); return; }
        Spring(m, 7f, 0.7f);
        m.Pen = false;
        m.Put(Ch.Lean, 4f);
        if (t < 2.6f)
        {
            Turn(m, 48f * Mathf.Sin((t - 0.75f) * 2.6f), 6f, 0.3f);
            m.Put(Ch.LookRoll, 9f * Mathf.Sin(t * 1.9f));
            m.Put(Ch.Cross, Mathf.Max(0f, 0.8f - 0.35f * t));
            m.Put(Ch.Specs, 1f);
            m.HandR(m.HeadPoint(new Vector3(0.085f, 0.060f, 0.075f)), new Vector3(14f, m.Now(Ch.LookYaw) + 58f, 0f), 0.15f);
            m.AddR = new Vector3(0.014f * Mathf.Sin(a.Clock * 13f), 0f, 0.012f * Mathf.Cos(a.Clock * 13f));
            m.Face(-0.35f, 0.25f, 0.6f, -0.7f, Mathf.PosMod(t, 0.9f) < 0.2f ? 0.1f : 0.8f);
            return;
        }
        m.Put(Ch.LookPitch, 10f);
        m.Put(Ch.Specs, 1f - Mathf.SmoothStep(2.85f, 3.05f, t));
        m.HandR(m.HeadPoint(new Vector3(0.020f, -0.055f, -0.200f)), new Vector3(68f, m.Now(Ch.LookYaw) + 20f, 0f), 1f);
        m.Put(Ch.RIndex, 1f);
        m.Glint = t > 3.0f ? 1f : 0f;
        m.Face(-0.3f, 0f, -0.1f, 0.4f, 0.65f);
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
        if (a.Low || a.Groggy)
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

    // ---------- sceny końcowe ----------

    Actor _rookie = null!;
    Node3D _rookDevice = null!;
    /// Pięć lat później: prowadzący (gracz) właśnie patrzy na salę.
    public bool StageFacing;
    public RookieAct Rookie;

    /// Trójka znajomych przy drzwiach, ta sama, która potem siedzi w knajpie (PubRoom). Call: idą do wyjścia i wołają gracza, Worry: miny im rzedną, Leave: wychodzą na korytarz.
    public enum DoorAct { Off, Call, Worry, Leave }
    const float PalPace = 1.5f;
    // drogi od ławek pod drzwi i spod drzwi na korytarz: jedna osoba staje w progu, dwie po bokach
    static readonly Vector3[][] DoorIn =
    {
        new Vector3[] { new(3.58f, 0f, -0.2f), new(3.66f, 0f, -2.9f), new(3.80f, 0f, -3.98f) },
        new Vector3[] { new(3.60f, 0f, -1.1f), new(3.66f, 0f, -2.9f), new(3.64f, 0f, -3.75f), new(3.20f, 0f, -4.16f) },
        new Vector3[] { new(3.56f, 0f, 0.7f), new(3.62f, 0f, -2.75f) },
    };
    static readonly Vector3[][] DoorOut =
    {
        new Vector3[] { new(3.80f, 0f, -3.98f), new(4.75f, 0f, -4f), new(4.95f, 0f, -6.2f) },
        new Vector3[] { new(3.20f, 0f, -4.16f), new(3.75f, 0f, -4f), new(4.75f, 0f, -4f), new(4.95f, 0f, -6.2f) },
        new Vector3[] { new(3.62f, 0f, -2.75f), new(3.66f, 0f, -3.6f), new(4f, 0f, -4f), new(4.75f, 0f, -4f), new(4.95f, 0f, -6.2f) },
    };
    DoorAct _door;
    Actor[]? _pals;
    Actor[] Pals => _pals ??= new[] { _all[0], _all[1], _snitchStandIn };   // różowy sweter, śpioch, blondynka

    /// Student, który za pięć lat siedzi w ławce gracza.
    void BuildRookie()
    {
        var c = Palette.Clothes;
        _rookie = Seat(Layout.PlayerCol, Layout.PlayerRow, new() { Style = StudentHair.Curly, Cut = StudentTop.Hoodie, Skin = Palette.Skin[1], Hair = Palette.Hair[2], Top = c[0], Accent = c[2], Trousers = c[1], Bag = c[4], Brow = 1.2f },
            new[] { Act.Write });
        _rookie.Late = true;                          // poza mechaniką sali
        _rookie.M.Visible = false;
        _rookDevice = MeshKit.Pivot(this, Vector3.Zero, "UrzadzenieNastepcy");
        MeshKit.Box(_rookDevice, new Vector3(0.036f, 0.022f, 0.11f), Palette.Clothes[2], Vector3.Zero);
        MeshKit.Box(_rookDevice, new Vector3(0.02f, 0.013f, 0.03f), Palette.VapeTip, new Vector3(0f, 0f, 0.066f));
        MeshKit.Add(_rookDevice, new BoxMesh { Size = new Vector3(0.02f, 0.004f, 0.05f) }, MeshKit.Mat(Palette.VapeLed, 0.5f, 0f, 2.5f), new Vector3(0f, 0.012f, -0.01f));
        _rookDevice.Visible = false;
    }

    /// Kto siedzi na sali: zwykła obsada, kapuś i następca gracza. Znajomi spod drzwi wracają na miejsca.
    public void StageCast(bool everyone, bool snitch, bool rookie)
    {
        StageDoor(DoorAct.Off);
        foreach (var a in _all) if (!a.Late && !a.Snitch && a != _snitchStandIn) a.M.Visible = everyone;
        _snitch.M.Visible = _snitchOn && snitch;
        _snitchStandIn.M.Visible = !_snitchOn && everyone;
        _rookie.M.Visible = rookie;
        _rookDevice.Visible = false;
        StageFacing = false;
        Rookie = RookieAct.Write;
        if (rookie) _rookie.M.ResetPose(_rookie.Seed);
    }

    /// Znajomi przy drzwiach. Kto już tam stoi, przy Call i Worry zmienia tylko minę.
    public void StageDoor(DoorAct act)
    {
        bool enter = act != DoorAct.Off && _door is DoorAct.Off or DoorAct.Leave;
        for (int i = 0; i < Pals.Length; i++)
        {
            var a = Pals[i];
            if (act == DoorAct.Leave) a.WalkT = -0.35f * i;       // jeden za drugim
            if (enter)
            {
                a.WalkT = 0f;
                a.WalkYaw = 0f;
                a.M.ResetPose(a.Seed);
                a.M.HoldBag();
                a.M.Position = DoorIn[i][0];
            }
            if (act == DoorAct.Off && _door != DoorAct.Off)
            {
                a.WalkT = 0f;
                a.M.Position = a.Pos;
                a.M.Rotation = Vector3.Zero;
                a.M.Visible = false;
            }
            else if (act != DoorAct.Off) a.M.Visible = true;
        }
        _door = act;
    }

    /// Punkt na łamanej po przejściu dist metrów i kierunek marszu.
    static (Vector3 at, Vector3 dir) Along(Vector3[] way, float dist)
    {
        for (int i = 1; i < way.Length; i++)
        {
            var d = way[i] - way[i - 1];
            float seg = d.Length();
            if (dist <= seg) return (way[i - 1] + d * (dist / seg), d);
            dist -= seg;
        }
        return (way[^1], way[^1] - way[^2]);
    }

    void DoorPose(Actor a, float dt)
    {
        var m = a.M;
        int i = Array.IndexOf(Pals, a);
        var way = _door == DoorAct.Leave ? DoorOut[i] : DoorIn[i];
        float len = 0f;
        for (int k = 1; k < way.Length; k++) len += way[k - 1].DistanceTo(way[k]);
        a.WalkT += dt;
        float dist = Mathf.Clamp(PalPace * a.WalkT, 0f, len);
        bool walk = dist > 0f && dist < len;
        var (at, dir) = Along(way, dist);
        var to = walk ? dir : Layout.PlayerEye - at;
        a.WalkYaw += Mathf.Wrap(Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z)) - a.WalkYaw, -180f, 180f) * (1f - Mathf.Exp(-8f * dt));
        m.Position = at;
        m.Rotation = new Vector3(0f, Mathf.DegToRad(a.WalkYaw), 0f);

        // tyle pełnych kroków, żeby na końcu drogi obie stopy stały
        float gait = dist / len * Mathf.Pi * Mathf.Ceil(len / (2f * LateStride));
        Spring(m, 12f, 0.7f);
        m.Props = m.Pen = false;
        m.Stand = m.BagLift = 1f;
        m.Gait = gait;
        m.Stride = LateStride * Mathf.Clamp(Mathf.Min(dist, len - dist) / 0.3f, 0f, 1f);
        m.HandL(new Vector3(0.03f, 0.940f, -0.350f), new Vector3(0f, -78f, 90f), 0.15f);
        if (walk)
        {
            m.Put(Ch.Lean, 6f);
            m.Put(Ch.Twist, 6f * Mathf.Sin(gait));
            m.Put(Ch.LookPitch, 4f);
            m.HandR(new Vector3(0.26f, 0.80f, -0.04f + 0.13f * Mathf.Sin(gait)), new Vector3(-70f, 0f, 0f), 0.35f);
            m.Face(0.5f, 0f, 0.3f);
            return;
        }
        m.Put(Ch.Lean, 2f);
        m.Put(Ch.LookPitch, 0f);
        bool worry = _door == DoorAct.Worry;
        float beat = a.Clock * 9f;
        switch (i)
        {
            case 0:                                    // macha, a potem ręka zastyga w pół machnięcia
                m.HandR(worry ? new Vector3(0.34f, 1.36f, -0.16f) : new Vector3(0.36f, 1.56f, -0.10f), new Vector3(82f, 0f, 0f), 0f);
                if (!worry) m.AddR = new Vector3(0.075f * Mathf.Sin(beat), 0f, 0f);
                break;
            case 1:                                    // na migi: przechyla niewidzialny kufel
            {
                float sip = worry ? 0.35f : Mathf.Max(0f, Mathf.Sin(a.Clock * 3f));
                m.HandR(new Vector3(0.18f, 1.18f, -0.31f).Lerp(m.HeadPoint(new Vector3(0.05f, -0.11f, -0.17f)), sip), new Vector3(15f + 40f * sip, 65f, 0f), 0.8f);
                m.Put(Ch.LookPitch, -16f * sip);
                break;
            }
            default:                                   // przywołuje dłonią i ponagla głową
                m.HandR(new Vector3(0.30f, 1.34f, -0.24f), new Vector3(70f, 0f, 0f), worry ? 0.2f : 0.1f + 0.6f * Mathf.Max(0f, Mathf.Sin(a.Clock * 6f)));
                m.AddPitch = worry ? 0f : 6f * Mathf.Abs(Mathf.Sin(a.Clock * 3.3f));
                break;
        }
        if (worry) m.Face(-0.5f, 0.35f, 1f, -0.7f, 1.2f);
        else m.Face(0.85f, 0.18f + 0.18f * Mathf.Sin(beat + i), 0.6f);
    }

    public Vector3 RookieHead => _rookie.Pos + _rookie.M.HeadCenter;
    /// Usta idą za obrotem głowy, żeby dym leciał z nich, a nie z ucha.
    public Vector3 RookieMouth => RookieHead + new Vector3(0f, -0.055f, -0.13f).Rotated(Vector3.Up, Mathf.DegToRad(_rookie.M.Now(Ch.LookYaw)));

    void RookiePose(Actor a)
    {
        var m = a.M;
        switch (Rookie)
        {
            case RookieAct.Write:
                Writing(a, 1f);
                break;
            case RookieAct.Inhale:
            case RookieAct.Hold:
                Spring(m, 15f, 0.8f);
                m.Put(Ch.Lean, 24f);
                m.Put(Ch.LookPitch, 6f);
                m.HandR(m.HeadPoint(new Vector3(0.03f, -0.075f, -0.215f)), new Vector3(58f, 10f, 0f), 0.85f);
                m.Pen = false;
                m.Face(Rookie == RookieAct.Hold ? 0.2f : -0.1f, 0f, 0.5f, 0.1f, Rookie == RookieAct.Hold ? 1f : 0.55f);
                break;
            case RookieAct.Innocent:
                // wzór cnót: dłonie splecione, wzrok w suficie, pogwizduje
                Spring(m, 20f, 0.72f);
                m.Put(Ch.Lean, -2f);
                m.Put(Ch.LookYaw, 16f * Mathf.Sin(a.Clock * 1.3f));
                m.Put(Ch.LookPitch, -9f);
                m.Put(Ch.PupY, 0.8f);
                m.HandL(new Vector3(-0.03f, 0.786f, -0.44f), new Vector3(-4f, -62f, 0f), 0.4f);
                m.HandR(new Vector3(0.04f, 0.800f, -0.44f), new Vector3(-4f, 62f, 0f), 0.4f);
                m.Pen = false;
                m.Face(0.05f, 0.28f + 0.1f * Mathf.Sin(a.Clock * 8f), 0.9f);
                break;
            case RookieAct.Caught:
            case RookieAct.Exhale:
            {
                // ręce w górze, w prawej urządzenie; przy Exhale nie wytrzymuje i wypuszcza resztę
                bool puff = Rookie == RookieAct.Exhale;
                Spring(m, 18f, 0.6f);
                LookTo(a, G.S.CameraPos);
                m.Put(Ch.Lean, -7f);
                if (puff) m.Put(Ch.LookPitch, -20f);
                m.HandL(new Vector3(-0.44f, 1.10f, -0.10f), new Vector3(82f, 0f, 0f), 0f);
                m.HandR(new Vector3(0.44f, 1.10f, -0.10f), new Vector3(82f, 0f, 0f), 0.45f);
                m.Pen = false;
                if (puff) m.Face(0f, 0.45f, 0.8f, 0.4f, 0.5f);
                else m.Face(-0.7f, 0.35f, 1f, 0.8f, 1.25f);
                break;
            }
            case RookieAct.Relief:
                LookTo(a, G.S.CameraPos);
                m.Put(Ch.Lean, 6f);
                m.Face(0.8f, 0.1f, 0.6f);
                break;
        }
    }

    void PoseRookieDevice()
    {
        bool mouthful = Rookie is RookieAct.Inhale or RookieAct.Hold, shown = _rookie.M.Visible && (mouthful || Rookie is RookieAct.Caught or RookieAct.Exhale);
        if (_rookDevice.Visible != shown) _rookDevice.Visible = shown;
        if (!shown) return;
        var m = _rookie.M;
        var hand = _rookie.Pos + new Vector3(m.Now(Ch.RX), m.Now(Ch.RY), m.Now(Ch.RZ));
        if (!mouthful)
        {
            // w podniesionej dłoni, w poprzek palców, diodą do prowadzącego
            _rookDevice.Transform = new Transform3D(new Basis(Vector3.Up, Vector3.Forward, Vector3.Left), hand + new Vector3(0f, 0.068f, -0.030f));
            return;
        }
        var mouth = RookieMouth;
        var dir = (mouth - hand).Normalized();
        _rookDevice.Position = hand.Lerp(mouth, 0.35f);
        if (dir.LengthSquared() > 0.5f) _rookDevice.LookAt(_rookDevice.GlobalPosition - dir, Vector3.Up);
    }
}
