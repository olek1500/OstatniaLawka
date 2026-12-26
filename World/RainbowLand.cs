using System;
using System.Collections.Generic;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Co widać po buchu ze złego vape'a. Road: lot nad tęczową drogą. Choir: pięciu kapusiów na muchomorach. Rider: Gufer przelatuje na butelce.
/// Toad: ropucha z Grompa, tylko większa. Sun: nad pagórkami wschodzi zły vape.
public enum TripAct { Road, Choir, Rider, Toad, Sun }

/// Kraina, w której wszystko jest tęczowe. Kolory płyną powoli i miękko, nic nie mruga.
public partial class RainbowLand : NightSet
{
    const int Choir = 5, Gufer = 5;
    const float RoadHalf = 2.1f;
    static readonly Vector3 ToadAt = Land(-25f, -47f, -0.6f), SunAt = V(33f, 14f, -108f);
    static readonly Transform3D Ride = new(Rot(Vector3.Right, -90f), Vector3.Zero);

    TripAct _act;
    readonly List<ShaderMaterial> _flow = new();
    readonly List<(Node3D node, Vector3 at, float off)> _float = new();
    Node3D _toad = null!, _bottle = null!, _sunRig = null!;
    NightProps.EvilVape _sun = null!;
    YardProps.Puffs _smoke = null!;
    readonly Node3D[] _stool = new Node3D[Choir];
    readonly Random _dice = new(6);
    float _emit;

    protected override Vector3 Home => Layout.RainbowOrigin;
    static Vector3 World(Vector3 v) => Layout.RainbowOrigin + v;

    // ================= teren =================

    static float RoadX(float z) => 2.6f * Mathf.Sin(z * 0.075f);
    static float RoadY(float z) => 0.9f * Mathf.Sin(z * 0.11f + 0.6f);

    static float Ground(float x, float z)
    {
        float off = Mathf.Abs(x - RoadX(z)), k = Ease((off - RoadHalf - 0.4f) / 13f);
        float hill = 2.6f + 2.4f * Mathf.Sin(x * 0.17f + 0.5f * Mathf.Sin(z * 0.06f)) * Mathf.Cos(z * 0.13f + 0.8f) + 1.4f * Mathf.Sin(x * 0.07f - z * 0.05f);
        return RoadY(z) + k * hill + 9f * Ease((off - 34f) / 40f);
    }

    static Vector3 Land(float x, float z, float up = 0f) => V(x, Ground(x, z) + up, z);
    static Vector3 OnRoad(float z, float up, float side = 0f) => V(RoadX(z) + side, RoadY(z) + up, z);

    // ================= kadry =================

    public static Vector3[] Flight
    {
        get
        {
            var way = new Vector3[8];
            for (int i = 0; i < way.Length; i++) way[i] = World(OnRoad(6f - 6.5f * i, 1.9f));
            return way;
        }
    }

    public static (Vector3 at, Vector3 look, float fov) Frame(TripAct act) => act switch
    {
        TripAct.Road => (World(OnRoad(12f, 2.2f)), World(OnRoad(-38f, 2.4f)), 74f),
        TripAct.Choir => (World(OnRoad(-57.2f, 1.45f, 0.4f)), World(OnRoad(-62f, 1.72f)), 58f),
        TripAct.Rider => (World(V(5f, 4.4f, -20f)), World(V(5.5f, 6.0f, -30f)), 60f),
        TripAct.Toad => (World(Land(-13.5f, -34f, 1.6f)), World(ToadAt + V(0f, 5.6f, 0f)), 62f),
        _ => (World(Land(14f, -72f, 1.8f)), World(SunAt + V(0f, 1.5f, 0f)), 58f),
    };

    public void Do(TripAct act)
    {
        if (!On) return;
        _act = act;
        T = 0f;
        if (!Built) return;
        for (int i = 0; i < Cast.Length; i++) Cast[i].M.Visible = i == Gufer ? act == TripAct.Rider : act == TripAct.Choir;
        _bottle.Visible = act == TripAct.Rider;
        _sunRig.Visible = act == TripAct.Sun;
        Snap();
    }

