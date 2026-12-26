using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Co robi gracz przed uczelnią. Ride: jedzie aleją. Dodge: jedzie, a gracz omija dziury. Stop: hamuje pod sklepem i schodzi z hulajnogi.
/// Enter: wchodzi do sklepu. Leave: wychodzi z energolem. Gulp: otwiera puszkę i pije. Glide: bateria padła, toczy się na plac i wpada w poślizg. Buried: tkwi głową w zaspie.
/// Stand: otrzepuje się ze śniegu. Walk: idzie do drzwi.
/// Po złym vapie: Wake leży pod Grompem, Rise wstaje, Again wchodzi do sklepu, Buy bierze z lady nowego vape'a, Fresh wychodzi z nim.
public enum YardAct { Ride, Dodge, Stop, Enter, Leave, Gulp, Glide, Buried, Stand, Walk, Wake, Rise, Again, Buy, Fresh }

/// Plac przed uczelnią i przyjazd Kukirinem, scena otwarcia. Stoi w Layout.YardOrigin, ma własne słońce i niebo.
/// Kamerę i kwestie prowadzi Finale, tu są tylko obrazy i drogi. Drogi liczą się też bez obrazu, żeby testy szły tym samym tempem.
public partial class Yard : Node3D, IModule
{
    /// Kierunek DO słońca: nisko, zza lewego ramienia jadącego, więc cienie drzew kładą się w poprzek alei.
    static readonly Vector3 ToSun = new Vector3(-0.80f, 0.40f, 0.36f).Normalized();

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// Prędkość na liczniku 25 km/h.
    public const float Fast = 6.94f;
    const float FlyTime = 0.46f, Pace = 1.35f, VapeTime = 3.6f, GlideZ = 8.8f, IceZ = 2.2f, LaneX = 0.35f;

    // mini gierka: aleja jest z górki, więc hulajnoga się rozpędza
    const float DodgeFrom = 110f, DodgeTo = 52.5f, DodgeSlow = 4.3f, DodgeFast = 6.1f, Side = 1.62f, SideSpeed = 2.7f, SideAccel = 17f, HopTime = 0.36f, FrontWheel = 0.62f;
    const float BrakeFrom = 9f, BrakeSpeed = 5.4f, BrakeX = -0.35f, StepOff = 0.55f;

    // poślizg: krzywa Béziera od krawędzi lodu do zaspy
    static readonly Vector3 SlideA = V(LaneX, 0f, IceZ), SlideB = V(LaneX - 0.35f, 0f, -1.6f), SlideC = V(1.15f, 0f, -3.6f), SlideD = V(2.55f, 0f, -4.75f);
    static readonly Vector3 HipIn = V(3.32f, 1.14f, -6.0f), Spot = V(1.30f, 0f, -6.4f);
    static readonly Vector3[] Way = { Spot, V(0.42f, 0f, -9.7f), V(0.12f, 0f, -11.3f), V(0.05f, 0f, -12.4f), V(0.02f, 0f, -13.75f) };
    static readonly Transform3D Fallen = new(new Basis(Vector3.Up, Mathf.DegToRad(-128f)) * new Basis(Vector3.Back, Mathf.DegToRad(66f)) * new Basis(Vector3.Right, Mathf.DegToRad(17f)), V(1.95f, 0.30f, -4.70f));

    /// Gracz widziany z boku: kaptur, puchówka w kolorze rękawów z lekcji i szalik.
    static readonly StudentLook Me = new()
    {
        Style = StudentHair.HoodUp, Cut = StudentTop.Coat, Skin = Palette.Skin[0], Hair = Palette.Hair[1], Top = Palette.Clothes[1], Accent = Palette.Clothes[2],
        Trousers = Palette.Clothes[6], Bag = Palette.Clothes[0],
    };

    Godot.Environment _env = null!;
    ShaderMaterial _flakes = null!;
    StudentModel _me = null!;
    Node3D _bag = null!, _trunk = null!, _snowOnMe = null!, _snowOnHead = null!, _vape = null!;
    readonly Node3D[] _scarf = new Node3D[7];
    StandardMaterial3D _led = null!;
    YardProps.Scooter _ride = null!;
    YardProps.CrowBird _crow = null!;
    YardProps.Portal _portal = null!;
    YardProps.Puffs _steam = null!, _crumbs = null!;
    readonly HandModel[] _hand = new HandModel[2];
    readonly Node3D[] _arm = new Node3D[2];
    readonly Random _dice = new(3);

    bool _built, _staged, _eyes, _power;
    YardAct _act;
    float _t, _time, _dist, _speed, _yaw, _roll, _steer, _vapeT, _drip, _mouth, _clock = 7.9f, _clockTo = 7.9f, _caw, _slip, _lane;
    Vector3 _pos;
    Transform3D _hit = Transform3D.Identity, _hitMe = Transform3D.Identity;
    int _percent = 9;
    readonly bool[] _met = new bool[YardHoles.All.Length], _hitHole = new bool[YardHoles.All.Length];
    float _vx, _hop, _jolt, _door, _doorGoal;
    Node3D _holes = null!;
    YardShop.Parts _shop = null!;

    // ================= publiczne API =================

    static Vector3 World(Vector3 local) => Layout.YardOrigin + local;

    /// Ujęcia dla Finale, w układzie świata.
    public static Vector3 Kerb => World(V(-1.35f, 0.22f, 63f));
    /// Pod sklepem: cały front z ulicy i front zza ramienia gracza.
    public static Vector3 ShopWide => World(V(2.75f, 1.75f, 41.2f));
    public static Vector3 ShopLook => World(V(-5.2f, 1.95f, 44.35f));
    public static Vector3 ShopNear => World(V(0.35f, 1.60f, 47.2f));
    public static Vector3 ShopSign => World(V(-6.2f, 2.72f, 43.9f));
    public static Vector3 ShopDoor => World(YardShop.DoorAt + V(0f, 1.4f, 0f));
    public static Vector3 Gate => World(V(-7.2f, 2.3f, 12.5f));
    public static Vector3 GateLook => World(V(1.0f, 1.9f, -8f));
    public static Vector3 IceSide => World(V(-2.3f, 1.15f, -0.5f));
    public static Vector3 IceLook => World(V(2.5f, 0.95f, -5.1f));
    public static Vector3 HeapSide => World(V(0.55f, 0.62f, -3.0f));
    public static Vector3 HeapLook => World(V(3.25f, 1.10f, -6.0f));
    public static Vector3 CrowSide => World(V(5.75f, 2.42f, -4.7f));
    public static Vector3 CrowAt => World(YardProps.SignAt + V(-0.12f, YardProps.SignY + 0.64f, 0.05f));
    public static Vector3 Facing => World(V(-0.45f, 1.28f, -8.55f));
    public static Vector3 FaceAt => World(Spot + V(0.25f, 1.32f, 0f));
    public static Vector3 ClockFrom => World(V(0.35f, 1.7f, -2.4f));
    public static Vector3 ClockAt => World(V(0f, YardProps.ClockY, YardProps.PortalZ));
    public static Vector3 Behind => World(V(3.25f, 1.28f, -1.75f));
    public static Vector3 DoorAt => World(V(0.75f, 1.30f, -11.5f));

