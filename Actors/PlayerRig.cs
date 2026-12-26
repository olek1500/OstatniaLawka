using Godot;

namespace OstatniaLawka;

/// Gracz: kamera, ręce, rekwizyty i maszyna oddechu. Właściciel pól (PlayerRig) w GameState.
/// Węzeł stoi w początku świata, więc układ lokalny = świat.
public partial class PlayerRig : Node3D, IModule
{
    /// Stopnie na piksel ruchu myszy.
    public float MouseSensitivity = 0.12f;
    public Camera3D Cam = null!;
    /// Cele spluwki, ustawia Game. Bez nich kulki trafiają tylko w ściany.
    public Students? Students;
    public Teacher? Teacher;

    // ---------- stałe rozgrywki ----------
    const float RaiseTime = 0.25f, LowerTime = 0.2f, DuckTime = 0.25f;
    const float OverfullTime = 0.6f, ExhaleTime = 0.9f;               // czas wdechu daje Inventory.InhaleTime
    const float HoldLimit = 4.5f, HoldBonus = 0.75f, MinPuff = 0.06f;
    const float CoughTime = 1.3f, CoughBurst = 0.45f, ReachTime = 0.9f;
    const float TubeTime = 0.3f, ShotReady = 0.85f, Handover = 0.35f; // Handover: ręka musi odłożyć jedno, zanim podniesie drugie
    const float SpillTime = 0.35f, ShotVent = 0.15f, SmokyShot = 0.05f;
    const float HiccupMin = 5f, HiccupMax = 9f, HiccupNoise = 0.3f, HiccupLeak = 0.1f;
    const float YawLimit = 75f, PitchMin = -55f, PitchMax = 35f;
    const float BaseFov = 62f, IntroTime = 2.5f;
    /// Domyślny punkt spojrzenia: tuż pod tablicą, żeby w kadrze było mniej sufitu.
    static readonly Vector3 HomeLook = Layout.BoardCenter - new Vector3(0f, 0.6f, 0f);

    static readonly Vector3 MouthLocal = new(0f, -0.12f, -0.12f);
    static readonly Vector3 DuckOffset = new(0.26f, -0.67f, 0.10f);   // oko na y = 0.55, obok siedziska krzesła
    static readonly Vector3 ClockPos = new(0f, 2.74f, -4.93f);
    const float DeskY = 0.74f;
    const float AimZoom = 10f, PouchAnim = 1.45f;

    // ---------- pozy (dobrane na podglądzie, kadr 68 stopni) ----------
    // W układzie kamery: urządzenie przy ustach, dłoń, punkt pośredni łuku.
    static readonly Vector3 MouthAxis = new Vector3(-0.16f, 0.03f, 0.98f).Normalized(); // od korpusu do ustnika
    static readonly Vector3 DeviceCenter = new Vector3(0.004f, -0.090f, -0.135f) - MouthAxis * 0.066f;
    static readonly Transform3D MouthDevice = DeviceFrame(DeviceCenter, MouthAxis, new Vector3(0.10f, 1f, 0f));
    static readonly Transform3D RightMouth = HandModel.Frame(DeviceCenter - MouthAxis * 0.032f + new Vector3(0.046f, -0.032f, -0.004f),
        new Vector3(-0.62f, 0.62f, -0.35f), MouthAxis, 1f);
    static readonly Vector3 RightArc = new(0.25f, -0.185f, -0.33f);
    static readonly Transform3D RightLap = new(RightMouth.Basis, new Vector3(0.24f, -0.46f, -0.22f));
    static readonly Transform3D RightSurrender = HandModel.Frame(new Vector3(0.225f, -0.255f, -0.40f), new Vector3(-0.10f, 0.97f, -0.12f), new Vector3(-1f, -0.1f, 0.1f), 1f);
    static readonly Transform3D LeftSurrender = HandModel.Frame(new Vector3(-0.235f, -0.245f, -0.40f), new Vector3(0.12f, 0.97f, -0.12f), new Vector3(1f, -0.1f, 0.1f), -1f);
    static readonly Transform3D LeftReach = HandModel.Frame(new Vector3(-0.43f, -0.075f, -0.42f), new Vector3(-0.72f, 0.45f, -0.53f), new Vector3(0.55f, 0.80f, 0.2f), -1f);
    // Rurka: +Y ku celowi, tylny koniec przy ustach, oś zbiega się ze środkiem ekranu 7 m dalej.
    static readonly Vector3 TubeLips = new(0f, -0.062f, -0.098f);
    static readonly Vector3 TubeAxis = (new Vector3(0f, 0f, -7f) - TubeLips).Normalized();
    static readonly Vector3 TubeTip = TubeLips + TubeAxis * 0.145f;
    static readonly Vector3 TubeCenter = TubeLips + TubeAxis * 0.065f;
    static readonly Transform3D TubeAtLips = DeviceFrame(TubeCenter, TubeAxis, new Vector3(0f, 1f, 0.1f));
    static readonly Transform3D RightTube = HandModel.Frame(TubeCenter + new Vector3(0.034f, -0.043f, 0.022f), new Vector3(-0.45f, 0.72f, -0.30f), -TubeAxis, 1f);
    // Saszetka: kieszeń, pudełko na otwartej dłoni, przy ustach.
    static readonly Transform3D LeftPocket = HandModel.Frame(new Vector3(-0.25f, -0.50f, -0.20f), new Vector3(0.30f, -0.30f, -0.90f), new Vector3(-0.60f, 0.60f, -0.40f), -1f);
    static readonly Transform3D LeftTin = HandModel.Frame(new Vector3(-0.115f, -0.175f, -0.36f), new Vector3(0.62f, 0.18f, -0.76f), new Vector3(-0.50f, 0.35f, -0.42f), -1f);
    static readonly Transform3D LeftSnus = HandModel.Frame(new Vector3(-0.055f, -0.148f, -0.245f), new Vector3(0.72f, 0.34f, -0.55f), new Vector3(-0.45f, 0.55f, -0.30f), -1f);
    static readonly Transform3D LeftFist = HandModel.Frame(new Vector3(-0.050f, -0.128f, -0.205f), new Vector3(0.80f, 0.42f, -0.40f), new Vector3(-0.10f, 0.55f, 0.83f), -1f);
    // W układzie sali: dłonie na blacie i chwyt krawędzi ławki po schyleniu.
    static readonly Transform3D RightRest = HandModel.Frame(new Vector3(-2.245f, 0.761f, 3.60f), new Vector3(-0.28f, -0.10f, -0.95f), new Vector3(-0.95f, 0.12f, 0.28f), 1f);
    static readonly Transform3D LeftRest = HandModel.Frame(new Vector3(-2.655f, 0.769f, 3.575f), new Vector3(0.37f, -0.10f, -0.92f), new Vector3(0.92f, 0.10f, 0.37f), -1f);
    static readonly Transform3D RightAsk = HandModel.Frame(new Vector3(-2.375f, 0.763f, 3.63f), new Vector3(-0.80f, -0.06f, -0.60f), new Vector3(-0.60f, 0.12f, 0.80f), 1f);
    static readonly Transform3D LeftAsk = HandModel.Frame(new Vector3(-2.60f, 0.771f, 3.61f), new Vector3(0.80f, -0.06f, -0.60f), new Vector3(0.60f, 0.10f, 0.80f), -1f);
    static readonly Transform3D LeftGrip = HandModel.Frame(new Vector3(-2.42f, 0.752f, 3.785f), new Vector3(0.05f, 0.40f, -0.91f), new Vector3(1f, 0f, 0.05f), -1f);
    // Względem dłoni i zeszytu.
    static readonly Transform3D DeviceInHand = RightMouth.AffineInverse() * MouthDevice;
    static readonly Transform3D DeviceInSleeve = new(new Basis(Vector3.Right, -Mathf.Pi / 2f), new Vector3(0f, -0.001f, 0.165f));
    static readonly Transform3D TubeInHand = RightTube.AffineInverse() * TubeAtLips;
    static readonly Transform3D TubeInSleeve = new(new Basis(Vector3.Right, -Mathf.Pi / 2f), new Vector3(0f, -0.001f, 0.185f));
    static readonly Transform3D TinInHand = new(new Basis(Vector3.Back, Mathf.Pi), new Vector3(0.004f, -0.030f, -0.034f));
    static readonly Transform3D HandOnNote = HandModel.Frame(new Vector3(-0.098f, -0.020f, 0.040f), new Vector3(0.90f, -0.05f, -0.42f), new Vector3(-0.42f, 0.05f, -0.90f), -1f);
    static readonly Transform3D NoteRest = new(new Basis(Vector3.Up, Mathf.Pi * 8f / 180f), new Vector3(-2.56f, 0.746f, 3.50f));

    // ---------- pomocnicze typy ----------
    struct Spring
    {
        public float X, V;
        public void Step(float target, float omega, float zeta, float dt)
        {
            int n = Mathf.CeilToInt(dt / 0.004f);
            if (n <= 0) return;
            float h = dt / n;
            for (int k = 0; k < n; k++)
            {
                V += (omega * omega * (target - X) - 2f * zeta * omega * V) * h;
                X += V * h;
            }
        }
        public void Set(float x) { X = x; V = 0f; }
    }

    struct CamPose
    {
        public Vector3 Pos;
        public float Yaw, Pitch, Roll, Fov; // stopnie; yaw dodatni = w prawo
    }

    // ---------- stan mechaniki ----------
    float _raise, _lung, _held, _duck, _over, _coughT, _coughMass;
    float _mass, _cloud;          // ile wciągnięte i ile dymu już wyszło w tym buchu
    bool _inhaling, _exhaling, _fanning, _burned;
    bool _wantRaise, _latch, _exhalePrev;
    float _tube, _boost, _hicT;
    int _pouches;
    bool _aiming, _hiccups;
    float _ventT, _ventTime, _ventMass; // szybkie opróżnianie płuc: Spill albo strzał z dymem
    bool _ventTube;

