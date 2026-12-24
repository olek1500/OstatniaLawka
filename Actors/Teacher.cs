using System;
using Godot;
using Ch = OstatniaLawka.TeacherModel.Ch;
using Lip = OstatniaLawka.TeacherModel.Lip;
using Hold = OstatniaLawka.TeacherModel.Hold;
using Stance = OstatniaLawka.TeacherModel.Stance;

namespace OstatniaLawka;

/// Prowadzący: automat stanów (AI) i animacja. Właściciel pól Teacher, Gaze, TeacherPos, TeacherHead, BoardProgress.
/// Obrót: 0 = przodem do tablicy (-Z), Pi = przodem do sali; rośnie w lewo.
public partial class Teacher : Node3D, IModule
{
    /// Punkt kredy na tablicy (świat). Podpina Game; gdy null, liczony z BoardProgress.
    public Func<Vector3>? ChalkTip;

    /// Etapy wewnątrz Walking i Investigating.
    enum Leg { Out, Stop, Stare, Hm, TurnAway, Back, Tense, LookBack }

    const float Pi = Mathf.Pi, Tau = Mathf.Tau;
    const float AisleFrontZ = -3f, AisleBackZ = 2.6f, InspectZ = 3f, CatchTime = 1.4f, Jolt = 0.16f;
    static readonly Vector3 CatchPos = new(-2.28f, 0f, 2.98f);
    static readonly Vector3 PackPos = new(Layout.TeacherDesk.X - 0.1f, 0f, Layout.TeacherDesk.Z - 0.68f);

    TeacherModel _m = null!;
    LevelConfig _cfg = Levels.All[0];
    GamePhase _phase = GamePhase.Menu;
    TeacherState _st = TeacherState.Writing;
    Leg _leg;
    float _t, _dur, _legT, _legDur, _clock;

    // ciało
    Vector3 _pos;
    float _yaw, _yaw0, _yaw1, _headYaw, _headAim, _headPitch, _head0, _head1;
    float _gait, _walkAmt, _spd;
    bool _stepping, _turnSteps;
    readonly Vector3[] _path = new Vector3[8];
    int _pn, _pi;

    // wzrok
    Vector3 _look;
    float _gaze, _attn, _lookFor;
    bool _lookPlayer;
    readonly Vector3[] _pts = new Vector3[6];
    readonly bool[] _ptPlayer = new bool[6];
    readonly float[] _ptEnd = new float[6];
    int _ptN;

    // pisanie i sygnały
    float _writeLeft, _scratch, _writeShare = 0.5f, _scanLeft, _extended;
    bool _fake, _alert;
    Vector3 _hand;

    // mowa
    float _talk, _sayAt = -1f;
    int _lastLine = -1;
    bool _said;

    // finały
    bool _farewell, _forced;
    float _farT, _runDur;

    public void Build()
    {
        Bus.Noise += OnNoise;
        ResetForLevel(G.Level);
    }

    public override void _ExitTree() => Bus.Noise -= OnNoise;

    public void ResetForLevel(LevelConfig cfg)
    {
        _cfg = cfg;
        if (_m != null)
        {
            RemoveChild(_m);
            _m.QueueFree();
        }
        _m = new TeacherModel { Name = "Model" };
        AddChild(_m);
        _m.Construct(cfg.Look);
        PlanBoardRate();
        ResetAi();
        _phase = G.S.Phase;
    }

    void ResetAi()
    {
        G.S.BoardProgress = 0f;
        G.S.Gaze = 0f;
        _farewell = _forced = _alert = _fake = _said = false;
        _gaze = _attn = _talk = _scratch = _walkAmt = _gait = _spd = _t = 0f;
        _sayAt = -1f;
        _lastLine = -1;
        _yaw = _headYaw = _headAim = _headPitch = 0f;
        Vector3 tip = Chalk();
        _pos = new Vector3(WantX(tip), 0f, Layout.TeacherWriteZ);
        _hand = tip;
        _look = tip;
        BeginWriting(0f);
        Place();
        _m.Settle();
        Publish();
    }

    /// Udział pisania w cyklu lekcji, żeby tablica zapełniła się ok. 85% czasu.
    void PlanBoardRate()
    {
        var c = _cfg;
        float write = (c.WriteMin + c.WriteMax) * 0.5f * 0.9f;
        float walk = c.WalkChance * (2f * 6.2f / Mathf.Max(0.5f, c.WalkSpeed) + 2f);
        float idle = c.TellTime + c.FakeChance * 1.1f + (1f - c.FakeChance) * (c.TurnTime * 1.95f + (c.ScanMin + c.ScanMax) * 0.5f + walk);
        _writeShare = Mathf.Clamp(write / (write + idle), 0.15f, 0.95f) * 0.9f;
    }

    // ------------------------------------------------------------------ pętla

    public void Tick(float dt)
    {
        if (dt <= 0f || _m == null) return;
        var s = G.S;
        if (s.Phase != _phase)
        {
            var from = _phase;
            _phase = s.Phase;
            OnPhase(from, _phase);
        }
        _clock += dt;
        _t += dt;
        _legT += dt;
        _attn = Mathf.Max(0f, _attn - dt);
        _turnSteps = false;

        _m.Neutral();
        Vector3 before = _pos;
        float gaze = 0f;
        if (_farewell) TickFarewell(dt);
        else
            switch (_st)
            {
                case TeacherState.Writing: TickWriting(dt); break;
                case TeacherState.Pausing: TickPausing(dt); break;
                case TeacherState.Turning: gaze = TickTurning(dt); break;
                case TeacherState.Scanning: gaze = TickScanning(dt); break;
                case TeacherState.TurningBack: gaze = TickTurningBack(dt); break;
                case TeacherState.Walking: gaze = TickWalking(dt); break;
                case TeacherState.Investigating: gaze = TickInvestigating(dt); break;
                case TeacherState.Catching: gaze = TickCatching(dt); break;
            }

        bool counts = _phase == GamePhase.Playing || _phase == GamePhase.Caught || _forced;
        _gaze = gaze <= 0f || !counts ? 0f : MeshKit.Damp(_gaze, Mathf.Clamp(gaze, 0f, 1f), 18f, dt);

        Gait(before, dt);
        Talk(dt);
        _m.Layer(Ch.Lean, Mathf.Sin(_clock * 1.7f) * 0.5f); // oddech
        _m.Layer(Ch.Shrug, Mathf.Sin(_clock * 1.7f + 0.6f) * 0.0025f);
        _m.Layer(Ch.HeadYaw, Mathf.RadToDeg(_headYaw - _yaw));
        _m.Layer(Ch.HeadPitch, Mathf.RadToDeg(_headPitch));
        _m.LookAtPoint = _look;
        Place();
        _m.Apply(dt);
        Publish();
    }

    void Place()
    {
        _m.Position = _pos;
        _m.Rotation = new Vector3(0f, Mathf.Wrap(_yaw, -Pi, Pi), 0f);
    }

    void Publish()
    {
        G.S.TeacherPos = _pos;
        G.S.TeacherHead = _m.HeadPos;
        G.S.Gaze = _gaze;
    }

