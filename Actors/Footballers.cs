using System;
using Godot;

namespace OstatniaLawka;

/// Zawodnicy na WF, bramkarz rywali i piłka. Sam obraz: pozycje, prędkości, kopnięcia i wzrok bierze z G.B, nic tam nie zapisuje.
public partial class Footballers : Node3D, IModule
{
    // Do strojenia
    const float WindTime = 0.28f;                     // tyle przed strzałem zaczyna się zamach nogi
    const float FarKeeperZ = -29.3f, FarKeeperSpeed = 2.4f;
    const float ShotGrow = 0.30f;                     // w locie strzału piłka z daleka jest o tyle większa, przy bramce już normalna
    const float MaxSpin = 26f;                        // rad/s, szybciej łaty tylko by migotały
    const float ShadowY = 0.012f;
    const int Men = PitchState.Count, FarKeeper = Men, Unfit = 5, Buddy = 4;

    static readonly Color Rivals = new("d4382a"), Ours = new("2a69c6");

    readonly FootballerModel[] _all = new FootballerModel[Men + 1];   // ostatni to bramkarz rywali
    readonly float[] _lag = new float[Men + 1];                       // każdy reaguje z własnym opóźnieniem
    bool _headless;
    PitchPhase _phase;
    float _phaseT, _frozenT;
    Vector3 _farPos, _farVel;

    MeshInstance3D _ball = null!, _shadow = null!, _halo = null!, _trail = null!;
    StandardMaterial3D _ballMat = null!, _shadowMat = null!, _haloMat = null!;
    Basis _spin = Basis.Identity;
    Vector3 _lead, _roll;                             // wysunięcie piłki przed nogi prowadzącego; prędkość kątowa
    float _shot;                                      // 0..1 wyróżnienie piłki w locie strzału

    // ---------- budowa ----------

    public void Build()
    {
        _headless = DisplayServer.GetName() == "headless";
        var c = Palette.Clothes;
        var h = Palette.Hair;
        var k = Palette.Skin;

        // Te same osoby, które siedzą w sali.
        var red = new KitLook { Shirt = Rivals, Trim = Palette.Paper, Digits = Palette.Paper, Shorts = new Color("24262e"), Socks = Rivals.Darkened(0.12f) };
        Player(0, red with { Style = KitHair.Bun, Skin = k[0], Hair = h[5], Accent = c[2], Boots = c[5], Wide = 0.92f, Tall = 0.96f, Number = "3", LongSleeves = true });
        Player(1, red with { Style = KitHair.Short, Skin = k[2], Hair = h[0], Boots = c[2], Tall = 1.05f, Number = "6" });
        Player(2, red with { Style = KitHair.Slick, Skin = k[0], Hair = h[4], Boots = Palette.Paper, Wide = 0.92f, Tall = 1.02f, Number = "2", Glasses = true, Brow = 0.8f, Pants = true });
        Player(3, red with { Style = KitHair.Short, Skin = k[3], Hair = h[4], Accent = c[2], Boots = c[3], Tall = 1.0f, Number = "9", Band = true });

        var blue = new KitLook { Shirt = Ours, Trim = Palette.Paper, Digits = Palette.Paper, Shorts = new Color("eeeae0"), Socks = new Color("e9e5da") };
        Player(Buddy, blue with { Style = KitHair.Beanie, Skin = k[1], Hair = h[1], Accent = c[2], Boots = c[0], Trim = c[2], Shorts = new Color("3a3f4a"), Socks = c[6], Wide = 1.05f, Beard = true, Brow = 1.55f, Number = "7", Pants = true });
        Player(Unfit, blue with { Style = KitHair.Short, Skin = k[0], Hair = h[2], Boots = c[6], Wide = 1.24f, Tall = 1.03f, Belly = 0.085f, Beard = true, Blush = true, Number = "4" });
        Player(6, blue with { Style = KitHair.Curly, Skin = k[1], Hair = h[1], Boots = c[2], Tall = 1.07f, Wide = 0.95f, Number = "8" });
        Player(7, blue with { Style = KitHair.Pony, Skin = k[0], Hair = h[3], Accent = c[0], Boots = c[7], Tall = 0.97f, Wide = 0.93f, Number = "5", LongSleeves = true });

        var yellow = new Color("d9b22e");
        Player(FarKeeper, new KitLook { Style = KitHair.Hood, Skin = k[1], Hair = h[4], Shirt = yellow, Trim = Palette.Ink, Digits = Palette.Ink, Shorts = new Color("2b2e36"), Accent = Palette.Paper, Boots = c[6], Wide = 0.97f, Tall = 1.0f, Number = "1", Pants = true, LongSleeves = true, Gloves = true });

        BuildBall();
        Visible = false;
    }

