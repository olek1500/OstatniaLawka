using Godot;

namespace OstatniaLawka;

/// Światło sali dla tych, którzy nie korzystają ze świateł silnika (dym liczy je sam w shaderze).
/// Zapisuje tylko Classroom, reszta czyta.
public static class RoomFx
{
    public static float Sun = 1f;                  // ile słońca wpada przez okna
    public static float Beam;                      // 0..1 jasność rzutnika
    public static float Steam;                     // 0..1 ile pary daje czajnik
    public static float Alarm;                     // 0..1 czerwony błysk czujnika
    public static readonly Vector3 BeamFrom = new(0f, 2.9f, -0.7f), ScreenAt = new(0f, 1.62f, -4.82f);
    public const float BeamAngle = 19f;            // połowa kąta stożka w stopniach

    public static void Reset() { Sun = 1f; Beam = Steam = Alarm = 0f; }
}

/// Zdarzenia losowe w sali. Stan liczy TickEvents, a węzły ustawia Pose: raz na klatkę, choćby kroków gry było tysiące.
public partial class Classroom
{
    static float Ramp(float x, float a, float b)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    static float Frac(float v) => v - Mathf.Floor(v);

    /// Powtarzalne "losowe" 0..1, zmienia się hz razy na sekundę.
    static float Spark(int id, float t, float hz) => Frac(Mathf.Sin(id * 7.3f + Mathf.Floor(t * hz) * 12.9898f) * 4375.85f);

    /// Ile zapowiedzi danego zdarzenia już minęło (0 = nie jest zapowiedziane).
    static float WarnOf(string id) =>
        G.Event is { } e && G.EventWarn > 0f && e.Id == id ? Mathf.Clamp(1f - G.EventWarn / Mathf.Max(e.Warn, 0.1f), 0.01f, 1f) : 0f;

    static bool Uses(LevelConfig cfg, string id) => cfg.Signature == id || System.Array.Exists(cfg.Events, e => e.Id == id);

    Callable _poseCall;
    bool _poseQueued;

    void BuildEvents(ClassroomProps.Batch b)
    {
        _poseCall = Callable.From(LatePose);
        BuildSlides(b);
        BuildKettle();
        BuildSensor();
        BuildDraught();
        BuildSpeaker();
        _pigeon = ClassroomProps.Pigeon(this);
        _pigeon.Root.Scale = Vector3.One * 1.25f;
        _exitLight = Extra(new OmniLight3D { OmniRange = 2.6f, OmniAttenuation = 0.9f }, V(3.6f, 2.2f, -4f), new Color("59e39a"));
    }

    /// Światło zdarzenia: bez cieni, zgaszone, dopóki nie jest potrzebne.
    T Extra<T>(T l, Vector3 pos, Color c) where T : Light3D
    {
        l.Position = pos;
        l.LightColor = c;
        l.LightSpecular = 0.1f;
        l.LightVolumetricFogEnergy = 0f;
        l.ShadowEnabled = false;
        l.Visible = false;
        AddChild(l);
        return l;
    }

    void ResetEvents(LevelConfig cfg)
    {
        RoomFx.Reset();
        _powerOn = true;
        _powerT = 99f;
        _dark = 0f;
        for (int j = 0; j < LampCount; j++) _lamp[j] = 1f;

        _slidesOn = false;
        _slide = _dim = _proj = _slideT = 0f;
        _slideNo = 0;

        _hasKettle = Uses(cfg, "czajnik");
        _kettleOn = false;
        _boil = _fogged = _steamAge = _cloudAge = 0f;
        _kettle.Root.Visible = _hasKettle;
        // Nad czajnikiem zasłona jest podwinięta, żeby się nie gotowała razem z wodą.
        float curl = _hasKettle ? 0.7f : 1f;
        _myCurtain.Scale = new Vector3(1f, curl, 1f);
        _myCurtain.Position = new Vector3(_myCurtain.Position.X, CurtainTop - CurtainH * 0.5f * curl, CurtainZ);

        _hasSensor = Uses(cfg, "czujnik");
        _sensorOn = false;
        _sens = _alarm = _ledPhase = _beaconYaw = 0f;
        _sensorRoot.Visible = _hasSensor;

        _doorOpen = _doorGust = false;
        _doorA = _doorV = _draught = _noteA = _noteV = 0f;
        _draughtT = 99f;

        _speakerOn = false;
        _spk = _spkT = 0f;

        _pigOn = false;
        _pig = _pigT = _pigWalk = _pigShift = _pigLook = _pigTilt = 0f;
        _pigYaw = SitYaw;

        foreach (var p in new[] { _steam, _cloud, _papers })
        {
            p.Emitting = false;
            p.Visible = false;             // stare cząstki znikają razem z emiterem
        }
    }

    void TickEvents(float dt)
    {
        TickPower(dt);
        TickSlides(dt);
        TickKettle(dt);
        TickSensor(dt);
        TickDraught(dt);
        TickSpeaker(dt);
        TickPigeon(dt);
        RoomFx.Sun = (1f - 0.88f * _dark) * (1f - _dim);
        RoomFx.Beam = BeamNow;
        RoomFx.Steam = _boil;
        RoomFx.Alarm = _alarm;
    }