    void OnPhase(GamePhase from, GamePhase to)
    {
        if (_forced && (to == GamePhase.Playing || to == GamePhase.Intro)) return;
        switch (to)
        {
            case GamePhase.Menu:
                ResetAi();
                break;
            case GamePhase.Intro:
                if (_st != TeacherState.Writing || _farewell) ResetAi();
                break;
            case GamePhase.Playing:
                if (_farewell || _st == TeacherState.Catching) ResetAi();
                else if (from != GamePhase.Paused && _st == TeacherState.Writing) BeginWriting(0f);
                break;
            case GamePhase.Caught:
                if (_st != TeacherState.Catching) BeginCatching();
                break;
            case GamePhase.TimeUp:
            case GamePhase.Won:
                BeginFarewell();
                break;
        }
    }

    void Go(TeacherState to)
    {
        var from = _st;
        _st = to;
        _t = 0f;
        G.S.Teacher = to;
        if (from != to) Bus.RaiseTeacher(from, to);
    }

    void GoLeg(Leg l, float dur)
    {
        _leg = l;
        _legT = 0f;
        _legDur = dur;
    }

    // ------------------------------------------------------------------ hałas

    void OnNoise(float strength, string cause)
    {
        if (_phase != GamePhase.Playing || _farewell || strength < 0.1f) return;
        bool aimed = cause == "cough" || cause == "window" || cause == "snitch";
        float quick = 0.45f * _cfg.TellTime;
        switch (_st)
        {
            case TeacherState.Writing:
                _alert = aimed;
                BeginPausing(quick, false);
                break;
            case TeacherState.Pausing:
                _alert |= aimed;
                _fake = false;
                _dur = Mathf.Min(_dur, _t + quick);
                break;
            case TeacherState.Turning:
                if (aimed) { _alert = true; _ptPlayer[0] = true; Extend(0.4f + 0.6f * strength); }
                break;
            case TeacherState.Scanning:
                Extend(0.4f + 0.8f * strength);
                if (aimed) _attn = Mathf.Max(_attn, 0.8f + strength);
                break;
            case TeacherState.TurningBack:
                _alert = aimed; // dokończy obrót i zaraz znów nadstawi ucha
                _scratch = 0f;
                break;
            case TeacherState.Walking:
                if (_leg == Leg.Out) { if (aimed) _attn = Mathf.Max(_attn, 1f + strength); }
                else if (_leg == Leg.Stop) { Extend(0.4f + 0.8f * strength); if (aimed) _attn = 3f; }
                else if (_leg == Leg.LookBack) Extend(0.4f + 0.6f * strength);
                else if (_leg == Leg.Back && aimed) GoLeg(Leg.Tense, Mathf.Max(0.25f, quick));
                break;
        }
    }

    /// Wydłuża bieżące patrzenie, łącznie najwyżej o 2 s.
    void Extend(float sec)
    {
        sec = Mathf.Min(sec, 2f - _extended);
        if (sec <= 0f) return;
        _extended += sec;
        if (_st == TeacherState.Walking) _legDur += sec;
        else _dur += _st == TeacherState.Scanning ? sec : 0f;
        _scanLeft += sec;
    }

    // ------------------------------------------------------------------ pisanie

    Vector3 Chalk()
    {
        if (ChalkTip != null) return ChalkTip();
        float p = Mathf.Clamp(G.S.BoardProgress, 0f, 0.999f) * 4f;
        int line = (int)p;
        return new Vector3(Mathf.Lerp(-1.95f, 1.6f, p - line), 2.05f - line * 0.3f, -4.93f);
    }

    float WantX(Vector3 tip) => Mathf.Clamp(tip.X - _m.ReachX, -2.75f, 2.1f);

    void BeginWriting(float scratch)
    {
        _writeLeft = G.Rand(_cfg.WriteMin, _cfg.WriteMax);
        if (_alert) { _writeLeft = 0.35f; }
        _scratch = scratch;
        _stepping = false;
        _extended = 0f;
        if (_phase == GamePhase.Menu && G.S.BoardProgress >= 0.999f) G.S.BoardProgress = 0f;
        Go(TeacherState.Writing);
    }

    void TickWriting(float dt)
    {
        var s = G.S;
        Vector3 tip = Chalk();
        float dx = WantX(tip) - _pos.X;
        if (Mathf.Abs(dx) > 0.24f) _stepping = true;
        if (Mathf.Abs(dx) < 0.03f) _stepping = false;
        bool far = Mathf.Abs(dx) > 0.75f, scratching = _scratch > 0f;
        _scratch = Mathf.Max(0f, _scratch - dt);

        if (_stepping && !scratching) _pos.X = Mathf.MoveToward(_pos.X, WantX(tip), (far ? 2.3f : 0.8f) * dt);
        // Niscy podchodzą pół kroku bliżej, żeby dosięgnąć górnego wiersza.
        float close = 0.15f * Mathf.Clamp((tip.Y - _m.ShoulderY - 0.62f) * 4f, 0f, 1f);
        _pos.Z = Mathf.MoveToward(_pos.Z, Layout.TeacherWriteZ - close, 0.6f * dt);
        TurnTo(far && _stepping ? -Mathf.Sign(dx) * 0.95f : -0.13f, 7f, dt);

        bool writes = !far && !scratching;
        if (writes) s.BoardProgress = Mathf.Min(1f, s.BoardProgress + BoardRate() * dt);

        // Kreda goni czubek pisma; po zapełnieniu tablicy podkreśla wynik.
        Vector3 aim = tip;
        if (s.BoardProgress >= 0.999f) aim += new Vector3(Mathf.Sin(_clock * 2.4f) * 0.22f - 0.15f, -0.08f, 0f);
        else if (writes) aim += new Vector3(Mathf.Sin(_clock * 11f) * 0.012f, Mathf.Sin(_clock * 19f) * 0.022f, 0f);
        _hand = MeshKit.Damp(_hand, aim, writes ? 28f : 9f, dt);
        WritingArm(far ? 0f : 1f);
        BackArm();

        _look = tip;
        AimHead(dt, 8f);
        _m.Layer(Ch.HeadRoll, writes ? Mathf.Sin(_clock * 2.1f) * 2.5f : 0f);
        _m.Layer(Ch.TorsoRoll, writes ? Mathf.Sin(_clock * 3.3f) * 0.8f : 0f);

        if (scratching) // „nie, to jednak nie to”: drapie się po głowie
        {
            _m.HoldL = Hold.Scalp;
            _m.PoleL = new Vector3(-1f, 0.1f, 0.3f);
            _m.Goal(Ch.IkL, 1f);
            _m.Goal(Ch.CurlL, 0.45f + 0.3f * Mathf.Sin(_clock * 26f));
            _m.Goal(Ch.HeadRoll, 11f);
            _m.Layer(Ch.HeadRoll, Mathf.Sin(_clock * 26f) * 2f);
            _m.Goal(Ch.Shrug, 0.01f);
        }
        else if (_phase != GamePhase.Intro && !_forced && !far)
        {
            float hurry = 1f - 0.4f * Mathf.Clamp(s.Smell + s.Suspicion, 0f, 1f);
            _writeLeft -= dt / hurry;
            if (_writeLeft <= 0f)
            {
                bool fake = !_alert && G.Chance(_cfg.FakeChance);
                BeginPausing(_alert ? 0.45f * _cfg.TellTime : _cfg.TellTime, fake);
            }
        }
    }