    /// Dym, który został z pokoju: rzednie, gdy kraina się odsłania.
    public void Haze(Vector3 eye, Vector3 ahead)
    {
        if (!Built) return;
        for (int i = 0; i < 46; i++)
            _smoke.Emit(eye - Layout.RainbowOrigin + ahead * R(1.0f, 3.2f) + V(R(-1.6f, 1.6f), R(-1.0f, 1.0f), 0f), V(R(-0.8f, 0.8f), R(-0.1f, 0.7f), 0f) + ahead * 2.5f, R(0.8f, 1.6f), R(1.8f, 2.8f), R(1.0f, 2.2f), Hue(R(0f, 1f), 0.55f), 0.8f);
    }

    // ================= gra =================

    float R(float lo, float hi) => lo + (float)_dice.NextDouble() * (hi - lo);
    static Color Hue(float h, float s = 0.62f, float v = 1f) => Color.FromHsv(Mathf.PosMod(h, 1f), s, v);

    protected override void Clear()
    {
        _smoke.Clear();
        _emit = 0f;
    }

    protected override void Pose(float dt)
    {
        foreach (var m in _flow) m.SetShaderParameter("clock", Clock);
        foreach (var (node, at, off) in _float)
        {
            node.Position = at + V(0.25f * Mathf.Sin(Clock * 0.7f + off), 0.45f * Mathf.Sin(Clock * 0.9f + off * 2f), 0f);
            node.Rotation = V(0.5f * Mathf.Sin(Clock * 0.6f + off), Clock * 0.5f + off, 0.4f * Mathf.Sin(Clock * 0.5f + off));
        }
        switch (_act)
        {
            case TripAct.Choir: for (int i = 0; i < Choir; i++) Sing(i, Cast[i]); break;
            case TripAct.Rider: Fly(Cast[Gufer], dt); break;
            case TripAct.Toad:
            {
                // oddycha i podskakuje przy „kum”
                float puff = 0.02f * Mathf.Sin(Clock * 2.4f), kum = Ease((T - 1.0f) / 0.12f) * (1f - Ease((T - 1.15f) / 0.4f));
                _toad.Scale = V(6.2f * (1f + puff + 0.08f * kum), 6.2f * (1f - puff + 0.05f * kum), 6.2f * (1f + puff + 0.08f * kum));
                break;
            }
            case TripAct.Sun:
            {
                float up = Ease(T / 2.6f);
                _sunRig.Position = SunAt + V(0f, Mathf.Lerp(-24f, 0f, up) + 0.5f * Mathf.Sin(Clock * 1.1f), 0f);
                _sunRig.Rotation = V(0f, Mathf.Atan2(14f - SunAt.X, -72f - SunAt.Z), 0.10f * Mathf.Sin(Clock * 0.8f));
                _sun.Awake = Ease((T - 1.7f) / 0.6f) * (1f + 0.35f * Mathf.Sin(Clock * 3f));
                break;
            }
        }
        _smoke.Tick(dt);
    }

