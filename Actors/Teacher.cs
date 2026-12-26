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

    /// Etapy wewnątrz Walking, Investigating i Asking.
    enum Leg { Out, Stop, Stare, Hm, TurnAway, Back, Tense, LookBack, Quiz, AskGo, AskWait, AskEnd }
    /// Jak wygląda odwrócona uwaga: wytyka palcem, słucha i tłumaczy, zaciekawiony, tylko zerka, kłania się.
    enum Mood { Point, Listen, Curious, Glance, Greet }

    const float Pi = Mathf.Pi, Tau = Mathf.Tau;
    const float AisleFrontZ = -3f, AisleBackZ = 2.6f, InspectZ = 3f, CatchTime = 1.4f, Jolt = 0.16f;
    const float CrossZ = 2.95f; // przesmyk za trzecim rzędem, łączy oba przejścia
    const float FrontZ = -3.1f; // przed tą linią wraca do tablicy samym obrotem
    static readonly Vector3 CatchPos = new(-2.28f, 0f, 2.98f);
    static readonly Vector3 PackPos = new(Layout.TeacherDesk.X - 0.1f, 0f, Layout.TeacherDesk.Z - 0.68f);

    static readonly Vector3 AskPos = new(-0.8f, 0f, -3.2f);
    static readonly string[] StruckLines = { "Kto. To. Zrobił.", "Papier jest do pisania. Nie do plucia.", "Policzę do trzech. Liczyć umiem." };
    static readonly string[] CuriousLines = { "Hm?", "Co tam stuka?", "Mysz? Na trzecim piętrze?" };

    /// W czytelni zdarzenia zajmują bibliotekarkę, a nie prowadzącego. Ustawia Game.
    public Library? Desk;
    public Party? Host;                // na Wigilii uwagą rządzi Party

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
    const float SuspectFrom = 0.45f;   // od tylu podejrzeń mówi już o ostatniej ławce
    string _lastLine = "";
    const string TunedLine = "Zwiększam częstotliwość próbkowania pana.";
    bool _tuned;                       // Automatyka: powiedział już, że zna rytm gracza
    float _lineIn = -1f;               // za ile powie kwestię lekcji, gdy najpierw prosił o telefon
    bool _said;

    // odwrócona uwaga, kulka w głowę, kartkówka, odpytywanie
    Mood _mood;
    Vector3 _focus, _focusAt, _base, _step;
    float _focusLeft, _focusT, _peek, _struck, _flinch, _backMul = -1f;
    float _quizLeft, _spotT, _dealT, _dealCd, _askLeft;
    bool _frozen, _pleased;
    int _dealTo;
    readonly bool[] _dealt = new bool[12];
    readonly MeshInstance3D[] _cards = new MeshInstance3D[12];
    readonly float[] _cardT = new float[12];
    readonly Vector3[] _cardFrom = new Vector3[12];

    // finały
    bool _farewell, _forced;
    bool _phoneOut, _vapeOut;   // co gracz miał w rękach w ostatniej klatce gry
    float _farT, _runDur;

    public void Build()
    {
        Bus.Noise += OnNoise;
        Bus.PelletHit += OnPelletHit;
        Bus.TeacherSaid += OnSaid;
        for (int i = 0; i < _cards.Length; i++)
        {
            _cards[i] = MeshKit.Box(this, new Vector3(0.148f, 0.003f, 0.21f), Palette.Paper, Vector3.Zero);
            _cards[i].Visible = false;
        }
        ResetForLevel(G.Level);
    }

    public override void _ExitTree()
    {
        Bus.Noise -= OnNoise;
        Bus.PelletHit -= OnPelletHit;
        Bus.TeacherSaid -= OnSaid;
    }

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
        _stage = TeacherStage.None;
        Visible = true;
        PlanBoardRate();
        ResetAi();
        _phase = G.S.Phase;
    }

    void ResetAi()
    {
        G.S.BoardProgress = 0f;
        G.S.Gaze = 0f;
        _farewell = _forced = _alert = _fake = _said = _phoneOut = _vapeOut = false;
        _gaze = _attn = _talk = _scratch = _walkAmt = _gait = _spd = _t = 0f;
        DropAll();
        _flinch = _focusT = _askLeft = 0f;
        _backMul = -1f;
        CollectCards();
        _lastLine = "";
        _lineIn = -1f;
        _tuned = false;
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
        if (_stage == TeacherStage.Off) return;
        if (_phase == GamePhase.Playing) { _phoneOut = G.X.On && s.PhoneRaise > 0.1f; _vapeOut = s.VapeRaise > 0.1f; }
        _clock += dt;
        _t += dt;
        _legT += dt;
        _attn = Mathf.Max(0f, _attn - dt);
        _struck = Mathf.Max(0f, _struck - dt);
        _quizLeft = Mathf.Max(0f, _quizLeft - dt);
        _turnSteps = false;

        _m.Neutral();
        Vector3 before = _pos;
        float gaze = 0f;
        if (_stage != TeacherStage.None) TickStage(dt);
        else if (_farewell) TickFarewell(dt);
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
                case TeacherState.Distracted: gaze = TickDistracted(dt); break;
                case TeacherState.Asking: gaze = TickAsking(dt); break;
            }
        if (_flinch > 0f) Flinch(dt);
        if (G.H.Here && _phase == GamePhase.Playing) Tense();
        FlyCards(dt);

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
            case GamePhase.Shop:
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
        if (_phase != GamePhase.Playing || _farewell) return;
        if (cause != "snitch" && G.S.Mod.NoiseMask > 0.5f) return; // radiowęzeł zagłusza wszystko oprócz donosu
        if (cause == "hiccup")
        {
            if (!G.Chance(0.35f)) return;
            strength = 0.2f;
        }
        if (strength < 0.1f) return;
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
                if (_leg == Leg.Out || _leg == Leg.Quiz) { if (aimed) _attn = Mathf.Max(_attn, 1f + strength); }
                else if (_leg == Leg.Stop) { Extend(0.4f + 0.8f * strength); if (aimed) _attn = 3f; }
                else if (_leg == Leg.LookBack) Extend(0.4f + 0.6f * strength);
                else if (_leg == Leg.Back && aimed) GoLeg(Leg.Tense, Mathf.Max(0.25f, quick));
                break;
            case TeacherState.Distracted: // kaszel i donos na chwilę go wyrywają, reszta ginie w zamieszaniu
                if (cause == "cough" || cause == "snitch") _peek = Mathf.Max(_peek, 0.5f + 0.6f * strength);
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
        _writeLeft = G.R.WriteTime(_cfg, _st is TeacherState.TurningBack or TeacherState.Walking);
        if (_alert) { _writeLeft = 0.35f; }
        _scratch = scratch;
        _stepping = false;
        _extended = 0f;
        if (Idle && G.S.BoardProgress >= 0.999f) G.S.BoardProgress = 0f;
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

        bool writes = !far && !scratching, dark = s.Mod.Dark > 0.5f;
        if (writes) s.BoardProgress = Mathf.Min(1f, s.BoardProgress + BoardRate() * (dark ? 0.55f : 1f) * dt);

        // Kreda goni czubek pisma; po zapełnieniu tablicy podkreśla wynik.
        Vector3 aim = tip;
        if (s.BoardProgress >= 0.999f) aim += new Vector3(Mathf.Sin(_clock * 2.4f) * 0.22f - 0.15f, -0.08f, 0f);
        else if (writes) aim += new Vector3(Mathf.Sin(_clock * 11f) * 0.012f, Mathf.Sin(_clock * 19f) * 0.022f, 0f);
        _hand = MeshKit.Damp(_hand, aim, writes ? (dark ? 12f : 28f) : 9f, dt);
        WritingArm(far ? 0f : 1f);
        BackArm();

        _look = tip;
        AimHead(dt, 8f);
        _m.Layer(Ch.HeadRoll, writes ? Mathf.Sin(_clock * 2.1f) * 2.5f : 0f);
        _m.Layer(Ch.TorsoRoll, writes ? Mathf.Sin(_clock * 3.3f) * 0.8f : 0f);

        if (dark) // nos przy tablicy, szuka po omacku własnych cyfr
        {
            _m.Goal(Ch.NeckOut, 17f + 5f * Mathf.Sin(_clock * 1.3f));
            _m.Goal(Ch.Lean, 11f);
            _m.Goal(Ch.HeadRoll, 7f * Mathf.Sin(_clock * 0.9f));
        }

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
                BeginPausing(_alert ? 0.45f * _cfg.TellTime : _cfg.TellTime * G.R.Tell, fake);
            }
        }
    }

    float BoardRate()
    {
        float goal = 0.85f * _cfg.Duration;
        float mean = 1f / (goal * _writeShare);
        if (Idle) return mean;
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
        bool knows = G.R.On && G.R.Level > RegulatorState.Known;      // zna rytm: patrzy od razu na ostatnią ławkę
        PlanScan(_scanLeft, _alert || knows);
        if (_alert || knows) _attn = _cfg.TurnTime + (_alert ? 1.2f : 1.8f * G.R.Level);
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
        bool struck = _struck > 0f; // trafiony najpierw podskakuje, dopiero potem się obraca
        float p = Mathf.Clamp((struck ? _t - 0.2f : _t) / _dur, 0f, 1f);
        _yaw = _yaw0 + (_yaw1 - _yaw0) * BodyTurn(p);
        _head1 = Near(YawTo(_pos, ScanPoint(0)), _yaw1);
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
        Face(struck ? Lip.Grit : Lip.Flat, 0.004f, struck ? 16f : 6f, 0f);
        if (struck) { ClutchHead(true); ClutchHead(false); }
        _turnSteps = p > 0f;

        if (p >= 1f) BeginScanning();
        return GazeNow() * Smooth(0.5f, 1f, p);
    }

    void BeginScanning()
    {
        if (_struck > 0f) { _sayAt = -1f; Say(StruckLines[G.Rng.Next(StruckLines.Length)]); }
        else _sayAt = _phase == GamePhase.Playing && _cfg.ScanLines.Length > 0 && (Tuned || G.Chance(0.5f)) ? G.Rand(0.2f, 0.45f) * _scanLeft : -1f;
        Go(TeacherState.Scanning);
        _dur = _scanLeft;
    }

    float TickScanning(float dt)
    {
        int i = 0;
        while (i < _ptN - 1 && _t > _ptEnd[i]) i++;
        bool lured = Lured(), player = lured || _attn > 0f || _ptPlayer[i], dark = G.S.Mod.Dark > 0.5f, struck = _struck > 0f;
        _look = player ? PlayerPoint() : ScanPoint(i);
        AimHead(dt, struck ? 12f : dark ? 4.5f : lured ? 11f : 8.5f);
        float rel = Mathf.Wrap(YawTo(_pos, _look) - FacingClass(), -Pi, Pi);
        TurnTo(FacingClass() + rel * 0.4f, 3.5f, dt);

        StandArms();
        if (lured) Squint();
        else if (_attn > 0f) Face(Lip.Flat, 0.012f, 9f, 1f);
        else Face(player ? Lip.Flat : Resting(), 0f, 0f, player ? 0.35f : 0f);
        if (dark && !lured) // mruży oczy i ostrożnie wodzi głową
        {
            _m.Goal(Ch.LidU, 11f); _m.Goal(Ch.LidL, -15f);
            _m.Goal(Ch.NeckOut, 14f + 3f * Mathf.Sin(_clock * 1.7f));
            _m.Goal(Ch.HeadRoll, 6f * Mathf.Sin(_clock * 1.1f));
        }
        if (struck) // masuje potylicę i szuka winnego
        {
            Face(Lip.Grit, -0.008f, 19f, 0.4f);
            _m.Goal(Ch.LidU, 26f); _m.Goal(Ch.LidL, -20f);
            _m.Goal(Ch.Lean, 10f); _m.Goal(Ch.NeckOut, 10f);
            if (_t < 1.3f) { ClutchHead(false); _m.Goal(Ch.CurlL, 0.4f + 0.25f * Mathf.Sin(_clock * 17f)); }
        }

        if (_sayAt >= 0f && _t >= _sayAt) { _sayAt = -1f; SayScanLine(); }

        if (_t >= _dur && !_forced)
        {
            bool play = _phase == GamePhase.Playing, front = _pos.Z < FrontZ;
            if (play && G.S.Suspicion > 0.6f) BeginInvestigating();
            else if (QuizGoesOn()) ResumeQuiz();
            else if (front && play && G.S.TimeLeft > 5f && G.Chance(_cfg.WalkChance)) BeginWalking();
            else if (front) BeginTurningBack();
            else BeginTurnAway(); // trafiony kulką między ławkami
        }
        return GazeNow();
    }

    /// calm >= 0: wraca nie ze skanu, tylko z odwróconej uwagi; to mnożnik wzroku na czas powrotu.
    void BeginTurningBack(float calm = -1f)
    {
        _backMul = calm;
        _yaw0 = _yaw;
        _yaw1 = _yaw0 + Mathf.PosMod(-_yaw0, Tau); // dalej w lewo, czyli od okien i gracza
        if (calm >= 0f && _yaw1 - _yaw0 > Pi * 1.2f) _yaw1 -= Tau;
        _head0 = _headYaw;
        _alert = false;
        Go(TeacherState.TurningBack);
        _dur = Mathf.Max(0.15f, Mathf.Max(_cfg.TurnTime * 0.95f, (_pos.Z - Layout.TeacherWriteZ) / 1.7f));
        _hand = _pos + new Vector3(0.3f, 1.35f, -0.35f);
    }

    float TickTurningBack(float dt)
    {
        float p = Mathf.Clamp(_t / _dur, 0f, 1f);
        Vector3 tip = Chalk();
        _yaw = _yaw0 + (_yaw1 - _yaw0) * BodyTurn(p);
        if (_pos.Z > Layout.TeacherWriteZ) _pos.Z = Mathf.MoveToward(_pos.Z, Layout.TeacherWriteZ, 1.8f * dt); // krok z powrotem
        _head1 = Near(YawTo(_pos, tip), _yaw1);
        LeadHead(_head0 + (_head1 - _head0) * HeadTurn(p));
        _look = tip;
        AimPitch(dt, 8f);
        _m.Goal(Ch.Crouch, 0.14f * Mathf.Sin(Mathf.Clamp(p / 0.35f, 0f, 1f) * Pi));
        _m.Goal(Ch.ArmRZ, 26f); _m.Goal(Ch.ArmLZ, 20f); _m.Goal(Ch.ElbowR, 60f);
        _m.Goal(Ch.TorsoRoll, 5f * Mathf.Sin(p * Pi));
        Face(Resting(), 0f, 0f, 0f);
        _turnSteps = true;
        float g = BackGaze() * (1f - Smooth(0f, 0.4f, p));
        if (p >= 1f)
        {
            _hand = _pos + new Vector3(0.3f, 1.35f, -0.35f);
            BeginWriting(0f);
        }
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
        else CrossOver();
        _path[_pn++] = new Vector3(Layout.AisleX, 0f, z);
    }

    static float AisleOf(float x) => x > 0f ? -Layout.AisleX : Layout.AisleX;

    /// Z prawego przejścia do lewego tylko przesmykiem za trzecim rzędem, inaczej szedłby przez ławki.
    void CrossOver()
    {
        if (_pos.X < 0.2f) return;
        if (Mathf.Abs(_pos.Z - CrossZ) > 0.2f) _path[_pn++] = new Vector3(-Layout.AisleX, 0f, CrossZ);
        _path[_pn++] = new Vector3(Layout.AisleX, 0f, CrossZ);
    }

    /// Dopisuje drogę spomiędzy ławek na przód sali, najbliższym przejściem.
    void PathToFront(float z)
    {
        if (_pos.Z <= z) return;
        float x = AisleOf(_pos.X);
        if (Mathf.Abs(_pos.X - x) > 0.25f) _path[_pn++] = new Vector3(x, 0f, _pos.Z);
        _path[_pn++] = new Vector3(x, 0f, z);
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
            case Leg.Quiz: return TickQuiz(dt);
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

    void BeginTurnAway(float calm = -1f)
    {
        _backMul = calm;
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
        float g = BackGaze() * (1f - Smooth(0f, 0.4f, p));
        if (p >= 1f)
        {
            _spd = 0f;
            BeginBack();
        }
        return g;
    }

    void BeginBack()
    {
        _pn = _pi = 0;
        PathToFront(AisleFrontZ);
        _path[_pn++] = new Vector3(WantX(Chalk()), 0f, Layout.TeacherWriteZ);
        GoLeg(Leg.Back, 0f);
        Go(TeacherState.Walking);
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
        _quizLeft = 0f;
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
                bool sniff = _legT > 0.9f && _legT < 1.5f && (!G.X.On || G.X.Smoked);
                float under = G.X.Smoked ? 1.5f : 0.9f; // na egzaminie zagląda też pod blat, a wącha tylko, gdy było co
                if (G.X.On && _legT > under && _legT < under + 0.65f) _look = eye + new Vector3(0f, -0.55f, -0.3f);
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
                _m.Layer(Ch.NeckOut, sniff ? 2.2f * Mathf.Sin(_legT * 30f) : 0f); // wącha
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

    // ------------------------------------------------------------------ odwrócona uwaga

    /// Można mu przerwać: zdarzenia i kulki czekają, aż przestanie zajmować się graczem.
    public bool Interruptible => G.L.On ? Desk?.Interruptible ?? false : G.P.On ? Host?.Interruptible ?? false : _m != null && G.S.Phase == GamePhase.Playing && !_farewell && _struck <= 0f
        && _st is TeacherState.Writing or TeacherState.Pausing or TeacherState.Turning or TeacherState.Scanning or TeacherState.TurningBack or TeacherState.Walking;

    bool CanAct => _m != null && G.S.Phase == GamePhase.Playing && !_farewell && !_forced;

    /// Kasuje wszystko, co było rozpoczęte: skan z kwestią, kulkę, skupienie, kartkówkę.
    void DropAll()
    {
        _alert = _fake = false;
        _sayAt = -1f;
        _struck = _peek = _focusLeft = _quizLeft = _dealT = 0f;
    }

    /// Patrzy na punkt przez seconds. Bez efektu, gdy właśnie zajmuje się graczem.
    public void Focus(Vector3 point, float seconds, string? line = null)
    {
        if (G.L.On) Desk?.Focus(point, seconds, line);
        else if (G.P.On) Host?.Focus(point, seconds, line);
        else TryFocus(point, seconds, line, line != null ? Mood.Point : Mood.Listen);
    }

    /// Jak Focus, tylko zamiast wytykać palcem kłania się gościowi.
    public void Greet(Vector3 point, float seconds, string line) => TryFocus(point, seconds, line, Mood.Greet);

    void TryFocus(Vector3 point, float seconds, string? line, Mood mood)
    {
        if (!CanAct || _st is TeacherState.Investigating or TeacherState.Catching or TeacherState.Asking) return;
        BeginFocus(point, seconds, line, mood);
    }

    /// Płynnie przesuwa punkt trwającego skupienia.
    public void MoveFocus(Vector3 point)
    {
        if (G.L.On) { Desk?.MoveFocus(point); return; }
        if (G.P.On) { Host?.MoveFocus(point); return; }
        if (_st == TeacherState.Distracted) _focusAt = point;
    }

    /// Kończy skupienie i kartkówkę. W innych stanach nic nie robi.
    public void EndFocus()
    {
        if (G.L.On) { Desk?.EndFocus(); return; }
        if (G.P.On) { Host?.EndFocus(); return; }
        if (_m == null || _forced) return;
        _quizLeft = 0f;
        if (_st == TeacherState.Distracted || (_st == TeacherState.Walking && _leg == Leg.Quiz)) BackToBoard();
    }

    void BeginFocus(Vector3 point, float seconds, string? line, Mood mood)
    {
        bool fresh = _st != TeacherState.Distracted;
        if (fresh)
        {
            float quiz = _quizLeft; // kulka w ścianę tylko przerywa kartkówkę
            _frozen = _st is TeacherState.Writing or TeacherState.Pausing;
            DropAll();
            _quizLeft = quiz;
            _base = _pos;
            _focus = point;
        }
        if (fresh || (point - _focusAt).Length() > 0.8f)
        {
            _focusT = 0f;
            _step = StepGoal(point);
        }
        _focusAt = point;
        _mood = mood;
        _focusLeft = Mathf.Max(_focusLeft, Mathf.Max(0.3f, seconds));
        if (fresh) Go(TeacherState.Distracted);
        if (line != null) Say(line);
    }

    /// Krok lub dwa w stronę punktu, liczone od miejsca, w którym go to zastało. Omija biurko i ławki.
    Vector3 StepGoal(Vector3 point)
    {
        Vector3 d = new(point.X - _base.X, 0f, point.Z - _base.Z);
        float len = d.Length();
        if (len < 1.2f) return _pos;
        Vector3 to = _base + d / len * Mathf.Min(0.75f, len - 1.1f);
        if (_base.Z < AisleFrontZ + 0.1f)
        {
            to.Z = Mathf.Clamp(to.Z, Mathf.Min(_base.Z, Layout.TeacherWriteZ), Mathf.Max(_base.Z, -3.3f));
            to.X = Mathf.Clamp(to.X, -3.1f, to.Z > -3.95f ? 1.55f : 2.1f);
            return to;
        }
        if (Mathf.Abs(_base.X - AisleOf(_base.X)) > 0.3f) return _pos; // w przesmyku nie ma gdzie
        return new Vector3(_base.X, 0f, Mathf.Clamp(to.Z, AisleFrontZ, CrossZ));
    }

    float TickDistracted(float dt)
    {
        _focusLeft -= dt;
        _focusT += dt;
        _peek = Mathf.Max(0f, _peek - dt);
        _focus = MeshKit.Damp(_focus, _focusAt, 7f, dt);
        bool peek = _peek > 0f;
        Vector3 at = peek ? PlayerPoint() : _focus;
        float want = YawTo(_pos, at), off = Mathf.Abs(Mathf.Wrap(want - _yaw, -Pi, Pi));

        // Najpierw źrenice i głowa, ułamek sekundy później tułów, na końcu krok.
        _look = at;
        AimHead(dt, 12f);
        if (_focusT > 0.16f)
        {
            TurnTo(want, _mood == Mood.Glance ? 6f : 7.5f, dt);
            _turnSteps = off > 0.3f;
        }
        Vector3 d = _step - _pos;
        float len = d.Length();
        if (_focusT > 0.35f && len > 0.002f) _pos += d * Mathf.Min(1f, 1.3f * dt / len);

        if (_quizLeft > 0f && !G.X.On) HoldPapers();
        if (peek) { _m.Goal(Ch.ElbowR, 42f); Face(Lip.Flat, 0.014f, 9f, 1f); }
        else FocusPose(at, 1f - Smooth(0.5f, 1.1f, off));

        if (_focusT < 0.4f) // „co?!”: brwi w górę, barki w górę, kreda zamiera przy tablicy
        {
            float k = 1f - Smooth(0.2f, 0.4f, _focusT);
            _m.Goal(Ch.Shrug, 0.075f * k);
            _m.Goal(Ch.BrowY, 0.03f);
            _m.Goal(Ch.LidU, 66f);
            _m.Mouth = Lip.Small;
            _m.Layer(Ch.HipY, 0.035f * Mathf.Sin(Mathf.Clamp(_focusT / 0.2f, 0f, 1f) * Pi));
            if (_frozen && _focusT < 0.32f)
            {
                _m.ChalkInHand = true;
                _m.HoldR = Hold.World;
                _m.HandR = _hand;
                _m.PoleR = new Vector3(0.9f, -0.7f, 0.25f);
                _m.Goal(Ch.IkR, 1f);
                _m.Goal(Ch.PointR, 0f);
                _m.Goal(Ch.CurlR, 0.75f);
            }
        }

        float gaze = Cone() * Tunnel(at);
        if (_focusLeft <= 0f && !_forced) BackToBoard();
        return gaze;
    }

    /// facing 0..1: na ile tułów jest już zwrócony do punktu.
    void FocusPose(Vector3 at, float facing)
    {
        float t = _focusT;
        switch (_mood)
        {
            case Mood.Point:
            {
                float w = Smooth(0.35f, 0.6f, t) * (1f - Smooth(2.1f, 2.4f, t)) * facing;
                if (w > 0f)
                {
                    PointAt(at, w, false);
                    _m.Goal(Ch.Lean, 8f);
                    _m.Goal(Ch.NeckOut, 7f);
                    Face(Lip.Frown, 0.004f, 14f, 0.5f);
                    return;
                }
                StandArms();
                Face(Lip.Flat, 0.006f, 9f, 1f);
                if (t > 2.6f) _m.Layer(Ch.FootL, 8f * Mathf.Max(0f, Mathf.Sin(_clock * 11f))); // przytupuje
                break;
            }
            case Mood.Listen:
                if (t < 2.4f) // słucha z ręką na brodzie
                {
                    _m.HoldL = Hold.Chin;
                    _m.PoleL = new Vector3(-0.7f, -0.9f, -0.2f);
                    _m.Goal(Ch.IkL, Smooth(0.35f, 0.7f, t));
                    _m.Goal(Ch.CurlL, 0.75f);
                    _m.Goal(Ch.ArmRX, 16f); _m.Goal(Ch.ArmRY, 48f); _m.Goal(Ch.ElbowR, 88f);
                    _m.Goal(Ch.HeadRoll, 9f);
                    _m.Layer(Ch.HeadPitch, -3f * Mathf.Max(0f, Mathf.Sin(t * 7f)));
                    Face(Lip.Flat, 0.012f, 4f, 0.7f);
                    break;
                }
                float a = Mathf.Sin(_clock * 3.1f), b = Mathf.Sin(_clock * 4.3f + 1f); // tłumaczy rękami
                _m.Goal(Ch.ArmRX, 44f + 15f * a); _m.Goal(Ch.ArmLX, 44f - 13f * b);
                _m.Goal(Ch.ArmRZ, 22f + 8f * b); _m.Goal(Ch.ArmLZ, 22f - 8f * a);
                _m.Goal(Ch.ElbowR, 78f + 20f * b); _m.Goal(Ch.ElbowL, 78f - 20f * a);
                _m.Goal(Ch.CurlL, 0.12f);
                _m.Goal(Ch.Lean, 6f + 3f * a);
                Face(Resting(), 0.012f + 0.008f * a, -4f, 0f);
                _talk = Mathf.Max(_talk, 0.15f);
                break;
            case Mood.Curious: // przekrzywia głowę jak gołąb
                Behind(true); Behind(false);
                _m.Goal(Ch.Lean, 13f);
                _m.Goal(Ch.NeckOut, 15f);
                _m.Goal(Ch.HeadRoll, 15f * Mathf.Sin(t * 2.6f));
                _m.Goal(Ch.LidL, -20f);
                Face(Lip.Small, 0.014f, 3f, 0.9f);
                break;
            case Mood.Greet: // ukłon z dłonią na krawacie, potem zapraszający gest w głąb sali
            {
                float bow = Smooth(0.35f, 0.7f, t) * (1f - Smooth(1.0f, 1.4f, t)), show = Smooth(1.4f, 1.8f, t) * (1f - Smooth(2.7f, 3.1f, t));
                _m.Layer(Ch.HeadPitch, -16f * bow);
                _m.Goal(Ch.Lean, 15f * bow);
                _m.Goal(Ch.TorsoRoll, 4f * show);
                _m.Goal(Ch.ArmLX, 22f); _m.Goal(Ch.ArmLY, 52f); _m.Goal(Ch.ElbowL, 92f);
                _m.Goal(Ch.ArmRX, 14f + 30f * show); _m.Goal(Ch.ArmRZ, 14f + 42f * show); _m.Goal(Ch.ElbowR, 34f);
                _m.Goal(Ch.CurlR, 0.08f);
                Face(Lip.Smile, 0.02f, -6f, 0f);
                break;
            }
            default:
                _m.Goal(Ch.ElbowR, 48f); _m.Goal(Ch.ArmRX, 14f);
                Face(Lip.Flat, 0.012f, 7f, 0.8f);
                break;
        }
    }

    /// Powrót spod drzwi, od gołębia albo z kartkówki do tablicy.
    void BackToBoard()
    {
        float mul = _st == TeacherState.Distracted ? Tunnel(_focus) : _st == TeacherState.Asking ? 0f : 1f;
        _focusLeft = _peek = 0f;
        _spd = 0f;
        if (QuizGoesOn()) ResumeQuiz();
        else if (_pos.Z < FrontZ) BeginTurningBack(mul);
        else if (Forward(_yaw).Z < -0.6f) BeginBack();
        else BeginTurnAway(mul);
    }

    // ------------------------------------------------------------------ kulki z papieru

    void OnPelletHit(PelletTarget what, int who, Vector3 at)
    {
        if (!CanAct) return;
        switch (what)
        {
            case PelletTarget.Teacher:
                BeginStruck();
                break;
            case PelletTarget.Wall:
                if (!Interruptible) break;
                if ((at - Layout.PlayerEye).Length() < 1.8f) TryFocus(PlayerPoint(), 2.2f, null, Mood.Curious);
                else TryFocus(at, 3f, G.Chance(0.5f) ? CuriousLines[G.Rng.Next(CuriousLines.Length)] : null, Mood.Curious);
                break;
            default:
                if (Interruptible && G.Chance(0.4f)) TryFocus(at, 0.9f, null, Mood.Glance);
                break;
        }
    }

    /// Kulka w głowę: podskok, ręce na potylicy, obrót prosto na gracza i długi skan.
    void BeginStruck()
    {
        if (_st == TeacherState.Catching) return;
        _flinch = 0.34f;
        if (_st is TeacherState.Investigating or TeacherState.Asking) return; // i tak wpatruje się w gracza
        float quiz = _quizLeft;
        DropAll();
        _quizLeft = quiz;
        _spd = 0f;
        _extended = 0f;
        _scanLeft = 3f;
        _struck = 4f;
        _attn = 4.5f;
        _ptN = 1;
        _ptPlayer[0] = true;
        _yaw0 = _yaw;
        _yaw1 = Near(YawTo(_pos, PlayerPoint()), _yaw0);
        _head0 = _headYaw;
        Go(TeacherState.Turning);
        _dur = 0.36f;
    }

    void Flinch(float dt)
    {
        _flinch -= dt;
        float k = Mathf.Sin(Mathf.Clamp(1f - _flinch / 0.34f, 0f, 1f) * Pi);
        _m.Layer(Ch.HipY, 0.11f * k);
        _m.Layer(Ch.HeadPitch, -15f * k);
        _m.Goal(Ch.Shrug, 0.08f);
        _m.Goal(Ch.BrowY, 0.032f);
        _m.Goal(Ch.LidU, 68f);
        _m.Mouth = Lip.Open;
    }

    /// Promień kontra sylwetka: kapsuła tułowia z nogami i kula głowy.
    public bool HitTest(Vector3 from, Vector3 dir, out Vector3 point)
    {
        point = from;
        if (_m == null || dir.LengthSquared() < 1e-8f) return false;
        dir = dir.Normalized();
        const float pellet = 0.03f;
        Vector3 head = _m.HeadPos, foot = _pos + new Vector3(0f, 0.3f, 0f);
        Vector3 neck = head - new Vector3(0f, _m.HeadR + _m.BodyR * 0.8f, 0f);
        float a = RayBall(from, dir, head, _m.HeadR + pellet), b = RayCapsule(from, dir, foot, neck, _m.BodyR + pellet);
        float t = a < 0f ? b : b < 0f ? a : Mathf.Min(a, b);
        if (t < 0f) return false;
        point = from + dir * t;
        return true;
    }

    /// Odległość do przodu kuli albo -1.
    static float RayBall(Vector3 o, Vector3 d, Vector3 c, float r)
    {
        Vector3 oc = o - c;
        float b = d.Dot(oc), h = b * b - oc.LengthSquared() + r * r;
        if (h < 0f) return -1f;
        float t = -b - Mathf.Sqrt(h);
        return t >= 0f ? t : -1f;
    }

    static float RayCapsule(Vector3 o, Vector3 d, Vector3 p, Vector3 q, float r)
    {
        Vector3 ax = q - p, op = o - p;
        float aa = ax.LengthSquared(), ad = ax.Dot(d), ao = ax.Dot(op);
        float a = aa - ad * ad, b = aa * d.Dot(op) - ao * ad, c = aa * op.LengthSquared() - ao * ao - r * r * aa;
        float h = b * b - a * c;
        if (a > 1e-5f)
        {
            if (h < 0f) return -1f;
            float t = (-b - Mathf.Sqrt(h)) / a, y = ao + t * ad;
            if (y > 0f && y < aa) return t >= 0f ? t : -1f;
            return RayBall(o, d, y <= 0f ? p : q, r);
        }
        return RayBall(o, d, ad > 0f ? p : q, r);
    }

    // ------------------------------------------------------------------ kartkówka

    /// Rozdaje karteczki: obchodzi oba przejścia mniej więcej w seconds i wraca do tablicy. Na egzaminie tylko chodzi i zagląda, bo arkusze już leżą.
    public void QuizWalk(float seconds)
    {
        if (!CanAct || _st is TeacherState.Investigating or TeacherState.Catching or TeacherState.Asking) return;
        DropAll();
        _quizLeft = Mathf.Max(5f, seconds);
        bool inside = _pos.Z > AisleFrontZ + 0.1f; // już między ławkami: zaczyna od swojego przejścia
        float x = inside ? AisleOf(_pos.X) : G.Chance(0.5f) ? Layout.AisleX : -Layout.AisleX;
        _pn = _pi = 0;
        if (!inside) _path[_pn++] = new Vector3(x, 0f, AisleFrontZ);
        else if (Mathf.Abs(_pos.X - x) > 0.25f) _path[_pn++] = new Vector3(x, 0f, _pos.Z);
        _path[_pn++] = new Vector3(x, 0f, CrossZ);
        _path[_pn++] = new Vector3(-x, 0f, CrossZ);
        _path[_pn++] = new Vector3(-x, 0f, AisleFrontZ);
        _spotT = 0f;
        _dealCd = 0.3f;
        for (int i = 0; i < _dealt.Length; i++) _dealt[i] = false;
        CollectCards();
        ResumeQuiz();
    }

    bool QuizGoesOn() => _quizLeft > 1.5f && _pi < _pn;

    void ResumeQuiz()
    {
        _spd = 0f;
        _lookFor = 0f;
        GoLeg(Leg.Quiz, 0f);
        Go(TeacherState.Walking);
    }

    float TickQuiz(float dt)
    {
        // Przy ławce gracza zwalnia i zagląda przez ok. 1.4 s, resztę czasu dzieli po równo.
        const float peep = 1.4f;
        bool waits = _spotT < peep;
        Vector3 spot = new(Layout.AisleX, 0f, CrossZ);
        float near = waits ? 1f - Smooth(0.25f, 1.3f, (spot - _pos).Length()) : 0f;
        if (near > 0.85f) _spotT += dt;
        float left = _quizLeft - (waits ? peep - _spotT + 0.6f : 0f);
        float speed = Mathf.Clamp(PathLeft() / Mathf.Max(0.6f, left), 1f, 2f) * Mathf.Lerp(1f, 0.16f, near);
        bool done = Advance(speed, dt);

        if (!G.X.On) Deal(dt);
        bool lured = Lured(), sees = Forward(_yaw).Z > 0f;
        _lookFor -= dt;
        if (_lookFor <= 0f)
        {
            _lookFor = G.Rand(0.6f, 1.1f);
            _lookPlayer = G.Chance(!sees ? 0.12f : _pos.Z > 0.6f ? 0.75f : 0.45f);
            _pts[0] = sees ? DeskAhead() : _pos + Forward(_yaw) * 2f + new Vector3(G.Rand(-1.4f, 1.4f), 1.1f, 0f);
        }
        bool player = lured || _attn > 0f || near > 0.3f || (_lookPlayer && _dealT <= 0f);
        _look = player ? PlayerPoint() : _dealT > 0f ? DeskCard(_dealTo) : _pts[0];
        AimHead(dt, 7.5f);

        WalkArms();
        if (!G.X.On) HoldPapers();
        if (_dealT > 0f)
        {
            Vector3 sh = _pos + new Vector3(0f, _m.ShoulderY, 0f);
            _m.HoldR = Hold.World;
            _m.HandR = sh + (DeskCard(_dealTo) - sh).Normalized() * 0.62f;
            _m.PoleR = new Vector3(0.8f, -0.4f, 0.5f);
            _m.Goal(Ch.IkR, 1f);
            _m.Goal(Ch.CurlR, 0.2f);
        }
        if (lured) Squint(); else Face(near > 0.3f ? Lip.Flat : Resting(), 0f, player ? 6f : 0f, player ? 0.6f : 0f);
        if (near > 0f && !lured) // zagląda w zeszyt
        {
            _m.Goal(Ch.Lean, 17f * near);
            _m.Goal(Ch.NeckOut, 14f * near);
        }
        float gaze = GazeNow();
        if (done || _quizLeft <= 0f) { _quizLeft = 0f; BackToBoard(); }
        return gaze;
    }

    /// Plik kartek przyciśnięty do boku, kreda odłożona.
    void HoldPapers()
    {
        _m.Papers = true;
        _m.ChalkInHand = false;
        _m.Goal(Ch.IkL, 0f);
        _m.Goal(Ch.ArmLX, Mathf.Lerp(10f, -16f, _walkAmt)); // w marszu niżej, bo wymach podrzuca dłoń
        _m.Goal(Ch.ArmLY, 34f); _m.Goal(Ch.ElbowL, 84f);
        _m.Goal(Ch.CurlL, 0.03f);
    }

    /// Miejsce karteczki na ławce i (kolumna + 3 * rząd).
    static Vector3 DeskCard(int i)
    {
        int c = i % 3, r = i / 3;
        return new Vector3(Layout.DeskX[c] + (c == 0 ? 0.3f : c == 1 ? 0f : -0.3f), Layout.DeskSize.Y + 0.012f, Layout.DeskZ[r] - 0.09f);
    }

    void Deal(float dt)
    {
        _dealT -= dt;
        _dealCd -= dt;
        if (_dealCd > 0f || Mathf.Abs(_pos.X) < 0.9f) return;
        for (int i = 0; i < _dealt.Length; i++)
        {
            if (_dealt[i]) continue;
            Vector3 d = DeskCard(i) - _pos;
            if (Mathf.Abs(d.X) > 1.7f || Mathf.Abs(d.Z) > 0.75f) continue;
            _dealt[i] = true;
            _dealTo = i;
            _dealT = 0.34f;
            _dealCd = 0.36f;
            _cardT[i] = 0f;
            _cardFrom[i] = _pos + new Vector3(d.X * 0.35f, 1.12f, d.Z * 0.35f);
            _cards[i].Visible = true;
            return;
        }
    }

    /// Kartki szybują z ręki na blat i leżą tam do końca lekcji.
    void FlyCards(float dt)
    {
        for (int i = 0; i < _cards.Length; i++)
        {
            if (_cardT[i] >= 1f) continue;
            _cardT[i] = Mathf.Min(1f, _cardT[i] + dt / 0.45f);
            float k = _cardT[i], lift = 0.12f * Mathf.Sin(k * Pi);
            _cards[i].Position = _cardFrom[i].Lerp(DeskCard(i), k * (2f - k)) + new Vector3(0f, lift, 0f);
            _cards[i].RotationDegrees = new Vector3(22f * Mathf.Sin(k * Pi), i * 47 % 31 - 15f + 70f * (1f - k), 14f * Mathf.Sin(k * Tau));
        }
    }

    void CollectCards()
    {
        for (int i = 0; i < _cards.Length; i++)
        {
            _cardT[i] = 1f;
            _cards[i].Visible = false;
        }
    }

    // ------------------------------------------------------------------ odpytywanie

    /// Staje przodem do gracza, celuje w niego kredą i czeka. Kończy EndAsk albo upływ seconds.
    public void Ask(float seconds)
    {
        if (!CanAct || _st == TeacherState.Catching) return;
        if (_st == TeacherState.Asking && _leg != Leg.AskEnd) { _askLeft = Mathf.Max(_askLeft, seconds); return; }
        BeginAsk(seconds);
    }

    /// Koniec odpytywania: skinienie albo kręcenie głową i notatka.
    public void EndAsk(bool pleased)
    {
        if (_m == null || _forced || _st != TeacherState.Asking || _leg == Leg.AskEnd) return;
        _pleased = pleased;
        GoLeg(Leg.AskEnd, pleased ? 1f : 1.5f);
    }

    void BeginAsk(float seconds)
    {
        DropAll();
        _askLeft = Mathf.Max(1f, seconds);
        _spd = 0f;
        _pn = _pi = 0;
        if (_pos.Z < -2f) _path[_pn++] = AskPos; // spomiędzy ławek pyta z miejsca, w którym go zastało
        GoLeg(Leg.AskGo, 0f);
        Go(TeacherState.Asking);
    }

    float TickAsking(float dt)
    {
        Vector3 eye = PlayerPoint();
        _look = eye;
        _askLeft -= dt;
        switch (_leg)
        {
            case Leg.AskGo:
                bool there = Advance(1.8f, dt);
                AimHead(dt, 11f);
                WalkArms();
                Face(Lip.Flat, 0.012f, 9f, 1f);
                if (there) GoLeg(Leg.AskWait, 0f);
                break;
            case Leg.AskWait:
                TurnTo(YawTo(_pos, eye), 8f, dt);
                AskPose(eye);
                AimHead(dt, 9f);
                if (_askLeft <= 0f && !_forced) EndAsk(false);
                break;
            default:
                TurnTo(YawTo(_pos, eye), 6f, dt);
                Verdict(dt);
                float k = Mathf.Clamp(_legT / Mathf.Max(0.1f, _legDur), 0f, 1f);
                if (k >= 1f) { BackToBoard(); return 0f; }
                return Cone() * (1f - Smooth(0.35f, 0.85f, k));
        }
        return Mathf.Max(0.02f, Smooth(0f, 0.5f, _t));
    }

    /// Najpierw kreda wycelowana w gracza, potem na zmianę: tupanie, zegarek, znowu kreda.
    void AskPose(Vector3 eye)
    {
        const float round = 4.7f;
        float t = _legT < 1.8f ? 0f : (_legT - 1.8f) % round;
        _m.Goal(Ch.Lean, 7f);
        if (_legT < 1.8f || t > 3.6f)
        {
            PointAt(eye, 1f, true);
            Hip(false);
            _m.Goal(Ch.Lean, 12f);
            _m.Goal(Ch.NeckOut, 9f);
            Face(Lip.Flat, -0.002f, 13f, 0.8f);
        }
        else if (t < 1.7f)
        {
            Hip(true); Hip(false);
            _m.Goal(Ch.HeadRoll, 8f);
            _m.Layer(Ch.FootR, 11f * Mathf.Max(0f, Mathf.Sin(_clock * 13f)));
            Face(Lip.Frown, 0.01f, 6f, 1f);
        }
        else // zegarek
        {
            _m.Goal(Ch.ArmLX, 26f); _m.Goal(Ch.ArmLY, 42f); _m.Goal(Ch.ElbowL, 100f); _m.Goal(Ch.CurlL, 0.8f);
            _m.Goal(Ch.ArmRX, 34f); _m.Goal(Ch.ArmRY, 46f); _m.Goal(Ch.ElbowR, 92f);
            _m.Goal(Ch.Shrug, 0.02f);
            _m.Layer(Ch.FootR, 11f * Mathf.Max(0f, Mathf.Sin(_clock * 13f)));
            Face(Lip.Small, 0.018f, 2f, 0.4f);
            if (t > 2f && t < 3.2f) _look = _m.WatchPos;
        }
    }

    void Verdict(float dt)
    {
        float t = _legT;
        if (_pleased) // brwi w górę i dwa skinienia
        {
            AimHead(dt, 8f);
            StandArms();
            _m.Goal(Ch.Lean, -2f);
            _m.Layer(Ch.HeadPitch, -17f * Mathf.Max(0f, Mathf.Sin(t * 12f)) * (1f - Smooth(0.75f, 1f, t)));
            Face(Lip.Smirk, 0.03f, -6f, 0f);
            _m.Goal(Ch.LidU, 58f);
            return;
        }
        // kręci głową, potem notuje na kartce
        float write = Smooth(0.45f, 0.75f, t);
        _m.Layer(Ch.HeadYaw, 15f * Mathf.Sin(t * 14f) * (1f - write));
        HoldPapers();
        _m.ChalkInHand = true;
        if (write > 0.3f) _look = _pos + Forward(_yaw) * 0.45f + new Vector3(0f, _m.ShoulderY - 0.25f, 0f);
        AimHead(dt, 8f);
        _m.Goal(Ch.ArmRX, 30f + 3f * Mathf.Sin(_clock * 23f)); _m.Goal(Ch.ArmRY, 52f); _m.Goal(Ch.ElbowR, 98f + 5f * Mathf.Sin(_clock * 31f));
        Face(Lip.Frown, -0.006f, 14f, 0f);
    }

    // ------------------------------------------------------------------ złapany

    /// Na egzaminie, gdy gracz wpadł z telefonem w ręce: zamiast grozić palcem wyciąga po niego dłoń.
    bool WantsPhone => G.X.On && _phoneOut;

    void BeginCatching()
    {
        _farewell = false;
        _said = false;
        _pn = _pi = 0;
        bool right = _pos.X > 0.2f && _pos.Z > -2.7f;
        if (right) CrossOver();
        if (_pos.Z < -2.7f) _path[_pn++] = new Vector3(Layout.AisleX, 0f, -2.6f);
        if (_pos.Z < 2.5f && !right) _path[_pn++] = new Vector3(Layout.AisleX + 0.05f, 0f, 2.75f);
        _path[_pn++] = CatchPos;
        float len = PathLeft();
        _runDur = Mathf.Clamp(len / 7.5f, 0.2f, CatchTime - Jolt - 0.03f);
        _spd = 0f;
        DropAll();
        Go(TeacherState.Catching);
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
            // Mocne wybicie z podskoku, przed ławką cofnięcie barków do hamowania.
            float brake = 1f - Smooth(0f, 0.16f, _runDur - run);
            _m.Goal(Ch.Lean, 20f + 9f * (1f - push) - 15f * brake);
            _m.Goal(Ch.ElbowR, 82f); _m.Goal(Ch.ElbowL, 82f);
            _m.Goal(Ch.CurlR, 1f); _m.Goal(Ch.CurlL, 1f);
            Face(Lip.Grit, -0.008f, 17f, 0f);
            _m.Goal(Ch.Glare, 1f);
            return Mathf.Max(0.6f, GazeNow());
        }

        // Wyrasta przed ławką: przysiad, wystrzał w górę, pochylenie i palec albo otwarta dłoń.
        bool phone = WantsPhone;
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
        _hand = eye - toEye * 0.44f + new Vector3(0f, phone ? -0.13f : -0.1f + 0.025f * wag, 0f) + across * 0.13f;
        _m.HoldR = Hold.World;
        _m.HandR = _hand;
        _m.PoleR = phone ? new Vector3(-0.35f, -0.9f, 0.15f) : new Vector3(0.75f, -0.8f, 0.5f); // łokieć przy ciele obraca dłoń wnętrzem w górę
        _m.Goal(Ch.IkR, Smooth(0.16f, 0.4f, arrived));
        _m.Goal(Ch.PointR, phone ? 0f : 1f);
        if (phone) _m.Goal(Ch.CurlR, arrived > 0.8f ? 0.08f + 0.45f * Mathf.Max(0f, Mathf.Sin(arrived * 8f)) : 0.05f); // palce: „dawaj, dawaj”
        _m.Goal(Ch.ArmRX, phone ? 70f : 150f); // zamach nad głową, zanim palec opadnie
        _m.Goal(Ch.ElbowR, 60f);
        Hip(false);

        Face(Lip.Grit, -0.01f, 21f, 0f);
        _m.Goal(Ch.LidU, arrived < 0.5f ? 60f : 30f);
        _m.Goal(Ch.LidL, -26f);
        if (!_said && arrived > 0.34f && (_phase == GamePhase.Caught || _forced))
        {
            _said = true;
            if (phone)
            {
                string ask = _vapeOut ? "Telefon poproszę. I to drugie też." : "Telefon poproszę.";
                Say(ask);
                _lineIn = Mathf.Max(1.8f, Voices.Length(Voices.Teacher(ask)) + 0.5f);
            }
            else Say(G.S.CaughtLine);
        }
        if (_lineIn > 0f && (_lineIn -= dt) <= 0f) Say(G.S.CaughtLine);
        if (arrived > 5f) _m.Layer(Ch.FootR, 9f * Mathf.Max(0f, Mathf.Sin(_clock * 13f))); // tupie
        return 1f;
    }

    // ------------------------------------------------------------------ koniec zajęć

    void BeginFarewell()
    {
        _farewell = true;
        _farT = 0f;
        _forced = false;
        DropAll();
        Go(TeacherState.TurningBack); // neutralny stan: żadnego polowania
        _pn = _pi = 0;
        if (_pos.Z > -2.6f) PathToFront(-2.75f);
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

    /// Sala żyje w tle: menu albo sklepik.
    bool Idle => _phase is GamePhase.Menu or GamePhase.Shop;

    Vector3 PlayerPoint() => _phase == GamePhase.Playing || _phase == GamePhase.Caught ? G.S.CameraPos : Layout.PlayerEye;

    /// Dym albo urządzenie na widoku przyciąga wzrok. Na egzaminie także telefon, ale tylko gdy ławka gracza jest w polu widzenia.
    bool Lured() => _phase == GamePhase.Playing && (G.S.Smoke > 0.25f || (G.S.VapeRaise > 0.4f && G.S.Duck < 0.6f)
        || (G.X.On && G.S.PhoneRaise > 0.4f && GazeNow() > 0.1f));

    /// 0..1 z kąta w poziomie między kierunkiem głowy a graczem.
    float Cone()
    {
        float a = Mathf.RadToDeg(Mathf.Abs(Mathf.Wrap(YawTo(_pos, PlayerPoint()) - _headYaw, -Pi, Pi)));
        return a <= 12f ? 1f
            : a <= 35f ? Mathf.Lerp(1f, 0.45f, (a - 12f) / 23f)
            : a <= 70f ? Mathf.Lerp(0.45f, 0.2f, (a - 35f) / 35f)
            : Mathf.Lerp(0.2f, 0f, Mathf.Clamp((a - 70f) / 35f, 0f, 1f));
    }

    /// Jak Cone, ale przodem do sali zawsze coś widzi kątem oka.
    float GazeNow() => Forward(_yaw).Z > 0.3f ? Mathf.Max(0.2f, Cone()) : Cone();

    /// Zapatrzony w punkt daleko od gracza nie widzi prawie nic poza tym punktem.
    float Tunnel(Vector3 at)
    {
        Vector3 d = at - PlayerPoint();
        return Mathf.Lerp(1f, 0.08f, Smooth(1.9f, 3.4f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z)));
    }

    float BackGaze() => _backMul >= 0f ? Cone() * _backMul : GazeNow();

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
        bool chasing = _st == TeacherState.Catching && _stage == TeacherStage.None && !_farewell;
        if (chasing)
            _walkAmt = Mathf.Min(_walkAmt, Smooth(0f, 0.12f, Jolt + _runDur - _t));
        if (_walkAmt < 0.004f) { _walkAmt = 0f; return; }

        float a = Mathf.Lerp(_m.StepDeg, 40f, run);
        float cycle = 4f * _m.LegLength * Mathf.Sin(a * Pi / 180f) * Mathf.Lerp(0.55f, 1f, _walkAmt) * Mathf.Lerp(1f, 1.35f, run);
        _gait += Tau * dt * (moving ? Mathf.Min(speed / cycle, 3.4f) : 1.9f);
        if (_gait > Tau) _gait -= Tau;

        float sn = Mathf.Sin(_gait), cs = Mathf.Cos(_gait);
        float sprint = chasing ? run : 0f;
        if (sprint > 0f) Sprint(sn, cs, _walkAmt * sprint);
        if (sprint >= 1f) return;

        float k = _walkAmt * (1f - sprint), waddle = _m.Waddle * k;
        float knee = Mathf.Lerp(_m.KneeDeg, 96f, run);
        LegCycle(sn, cs, a, knee, k, Ch.ThighR, Ch.KneeR, Ch.FootR);
        LegCycle(-sn, -cs, a, knee, k, Ch.ThighL, Ch.KneeL, Ch.FootL);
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
        if (run > 0f) _m.Layer(Ch.HipY, 0.05f * run * Mathf.Abs(sn) * (1f - sprint));
    }

    void LegCycle(float sn, float cs, float thigh, float knee, float k, Ch t, Ch n, Ch f)
    {
        _m.Layer(t, (thigh * sn + knee * 0.22f * Mathf.Max(0f, cs)) * k);
        _m.Layer(n, (4f + knee * Mathf.Max(0f, cs)) * k);
        _m.Layer(f, (sn > 0f ? 11f : 20f) * sn * k);
    }

    void Sprint(float sn, float cs, float k)
    {
        // Model opiera niższą stopę na ziemi. W fazie lotu unosimy obie naraz.
        float spread = sn * sn, flight = 0.11f * spread * spread;
        _m.Layer(Ch.HipY, _m.LegLength * flight * k);
        void LegPose(float stride, float swing, Ch thigh, Ch knee, Ch foot)
        {
            // Tor kostki w jednostkach długości nogi. Pięta wraca pod pośladek.
            float recovery = swing > 0f ? swing * swing : 0f;
            float forward = 0.52f * stride - 0.18f * recovery;
            float down = 0.9f + 0.04f * spread - flight - 0.45f * recovery;
            // Udo i goleń są równe, więc kierunek do kostki dzieli zgięcie na pół.
            float half = Mathf.Acos(Mathf.Min(1f, Mathf.Sqrt(forward * forward + down * down)));
            _m.Layer(thigh, Mathf.RadToDeg(Mathf.Atan2(forward, down) + half) * k);
            _m.Layer(knee, Mathf.RadToDeg(2f * half) * k);
            _m.Layer(foot, ((stride < 0f ? -23f : 5f) * spread * spread - 34f * recovery) * k);
        }
        LegPose(sn, cs, Ch.ThighR, Ch.KneeR, Ch.FootR);
        LegPose(-sn, -cs, Ch.ThighL, Ch.KneeL, Ch.FootL);

        // Barki kontrują biodra, przedramiona domykają wymach z opóźnieniem.
        float drive = (0.98f * sn - 0.2f * cs) * k;
        float pump = (36f + 12f * _m.Swing) * drive;
        _m.Layer(Ch.HipX, -0.024f * cs * k);
        _m.Layer(Ch.HipYaw, 8f * sn * k);
        _m.Layer(Ch.TorsoYaw, -20f * drive);
        _m.Layer(Ch.TorsoRoll, 4f * cs * k);
        _m.Layer(Ch.Shrug, 0.018f * spread * k);
        _m.Layer(Ch.ArmRX, -pump); _m.Layer(Ch.ArmLX, pump);
        float flex = 15f * (0.88f * sn - 0.47f * cs) * k;
        _m.Layer(Ch.ElbowR, -flex); _m.Layer(Ch.ElbowL, flex);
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

    /// Prawa ręka wyciągnięta w stronę punktu: palec albo kreda.
    void PointAt(Vector3 at, float weight, bool chalk)
    {
        Vector3 sh = _pos + new Vector3(0f, _m.ShoulderY, 0f) + Forward(_yaw).Cross(Vector3.Up) * (_m.ReachX - 0.14f);
        Vector3 dir = (at - sh).Normalized();
        _m.ChalkInHand = chalk;
        _m.HoldR = Hold.World;
        _m.HandR = sh + dir * (_m.ArmLength + 0.24f + 0.03f * Mathf.Sin(_clock * 9f)); // dźga powietrze
        _m.PoleR = new Vector3(0.75f, -0.8f, 0.4f);
        _m.Goal(Ch.IkR, weight);
        _m.Goal(Ch.PointR, chalk ? 0f : 1f);
        _m.Goal(Ch.CurlR, 0.7f);
    }

    void ClutchHead(bool right)
    {
        if (right) { _m.HoldR = Hold.Scalp; _m.PoleR = new Vector3(1f, 0.1f, 0.3f); _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.3f); }
        else { _m.HoldL = Hold.Scalp; _m.PoleL = new Vector3(-1f, 0.1f, 0.3f); _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.3f); }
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

    /// Hospitacja: barki przy uszach, brwi w górze, na skanie poluzowuje kołnierzyk. Sam wygląd: nie rusza głowy, kroków ani losowania.
    void Tense()
    {
        _m.Layer(Ch.Shrug, 0.022f + 0.003f * Mathf.Sin(_clock * 5.3f));
        _m.Layer(Ch.BrowY, 0.007f);
        _m.Layer(Ch.LidU, 7f);
        if (_st != TeacherState.Scanning || _struck > 0f) return;
        if (_t < 0.15f || _t > 1.6f) return;
        bool collar = _t > 0.4f;                 // najpierw puszcza rękę zza pleców, dopiero potem sięga
        _m.Goal(Ch.IkL, collar && _t < 1.35f ? 1f : 0f);
        if (!collar) return;
        _m.HoldL = Hold.Chin;
        _m.PoleL = new Vector3(-0.8f, -0.8f, -0.1f);
        _m.Goal(Ch.CurlL, 0.55f + 0.3f * Mathf.Sin(_clock * 13f));
    }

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
        if (!string.IsNullOrEmpty(line)) Bus.RaiseTeacherSaid(line);
    }

    /// Usta ruszają się przy każdej kwestii, także rzuconej przez zdarzenie.
    void OnSaid(string line) => _talk = Mathf.Max(Voices.Length(Voices.Teacher(line)), Mathf.Clamp(0.35f + line.Length * 0.045f, 0.4f, 3.4f));

    /// Właśnie rozgryzł rytm gracza i jeszcze się tym nie pochwalił.
    bool Tuned => !_tuned && G.R.On && G.R.Level > RegulatorState.Known;

    void SayScanLine()
    {
        if (_talk > 0.1f) return;                 // nie wchodzi sam sobie w słowo
        if (Tuned) { _tuned = true; _lastLine = TunedLine; Say(TunedLine); return; }
        var lines = G.S.Suspicion > SuspectFrom && _cfg.SuspectLines.Length > 0 ? _cfg.SuspectLines : _cfg.ScanLines;
        int n = lines.Length;
        int i = G.Rng.Next(n);
        if (lines[i] == _lastLine) i = (i + 1) % n;
        _lastLine = lines[i];
        Say(lines[i]);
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

    /// Wymusza stan w typowym miejscu i zatrzymuje w nim AI. Turning przechodzi w trzymany Scanning, TurningBack w Writing, Walking staje na końcu przejścia, Distracted patrzy na drzwi.
    /// Zdejmuje to ResetForLevel albo zmiana fazy na Menu, Caught, TimeUp lub Won.
    public void DebugForce(TeacherState s)
    {
        _farewell = false;
        DropAll();
        _flinch = 0f;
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
            case TeacherState.Distracted:
                _st = TeacherState.Writing; // zawsze od świeżego zwrotu
                BeginFocus(Layout.DoorPos, 600f, null, Mood.Point);
                break;
            case TeacherState.Asking:
                _pos = AskPos;
                _yaw = _headYaw = _headAim = YawTo(_pos, PlayerPoint());
                BeginAsk(600f);
                break;
        }
        _forced = true;
        Place();
        _m.Settle();
    }

    // ------------------------------------------------------------------ sceny końcowe

    // Vape w scenie: urządzenie przy ustach, koniec wdechu, wydech od i do (sekundy od Stage)
    const float VapeUp = 0.7f, PullEnd = 2.2f, BlowAt = 2.7f, BlowEnd = 4.3f;
    static readonly Vector3 StageSpot = new(Layout.AisleX - 0.12f, 0f, 2.75f), StageFar = new(-0.55f, 0f, -3.5f);

    TeacherStage _stage;
    bool _stageFar;                      // czeka przy tablicy
    float _stageSpeed, _chalkT = -1f;    // _chalkT: sekundy, odkąd sięga po kredę, -1 = nie sięga
    /// Na kogo patrzy w scenie (zwykle kamera).
    public Vector3 StageLook = Layout.PlayerEye;
    /// Stoi już nad ławką gracza, a nie przy tablicy ani w drodze.
    public bool StageHere => !_stageFar && _pi >= _pn;
    /// 1, gdy w scenie Vape właśnie wciąga albo wypuszcza dym (Finale podkłada pod to dźwięk).
    public float StagePull => _stage == TeacherStage.Vape && _legT > VapeUp && _legT < PullEnd ? 1f : 0f;
    public float StageBlow => _stage == TeacherStage.Vape && _legT > BlowAt && _legT < BlowEnd ? 1f : 0f;

    /// Wstawia prowadzącego w scenę końcową. None oddaje go zwykłej AI, Off chowa.
    public void Stage(TeacherStage s)
    {
        if (_m == null) return;
        bool jump = _stage is TeacherStage.None or TeacherStage.Off;
        _stage = s;
        Visible = s != TeacherStage.Off;
        _legT = _talk = 0f;
        _chalkT = -1f;
        if (s is TeacherStage.None or TeacherStage.Off || !jump) return;
        _farewell = false;
        StageAt(StageSpot, false);
    }

    /// Cofa go pod tablicę. Rusza stamtąd dopiero po StageCome.
    public void StageAway() => StageAt(StageFar, true);

    /// Idzie spod tablicy przejściem i staje nad ławką gracza.
    public void StageCome(float speed)
    {
        if (!_stageFar) return;
        _stageFar = false;
        _stageSpeed = speed;
        _path[0] = new Vector3(Layout.AisleX, 0f, -2.5f);
        _path[1] = StageSpot;
        _pn = 2;
        _pi = 0;
        _spd = 0f;
        Go(TeacherState.Walking);        // od tego zależą odgłosy kroków
    }

    /// Scena przewinięta: od razu stoi nad ławką.
    public void StageArrive() { if (!StageHere) StageAt(StageSpot, false); }

    /// Chowa urządzenie do kieszeni i podaje graczowi kredę.
    public void StageChalk() => _chalkT = 0f;

    void StageAt(Vector3 at, bool far)
    {
        if (_m == null) return;
        _stageFar = far;
        _pi = _pn = 0;
        _spd = 0f;
        _pos = at;
        _yaw = _headYaw = _headAim = YawTo(_pos, StageLook);
        _look = StageLook;
        if (_st != TeacherState.Writing) Go(TeacherState.Writing);
        Place();
        _m.Settle();
    }

    void TickStage(float dt)
    {
        _look = StageLook;
        _m.ChalkInHand = false;
        if (!_stageFar && _pi < _pn)
        {
            WalkArms();
            Face(Lip.Flat, -0.006f, 12f, 0f);
            if (Advance(_stageSpeed, dt)) { _legT = 0f; Go(TeacherState.Writing); }
            AimHead(dt, 8f);
            return;
        }
        TurnTo(YawTo(_pos, _look), 6f, dt);
        AimHead(dt, 8f);
        Behind(false);
        _m.Goal(Ch.Lean, 5f);
        if (_stage == TeacherStage.Linger)
        {
            Behind(true);
            Face(Lip.Flat, 0.012f, 2f, _legT % 5f > 3.4f ? 1f : 0f);
            return;
        }

        // Vape: do ust, wdech, opuszczenie i długi, zadowolony wydech. Potem trzyma je w garści, aż sięgnie po kredę.
        float t = _legT;
        Vector3 f = Forward(_headYaw), mouth = _m.HeadPos + f * 0.13f - new Vector3(0f, 0.115f, 0f);
        Vector3 side = f.Cross(Vector3.Up), rest = _pos + f * 0.34f + side * 0.2f + new Vector3(0f, _m.ShoulderY - 0.20f, 0f);
        float up = Smooth(0f, VapeUp, t) * (1f - Smooth(PullEnd, 2.8f, t));
        Vector3 hand = rest.Lerp(mouth - new Vector3(0f, 0.085f, 0f), up) + side * 0.05f * Mathf.Sin(up * Pi);
        bool chalk = false;
        if (_chalkT >= 0f)
        {
            _chalkT += dt;
            chalk = _chalkT > 0.45f;
            Vector3 pocket = _pos + f * 0.06f + side * 0.30f + new Vector3(0f, 0.92f, 0f);
            Vector3 offer = _pos + f * 0.62f + side * 0.10f + new Vector3(0f, _m.ShoulderY - 0.20f, 0f);
            hand = hand.Lerp(pocket, Smooth(0f, 0.4f, _chalkT)).Lerp(offer, Smooth(0.5f, 1.1f, _chalkT));
        }
        _m.DeviceInHand = !chalk;
        _m.ChalkInHand = chalk;
        _m.HoldR = Hold.World;
        _m.HandR = hand;
        _m.PoleR = new Vector3(0.9f, -0.7f, 0.2f);
        _m.Goal(Ch.IkR, 1f);
        _m.Goal(Ch.CurlR, chalk ? 0.6f : 0.75f);
        bool pull = StagePull > 0f, blow = StageBlow > 0f;
        _m.Goal(Ch.HeadPitch, blow ? 14f : 0f);
        Face(blow || pull ? Lip.Small : Lip.Smirk, blow ? 0.02f : 0.006f, blow ? -6f : 0f, blow ? 0f : 0.6f);
        if (!blow) return;
        Vector3 dir = (f + new Vector3(0f, 0.55f, 0f) + side * 0.5f).Normalized();
        Bus.RaiseSmoke(0.75f * dt / (BlowEnd - BlowAt), mouth + dir * 0.06f, dir, false);
    }
}