    float BoardRate()
    {
        float goal = 0.85f * _cfg.Duration;
        float mean = 1f / (goal * _writeShare);
        if (_phase == GamePhase.Menu) return mean;
        float spent = _phase == GamePhase.Playing ? Mathf.Max(0f, _cfg.Duration - G.S.TimeLeft) : 0f;
        float rate = (1f - G.S.BoardProgress) / Mathf.Max(1.5f, (goal - spent) * _writeShare);
        return Mathf.Clamp(rate, mean * 0.5f, mean * 2.4f);
    }

    /// Prawa ręka na tablicy: IK do _hand, wspięcie na palce przy wysokich wierszach.
    void WritingArm(float weight)
    {
        _m.HoldR = Hold.World;
        _m.HandR = _hand;
        _m.PoleR = new Vector3(0.9f, -0.7f, 0.25f);
        _m.Goal(Ch.IkR, weight);
        _m.Goal(Ch.ElbowR, 70f);
        _m.Goal(Ch.ArmRX, 25f);
        _m.Goal(Ch.CurlR, 0.5f);
        float up = _hand.Y - _m.ShoulderY;
        _m.Goal(Ch.Tip, weight * Mathf.Clamp((up - 0.5f) * 3f, 0f, 0.95f));
        _m.Goal(Ch.Shrug, weight * 0.05f * Mathf.Clamp((up - 0.6f) * 4f, 0f, 1f));
        _m.Goal(Ch.Lean, 5f + 14f * weight * Mathf.Clamp(-up, 0f, 0.6f));
        _m.Goal(Ch.TorsoYaw, 8f * weight);
    }

    /// Lewa ręka przy tablicy zależnie od postawy.
    void BackArm()
    {
        switch (_m.Pose)
        {
            case Stance.Akimbo: Hip(false); break;
            case Stance.Parade: case Stance.Loom: Behind(false); break;
            case Stance.Slouch: _m.Goal(Ch.ArmLX, 22f); _m.Goal(Ch.ArmLY, 40f); _m.Goal(Ch.ElbowL, 95f); break; // przyciska notatki do brzucha
            default: _m.Goal(Ch.ElbowL, 30f); break;
        }
    }

    // ------------------------------------------------------------------ pauza, obroty

    void BeginPausing(float dur, bool fake)
    {
        _fake = fake;
        _dur = Mathf.Max(0.12f, dur);
        Go(TeacherState.Pausing);
    }

    void TickPausing(float dt)
    {
        // Uczciwy sygnał: kreda staje, barki w górę, głowa się przekrzywia.
        float k = Mathf.Clamp(_t / 0.12f, 0f, 1f);
        WritingArm(1f);
        BackArm();
        TurnTo(0f, 6f, dt);
        _m.Goal(Ch.Shrug, 0.075f * k);
        _m.Goal(Ch.HeadRoll, 20f * k);
        _m.Goal(Ch.Lean, -4f);
        _m.Goal(Ch.Tip, 0f);
        _m.Goal(Ch.CurlR, 0.75f);
        _m.Layer(Ch.Shrug, Mathf.Sin(_clock * 38f) * 0.0022f * k);
        _look = _pos + new Vector3(-0.35f, _m.ShoulderY + 0.42f, -0.7f); // nadstawia ucha w stronę okien
        AimHead(dt, 9f);
        Face(Lip.Small, 0.012f, 4f, 0.4f);

        if (_t < _dur || _forced) return;
        if (_fake) { _alert = false; BeginWriting(1.1f); }
        else BeginTurning();
    }

    void BeginTurning()
    {
        _extended = 0f;
        _scanLeft = G.Rand(_cfg.ScanMin, _cfg.ScanMax);
        PlanScan(_scanLeft, _alert);
        if (_alert) _attn = _cfg.TurnTime + 1.2f;
        _alert = false;
        _yaw0 = _yaw;
        _yaw1 = _yaw0 + Mathf.PosMod(FacingClass() - _yaw0, Tau);
        _head0 = _headYaw;
        _head1 = _head0 + Mathf.PosMod(YawTo(_pos, ScanPoint(0)) - _head0, Tau);
        Go(TeacherState.Turning);
        _dur = Mathf.Max(0.15f, _cfg.TurnTime);
    }

    float TickTurning(float dt)
    {
        float p = Mathf.Clamp(_t / _dur, 0f, 1f);
        _yaw = _yaw0 + (_yaw1 - _yaw0) * BodyTurn(p);
        _head1 = _head0 + Mathf.PosMod(YawTo(_pos, ScanPoint(0)) - _head0, Tau);
        LeadHead(_head0 + (_head1 - _head0) * HeadTurn(p));
        _look = ScanPoint(0);
        AimPitch(dt, 8f);

        // antycypacja: przysiad i zamach, potem ręka z kredą zostaje z tyłu
        float wind = Mathf.Sin(Mathf.Clamp(p / 0.3f, 0f, 1f) * Pi);
        _m.Goal(Ch.Crouch, 0.24f * wind);
        _m.Goal(Ch.Shrug, 0.05f * (1f - p));
        _m.Goal(Ch.ArmRZ, 34f); _m.Goal(Ch.ArmLZ, 24f);
        _m.Goal(Ch.ElbowR, 48f); _m.Goal(Ch.ElbowL, 34f);
        _m.Goal(Ch.TorsoRoll, 7f * Mathf.Sin(p * Pi));
        Face(Lip.Flat, 0.004f, 6f, 0f);
        _turnSteps = true;

        if (p >= 1f) BeginScanning();
        return GazeNow() * Smooth(0.5f, 1f, p);
    }

    void BeginScanning()
    {
        _sayAt = _phase == GamePhase.Playing && _cfg.ScanLines.Length > 0 && G.Chance(0.5f) ? G.Rand(0.2f, 0.45f) * _scanLeft : -1f;
        Go(TeacherState.Scanning);
        _dur = _scanLeft;
    }

    float TickScanning(float dt)
    {
        int i = 0;
        while (i < _ptN - 1 && _t > _ptEnd[i]) i++;
        bool lured = Lured(), player = lured || _attn > 0f || _ptPlayer[i];
        _look = player ? PlayerPoint() : ScanPoint(i);
        AimHead(dt, lured ? 11f : 8.5f);
        float rel = Mathf.Wrap(YawTo(_pos, _look) - FacingClass(), -Pi, Pi);
        TurnTo(FacingClass() + rel * 0.4f, 3.5f, dt);

        StandArms();
        if (lured) Squint();
        else if (_attn > 0f) Face(Lip.Flat, 0.012f, 9f, 1f);
        else Face(player ? Lip.Flat : Resting(), 0f, 0f, player ? 0.35f : 0f);

        if (_sayAt >= 0f && _t >= _sayAt) { _sayAt = -1f; SayScanLine(); }

        if (_t >= _dur && !_forced)
        {
            bool play = _phase == GamePhase.Playing;
            if (play && G.S.Suspicion > 0.6f) BeginInvestigating();
            else if (play && G.S.TimeLeft > 5f && G.Chance(_cfg.WalkChance)) BeginWalking();
            else BeginTurningBack();
        }
        return GazeNow();
    }

