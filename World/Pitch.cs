using Godot;

namespace OstatniaLawka;

/// Orlik na WF: murawa, bramki, siatka, płot, niebo i światło. Widać go tylko, gdy G.B.On.
/// Boisko stoi w tym samym miejscu co sala, więc poza WF cały węzeł jest ukryty razem ze swoim słońcem.
public partial class Pitch : Node3D, IModule
{
    /// Lekki wiatr (m/s): w bok od trenera i trochę w głąb boiska, żeby chmura rzedła na oczach gracza. Niesie dym, faluje siatkami i chorągiewkami.
    public static readonly Vector3 Wind = new(-0.36f, 0.08f, -0.40f);
    /// Kierunek DO słońca: zza lewego ramienia bramkarza, żeby zawodnicy i trener byli oświetleni od przodu.
    public static readonly Vector3 ToSun = new Vector3(-0.62f, 0.44f, 0.65f).Normalized();

    /// Środowisko na kamerę gracza (Camera3D.Environment). null poza WF: wtedy działa środowisko sali.
    public Godot.Environment? Env => _on ? _env : null;

    Godot.Environment? _env;
    bool _on, _headless;
    float _time;

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    public void Build()
    {
        Visible = false;
        _headless = DisplayServer.GetName() == "headless";
        if (_headless) return;                                 // boty liczą tylko mechanikę
        BuildLight();
        PitchProps.Ground(this);
        var b = new ClassroomProps.Batch();
        PitchProps.GoalFrame(b, PitchState.LineZ, 0f);
        PitchProps.GoalFrame(b, PitchState.FarZ, 180f);
        PitchProps.Fence(b, this);
        PitchProps.SnowBanks(b);
        foreach (float z in new[] { -1f, -13f, -27f })
        {
            PitchProps.Mast(b, -1f, z);
            PitchProps.Mast(b, 1f, z);
        }
        PitchProps.Dugout(b, V(9.5f, 0f, -8.4f));
        PitchProps.BagBench(b, V(-9.7f, 0f, -8.5f));
        PitchProps.Banner(b, this, "SKLEPIK U PANI KRYSI", V(-6.6f, 0.75f, PitchProps.FenceFar + 0.12f), 0f, 6.4f, 0.95f, new Color("e9b44c"), new Color("4a2a14"));
        PitchProps.Banner(b, this, "ZAKAZ PALENIA. PARY TEŻ.", V(6.8f, 0.75f, PitchProps.FenceFar + 0.12f), 0f, 6.8f, 0.95f, new Color("f4f1e8"), new Color("b93a2c"));
        PitchProps.Banner(b, this, "SZANUJ ZIELEŃ (SZTUCZNĄ)", V(-PitchProps.FenceX + 0.12f, 1.35f, -17.5f), 90f, 7.2f, 0.9f, new Color("5b8f55"), new Color("f6f3e6"));
        PitchProps.Crow(b, V(-1.1f, PitchState.GoalH + 0.1f, PitchState.FarZ), 200f);
        PitchProps.Crow(b, V(-0.5f, PitchState.GoalH + 0.1f, PitchState.FarZ), 155f);
        BuildBoard(b);
        BuildFlags();
        // Piłka, która została w siatce płotu z zeszłego roku.
        b.At(Vector3.Zero);
        b.Ball(0.22f, new Color("e8e4d6"), V(PitchProps.FenceX - 0.05f, 3.2f, -16.4f));
        PitchProps.Estate(b, this);
        b.Flush(this);
        BuildNets();
        Bus.Pitch += OnPitch;
        Bus.PhaseChanged += OnPhase;
    }

    public override void _ExitTree()
    {
        Bus.Pitch -= OnPitch;
        Bus.PhaseChanged -= OnPhase;
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        _on = cfg.Where == Place.Pitch;
        _time = 0f;
        _push = _pushV = _farPush = _farPushV = 0f;
        _blink = _sayT = 0f;
        _ours = _theirs = -1;
        Appear(G.S.Phase);
        if (_headless || !_on) return;
        Say(Motto, 0f);
        Tick(0f);
    }

    /// Sklepik i sceny końcowe mają własne światło, więc boisko znika na ten czas.
    void Appear(GamePhase p) => Visible = _on && !_headless && !Phases.Away(p);

    void OnPhase(GamePhase from, GamePhase to) => Appear(to);

    public void Tick(float dt)
    {
        if (_headless || !Visible) return;
        _time += dt;
        TickNets(dt);
        TickFlags();
        TickBoard(dt);
    }

    // ================= światło i niebo =================