    void Player(int i, KitLook look)
    {
        var m = new FootballerModel { Name = i == FarKeeper ? "BramkarzRywali" : $"Zawodnik{i}" };
        AddChild(m);
        m.Build(look);
        _all[i] = m;
        _lag[i] = 0.10f + 0.07f * (i * 5 % Men);
    }

    void BuildBall()
    {
        var tex = Patches();
        _ballMat = MeshKit.NewMat(Colors.White, 0.55f);
        _ballMat.AlbedoTexture = tex;
        _ballMat.EmissionEnabled = true;
        _ballMat.EmissionTexture = tex;
        _ballMat.EmissionEnergyMultiplier = 0f;
        _ball = MeshKit.Add(this, new SphereMesh { Radius = PitchState.BallR, Height = 2f * PitchState.BallR, RadialSegments = 32, Rings = 16 }, _ballMat, Vector3.Zero, null, "Pilka");

        var soft = Glow();
        _shadowMat = Flat(soft, new Color(0.02f, 0.05f, 0.03f, 0.5f));
        _shadow = Quiet(MeshKit.Add(this, new PlaneMesh { Size = Vector2.One }, _shadowMat, Vector3.Zero, null, "CienPilki"));
        _haloMat = Flat(soft, new Color(1f, 0.97f, 0.86f, 0f));
        _haloMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        _haloMat.BillboardKeepScale = true;
        _halo = Quiet(MeshKit.Add(this, new QuadMesh { Size = Vector2.One }, _haloMat, Vector3.Zero, null, "Poswiata"));
        var streak = Flat(null, Colors.White);
        streak.VertexColorUseAsAlbedo = true;
        streak.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _trail = Quiet(MeshKit.Add(this, TrailMesh(), streak, Vector3.Zero, null, "Smuga"));
    }

    static MeshInstance3D Quiet(MeshInstance3D m)
    {
        m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return m;
    }