    void QueuePose()
    {
        if (_poseQueued) return;
        _poseQueued = true;
        _poseCall.CallDeferred();
    }

    void LatePose()
    {
        _poseQueued = false;
        if (IsInsideTree()) Pose();
    }

    void Pose()
    {
        PoseLight();
        PoseSlides();
        PoseKettle();
        PoseSensor();
        PoseDraught();
        PoseSpeaker();
        PosePigeon();
    }

    /// Włącza emiter tak, jakby działał już age sekund: symulacja bywa szybsza niż obraz (testy, przycięcia).
    static void Emit(GpuParticles3D p, bool on, float age)
    {
        if (on == p.Emitting) return;
        if (on)
        {
            p.Visible = true;
            p.Preprocess = System.Math.Min(age, p.Lifetime);
            p.Restart();
        }
        p.Emitting = on;
    }

    // ================= prąd =================

    static readonly int[] LampOrder = { 1, 3, 5, 0, 2, 4 };   // od drzwi i tablicy w głąb sali
    readonly StandardMaterial3D _exitMat = MeshKit.NewMat(new Color("2f8f5b"), 0.6f, 0f, 0.7f);
    OmniLight3D _exitLight = null!;
    bool _powerOn = true;
    float _powerT = 99f, _dark;                               // czas od przełączenia; 0..1 jak bardzo oko siedzi w ciemności

    /// false = awaria: świetlówki gasną po kolei, zostaje chłodna poświata z okien i znak wyjścia.
    public void SetPower(bool on)
    {
        if (on == _powerOn) return;
        _powerOn = on;
        _powerT = 0f;
    }

    void TickPower(float dt)
    {
        _powerT += dt;
        _dark = MeshKit.Damp(_dark, _powerOn ? 0f : 1f, _powerOn ? 4.5f : 2.8f, dt);
    }

    float LampPower(int j)
    {
        float t = _powerT - 0.13f * LampOrder[j];
        if (_powerOn) return t > 0.8f ? 1f : t < 0.1f ? 0f : Spark(j, t, 15f) < 0.2f + t ? 1f : 0.06f;
        return t < 0f ? 1f : t < 0.32f && Spark(j, t, 19f) > 0.45f ? 0.85f : 0f;
    }

    // ================= slajdy =================

    const float ScreenTop = 2.35f, ScreenZ = -4.835f, ScreenW = 2.48f, ScreenH = 1.4f, Margin = 0.03f;
    const float SlideTime = 3.3f, ShutterUp = 1.86f;
    static readonly int[] ShowA = { 0, 1, 2, 4, 3 }, ShowB = { 0, 3, 2, 4, 1 };

    bool _slidesOn;
    float _slide, _dim, _proj, _slideT;                       // postęp zjazdu, przygaszenie sali, lampa rzutnika
    int _slideNo, _slideRun, _slideShown = -1, _slideMod = -1;
    readonly Node3D[] _shutters = new Node3D[4];
    Node3D _cloth = null!, _rod = null!, _picture = null!;
    readonly Node3D[] _slideText = new Node3D[ClassroomProps.SlideCount];
    readonly ImageTexture[] _slideTex = new ImageTexture[ClassroomProps.SlideCount];
    Label3D _slidePage = null!;
    readonly StandardMaterial3D _lensMat = MeshKit.NewMat(new Color("dfe9ff"), 0.3f, 0f, 0.02f);
    StandardMaterial3D _slideMat = null!;
    SpotLight3D _beam = null!;
    OmniLight3D _screenGlow = null!;

    /// Ekran zjeżdża na tablicę, rolety zasłaniają okna, rzutnik rzuca snop.
    public void SetSlides(bool on)
    {
        if (on == _slidesOn) return;
        _slidesOn = on;
        if (!on) return;
        _slideNo = 0;
        _slideT = 0f;
        _slideRun++;
    }

    /// Zmiana slajdu to krótkie mrugnięcie lampy.
    float BeamNow => _proj * (_slideT < 0.14f ? 0.15f : 1f);