    void BuildLight()
    {
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = PitchProps.SkyMaterial(ToSun) },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("cfdcf0"),
            AmbientLightEnergy = 0.55f,
            // jak w sali
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = 2.2f,
            TonemapExposure = 1.05f,
            SsaoEnabled = true,
            SsaoRadius = 0.9f,
            SsaoIntensity = 1.6f,
            GlowEnabled = true,
            GlowIntensity = 0.45f,
            GlowBloom = 0.02f,
            GlowHdrThreshold = 1.6f,                           // śnieg w słońcu nie ma świecić jak żarówka
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            // zamiast mgły objętościowej lekka mgiełka, która odsuwa bloki
            FogEnabled = true,
            FogLightColor = new Color("cfe0ee"),
            FogDensity = 0.0032f,
            FogSkyAffect = 0f,
        };

        AddChild(new DirectionalLight3D
        {
            Name = "SlonceBoiska",
            Basis = Godot.Basis.LookingAt(-ToSun, Vector3.Up),
            LightColor = new Color("fff0d6"),
            LightEnergy = 2.3f,
            LightAngularDistance = 0f,
            ShadowEnabled = true,
            // Dwa podziały: 10 m ostrych cieni przy bramce i reszta do 38 m, czyli za najdalszego zawodnika.
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowSplit1 = 0.27f,
            DirectionalShadowMaxDistance = 38f,
            DirectionalShadowFadeStart = 0.9f,
            ShadowNormalBias = 1.6f,
            ShadowBlur = 1.1f,
        });
    }

    // ================= siatki bramek =================

    const float NetSpring = 13f, NetDamp = 0.16f, NetKick = 6.4f;
    ShaderMaterial _net = null!, _farNet = null!;
    float _push, _pushV, _farPush, _farPushV;                  // wychylenie siatki i jego prędkość, osobno dla każdej bramki
    static readonly StringName PPhase = "phase", PPush = "push", PHit = "hit";

    void BuildNets()
    {
        var mesh = PitchProps.GoalNet();
        _net = PitchProps.NetMaterial(new Color("f4f6f6"), 0.12f, 0.007f, false, 0.03f, -5);
        _farNet = PitchProps.NetMaterial(new Color("f4f6f6"), 0.12f, 0.007f, false, 0.03f, -8);
        var mine = MeshKit.Add(this, mesh, _net, V(0f, 0f, PitchState.LineZ), null, "SiatkaNasza");
        var far = MeshKit.Add(this, mesh, _farNet, V(0f, 0f, PitchState.FarZ), V(0f, 180f, 0f), "SiatkaDruga");
        mine.CastShadow = far.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        mine.ExtraCullMargin = far.ExtraCullMargin = 0.8f;
    }

    /// Po golu siatka wybrzusza się tam, dokąd doleciała piłka, i jeszcze chwilę się buja.
    void TickNets(float dt)
    {
        Swing(ref _push, ref _pushV, dt);
        Swing(ref _farPush, ref _farPushV, dt);
        _net.SetShaderParameter(PPush, _push);
        _net.SetShaderParameter(PPhase, _time);
        _farNet.SetShaderParameter(PPush, _farPush);
        _farNet.SetShaderParameter(PPhase, _time + 7f);
    }

    static void Swing(ref float push, ref float v, float dt)
    {
        v += (-NetSpring * NetSpring * push - 2f * NetDamp * NetSpring * v) * dt;
        push += v * dt;
    }

    /// far: siatka rywali. Stoi obrócona o 180 stopni, więc piłka leci w niej w lokalne +Z tak samo jak u nas, a lokalne x ma przeciwny znak.
    void HitNet(bool far)
    {
        var b = G.B;
        float into = far ? -b.BallVel.Z : b.BallVel.Z;
        float k = into > 1f ? 1.1f / into : 0f;                // od linii do tylnej siatki
        var at = b.Target + b.BallVel * k;
        var hit = V(Mathf.Clamp(far ? -at.X : at.X, -2.3f, 2.3f), Mathf.Clamp(at.Y, 0.25f, 1.9f), 1.1f);
        (far ? _farNet : _net).SetShaderParameter(PHit, hit);
        if (far) _farPushV = NetKick; else _pushV = NetKick;
    }

    // ================= chorągiewki =================

    readonly Node3D[] _flags = new Node3D[4];

    void BuildFlags()
    {
        for (int i = 0; i < _flags.Length; i++)
        {
            var root = MeshKit.Pivot(this, V(i % 2 == 0 ? -PitchProps.SideX : PitchProps.SideX, 0f, i < 2 ? PitchState.LineZ : PitchState.FarZ), "Rozny");
            MeshKit.Cyl(root, 0.016f, 0.016f, 1.4f, new Color("f2f0e8"), V(0f, 0.7f, 0f), null, 8);
            _flags[i] = MeshKit.Pivot(root, V(0f, 1.24f, 0f));
            MeshKit.Box(_flags[i], V(0.38f, 0.26f, 0.012f), i % 2 == 0 ? new Color("e2602f") : new Color("efbe3c"), V(0.2f, 0f, 0f));
        }
    }

    void TickFlags()
    {
        float lee = Mathf.RadToDeg(Mathf.Atan2(-Wind.Z, Wind.X)); // tam wskazuje materiał (+X układu chorągiewki)
        for (int i = 0; i < _flags.Length; i++)
        {
            float t = _time + 1.7f * i;
            _flags[i].RotationDegrees = V(9f * Mathf.Sin(5.3f * t), lee + 13f * Mathf.Sin(2.3f * t) + 6f * Mathf.Sin(7.1f * t), -10f + 5f * Mathf.Sin(3.1f * t));
        }
    }

    // ================= tablica wyników =================

    // Zwykły wynik MY : ONI. Napisy na dolnym pasku mają najwyżej 17 znaków: najszerszy zajmuje 3,15 m z 3,8 m tablicy.
    const string Motto = "MECZ O ZALICZENIE";
    static readonly string[] Won = { "GOL! NASZ!", "NIE WIERZYMY", "SPRAWDŹCIE VAR", "CUD NA ORLIKU" };
    static readonly string[] Lost = { "GOL! NIE NASZ", "ZNOWU ONI", "BRAMKARZ, HALO?", "NIE LICZYMY" };
    const float DigitH = 0.74f, DigitW = 0.46f, SegT = 0.10f, DigitY = 0.02f, FaceZ = 0.085f;
    const float NearX = 0.75f, OuterX = 1.35f;                 // cyfra przy dwukropku i druga, zapalana dopiero od 10
    // Bity segmentów: góra, prawa góra, prawy dół, dół, lewy dół, lewa góra, środek.
    static readonly int[] Glyphs = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f };

    MultiMesh _lit = null!;
    Label3D _line = null!;
    int _ours = -1, _theirs = -1, _segs;
    bool _off, _ourBlink;                                      // mruga nasza cyfra (true) albo rywali
    float _blink, _sayT;

    void BuildBoard(ClassroomProps.Batch b)
    {
        const float w = 3.9f, h = 2f, yaw = -30f, legs = 2.35f;
        var at = V(9.2f, legs + 0.5f * h, -15.8f);
        var frame = new Color("27433a");
        b.At(at, yaw);
        b.Box(V(w, h, 0.16f), new Color("1b2220"), Vector3.Zero);
        b.Box(V(w + 0.14f, 0.09f, 0.22f), frame, V(0f, 0.5f * h, 0f));
        b.Box(V(w + 0.14f, 0.09f, 0.22f), frame, V(0f, -0.5f * h, 0f));
        b.Box(V(0.09f, h, 0.22f), frame, V(-0.5f * w - 0.02f, 0f, 0f));
        b.Box(V(0.09f, h, 0.22f), frame, V(0.5f * w + 0.02f, 0f, 0f));
        b.Box(V(w + 0.2f, 0.12f, 0.34f), PitchProps.Snow, V(0f, 0.5f * h + 0.09f, 0f));
        for (int i = -1; i <= 1; i += 2) b.Tube(V(i * 1.5f, -legs - 0.5f * h, -0.05f), V(i * 1.5f, -0.5f * h, -0.05f), 0.06f, PitchProps.Steel);
        PitchProps.Crow(b, at + V(0.9f, 0.5f * h + 0.14f, 0.5f), 60f);

        var root = MeshKit.Pivot(this, at, "Tablica");
        root.RotationDegrees = V(0f, yaw, 0f);
        var cream = new Color("f3efe2");
        const float side = 0.5f * (NearX + OuterX);
        ClassroomProps.Text(root, "MY", 0.42f, cream, V(-side, 0.70f, FaceZ), Vector3.Zero);
        ClassroomProps.Text(root, "ONI", 0.42f, cream, V(side, 0.70f, FaceZ), Vector3.Zero);
        _line = ClassroomProps.Text(root, Motto, 0.33f, new Color("ffd27a"), V(0f, -0.70f, FaceZ), Vector3.Zero);

        // Zgaszone segmenty stoją zawsze, zapalone przepisuje WriteScore.
        var ghost = Segments(root, MeshKit.Mat(new Color("35211d"), 0.7f), 0f);
        _segs = 0;
        Score(ghost, 88, -1f);
        Score(ghost, 88, 1f);
        ghost.VisibleInstanceCount = _segs;
        _lit = Segments(root, MeshKit.NewMat(new Color("ff5a34"), 0.6f, 0f, 1.3f), 0.006f);
    }

    static MultiMesh Segments(Node3D root, Material m, float z)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new BoxMesh { Size = Vector3.One } };
        mm.InstanceCount = 30;                                 // 4 cyfry po 7 i dwukropek
        mm.VisibleInstanceCount = 0;
        root.AddChild(new MultiMeshInstance3D
        {
            Multimesh = mm,
            MaterialOverride = m,
            Position = V(0f, DigitY, FaceZ + z),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(V(-1.95f, -0.5f, -0.05f), V(3.9f, 1f, 0.1f)),
        });
        return mm;
    }

    void Seg(MultiMesh mm, float x, float y, float w, float h) => mm.SetInstanceTransform(_segs++, ClassroomProps.Xf(V(x, y, 0f), V(w, h, 0.02f)));

    void Digit(MultiMesh mm, float x, int digit)
    {
        const float dx = 0.5f * (DigitW - SegT), dy = 0.5f * (DigitH - SegT), wide = DigitW - SegT - 0.02f, tall = dy - 0.02f - 0.5f * SegT;
        int bits = Glyphs[digit];
        if ((bits & 1) != 0) Seg(mm, x, dy, wide, SegT);
        if ((bits & 2) != 0) Seg(mm, x + dx, 0.5f * dy, SegT, tall);
        if ((bits & 4) != 0) Seg(mm, x + dx, -0.5f * dy, SegT, tall);
        if ((bits & 8) != 0) Seg(mm, x, -dy, wide, SegT);
        if ((bits & 16) != 0) Seg(mm, x - dx, -0.5f * dy, SegT, tall);
        if ((bits & 32) != 0) Seg(mm, x - dx, 0.5f * dy, SegT, tall);
        if ((bits & 64) != 0) Seg(mm, x, 0f, wide, SegT);
    }

    /// Liczba po jednej stronie dwukropka: side -1 z lewej, 1 z prawej. Jedna cyfra stoi zawsze tuż przy dwukropku, żeby wynik był symetryczny.
    void Score(MultiMesh mm, int n, float side)
    {
        if (n < 10) { Digit(mm, side * NearX, n); return; }
        Digit(mm, side < 0f ? -OuterX : NearX, n / 10);
        Digit(mm, side < 0f ? -NearX : OuterX, n % 10);
    }

    void WriteScore()
    {
        _segs = 0;
        if (!_off || !_ourBlink) Score(_lit, _ours, -1f);
        if (!_off || _ourBlink) Score(_lit, _theirs, 1f);
        Seg(_lit, 0f, 0.15f, 0.1f, 0.1f);
        Seg(_lit, 0f, -0.15f, 0.1f, 0.1f);
        _lit.VisibleInstanceCount = _segs;
    }

    void Say(string text, float time)
    {
        _sayT = time;
        if (_line.Text != text) _line.Text = text;
    }

    void TickBoard(float dt)
    {
        if (_sayT > 0f && (_sayT -= dt) <= 0f) Say(Motto, 0f);
        _blink = Mathf.Max(0f, _blink - dt);
        bool off = _blink * 3f % 1f > 0.5f;

        int ours = Mathf.Min(G.B.Scored, 99), theirs = Mathf.Min(G.B.Conceded, 99);
        if (ours == _ours && theirs == _theirs && off == _off) return;
        _ours = ours;
        _theirs = theirs;
        _off = off;
        WriteScore();
    }

    void Blink(bool ours)
    {
        _blink = 2.4f;
        _ourBlink = ours;
        _ours = _theirs = -1;                                  // napisz od nowa, gdyby poprzednia cyfra była właśnie zgaszona
    }

    void OnPitch(PitchPhase p)
    {
        if (!_on) return;
        switch (p)
        {
            case PitchPhase.Goal:
                HitNet(false);
                Blink(false);
                Say(Lost[Mathf.Max(0, G.B.Conceded - 1) % Lost.Length], 3f);
                break;
            case PitchPhase.OurGoal:
                HitNet(true);
                if (G.S.Phase != GamePhase.Playing) break;     // gol po dzwonku nie liczy się do wyniku
                Blink(true);
                Say(Won[Mathf.Max(0, G.B.Scored - 1) % Won.Length], 3.6f);
                break;
            case PitchPhase.Saved: Say("OBRONA!", 2f); break;
            case PitchPhase.Miss: Say("OBOK!", 1.8f); break;
        }
    }
}