    void BeginTurningBack()
    {
        _yaw0 = _yaw;
        _yaw1 = _yaw0 + Mathf.PosMod(-_yaw0, Tau); // dalej w lewo, czyli od okien i gracza
        _head0 = _headYaw;
        _alert = false;
        Go(TeacherState.TurningBack);
        _dur = Mathf.Max(0.15f, _cfg.TurnTime * 0.95f);
        _hand = _pos + new Vector3(0.3f, 1.35f, -0.35f);
    }

    float TickTurningBack(float dt)
    {
        float p = Mathf.Clamp(_t / _dur, 0f, 1f);
        Vector3 tip = Chalk();
        _yaw = _yaw0 + (_yaw1 - _yaw0) * BodyTurn(p);
        _head1 = _head0 + Mathf.PosMod(YawTo(_pos, tip) - _head0, Tau);
        LeadHead(_head0 + (_head1 - _head0) * HeadTurn(p));
        _look = tip;
        AimPitch(dt, 8f);
        _m.Goal(Ch.Crouch, 0.14f * Mathf.Sin(Mathf.Clamp(p / 0.35f, 0f, 1f) * Pi));
        _m.Goal(Ch.ArmRZ, 26f); _m.Goal(Ch.ArmLZ, 20f); _m.Goal(Ch.ElbowR, 60f);
        _m.Goal(Ch.TorsoRoll, 5f * Mathf.Sin(p * Pi));
        Face(Resting(), 0f, 0f, 0f);
        _turnSteps = true;
        float g = GazeNow() * (1f - Smooth(0f, 0.4f, p));
        if (p >= 1f) BeginWriting(0f);
        return g;
    }

    /// Obrót tułowia: zamach w drugą stronę, potem lekki przestrzał.
    static float BodyTurn(float p)
    {
        const float a = 0.2f, back = 0.045f;
        if (p < a) return -back * Mathf.Sin(p / a * Pi * 0.5f);
        float q = (p - a) / (1f - a);
        return Mathf.Lerp(-back, 1f, q * q * (3f - 2f * q) + 0.9f * q * q * (1f - q));
    }

    /// Głowa rusza wcześniej i dociera przed tułowiem.
    static float HeadTurn(float p) => Smooth(0.04f, 0.68f, p);

    void LeadHead(float yaw)
    {
        _headYaw = _headAim = Mathf.Clamp(yaw, _yaw - 1.35f, _yaw + 1.35f);
    }

    // ------------------------------------------------------------------ spacer i podejrzenia

    void PathTo(float z)
    {
        _pn = _pi = 0;
        if (_pos.Z < AisleFrontZ - 0.05f) _path[_pn++] = new Vector3(Layout.AisleX, 0f, AisleFrontZ);
        _path[_pn++] = new Vector3(Layout.AisleX, 0f, z);
    }

    void BeginWalking()
    {
        PathTo(AisleBackZ);
        _spd = 0f;
        _lookFor = 0f;
        _extended = 0f;
        GoLeg(Leg.Out, 0f);
        Go(TeacherState.Walking);
    }

    float TickWalking(float dt)
    {
        switch (_leg)
        {
            case Leg.Out:
            {
                bool done = Advance(_cfg.WalkSpeed, dt);
                bool lured = Lured();
                _lookFor -= dt;
                if (_lookFor <= 0f)
                {
                    _lookFor = G.Rand(0.6f, 1.1f);
                    _lookPlayer = _pos.Z > 0.6f || G.Chance(0.6f);
                    if (!_lookPlayer) _pts[0] = DeskAhead();
                }
                bool player = _lookPlayer || lured || _attn > 0f;
                _look = player ? PlayerPoint() : _pts[0];
                AimHead(dt, 7.5f);
                WalkArms();
                if (lured) Squint(); else Face(Resting(), 0f, player ? 5f : 0f, player ? 0.4f : 0f);
                if (done) GoLeg(Leg.Stop, G.Rand(0.7f, 1.3f));
                return GazeNow();
            }
            case Leg.Stop:
                TurnTo(Mathf.LerpAngle(Pi, YawTo(_pos, PlayerPoint()), 0.45f), 6f, dt);
                _look = PlayerPoint();
                AimHead(dt, 8f);
                StandArms();
                _m.Goal(Ch.NeckOut, 6f);
                if (Lured()) Squint(); else Face(Lip.Flat, 0.008f, 6f, 1f);
                if (_legT >= _legDur && !_forced) BeginTurnAway();
                return GazeNow();
            case Leg.TurnAway: return TickTurnAway(dt);
            case Leg.Back: TickBack(dt); return 0f;
            case Leg.Tense: // hałas za plecami: staje i sztywnieje, zanim się obejrzy
                StandArms();
                _m.Goal(Ch.Shrug, 0.055f);
                _m.Goal(Ch.HeadRoll, 14f);
                _look = _pos + Forward(_yaw) * 2f + new Vector3(0f, _m.ShoulderY + 0.3f, 0f);
                AimHead(dt, 8f);
                Face(Lip.Small, 0.012f, 4f, 0.5f);
                if (_legT >= _legDur)
                {
                    _extended = 0f;
                    _yaw0 = _yaw;
                    _yaw1 = Near(YawTo(_pos, PlayerPoint()), _yaw0);
                    _head0 = _headYaw;
                    GoLeg(Leg.LookBack, _cfg.TurnTime + 1.3f);
                }
                return 0f;
            case Leg.LookBack:
            {
                float p = Mathf.Clamp(_legT / Mathf.Max(0.15f, _cfg.TurnTime), 0f, 1f);
                _look = PlayerPoint();
                if (p < 1f)
                {
                    _yaw = _yaw0 + (_yaw1 - _yaw0) * BodyTurn(p);
                    LeadHead(_head0 + (_yaw1 - _head0) * HeadTurn(p));
                    AimPitch(dt, 8f);
                    _turnSteps = true;
                }
                else AimHead(dt, 9f);
                StandArms();
                if (Lured()) Squint(); else Face(Lip.Flat, 0.01f, 10f, 1f);
                if (_legT >= _legDur) BeginTurnAway();
                return GazeNow() * Smooth(0.5f, 1f, p);
            }
        }
        return 0f;
    }

    void BeginTurnAway()
    {
        _yaw0 = _yaw;
        _yaw1 = _yaw0 + Mathf.PosMod(-_yaw0, Tau);
        if (_yaw1 - _yaw0 > Pi * 1.2f) _yaw1 -= Tau; // krótszą drogą
        _head0 = _headYaw;
        GoLeg(Leg.TurnAway, Mathf.Max(0.3f, _cfg.TurnTime * 1.1f));
        Go(TeacherState.Walking);
    }