    // ---------- stan obrazu ----------
    GamePhase _phase = GamePhase.Menu;
    float _time, _phaseT;
    Spring _yaw, _pitch, _hand, _fan, _surrender;
    CamPose _pose, _introFrom, _cutFrom;
    float _cut = 1f, _cutTime = 1f;   // przejście z _cutFrom do bieżącej pozy, 1 = zakończone
    Transform3D _camT = Transform3D.Identity;
    Vector3 _lean;
    float _fovKick, _rollKick, _breathPh, _breathAmp = 1f, _beatPh, _stress, _lungVis, _exhaleVis;
    float _reachT, _reachAmp, _fanPh;
    Spring _tubeHand;
    float _aimVis, _boostVis, _askVis;
    float _hicAge = Long, _shotAge = Long, _pouchT = -1f; // czasy od czkawki i strzału; animacja saszetki, < 0 = nie trwa
    const float Long = 99f;
    bool _vivid, _adjustWas;                              // podbite kolory po saszetce i to, co było przedtem
    float _saturationWas;
    Environment? _vividEnv;                              // środowisko, które teraz podbijamy

    // ---------- węzły ----------
    Node3D _body = null!, _legs = null!, _device = null!, _note = null!;
    HandModel _right = null!, _left = null!;
    MeshInstance3D _armR = null!, _armL = null!;
    Label3D _noteTitle = null!;
    OmniLight3D _glow = null!;
    readonly StandardMaterial3D[] _led = new StandardMaterial3D[5];
    StandardMaterial3D _shell = null!, _tapeMat = null!;
    readonly Node3D[] _coils = new Node3D[2], _filters = new Node3D[2];
    Node3D _ledTape = null!, _tubeNode = null!, _loaded = null!, _tin = null!, _tinLid = null!, _snus = null!, _dots = null!;
    readonly Node3D[] _dot = new Node3D[3];
    StandardMaterial3D _dotLight = null!, _dotDark = null!;
    PelletFx _fx = null!;

    // ---------- upadek urządzenia ----------
    int _drop;                    // 0 = w ręce, 1 = leci, 2 = leży
    float _dropT, _dropHit, _catchHold;
    Vector3 _dropPos, _dropVel;
    Quaternion _dropFrom = Quaternion.Identity, _dropTo = Quaternion.Identity;

    // =====================================================================
    public void Build()
    {
        Cam = new Camera3D { Name = "Kamera", Fov = BaseFov, Near = 0.03f, Far = 80f, Position = Layout.PlayerEye };
        AddChild(Cam);
        Cam.Current = true;

        BuildNotebook();
        _body = MeshKit.Pivot(this, Vector3.Zero, "Cialo");
        var skin = Palette.Skin[0];
        var sleeve = Palette.Clothes[1];
        var cuff = sleeve.Darkened(0.28f);
        _right = new HandModel(_body, 1f, skin, sleeve, cuff, "PrawaDlon");
        _left = new HandModel(_body, -1f, skin, sleeve, cuff, "LewaDlon");
        _armR = MeshKit.Cyl(_body, 0.060f, 0.046f, 1f, sleeve, Vector3.Zero, null, 20, "PraweRamie");
        _armL = MeshKit.Cyl(_body, 0.060f, 0.046f, 1f, sleeve, Vector3.Zero, null, 20, "LeweRamie");
        BuildLegs();
        BuildDevice();
        BuildUpgrades();
        BuildTube();
        BuildTin();
        BuildExam();
        BuildPitch();
        BuildLibrary();
        BuildParty();
        _fx = new PelletFx { Name = "Kulki", Landed = OnPelletLanded };
        AddChild(_fx);
        _fx.Build();

        Bus.PhaseChanged += OnPhaseChanged;
        ResetForLevel(G.Level);
    }

    public override void _ExitTree() => Bus.PhaseChanged -= OnPhaseChanged;

    void BuildNotebook()
    {
        _note = MeshKit.Pivot(this, Vector3.Zero, "Zeszyt");
        MeshKit.Box(_note, new Vector3(0.165f, 0.006f, 0.215f), Palette.Clothes[2], Vector3.Zero);
        MeshKit.Box(_note, new Vector3(0.155f, 0.003f, 0.200f), Palette.Paper, new Vector3(0f, 0.0042f, 0.004f));
        for (int k = 0; k < 9; k++)
            MeshKit.Box(_note, new Vector3(0.136f, 0.0005f, 0.0010f), Palette.Sky, new Vector3(0f, 0.0060f, -0.060f + k * 0.017f));
        float[] words = { 0.105f, 0.122f, 0.070f, 0.115f, 0.040f };
        for (int k = 0; k < words.Length; k++)
            MeshKit.Box(_note, new Vector3(words[k], 0.0006f, 0.0026f), Palette.Ink, new Vector3(-0.066f + words[k] * 0.5f, 0.0063f, -0.047f + k * 0.017f));
        // Notatki kończą się rysunkiem chmurki.
        var doodle = Palette.Sky.Darkened(0.25f);
        MeshKit.Ball(_note, new Vector3(0.034f, 0.0012f, 0.020f), doodle, new Vector3(0.030f, 0.0060f, 0.066f));
        MeshKit.Ball(_note, new Vector3(0.024f, 0.0014f, 0.020f), doodle, new Vector3(0.016f, 0.0060f, 0.060f));
        MeshKit.Ball(_note, new Vector3(0.028f, 0.0014f, 0.024f), doodle, new Vector3(0.038f, 0.0060f, 0.056f));
        for (int k = 0; k < 9; k++)
            MeshKit.Cyl(_note, 0.0065f, 0.0065f, 0.0035f, Palette.MetalLight, new Vector3(-0.066f + k * 0.0165f, 0.002f, -0.106f), new Vector3(0f, 0f, 90f), 12);

        _noteTitle = new Label3D
        {
            Name = "Temat", Text = "", FontSize = 48, PixelSize = 0.00022f, OutlineSize = 0, Modulate = Palette.Ink,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Shaded = true, DoubleSided = false, AlphaCut = Label3D.AlphaCutMode.OpaquePrepass,
            Position = new Vector3(-0.068f, 0.0066f, -0.076f), RotationDegrees = new Vector3(-90f, 0f, 0f),
        };
        _note.AddChild(_noteTitle);

        _pen = PenModel(this, "Dlugopis");
        _pen.Position = new Vector3(-2.42f, DeskY + 0.0045f, 3.50f);
        _pen.RotationDegrees = new Vector3(90f, -25f, 0f);
    }

    void BuildLegs()
    {
        _legs = MeshKit.Pivot(_body, Vector3.Zero, "Nogi");
        var trousers = Palette.Clothes[6];
        for (int k = -1; k <= 1; k += 2)
        {
            float x = Layout.PlayerEye.X;
            MeshKit.Capsule(_legs, 0.075f, 0.56f, trousers, new Vector3(x + 0.10f * k, 0.50f, 3.92f), new Vector3(86f, -4f * k, 0f));
            MeshKit.Capsule(_legs, 0.055f, 0.50f, trousers, new Vector3(x + 0.12f * k, 0.27f, 3.68f), new Vector3(-6f, 0f, 0f));
            MeshKit.Ball(_legs, new Vector3(0.10f, 0.09f, 0.26f), Palette.Paper, new Vector3(x + 0.12f * k, 0.045f, 3.62f));
        }
    }

    /// Urządzenie: +Y ku ustnikowi, wskaźnik LED po stronie +Z.
    void BuildDevice()
    {
        _device = MeshKit.Pivot(_body, Vector3.Zero, "Urzadzenie");
        _shell = MeshKit.NewMat(Palette.Vape);
        Slab(_device, 0f, 0.074f, 0f, _shell);
        Slab(_device, -0.030f, 0.010f, 0.0004f, MeshKit.Mat(Palette.Paper));
        Slab(_device, 0.0385f, 0.005f, 0.0004f, MeshKit.Mat(Palette.VapeTip));
        Slab(_device, -0.0385f, 0.004f, 0.0004f, MeshKit.Mat(Palette.VapeTip));
        MeshKit.Cyl(_device, 0.0062f, 0.0105f, 0.014f, Palette.VapeTip, new Vector3(0f, 0.048f, 0f));
        MeshKit.Cyl(_device, 0.0066f, 0.0058f, 0.012f, Palette.VapeTip, new Vector3(0f, 0.060f, 0f));
        MeshKit.Box(_device, new Vector3(0.010f, 0.050f, 0.0012f), Palette.VapeTip, new Vector3(0f, 0.004f, 0.0092f));
        for (int k = 0; k < _led.Length; k++)
        {
            _led[k] = MeshKit.NewMat(Palette.VapeLed, 0.4f, 0f, 1f);
            MeshKit.Add(_device, new BoxMesh { Size = new Vector3(0.0062f, 0.0072f, 0.0012f) }, _led[k], new Vector3(0f, -0.0155f + k * 0.0098f, 0.0099f));
        }
        _glow = new OmniLight3D
        {
            Name = "Poswiata", LightColor = Palette.VapeLed, LightEnergy = 0f, OmniRange = 0.45f,
            ShadowEnabled = false, Visible = false, Position = new Vector3(0f, 0.01f, 0.07f),
        };
        _device.AddChild(_glow);
        _device.Visible = false;
    }

    /// Plaster korpusu o przekroju stadionu.
    static void Slab(Node3D parent, float y, float h, float grow, Material mat)
    {
        MeshKit.Add(parent, new BoxMesh { Size = new Vector3(0.020f, h, 0.018f + 2f * grow) }, mat, new Vector3(0f, y, 0f));
        for (int k = -1; k <= 1; k += 2)
            MeshKit.Add(parent, new CylinderMesh { TopRadius = 0.009f + grow, BottomRadius = 0.009f + grow, Height = h, RadialSegments = 16, Rings = 1 }, mat, new Vector3(0.010f * k, y, 0f));
    }