    /// Kapusie śpiewają równo, każdy w swoim kolorze, i kiwają palcem.
    void Sing(int i, Actor a)
    {
        var m = a.M;
        float b = T * Mathf.Pi * 1.5f, hop = Mathf.Abs(Mathf.Sin(b)), sw = Mathf.Sin(b * 0.5f);
        var at = Spot(i);
        _stool[i].Scale = V(1f + 0.10f * (1f - hop), 1f - 0.12f * (1f - hop), 1f + 0.10f * (1f - hop));
        NightProps.Stand(m);
        m.Omega = 15f;
        m.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi + 0.10f * (i - 2)) * Rot(Vector3.Back, 7f * sw), at + V(0f, StoolH(i) - 0.13f + 0.09f * hop * hop, 0f));
        m.Put(Ch.Side, 8f * sw);
        m.Put(Ch.LookRoll, 14f * sw);
        m.Put(Ch.LookPitch, 4f);
        m.HandL(V(-0.25f, 1.28f + 0.10f * hop, -0.30f), V(72f + 14f * sw, 0f, 0f), 1f);
        m.Put(Ch.LIndex, 1f);
        m.HandR(V(0.24f, 1.02f, -0.28f), V(10f, 0f, -70f), 0.4f);
        bool sings = Cast[0].Speaks;
        m.Face(0.9f, sings ? 0.25f + 0.65f * Mathf.Abs(Mathf.Sin(T * 7.4f)) : 0.1f, 0.8f, -0.25f, 1.1f);
        m.Put(Ch.Cross, 0.5f + 0.5f * Mathf.Sin(T * 1.3f + i));
    }

    static Vector3 Spot(int i) => OnRoad(-62f - 0.55f * Mathf.Abs(i - 2), 0f, 1.12f * (i - 2));
    static float StoolH(int i) => 0.62f + 0.16f * ((i * 3) % 4);

    /// Gufer siedzi okrakiem na butelce wielkości skutera i macha pachołkiem.
    void Fly(Actor a, float dt)
    {
        float k = T / 4.6f;
        var from = V(-6f, 5.4f, -29.5f);
        var at = from.Lerp(V(18f, 7.2f, -24.5f), k) + V(0f, 0.6f * Mathf.Sin(T * 2.2f), 0f);
        var dir = V(24f, 1.8f + 6f * Mathf.Cos(T * 2.2f), 5f).Normalized();
        var turn = Basis.LookingAt(dir, Vector3.Up) * Rot(Vector3.Back, 9f * Mathf.Sin(T * 1.8f));
        _bottle.Transform = new Transform3D(turn * Ride.Basis * Basis.FromScale(Vector3.One * 9f), at - turn * V(0f, 0f, -1.25f));
        var m = a.M;
        m.Neutral();
        m.Pen = m.Props = false;
        m.Omega = 9f;
        m.Transform = new Transform3D(turn, at + turn * V(0f, -0.16f, 0.35f));
        m.Put(Ch.Lean, 12f);
        m.Put(Ch.LookYaw, 62f);
        m.Put(Ch.LookPitch, 8f);
        m.HandL(V(-0.10f, 0.72f, -0.46f), V(-10f, 0f, 0f), 0.6f);
        m.HandR(V(0.36f, 1.42f + 0.10f * Mathf.Sin(T * 6f), -0.10f), V(70f, 0f, 25f * Mathf.Sin(T * 6f)), 0.05f);
        m.Face(1f, a.Speaks ? NightProps.Lips(Clock) : 0.5f, 0.7f, -0.2f, 0.75f);
        // smuga tęczy zza dna butelki
        for (_emit += dt * 60f; _emit >= 1f; _emit -= 1f)
        {
            int band = _dice.Next(6);
            _smoke.Emit(at - dir * 1.5f + turn * V(0f, (band - 2.5f) * 0.15f, 0f), -dir * 1.2f, 0.40f, 0.55f, 2.6f, Hue(band / 6f, 0.75f), 0.95f);
        }
    }

    // ================= budowa =================

    const string Bands = @"