    float TickTurnAway(float dt)
    {
        float p = Mathf.Clamp(_legT / _legDur, 0f, 1f);
        _yaw = _yaw0 + (_yaw1 - _yaw0) * BodyTurn(p);
        LeadHead(_head0 + (_yaw1 - _head0) * HeadTurn(p));
        _look = _pos + Forward(_headYaw) * 3f + new Vector3(0f, _m.ShoulderY + 0.1f, 0f);
        AimPitch(dt, 6f);
        WalkArms();
        Face(Resting(), 0f, 0f, 0f);
        _turnSteps = true;
        float g = GazeNow() * (1f - Smooth(0f, 0.4f, p));
        if (p >= 1f)
        {
            _pn = _pi = 0;
            if (_pos.Z > AisleFrontZ) _path[_pn++] = new Vector3(Layout.AisleX, 0f, AisleFrontZ);
            _path[_pn++] = new Vector3(WantX(Chalk()), 0f, Layout.TeacherWriteZ);
            _spd = 0f;
            GoLeg(Leg.Back, 0f);
        }
        return g;
    }

    void TickBack(float dt)
    {
        bool done = Advance(_cfg.WalkSpeed * 1.1f, dt);
        _look = _pos + Forward(_yaw) * 3f + new Vector3(0f, _m.ShoulderY - 0.1f, 0f);
        AimHead(dt, 6f);
        WalkArms();
        Face(Resting(), 0f, 0f, 0f);
        if (!done) return;
        _hand = _pos + new Vector3(0.3f, 1.3f, -0.35f);
        BeginWriting(0f);
    }

    void BeginInvestigating()
    {
        PathTo(InspectZ);
        _spd = 0f;
        GoLeg(Leg.Out, 0f);
        Go(TeacherState.Investigating);
    }

    float TickInvestigating(float dt)
    {
        Vector3 eye = PlayerPoint();
        _look = eye;
        switch (_leg)
        {
            case Leg.Out:
                bool done = Advance(Mathf.Max(1.7f, _cfg.WalkSpeed * 1.3f), dt);
                AimHead(dt, 9f);
                WalkArms();
                _m.Goal(Ch.Lean, 9f);
                _m.Goal(Ch.NeckOut, 8f);
                Face(Lip.Flat, -0.004f, 13f, 0f);
                if (done) GoLeg(Leg.Stare, 2.2f);
                return GazeNow();
            case Leg.Stare:
            {
                // Pochyla się nad ławką: ręka na blacie, druga za plecami, jedna brew w górze.
                float k = Smooth(0f, 0.45f, _legT);
                TurnTo(YawTo(_pos, eye), 9f, dt);
                AimHead(dt, 10f);
                _m.Goal(Ch.Lean, 31f * k + 3f * Mathf.Sin(_legT * 2.6f));
                _m.Goal(Ch.NeckOut, 16f * k);
                _m.Goal(Ch.HeadRoll, 10f * Mathf.Sin(_legT * 2.9f));
                _m.Goal(Ch.Crouch, 0.1f * k);
                Behind(true);
                _m.HoldL = Hold.World; // przy obrocie do gracza lewa ręka jest od strony tyłu sali
                _m.HandL = new Vector3(Layout.PlayerDesk.X + 0.6f, Layout.PlayerDesk.Y + 0.05f, Layout.PlayerDesk.Z + 0.1f);
                _m.PoleL = new Vector3(-0.9f, 0.1f, 0.5f);
                _m.Goal(Ch.IkL, k);
                _m.Goal(Ch.CurlL, 0.15f);
                Squint();
                _m.Goal(Ch.BrowAsym, 1f);
                _m.Layer(Ch.NeckOut, _legT > 0.9f && _legT < 1.5f ? 2.2f * Mathf.Sin(_legT * 30f) : 0f); // wącha
                if (_legT >= _legDur && !_forced)
                {
                    GoLeg(Leg.Hm, 0.75f);
                    Say("Hm.");
                }
                return 1f;
            }
            case Leg.Hm:
                TurnTo(YawTo(_pos, eye), 6f, dt);
                AimHead(dt, 8f);
                StandArms();
                Face(Lip.Smirk, 0.016f, -2f, 1f);
                if (_legT >= _legDur) BeginTurnAway();
                return GazeNow() * (1f - Smooth(0.2f, 1f, _legT / _legDur));
        }
        return 0f;
    }

    // ------------------------------------------------------------------ złapany

    void BeginCatching()
    {
        _farewell = false;
        _said = false;
        _pn = _pi = 0;
        if (_pos.Z < -2.7f) _path[_pn++] = new Vector3(Layout.AisleX, 0f, -2.6f);
        if (_pos.Z < 2.5f) _path[_pn++] = new Vector3(Layout.AisleX + 0.05f, 0f, 2.75f);
        _path[_pn++] = CatchPos;
        float len = PathLeft();
        _runDur = Mathf.Clamp(len / 7.5f, 0.2f, CatchTime - Jolt - 0.03f);
        _spd = 0f;
        Go(TeacherState.Catching);
        _alert = false;
    }

    float TickCatching(float dt)
    {
        Vector3 eye = PlayerPoint();
        _look = eye;
        float run = _t - Jolt, arrived = run - _runDur;
        if (run < 0f) // „!”: podskok w miejscu
        {
            float k = _t / Jolt;
            _m.Layer(Ch.HipY, 0.1f * Mathf.Sin(k * Pi));
            _m.Goal(Ch.Shrug, 0.07f);
            _m.Goal(Ch.ArmRZ, 60f); _m.Goal(Ch.ArmLZ, 60f);
            _m.Goal(Ch.ElbowR, 70f); _m.Goal(Ch.ElbowL, 70f);
            TurnTo(YawTo(_pos, _path[0]), 16f, dt);
            AimHead(dt, 22f);
            Face(Lip.Open, 0.03f, 0f, 0f);
            _m.Goal(Ch.LidU, 66f);
            return GazeNow();
        }
        if (arrived < 0f)
        {
            // Stały czas dojścia: prędkość = reszta drogi / reszta czasu, z miękkim rozpędem.
            float left = Mathf.Max(dt, _runDur - run);
            float push = Mathf.Clamp(run / 0.18f, 0.35f, 1f);
            Advance(PathLeft() / left * push, dt, 16f, false);
            AimHead(dt, 16f);
            _m.ChalkInHand = false;
            _m.Goal(Ch.Lean, 20f);
            _m.Goal(Ch.ElbowR, 92f); _m.Goal(Ch.ElbowL, 92f);
            _m.Goal(Ch.CurlR, 1f); _m.Goal(Ch.CurlL, 1f);
            Face(Lip.Grit, -0.008f, 17f, 0f);
            _m.Goal(Ch.Glare, 1f);
            return Mathf.Max(0.6f, GazeNow());
        }

        // Wyrasta przed ławką: przysiad, wystrzał w górę, pochylenie i palec.
        _pos = MeshKit.Damp(_pos, CatchPos, 14f, dt);
        TurnTo(YawTo(_pos, eye), 14f, dt);
        AimHead(dt, 14f);
        _m.ChalkInHand = false;
        float rise = Smooth(0.1f, 0.3f, arrived), bend = Smooth(0.32f, 0.62f, arrived);
        _m.Goal(Ch.Crouch, arrived < 0.12f ? 0.55f : 0f);
        _m.Goal(Ch.Grow, 1f + 0.07f * rise);
        _m.Goal(Ch.Lean, arrived < 0.12f ? 26f : 22f * bend - 5f * (1f - bend));
        _m.Goal(Ch.NeckOut, 11f * bend);
        _m.Goal(Ch.Shrug, 0.03f * rise);
        _m.Goal(Ch.Glare, arrived < 0.45f ? 1f : 0f);

        float wag = arrived > 0.8f ? Mathf.Sin(arrived * 11f) * Mathf.Clamp(2.6f - arrived * 0.35f, 0f, 1f) : 0f;
        Vector3 toEye = (eye - _m.HeadPos).Normalized(); // palec w kadrze, obok twarzy
        Vector3 across = toEye.Cross(Vector3.Up).Normalized();
        _hand = eye - toEye * 0.44f + new Vector3(0f, -0.1f + 0.025f * wag, 0f) + across * 0.13f;
        _m.HoldR = Hold.World;
        _m.HandR = _hand;
        _m.PoleR = new Vector3(0.75f, -0.8f, 0.5f);
        _m.Goal(Ch.IkR, Smooth(0.16f, 0.4f, arrived));
        _m.Goal(Ch.PointR, 1f);
        _m.Goal(Ch.ArmRX, 150f); // zamach nad głową, zanim palec opadnie
        _m.Goal(Ch.ElbowR, 60f);
        Hip(false);

        Face(Lip.Grit, -0.01f, 21f, 0f);
        _m.Goal(Ch.LidU, arrived < 0.5f ? 60f : 30f);
        _m.Goal(Ch.LidL, -26f);
        if (!_said && arrived > 0.34f && (_phase == GamePhase.Caught || _forced))
        {
            _said = true;
            Say(G.Level.CaughtLine);
        }
        if (arrived > 5f) _m.Layer(Ch.FootR, 9f * Mathf.Max(0f, Mathf.Sin(_clock * 13f))); // tupie
        return 1f;
    }