    /// Ślady zakupów na urządzeniu: miedziane zwoje grzałki, filtr z probówek i taśma na diodach.
    void BuildUpgrades()
    {
        var copper = MeshKit.Mat(Palette.BoardFrame, 0.4f, 0.6f);
        var glass = MeshKit.NewMat(new Color(0.86f, 0.94f, 0.97f, 0.38f), 0.1f);
        var tape = new Color("dccb93");
        for (int k = 0; k < 2; k++)
        {
            _coils[k] = MeshKit.Pivot(_device, Vector3.Zero, $"Zwoj{k + 1}");
            Slab(_coils[k], 0.030f - 0.006f * k, 0.0028f, 0.0010f, copper);

            var f = _filters[k] = MeshKit.Pivot(_device, Vector3.Zero, $"Filtr{k + 1}");
            for (int j = 0; j <= k; j++)
            {
                var t = MeshKit.Pivot(f, new Vector3(k == 0 ? 0f : j == 0 ? -0.0085f : 0.0085f, -0.052f, 0.0060f));
                t.RotationDegrees = new Vector3(-14f, 0f, 0f);
                MeshKit.Add(t, new CapsuleMesh { Radius = 0.0078f, Height = 0.052f, RadialSegments = 16, Rings = 5 }, glass, Vector3.Zero);
                MeshKit.Ball(t, new Vector3(0.0125f, 0.020f, 0.0125f), Palette.Paper, new Vector3(0f, 0.004f, 0f));   // wata
                MeshKit.Ball(t, new Vector3(0.0125f, 0.013f, 0.0125f), Palette.Ink, new Vector3(0f, -0.013f, 0f));    // węgiel
            }
            MeshKit.Box(f, new Vector3(0.0400f, 0.0075f, 0.0250f), tape, new Vector3(0f, -0.0365f, 0.0020f), new Vector3(0f, 0f, 3f));
        }
        _tapeMat = MeshKit.NewMat(tape.Lightened(0.3f), 0.9f, 0f, 1f);
        _tapeMat.Emission = Palette.VapeLed;
        _tapeMat.EmissionEnergyMultiplier = 0f;
        _ledTape = MeshKit.Add(_device, new BoxMesh { Size = new Vector3(0.0125f, 0.052f, 0.0010f) }, _tapeMat, new Vector3(0f, 0.004f, 0.0110f), new Vector3(0f, 0f, 6f), "Tasma");
    }

    /// Obudowa długopisu bez wkładu: sześciokątna, przezroczysta, trochę pogryziona.
    void BuildTube()
    {
        _tubeNode = MeshKit.Pivot(_body, Vector3.Zero, "Rurka");
        var clear = MeshKit.NewMat(new Color(0.88f, 0.95f, 1f, 0.34f), 0.08f);
        clear.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        var edge = MeshKit.NewMat(new Color(0.95f, 0.98f, 1f, 0.75f), 0.15f);
        MeshKit.Add(_tubeNode, new CylinderMesh { TopRadius = 0.0066f, BottomRadius = 0.0066f, Height = 0.130f, RadialSegments = 6, Rings = 1, CapTop = false, CapBottom = false }, clear, Vector3.Zero);
        MeshKit.Add(_tubeNode, new CylinderMesh { TopRadius = 0.0046f, BottomRadius = 0.0066f, Height = 0.015f, RadialSegments = 12, Rings = 1, CapTop = false, CapBottom = false }, clear, new Vector3(0f, 0.0725f, 0f));
        MeshKit.Add(_tubeNode, new TorusMesh { InnerRadius = 0.0034f, OuterRadius = 0.0052f, Rings = 16, RingSegments = 6 }, edge, new Vector3(0f, 0.080f, 0f));
        MeshKit.Add(_tubeNode, new TorusMesh { InnerRadius = 0.0048f, OuterRadius = 0.0070f, Rings = 16, RingSegments = 6 }, edge, new Vector3(0f, 0.065f, 0f));
        MeshKit.Add(_tubeNode, new TorusMesh { InnerRadius = 0.0046f, OuterRadius = 0.0072f, Rings = 16, RingSegments = 6 }, edge, new Vector3(0f, -0.065f, 0f));
        // Krawędzie sześciokąta łapią światło, inaczej plastik ginie na tle sali.
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.Tau / 6f;
            MeshKit.Add(_tubeNode, new BoxMesh { Size = new Vector3(0.0008f, 0.128f, 0.0008f) }, edge, new Vector3(Mathf.Sin(a) * 0.0066f, 0f, Mathf.Cos(a) * 0.0066f));
        }
        MeshKit.Cyl(_tubeNode, 0.0011f, 0.0011f, 0.0006f, Palette.Ink, new Vector3(0f, 0.012f, 0.0060f), new Vector3(90f, 0f, 0f), 8);   // dziurka w obudowie
        MeshKit.Ball(_tubeNode, new Vector3(0.0040f, 0.024f, 0.0022f), Palette.Clothes[1], new Vector3(0.0022f, 0.044f, -0.0030f));      // resztka tuszu
        for (int k = 0; k < 3; k++)
            MeshKit.Ball(_tubeNode, new Vector3(0.0030f, 0.0016f, 0.0012f), Palette.Sky, new Vector3(0.0012f * (k - 1), -0.050f + 0.005f * k, 0.0062f), new Vector3(0f, 0f, 20f * k));   // ślady zębów
        _loaded = MeshKit.Ball(_tubeNode, new Vector3(0.0092f, 0.0090f, 0.0092f), Palette.Paper, new Vector3(0f, -0.030f, 0f), null, "KulkaWRurce");
        _tubeNode.Visible = false;