    void BuildSlides(ClassroomProps.Batch b)
    {
        // kaseta ekranu mieści się między ramą tablicy a zegarem
        b.At(Vector3.Zero);
        b.Tube(V(-1.37f, ScreenTop + 0.035f, ScreenZ - 0.02f), V(1.37f, ScreenTop + 0.035f, ScreenZ - 0.02f), 0.038f, Palette.Paper, false);
        for (int i = -1; i <= 1; i += 2)
            b.Box(V(0.04f, 0.075f, 0.18f), Palette.MetalLight, V(i * 1.36f, ScreenTop + 0.035f, -4.91f), default, false);

        var root = MeshKit.Pivot(this, V(0f, ScreenTop, ScreenZ), "Ekran");
        _cloth = MeshKit.Pivot(root, Vector3.Zero);
        const float full = ScreenH + 2f * Margin;
        Still(MeshKit.Add(_cloth, new QuadMesh { Size = new Vector2(ScreenW + 0.08f, full) }, MeshKit.Mat(Palette.VapeTip), V(0f, -full * 0.5f, 0f)));
        Still(MeshKit.Add(_cloth, new QuadMesh { Size = new Vector2(ScreenW, ScreenH) }, MeshKit.Mat(new Color("f2f1ec"), 1f), V(0f, -full * 0.5f, 0.004f)));
        _rod = MeshKit.Pivot(root, Vector3.Zero);
        Still(MeshKit.Cyl(_rod, 0.017f, 0.017f, ScreenW + 0.14f, Palette.Paper, V(0f, 0f, 0.006f), V(0f, 0f, 90f), 10));
        Still(MeshKit.Cyl(_rod, 0.004f, 0.004f, 0.09f, Palette.Ink, V(0f, -0.05f, 0.006f), null, 6));

        _picture = MeshKit.Pivot(root, V(0f, -full * 0.5f, 0f), "Obraz");
        _slideMat = new StandardMaterial3D { Roughness = 1f, EmissionEnabled = true, EmissionEnergyMultiplier = 0.55f };
        Still(MeshKit.Add(_picture, new QuadMesh { Size = new Vector2(ScreenW, ScreenH) }, _slideMat, V(0f, 0f, 0.009f)));
        var font = new SystemFont { FontNames = new[] { "Comic Sans MS", "Comic Neue", "Segoe Print", "Chalkboard SE" }, GenerateMipmaps = true };
        var texts = MeshKit.Pivot(_picture, V(0f, 0f, 0.014f));
        for (int i = 0; i < _slideText.Length; i++)
        {
            _slideTex[i] = ClassroomProps.SlideTexture(i);
            _slideText[i] = ClassroomProps.SlideText(texts, i, font, ScreenW / 16f);
        }
        _slidePage = ClassroomProps.Text(texts, "7/140", 0.12f, new Color("5a6478"), V(0.98f, -0.6f, 0f), Vector3.Zero);
        _slidePage.Font = font;

        ClassroomProps.Projector(b, RoomFx.BeamFrom, _lensMat);
        _beam = Extra(new SpotLight3D { SpotRange = 8f, SpotAttenuation = 0.5f, SpotAngle = 21f, SpotAngleAttenuation = 6f }, RoomFx.BeamFrom, new Color("eef3ff"));
        _beam.LookAtFromPosition(RoomFx.BeamFrom, RoomFx.ScreenAt, Vector3.Up);
        _beam.LightVolumetricFogEnergy = 13f;
        _beam.ShadowEnabled = true;                           // jedyne nowe światło z cieniem: prowadzący wchodzi w kadr
        _beam.LightProjector = ClassroomProps.BeamMask(0.8f, 0.44f);
        _screenGlow = Extra(new OmniLight3D { OmniRange = 6f, OmniAttenuation = 0.8f }, V(0f, 1.6f, -4.1f), new Color("dde7ff"));

        // rolety na zewnątrz szyb: nie zahaczają o kwiatki ani o skrzydło okna gracza
        for (int i = 0; i < _shutters.Length; i++)
        {
            _shutters[i] = MeshKit.Pivot(this, V(-4.205f, 0f, Layout.WindowZ[i]), "Roleta");
            var sb = new ClassroomProps.Batch();
            ClassroomProps.Shutter(sb, WinW(i) - 0.01f, Layout.WindowTopY - Layout.WindowSillY - 0.07f);
            sb.Flush(_shutters[i]);
        }
    }

    static void Still(MeshInstance3D m) => m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

    void TickSlides(float dt)
    {
        _slide = Mathf.MoveToward(_slide, _slidesOn ? 1f : 0f, dt / (_slidesOn ? 1.5f : 1.1f));
        _dim = Ramp(_slide, 0.05f, 0.7f);
        _proj = Ramp(_slide, 0.76f, 0.92f);
        if (_proj <= 0f) return;
        _slideT += dt;
        if (_slidesOn && _slideT >= SlideTime) { _slideT = 0f; _slideNo++; }
    }

    /// Prowadzący stoi z boku i wodzi palcem po brzegu ekranu.
    Vector3 SlidePointer() => new(-1.08f + 0.05f * Mathf.Sin(_time * 0.9f), 1.5f + 0.26f * Mathf.Sin(_time * 0.55f), ScreenZ + 0.03f);

    void PoseSlides()
    {
        bool any = _slide > 0.001f;
        float down = Ramp(_slide, 0f, 0.8f), unroll = Ramp(_slide, 0.05f, 0.74f), lit = BeamNow;
        for (int i = 0; i < _shutters.Length; i++)
        {
            _shutters[i].Visible = any;
            _shutters[i].Position = new Vector3(-4.205f, Layout.WindowSillY + 0.075f + ShutterUp * (1f - down), Layout.WindowZ[i]);
        }
        _cloth.Visible = _rod.Visible = any;
        _cloth.Scale = new Vector3(1f, Mathf.Max(unroll, 0.01f), 1f);
        _rod.Position = new Vector3(0f, -(ScreenH + 2f * Margin) * unroll, 0f);

        _lensMat.EmissionEnergyMultiplier = 0.02f + 6f * lit;
        Lit(_beam, 1.5f * lit * (1f + 0.02f * Mathf.Sin(_time * 31f)));
        Lit(_screenGlow, 0.75f * lit);
        _picture.Visible = _proj > 0.3f && _slideT >= 0.14f;
        if (!_picture.Visible) return;
        int show = (_slideRun % 2 == 1 ? ShowA : ShowB)[_slideNo % ShowA.Length];
        if (show == _slideShown && _slideNo == _slideMod) return;
        _slideShown = show;
        _slideMod = _slideNo;
        _slideMat.AlbedoTexture = _slideTex[show];
        _slideMat.EmissionTexture = _slideTex[show];
        for (int i = 0; i < _slideText.Length; i++) _slideText[i].Visible = i == show;
        _slidePage.Text = $"{7 + _slideNo}/140";
    }