    /// Miejsce hulajnogi na ziemi, w układzie świata.
    public Vector3 RidePos => World(_pos);
    /// Punkt, za którym jedzie kamera mini gierki: na boki idzie tylko trochę, więc widać, że gracz skręca. jolt trzęsie po wjechaniu w dziurę.
    public Vector3 Trail => World(V(0.55f * _pos.X, -0.055f * _jolt * Mathf.Sin(_t * 46f), _pos.Z));
    /// Ile dziur już minął, ile z nich zaliczył i jak poszło po kolei: v ominięta, x zaliczona, kropka jeszcze przed nim.
    public int Hits { get; private set; }
    public string Marks { get; private set; } = "";
    public Vector3 Face => World(_built ? _me.Transform * _me.HeadCenter : _pos + V(0f, 1.6f, 0f));
    /// 0..1 dla silnika: prędkość, dopóki jest prąd.
    public float Motor { get; private set; }
    public bool Staged => _staged;
    /// Trwa mini gierka: G.In.Move skręca.
    public bool Dodging => _staged && _act == YardAct.Dodge && !Done;
    public bool Sliding => _act == YardAct.Glide && _pos.Z < IceZ;
    /// Bieżący ruch dobiegł końca.
    public bool Done { get; private set; }
    /// Niebo i powietrze na kamerę finału, null bez obrazu.
    public Godot.Environment? Env => _built ? _env : null;

    public void Stage(bool on)
    {
        if (on == _staged) return;
        _staged = on;
        Visible = on && _built;
        Motor = _speed = _time = _vapeT = _mouth = _caw = _slip = _door = _doorGoal = 0f;
        _eyes = false;
        Marks = "";
        Stocked = false;
        _alone = false;
        if (!on) return;
        _power = true;
        _percent = 9;
        SetClock(7, 52);
        _clock = _clockTo;
        if (_built)
        {
            _steam.Clear();
            _crumbs.Clear();
            _me.ResetPose(5);
        }
        Act(YardAct.Ride, 80f);
        if (!_built) return;
        for (int n = 0; n < 40; n++) { Pose(0.05f); _me.Animate(0.05f); }
        Settle();
    }

    /// z: skąd zaczyna jazdę (tylko Ride). lane: którędy jedzie.
    public void Act(YardAct act, float z = 0f, float lane = LaneX)
    {
        if (act == YardAct.Buried && _built) { _hit = _ride.Root.Transform; _hitMe = _me.Transform; }
        bool goesOn = act == YardAct.Gulp && _act == YardAct.Leave && Done, jump = act != YardAct.Buried && !goesOn;      // łyk zaczyna się tam, gdzie doszedł
        _act = act;
        _t = _dist = 0f;
        Done = act is YardAct.Ride or YardAct.Stand;
        _hop = _jolt = _vx = 0f;
        switch (act)
        {
            case YardAct.Ride: _speed = Fast; _lane = lane; _pos = V(lane, 0f, z); _yaw = _roll = _steer = 0f; break;
            case YardAct.Dodge:
                _speed = DodgeSlow; _pos = V(LaneX, 0f, DodgeFrom); _yaw = _roll = _steer = 0f;
                Hits = 0;
                Array.Clear(_met);
                Array.Clear(_hitHole);
                Tally();
                break;
            case YardAct.Stop: _speed = BrakeSpeed; _pos = V(BrakeX, 0f, YardShop.StopAt.Z + BrakeFrom); _yaw = _roll = _steer = 0f; break;
            case >= YardAct.Enter and <= YardAct.Gulp: Shopper(act, goesOn); break;
            case YardAct.Glide: _speed = 5.6f; _pos = V(LaneX, 0f, GlideZ); _yaw = _roll = _steer = _slip = 0f; break;
            case YardAct.Buried: _speed = 0f; _pos = SlideD; break;
            case YardAct.Stand or YardAct.Walk: _speed = 0f; _pos = Spot; _yaw = Heading(Way, 0f); break;
            case >= YardAct.Wake: WakeStart(act); break;
        }
        if (!_built) return;
        if (act < YardAct.Buried) _ride.Root.Transform = OnGround();
        _snowOnMe.Visible = _snowOnHead.Visible = act is >= YardAct.Stand and < YardAct.Buy;
        _holes.Visible = act == YardAct.Dodge;
        _portal.Open(0f);
        if (!jump) return;
        for (int n = 0; n < 12; n++) { Pose(0.05f); _me.Animate(0.05f); }
        Settle();
    }

    /// Oczami gracza: widać kierownicę i dłonie zamiast całej postaci.
    public void Eyes(bool on)
    {
        _eyes = on;
        if (_built) Settle();
    }

    public void Battery(int percent)
    {
        _percent = percent;
        _power = percent > 0;
    }

    /// Bierze bucha w czasie jazdy i ciągnie chmurę za sobą.
    public void Vape() => _vapeT = VapeTime;

    /// Mówi przez tyle sekund: ruszają się usta.
    public void Speak(float seconds) => _mouth = seconds;

    public void Caw() => _caw = 0.9f;

    /// Drzwi sklepu.
    public void Shop(bool open) => _doorGoal = open ? 1f : 0f;

    public void SetClock(int h, int m) => _clockTo = h + m / 60f;

    // ================= budowa =================