uniform float clock = 0.0;
vec3 hue(float h, float s, float v) {
	vec3 p = abs(fract(vec3(h) + vec3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
	return v * mix(vec3(1.0), clamp(p - 1.0, 0.0, 1.0), s);
}
";

    /// Tęcza płynie po powierzchni według położenia w świecie. dir: gradient barwy na metr, along: 1 pasy z UV.x (droga i łuki).
    const string Surface = "shader_type spatial;\nrender_mode cull_disabled;\n" + Bands + @"
uniform vec3 dir = vec3(0.02, 0.10, 0.02);
uniform float along = 0.0;
uniform float sat = 0.62;
uniform float glow = 0.22;
uniform float speed = 0.05;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float wave = 0.05 * sin(world.x * 0.35 + clock * 0.6) + 0.05 * sin(world.z * 0.28 - clock * 0.5);
	float h = mix(dot(world, dir) + wave, UV.x * 0.86 + 0.02 * sin(UV.y * 0.8 + clock), along) - clock * speed;
	float edge = mix(0.5 + 0.5 * sin(dot(world, dir) * 44.0 + wave * 30.0), smoothstep(0.0, 0.10, abs(fract(UV.x * 7.0) - 0.5)), along);
	vec3 c = hue(h, sat, 1.0) * mix(0.86, 1.0, edge);
	ALBEDO = c * c;
	EMISSION = c * c * glow;
	ROUGHNESS = 0.45;
	SPECULAR = 0.35;
}
";

    /// Opalizująca powłoka na postacie i ropuchę: spod niej widać, kto to jest.
    const string Film = "shader_type spatial;\nrender_mode unshaded, blend_mix, depth_draw_never;\n" + Bands + @"
uniform float amount = 0.34;
uniform float shift = 0.0;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0);
	ALBEDO = hue(shift + world.y * 0.45 + world.x * 0.12 - clock * 0.16, 0.78, 1.0);
	ALPHA = amount * (0.55 + 0.9 * rim);
}
";

    const string SkyCode = "shader_type sky;\n" + Bands + @"