    // ================= czajnik =================

    ClassroomProps.KettleRig _kettle = null!;
    GpuParticles3D _steam = null!, _cloud = null!;            // strumień z dziobka i obłok, który osiada obok ławki gracza
    bool _hasKettle, _kettleOn;
    float _boil, _fogged, _steamAge, _cloudAge, _glassLit = -1f;

    /// Stoi tylko na lekcjach, na których może się zagotować.
    public void SetKettle(bool on) => _kettleOn = on && _hasKettle;

    void BuildKettle()
    {
        _kettle = ClassroomProps.Kettle(this);
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            VertexColorUseAsAlbedo = true,
            AlbedoTexture = ClassroomProps.PuffTexture(),
            ProximityFadeEnabled = true,
            ProximityFadeDistance = 0.25f,
            DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha,
            DistanceFadeMinDistance = 0.3f,
            DistanceFadeMaxDistance = 0.95f,
        };
        _steam = Vapor(mat, 64, 3.4f, 0.75f, 0.42f, new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.012f,
            Direction = V(0.55f, 1f, 0f),
            Spread = 11f,
            InitialVelocityMin = 0.4f,
            InitialVelocityMax = 0.7f,
            DampingMin = 0.1f,
            DampingMax = 0.16f,
            Gravity = V(0.06f, 0.05f, -0.03f),
        });
        _steam.Position = _kettle.Spout;
        _steam.VisibilityAabb = new Aabb(V(-1.2f, -0.4f, -1.6f), V(3f, 2.8f, 3.2f));
        // Linia wzroku z ławki na lewy brzeg tablicy biegnie przez x = -2.45, więc obłok kończy się wcześniej.
        _cloud = Vapor(mat, 46, 5f, 1.15f, 0.26f, new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = V(0.16f, 0.2f, 0.4f),
            Direction = V(1f, 0.7f, -0.2f),
            Spread = 35f,
            InitialVelocityMin = 0.06f,
            InitialVelocityMax = 0.16f,
            Gravity = V(0f, 0.012f, 0f),
        });
        _cloud.Position = V(-3.42f, 1.5f, 2.8f);
        _cloud.VisibilityAabb = new Aabb(V(-1.4f, -1.2f, -1.8f), V(3.2f, 3f, 3.6f));
    }

    GpuParticles3D Vapor(Material mat, int amount, float life, float size, float alpha, ParticleProcessMaterial m)
    {
        var grow = new Curve();
        grow.AddPoint(new Vector2(0f, 0.1f));
        grow.AddPoint(new Vector2(0.35f, 0.55f));
        grow.AddPoint(new Vector2(1f, 1f));
        var white = new Color("f3f4f6");
        m.ScaleMin = 0.75f * size;
        m.ScaleMax = 1.15f * size;
        m.ScaleCurve = new CurveTexture { Curve = grow };
        m.AngleMin = -180f;
        m.AngleMax = 180f;
        m.AngularVelocityMin = -22f;
        m.AngularVelocityMax = 22f;
        m.ColorRamp = new GradientTexture1D
        {
            Gradient = new Gradient
            {
                Offsets = new[] { 0f, 0.12f, 0.5f, 1f },
                Colors = new[] { new Color(white, 0f), new Color(white, alpha), new Color(white, 0.6f * alpha), new Color(white, 0f) },
            },
        };
        var p = new GpuParticles3D
        {
            Amount = amount,
            Lifetime = life,
            Emitting = false,
            Visible = false,
            ProcessMaterial = m,
            DrawPass1 = new QuadMesh { Size = Vector2.One, Material = mat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(p);
        return p;
    }

    void TickKettle(float dt)
    {
        if (!_hasKettle) return;
        float want = _kettleOn ? 1f : 0.34f * Mathf.Sqrt(WarnOf("czajnik"));
        _boil = MeshKit.Damp(_boil, want, want > _boil ? 2.4f : 1.3f, dt);
        if (_boil < 0.002f && want == 0f) _boil = 0f;
        _fogged = MeshKit.Damp(_fogged, _boil * _boil, _boil > _fogged ? 0.7f : 0.25f, dt);   // szyby parują i długo schną
        _steamAge = _boil > 0.05f ? _steamAge + dt : 0f;
        _cloudAge = _boil > 0.5f ? _cloudAge + dt : 0f;
    }

    void PoseKettle()
    {
        if (Mathf.Abs(_fogged - _glassLit) > 0.004f || _glassLit < 0f)
        {
            _glassLit = _fogged;
            _glass.AlbedoColor = new Color(0.8f, 0.9f, 1f, 0.07f).Lerp(new Color(0.95f, 0.97f, 1f, 0.5f), _fogged);
        }
        if (!_hasKettle) return;
        float k = _boil * _boil, t = _time;
        _kettle.Pot.Position = Layout.KettlePos + new Vector3(0.004f * Mathf.Sin(t * 61f), 0.007f * Mathf.Abs(Mathf.Sin(t * 47f)), 0.004f * Mathf.Cos(t * 53f)) * k;
        _kettle.Pot.RotationDegrees = new Vector3(2.4f * Mathf.Sin(t * 43f) * k, 30f + 3f * Mathf.Sin(t * 37f) * k, 2.4f * Mathf.Cos(t * 51f) * k);
        _kettle.Lid.RotationDegrees = new Vector3(0f, 0f, 16f * Mathf.Abs(Mathf.Sin(t * 29f)) * k);
        _kettle.Lamp.EmissionEnergyMultiplier = _kettleOn || WarnOf("czajnik") > 0f ? 3.5f : 0.08f;
        Emit(_steam, _steamAge > 0f, _steamAge);
        Emit(_cloud, _cloudAge > 0f, _cloudAge);
        _steam.AmountRatio = Mathf.Lerp(0.14f, 1f, Ramp(_boil, 0.3f, 0.85f));
    }

    // ================= czujnik dymu =================

    Node3D _sensorRoot = null!;
    StandardMaterial3D _led = null!;
    SpotLight3D _beacon = null!;
    bool _hasSensor, _sensorOn;
    float _sens, _alarm, _ledPhase, _beaconYaw;               // 0..1 tryb pomiaru; 1..0 błysk po alarmie

    /// Wisi tylko na lekcjach z czujnikiem. on = mierzy: czerwona dioda i światło obrotowe.
    public void SetSensor(bool on) => _sensorOn = on && _hasSensor;

    void OnSensorAlarm() => _alarm = 1f;

    void BuildSensor()
    {
        _sensorRoot = MeshKit.Pivot(this, Vector3.Zero, "Czujnik");
        _led = ClassroomProps.Sensor(_sensorRoot, Layout.SensorPos);
        _beacon = Extra(new SpotLight3D { SpotRange = 9f, SpotAttenuation = 0.7f, SpotAngle = 27f, SpotAngleAttenuation = 1.2f },
            Layout.SensorPos + V(0f, -0.2f, 0f), new Color("ff2a1c"));
        _beacon.LightVolumetricFogEnergy = 2.5f;
    }

    void TickSensor(float dt)
    {
        _alarm = Mathf.Max(0f, _alarm - dt);
        _sens = MeshKit.Damp(_sens, _sensorOn ? 1f : 0f, _sensorOn ? 5f : 3f, dt);
        float heat = Mathf.Clamp(G.S.SensorHeat, 0f, 1f);
        _ledPhase = Frac(_ledPhase + dt * (_sensorOn ? Mathf.Lerp(1.3f, 8f, heat) : 0.31f));
        _beaconYaw = (_beaconYaw + dt * (140f + 260f * heat)) % 360f;
    }

    void PoseSensor()
    {
        Lit(_beacon, 2.2f * _sens + 2f * _alarm);
        _beacon.RotationDegrees = new Vector3(9f, -_beaconYaw, 0f);
        if (!_hasSensor) return;
        bool red = _sensorOn || _sens > 0.5f || _alarm > 0f;
        float glow = red ? 0.3f + 5f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(_ledPhase * Mathf.Tau), 3f) : _ledPhase < 0.05f ? 5f : 0.15f;
        var c = red ? new Color("ff3020") : new Color("4fd06a");
        _led.AlbedoColor = c;
        _led.Emission = c;
        _led.EmissionEnergyMultiplier = glow;
    }

    // ================= drzwi i przeciąg =================

    static readonly Color[] HallCols = { new("fbf3dd"), new("b5cba9"), new("cdb487"), new("a77a4a") };   // ściana, lamperia, podłoga, drzwi
    readonly StandardMaterial3D[] _hallMats = { Unlit(), Unlit(), Unlit(), Unlit() };
    Node3D _doorLeaf = null!, _notices = null!;
    OmniLight3D _hallLight = null!;
    GpuParticles3D _papers = null!;
    bool _doorOpen, _doorGust;
    float _hallLit = -1f, _doorA, _doorV;                     // kąt i prędkość skrzydła w stopniach
    float _draughtT = 99f, _draught, _noteA, _noteV;          // czas od podmuchu, siła wiatru, wahadło tablicy ogłoszeń

    const string PaperShader = @"
shader_type spatial;
render_mode cull_disabled;
uniform vec3 paper : source_color = vec3(0.965, 0.945, 0.89);
uniform vec3 ink : source_color = vec3(0.35, 0.45, 0.68);

void vertex() {
	float id = float(INSTANCE_ID);
	vec3 k = normalize(sin(vec3(id * 1.7 + 0.4, id * 2.9 + 1.3, id * 4.1 + 2.2)) + vec3(0.02));
	float a = INSTANCE_CUSTOM.x + id;
	float s = sin(a);
	float c = cos(a);
	VERTEX.z += 3.5 * VERTEX.y * VERTEX.y * sin(a * 0.7 + id); // kartka się wygina
	VERTEX = VERTEX * c + cross(k, VERTEX) * s + k * dot(k, VERTEX) * (1.0 - c);
	NORMAL = NORMAL * c + cross(k, NORMAL) * s + k * dot(k, NORMAL) * (1.0 - c);
}

void fragment() {
	float row = abs(fract(UV.y * 11.0) - 0.5);
	float inside = step(0.1, UV.x) * step(UV.x, 0.88) * step(0.12, UV.y) * step(UV.y, 0.86);
	ALBEDO = mix(paper, ink, inside * (1.0 - smoothstep(0.07, 0.14, row)) * 0.55);
	ROUGHNESS = 0.95;
	BACKLIGHT = paper * 0.25;
}
";

    void BuildDraught()
    {
        _notices = ClassroomProps.NoticeBoard(this, V(Layout.HalfW - 0.014f, 2.42f, -1.85f));
        _hallLight = Extra(new OmniLight3D { OmniRange = 4.5f, OmniAttenuation = 0.7f }, V(4.55f, 1.9f, -4.1f), new Color("fff4dc"));
        var fade = new Curve();
        fade.AddPoint(new Vector2(0f, 0.6f));
        fade.AddPoint(new Vector2(0.08f, 1f));
        fade.AddPoint(new Vector2(0.85f, 1f));
        fade.AddPoint(new Vector2(1f, 0f));
        // 7 m od drzwi do okien w ok. 2 s; kierunek +Z niesie część kartek nad ławkami
        _papers = new GpuParticles3D
        {
            Amount = 54,
            Lifetime = 2.5f,
            Emitting = false,
            Visible = false,
            Position = V(3.65f, 1.35f, -3.95f),
            VisibilityAabb = new Aabb(V(-8f, -2f, -2f), V(9f, 4f, 10f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = V(0.1f, 0.6f, 0.3f),
                Direction = V(-1f, 0.12f, 0.62f),
                Spread = 17f,
                InitialVelocityMin = 3.2f,
                InitialVelocityMax = 5.2f,
                DampingMin = 0.4f,
                DampingMax = 0.9f,
                Gravity = V(0f, -0.45f, 0f),
                AngleMin = -180f,
                AngleMax = 180f,
                AngularVelocityMin = 160f,
                AngularVelocityMax = 420f,
                ScaleMin = 0.8f,
                ScaleMax = 1.15f,
                ScaleCurve = new CurveTexture { Curve = fade },
            },
            DrawPass1 = new QuadMesh
            {
                Size = new Vector2(0.19f, 0.26f),
                SubdivideDepth = 4,
                Material = new ShaderMaterial { Shader = new Shader { Code = PaperShader } },
            },
        };
        AddChild(_papers);
    }

    /// Płynnie otwiera albo zamyka drzwi na korytarz.
    public void SetDoor(bool open)
    {
        _doorOpen = open;
        _doorGust = false;
    }

    /// Przeciąg: drzwi odskakują, firanki strzelają, kartki lecą od drzwi do okien.
    public void Draught()
    {
        _doorOpen = _doorGust = true;
        _doorV += 620f;
        _draughtT = 0f;
        _noteV += 1.9f;
    }

    void TickDraught(float dt)
    {
        _draughtT += dt;
        if (_doorGust && _draughtT > 6f) SetDoor(false);      // gdyby nikt ich nie zamknął
        float omen = WarnOf("przeciag"), t = _time;

        float goal = _doorGust ? 68f + 22f * Mathf.Sin(t * 6.7f) * Mathf.Exp(-0.3f * _draughtT)
            : _doorOpen ? 88f : 9f * omen * (0.6f + 0.4f * Mathf.Sin(t * 11f));
        _doorV += (75f * (goal - _doorA) - 11f * _doorV) * dt;
        _doorA += _doorV * dt;
        if (_doorA < 0f) { _doorA = 0f; _doorV = Mathf.Abs(_doorV) * 0.22f; }
        else if (_doorA > 100f) { _doorA = 100f; _doorV = -0.35f * Mathf.Abs(_doorV); }

        float wind = _draughtT < 4.3f ? (1.45f + 0.75f * Mathf.Sin(t * 6.1f)) * Mathf.Exp(-0.3f * _draughtT) : 0.3f * omen;
        _draught = MeshKit.Damp(_draught, wind, wind > _draught ? 10f : 3f, dt);
        if (_draught < 0.001f) _draught = 0f;

        _noteV += (-21f * _noteA - 1.3f * _noteV + 3f * _draught * Mathf.Sin(t * 5.3f)) * dt;
        _noteA = Mathf.Clamp(_noteA + _noteV * dt, -0.7f, 0.7f);
    }

    void PoseDraught()
    {
        _doorLeaf.RotationDegrees = new Vector3(0f, -_doorA, 0f);
        _notices.Rotation = new Vector3(_noteA, 0f, 0f);
        _curtainRest.SetShaderParameter(PWind, _draught);
        _curtainRest.SetShaderParameter(PPhase, _windPhase);
        Emit(_papers, _draughtT < 1.7f, _draughtT);
    }

    // ================= radiowęzeł =================

    ClassroomProps.SpeakerRig _speaker = null!;
    readonly Node3D[] _arcs = new Node3D[3], _notes = new Node3D[6];
    readonly StandardMaterial3D[] _arcMats = new StandardMaterial3D[3];
    bool _speakerOn;
    float _spk, _spkT;

    public void SetSpeaker(bool on) => _speakerOn = on;

    void BuildSpeaker()
    {
        _speaker = ClassroomProps.Speaker(this, Layout.SpeakerPos);
        for (int i = 0; i < _arcs.Length; i++)
        {
            _arcMats[i] = MeshKit.NewMat(new Color(Palette.Paper, 0.5f), 1f);
            _arcMats[i].ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            _arcs[i] = MeshKit.Pivot(this, Layout.SpeakerPos + V(-0.05f, 0f, 0.2f), "Fala");
            var b = new ClassroomProps.Batch();
            ClassroomProps.SoundArc(b, _arcMats[i], 212f);
            b.Flush(_arcs[i]);
        }
        Color[] cols = { Palette.Paper, new("f0d874"), Palette.Paper, new("e79a9a") };
        for (int i = 0; i < _notes.Length; i++) _notes[i] = ClassroomProps.PaperNote(this, i % 3 == 1, cols[i % cols.Length]);
    }

    void TickSpeaker(float dt)
    {
        _spk = Mathf.MoveToward(_spk, _speakerOn ? 1f : 0f, dt * 2.5f);
        _spkT = _spk > 0f ? _spkT + dt : 0f;
    }

    void PoseSpeaker()
    {
        bool on = _spk > 0f;
        foreach (var a in _arcs) a.Visible = on;
        // rytm mowy: szybkie drganie z przerwami na oddech
        float talk = on ? _spk * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(_spkT * 2.1f + Mathf.Sin(_spkT * 5.3f)))) : 0f;
        _speaker.Cone.Position = new Vector3(-0.03f, 0f, 0.088f + 0.022f * talk * Mathf.Sin(_time * 74f));
        _speaker.Cone.Scale = Vector3.One * (1f + 0.13f * talk * Mathf.Sin(_time * 74f));
        _speaker.Root.RotationDegrees = new Vector3(0f, 0f, 1.6f * talk * Mathf.Sin(_time * 57f));
        _speaker.Lamp.EmissionEnergyMultiplier = 0.1f + 4f * _spk;
        for (int i = 0; on && i < _arcs.Length; i++)
        {
            float f = Frac(_spkT * 1.15f + i / 3f), r = Mathf.Lerp(0.3f, 1.05f, f);
            _arcs[i].Scale = new Vector3(r, r, 1f);
            _arcMats[i].AlbedoColor = new Color(Palette.Paper, 0.85f * talk * Mathf.Sin(Mathf.Pi * Mathf.Sqrt(f)));
        }
        for (int i = 0; i < _notes.Length; i++)
        {
            float life = _spkT * 0.42f - i * 0.17f, f = Frac(life);
            _notes[i].Visible = on && life > 0f;
            if (!_notes[i].Visible) continue;
            float side = Spark(i, Mathf.Floor(life), 1f);
            var way = new Vector3(Mathf.Lerp(-3.4f, 0.6f, side), -0.55f, 3.6f + 1.2f * Spark(i + 9, Mathf.Floor(life), 1f));
            _notes[i].Position = Layout.SpeakerPos + new Vector3(-0.05f, -0.05f, 0.2f) + way * f
                + new Vector3(0.12f * Mathf.Sin(_spkT * 3.1f + i), 0.13f * Mathf.Sin(_spkT * 4.3f + 2f * i), 0f);
            _notes[i].RotationDegrees = new Vector3(0f, 25f * Mathf.Sin(_spkT * 2.3f + i), 20f * Mathf.Sin(_spkT * 3.7f + 1.3f * i));
            _notes[i].Scale = Vector3.One * (1.25f * _spk * Mathf.Sqrt(Mathf.Max(Mathf.Sin(Mathf.Pi * f), 0.0001f)));
        }
    }

    // ================= gołąb =================

    // Mieszka na szafie z tyłu sali. Leci łukiem nad ławkami, z dala od linii wzroku gracza na tablicę.
    static readonly Vector3 PigHome = new(2.6f, 2.45f, 4.55f), PigA = new(0.6f, 3.1f, 0.6f), PigB = new(-2.6f, 2.75f, 1.9f);
    static readonly float SitYaw = Mathf.DegToRad(-66f);      // bokiem do gracza, dziobem w stronę sali
    ClassroomProps.PigeonRig _pigeon = null!;
    bool _pigOn;
    float _pig, _pigT, _pigYaw, _pigWalk, _pigShift, _pigLook, _pigTilt;   // droga 0..1, czas na parapecie, kąty

    public void SetPigeon(bool on) => _pigOn = on;

    void TickPigeon(float dt)
    {
        _pig = Mathf.MoveToward(_pig, _pigOn ? 1f : 0f, dt / (_pigOn ? 1.2f : 0.9f));
        if (_pigOn) _pigShift = MeshKit.Damp(_pigShift, G.S.WindowOpen > 0.02f ? -0.33f : 0f, 15f, dt);   // ucieka przed skrzydłem okna
        if (_pig < 1f)
        {
            _pigT = _pigTilt = 0f;
            _pigYaw = SitYaw;
            if (_pigOn) _pigWalk = 0f;
            return;
        }
        _pigT += dt;

        float smoke = Ramp(G.S.Smoke, 0.08f, 0.35f), c = _pigT % 5.2f, walk = 0f, face = SitYaw;
        if (c is > 0.5f and < 1.5f) { walk = c - 0.5f; face = 0f; }
        else if (c is >= 1.5f and < 3f) walk = 1f;
        else if (c is >= 3f and < 4f) { walk = 4f - c; face = -Mathf.Pi; }
        if (smoke > 0.5f) face = SitYaw;                      // stanął i patrzy, skąd ten dym
        _pigWalk = MeshKit.Damp(_pigWalk, -0.15f * walk * (1f - smoke), 12f, dt);
        _pigYaw = Mathf.LerpAngle(_pigYaw, face, 1f - Mathf.Exp(-11f * dt));
        _pigLook = MeshKit.Damp(_pigLook, Mathf.Lerp(100f * (Spark(3, _pigT, 1.7f) - 0.5f), -34f, smoke), 24f, dt);
        _pigTilt = MeshKit.Damp(_pigTilt, Mathf.Lerp(16f * (Spark(5, _pigT, 1.1f) - 0.5f), 40f + 6f * Mathf.Sin(_pigT * 2f), smoke), 13f, dt);
    }

    void PosePigeon()
    {
        var g = _pigeon;
        g.Root.Visible = _pig > 0f;
        if (_pig <= 0f) return;
        bool sits = _pig >= 1f;
        g.Folded.Visible = sits;
        g.Spread.Visible = !sits;
        var perch = new Vector3(Layout.PigeonPos.X, Layout.WindowSillY + 0.005f, Layout.PigeonPos.Z + _pigWalk + _pigShift);

        if (!sits)
        {
            float u = 1f - Mathf.Pow(1f - _pig, 1.7f), v = 1f - u;
            var at = PigHome * (v * v * v) + PigA * (3f * v * v * u) + PigB * (3f * v * u * u) + perch * (u * u * u);
            var d = (PigA - PigHome) * (v * v) + (PigB - PigA) * (2f * v * u) + (perch - PigB) * (u * u);
            if (!_pigOn) d = -d;
            float flap = Mathf.Sin(_time * 54f), brake = Ramp(u, 0.8f, 1f);
            float yaw = Mathf.LerpAngle(Mathf.Atan2(-d.X, -d.Z), SitYaw, _pigOn ? brake : 0f);
            g.Root.Position = at + new Vector3(0f, -0.02f * flap, 0f);
            g.Root.Rotation = new Vector3(Mathf.DegToRad(12f + 30f * brake), yaw, 0f);        // hamuje brzuchem do przodu
            g.WingR.RotationDegrees = new Vector3(0f, 0f, 12f + 48f * flap);
            g.WingL.RotationDegrees = new Vector3(0f, 0f, -12f - 48f * flap);
            float late = Mathf.Sin(_time * 54f - 0.9f);
            g.TipR.RotationDegrees = new Vector3(0f, 0f, 34f * late);
            g.TipL.RotationDegrees = new Vector3(0f, 0f, -34f * late);
            g.LegL.RotationDegrees = g.LegR.RotationDegrees = new Vector3(Mathf.Lerp(-70f, 25f, brake), 0f, 0f);
            g.Body.RotationDegrees = Vector3.Zero;
            g.Head.Position = new Vector3(0f, 0.205f, -0.085f);
            g.Head.RotationDegrees = Vector3.Zero;
            foreach (var lid in g.Lids) lid.Visible = false;
            return;
        }

        float cyc = _pigT % 5.2f, smoky = Ramp(_pigTilt, 18f, 34f);
        bool walks = (cyc is > 0.5f and < 1.5f or > 3f and < 4f) && smoky < 0.5f;
        float gait = walks ? Mathf.Sin(_pigT * 21f) : 0f;
        float peck = cyc > 4.1f && smoky < 0.5f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin((cyc - 4.1f) * 11.4f)), 2f) : 0f;
        float land = 0.035f * Mathf.Exp(-6f * _pigT) * Mathf.Cos(22f * _pigT);                // przysiad po lądowaniu
        float breath = 0.004f * Mathf.Sin(_pigT * 5f);

        g.Root.Position = perch + new Vector3(0f, 0.012f * Mathf.Abs(gait), 0f);
        g.Root.Rotation = new Vector3(0f, _pigYaw, 0f);
        g.Body.Position = new Vector3(0f, 0.128f + breath - land, 0f);
        g.Body.RotationDegrees = new Vector3(-26f * peck + 5f * smoky, 0f, 4f * gait);
        g.LegL.RotationDegrees = new Vector3(32f * gait, 0f, 0f);
        g.LegR.RotationDegrees = new Vector3(-32f * gait, 0f, 0f);
        // głowa: wyrzut w przód na każdy krok, dziobanie, przekrzywianie na dym z wyciągniętą szyją
        float thrust = walks ? 0.03f * Mathf.Sin(_pigT * 42f) : 0f;
        g.Head.Position = new Vector3(0f, 0.205f + breath - land - 0.145f * peck + 0.03f * smoky, -0.085f - thrust - 0.05f * peck - 0.02f * smoky);
        g.Head.RotationDegrees = new Vector3(-58f * peck, _pigLook * (1f - peck), _pigTilt * (1f - peck));
        bool blink = Frac(_pigT * 0.55f) < 0.07f || (smoky > 0.5f && Frac(_pigT * 1.3f) < 0.18f);
        foreach (var lid in g.Lids) lid.Visible = blink;
    }
}