    public void Build()
    {
        Position = Layout.YardOrigin;
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;
        _built = true;
        BuildLight();
        YardProps.Ground(this);
        var b = new ClassroomProps.Batch();
        var s = new PitchProps.Sheets();
        _portal = YardProps.University(b, s, this);
        YardProps.Alley(b, s, this);
        _shop = YardShop.Build(b, s, this);
        b.Flush(this);
        PitchProps.Quiet(MeshKit.Add(this, s.Bake(), PitchProps.FacadeMaterial(), Vector3.Zero, null, "Bloki"));
        _holes = YardHoles.Build(this, ToSun);
        _holes.Visible = false;
        _flakes = YardProps.Flakes(this);
        _steam = new YardProps.Puffs(this, 260, true, 0f, 1.9f, "Para");
        _crumbs = new YardProps.Puffs(this, 170, false, 6.5f, 0.5f, "Grudki");
        _ride = new YardProps.Scooter(this);
        _crow = new YardProps.CrowBird(this, YardProps.SignAt + V(-0.08f, YardProps.SignY + 0.53f, 0.05f), 118f);
        BuildMe();
        BuildShopping();
        BuildWake();
        BuildHands();
    }

    void BuildLight()
    {
        // poranek: ciepły horyzont, chłodna góra
        var sky = PitchProps.SkyMaterial(ToSun);
        sky.SetShaderParameter("zenith", new Color(0.27f, 0.47f, 0.74f));
        sky.SetShaderParameter("horizon", new Color(0.96f, 0.86f, 0.76f));
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("b9cdf2"),
            AmbientLightEnergy = 0.41f,
            // jak na boisku
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = 2.2f,
            TonemapExposure = 0.96f,
            SsaoEnabled = true,
            SsaoRadius = 0.9f,
            SsaoIntensity = 1.6f,
            GlowEnabled = true,
            GlowIntensity = 0.45f,
            GlowBloom = 0.02f,
            GlowHdrThreshold = 1.6f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            FogEnabled = true,
            FogLightColor = new Color("e2d9d2"),
            FogDensity = 0.0032f,
            FogSkyAffect = 0f,
        };
        AddChild(new DirectionalLight3D
        {
            Name = "SloncePlacu",
            Basis = Basis.LookingAt(-ToSun, Vector3.Up),
            LightColor = new Color("ffdcaa"),
            LightEnergy = 2.35f,
            LightAngularDistance = 0f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowSplit1 = 0.09f,
            DirectionalShadowSplit2 = 0.24f,
            DirectionalShadowSplit3 = 0.52f,
            DirectionalShadowMaxDistance = 70f,
            DirectionalShadowFadeStart = 0.9f,
            ShadowNormalBias = 1.6f,
            ShadowBlur = 1.0f,
        });
    }

    void BuildMe()
    {
        _me = new StudentModel { Name = "Gracz" };
        AddChild(_me);
        _me.Build(Me);
        _trunk = _me.GetNode<Node3D>("Tulow");
        _bag = _me.GetNode<Node3D>("Plecak");
        var skull = _me.GetNode<Node3D>("Tulow/Glowa/Czaszka");

        // śnieg po wyjściu z zaspy
        var white = MeshKit.Mat(new Color("f3f7fa"), 0.9f);
        void Clod(Node3D p, Vector3 at, Vector3 size, Vector3 rot = default) => MeshKit.Add(p, Ball, white, at, rot).Scale = size;
        _snowOnHead = MeshKit.Pivot(skull, Vector3.Zero, "SniegNaKapturze");
        Clod(_snowOnHead, V(0.012f, 0.165f, 0.020f), V(0.205f, 0.070f, 0.200f), V(-6f, 0f, 5f));
        Clod(_snowOnHead, V(-0.045f, 0.178f, -0.045f), V(0.105f, 0.060f, 0.100f));
        Clod(_snowOnHead, V(0.120f, 0.075f, -0.035f), V(0.045f, 0.085f, 0.080f), V(0f, 0f, 18f));
        Clod(_snowOnHead, V(0.022f, -0.012f, -0.137f), V(0.040f, 0.026f, 0.026f));                      // na nosie
        Clod(_snowOnHead, V(-0.052f, 0.078f, -0.108f), V(0.060f, 0.020f, 0.026f), V(0f, 0f, 9f));       // brew
        _snowOnMe = MeshKit.Pivot(_trunk, Vector3.Zero, "SniegNaKurtce");
        foreach (float s in new[] { -1f, 1f })
        {
            Clod(_snowOnMe, V(s * 0.150f, 0.462f, 0.010f), V(0.130f, 0.050f, 0.130f), V(0f, 0f, s * -20f));
            Clod(_snowOnMe, V(s * 0.095f, 0.30f - 0.06f * s, -0.137f), V(0.085f, 0.070f, 0.030f));
        }
        Clod(_snowOnMe, V(0f, 0.482f, -0.085f), V(0.150f, 0.050f, 0.080f));
        Clod(_snowOnMe, V(0.02f, 0.455f, 0.225f), V(0.270f, 0.075f, 0.170f));
        Clod(_snowOnMe, V(-0.06f, 0.12f, -0.142f), V(0.070f, 0.050f, 0.024f));

        // powiewający koniec szalika
        var wool = MeshKit.Mat(Me.Accent, 0.95f);
        for (int i = 0; i < _scarf.Length; i++)
        {
            _scarf[i] = MeshKit.Pivot(this, Vector3.Zero, "Szalik" + i);
            bool end = i == _scarf.Length - 1, band = i == _scarf.Length - 2;
            MeshKit.Add(_scarf[i], new CapsuleMesh { Radius = 0.5f, Height = 1.7f, RadialSegments = 12, Rings = 4 }, band ? MeshKit.Mat(Palette.Paper, 0.95f) : wool, V(0f, 0f, 0.032f), V(90f, 0f, 0f)).Scale = V(0.078f, 0.058f, 0.034f);
            if (!end) continue;
            for (int k = 0; k < 5; k++) MeshKit.Capsule(_scarf[i], 0.0045f, 0.055f, Me.Accent, V((k - 2) * 0.013f, 0f, 0.098f), V(90f, 0f, 0f));
        }

        _vape = MeshKit.Pivot(_me.GetNode<Node3D>("DlonP"), V(-0.004f, -0.036f, -0.062f), "Epapieros");
        MeshKit.Box(_vape, V(0.105f, 0.026f, 0.040f), Palette.Vape, V(0.010f, 0f, 0f));
        MeshKit.Box(_vape, V(0.030f, 0.016f, 0.022f), Palette.VapeTip, V(-0.056f, 0f, 0f));
        _led = MeshKit.NewMat(Palette.VapeLed, 0.4f, 0f, 1f);
        MeshKit.Add(_vape, new BoxMesh { Size = V(0.034f, 0.004f, 0.012f) }, _led, V(0.030f, 0.0145f, 0f));
    }

    static readonly SphereMesh Ball = new() { Radius = 0.5f, Height = 1f, RadialSegments = 16, Rings = 8 };

    void BuildHands()
    {
        for (int k = 0; k < 2; k++)
        {
            _hand[k] = new HandModel(this, k == 0 ? -1f : 1f, Me.Skin, Me.Top, Me.Top.Darkened(0.28f), k == 0 ? "LewaDlon" : "PrawaDlon");
            _hand[k].Snap(0.86f, 0.90f, 0.92f, 0.55f, 0f);
            _arm[k] = MeshKit.Pivot(this, Vector3.Zero, k == 0 ? "LeweRamie" : "PraweRamie");
            MeshKit.Cyl(_arm[k], 0.047f, 0.066f, 1f, Me.Top, V(0f, 0f, 0.5f), V(-90f, 0f, 0f), 20);
        }
    }

    // ================= pętla =================

    public void ResetForLevel(LevelConfig cfg) => Stage(false);

    static Vector3 Slide(float k)
    {
        float u = 1f - k;
        return u * u * u * SlideA + 3f * u * u * k * SlideB + 3f * u * k * k * SlideC + k * k * k * SlideD;
    }

    static readonly float SlideLen = Measure();

    static float Measure()
    {
        float len = 0f;
        for (int i = 0; i < 40; i++) len += Slide(i / 40f).DistanceTo(Slide((i + 1) / 40f));
        return len;
    }

    static float Length(Vector3[] way)
    {
        float len = 0f;
        for (int k = 1; k < way.Length; k++) len += way[k - 1].DistanceTo(way[k]);
        return len;
    }

    static Vector3 Along(Vector3[] way, float dist)
    {
        for (int k = 1; k < way.Length; k++)
        {
            float d = way[k - 1].DistanceTo(way[k]);
            if (dist <= d) return way[k - 1].Lerp(way[k], dist / d);
            dist -= d;
        }
        return way[^1];
    }

    static float Heading(Vector3[] way, float dist)
    {
        var d = Along(way, dist + 0.4f) - Along(way, Mathf.Max(0f, dist - 0.2f));
        return Mathf.Atan2(-d.X, -d.Z);
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    float Dice(float lo, float hi) => lo + (float)_dice.NextDouble() * (hi - lo);

    public void Tick(float dt)
    {
        if (!_staged || dt <= 0f) return;
        _t += dt;
        _time += dt;
        _mouth = Mathf.Max(0f, _mouth - dt);
        _caw = Mathf.Max(0f, _caw - dt);
        _door = Mathf.MoveToward(_door, _doorGoal, dt / 0.7f);
        _clock = Mathf.MoveToward(_clock, _clockTo, dt * 0.12f);
        Move(dt);
        Motor = Mathf.MoveToward(Motor, _power && _act <= YardAct.Glide ? _speed / Fast : 0f, dt * (_power ? 2.5f : 1.8f));
        if (!_built) return;
        if (_act <= YardAct.Glide) _ride.Root.Transform = OnGround();      // przed pozą, bo gracz stoi na podeście
        Fx(dt);
        Pose(dt);
        _me.Animate(dt);
        _vapeT = Mathf.Max(0f, _vapeT - dt);
        Settle();
        _steam.Tick(dt);
        _crumbs.Tick(dt);
        _flakes.SetShaderParameter("clock", _time);
        _portal.Clock(_clock);
    }

    void Move(float dt)
    {
        var was = _pos;
        switch (_act)
        {
            case YardAct.Ride:
                _dist += _speed * dt;
                _pos.Z -= _speed * dt;
                _pos.X = _lane + 0.13f * Mathf.Sin(_dist * 0.16f);
                float turn = 0.13f * 0.16f * Mathf.Cos(_dist * 0.16f);
                _yaw = -turn;
                _roll = 0.045f * Mathf.Sin(_dist * 0.16f);
                _steer = 1.6f * -turn + 0.02f * Mathf.Sin(_time * 7f);
                break;
            case YardAct.Dodge: Dodge(dt); break;
            case YardAct.Stop: Brake(dt); break;
            case >= YardAct.Enter and <= YardAct.Gulp: Errands(dt); break;
            case YardAct.Glide:
            {
                _speed = Mathf.Max(3.9f, _speed - (Sliding ? 0.75f : 0.4f) * dt);
                _dist += _speed * dt;
                float flat = GlideZ - IceZ;
                if (_dist < flat) _pos = V(LaneX, 0f, GlideZ - _dist);
                else
                {
                    // na lodzie tył wyprzedza przód: hulajnoga ustawia się bokiem, a gracz macha rękami
                    float k = Mathf.Min(1f, (_dist - flat) / SlideLen);
                    _slip = k;
                    _pos = Slide(k);
                    _yaw = Mathf.DegToRad(24f * Mathf.Sin(k * 7.5f) * (1f - k) - 78f * k * k);
                    _roll = 0.20f * Mathf.Sin(k * 9f) + 0.10f * k;
                    _steer = -0.55f * Mathf.Sin(k * 8f + 0.6f);
                    if (k >= 1f) Done = true;
                }
                break;
            }
            case YardAct.Buried:
                if (_t >= FlyTime) Done = true;
                break;
            case YardAct.Walk:
                _speed = MeshKit.Damp(_speed, Pace, 5f, dt);
                _dist += _speed * dt;
                _pos = Along(Way, _dist);
                _pos.Y = YardProps.FloorY * Smooth(-11.15f, -12.15f, _pos.Z);
                float to = Heading(Way, _dist);
                _yaw = MeshKit.Damp(_yaw, _yaw + Mathf.Wrap(to - _yaw, -Mathf.Pi, Mathf.Pi), 5f, dt);
                if (_dist >= Length(Way)) Done = true;
                break;
            case >= YardAct.Wake: Stroll(dt); break;
        }
        if (!_built) return;
        if (_act <= YardAct.Glide) _ride.Roll((_pos - was).Length());
        else if (_act == YardAct.Buried) _ride.Roll(5.5f * Mathf.Exp(-_t * 0.55f) * dt);      // koła kręcą się jeszcze w powietrzu
    }

    /// Mini gierka: G.In.Move skręca, dziura podrzuca i zabiera prędkość. Kto nic nie robi, też dojedzie.
    void Dodge(float dt)
    {
        float along = Mathf.Clamp((DodgeFrom - _pos.Z) / (DodgeFrom - DodgeTo), 0f, 1f);
        _speed = Mathf.MoveToward(_speed, Mathf.Lerp(DodgeSlow, DodgeFast, along), 3.2f * dt);
        _dist += _speed * dt;
        _pos.Z -= _speed * dt;
        float turn = Mathf.Clamp(G.In.Move, -1f, 1f);
        _vx = Mathf.MoveToward(_vx, turn * SideSpeed, SideAccel * dt);
        float x = Mathf.Clamp(_pos.X + _vx * dt, -Side, Side);
        if (x == _pos.X) _vx = 0f;
        _pos.X = x;
        _hop = Mathf.Max(0f, _hop - dt);
        _jolt = MeshKit.Damp(_jolt, 0f, 4.5f, dt);
        float lean = _vx / SideSpeed;
        _yaw = MeshKit.Damp(_yaw, -Mathf.Atan2(_vx, _speed) * 0.8f, 16f, dt);
        _roll = MeshKit.Damp(_roll, -0.17f * lean + 0.10f * _jolt * Mathf.Sin(_t * 31f), 14f, dt);
        _steer = MeshKit.Damp(_steer, -0.30f * lean + 0.35f * _jolt * Mathf.Sin(_t * 37f), 18f, dt);

        float wheelX = _pos.X - FrontWheel * Mathf.Sin(_yaw), wheelZ = _pos.Z - FrontWheel * Mathf.Cos(_yaw);
        bool news = false;
        for (int i = 0; i < _met.Length; i++)
        {
            if (_met[i]) continue;
            var h = YardHoles.All[i];
            if (YardHoles.Inside(h, wheelX, wheelZ))
            {
                _met[i] = _hitHole[i] = news = true;
                Hits++;
                _hop = HopTime;
                _jolt = 1f;
                _speed *= 0.55f;
                if (_built) Splash(V(h.X, 0.02f, h.Z));
            }
            else if (_pos.Z < h.Z - h.Rz) _met[i] = news = true;
        }
        if (news) Tally();
        if (_pos.Z <= DodgeTo) Done = true;
    }

    void Tally()
    {
        var s = new System.Text.StringBuilder(_met.Length);
        for (int i = 0; i < _met.Length; i++) s.Append(_hitHole[i] ? 'x' : _met[i] ? 'v' : '.');
        Marks = s.ToString();
    }

    /// Hamuje równo do zera przy krawędzi alei, potem schodzi z podestu w stronę sklepu.
    void Brake(float dt)
    {
        float left = _pos.Z - YardShop.StopAt.Z;
        if (left <= 0.01f) { _speed = 0f; if (_slip < 1f) _slip = Mathf.Min(1f, _slip + dt / StepOff); else Done = true; return; }
        _speed = Mathf.Max(0.25f, BrakeSpeed * Mathf.Sqrt(Mathf.Clamp(left / BrakeFrom, 0f, 1f)));
        float step = Mathf.Min(left, _speed * dt), k = 1f - (left - step) / BrakeFrom, was = _pos.X;
        _dist += step;
        _pos.Z -= step;
        _pos.X = Mathf.Lerp(BrakeX, YardShop.StopAt.X, Smooth(0f, 1f, k));
        _yaw = -Mathf.Atan2(_pos.X - was, Mathf.Max(step, 0.0001f));
        _roll = -0.5f * _yaw * (1f - k);
        _steer = 0.35f * _yaw;
        _slip = 0f;
    }

    /// Lodowa kałuża i żwir spod koła.
    void Splash(Vector3 at)
    {
        for (int i = 0; i < 26; i++)
        {
            float a = Dice(0f, Mathf.Tau), r = Dice(0.5f, 1.7f);
            _crumbs.Emit(at + V(Dice(-0.2f, 0.2f), 0f, Dice(-0.2f, 0.2f)), V(Mathf.Cos(a) * r, Dice(1.0f, 2.9f), Mathf.Sin(a) * r - 1.8f), Dice(0.012f, 0.045f), 0f, Dice(0.4f, 0.8f), new Color(i % 3 == 0 ? "3a3a40" : "d3e4f0"));
        }
        for (int i = 0; i < 5; i++) _steam.Emit(at, V(Dice(-0.8f, 0.8f), Dice(0.3f, 0.9f), Dice(-1.6f, -0.4f)), 0.12f, 0.55f, 0.6f, new Color("e8f0f7"), 0.35f);
    }

    /// Para z ust i z papierosa, śnieg spod kół i z zaspy.
    void Fx(float dt)
    {
        float facing = Woken(_act) ? _meYaw : _yaw;
        if (_act == YardAct.Fresh) facing += Mathf.DegToRad(34f); // dmucha w bok, żeby było widać twarz
        var ahead = V(-Mathf.Sin(facing), 0f, -Mathf.Cos(facing));
        if (_vapeT is > 0.35f and < 1.75f && !_eyes)
        {
            var lips = _me.Transform * _me.HeadPoint(V(0f, -0.075f, -0.17f));
            for (int i = 0; i < 2; i++)
                _steam.Emit(lips + V(Dice(-0.02f, 0.02f), Dice(-0.02f, 0.02f), Dice(-0.05f, 0.05f)), ahead * (_speed * 0.80f + Dice(0.2f, 0.9f)) + V(Dice(-0.35f, 0.15f), Dice(-0.10f, 0.28f), 0f), 0.09f, Dice(0.50f, 1.0f), Dice(1.3f, 2.2f), new Color("fbfcff"), 0.80f);
        }
        _drip += dt;
        Fizz(dt);
        if (_drip > 0.05f && _act <= YardAct.Glide && _speed > 0.3f)
        {
            _drip = 0f;
            var wheel = _ride.Root.Transform * V(0f, 0.03f, 0.60f);
            bool ice = Sliding;
            for (int i = 0; i < (ice ? 4 : 1); i++)
                _crumbs.Emit(wheel + V(Dice(-0.05f, 0.05f), 0f, 0f), ahead * _speed * (ice ? 0.75f : 0.35f) + V(Dice(-0.8f, 0.8f), Dice(0.7f, 1.9f), Dice(-0.5f, 0.5f)), Dice(0.010f, 0.026f), 0f, Dice(0.35f, 0.8f), new Color("e9f0f7"));
            if (ice) _steam.Emit(wheel, ahead * 2f + V(Dice(-0.6f, 0.6f), 0.3f, 0f), 0.12f, 0.6f, 0.7f, new Color("eef4fa"), 0.35f);
        }
        if (_act == YardAct.Buried && _t - dt < FlyTime * 0.72f && _t >= FlyTime * 0.72f)
        {
            // bach: zaspa wypluwa śnieg
            var at = HipIn + V(-0.15f, -0.05f, 0.15f);
            for (int i = 0; i < 120; i++)
            {
                float a = Dice(0f, Mathf.Tau), r = Dice(0.6f, 2.6f);
                _crumbs.Emit(at + V(Dice(-0.35f, 0.35f), Dice(-0.2f, 0.2f), Dice(-0.35f, 0.35f)), V(Mathf.Cos(a) * r, Dice(1.2f, 4.4f), Mathf.Sin(a) * r), Dice(0.02f, 0.085f), 0f, Dice(0.8f, 1.7f), new Color("eaf1f8"));
            }
            for (int i = 0; i < 46; i++)
            {
                float a = Dice(0f, Mathf.Tau), r = Dice(0.4f, 1.9f);
                _steam.Emit(at, V(Mathf.Cos(a) * r, Dice(0.3f, 2.2f), Mathf.Sin(a) * r), 0.25f, Dice(0.9f, 1.7f), Dice(0.7f, 1.6f), new Color("f3f7fc"), 0.55f);
            }
        }
        if (_act == YardAct.Stand && _t is > 0.25f and < 1.0f)
            for (int i = 0; i < 2; i++)                                                                                       // otrzepuje się jak pies
            {
                float a = Dice(0f, Mathf.Tau);
                _crumbs.Emit(_pos + V(Mathf.Cos(a) * 0.16f, Dice(1.2f, 1.8f), Mathf.Sin(a) * 0.16f), V(Mathf.Cos(a) * 1.5f, Dice(0.2f, 1.3f), Mathf.Sin(a) * 1.5f), Dice(0.012f, 0.040f), 0f, Dice(0.5f, 0.9f), new Color("eef4fa"));
            }
        if (_act >= YardAct.Stand && _mouth <= 0f && Mathf.PosMod(_time, 2.6f) < 0.5f && !_eyes && !_alone)
        {
            var lips = _me.Transform * _me.HeadPoint(V(0f, -0.075f, -0.15f));
            _steam.Emit(lips, (_me.Transform.Basis * V(Dice(-0.1f, 0.1f), 0.05f, -0.55f)) + V(0f, 0.06f, 0f), 0.05f, 0.30f, 1.1f, new Color("f6f9ff"), 0.16f);
        }
    }

    Transform3D OnGround()
    {
        // hulajnoga przechyla się wokół śladu kół
        float bump = _act is YardAct.Ride or YardAct.Dodge ? 0.004f * Mathf.Sin(_dist * 5.3f) + 0.003f * Mathf.Sin(_dist * 12.1f) : 0f;
        // dziura: przód wpada, potem całość podskakuje
        float u = 1f - _hop / HopTime, hop = _hop > 0f ? Mathf.Sin(u * Mathf.Pi) : 0f, nose = _hop > 0f ? 0.20f * Mathf.Sin(u * Mathf.Tau) * (1f - u) : 0f;
        return new(new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Back, _roll) * new Basis(Vector3.Right, -nose), _pos + V(0f, Mathf.Max(0f, bump) + 0.17f * hop, 0f));
    }

    // ================= gracz =================

    void Pose(float dt)
    {
        var m = _me;
        float c = _time;
        m.Neutral();
        m.Pen = m.Props = false;
        m.Stand = 1f;
        m.Omega = 11f;
        bool talks = _mouth > 0f;
        float syl = talks ? 0.10f + 0.42f * Mathf.Abs(Mathf.Sin(c * 11f)) * (0.6f + 0.4f * Mathf.Sin(c * 3.1f)) : 0f;
        m.Face(0.15f, syl, 0f, -0.1f, 0.9f);
        switch (_act)
        {
            case YardAct.Ride:
            {
                m.Transform = _ride.Root.Transform * new Transform3D(Basis.Identity, V(0f, YardProps.Scooter.DeckY, 0.075f));
                Hold(m, 1f, 1f);
                m.Gait = 0f; m.Stride = 0.135f;
                m.Put(Ch.Lean, 10f);
                m.Put(Ch.LookPitch, 3f);
                m.Put(Ch.LookYaw, 5f * Mathf.Sin(c * 0.7f));
                m.AddPitch = 0.7f * Mathf.Sin(_dist * 5.3f);
                m.Put(Ch.Lid, 0.72f);
                if (_vapeT > 0f) Smoke(m, VapeTime - _vapeT);
                break;
            }
            case YardAct.Dodge:
            {
                m.Transform = _ride.Root.Transform * new Transform3D(Basis.Identity, V(0f, YardProps.Scooter.DeckY, 0.075f));
                Hold(m, 1f, 1f);
                m.Gait = 0f; m.Stride = 0.135f;
                float lean = _vx / SideSpeed;
                m.Put(Ch.Lean, 11f + 9f * _jolt);
                m.Put(Ch.Side, -7f * lean);
                m.Put(Ch.LookPitch, 7f);
                m.Put(Ch.LookYaw, -14f * lean);
                m.AddPitch = 0.7f * Mathf.Sin(_dist * 5.3f) + 9f * _jolt * Mathf.Sin(_t * 27f);
                m.Put(Ch.Lid, 0.95f);
                if (_jolt > 0.25f) m.Face(-0.6f, 0.5f, 0.8f, 0.6f, 1.2f);
                m.Omega = 14f;
                break;
            }
            case YardAct.Stop:
            {
                // jedną nogą na ziemię, drugą obok: hulajnoga stoi oparta o prawą rękę
                float off = Smooth(0f, 1f, _slip), hop = 0.05f * Mathf.Sin(_slip * Mathf.Pi);
                var on = _ride.Root.Transform * new Transform3D(Basis.Identity, V(0f, YardProps.Scooter.DeckY, 0.075f));
                var by = new Transform3D(new Basis(Vector3.Up, _yaw + Mathf.DegToRad(38f)), _pos + V(-0.40f, 0f, 0.02f));
                m.Transform = on.InterpolateWith(by, off).Translated(V(0f, hop, 0f));
                m.Gait = off * Mathf.Pi; m.Stride = Mathf.Lerp(0.135f, 0.05f, off);
                Hold(m, 1f - off, 1f);
                if (off > 0f)
                {
                    m.HandL(LeftGrip(m).Lerp(V(-0.285f, 0.735f, -0.05f), off), V(-14f, 4f, 0f).Lerp(V(-78f, 10f, 0f), off), 0.4f);
                    m.HandR((m.Transform.AffineInverse() * _ride.Grip(1f) + V(0f, 0.030f, 0.066f)).Lerp(LeftGrip(m), off), V(-14f, -4f, 0f), 0.82f);
                }
                m.Put(Ch.Lean, Mathf.Lerp(3f, 1f, off));
                m.Put(Ch.LookYaw, Mathf.Lerp(18f, 46f, off));
                m.Put(Ch.LookPitch, Mathf.Lerp(2f, talks ? -4f : -12f, off));
                m.Face(0.1f, syl, 0.35f * off, 0.1f, 0.92f);
                break;
            }
            case >= YardAct.Enter and <= YardAct.Gulp: PoseShopper(m, dt, syl); break;
            case YardAct.Glide:
            {
                m.Transform = _ride.Root.Transform * new Transform3D(Basis.Identity, V(0f, YardProps.Scooter.DeckY, 0.075f));
                float w = Smooth(0.03f, 0.20f, _slip);
                m.Gait = 0f; m.Stride = 0.135f;
                Hold(m, 1f - w, 1f);
                if (w > 0f) m.HandL(V(-0.46f, 1.42f + 0.16f * Mathf.Sin(c * 15f), -0.06f + 0.16f * Mathf.Cos(c * 15f)).Lerp(LeftGrip(m), 1f - w), V(20f, 60f, 20f), 0.05f);
                m.Put(Ch.Lean, Mathf.Lerp(12f, -13f + 12f * Mathf.Sin(c * 8f), w));
                m.Put(Ch.Side, w * 17f * Mathf.Sin(c * 6.3f));
                m.Put(Ch.LookPitch, 4f);
                m.Put(Ch.LookYaw, -14f * w);
                m.Face(w > 0f ? -0.6f : 0f, w * 0.9f, w, w * 0.7f, Mathf.Lerp(0.85f, 1.3f, w));
                m.Omega = 14f;
                break;
            }
            case YardAct.Buried:
            {
                // salto nad kierownicą: biodra lecą łukiem, a ciało obraca się głową w dół
                float k = Mathf.Clamp(_t / FlyTime, 0f, 1f), pitch = Mathf.Lerp(0f, -157f, Smooth(0f, 1f, k));
                var from = _hitMe * V(0f, 0.80f, 0f);
                var hip = from.Lerp(HipIn, k) + V(0f, 0.55f * Mathf.Sin(k * Mathf.Pi), 0f);
                float yaw = Mathf.LerpAngle(_yaw, Mathf.DegToRad(-58f), k), limp = Smooth(1.0f, 2.6f, _t);
                var turn = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Mathf.DegToRad(pitch + (k >= 1f ? 2.5f * Mathf.Sin(c * 9f) * (1f - 0.8f * limp) : 0f)));
                m.Transform = new Transform3D(turn, hip - turn * V(0f, 0.80f, 0f));
                m.HandL(V(-0.42f, 1.62f, -0.25f), V(-60f, 20f, 0f), 0.1f);
                m.HandR(V(0.42f, 1.62f, -0.25f), V(-60f, -20f, 0f), 0.1f);
                m.Put(Ch.Lean, 4f);
                m.Gait = c * Mathf.Lerp(11f, 3.2f, limp);
                m.Stride = 0.19f * Mathf.Lerp(1f, 0.55f, limp);
                break;
            }
            case YardAct.Stand:
            {
                m.Transform = new Transform3D(new Basis(Vector3.Up, _yaw), _pos);
                float shake = Smooth(0.15f, 0.30f, _t) * (1f - Smooth(0.75f, 1.05f, _t)), up = Smooth(1.5f, 2.1f, _t);
                m.AddYaw = shake * 26f * Mathf.Sin(c * 34f);
                m.Put(Ch.Twist, shake * 9f * Mathf.Sin(c * 34f + 1f));
                Hang(m, 0f);
                m.Put(Ch.Lean, 2f);
                m.Put(Ch.LookPitch, Mathf.Lerp(4f, -26f, up));
                m.Put(Ch.LookYaw, 0f);
                m.Face(-0.12f, syl, up * 0.5f, 0f, Mathf.Lerp(0.55f, 0.95f, up));
                m.Stride = 0.02f;
                m.Omega = 16f;
                break;
            }
            case YardAct.Walk:
            {
                m.Transform = new Transform3D(new Basis(Vector3.Up, _yaw), _pos);
                const float stride = 0.185f;
                m.Gait += Mathf.Tau * _speed * dt / (4f * stride);
                m.Stride = stride * Mathf.Clamp(_speed / Pace, 0f, 1f);
                Hang(m, 0.13f * Mathf.Clamp(_speed / Pace, 0f, 1f));
                m.Put(Ch.Lean, 5f);
                m.Put(Ch.Side, 2.2f * Mathf.Sin(m.Gait));
                m.Put(Ch.LookPitch, 0f);
                break;
            }
            case >= YardAct.Wake: PoseWoken(m, dt, syl); break;
        }
    }

    Vector3 LeftGrip(StudentModel m) => m.Transform.AffineInverse() * _ride.Grip(-1f) + V(0f, 0.030f, 0.066f);

    /// Dłonie na kierownicy: 1 trzyma, 0 puszcza.
    void Hold(StudentModel m, float left, float right)
    {
        var inv = m.Transform.AffineInverse();
        if (left > 0f) m.HandL(LeftGrip(m), V(-14f, 4f, 0f), 0.82f);
        if (right > 0f) m.HandR(inv * _ride.Grip(1f) + V(0f, 0.030f, 0.066f), V(-14f, -4f, 0f), 0.82f);
    }

    static void Hang(StudentModel m, float swing)
    {
        float sn = Mathf.Sin(m.Gait);
        m.HandL(V(-0.285f, 0.735f, -0.05f + swing * sn), V(-78f, 10f, 0f), 0.35f);
        m.HandR(V(0.285f, 0.735f, -0.05f - swing * sn), V(-78f, -10f, 0f), 0.35f);
    }

    /// Prawa ręka z papierosem do ust, wdech, wydech w bok, żeby nie wjechać we własną chmurę.
    void Smoke(StudentModel m, float t)
    {
        float up = Smooth(0f, 0.42f, t) * (1f - Smooth(1.55f, 2.0f, t)), blow = Smooth(1.75f, 1.95f, t) * (1f - Smooth(3.15f, 3.35f, t));
        var grip = m.Transform.AffineInverse() * _ride.Grip(1f) + V(0f, 0.030f, 0.066f);
        m.HandR(grip.Lerp(m.HeadPoint(V(0.085f, -0.108f, -0.205f)), up), V(-14f, -4f, 0f).Lerp(V(12f, 62f, 8f), up), 0.82f);
        m.Put(Ch.LookYaw, 16f * blow);
        m.Put(Ch.LookPitch, 3f - 9f * blow);
        bool pull = t is > 0.45f and < 1.5f;
        m.Face(blow > 0.4f ? -0.15f : 0.1f, blow > 0.4f ? 0.34f : 0f, blow, -0.1f, pull ? 0.35f : 0.75f);
        _led.EmissionEnergyMultiplier = pull ? 5f : 0.8f;
    }

    /// Wszystko, co zależy od gotowej pozy: hulajnoga, plecak, szalik, ręce z oczu gracza, wrona, drzwi.
    void Settle()
    {
        if (_act < YardAct.Buried) _ride.Root.Transform = OnGround();
        else if (_act == YardAct.Buried && _t < FlyTime)
        {
            float k = Smooth(0f, 1f, _t / FlyTime);
            var t = _hit.InterpolateWith(Fallen, k);
            t.Origin += V(0f, 0.35f * Mathf.Sin(k * Mathf.Pi), 0f);
            _ride.Root.Transform = t;
        }
        else _ride.Root.Transform = Fallen;
        _ride.Steer.Rotation = V(0f, _act < YardAct.Buried ? _steer : -0.75f, 0f);
        _ride.Show(_power ? Mathf.RoundToInt(_speed * 3.6f) : 0, _percent, _power);

        bool body = !_eyes;
        _me.Visible = body;
        _bag.Visible = body;
        _bag.Transform = _trunk.Transform * new Transform3D(Basis.Identity.Scaled(V(1.02f, 1.02f, 1f)), V(0f, 0.030f, 0.215f));
        _vape.Visible = _act == YardAct.Ride && _vapeT > 0f;
        ShowCan();
        ShowFresh();
        Scarf(body);
        Hands();

        var look = _act >= YardAct.Buried ? _act == YardAct.Buried ? HipIn + V(0f, 0.6f, 0f) : _me.Transform * _me.HeadCenter : _pos + V(0f, 1.4f, 0f);
        _crow.Look(look, 0.38f * Mathf.Sin(_time * 0.9f) * Smooth(0.2f, 0.6f, Mathf.Sin(_time * 0.45f)), _caw > 0f ? Mathf.Abs(Mathf.Sin(_caw * 7f)) : 0f);
        _shop.Open(Smooth(0f, 1f, _door));
        _portal.Open(_act == YardAct.Walk ? Smooth(5.75f, 6.75f, _dist) : 0f);
    }

    void Scarf(bool show)
    {
        float wind = Mathf.Clamp(_act == YardAct.Walk ? 0.12f : _speed / Fast, 0f, 1f);
        var root = _me.Transform * _trunk.Transform;
        Vector3 at = root * V(0.045f, 0.470f, 0.105f), back = _me.Transform.Basis.Z;
        bool dive = _act == YardAct.Buried;
        for (int i = 0; i < _scarf.Length; i++)
        {
            float a = i / (_scarf.Length - 1f), wave = Mathf.Sin(_time * 13f - i * 1.15f) * (0.10f + 0.30f * a) * wind;
            float drop = Mathf.Lerp(i == 0 ? -0.9f : -1.42f, -0.16f - 0.20f * a, wind) + wave;
            var side = _me.Transform.Basis.X * (0.35f * Mathf.Sin(_time * 7f - i * 0.8f) * a * wind);
            var dir = (back * Mathf.Cos(drop) + Vector3.Up * Mathf.Sin(drop) + side).Normalized();
            var x = Vector3.Up.Cross(dir).Normalized();
            _scarf[i].Visible = show && !dive && _act < YardAct.Stand;
            _scarf[i].Transform = new Transform3D(new Basis(x, dir.Cross(x), dir), at);
            at += dir * 0.066f;
        }
    }

    /// Dłonie na kierownicy widziane oczami jadącego.
    void Hands()
    {
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f;
            _hand[k].Root.Visible = _arm[k].Visible = _eyes;
            if (!_eyes) continue;
            var basis = _ride.Root.Transform.Basis * _ride.Steer.Transform.Basis;
            var grip = _ride.Grip(s) + basis * V(s * 0.012f, 0f, 0f);
            var frame = HandModel.Frame(grip, basis * V(s * 0.05f, -0.30f, -1f), basis * V(-s, 0f, 0f), s);
            frame.Origin = grip - frame.Basis * V(0f, -0.031f, -0.043f);
            _hand[k].Root.Transform = frame;
            Vector3 elbow = _hand[k].Elbow, d = _ride.Root.Transform * V(s * 0.30f, 1.10f, 0.52f) - elbow;
            _arm[k].Transform = new Transform3D(Basis.LookingAt(-d.Normalized(), Vector3.Up) * Basis.FromScale(V(1f, 1f, d.Length())), elbow);
        }
    }
}