    // ------------------------------------------------------------------ koniec zajęć

    void BeginFarewell()
    {
        _farewell = true;
        _farT = 0f;
        _forced = false;
        _sayAt = -1f;
        Go(TeacherState.TurningBack); // neutralny stan: żadnego polowania
        _pn = _pi = 0;
        if (_pos.Z > -2.6f) _path[_pn++] = new Vector3(Layout.AisleX, 0f, -2.75f);
        _path[_pn++] = new Vector3(1.35f, 0f, PackPos.Z);
        _path[_pn++] = PackPos;
        _spd = 0f;
    }

    void TickFarewell(float dt)
    {
        _farT += dt;
        const float turn = 0.7f, bowEnd = 2.7f;
        if (_farT < bowEnd)
        {
            TurnTo(FacingClass(), 8f, dt);
            _turnSteps = _farT < turn * 0.7f;
            float b = Smooth(turn, turn + 0.45f, _farT) * (1f - Smooth(bowEnd - 0.55f, bowEnd - 0.1f, _farT));
            _look = b > 0.2f ? _pos + Forward(_yaw) * 1.2f + new Vector3(0f, 0.3f, 0f) : new Vector3(0f, 1.2f, 1.5f);
            AimHead(dt, 8f);
            _m.Goal(Ch.Lean, 46f * b);
            _m.Goal(Ch.ArmRX, 14f + 26f * b); _m.Goal(Ch.ArmRY, 62f * b); _m.Goal(Ch.ElbowR, 16f + 84f * b); // dłoń na sercu
            _m.Goal(Ch.ArmLX, 4f - 34f * b); _m.Goal(Ch.ArmLZ, 10f + 40f * b);
            Face(Lip.Smile, 0.008f, -8f, 0f);
            return;
        }
        if (!Advance(1.25f, dt))
        {
            _look = _pos + Forward(_yaw) * 3f + new Vector3(0f, 1.2f, 0f);
            AimHead(dt, 6f);
            WalkArms();
            Face(Lip.Smile, 0f, -4f, 0f);
            return;
        }
        // Pakuje papiery na biurku.
        TurnTo(Pi, 7f, dt);
        _m.ChalkInHand = false;
        float a = _clock * 3.1f;
        Vector3 desk = Layout.TeacherDesk + new Vector3(-0.1f, 0.07f, -0.12f);
        _m.HandR = desk + new Vector3(-0.16f + 0.08f * Mathf.Sin(a), 0.04f * Mathf.Max(0f, Mathf.Cos(a)), 0f);
        _m.HandL = desk + new Vector3(0.16f + 0.05f * Mathf.Sin(a + 1.3f), 0.04f * Mathf.Max(0f, -Mathf.Cos(a)), 0.02f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.IkL, 1f);
        _m.Goal(Ch.Lean, 13f);
        _look = desk + new Vector3(0.1f * Mathf.Sin(a * 0.5f), 0f, 0f);
        AimHead(dt, 6f);
        Face(Lip.Smile, 0f, -4f, 0f);
    }

    // ------------------------------------------------------------------ wzrok