        // Celownik: trzy kropki wokół środka ekranu, zawsze na wierzchu.
        _dots = MeshKit.Pivot(Cam, new Vector3(0f, 0f, -1f), "Celownik");
        _dotDark = DotMat(Palette.Ink, 100);
        _dotLight = DotMat(Palette.Paper, 101);
        for (int k = 0; k < _dot.Length; k++)
        {
            _dot[k] = MeshKit.Pivot(_dots, Vector3.Zero, $"Kropka{k}");
            Dot(_dot[k], 0.0072f, _dotDark);
            Dot(_dot[k], 0.0046f, _dotLight);
        }
        _dots.Visible = false;
    }

    static StandardMaterial3D DotMat(Color c, int priority) => new()
    {
        AlbedoColor = new Color(c, 0f),
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        NoDepthTest = true,
        RenderPriority = priority,
    };

    static void Dot(Node3D parent, float size, Material mat)
    {
        var m = MeshKit.Add(parent, new SphereMesh { Radius = size * 0.5f, Height = size, RadialSegments = 16, Rings = 8 }, mat, Vector3.Zero);
        m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    /// Okrągłe pudełko z saszetkami. Bez napisów.
    void BuildTin()
    {
        var mint = new Color("5f9b8a");
        _tin = MeshKit.Pivot(_body, Vector3.Zero, "Pudelko");
        MeshKit.Cyl(_tin, 0.034f, 0.034f, 0.013f, Palette.Paper, Vector3.Zero, null, 28);
        MeshKit.Cyl(_tin, 0.031f, 0.031f, 0.001f, Palette.Clothes[5], new Vector3(0f, 0.0066f, 0f), null, 28);
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.Tau / 6f + 0.3f;
            MeshKit.Box(_tin, new Vector3(0.015f, 0.0045f, 0.009f), Palette.Paper, new Vector3(Mathf.Cos(a) * 0.018f, 0.0085f, Mathf.Sin(a) * 0.018f), new Vector3(0f, 40f * k, 6f));
        }
        _tinLid = MeshKit.Pivot(_tin, new Vector3(0f, 0.0105f, 0.034f), "Wieczko");
        MeshKit.Cyl(_tinLid, 0.0345f, 0.0345f, 0.008f, mint, new Vector3(0f, 0.004f, -0.034f), null, 28);
        MeshKit.Cyl(_tinLid, 0.022f, 0.022f, 0.0006f, mint.Lightened(0.35f), new Vector3(0f, 0.0082f, -0.034f), null, 28);
        _snus = MeshKit.Box(_body, new Vector3(0.016f, 0.005f, 0.010f), Palette.Paper, Vector3.Zero, null, "Saszetka");
        _tin.Visible = _snus.Visible = false;
    }

    /// Wygląd urządzenia według plecaka. Zakupy są tylko między lekcjami, więc wystarczy raz na lekcję.
    void DressDevice()
    {
        int coil = Inventory.Has(ItemId.Coil), filter = Inventory.Has(ItemId.Filter);
        _shell.AlbedoColor = coil switch { 0 => Palette.Vape, 1 => Palette.Clothes[2], _ => Palette.Clothes[4] };
        for (int k = 0; k < 2; k++)
        {
            _coils[k].Visible = coil > k;
            _filters[k].Visible = Mathf.Min(filter, 2) == k + 1;
        }
        _ledTape.Visible = Inventory.Has(ItemId.LedCap) > 0;
    }

    // =====================================================================
    public void ResetForLevel(LevelConfig cfg)
    {
        if (_inhaling) Bus.RaiseInhaleEnded(0f);

        _raise = _lung = _held = _duck = _over = _coughT = _coughMass = _mass = _cloud = 0f;
        _inhaling = _exhaling = _fanning = _burned = _wantRaise = _latch = _exhalePrev = false;
        _tube = _boost = _hicT = _ventT = _ventTime = _ventMass = 0f;
        _pouches = 0;
        _aiming = _hiccups = _ventTube = false;

        _time = _phaseT = 0f;
        _party = cfg.Where == Place.Party;
        var look = AimAt(Layout.PlayerEye, Home);
        _yaw.Set(look.X); _pitch.Set(look.Y);
        _hand.Set(0f); _fan.Set(0f); _surrender.Set(0f);
        _introFrom = IntroStart();
        _cut = 1f;
        _lean = Vector3.Zero;
        _fovKick = _rollKick = _breathPh = _beatPh = _stress = _lungVis = _exhaleVis = 0f;
        _breathAmp = 1f;
        _reachT = _reachAmp = _fanPh = 0f;
        _tubeHand.Set(0f);
        _aimVis = _boostVis = _askVis = 0f;
        _hicAge = _shotAge = Long;
        _pouchT = -1f;
        UpdateVivid();
        _fx.Clear();
        DressDevice();
        _drop = 0; _dropT = 0f; _catchHold = 0.5f;

        _device.Visible = false;
        _glow.Visible = false;
        _tubeNode.Visible = _dots.Visible = _tin.Visible = _snus.Visible = false;
        _note.Transform = NoteRest;
        _noteTitle.Text = cfg.Subject;
        _right.Snap(0.25f, 0.25f, 0.30f, 0.2f, 0.3f);
        ResetExam(cfg.Exam);
        ResetPitch(cfg.Where == Place.Pitch);
        ResetLibrary();
        ResetParty(_party);
        _left.Snap(0.22f, 0.18f, 0.22f, 0.2f, 0.3f);

        Publish();
        var s = G.S;
        s.CameraPos = Layout.PlayerEye;
        s.MouthPos = Layout.PlayerEye + MouthLocal;
        s.CameraForward = (Layout.BoardCenter - Layout.PlayerEye).Normalized();
        if (_onPitch) PublishPitchEye();   // G.B.On przestawi się dopiero w Football
    }

    public void Tick(float dt)
    {
        var s = G.S;
        if (s.Phase != _phase) { EnterPhase(_phase, s.Phase); _phase = s.Phase; }
        _time += dt;
        _phaseT += dt;
        bool playing = _phase == GamePhase.Playing;
        if (!playing) StopMechanics(false);
        if (Phases.Away(_phase)) return;   // sala czeka, kamerą rządzi ShopRoom albo Finale

        _duck = Mathf.MoveToward(_duck, playing && G.In.Duck && _phone < Handover && G.X.Writing <= 0f ? 1f : 0f, dt / DuckTime);
        UpdateLook(dt);
        UpdateCamera(dt);
        if (playing)
        {
            if (G.X.On) UpdateExam(dt);
            if (G.B.On) UpdatePitch(dt);
            UpdateBreath(dt);
        }
        else
        {
            if (G.B.On) _keeperX = Mathf.Clamp(_keeperX + AdvanceJump(dt), -PitchState.KeeperRange, PitchState.KeeperRange);   // dolatuje także po dzwonku
            _phone = Mathf.MoveToward(_phone, 0f, dt / PhoneDown);
            _raise = Mathf.MoveToward(_raise, 0f, dt / LowerTime);
            _tube = Mathf.MoveToward(_tube, 0f, dt / LowerTime);
            _book = Mathf.MoveToward(_book, 0f, dt / BookBack);
        }
        Publish();
        _fx.Tick(dt);
        UpdateBody(dt);
    }

    void OnPhaseChanged(GamePhase from, GamePhase to)
    {
        if (from == GamePhase.Playing && to != GamePhase.Playing) StopMechanics(to == GamePhase.Paused);
    }

    void EnterPhase(GamePhase from, GamePhase to)
    {
        bool skippedIntro = from == GamePhase.Intro && to == GamePhase.Playing && _phaseT < IntroTime;
        _phaseT = 0f;
        if (Phases.Away(to))
        {
            _raise = _tube = _duck = _phone = 0f;
            _body.Visible = _dots.Visible = false;
            _boostVis = 0f;
            UpdateVivid();
            return;
        }
        if (Phases.Away(from)) _cut = 1f;   // kamera wraca ze sklepiku cięciem, nie ma z czego płynąć
        else if (to == GamePhase.Menu || skippedIntro)
        {
            _cutFrom = _pose;
            _cut = 0f;
            _cutTime = skippedIntro ? 0.4f : 1.4f;
        }
        if (to == GamePhase.Intro) _introFrom = from == GamePhase.Menu ? _pose : G.B.On ? PitchIntro() : IntroStart();
        else if (to == GamePhase.Caught)
        {
            _catchHold = Mathf.Clamp(_hand.X, 0.55f, 0.85f);
            if (G.X.On) SortCatch();
        }
    }

    /// Przepisuje stan mechaniki do GameState.
    void Publish()
    {
        var s = G.S;
        s.VapeRaise = _raise;
        s.Inhaling = _inhaling;
        s.Lung = _lung;
        s.BreathHeld = _held;
        s.Exhaling = _exhaling;
        s.Duck = _duck;
        s.Fanning = _fanning || SheetInAir;
        s.Coughing = _coughT > 0f;
        s.TubeRaise = _tube;
        s.PhoneRaise = _phone;
        s.KeeperX = _keeperX;
        if (G.B.On) { PublishReach(); LiftHold(); }
        if (G.L.On) PublishLibrary();
        if (G.P.On) G.P.Raise = _book;
        s.BoostLeft = _boost;
        s.PouchesUsed = _pouches;
        s.Hiccups = _hiccups;
    }

    // ===================== mechanika oddechu =====================

    /// Pauza traktuje wdech jak puszczenie przycisku; dym w płucach i kaszel czekają na powrót.
    void StopMechanics(bool pause)
    {
        if (_inhaling) EndInhale();
        _exhaling = _fanning = _wantRaise = _wantPhone = _aiming = false;   // przerwane celowanie nie strzela
        if (!pause) _coughT = _ventT = 0f;
        Publish();
    }

    void UpdateBreath(float dt)
    {
        var s = G.S;
        var i = G.In;
        if (!i.Inhale) _latch = false;
        bool exhaleEdge = i.Exhale && !_exhalePrev;
        _exhalePrev = i.Exhale;

        if (i.WindowPressed && _book <= 0f)       // lewa ręka może być zajęta książką
        {
            if (_reachT <= 0f)
            {
                // Gdy okno jest jeszcze zablokowane, ręka tylko drgnie w jego stronę.
                _reachAmp = s.WindowCooldown > 0f && s.WindowOpen < 0.05f ? 0.45f : 1f;
                _reachT = ReachTime;
            }
            Bus.RaiseWindowRequested();
        }

        UpdatePouch(dt);
        UpdateHiccups(dt);
        if (G.L.On) UpdateBook(dt); else if (G.P.On) UpdatePour(dt); else UpdateTube(dt);
        _fanning = i.Fan && !_aiming && _book < Handover && LeftFree && !Jumping;

        // Wdech
        _wantRaise = i.Inhale && G.X.Writing <= 0f && !_latch && !i.Fan && !_aiming && _tube < Handover && _book < Handover && _coughT <= 0f && _ventT <= 0f && !Jumping && (_inhaling ? !exhaleEdge : _lung <= 0f);
        _raise = Mathf.MoveToward(_raise, _wantRaise ? 1f : 0f, dt / (_wantRaise ? RaiseTime : LowerTime));
        if (_inhaling && !_wantRaise) EndInhale();
        else if (_wantRaise && _raise > 0.9f)
        {
            if (!_inhaling) BeginInhale();
            _lung += dt / Inventory.InhaleTime;
            if (_lung >= 1f)
            {
                _lung = 1f;
                _over += dt;
                if (_over >= OverfullTime) { EndInhale(); StartCough(); }
            }
        }

        // Kaszel
        if (_coughT > 0f)
        {
            _exhaling = false;
            if (_lung > 0f)
            {
                float part = _coughMass * dt / CoughBurst;
                if (_lung - part < 0.01f) part = _lung;
                Release(part, 1f);
            }
            _coughT = Mathf.Max(0f, _coughT - dt);
            return;
        }

        // Całe płuca naraz: rozlane przy odpowiedzi albo wystrzelone przez rurkę
        if (_ventT > 0f)
        {
            _ventT -= dt;
            float part = _ventMass * dt / _ventTime;
            if (_ventT <= 0f || _lung - part < 0.01f) { part = _lung; _ventT = 0f; }
            float gone = 1f - _ventT / _ventTime;
            Release(part, 1f, _ventTube ? Transform * (_camT * TubeTip) + s.CameraForward * (0.5f * gone) : s.MouthPos + s.CameraForward * 0.08f);
            return;
        }

        // Wydech albo wstrzymanie
        bool was = _exhaling;
        _exhaling = i.Exhale && !_inhaling && _lung > 0f;
        if (_exhaling)
        {
            if (!was) { Publish(); Bus.RaiseExhaleStarted(); }
            float part = Mathf.Min(_lung, dt / ExhaleTime);
            if (_lung - part < 0.02f) part = _lung; // resztki nie zostają w płucach
            Release(part, 1f - HoldBonus * _held / HoldLimit);
        }
        else if (!_inhaling && _lung > 0f)
        {
            _held += dt;
            if (_held >= HoldLimit) StartCough();
        }
    }

    void BeginInhale()
    {
        _inhaling = true;
        _burned = false;
        _mass = _cloud = _held = _over = 0f;
        Publish();
        Bus.RaiseInhaleStarted();
    }

    void EndInhale()
    {
        _inhaling = false;
        _latch = G.In.Inhale; // po przerwanym wdechu trzeba puścić przycisk
        _over = _held = 0f;
        if (_lung < MinPuff) _lung = 0f;
        _mass = _lung;
        Publish();
        Bus.RaiseInhaleEnded(_lung);
    }

    void StartCough()
    {
        _coughT = CoughTime;
        _coughMass = _lung;
        _burned = true;
        _exhaling = false;
        _held = 0f;
        Publish();
        Bus.RaiseCoughed(true);
        Bus.RaiseNoise(0.9f, "cough");
    }

    void StartVent(float time, bool tube)
    {
        _ventT = _ventTime = time;
        _ventMass = _lung;
        _ventTube = tube;
        _burned = true;      // buch bez premii: Puffed z mass = 0
        _exhaling = false;
        _held = 0f;
        Publish();
    }

    /// Wypuszcza od razu cały dym przed twarz, bez kaszlu i bez premii. Bez dymu w płucach nic nie robi.
    public void Spill()
    {
        if (G.S.Phase != GamePhase.Playing || _coughT > 0f || _ventT > 0f) return;
        if (_inhaling) EndInhale();
        if (_lung <= 0f) return;
        _aiming = false;
        StartVent(SpillTime, false);
    }

    // ---------- spluwka ----------

    /// Kto pierwszy, ten lepszy: trwający wdech albo machanie nie pozwala sięgnąć po rurkę, a celowanie blokuje jedno i drugie.
    void UpdateTube(float dt)
    {
        var i = G.In;
        bool can = _coughT <= 0f && _ventT <= 0f && Inventory.Has(ItemId.Tube) > 0;
        if (!_aiming) _aiming = can && i.Tube && !_wantRaise && _raise < Handover && _phone < Handover && G.X.Writing <= 0f && !(_fanning && i.Fan);
        else if (!can) _aiming = false;
        else if (!i.Tube)
        {
            _aiming = false;
            if (_tube > ShotReady) Fire();
        }
        _tube = Mathf.MoveToward(_tube, _aiming ? 1f : 0f, dt / (_aiming ? TubeTime : LowerTime));
    }

    /// Trafienie liczone od razu, dokładnie ze środka ekranu. Skutek przychodzi, gdy kulka doleci (OnPelletLanded).
    void Fire()
    {
        if (!Inventory.Use(ItemId.Pellets)) { Bus.RaiseToast("Brak kulek"); return; }
        var from = _camT.Origin + Position;
        var dir = -_camT.Basis.Z;
        float best = PelletFx.HitRoom(from, dir, out var at, out var normal);
        var kind = PelletTarget.Wall;
        int who = -1;
        if (Students != null && Students.Raycast(from, dir, best, out int hit, out var onStudent))
        {
            kind = Students.IsSnitch(hit) ? PelletTarget.Snitch : PelletTarget.Student;
            who = hit;
            at = onStudent;
            normal = -dir;
            best = (at - from).Length();
        }
        if (Teacher != null && Teacher.Visible && Teacher.HitTest(from, dir, out var onTeacher) && (onTeacher - from).Length() < best)
        {
            kind = PelletTarget.Teacher;
            who = -1;
            at = onTeacher;
            normal = -dir;
        }
        var tip = _camT * TubeTip + Position;
        _fx.Shoot(tip, at, normal, kind, who);
        _shotAge = 0f;
        Bus.RaiseTubeFired(tip, dir);
        if (_lung <= SmokyShot) return;
        StartVent(ShotVent, true);
        Bus.RaiseToast("Kulka i chmura w pakiecie");
    }

    void OnPelletLanded(PelletTarget kind, int who, Vector3 at)
    {
        if (G.S.Phase != GamePhase.Playing) return;
        Bus.RaisePelletHit(kind, who, at);
        if (kind is PelletTarget.Student or PelletTarget.Snitch) Students?.HitByPellet(who);
    }

    // ---------- saszetki i czkawka ----------

    void UpdatePouch(float dt)
    {
        _boost = Mathf.Max(0f, _boost - dt);
        if (!G.In.PouchPressed || _book > 0f) return;
        if (_boost > 0f) { Bus.RaiseToast("Jedna już działa"); return; }
        if (!Inventory.Use(ItemId.Pouches)) { Bus.RaiseToast("Brak saszetek"); return; }
        _boost = Inventory.BoostTime;
        _pouches++;
        _pouchT = 0f;
        if (_pouches > Inventory.SafePouches && !_hiccups)
        {
            _hiccups = true;
            _hicT = G.Rand(HiccupMin, HiccupMax);
        }
        Publish();
        Bus.RaisePouchTaken();
    }

    void UpdateHiccups(float dt)
    {
        if (!_hiccups || _coughT > 0f || _ventT > 0f) return;
        _hicT -= dt;
        if (_hicT > 0f) return;
        _hicT = G.Rand(HiccupMin, HiccupMax);
        _hicAge = 0f;
        Bus.RaiseHiccup();
        Bus.RaiseNoise(HiccupNoise, "hiccup");
        // Ucieczka nigdy nie opróżnia płuc do końca ani nie schodzi poniżej progu ważnego buchu, więc buch kończy się zwykłą drogą.
        if (_lung * (1f - HiccupLeak) >= MinPuff) Release(_lung * HiccupLeak, 1f);
    }

    void Release(float part, float factor) => Release(part, factor, G.S.MouthPos);

    /// Wypuszcza porcję z płuc, pomniejszoną o filtr. Suma mas porcji daje cloud w zdarzeniu Puffed.
    void Release(float part, float factor, Vector3 at)
    {
        _lung = Mathf.Max(0f, _lung - part);
        float m = part * factor * Inventory.CloudMul;
        _cloud += m;
        Bus.RaiseSmoke(m, at, G.S.CameraForward, _duck > 0.5f);
        if (_lung > 0f) return;

        float mass = _burned ? 0f : _mass, cloud = _cloud;
        _mass = _cloud = _held = 0f;
        _burned = _exhaling = false;
        Publish();
        Bus.RaisePuffed(mass, cloud);
    }

    // ===================== kamera =====================

    void UpdateLook(float dt)
    {
        var home = G.B.On ? KeeperHome() : AimAt(Layout.PlayerEye, Home);
        switch (_phase)
        {
            case GamePhase.Playing:
            {
                float sens = MouseSensitivity * (1f - 0.3f * Mathf.Max(_tube, _book));   // przy celowaniu precyzyjniej
                if (G.X.On) sens *= 1f - Mathf.Clamp(_phoneCam.X, 0f, 1f);   // nad telefonem mysz nie rusza głową, wzrok wróci tam, gdzie był
                _yaw.Set(Mathf.Clamp(_yaw.X + G.In.Look.X * sens, -YawLimit, YawLimit));
                _pitch.Set(Mathf.Clamp(_pitch.X - G.In.Look.Y * sens, PitchMin, PitchMax));
                break;
            }
            case GamePhase.Caught:
            {
                var a = AimAt(_camT.Origin, Transform.AffineInverse() * G.S.TeacherHead);
                if (_catchPhone && _phaseT < GlanceTime) a = new Vector2(Mathf.Lerp(a.X, Mathf.Clamp(a.X, -20f, 20f), 0.6f), Mathf.Min(a.Y, WritePitch));
                if (G.B.On) a = PitchCaught(a);
                _yaw.Step(Mathf.Clamp(a.X, -130f, 130f), 17f, 0.5f, dt);
                _pitch.Step(Mathf.Clamp(a.Y, -40f, 60f), 17f, 0.6f, dt);
                break;
            }
            case GamePhase.TimeUp:
            {
                var a = AimAt(_camT.Origin, Transform.AffineInverse() * (G.B.On ? G.S.TeacherHead : ClockPos));   // na boisku koniec ogłasza trener
                float w = _phaseT < 0.35f ? 1.5f : 5.5f;
                _yaw.Step(a.X, w, 0.8f, dt);
                _pitch.Step(a.Y, w, 0.75f, dt);
                break;
            }
            case GamePhase.Won:
                _yaw.Step(home.X * 0.6f, 2.6f, 0.9f, dt);
                _pitch.Step(home.Y + 9f, 2.4f, 0.8f, dt);
                break;
            default:
                _yaw.Set(home.X); _pitch.Set(home.Y);
                break;
        }
    }

    void UpdateCamera(float dt)
    {
        var s = G.S;
        bool playing = _phase == GamePhase.Playing;
        bool holding = _lung > 0f && !_exhaling && !_inhaling && _coughT <= 0f;
        if (G.X.On) StepExam(dt);
        if (G.B.On) StepPitch(dt);

        _breathAmp = MeshKit.Damp(_breathAmp, playing && (holding || _inhaling) ? 0.1f : 1f, 5f, dt);
        _stress = MeshKit.Damp(_stress, playing ? Smooth((s.Suspicion - 0.4f) / 0.55f) : 0f, 3f, dt);
        _aimVis = MeshKit.Damp(_aimVis, _tube, 16f, dt);
        _boostVis = MeshKit.Damp(_boostVis, playing && _boost > 0f ? 1f : 0f, 2.2f, dt);
        _askVis = MeshKit.Damp(_askVis, playing && s.Teacher == TeacherState.Asking ? 1f : 0f, 4f, dt);
        _hicAge = Mathf.Min(Long, _hicAge + dt);
        _shotAge = Mathf.Min(Long, _shotAge + dt);
        UpdateVivid();
        _breathPh = (_breathPh + dt * Mathf.Tau * (0.23f + 0.22f * _stress)) % Mathf.Tau;
        _beatPh = (_beatPh + dt * (1.2f + 1.3f * _stress + 0.7f * _boostVis)) % 1f;
        _lungVis = MeshKit.Damp(_lungVis, playing ? _lung : 0f, 9f, dt);
        _exhaleVis = MeshKit.Damp(_exhaleVis, _exhaling ? 1f : 0f, 8f, dt);

        // Reakcja całego ciała na koniec lekcji
        Vector3 leanTo = Vector3.Zero;
        float fovTo = 0f, rollTo = 0f, rate = 8f;
        if (_phase == GamePhase.Caught) { leanTo = new Vector3(0f, 0.02f, 0.06f); fovTo = -11f; rate = 9f; }
        else if (_phase == GamePhase.Won) { leanTo = new Vector3(0f, 0.04f, 0.20f); fovTo = 4f; rollTo = 2.5f; rate = 2.2f; }
        else if (_phase == GamePhase.TimeUp) { leanTo = new Vector3(0f, -0.06f, 0.04f); fovTo = -6f; rollTo = -2f; rate = 2.6f; }
        _lean = MeshKit.Damp(_lean, leanTo, rate, dt);
        _fovKick = MeshKit.Damp(_fovKick, fovTo, rate * 0.7f, dt);
        _rollKick = MeshKit.Damp(_rollKick, rollTo, rate, dt);

        if (_phase == GamePhase.Menu)
        {
            _pose = G.B.On ? PitchMenu() : MenuPose();
        }
        else
        {
            _pose = SeatPose();
            if (_phase == GamePhase.Intro && _phaseT < IntroTime)
            {
                float p = _phaseT / IntroTime;
                _pose = Blend(_introFrom, _pose, Smoother(p));
                _pose.Pos.Y -= 0.035f * Mathf.Sin(Mathf.Pi * Mathf.Clamp((p - 0.7f) / 0.3f, 0f, 1f)); // siada
            }
        }

        if (_cut < 1f)
        {
            _cut = Mathf.Min(1f, _cut + dt / _cutTime);
            _pose = Blend(_cutFrom, _pose, Smoother(_cut));
        }

        var rot = Basis.FromEuler(new Vector3(Mathf.DegToRad(_pose.Pitch), Mathf.DegToRad(-_pose.Yaw), Mathf.DegToRad(_pose.Roll)));
        _camT = new Transform3D(rot, _pose.Pos);
        Cam.Transform = _camT;
        Cam.Fov = _pose.Fov;

        // Transform jest jednostkowy poza multiplayerem, gdzie cały rig stoi przy innej ławce albo z innej strony stołu
        s.CameraPos = Transform * _pose.Pos;
        s.CameraForward = Transform.Basis * -rot.Z;
        s.MouthPos = Transform * (_camT * MouthLocal);
    }

    CamPose SeatPose()
    {
        float d = Smooth(_duck), t = _time;
        var pos = Layout.PlayerEye + _lean + DuckOffset * d;
        pos.Z -= 0.07f * Mathf.Sin(Mathf.Pi * _duck);          // głowa zatacza łuk nad krzesłem

        float yaw = _yaw.X;
        // Pod ławką zakres góra-dół jest mniejszy, żeby kadr zawsze łapał szparę.
        float pitch = Mathf.Lerp(_pitch.X, Mathf.Clamp(_pitch.X * 0.6f - 3f, -28f, 14f), d);
        float roll = _rollKick - 7f * d;
        float fov = BaseFov + _fovKick;

        // Oddech i kołysanie
        float br = Mathf.Sin(_breathPh) * _breathAmp;
        pos.Y += 0.0045f * br + 0.010f * _lungVis;
        pos.X += 0.006f * Mathf.Sin(t * 0.37f);
        pitch += 0.22f * Mathf.Sin(_breathPh - 0.6f) * _breathAmp + 1.2f * _lungVis - 1.4f * _exhaleVis;
        yaw += 0.22f * (Mathf.Sin(t * 0.53f) + 0.5f * Mathf.Sin(t * 1.17f + 1f));
        roll += 0.25f * Mathf.Sin(t * 0.41f);
        fov += 1.2f * _exhaleVis - 1.0f * _lungVis;

        // Serce
        float beat = (Pulse(_beatPh, 0.10f, 0.045f) + 0.6f * Pulse(_beatPh, 0.31f, 0.055f)) * Mathf.Max(_stress, 0.4f * _boostVis);
        pitch -= 0.30f * beat;
        pos.Y += 0.0024f * beat;
        fov -= 5f * _stress + 0.8f * beat;

        // Brak powietrza
        float strain = Smooth((_held - 2.6f) / (HoldLimit - 2.6f));
        yaw += 0.16f * strain * Mathf.Sin(t * 41f);
        roll += 0.30f * strain * Mathf.Sin(t * 33f + 1f);

        // Celowanie: zbliżenie i oddech, który buja środkiem ekranu. Po strzale lekki odrzut głowy.
        fov -= AimZoom * _aimVis;
        pitch += _aimVis * (0.34f * Mathf.Sin(_breathPh) * _breathAmp + 0.10f * Mathf.Sin(t * 2.3f));
        yaw += _aimVis * 0.30f * Mathf.Sin(t * 0.9f + 0.4f);
        if (_shotAge < 0.7f)
        {
            float kick = Mathf.Exp(-9f * _shotAge);
            pitch += 0.9f * kick;
            fov += 1.6f * kick;
        }

        // Czkawka: krótki podskok
        float hic = HiccupCurve(_hicAge);
        pos.Y += 0.028f * hic;
        pitch += 2.4f * hic;
        roll += 0.9f * hic;

        // Odpytywanie: głowa w ramiona
        pos.Y -= 0.055f * _askVis;
        pos.Z += 0.02f * _askVis;
        fov -= 2f * _askVis;

        // Kaszel: trzy zgięcia i drżenie
        if (_coughT > 0f)
        {
            float age = CoughTime - _coughT, left = _coughT / CoughTime;
            float hit = CoughHit(age) + 0.8f * CoughHit(age - 0.40f) + 0.6f * CoughHit(age - 0.80f);
            pitch -= 9f * hit;
            pos.Y -= 0.035f * hit;
            pos.Z -= 0.03f * hit;
            roll += (3f * hit + 0.7f * left) * Mathf.Sin(age * 47f);
            yaw += 0.6f * left * Mathf.Sin(age * 59f + 2f);
        }

        // Sięganie do okna
        float reach = ReachCurve();
        yaw -= 9f * reach;
        roll += 3.5f * reach;
        pos.X -= 0.05f * reach;

        if (_fan.X > 0.02f) roll += 0.5f * _fan.X * Mathf.Sin(_fanPh + 0.8f);

        if (_phase == GamePhase.Caught)
        {
            float jolt = Mathf.Exp(-4.5f * _phaseT);
            roll += 3f * jolt * Mathf.Sin(_phaseT * 38f);
            pos.Y += 0.02f * jolt * Mathf.Sin(_phaseT * 31f);
            fov -= 1.2f * Mathf.Min(_phaseT, 4f); // powolny dojazd na twarz
        }
        var pose = new CamPose { Pos = pos, Yaw = yaw, Pitch = pitch, Roll = roll, Fov = fov };
        return G.X.On ? ExamPose(pose) : G.B.On ? PitchPose(pose) : pose;
    }

    /// Menu: powolny dryf za plecami gracza.
    CamPose MenuPose()
    {
        float t = _time;
        var pos = new Vector3(-1.95f + 0.50f * Mathf.Sin(t * 0.13f), 1.60f + 0.09f * Mathf.Sin(t * 0.19f + 0.7f), 4.55f + 0.18f * Mathf.Sin(t * 0.09f + 1f));
        var a = AimAt(pos, new Vector3(0.1f + 0.5f * Mathf.Sin(t * 0.10f + 2f), 1.35f, -3.2f));
        return new CamPose { Pos = pos, Yaw = a.X, Pitch = a.Y, Roll = 0.6f * Mathf.Sin(t * 0.23f), Fov = 58f };
    }

    CamPose IntroStart()
    {
        var pos = new Vector3(-1.45f, 1.95f, 4.72f);
        var a = AimAt(pos, _party ? new Vector3(-1.75f, 0.9f, 0.4f) : Layout.BoardCenter);
        return new CamPose { Pos = pos, Yaw = a.X, Pitch = a.Y, Roll = -1.5f, Fov = 50f };
    }

    /// Po saszetce kolory są trochę żywsze. Środowisko należy do sali, więc potem wraca do tego, co było.
    void UpdateVivid()
    {
        bool on = _boostVis > 0.01f;
        if (!on && !_vivid) return;
        var env = _vividEnv ?? Cam.Environment ?? GetWorld3D()?.Environment;      // boisko ma własne środowisko w kamerze
        if (env == null) return;
        _vividEnv = on ? env : null;
        if (on && !_vivid)
        {
            _adjustWas = env.AdjustmentEnabled;
            _saturationWas = env.AdjustmentSaturation;
        }
        _vivid = on;
        env.AdjustmentEnabled = on || _adjustWas;
        env.AdjustmentSaturation = on ? _saturationWas * (1f + 0.25f * _boostVis) : _saturationWas;
    }

    // ===================== ręce i rekwizyty =====================

    void UpdateBody(float dt)
    {
        bool shown = _phase != GamePhase.Menu && !Phases.Away(_phase) && (_phase != GamePhase.Intro || _phaseT > IntroTime * 0.85f);
        if (_body.Visible != shown) _body.Visible = shown;
        _reachT = Mathf.Max(0f, _reachT - dt);

        bool caught = _phase == GamePhase.Caught;
        float raiseTo = _wantRaise ? 1f : caught && _catchVape ? _catchHold : 0f;
        _hand.Step(raiseTo, raiseTo > 0f ? 16f : 24f, raiseTo > 0f ? 0.6f : 0.9f, dt);
        _fan.Step(_fanning ? 1f : 0f, 18f, 0.7f, dt);
        bool up = !G.L.On && !G.P.On && (_aiming || _shotAge < 0.14f);   // po strzale rurka zostaje chwilę przy ustach
        _tubeHand.Step(up ? 1f : 0f, up ? 17f : 24f, up ? 0.72f : 0.9f, dt);
        if (_pouchT >= 0f && _phoneHand.X < Handover) _pouchT += dt;   // najpierw lewa ręka chowa telefon
        if (_pouchT > PouchAnim || _fan.X > 0.97f || _surrender.X > 0.97f) _pouchT = -1f;
        if (_fan.X > 0.02f) _fanPh = (_fanPh + dt * Mathf.Tau * (G.B.On ? WaveRate : 3.3f)) % Mathf.Tau;
        _surrender.Step(caught && HandsEmpty ? 1f : 0f, 9f, 0.62f, dt);

        float duck = Smooth(_duck);
        bool legs = _duck < 0.5f && !G.B.On;   // na bramce stoi, nogi daje UpdateStand
        if (_legs.Visible != legs) _legs.Visible = legs;
        if (G.B.On) UpdateStand();

        UpdateRight(dt, duck);
        UpdateLeft(dt, duck);

        // Ramiona łączą łokcie z barkami; tułów skręca się za głową tylko trochę.
        var neck = _camT.Origin + ExamShoulder;
        Stretch(_armR, _right.Elbow, Shoulder(1f, neck));
        Stretch(_armL, _left.Elbow, Shoulder(-1f, neck));

        if (G.X.On)
        {
            UpdatePhone(dt);
            UpdatePen();
            UpdateSheet();
        }
        UpdateDevice(dt);
        UpdateTubeModel();
        if (G.L.On) UpdateBookModel();
        if (G.P.On) UpdatePartyModel();
        UpdateTin();
    }

    void UpdateRight(float dt, float duck)
    {
        float x = _hand.X;
        float t = x > 1f ? 1f + (x - 1f) * 0.6f : Mathf.Max(x, -0.05f);
        var hand = Arc(Mix(Mix(G.X.On ? PenHand() : G.B.On ? PitchHand(1f) : RightRest, RightAsk, _askVis), _camT * RightLap, duck), _camT * MouthGrip(), RaiseArc(), t);

        float aim = _tubeHand.X;
        if (Mathf.Abs(aim) > 0.001f)
        {
            var high = _camT * RightTube;
            high.Origin -= _camT.Basis * TubeAxis * (0.012f * Mathf.Exp(-16f * _shotAge));
            hand = Arc(hand, high, _camT * RightArc, aim);
        }
        hand.Origin += Tremor(0f);

        float sur = _surrender.X;
        if (sur > 0.001f)
        {
            var up = _camT * RightSurrender;
            up.Origin += _camT.Basis.Y * (0.004f * Mathf.Sin(_time * 23f));
            hand = Mix(hand, up, sur);
        }
        _right.Root.Transform = AboveTurf(hand);

        if (_drop > 0 || _phoneDrop > 0) _right.Grip(0.08f, 0.05f, 0.10f, 0.05f, 1f, 16f, dt);
        else if (aim > 0.25f) _right.Grip(0.55f, 0.62f, 0.80f, 0.70f, 0f, 22f, dt);
        else if (G.X.On) ExamGrip(Smooth(t * 1.4f), dt);
        else if (G.B.On && t < 0.2f) PitchGrip(_right, dt);
        else
        {
            float g = Smooth(t * 1.4f);
            _right.Grip(0.25f + 0.37f * g, 0.25f + 0.41f * g, 0.30f + 0.45f * g, 0.20f + 0.35f * g, 0.3f * (1f - g), 22f, dt);
        }
    }

    void UpdateLeft(float dt, float duck)
    {
        var hand = Mix(Mix(G.X.On ? LeftExam : G.B.On ? PitchHand(-1f) : LeftRest, LeftAsk, _askVis), LeftGrip, duck);
        if (G.X.On) hand = PhoneHand(hand);
        if (_pouchT >= 0f) hand = PouchPose(hand);
        if (G.L.On) hand = BookHand(hand, dt);
        else if (G.P.On) hand = PourHand(hand, dt);
        hand.Origin += Tremor(2.1f);
        var note = NoteRest;

        if (Mathf.Abs(_fan.X) > 0.001f && !G.B.On)      // na bramce macha się bez zeszytu, robi to PitchHand
        {
            var wave = _camT * FanPose(_fanPh);
            hand = Mix(hand, wave * HandOnNote, _fan.X);
            note = Mix(NoteRest, wave, _fan.X);
        }
        _note.Transform = note;

        float free = 1f - Mathf.Clamp(_phoneHand.X, 0f, 1f);   // telefon schodzi pod blat, zanim ręka zajmie się czym innym
        float reach = ReachCurve() * free;
        if (reach > 0.001f) hand = Mix(hand, _camT * LeftReach, reach);

        float fist = _coughT > 0f ? Smooth((CoughTime - _coughT) / 0.14f) * Smooth(_coughT / 0.25f) * (1f - Mathf.Clamp(_fan.X, 0f, 1f)) * free : 0f;
        if (fist > 0.001f) hand = Mix(hand, _camT * LeftFist, fist);

        float sur = _surrender.X;
        if (sur > 0.001f)
        {
            var up = _camT * LeftSurrender;
            up.Origin += _camT.Basis.Y * (0.004f * Mathf.Sin(_time * 21f + 1f));
            hand = Mix(hand, up, sur);
        }
        _left.Root.Transform = AboveTurf(hand);

        if (_phase == GamePhase.Caught && sur > 0.05f) _left.Grip(0.08f, 0.05f, 0.10f, 0.05f, 1f, 16f, dt);
        else if (G.X.On && _phoneHand.X > 0.3f) _left.Grip(0.80f, 0.84f, 0.86f, 0.05f, 0.25f, 26f, dt);
        else if (G.L.On && (_bookVis > 0.25f || _throwAge < 0.3f)) _left.Grip(_throwAge < 0.3f ? 0.10f : 0.42f, _throwAge < 0.3f ? 0.08f : 0.40f, _throwAge < 0.3f ? 0.12f : 0.42f, 0.35f, 0.4f, 24f, dt);
        else if (G.P.On && ThermosInGrip) _left.Grip(0.62f, 0.64f, 0.68f, 0.45f, 0f, 24f, dt);
        else if (fist > 0.3f) _left.Grip(0.95f, 0.95f, 0.95f, 0.8f, 0f, 22f, dt);
        else if (reach > 0.3f) _left.Grip(0.15f, 0.20f, 0.25f, 0.10f, 0.7f, 16f, dt);
        else if (_fanning && !G.B.On) _left.Grip(0f, 0f, 0f, 0.45f, 0f, 20f, dt);
        else if (_pouchT > 0.1f && _pouchT < 1.2f) _left.Grip(0.42f, 0.40f, 0.42f, 0.35f, 0.2f, 20f, dt);
        else if (_askVis > 0.5f) _left.Grip(0.30f, 0.32f, 0.36f, 0.3f, 0f, 14f, dt);   // nawet palce siedzą cicho
        else if (_duck > 0.4f) _left.Grip(0.55f, 0.55f, 0.55f, 0.30f, 0.2f, 18f, dt);
        else if (G.B.On) PitchGrip(_left, dt);
        else
        {
            // Bębnienie palcami, tym szybsze, im goręcej.
            float gate = Smooth(Mathf.Sin(_time * 0.6f) * 2f + 2.5f * _stress);
            float ph = _time * (9f + 6f * _stress);
            float a = gate * 0.16f * Mathf.Max(0f, Mathf.Sin(ph)), b = gate * 0.16f * Mathf.Max(0f, Mathf.Sin(ph - 0.7f)), c = gate * 0.16f * Mathf.Max(0f, Mathf.Sin(ph - 1.4f));
            _left.Grip(0.22f - a, 0.18f - b, 0.22f - c, 0.2f, 0.3f, 30f, dt);
        }
    }

    /// Łuk dłoni przez punkt pośredni. t może lekko przestrzelić poza 0..1.
    static Transform3D Arc(Transform3D low, Transform3D high, Vector3 mid, float t)
    {
        float u = 1f - t;
        var hand = Mix(low, high, Smooth(t));
        hand.Origin = low.Origin * (u * u) + mid * (2f * u * t) + high.Origin * (t * t);
        return hand;
    }

    /// Drżenie rąk po saszetce.
    Vector3 Tremor(float ph) => _boostVis < 0.01f ? Vector3.Zero
        : _camT.Basis * new Vector3(Mathf.Sin(_time * 71f + ph), Mathf.Sin(_time * 87f + 1.3f * ph + 1f), 0f) * (0.0011f * _boostVis);

    /// Lewa ręka: kieszeń, pudełko na dłoni, do ust, kieszeń i z powrotem na ławkę.
    Transform3D PouchPose(Transform3D rest)
    {
        float t = _pouchT;
        var hand = Mix(rest, _camT * LeftPocket, Smooth(t / 0.20f));
        hand = Mix(hand, _camT * LeftTin, Smooth((t - 0.20f) / 0.24f));
        hand = Mix(hand, _camT * LeftSnus, Smooth((t - 0.58f) / 0.17f));
        hand = Mix(hand, _camT * LeftPocket, Smooth((t - 0.88f) / 0.28f));
        return Mix(hand, rest, Smooth((t - 1.16f) / 0.28f));
    }

    void UpdateTin()
    {
        float t = _pouchT;
        bool vis = t > 0.18f && t < 1.14f && _fan.X < 0.4f && _surrender.X < 0.2f;
        if (_tin.Visible != vis) _tin.Visible = vis;
        float fly = (t - 0.70f) / 0.16f;                       // saszetka przeskakuje z pudełka do ust
        bool hop = vis && fly > 0f && fly < 1f;
        if (_snus.Visible != hop) _snus.Visible = hop;
        if (!vis) return;
        var tin = _left.Root.Transform * TinInHand;
        _tin.Transform = tin;
        _tinLid.RotationDegrees = new Vector3(115f * Smooth((t - 0.42f) / 0.14f) * (1f - Smooth((t - 0.88f) / 0.12f)), 0f, 0f);
        if (!hop) return;
        var a = tin * new Vector3(0f, 0.015f, 0f);
        var b = _camT * new Vector3(0f, -0.105f, -0.075f);
        var p = a.Lerp(b, fly) + _camT.Basis.Y * (0.06f * fly * (1f - fly));
        _snus.Transform = new Transform3D(_camT.Basis * new Basis(Vector3.Right, fly * 5f), p);
    }

    void UpdateTubeModel()
    {
        float slide = Smooth((_tubeHand.X - 0.12f) / 0.45f);   // jak urządzenie: z rękawa
        bool vis = slide > 0.001f && _surrender.X < 0.3f;
        if (_tubeNode.Visible != vis) _tubeNode.Visible = vis;
        if (vis)
        {
            _tubeNode.Transform = _right.Root.Transform * Mix(TubeInSleeve, TubeInHand, slide);
            bool loaded = _shotAge > 0.3f && Inventory.Has(ItemId.Pellets) > 0;
            if (_loaded.Visible != loaded) _loaded.Visible = loaded;
        }

        float a = Smooth((_aimVis - 0.45f) / 0.5f);
        bool dots = a > 0.01f && _phase == GamePhase.Playing;
        if (_dots.Visible != dots) _dots.Visible = dots;
        if (!dots) return;
        _dotLight.AlbedoColor = new Color(Palette.Paper, 0.95f * a);
        _dotDark.AlbedoColor = new Color(Palette.Ink, 0.55f * a);
        float r = 0.014f + 0.030f * (1f - a) + 0.012f * Mathf.Exp(-10f * _shotAge);
        for (int k = 0; k < _dot.Length; k++)
        {
            float ang = Mathf.Pi / 2f + k * Mathf.Tau / 3f;
            _dot[k].Position = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f);
        }
    }

    /// Zeszyt jako wachlarz, w układzie kamery.
    static Transform3D FanPose(float ph)
    {
        float s = Mathf.Sin(ph);
        var b = new Basis(Vector3.Right, Mathf.DegToRad(52f + 6f * Mathf.Cos(ph))) * new Basis(Vector3.Back, Mathf.DegToRad(-20f * s - 6f));
        return new Transform3D(b, new Vector3(-0.015f + 0.10f * s, -0.225f + 0.018f * Mathf.Cos(2f * ph), -0.43f));
    }

    float ReachCurve()
    {
        if (_reachT <= 0f) return 0f;
        float a = 1f - _reachT / ReachTime;
        float w = Smooth(a / 0.32f) * (1f - Smooth((a - 0.62f) / 0.38f));
        return _reachAmp * (w + 0.08f * Mathf.Sin(Mathf.Pi * Mathf.Clamp((a - 0.28f) / 0.3f, 0f, 1f)));
    }

    void UpdateDevice(float dt)
    {
        if (_drop == 0)
        {
            float slide = Smooth((_hand.X - 0.12f) / 0.45f);   // wysuwa się z rękawa
            bool vis = slide > 0.001f;
            if (_device.Visible != vis) _device.Visible = vis;
            if (vis) _device.Transform = _right.Root.Transform * Mix(DeviceInSleeve, DeviceInHand, slide);
            if (_phase == GamePhase.Caught && _catchVape && _phaseT > 0.18f && _duck < 0.1f) StartDrop();
        }
        else UpdateDrop(dt);
        UpdateLed();
    }

    void StartDrop()
    {
        _drop = 1;
        _dropT = 0f;
        _device.Visible = true;
        var from = _device.Transform;
        _dropPos = from.Origin;
        _dropFrom = from.Basis.GetRotationQuaternion().Normalized();
        _dropTo = DeviceFrame(Vector3.Zero, new Vector3(-0.62f, 0f, -0.78f), Vector3.Up).Basis.GetRotationQuaternion().Normalized();

        const float g = 9.8f, up = 0.6f;
        float h = Mathf.Max(0.02f, _dropPos.Y - DropFloor);
        _dropHit = (up + Mathf.Sqrt(up * up + 2f * g * h)) / g;
        var target = G.B.On ? PitchDrop() : new Vector3(-2.28f, 0f, 3.44f);
        _dropVel = new Vector3((target.X - _dropPos.X) / _dropHit, up, (target.Z - _dropPos.Z) / _dropHit);
    }

    void UpdateDrop(float dt)
    {
        _dropT += dt;
        float floor = DropFloor;
        if (_drop == 1)
        {
            _dropVel.Y -= 9.8f * dt;
            _dropPos += _dropVel * dt;
            if (_dropPos.Y <= floor && _dropVel.Y < 0f)
            {
                _dropPos.Y = floor;
                _dropVel = new Vector3(_dropVel.X * 0.25f, -_dropVel.Y * 0.36f, _dropVel.Z * 0.25f);
                if (_dropVel.Y < 0.25f) _drop = 2;
            }
        }
        float k = Mathf.Clamp(_dropT / _dropHit, 0f, 1f), after = Mathf.Max(0f, _dropT - _dropHit);
        // Pełne salto w locie, po uderzeniu gasnące kołysanie na boki.
        var q = _dropFrom.Slerp(_dropTo, k).Normalized() * new Quaternion(Vector3.Right, Mathf.Tau * (1f - k));
        q *= new Quaternion(Vector3.Up, k < 1f ? 0f : 0.4f * Mathf.Exp(-7f * after) * Mathf.Sin(34f * after));
        _device.Transform = new Transform3D(new Basis(q.Normalized()), _dropPos);
    }

    void UpdateLed()
    {
        if (!_device.Visible) return;
        bool alarm = _over > 0f && Mathf.Sin(_time * 38f) > 0f;   // miganie na czerwono: zaraz kaszel
        var color = alarm ? Palette.Red : Palette.VapeLed;
        float cap = _ledTape.Visible ? 0.3f : 1f, dark = Mathf.Clamp(G.S.Mod.Dark, 0f, 1f);
        float sum = 0f;
        for (int k = 0; k < _led.Length; k++)
        {
            float on = _inhaling ? Mathf.Clamp(_lung * _led.Length - k, 0f, 1f) : 0f;
            if (_inhaling && k == Mathf.Min((int)(_lung * _led.Length), _led.Length - 1)) on = Mathf.Max(on, 0.35f + 0.25f * Mathf.Sin(_time * 16f));
            if (_drop == 0 && !_inhaling && k == 0) on = 0.3f; // czuwanie
            _led[k].AlbedoColor = Palette.VapeTip.Lerp(color, 0.18f + 0.82f * on);
            _led[k].Emission = color;
            _led[k].EmissionEnergyMultiplier = 2.4f * on * cap;
            sum += on;
        }
        _tapeMat.Emission = color;
        _tapeMat.EmissionEnergyMultiplier = 0.10f * sum;       // prześwituje przez taśmę
        bool lit = _inhaling || (dark > 0.05f && _drop == 0);  // po ciemku nawet czuwanie oświetla dłoń
        if (_glow.Visible != lit) _glow.Visible = lit;
        if (!lit) return;
        _glow.LightColor = color;
        _glow.LightEnergy = Mathf.Lerp(0.012f + 0.010f * sum, 0.045f + 0.010f * sum, dark) * cap;
        _glow.OmniRange = 0.45f + 0.35f * dark;
    }

    // ===================== matematyka =====================

    /// Kąty (yaw, pitch) w stopniach dla spojrzenia z punktu na cel.
    static Vector2 AimAt(Vector3 from, Vector3 target)
    {
        var d = target - from;
        float flat = Mathf.Sqrt(d.X * d.X + d.Z * d.Z);
        return new Vector2(Mathf.RadToDeg(Mathf.Atan2(d.X, -d.Z)), Mathf.RadToDeg(Mathf.Atan2(d.Y, flat)));
    }

    static float Smooth(float x)
    {
        x = Mathf.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    static float Smoother(float x)
    {
        x = Mathf.Clamp(x, 0f, 1f);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    static float Pulse(float x, float center, float width)
    {
        float d = (x - center) / width;
        return Mathf.Exp(-d * d);
    }

    static float CoughHit(float age) => age <= 0f ? 0f : Mathf.Exp(-7f * age) * (1f - Mathf.Exp(-60f * age));

    static float HiccupCurve(float age) => age >= 0.7f ? 0f : 1.6f * Mathf.Exp(-9f * age) * Mathf.Sin(26f * age);

    static CamPose Blend(CamPose a, CamPose b, float t) => new CamPose
    {
        Pos = a.Pos.Lerp(b.Pos, t),
        Yaw = Mathf.Lerp(a.Yaw, b.Yaw, t),
        Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t),
        Roll = Mathf.Lerp(a.Roll, b.Roll, t),
        Fov = Mathf.Lerp(a.Fov, b.Fov, t),
    };

    /// Miesza układy: obrót po łuku (bez przestrzału), pozycja liniowo (z przestrzałem).
    static Transform3D Mix(Transform3D a, Transform3D b, float t)
    {
        var qa = a.Basis.GetRotationQuaternion().Normalized();
        var qb = b.Basis.GetRotationQuaternion().Normalized();
        var q = qa.Slerp(qb, Mathf.Clamp(t, 0f, 1f)).Normalized();
        return new Transform3D(new Basis(q), a.Origin + (b.Origin - a.Origin) * t);
    }

    /// Układ urządzenia: axis = ku ustnikowi (+Y), face = strona diod (+Z).
    static Transform3D DeviceFrame(Vector3 pos, Vector3 axis, Vector3 face)
    {
        var y = axis.Normalized();
        var z = (face - y * face.Dot(y)).Normalized();
        return new Transform3D(new Basis(y.Cross(z), y, z), pos);
    }

    /// Rozciąga walec o wysokości 1 między dwoma punktami.
    static void Stretch(MeshInstance3D cyl, Vector3 a, Vector3 b)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 0.01f) return;
        var y = d / len;
        var side = Mathf.Abs(y.Z) > 0.95f ? Vector3.Right : Vector3.Back;
        var x = y.Cross(side).Normalized();
        cyl.Transform = new Transform3D(new Basis(x, y * len, x.Cross(y)), (a + b) * 0.5f);
    }
}