    static StandardMaterial3D Flat(Texture2D? tex, Color c) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoTexture = tex,
        AlbedoColor = c,
    };

    /// Miękka plama: biała, przezroczysta ku brzegom.
    static ImageTexture Glow()
    {
        const int n = 64;
        var data = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = 1f - Mathf.SmoothStep(0.15f, 1f, Mathf.Sqrt(dx * dx + dy * dy));
                int at = (y * n + x) * 4;
                data[at] = data[at + 1] = data[at + 2] = 255;
                data[at + 3] = (byte)(255f * a);
            }
        return ImageTexture.CreateFromImage(Image.CreateFromData(n, n, false, Image.Format.Rgba8, data));
    }

    /// Klasyczna piłka: 12 ciemnych pięciokątów i 20 jasnych sześciokątów ze szwami, rozwinięta na siatkę kuli.
    static ImageTexture Patches()
    {
        const int w = 512, h = 256;
        const float g = 1.618034f, penta = 2.32744f, hexa = 2.26728f;   // odległości ścian od środka dwudziestościanu ściętego
        var dirs = new Vector3[32];
        int at = 0;
        for (int i = 0; i < 4; i++)
        {
            float a = i % 2 == 0 ? 1f : -1f, b = i < 2 ? 1f : -1f;
            dirs[at++] = new Vector3(0f, a, b * g).Normalized() / penta;
            dirs[at++] = new Vector3(a, b * g, 0f).Normalized() / penta;
            dirs[at++] = new Vector3(b * g, 0f, a).Normalized() / penta;
        }
        for (int i = 0; i < 4; i++)
        {
            float a = i % 2 == 0 ? 1f : -1f, b = i < 2 ? 1f : -1f;
            dirs[at++] = new Vector3(a / g, 0f, b * g).Normalized() / hexa;
            dirs[at++] = new Vector3(0f, b * g, a / g).Normalized() / hexa;
            dirs[at++] = new Vector3(b * g, a / g, 0f).Normalized() / hexa;
            dirs[at++] = new Vector3(a, b, 1f).Normalized() / hexa;
            dirs[at++] = new Vector3(a, b, -1f).Normalized() / hexa;
        }
        Color light = new("f7f4ea"), dark = new("1f2229"), seam = new("8d8b84");
        var data = new byte[w * h * 3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * Mathf.Tau, v = (y + 0.5f) / h * Mathf.Pi;
                var n = new Vector3(Mathf.Sin(u) * Mathf.Sin(v), Mathf.Cos(v), Mathf.Cos(u) * Mathf.Sin(v));
                float best = -1f, next = -1f;
                int who = 0;
                for (int i = 0; i < dirs.Length; i++)
                {
                    float d = n.Dot(dirs[i]);
                    if (d > best) { next = best; best = d; who = i; }
                    else if (d > next) next = d;
                }
                var c = (who < 12 ? dark : light).Lerp(seam, who < 12 ? 0f : 1f - Mathf.SmoothStep(0.002f, 0.008f, best - next));
                int p = (y * w + x) * 3;
                data[p] = (byte)(255f * c.R);
                data[p + 1] = (byte)(255f * c.G);
                data[p + 2] = (byte)(255f * c.B);
            }
        var img = Image.CreateFromData(w, h, false, Image.Format.Rgb8, data);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    /// Smuga za piłką: stożek od promienia 1 w zerze do czubka na +Y, coraz bardziej przezroczysty.
    static ArrayMesh TrailMesh()
    {
        const int n = 14;
        var p = new Vector3[2 * (n + 1)];
        var c = new Color[p.Length];
        var idx = new int[6 * n];
        for (int i = 0; i <= n; i++)
        {
            float a = i * Mathf.Tau / n;
            p[2 * i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            p[2 * i + 1] = new Vector3(0.1f * Mathf.Cos(a), 1f, 0.1f * Mathf.Sin(a));
            c[2 * i] = new Color(1f, 0.98f, 0.90f, 0.42f);
            c[2 * i + 1] = new Color(1f, 0.98f, 0.90f, 0f);
            if (i == n) break;
            int k = 6 * i, q = 2 * i;
            idx[k] = q; idx[k + 1] = q + 1; idx[k + 2] = q + 2;
            idx[k + 3] = q + 1; idx[k + 4] = q + 3; idx[k + 5] = q + 2;
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = p;
        arrays[(int)Mesh.ArrayType.Color] = c;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // ---------- przebieg ----------

    public void ResetForLevel(LevelConfig cfg)
    {
        bool on = cfg.Where == Place.Pitch;
        Visible = on;
        if (!on || _headless) return;
        var b = G.B;
        _phase = b.Phase;
        _phaseT = _frozenT = _shot = 0f;
        _lead = _roll = _farVel = Vector3.Zero;
        _spin = Basis.Identity;
        _farPos = new Vector3(0f, 0f, FarKeeperZ);
        for (int i = 0; i < Men; i++)
        {
            var d = b.Ball - b.Men[i].Pos;
            _all[i].ResetPose(b.Men[i].Pos, Mathf.Atan2(-d.X, -d.Z), 31 + 7 * i);
        }
        _all[FarKeeper].ResetPose(_farPos, Mathf.Pi, 97);
        TickBall(0.001f, false);
    }

    public void Tick(float dt)
    {
        if (_headless) return;                        // boty liczą tylko mechanikę
        var b = G.B;
        bool on = b.On && !Phases.Away(G.S.Phase);
        if (Visible != on) Visible = on;
        if (!on || dt <= 0f) return;

        _phaseT = b.Phase == _phase ? _phaseT + dt : 0f;
        _phase = b.Phase;
        bool frozen = G.S.Phase == GamePhase.Caught;  // trener już biegnie do bramki: wszyscy stają i patrzą
        _frozenT = frozen ? _frozenT + dt : 0f;

        int owner = -1;
        for (int i = 0; i < Men; i++) if (b.Men[i].Ball) owner = i;
        for (int i = 0; i < Men; i++)
        {
            ref readonly var man = ref b.Men[i];
            var m = _all[i];
            m.Pos = man.Pos;
            m.Vel = frozen ? Vector3.Zero : man.Vel;
            m.Dribble = man.Ball && !frozen;
            m.Wind = man.Ball && !frozen && b.Phase == PitchPhase.Attack ? Mathf.Clamp(1f - b.Left / WindTime, 0f, 1f) : 0f;
            m.Kick = frozen ? 0f : man.Kick;
            m.Power = b.Phase == PitchPhase.Shot ? 1f : 0.35f;
            Gaze(m, i, frozen);
            m.Act = frozen ? (i == Buddy ? KitAct.HeadHold : KitAct.None) : React(i, man.Team, man.Vel.Length(), owner);
            m.Animate(dt);
        }
        TickFarKeeper(dt, frozen);
        TickBall(dt, frozen);
    }

    /// Głowa za piłką, a im wyższe G.B.Eyes, tym mocniej prosto w oczy gracza. Od Eyes = 0,8 patrzą już wszyscy.
    void Gaze(FootballerModel m, int i, bool frozen)
    {
        var b = G.B;
        float off = 0.025f * (i * 3 % Men), k = frozen ? 1f : Mathf.SmoothStep(off, off + 0.6f, b.Eyes);
        var eye = m.Pos + new Vector3(0f, 1.6f, 0f);
        var player = new Vector3(G.S.KeeperX, 1.6f, 3.5f);
        var toBall = b.Ball - eye;
        // piłka pod samymi nogami: wzrok kilka metrów przed siebie, a nie w czubki butów
        if (m.Dribble) toBall += m.Vel * 0.7f + new Vector3(0f, 0.35f, 0f);
        var dir = toBall.Normalized().Lerp((player - eye).Normalized(), k);
        m.Spot = eye + (dir.LengthSquared() > 1e-4f ? dir.Normalized() : Vector3.Back) * 6f;
        m.Stare = k;
        m.EyeGrow = 0.30f * Mathf.SmoothStep(6f, 18f, m.Pos.DistanceTo(player));
    }

    KitAct React(int i, int team, float speed, int owner)
    {
        var b = G.B;
        float t = _phaseT - _lag[i];
        bool shooter = i == b.Shooter;
        switch (b.Phase)
        {
            case PitchPhase.Goal when t > 0f:
                if (team == 0) return shooter || i % 2 == 0 ? KitAct.Cheer : KitAct.Fist;
                return t < 1.2f && i != Buddy ? KitAct.HeadHold : KitAct.Blame;
            case PitchPhase.Saved when t > 0f && t < 1.8f:
                if (team == 1) return i % 2 == 0 ? KitAct.Clap : KitAct.Thumb;
                return shooter ? KitAct.HeadHold : t < 1.2f ? KitAct.Slump : KitAct.None;
            case PitchPhase.Miss when t > 0f && t < 1.4f:
                if (shooter) return KitAct.HeadHold;
                return i == 6 ? KitAct.Clap : KitAct.None;
            case PitchPhase.Attack when team == 0 && owner >= 0 && owner < 4 && i == (owner + 1) % 4 && t > 0.3f && t < 1.7f:
                return KitAct.Call;                   // "podaj!"
            case PitchPhase.Far when i == Unfit && speed < 1.5f:
                return KitAct.Hips;                   // sapie z rękami na biodrach
            default:
                return KitAct.None;
        }
    }

    /// Bramkarz rywali chodzi po swojej linii za piłką. Gdy gra jest daleko od niego, nudzi się.
    void TickFarKeeper(float dt, bool frozen)
    {
        var b = G.B;
        float near = 1f - Mathf.SmoothStep(-24f, -17f, b.Ball.Z);
        var to = new Vector3(Mathf.Clamp(b.Ball.X * Mathf.Lerp(0.08f, 0.3f, near), -1.7f, 1.7f), 0f, FarKeeperZ + 0.35f * near) - _farPos;
        var vel = frozen ? Vector3.Zero : (to * 2f).LimitLength(FarKeeperSpeed);
        _farVel = MeshKit.Damp(_farVel, vel, 6f, dt);
        _farPos += _farVel * dt;
        var m = _all[FarKeeper];
        m.Pos = _farPos;
        m.Vel = _farVel;
        m.Guard = frozen ? 0f : near;
        Gaze(m, FarKeeper, frozen);
        bool goal = b.Phase == PitchPhase.Goal && _phaseT > _lag[FarKeeper] && !frozen;
        m.Act = goal ? KitAct.Cheer : near < 0.05f && b.Phase == PitchPhase.Far ? KitAct.Hips : KitAct.None;
        m.Animate(dt);
    }

    // ---------- piłka ----------

    void TickBall(float dt, bool frozen)
    {
        var b = G.B;
        // Logika trzyma piłkę tuż przy ciele biegnącego. Obraz wysuwa ją przed stopy i popycha w rytm kroków.
        var want = Vector3.Zero;
        for (int i = 0; i < Men; i++)
        {
            ref readonly var man = ref b.Men[i];
            if (!man.Ball) continue;
            float v = man.Vel.Length();
            if (v > 0.2f) want = man.Vel * 0.072f + man.Vel / v * (Mathf.Min(1f, 0.3f * v) * (0.09f - 0.07f * Mathf.Cos(Mathf.Tau * (_all[i].Phase - 0.15f))));
        }
        _lead = b.Phase == PitchPhase.Saved ? Vector3.Zero : MeshKit.Damp(_lead, want, 11f, dt);

        var at = b.Ball + _lead;
        bool held = b.Phase == PitchPhase.Saved && b.Time < 0.9f;
        if (frozen && !held) at.Y = Mathf.Max(PitchState.BallR, at.Y - 4.9f * _frozenT * _frozenT);   // gra stanęła, piłka nie wisi w powietrzu
        var vel = frozen ? Vector3.Zero : b.BallVel;

        // Toczenie: oś w poprzek ruchu. W powietrzu kręci się dalej, tylko wolniej.
        var flat = vel with { Y = 0f };
        if (held) _roll = Vector3.Zero;
        else if (at.Y < PitchState.BallR + 0.03f) _roll = MeshKit.Damp(_roll, (Vector3.Up.Cross(flat) / PitchState.BallR).LimitLength(MaxSpin), 18f, dt);
        else _roll = MeshKit.Damp(_roll, (Vector3.Up.Cross(flat) / PitchState.BallR).LimitLength(0.45f * MaxSpin), 3f, dt);
        float turn = _roll.Length();
        if (turn > 0.05f) _spin = (new Basis(_roll / turn, turn * dt) * _spin).Orthonormalized();

        bool shot = b.Phase == PitchPhase.Shot && !frozen;
        _shot = shot ? Mathf.Min(1f, _shot + 9f * dt) : MeshKit.Damp(_shot, 0f, 14f, dt);
        float size = 1f + ShotGrow * _shot * Mathf.Clamp((PitchState.KeeperZ - 1f - at.Z) / 9f, 0f, 1f);
        _ball.Transform = new Transform3D(_spin * Basis.FromScale(Vector3.One * size), at);
        _ballMat.EmissionEnergyMultiplier = 0.45f * _shot;

        // Cień wprost pod piłką: im wyżej, tym większy i bledszy.
        float up = Mathf.Max(0f, at.Y - PitchState.BallR), wide = 0.30f + 0.22f * up;
        _shadow.Transform = new Transform3D(Basis.FromScale(new Vector3(wide, 1f, wide)), new Vector3(at.X, ShadowY, at.Z));
        _shadowMat.AlbedoColor = new Color(0.02f, 0.05f, 0.03f, 0.62f / (1f + 0.75f * up));

        bool glow = _shot > 0.03f;
        if (_halo.Visible != glow) _halo.Visible = _trail.Visible = glow;
        if (!glow) return;
        float r = PitchState.BallR * size, speed = vel.Length();
        _halo.Transform = new Transform3D(Basis.FromScale(Vector3.One * (6.4f * r)), at);
        _haloMat.AlbedoColor = new Color(1f, 0.97f, 0.86f, 0.40f * _shot);
        float len = Mathf.Min(1.5f, 0.075f * speed) * _shot;
        if (len < 0.02f) { _trail.Visible = false; return; }
        if (!_trail.Visible) _trail.Visible = true;
        var y = -vel / speed;
        var x = y.Cross(Mathf.Abs(y.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        _trail.Transform = new Transform3D(new Basis(x * (0.85f * r), y * len, x.Cross(y) * (0.85f * r)), at);
    }
}