    static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z));
    static float Near(float a, float reference) => reference + Mathf.Wrap(a - reference, -Pi, Pi);
    static Vector3 Forward(float yaw) => new(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));
    float FacingClass() => YawTo(_pos, new Vector3(Mathf.Lerp(_pos.X, 0f, 0.55f), 0f, Mathf.Max(1.8f, _pos.Z + 4f)));

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    Vector3 PlayerPoint() => _phase == GamePhase.Playing || _phase == GamePhase.Caught ? G.S.CameraPos : Layout.PlayerEye;

    /// Dym albo urządzenie na widoku przyciąga wzrok.
    bool Lured() => _phase == GamePhase.Playing && (G.S.Smoke > 0.25f || (G.S.VapeRaise > 0.4f && G.S.Duck < 0.6f));

    /// 0..1 z kąta w poziomie między kierunkiem głowy a graczem.
    float GazeNow()
    {
        float a = Mathf.RadToDeg(Mathf.Abs(Mathf.Wrap(YawTo(_pos, PlayerPoint()) - _headYaw, -Pi, Pi)));
        float g = a <= 12f ? 1f
            : a <= 35f ? Mathf.Lerp(1f, 0.45f, (a - 12f) / 23f)
            : a <= 70f ? Mathf.Lerp(0.45f, 0.2f, (a - 35f) / 35f)
            : Mathf.Lerp(0.2f, 0f, Mathf.Clamp((a - 70f) / 35f, 0f, 1f));
        return Forward(_yaw).Z > 0.3f ? Mathf.Max(0.2f, g) : g;
    }

    Vector3 ScanPoint(int i) => _ptPlayer[i] ? PlayerPoint() : _pts[i];

    /// Losowa ławka przed prowadzącym, nigdy ławka gracza.
    Vector3 DeskAhead()
    {
        for (int tries = 0; tries < 8; tries++)
        {
            int c = G.Rng.Next(Layout.DeskX.Length), r = G.Rng.Next(Layout.DeskZ.Length);
            if (c == Layout.PlayerCol && r == Layout.PlayerRow) continue;
            if (Layout.DeskZ[r] < _pos.Z + 0.8f) continue;
            return new Vector3(Layout.DeskX[c], 1.1f, Layout.DeskZ[r] + Layout.SeatBehindDesk);
        }
        return new Vector3(1.6f, 1.1f, Mathf.Max(4f, _pos.Z + 1.5f));
    }

    void PlanScan(float dur, bool playerFirst)
    {
        _ptN = Math.Clamp(2 + (int)(dur / 0.8f), 3, 5);
        int player = playerFirst ? 0 : G.Rng.Next(_ptN);
        float sum = 0f;
        for (int i = 0; i < _ptN; i++)
        {
            _ptPlayer[i] = i == player;
            Vector3 p = DeskAhead();
            for (int k = 0; k < 3 && i > 0 && Mathf.Abs(p.X - _pts[i - 1].X) < 1f; k++) p = DeskAhead(); // przemiata, nie dłubie
            _pts[i] = p;
            sum += G.Rand(0.7f, 1.2f) * (i == player ? 1.4f : 1f);
            _ptEnd[i] = sum;
        }
        for (int i = 0; i < _ptN; i++) _ptEnd[i] *= dur / sum;
    }

    void TurnTo(float yaw, float rate, float dt) => _yaw = MeshKit.Damp(_yaw, Near(yaw, _yaw), rate, dt);

    /// Źrenice skaczą na _look od razu, głowa dogania z rozpędem.
    void AimHead(float dt, float rate)
    {
        float rel = Mathf.Clamp(Mathf.Wrap(YawTo(_pos, _look) - _yaw, -Pi, Pi), -1.25f, 1.25f);
        _headYaw = Mathf.Clamp(_headYaw, _yaw - 1.4f, _yaw + 1.4f);
        _headAim = MeshKit.Damp(Mathf.Clamp(_headAim, _yaw - 1.4f, _yaw + 1.4f), _yaw + rel, rate, dt);
        _headYaw = MeshKit.Damp(_headYaw, _headAim, rate * 2f, dt);
        AimPitch(dt, rate);
    }

    void AimPitch(float dt, float rate)
    {
        Vector3 d = _look - _m.HeadPos;
        float flat = Mathf.Max(0.25f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z));
        _headPitch = MeshKit.Damp(_headPitch, Mathf.Clamp(Mathf.Atan2(d.Y, flat), -0.75f, 0.55f), rate, dt);
    }

    // ------------------------------------------------------------------ ruch

    float PathLeft()
    {
        float len = 0f;
        Vector3 at = _pos;
        for (int i = _pi; i < _pn; i++) { len += (_path[i] - at).Length(); at = _path[i]; }
        return len;
    }

    /// Idzie po ścieżce; true, gdy dotarł.
    bool Advance(float speed, float dt, float turnRate = 6.5f, bool ease = true)
    {
        if (ease)
        {
            _spd = Mathf.MoveToward(_spd, speed, 3.5f * dt);
            speed = Mathf.Min(_spd, 0.35f + PathLeft() * 2.4f);
        }
        float left = speed * dt;
        while (_pi < _pn)
        {
            Vector3 d = _path[_pi] - _pos;
            float len = d.Length();
            if (len <= left + 1e-4f)
            {
                _pos = _path[_pi++];
                left -= len;
                continue;
            }
            Vector3 dir = d / len;
            _pos += dir * left;
            TurnTo(YawTo(Vector3.Zero, dir), turnRate, dt);
            return false;
        }
        return true;
    }

    /// Cykl chodu z realnie przebytej drogi: ugięcie kolan, kołysanie bioder, przeciwruch barków i rąk.
    void Gait(Vector3 before, float dt)
    {
        Vector3 v = (_pos - before) / dt;
        float speed = v.Length();
        bool moving = speed > 0.06f;
        float run = Smooth(2.6f, 5.5f, speed);
        float along = moving ? Mathf.Abs((v / speed).Dot(Forward(_yaw))) : 0.4f;
        float amount = moving ? Mathf.Clamp(speed / 1.1f, 0.4f, 1f) * Mathf.Lerp(0.45f, 1f, along) : _turnSteps ? 0.45f : 0f;
        _walkAmt = MeshKit.Damp(_walkAmt, amount, moving || _turnSteps ? 11f : 8f, dt);
        if (_walkAmt < 0.004f) { _walkAmt = 0f; return; }

        float a = Mathf.Lerp(_m.StepDeg, 40f, run);
        float cycle = 4f * _m.LegLength * Mathf.Sin(a * Pi / 180f) * Mathf.Lerp(0.55f, 1f, _walkAmt) * Mathf.Lerp(1f, 1.35f, run);
        _gait += Tau * dt * (moving ? Mathf.Min(speed / cycle, 3.4f) : 1.9f);
        if (_gait > Tau) _gait -= Tau;

        float k = _walkAmt, sn = Mathf.Sin(_gait), cs = Mathf.Cos(_gait), waddle = _m.Waddle * k;
        float knee = Mathf.Lerp(_m.KneeDeg, 96f, run);
        LegCycle(sn, cs, a * k, knee * k, Ch.ThighR, Ch.KneeR, Ch.FootR);
        LegCycle(-sn, -cs, a * k, knee * k, Ch.ThighL, Ch.KneeL, Ch.FootL);
        _m.Layer(Ch.HipX, -0.02f * cs * waddle);
        _m.Layer(Ch.HipRoll, 1.6f * cs * waddle);
        _m.Layer(Ch.TorsoRoll, 2.2f * cs * waddle);
        _m.Layer(Ch.HipYaw, 5f * sn * k);
        _m.Layer(Ch.TorsoYaw, -10f * sn * k);
        _m.Layer(Ch.HeadRoll, -1.2f * cs * waddle);
        float swing = _m.Swing * k * Mathf.Lerp(21f, 52f, run);
        _m.Layer(Ch.ArmRX, -swing * sn);
        _m.Layer(Ch.ArmLX, swing * sn);
        _m.Layer(Ch.ElbowR, 8f * k * (1f - sn));
        _m.Layer(Ch.ElbowL, 8f * k * (1f + sn));
        if (run > 0f) _m.Layer(Ch.HipY, 0.05f * run * Mathf.Abs(sn));
    }

    void LegCycle(float sn, float cs, float thigh, float knee, Ch t, Ch n, Ch f)
    {
        _m.Layer(t, thigh * sn + knee * 0.22f * Mathf.Max(0f, cs));
        _m.Layer(n, 4f * _walkAmt + knee * Mathf.Max(0f, cs));
        _m.Layer(f, sn > 0f ? 11f * sn * _walkAmt : 20f * sn * _walkAmt);
    }

    // ------------------------------------------------------------------ pozy i mimika

    void Hip(bool right)
    {
        if (right) { _m.HoldR = Hold.Hip; _m.PoleR = new Vector3(1f, 0.05f, 0.45f); _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.7f); }
        else { _m.HoldL = Hold.Hip; _m.PoleL = new Vector3(-1f, 0.05f, 0.45f); _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.7f); }
    }

    void Behind(bool right)
    {
        if (right) { _m.HoldR = Hold.Back; _m.PoleR = new Vector3(1f, -0.2f, 0.7f); _m.Goal(Ch.IkR, 1f); }
        else { _m.HoldL = Hold.Back; _m.PoleL = new Vector3(-1f, -0.2f, 0.7f); _m.Goal(Ch.IkL, 1f); }
    }

    /// Ręce, gdy stoi przodem do sali. Każda sylwetka stoi inaczej.
    void StandArms()
    {
        float s = Mathf.Sin(_clock * 2.3f);
        switch (_m.Pose)
        {
            case Stance.Akimbo:
                Hip(true); Hip(false);
                _m.Goal(Ch.HipRoll, -4f); _m.Goal(Ch.TorsoRoll, 5f);
                break;
            case Stance.Parade:
                Behind(true); Behind(false);
                _m.Goal(Ch.Lean, -6f); _m.Goal(Ch.Shrug, 0.008f);
                _m.Goal(Ch.Tip, 0.3f * Mathf.Max(0f, s)); // kołysze się na palcach
                break;
            case Stance.Loom:
                Behind(false);
                _m.Goal(Ch.Lean, 9f); _m.Goal(Ch.NeckOut, 7f);
                _m.Goal(Ch.ArmRX, 30f); _m.Goal(Ch.ArmRY, 25f); _m.Goal(Ch.ElbowR, 78f + 5f * s); _m.Goal(Ch.CurlR, 0.55f);
                break;
            case Stance.Wide:
                _m.Goal(Ch.ArmRX, 26f + 7f * s); _m.Goal(Ch.ArmLX, 26f - 7f * s);
                _m.Goal(Ch.ArmRZ, 36f); _m.Goal(Ch.ArmLZ, 36f);
                _m.Goal(Ch.ElbowR, 62f); _m.Goal(Ch.ElbowL, 62f);
                _m.Goal(Ch.CurlL, 0.1f);
                break;
            default: // poprawia okulary, druga ręka przyciska notatki
                _m.Goal(Ch.ArmLX, 24f); _m.Goal(Ch.ArmLY, 48f); _m.Goal(Ch.ElbowL, 92f);
                _m.Goal(Ch.NeckOut, 5f);
                if (_st == TeacherState.Scanning && _t < 0.75f)
                {
                    _m.HoldR = Hold.Specs;
                    _m.PoleR = new Vector3(0.7f, -0.8f, 0f);
                    _m.Goal(Ch.IkR, 1f);
                }
                else { _m.Goal(Ch.ArmRX, 18f); _m.Goal(Ch.ArmRY, 40f); _m.Goal(Ch.ElbowR, 70f); }
                break;
        }
    }

    void WalkArms()
    {
        if (_m.Pose == Stance.Loom || _m.Pose == Stance.Parade) { Behind(true); Behind(false); }
        else { _m.Goal(Ch.ElbowR, 24f); _m.Goal(Ch.ElbowL, 24f); }
    }

    Lip Resting() => _m.Pose switch
    {
        Stance.Wide => Lip.Smile,
        Stance.Loom => Lip.Frown,
        Stance.Slouch => Lip.Frown,
        Stance.Akimbo => Lip.Smirk,
        _ => Lip.Flat,
    };

    void Face(Lip lip, float browY, float tilt, float asym)
    {
        _m.Mouth = lip;
        _m.Goal(Ch.BrowY, browY);
        _m.Goal(Ch.BrowTilt, tilt == 0f ? BaseBrow() : tilt);
        _m.Goal(Ch.BrowAsym, asym);
    }

    float BaseBrow() => _m.Pose switch
    {
        Stance.Wide => -9f,
        Stance.Slouch => -7f,
        Stance.Loom => 13f,
        _ => 8f,
    };

    void Squint()
    {
        Face(Lip.Frown, -0.01f, 16f, 0.3f);
        _m.Goal(Ch.LidU, 9f);
        _m.Goal(Ch.LidL, -15f);
        _m.Goal(Ch.NeckOut, 13f);
        _m.Goal(Ch.Lean, 10f);
    }

    void Say(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        _talk = Mathf.Clamp(0.35f + line.Length * 0.045f, 0.4f, 3.4f);
        Bus.RaiseTeacherSaid(line);
    }

    void SayScanLine()
    {
        int n = _cfg.ScanLines.Length;
        int i = G.Rng.Next(n);
        if (i == _lastLine) i = (i + 1) % n;
        _lastLine = i;
        Say(_cfg.ScanLines[i]);
    }

    void Talk(float dt)
    {
        if (_talk <= 0f) return;
        _talk -= dt;
        float beat = Mathf.Sin(_clock * 21f) + 0.7f * Mathf.Sin(_clock * 13.3f);
        _m.Mouth = beat > 0.45f ? Lip.Open : beat > -0.5f ? Lip.Small : _st == TeacherState.Catching ? Lip.Grit : Lip.Flat;
        _m.Layer(Ch.HeadPitch, 1.8f * Mathf.Sin(_clock * 9f));
    }

    // ------------------------------------------------------------------ testy

    /// Wymusza stan w typowym miejscu i zatrzymuje w nim AI. Turning przechodzi w trzymany Scanning, TurningBack w Writing, Walking staje na końcu przejścia.
    /// Zdejmuje to ResetForLevel albo zmiana fazy na Menu, Caught, TimeUp lub Won.
    public void DebugForce(TeacherState s)
    {
        _farewell = false;
        _alert = _fake = false;
        _sayAt = -1f;
        _talk = _scratch = _attn = 0f;
        Vector3 tip = Chalk();
        _pos = new Vector3(WantX(tip), 0f, Layout.TeacherWriteZ);
        _yaw = _headYaw = _headAim = 0f;
        _hand = tip;
        switch (s)
        {
            case TeacherState.Writing: BeginWriting(0f); break;
            case TeacherState.Pausing: BeginPausing(_cfg.TellTime, false); break;
            case TeacherState.Turning: BeginTurning(); break;
            case TeacherState.Scanning:
                BeginTurning();
                _yaw = _yaw1;
                _headYaw = _headAim = YawTo(_pos, ScanPoint(0));
                BeginScanning();
                _sayAt = -1f;
                break;
            case TeacherState.TurningBack:
                _yaw = _headYaw = _headAim = FacingClass();
                BeginTurningBack();
                break;
            case TeacherState.Walking:
                _pos = new Vector3(Layout.AisleX, 0f, -1.2f);
                _yaw = _headYaw = _headAim = Pi;
                BeginWalking();
                _spd = _cfg.WalkSpeed;
                break;
            case TeacherState.Investigating:
                _pos = new Vector3(Layout.AisleX, 0f, InspectZ);
                _yaw = _headYaw = _headAim = YawTo(_pos, PlayerPoint());
                BeginInvestigating();
                GoLeg(Leg.Stare, 2.2f);
                break;
            case TeacherState.Catching:
                _pos = CatchPos;
                _yaw = _headYaw = _headAim = YawTo(_pos, PlayerPoint());
                BeginCatching();
                _t = Jolt + _runDur;
                break;
        }
        _forced = true;
        Place();
        _m.Settle();
    }
}