void sky() {
	vec3 d = EYEDIR;
	float a = atan(d.x, -d.z), y = max(d.y, 0.0);
	float swirl = 0.10 * sin(a * 3.0 + clock * 0.25 + y * 5.0) + 0.06 * sin(a * 7.0 - clock * 0.2 + y * 11.0);
	vec3 c = hue(0.80 + y * 0.95 + swirl - clock * 0.02, 0.62, 1.0);
	c = mix(c, vec3(1.0, 0.93, 0.98), 0.55 * exp(-6.0 * y));
	float arc = length(vec2(a * 0.95 + 0.10, d.y + 0.35));
	float bow = smoothstep(0.86, 0.88, arc) * (1.0 - smoothstep(1.08, 1.10, arc));
	c = mix(c, hue((1.08 - arc) / 0.24, 0.72, 1.0), 0.80 * bow);
	vec2 g = vec2(a * 14.0, d.y * 20.0);
	vec2 f = fract(g) - 0.5;
	float r = fract(sin(dot(floor(g), vec2(12.9898, 78.233))) * 43758.5453);
	c += vec3(1.0) * step(0.86, r) * smoothstep(0.10, 0.0, length(f)) * (0.6 + 0.4 * sin(clock * 1.5 + r * 40.0));
	COLOR = c * c;
}
";

    ShaderMaterial Flow(string code, params (string name, Variant value)[] set)
    {
        var m = PitchProps.Shade(code);
        foreach (var (name, value) in set) m.SetShaderParameter(name, value);
        _flow.Add(m);
        return m;
    }

    ShaderMaterial Paint(Vector3 dir, float sat = 0.62f, float glow = 0.22f, float speed = 0.05f) => Flow(Surface, ("dir", dir), ("sat", sat), ("glow", glow), ("speed", speed));

    static void Coat(Node n, Material film)
    {
        if (n is GeometryInstance3D g and not Label3D) g.MaterialOverlay = film;
        foreach (var c in n.GetChildren()) Coat(c, film);
    }

    protected override void Raise()
    {
        Sky = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = Flow(SkyCode) },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("ffe3f6"),
            AmbientLightEnergy = 0.62f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = 2.4f,
            GlowEnabled = true,
            GlowIntensity = 0.55f,
            GlowBloom = 0.05f,
            GlowHdrThreshold = 1.0f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            FogEnabled = true,
            FogLightColor = new Color("ffd0f0"),
            FogDensity = 0.0032f,
            FogSkyAffect = 0f,
        };
        AddChild(new DirectionalLight3D
        {
            Name = "SloncePoBuchu", Basis = Basis.LookingAt(V(-0.45f, -0.75f, -0.5f), Vector3.Up), LightColor = new Color("fff2d8"), LightEnergy = 1.35f, ShadowEnabled = true, DirectionalShadowMaxDistance = 60f, ShadowBlur = 1.2f,
        });
        Terrain();
        var b = new ClassroomProps.Batch();
        Plants(b);
        Arches();
        b.Flush(this);
        Papers();
        Toad();
        People();
        _smoke = new YardProps.Puffs(this, 260, true, -0.05f, 0.8f, "Smuga");
        _sunRig = MeshKit.Pivot(this, SunAt, "Wschod");
        _sun = new NightProps.EvilVape(_sunRig);
        _sun.Root.Scale = Vector3.One * 170f;
        _sun.Root.Position = V(0f, -11f, 0f);
        Clear(_sun.Root);
        _sunRig.Visible = false;
    }

    /// Bez mgły, żeby czerń została czarna mimo odległości.
    static void Clear(Node n)
    {
        if (n is MeshInstance3D { MaterialOverride: BaseMaterial3D m }) m.DisableFog = true;
        foreach (var c in n.GetChildren()) Clear(c);
    }

    void Terrain()
    {
        const int nx = 120, nz = 130;
        const float x0 = -78f, x1 = 78f, z0 = -140f, z1 = 26f;
        var v = new Vector3[(nx + 1) * (nz + 1)];
        var n = new Vector3[v.Length];
        var uv = new Vector2[v.Length];
        var idx = new int[nx * nz * 6];
        for (int j = 0, k = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++, k++)
            {
                float x = Mathf.Lerp(x0, x1, (float)i / nx), z = Mathf.Lerp(z0, z1, (float)j / nz);
                v[k] = V(x, Ground(x, z) - 0.06f, z);
                n[k] = V(Ground(x - 0.4f, z) - Ground(x + 0.4f, z), 0.8f, Ground(x, z - 0.4f) - Ground(x, z + 0.4f)).Normalized();
                uv[k] = new Vector2(x, z);
            }
        for (int j = 0, k = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i;
                idx[k++] = a; idx[k++] = a + 1; idx[k++] = a + nx + 1;
                idx[k++] = a + 1; idx[k++] = a + nx + 2; idx[k++] = a + nx + 1;
            }
        MeshKit.Add(this, Surf(v, n, uv, idx), Paint(V(0.012f, 0.115f, 0.010f), 0.70f, 0.16f), Vector3.Zero, null, "Pagorki");

        // droga: siedem pasów
        const int steps = 220;
        var rv = new Vector3[(steps + 1) * 2];
        var rn = new Vector3[rv.Length];
        var ru = new Vector2[rv.Length];
        var ri = new int[steps * 6];
        for (int i = 0; i <= steps; i++)
        {
            float z = Mathf.Lerp(z1, z0, (float)i / steps);
            for (int s = 0; s < 2; s++)
            {
                rv[2 * i + s] = OnRoad(z, 0.02f, s == 0 ? -RoadHalf : RoadHalf);
                rn[2 * i + s] = Vector3.Up;
                ru[2 * i + s] = new Vector2(s, -z);
            }
            if (i == steps) break;
            int a = 2 * i, k = 6 * i;
            ri[k] = a; ri[k + 1] = a + 2; ri[k + 2] = a + 1; ri[k + 3] = a + 1; ri[k + 4] = a + 2; ri[k + 5] = a + 3;
        }
        MeshKit.Add(this, Surf(rv, rn, ru, ri), Flow(Surface, ("along", 1f), ("sat", 0.80f), ("glow", 0.35f), ("speed", 0f)), Vector3.Zero, null, "Droga");
    }

    static ArrayMesh Surf(Vector3[] v, Vector3[] n, Vector2[] uv, int[] idx)
    {
        var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = v;
        data[(int)Mesh.ArrayType.Normal] = n;
        data[(int)Mesh.ArrayType.TexUV] = uv;
        data[(int)Mesh.ArrayType.Index] = idx;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        return m;
    }

    /// Łuki nad drogą, każdy z sześciu rur.
    void Arches()
    {
        foreach (float z in new[] { -9f, -21f, -33f, -86f, -100f })
        {
            var p = MeshKit.Pivot(this, OnRoad(z, -0.3f), "Luk");
            for (int k = 0; k < 6; k++)
                MeshKit.Add(p, new TorusMesh { InnerRadius = 3.35f + 0.30f * k, OuterRadius = 3.67f + 0.30f * k, Rings = 48, RingSegments = 10 }, MeshKit.Mat(Hue(0.78f - 0.155f * k, 0.70f), 0.3f, 0f, 0.35f), Vector3.Zero, V(90f, 0f, 0f));
        }
    }

    void Plants(ClassroomProps.Batch b)
    {
        var r = new Random(77);
        float Q(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        var cap = new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 26, Rings = 9 };
        var white = MeshKit.Mat(new Color("fff6ee"), 0.6f, 0f, 0.15f);
        Material Neon(float h) => MeshKit.Mat(Hue(Mathf.Round(h * 12f) / 12f, 0.66f), 0.4f, 0f, 0.28f);
        var candy = Paint(V(0.9f, 0.9f, 0.9f), 0.72f, 0.3f, 0.12f);

        void Mushroom(Vector3 at, float s, float h)
        {
            b.Tube(b.TubeM, at, at + V(0f, 0.75f * s, 0f), 0.13f * s, white);
            b.Put(cap, Neon(h), ClassroomProps.Xf(at + V(0f, 0.62f * s, 0f), V(1.05f, 0.95f, 1.05f) * s));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 2.4f, lat = 0.35f + 0.18f * (i % 4);
                var d = V(Mathf.Sin(lat) * Mathf.Sin(a), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Cos(a));
                b.Put(b.BallM, white, ClassroomProps.Xf(at + V(0f, 0.62f * s, 0f) + d * V(0.52f, 0.47f, 0.52f) * s, Vector3.One * 0.13f * s), false);
            }
        }
        void Lolly(Vector3 at, float s)
        {
            b.Tube(b.TubeM, at, at + V(0f, 1.9f * s, 0f), 0.05f * s, white);
            b.Put(b.RoundM, candy, ClassroomProps.Xf(at + V(0f, 2.4f * s, 0f), V(1.25f, 0.24f, 1.25f) * s, V(90f, Q(-30f, 30f), 0f)));
        }
        /// Drzewo-vape: pień to obudowa, z ustnika leci chmura.
        void VapeTree(Vector3 at, float s, float h)
        {
            b.Box(V(0.62f, 2.1f, 0.40f) * s, Neon(h), at + V(0f, 1.05f * s, 0f));
            b.Box(V(0.63f, 0.10f, 0.41f) * s, white, at + V(0f, 1.55f * s, 0f));
            b.Box(V(0.24f, 0.34f, 0.20f) * s, MeshKit.Mat(new Color("2a2036"), 0.4f), at + V(0f, 2.25f * s, 0f));
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.4f, q = 0.55f + 0.07f * i;
                b.Put(b.BallM, Neon(h + 0.08f * i), ClassroomProps.Xf(at + V(0.42f * Mathf.Sin(a) * s, (2.75f + 0.16f * i) * s, 0.42f * Mathf.Cos(a) * s), Vector3.One * q * 1.5f * s));
            }
        }
        // nic nie rośnie między kamerą a wschodem
        float Along(float x, float z)
        {
            Vector2 a = new(14f, -72f), d = new Vector2(SunAt.X, SunAt.Z) - a, p = new Vector2(x, z) - a;
            return p.DistanceTo(d * Mathf.Clamp(p.Dot(d) / d.LengthSquared(), 0f, 1f));
        }
        for (int i = 0; i < 150; i++)
        {
            float z = Q(-125f, 14f), side = Q(0f, 1f) < 0.5f ? -1f : 1f, x = RoadX(z) + side * (RoadHalf + 0.9f + 26f * Q(0f, 1f) * Q(0f, 1f));
            var at = Land(x, z, -0.08f);
            if (at.DistanceTo(ToadAt) < 9f || new Vector2(x + 13.5f, z + 34f).Length() < 4.5f || new Vector2(x - 14f, z + 72f).Length() < 5f || x is > -1f and < 13f && z is > -33f and < -18f || Along(x, z) < 6f || Mathf.Abs(z + 58f) < 6f && Mathf.Abs(x - RoadX(z)) < 4.2f) continue;
            float s = Q(0.7f, 1.5f) * (1f + 0.05f * Mathf.Abs(x));
            switch (i % 5) { case 0 or 1: Mushroom(at, s * 1.1f, Q(0f, 1f)); break; case 2: Lolly(at, s); break; case 3: VapeTree(at, s, Q(0f, 1f)); break; default: for (int k = 0; k < 4; k++) Mushroom(Land(x + Q(-0.9f, 0.9f), z + Q(-0.9f, 0.9f), -0.03f), 0.38f * s, Q(0f, 1f)); break; }
        }
        // kwiatki przy drodze
        for (int i = 0; i < 260; i++)
        {
            float z = Q(-120f, 14f), side = i % 2 == 0 ? -1f : 1f;
            var at = Land(RoadX(z) + side * (RoadHalf + Q(0.15f, 2.4f)), z, 0f);
            float h = Q(0.16f, 0.36f);
            b.Tube(b.TubeM, at, at + V(0f, h, 0f), 0.012f, Neon(0.36f), false);
            var petal = Neon(Q(0f, 1f));
            for (int k = 0; k < 5; k++) b.Put(b.BallM, petal, ClassroomProps.Xf(at + V(0.055f * Mathf.Sin(k * 1.2566f), h, 0.055f * Mathf.Cos(k * 1.2566f)), V(0.075f, 0.03f, 0.075f)), false);
            b.Put(b.BallM, white, ClassroomProps.Xf(at + V(0f, h + 0.012f, 0f), Vector3.One * 0.05f), false);
        }
        // pierzaste chmury
        for (int i = 0; i < 13; i++)
        {
            var at = V(Q(-55f, 55f), Q(13f, 24f), Q(-115f, -25f));
            float h = Q(0f, 1f);
            for (int k = 0; k < 7; k++) b.Put(b.BallM, MeshKit.Mat(Hue(Mathf.Round((h + 0.05f * k) * 16f) / 16f, 0.30f), 0.9f, 0f, 0.35f), ClassroomProps.Xf(at + V((k - 3f) * 1.35f, 0.7f * Mathf.Sin(k * 1.9f), Q(-0.6f, 0.6f)), Vector3.One * Q(2.0f, 3.4f)), false);
        }
    }

    /// Nad drogą krążą kartki z egzaminu, wszystkie na piątkę.
    void Papers()
    {
        var r = new Random(21);
        string[] says = { "5,0", "ZDANE", "5,5?", "kum", "5,0", "6,0" };
        for (int i = 0; i < 15; i++)
        {
            float z = 2f - 6.4f * i;
            var at = OnRoad(z, 2.3f + 1.6f * (float)r.NextDouble(), (i % 2 == 0 ? -1f : 1f) * (1.5f + 1.3f * (float)r.NextDouble()));
            var p = MeshKit.Pivot(this, at, "Kartka");
            MeshKit.Box(p, V(0.62f, 0.86f, 0.012f), Hue(0.13f * i, 0.24f), Vector3.Zero);
            foreach (float s in new[] { 1f, -1f })
            {
                var face = MeshKit.Pivot(p, V(0f, 0f, s * 0.009f));
                face.RotationDegrees = V(0f, s > 0f ? 0f : 180f, 0f);
                string t = says[i % says.Length];
                ShopItems.Write(face, t, t.Length > 4 ? 0.17f : 0.26f, Hue(0.13f * i + 0.5f, 0.85f, 0.75f), V(0f, 0.08f, 0.002f), Vector3.Zero);
            }
            _float.Add((p, at, i * 1.7f));
        }
    }

    void Toad()
    {
        _toad = MeshKit.Pivot(this, ToadAt, "Ropucha");
        var g = new ClassroomProps.Batch();
        YardShop.Toad(g, Transform3D.Identity);
        g.Flush(_toad);
        // korona z kapsli
        var crown = new ClassroomProps.Batch();
        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.Tau / 7f;
            crown.Put(new CylinderMesh { TopRadius = 0f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 12, Rings = 1 }, MeshKit.Mat(new Color("ffd23c"), 0.25f, 0.4f, 0.35f), ClassroomProps.Xf(V(0.23f * Mathf.Sin(a), 1.66f, -0.12f + 0.23f * Mathf.Cos(a)), V(0.17f, 0.26f, 0.17f)));
            crown.Put(crown.BallM, MeshKit.Mat(Hue(i / 7f, 0.75f), 0.2f, 0f, 0.5f), ClassroomProps.Xf(V(0.23f * Mathf.Sin(a), 1.81f, -0.12f + 0.23f * Mathf.Cos(a)), Vector3.One * 0.075f));
        }
        crown.Put(new TorusMesh { InnerRadius = 0.19f, OuterRadius = 0.27f, Rings = 28, RingSegments = 10 }, MeshKit.Mat(new Color("ffd23c"), 0.25f, 0.4f, 0.35f), ClassroomProps.Xf(V(0f, 1.56f, -0.12f), V(1.1f, 1.4f, 1.1f)));
        crown.Flush(_toad);
        _toad.Scale = Vector3.One * 6.2f;
        var face = V(-13.5f, 0f, -34f) - ToadAt;
        _toad.Rotation = V(0f, Mathf.Atan2(face.X, face.Z), 0f);
        Coat(_toad, Flow(Film, ("amount", 0.15f)));
    }

    void People()
    {
        Cast = new Actor[Choir + 1];
        var white = MeshKit.Mat(new Color("fff6ee"), 0.6f, 0f, 0.15f);
        for (int i = 0; i < Choir; i++)
        {
            var c = Hue(i / 5f + 0.02f, 0.72f, 0.95f);
            var look = PubRoom.Looks()[3] with { Top = c, Trousers = Hue(i / 5f + 0.42f, 0.55f, 0.8f), Hair = Hue(i / 5f + 0.2f, 0.75f, 0.85f) };
            var m = new StudentModel { Name = $"Kapus_{i}" };
            AddChild(m);
            m.Build(look);
            NightProps.Bare(m);
            Coat(m, Flow(Film, ("amount", 0.16f), ("shift", i / 5f)));
            Cast[i] = new Actor { M = m };
            // muchomor pod nogami
            _stool[i] = MeshKit.Pivot(this, Spot(i), "Muchomor");
            float h = StoolH(i);
            MeshKit.Add(_stool[i], new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.17f, Height = h, RadialSegments = 18, Rings = 1 }, white, V(0f, 0.5f * h - 0.12f, 0f));
            MeshKit.Add(_stool[i], new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 30, Rings = 10 }, MeshKit.Mat(Hue(i / 5f + 0.5f, 0.75f), 0.35f, 0f, 0.3f), V(0f, h - 0.36f, 0f)).Scale = V(1.05f, 0.56f, 1.05f);
            for (int k = 0; k < 7; k++)
            {
                float a = k * 0.9f, lat = 0.95f + 0.25f * (k % 2);
                MeshKit.Add(_stool[i], new SphereMesh { Radius = 0.05f, Height = 0.10f, RadialSegments = 12, Rings = 6 }, white, V(0.525f * Mathf.Sin(lat) * Mathf.Sin(a), h - 0.36f + 0.28f * Mathf.Cos(lat), 0.525f * Mathf.Sin(lat) * Mathf.Cos(a)));
            }
        }
        var guf = NightProps.Gufer(this);
        Coat(guf, Flow(Film, ("amount", 0.16f), ("shift", 0.6f)));
        NightProps.Cone(guf.GetNode<Node3D>("Tulow/Glowa/Czaszka")).Transform = new Transform3D(Rot(Vector3.Right, -8f), V(0f, 0.125f, 0.010f));
        Cast[Gufer] = new Actor { M = guf };
        _bottle = NightProps.Bottle(this, "Rakieta");
        _bottle.Visible = false;
    }
}
