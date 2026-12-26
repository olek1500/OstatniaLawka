using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Klocki do sceny otwarcia: hulajnoga, wrona, obłoczki, plac przed uczelnią i aleja, którą się do niej dojeżdża.
/// Aleja biegnie wzdłuż osi z, uczelnia stoi na końcu przodem do +Z.
public static class YardProps
{
    /// Drzwi, zegar, zaspa i tabliczka w układzie placu.
    public const float FrontZ = -14f, PortalZ = -13.4f, StepH = 0.16f, FloorY = 3f * StepH, ClockY = 6.35f, ClockR = 0.82f;
    public static readonly Vector3 HeapAt = new(3.5f, 0f, -6.1f), SignAt = new(5.35f, 0f, -7.3f);
    public const float SignYaw = -24f, SignY = 2.02f;
    static readonly Color Orange = new("ff6a1c"), Black = new("1b1d22"), Stone = new("c8b691"), Frame = new("5d3b25");

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    // ================= shadery =================

    /// Asfalt alei, kostka na placu, lód i śnieg. at = metry od środka placu.
    const string GroundShader = "shader_type spatial;\n" + PitchProps.Noise + @"
uniform vec2 origin;
varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz - origin;
}

void fragment() {
	vec2 q = at + 60.0;
	float n = 0.6 * noise(q * 0.9) + 0.4 * noise(q * 3.7);
	float fine = 0.5 * noise(q * 31.0) + 0.5 * noise(q.yx * 17.0 + 3.0);
	vec3 snow = vec3(0.66, 0.72, 0.81) * (0.92 + 0.10 * noise(q * 2.3)) * (0.97 + 0.06 * fine);
	vec3 grass = mix(vec3(0.17, 0.16, 0.065), vec3(0.115, 0.15, 0.05), noise(q * 0.5)) * (0.75 + 0.5 * noise(q * 5.0));
	snow = mix(grass, snow, smoothstep(0.16, 0.30, 0.6 * noise(q * 0.17) + 0.4 * noise(q * 0.8) + 0.9 * smoothstep(9.0, 4.0, abs(at.x)) + 0.9 * smoothstep(14.0, 8.0, at.y)));

	// odśnieżona aleja i plac
	float path = 2.05 + 0.35 * (n - 0.5);
	float inside = smoothstep(0.10, -0.10, abs(at.x) - path);
	float yard = smoothstep(0.12, -0.12, max(abs(at.x) - 8.2 - 0.6 * (n - 0.5), at.y - 8.0 - 0.9 * (n - 0.5)));
	vec3 tar = vec3(0.095, 0.100, 0.112) * (0.75 + 0.5 * fine) * (0.85 + 0.3 * noise(q * 1.3));
	// koleiny i sól
	float track = exp(-pow((abs(at.x - 0.35) - 0.10) * 9.0, 2.0));
	float frost = smoothstep(0.42, 0.72, n + 0.18 * (abs(at.x) / 2.0) - 0.22 * track);
	tar = mix(tar, snow * 0.86, 0.75 * frost);
	vec2 cell = abs(fract(vec2(at.x * 2.0 + 0.5 * floor(at.y * 4.0), at.y * 4.0)) - 0.5);
	float seam = smoothstep(0.42, 0.47, max(cell.x * 0.98, cell.y * 0.94));
	float brick = hash(floor(vec2(at.x * 2.0 + 0.5 * floor(at.y * 4.0), at.y * 4.0)) + 200.0);
	vec3 slab = mix(vec3(0.30, 0.285, 0.265), vec3(0.36, 0.30, 0.255), brick) * (0.85 + 0.3 * fine);
	slab = mix(slab, vec3(0.50, 0.55, 0.61), 0.8 * seam);
	slab = mix(slab, snow * 0.92, 0.85 * smoothstep(0.50, 0.70, n));
	vec3 c = mix(snow, tar, inside);
	c = mix(c, slab, yard);

	// ślizgawka
	vec2 e = (at - vec2(0.75, -0.6)) / vec2(1.55, 3.1);
	float ice = smoothstep(1.05, 0.90, length(e) + 0.25 * (noise(q * 1.7) - 0.5)) * yard;
	float crack = smoothstep(0.06, 0.0, abs(noise(q * 2.6) - 0.5)) * 0.35;
	c = mix(c, mix(vec3(0.36, 0.52, 0.63), vec3(0.72, 0.82, 0.90), crack + 0.35 * n), 0.88 * ice);

	ALBEDO = c;
	ROUGHNESS = mix(mix(0.9, 0.62, inside * (1.0 - yard) * (1.0 - frost)), 0.06, ice);
	SPECULAR = mix(0.2, 0.75, ice);
}
";

    /// Płatki zawijają się wokół kamery, więc sypie zawsze tam, gdzie patrzy gracz.
    const string FlakeShader = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform;
uniform float clock = 0.0;
const vec3 AREA = vec3(16.0, 8.0, 16.0);

void vertex() {
	vec3 seed = MODEL_MATRIX[3].xyz;
	vec3 p = seed + vec3(0.35, -0.75, 0.10) * clock + 0.12 * vec3(sin(clock * 1.3 + seed.y * 9.0), 0.0, cos(clock * 1.1 + seed.x * 7.0));
	vec3 low = CAMERA_POSITION_WORLD - 0.5 * AREA;
	p = low + mod(p - low, AREA);
	float size = 0.010 + 0.012 * fract(seed.x * 13.7);
	VERTEX = (VIEW_MATRIX * vec4(p, 1.0)).xyz + vec3(VERTEX.xy * size, 0.0);
	NORMAL = vec3(0.0, 0.0, 1.0);
	COLOR.a = smoothstep(0.35, 1.2, -VERTEX.z) * smoothstep(8.0, 5.0, -VERTEX.z);
}

void fragment() {
	ALBEDO = vec3(0.96, 0.98, 1.0);
	ALPHA = 0.85 * COLOR.a * smoothstep(0.5, 0.25, length(UV - 0.5));
}
";

    // ================= podłoże i powietrze =================

    public static void Ground(Node3D root)
    {
        var m = PitchProps.Shade(GroundShader);
        m.SetShaderParameter("origin", new Vector2(Layout.YardOrigin.X, Layout.YardOrigin.Z));
        PitchProps.Quiet(MeshKit.Add(root, new PlaneMesh { Size = new Vector2(320f, 320f) }, m, V(0f, 0f, 20f), null, "Plac"));
    }

    public static ShaderMaterial Flakes(Node3D root)
    {
        const int count = 420;
        var r = new Random(4);
        var mat = PitchProps.Shade(FlakeShader);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = Vector2.One * 2f } };
        mm.InstanceCount = count;
        for (int i = 0; i < count; i++) mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, V((float)r.NextDouble() * 16f, (float)r.NextDouble() * 8f, (float)r.NextDouble() * 16f)));
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "Platki", Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(V(-160f, -10f, -160f), V(320f, 60f, 320f)),
        });
        return mat;
    }

    /// Obłoczki i grudki śniegu liczone krokami gry, więc zrzut i gra pokazują to samo.
    public sealed class Puffs
    {
        struct One { public Vector3 P, V; public float Age, Life, A, B, Alpha; public Color C; }
        readonly One[] _all;
        readonly MultiMesh _mm;
        readonly bool _soft;
        readonly float _fall, _drag;
        int _next;
        bool _live;

        /// soft: przezroczyste kłęby zwrócone do kamery. Inaczej kulki, które spadają.
        public Puffs(Node3D root, int count, bool soft, float fall, float drag, string name)
        {
            _all = new One[count];
            _soft = soft; _fall = fall; _drag = drag;
            Mesh mesh = soft ? new QuadMesh { Size = Vector2.One } : new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 };
            _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh };
            _mm.InstanceCount = count;
            var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1f };
            if (soft)
            {
                var g = new Gradient();
                g.SetColor(0, Colors.White);
                g.SetColor(1, new Color(1f, 1f, 1f, 0f));
                g.AddPoint(0.45f, new Color(1f, 1f, 1f, 0.52f));
                mat.AlbedoTexture = new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f), Width = 64, Height = 64 };
                mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                mat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
                mat.BillboardKeepScale = true;
            }
            root.AddChild(new MultiMeshInstance3D
            {
                Name = name, Multimesh = _mm, MaterialOverride = mat, CustomAabb = new Aabb(V(-60f, -5f, -60f), V(120f, 30f, 180f)),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            Clear();
        }

        public void Clear()
        {
            Array.Clear(_all);
            for (int i = 0; i < _all.Length; i++) _mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), V(0f, -4f, 0f)));
            _live = false;
        }

        public void Emit(Vector3 at, Vector3 speed, float from, float to, float life, Color c, float alpha = 1f)
        {
            _all[_next] = new One { P = at, V = speed, Life = life, A = from, B = to, C = c, Alpha = alpha };
            _next = (_next + 1) % _all.Length;
            _live = true;
        }

        public void Tick(float dt)
        {
            if (!_live) return;
            _live = false;
            for (int i = 0; i < _all.Length; i++)
            {
                ref var o = ref _all[i];
                if (o.Life <= 0f) continue;
                o.Age += dt;
                float k = o.Age / o.Life;
                if (k >= 1f)
                {
                    o.Life = 0f;
                    _mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), V(0f, -4f, 0f)));
                    continue;
                }
                _live = true;
                o.V = o.V * Mathf.Exp(-_drag * dt) + V(0f, -_fall * dt, 0f);
                o.P += o.V * dt;
                if (!_soft && o.P.Y < 0.01f) { o.P.Y = 0.01f; o.V = Vector3.Zero; }
                float size = _soft ? Mathf.Lerp(o.A, o.B, 1f - (1f - k) * (1f - k)) : o.A * (k > 0.8f ? (1f - k) * 5f : 1f);
                _mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * Mathf.Max(0.0001f, size)), o.P));
                _mm.SetInstanceColor(i, new Color(o.C, _soft ? o.Alpha * Mathf.Min(1f, k * 8f) * (1f - k) * (1f - k) : 1f));
            }
        }
    }

    // ================= hulajnoga =================

    /// Kukirin: czarny podest, pomarańczowe dodatki, wielkie koła i wyświetlacz. Przód -Z, początek układu na ziemi pod podestem.
    public sealed class Scooter
    {
        public const float DeckY = 0.192f, WheelR = 0.128f, GripX = 0.225f, BarY = 0.850f, BarZ = 0.085f;
        public readonly Node3D Root, Steer;
        readonly Node3D _front, _rear;
        readonly Label3D _speed, _charge, _unit;
        readonly StandardMaterial3D _screen, _lamp, _tail;
        readonly MeshInstance3D[] _bars = new MeshInstance3D[5];
        float _spin;

        public Scooter(Node3D parent)
        {
            Root = MeshKit.Pivot(parent, Vector3.Zero, "Kukirin");
            var b = new ClassroomProps.Batch();
            StandardMaterial3D body = MeshKit.Mat(Black, 0.45f, 0.25f), hot = MeshKit.Mat(Orange, 0.45f), rubber = MeshKit.Mat(new Color("15161a"), 0.95f), steel = MeshKit.Mat(new Color("8d949c"), 0.35f, 0.6f);
            // podest
            b.Box(V(0.205f, 0.078f, 0.66f), body, V(0f, 0.146f, 0.02f));
            foreach (float z in new[] { -0.31f, 0.35f }) b.Tube(b.RoundM, V(-0.1025f, 0.146f, z), V(0.1025f, 0.146f, z), 0.039f, body);
            b.Box(V(0.188f, 0.008f, 0.64f), rubber, V(0f, 0.188f, 0.02f));
            for (int i = 0; i < 9; i++) b.Box(V(0.170f, 0.004f, 0.010f), MeshKit.Mat(new Color("2f3239"), 0.9f), V(0f, 0.193f, -0.25f + i * 0.0675f), default, false);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Box(V(0.006f, 0.012f, 0.62f), hot, V(s * 0.1010f, 0.114f, 0.02f), default, false);
                b.Tube(b.RoundM, V(s * 0.055f, 0.150f, 0.34f), V(s * 0.055f, WheelR, 0.52f), 0.016f, body);
                b.Tube(b.RoundM, V(s * 0.036f, WheelR, 0.52f), V(s * 0.074f, WheelR, 0.52f), 0.020f, steel);
            }
            // szyja, zawias składania i czerwona dźwignia
            b.Tube(b.RoundM, V(0f, 0.150f, -0.32f), V(0f, 0.262f, -0.50f), 0.036f, body);
            b.Box(V(0.078f, 0.075f, 0.085f), body, V(0f, 0.262f, -0.495f), V(18f, 0f, 0f));
            b.Tube(b.RoundM, V(-0.052f, 0.262f, -0.495f), V(0.052f, 0.262f, -0.495f), 0.017f, steel);
            b.Box(V(0.020f, 0.085f, 0.022f), hot, V(0.056f, 0.300f, -0.475f), V(20f, 0f, 0f));
            // błotnik i stopka
            Fender(b, V(0f, WheelR, 0.52f), 0.152f, -20f, 118f, body);
            b.Tube(b.RoundM, V(-0.10f, 0.115f, 0.16f), V(-0.135f, 0.100f, 0.30f), 0.008f, steel);
            b.Flush(Root);
            _tail = MeshKit.NewMat(new Color("e0261c"), 0.4f, 0f, 1.6f);
            MeshKit.Add(Root, new BoxMesh { Size = V(0.062f, 0.030f, 0.020f) }, _tail, V(0f, 0.262f, 0.625f), V(38f, 0f, 0f));
            foreach (float s in new[] { -1f, 1f }) ClassroomProps.Text(Root, "KUKIRIN", 0.074f, Orange, V(s * 0.1065f, 0.151f, 0.02f), V(0f, s * 90f, 0f)).Shaded = true;

            Steer = MeshKit.Pivot(Root, V(0f, 0.270f, -0.500f), "Kierownica");
            b.Tube(b.RoundM, V(0f, -0.02f, -0.002f), V(0f, BarY, BarZ), 0.0255f, body);
            b.Tube(b.RoundM, V(0f, 0.035f, 0.0035f), V(0f, 0.062f, 0.006f), 0.031f, hot);
            b.Tube(b.RoundM, V(0f, BarY - 0.075f, BarZ - 0.0075f), V(0f, BarY - 0.045f, BarZ - 0.0045f), 0.031f, hot);
            b.Tube(b.RoundM, V(-0.292f, BarY, BarZ), V(0.292f, BarY, BarZ), 0.0135f, body);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Tube(b.RoundM, V(s * 0.165f, BarY, BarZ), V(s * 0.288f, BarY, BarZ), 0.0185f, rubber);
                b.Tube(b.RoundM, V(s * 0.286f, BarY, BarZ), V(s * 0.297f, BarY, BarZ), 0.021f, hot);
                b.Tube(b.RoundM, V(s * 0.145f, BarY - 0.004f, BarZ - 0.018f), V(s * 0.262f, BarY - 0.022f, BarZ - 0.066f), 0.0060f, steel);   // klamki
                b.Box(V(0.026f, 0.030f, 0.034f), body, V(s * 0.143f, BarY, BarZ - 0.008f));
                b.Tube(b.RoundM, V(s * 0.140f, BarY - 0.01f, BarZ - 0.02f), V(s * 0.020f, BarY - 0.24f, BarZ - 0.045f), 0.0042f, rubber, false);  // linki
                // widelec z amortyzatorami
                b.Tube(b.RoundM, V(s * 0.048f, 0.000f, -0.018f), V(s * 0.048f, WheelR - 0.270f, -0.120f), 0.0145f, body);
                b.Tube(b.RoundM, V(s * 0.048f, -0.045f, -0.052f), V(s * 0.048f, -0.105f, -0.094f), 0.0205f, hot);
            }
            b.Box(V(0.118f, 0.024f, 0.030f), body, V(0f, 0.004f, -0.018f));
            b.Ball(0.036f, new Color("d7b24a"), V(-0.105f, BarY + 0.020f, BarZ), false);                                       // dzwonek
            Fender(b, V(0f, WheelR - 0.270f, -0.120f), 0.152f, -62f, 46f, body);
            b.Box(V(0.128f, 0.016f, 0.088f), body, V(0f, BarY + 0.030f, BarZ + 0.002f), V(35f, 0f, 0f));
            b.Box(V(0.052f, 0.046f, 0.030f), body, V(0f, BarY - 0.150f, BarZ - 0.043f));
            b.Flush(Steer);
            _lamp = MeshKit.NewMat(new Color("fff4d6"), 0.3f, 0f, 3f);
            MeshKit.Add(Steer, new BoxMesh { Size = V(0.040f, 0.032f, 0.010f) }, _lamp, V(0f, BarY - 0.150f, BarZ - 0.061f));
            var plate = ClassroomProps.Text(Steer, "KUKIRIN", 0.050f, Orange, V(0f, 0.42f, 0.0425f + 0.0262f), V(0f, 0f, 90f));
            plate.Shaded = true;
            plate.RotationDegrees = V(-5.5f, 0f, 90f);

            // wyświetlacz pochylony do jadącego
            var tilt = MeshKit.Pivot(Steer, V(0f, BarY + 0.030f, BarZ + 0.002f), "Wyswietlacz");
            tilt.RotationDegrees = V(-55f, 0f, 0f);
            _screen = MeshKit.NewMat(new Color("0c1420"), 0.25f, 0f, 0.35f);
            MeshKit.Add(tilt, new QuadMesh { Size = new Vector2(0.112f, 0.072f) }, _screen, V(0f, 0f, 0.0088f));
            _speed = Glow(tilt, "25", 0.046f, new Color("dffaff"), V(-0.016f, 0.010f, 0.0098f));
            _unit = Glow(tilt, "km/h", 0.0125f, new Color("8fd6e8"), V(0.036f, 0.002f, 0.0098f));
            _charge = Glow(tilt, "4%", 0.0150f, new Color("ff8a4a"), V(0.034f, -0.0225f, 0.0098f));
            for (int i = 0; i < _bars.Length; i++)
                _bars[i] = PitchProps.Quiet(MeshKit.Add(tilt, new QuadMesh { Size = new Vector2(0.0095f, 0.0100f) }, MeshKit.Mat(i == 0 ? new Color("ff4a2a") : new Color("2a3b4a"), 0.5f, 0f, i == 0 ? 2.2f : 0.2f), V(-0.046f + i * 0.0125f, -0.0225f, 0.0096f)));

            _front = Wheel(Steer, V(0f, WheelR - 0.270f, -0.120f), rubber, body, hot, "KoloP");
            _rear = Wheel(Root, V(0f, WheelR, 0.52f), rubber, body, hot, "KoloT");
        }

        static Label3D Glow(Node3D p, string text, float h, Color c, Vector3 at)
        {
            var l = ClassroomProps.Text(p, text, h, c, at, Vector3.Zero);
            l.Font = UiFont;
            return l;
        }

        static Font UiFont => UiKit.PlainBold;

        static void Fender(ClassroomProps.Batch b, Vector3 hub, float r, float from, float to, Material m)
        {
            const int n = 11;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.DegToRad(Mathf.Lerp(from, to, i / (n - 1f)));
                b.Box(V(0.074f, 0.007f, r * Mathf.DegToRad(to - from) / (n - 1f) * 1.25f), m, hub + V(0f, r * Mathf.Cos(a), r * Mathf.Sin(a)), V(Mathf.RadToDeg(a), 0f, 0f));
            }
        }

        static Node3D Wheel(Node3D p, Vector3 at, Material rubber, Material rim, Material hot, string name)
        {
            var w = MeshKit.Pivot(p, at, name);
            MeshKit.Add(w, new TorusMesh { InnerRadius = 0.062f, OuterRadius = WheelR - 0.004f, Rings = 32, RingSegments = 14 }, rubber, Vector3.Zero, V(0f, 0f, 90f));
            var b = new ClassroomProps.Batch();
            b.Put(b.RoundM, rim, ClassroomProps.Xf(Vector3.Zero, V(0.140f, 0.040f, 0.140f), V(0f, 0f, 90f)));
            b.Put(b.RoundM, MeshKit.Mat(new Color("8d949c"), 0.35f, 0.6f), ClassroomProps.Xf(Vector3.Zero, V(0.052f, 0.056f, 0.052f), V(0f, 0f, 90f)));
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.Tau / 5f;
                b.Box(V(0.046f, 0.052f, 0.014f), hot, V(0f, 0.044f * Mathf.Cos(a), 0.044f * Mathf.Sin(a)), V(Mathf.RadToDeg(a), 0f, 0f), false);
            }
            for (int i = 0; i < 22; i++)
            {
                float a = i * Mathf.Tau / 22f;
                b.Box(V(0.046f, 0.010f, 0.014f), rubber, V((i % 2 - 0.5f) * 0.012f, (WheelR - 0.005f) * Mathf.Cos(a), (WheelR - 0.005f) * Mathf.Sin(a)), V(Mathf.RadToDeg(a), 0f, 0f), false);
            }
            b.Flush(w);
            return w;
        }

        /// Uchwyt po stronie s (-1 lewy, 1 prawy) w układzie rodzica hulajnogi.
        public Vector3 Grip(float s) => Root.Transform * (Steer.Transform * V(s * GripX, BarY, BarZ));

        public void Roll(float dist)
        {
            _spin += dist / WheelR;
            _front.Rotation = V(-_spin, 0f, 0f);
            _rear.Rotation = V(-_spin, 0f, 0f);
        }

        public void Show(int kmh, int percent, bool on)
        {
            _speed.Text = on ? kmh.ToString() : "";
            _unit.Text = on ? "km/h" : "";
            _charge.Text = on ? percent + "%" : "";
            _screen.EmissionEnergyMultiplier = on ? 0.35f : 0f;
            _bars[0].Visible = on;
            for (int i = 1; i < _bars.Length; i++) _bars[i].Visible = on;
            _lamp.EmissionEnergyMultiplier = on ? 3f : 0f;
            _tail.EmissionEnergyMultiplier = on ? 1.6f : 0f;
        }
    }

    // ================= wrona =================

    /// Wrona, która kręci głową. Dziób w stronę -Z.
    public sealed class CrowBird
    {
        public readonly Node3D Root, Head;
        readonly Node3D _jaw;

        public CrowBird(Node3D parent, Vector3 at, float yawDeg)
        {
            Root = MeshKit.Pivot(parent, at, "Wrona");
            Root.RotationDegrees = V(0f, yawDeg, 0f);
            StandardMaterial3D c = MeshKit.Mat(new Color("2f333b"), 0.7f), grey = MeshKit.Mat(new Color("8b9098")), beak = MeshKit.Mat(new Color("22252b"), 0.45f);
            var b = new ClassroomProps.Batch();
            b.Put(b.BallM, grey, ClassroomProps.Xf(V(0f, 0.175f, 0f), V(0.175f, 0.180f, 0.32f), V(26f, 0f, 0f)));
            b.Put(b.BallM, c, ClassroomProps.Xf(V(0f, 0.225f, -0.080f), V(0.130f, 0.150f, 0.150f), V(20f, 0f, 0f)));
            for (int i = 0; i < 3; i++) b.Box(V(0.055f, 0.014f, 0.20f), c, V((i - 1) * 0.024f, 0.078f - 0.004f * Mathf.Abs(i - 1), 0.205f), V(24f, (i - 1) * 7f, 0f));
            for (int s = -1; s <= 1; s += 2)
            {
                b.Put(b.BallM, c, ClassroomProps.Xf(V(s * 0.080f, 0.180f, 0.030f), V(0.050f, 0.135f, 0.31f), V(26f, 0f, 0f)));
                b.Tube(V(s * 0.035f, 0f, 0f), V(s * 0.035f, 0.10f, 0.01f), 0.009f, Black, false);
                for (int k = -1; k <= 1; k++) b.Tube(V(s * 0.035f, 0.006f, 0f), V(s * 0.035f + k * 0.018f, 0.004f, -0.045f), 0.005f, Black, false);
            }
            b.Flush(Root);
            Head = MeshKit.Pivot(Root, V(0f, 0.290f, -0.115f), "Glowa");
            b.Put(b.BallM, c, ClassroomProps.Xf(V(0f, 0.020f, -0.010f), V(0.118f, 0.116f, 0.132f)));
            b.Put(b.BallM, beak, ClassroomProps.Xf(V(0f, 0.018f, -0.092f), V(0.034f, 0.032f, 0.115f), V(-6f, 0f, 0f)));
            for (int s = -1; s <= 1; s += 2)
            {
                b.Ball(0.026f, new Color("f4f1e8"), V(s * 0.043f, 0.040f, -0.044f), false);
                b.Ball(0.015f, new Color("101216"), V(s * 0.0505f, 0.041f, -0.053f), false);
                b.Box(V(0.032f, 0.008f, 0.040f), c, V(s * 0.047f, 0.055f, -0.046f), V(8f, 0f, s * -22f), false);               // brew: jest zawiedziona
            }
            b.Flush(Head);
            _jaw = MeshKit.Pivot(Head, V(0f, 0.004f, -0.045f), "Zuchwa");
            b.Put(b.BallM, beak, ClassroomProps.Xf(V(0f, -0.002f, -0.040f), V(0.026f, 0.014f, 0.088f)));
            b.Flush(_jaw);
        }

        /// Głowa na punkt w układzie rodzica; tilt przechyla ją na bok, open otwiera dziób.
        public void Look(Vector3 at, float tilt, float open)
        {
            var d = Root.Transform.AffineInverse() * at - Head.Position;
            float yaw = Mathf.Clamp(Mathf.Atan2(-d.X, -d.Z), -2.2f, 2.2f), pitch = Mathf.Clamp(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), -0.9f, 0.5f);
            Head.Basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, pitch) * new Basis(Vector3.Back, tilt);
            _jaw.Rotation = V(-0.55f * open, 0f, 0f);
        }
    }

    // ================= uczelnia =================

    /// Ruchome części wejścia: skrzydła drzwi i wskazówki zegara.
    public sealed class Portal
    {
        public Node3D DoorL = null!, DoorR = null!, Hour = null!, Minute = null!;
        public OmniLight3D Hall = null!;

        public void Clock(float hours)
        {
            Hour.Rotation = V(0f, 0f, -hours / 12f * Mathf.Tau);
            Minute.Rotation = V(0f, 0f, -(hours - Mathf.Floor(hours)) * Mathf.Tau);
        }

        /// 0 zamknięte, 1 otwarte do środka.
        public void Open(float k)
        {
            DoorL.Rotation = V(0f, 1.45f * k, 0f);
            DoorR.Rotation = V(0f, -1.45f * k, 0f);
            Hall.LightEnergy = 0.5f + 1.7f * k;
        }
    }

    public static Portal University(ClassroomProps.Batch b, PitchProps.Sheets s, Node3D root)
    {
        PitchProps.Block(s, b, V(0f, 0f, FrontZ - 6f), 0f, V(48f, 12.2f, 12f), Palette.WallUpper, 20f, false);
        const float half = 3.3f, top = 13.3f, gap = 1.15f, doorTop = FloorY + 2.42f, z0 = FrontZ - 0.1f, z1 = PortalZ;
        b.At(Vector3.Zero);
        // ryzalit z otworem na drzwi
        b.Slab(-half, -gap, 0f, doorTop, z0, z1, Stone);
        b.Slab(gap, half, 0f, doorTop, z0, z1, Stone);
        b.Slab(-half, half, doorTop, top, z0, z1, Stone);
        b.Slab(-half - 0.12f, half + 0.12f, top, top + 0.22f, z0, z1 + 0.12f, new Color("a89470"));
        b.Slab(-half - 0.16f, half + 0.16f, top + 0.22f, top + 0.40f, z0, z1 + 0.16f, PitchProps.Snow);
        foreach (float y in new[] { 5.0f, 7.85f }) b.Slab(-half - 0.05f, half + 0.05f, y, y + 0.14f, z1, z1 + 0.07f, new Color("a89470"));
        foreach (float x in new[] { -half + 0.28f, half - 0.28f }) b.Slab(x - 0.28f, x + 0.28f, 0f, top, z1, z1 + 0.09f, new Color("b9a57e"));
        for (int i = -1; i <= 1; i++)                                                                                          // okna nad zegarem
        {
            b.Slab(i * 1.65f - 0.55f, i * 1.65f + 0.55f, 8.7f, 11.6f, z1, z1 + 0.05f, new Color("e9e4d6"));
            foreach (float k in new[] { -0.26f, 0.26f })
                b.Box(V(0.44f, 1.28f, 0.02f), MeshKit.Mat(new Color("5b7f99"), 0.15f, 0.1f), V(i * 1.65f + k, 9.45f, z1 + 0.06f), default, false);
            foreach (float k in new[] { -0.26f, 0.26f })
                b.Box(V(0.44f, 1.28f, 0.02f), i == 1 ? MeshKit.Mat(new Color("ffc56b"), 0.6f, 0f, 0.7f) : MeshKit.Mat(new Color("5b7f99"), 0.15f, 0.1f), V(i * 1.65f + k, 10.86f, z1 + 0.06f), default, false);
            b.Slab(i * 1.65f - 0.62f, i * 1.65f + 0.62f, 8.60f, 8.70f, z1, z1 + 0.16f, PitchProps.Snow);
        }

        // stopnie, podest, poręcze i daszek
        for (int i = 0; i < 3; i++) b.Slab(-2.5f, 2.5f, 0f, StepH * (i + 1), z1, -11.35f - 0.32f * i, i == 1 ? new Color("a9a69c") : PitchProps.Concrete);
        foreach (float s2 in new[] { -1f, 1f })
        {
            b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(s2 * 2.2f, 0.06f, -11.5f), V(1.1f, 0.34f, 0.8f)));
            b.Tube(b.RoundM, V(s2 * 2.15f, FloorY, -12.15f), V(s2 * 2.15f, 3.42f, -12.15f), 0.075f, MeshKit.Mat(Palette.WallUpper));
            b.Tube(V(s2 * 1.75f, 0.9f, -11.3f), V(s2 * 1.75f, FloorY + 0.9f, -12.3f), 0.022f, PitchProps.Steel);
            b.Tube(V(s2 * 1.75f, 0f, -11.3f), V(s2 * 1.75f, 0.9f, -11.3f), 0.022f, PitchProps.Steel);
            b.Tube(V(s2 * 1.75f, FloorY, -12.3f), V(s2 * 1.75f, FloorY + 0.9f, -12.3f), 0.022f, PitchProps.Steel);
        }
        b.Slab(-2.7f, 2.7f, 3.40f, 3.62f, z1, -11.85f, PitchProps.Concrete);
        b.Slab(-2.72f, 2.72f, 3.62f, 3.82f, z1, -11.80f, PitchProps.Snow);
        for (int i = 0; i < 13; i++)                                                                                           // sople
        {
            float len = 0.10f + 0.22f * ((i * 7 % 5) / 4f);
            b.Put(b.RoundM, MeshKit.Mat(new Color("cfe6f2"), 0.1f), ClassroomProps.Xf(V(-2.55f + i * 0.425f, 3.40f - len * 0.5f, -11.87f), V(0.028f, len, 0.028f)), false);
        }

        // w środku ciepły korytarz
        b.Box(V(2f * gap, doorTop - FloorY, 0.02f), MeshKit.Mat(new Color("e8b765"), 0.8f, 0f, 0.55f), V(0f, (doorTop + FloorY) * 0.5f, z0 + 0.12f), default, false);
        b.Slab(-0.75f, -0.15f, FloorY, FloorY + 1.95f, z0 + 0.12f, z0 + 0.15f, new Color("8a5a33"), false);
        b.Slab(0.30f, 0.95f, FloorY + 0.9f, FloorY + 1.6f, z0 + 0.12f, z0 + 0.15f, new Color("c98a4b"), false);
        foreach (float x in new[] { -gap, gap }) b.Slab(x - 0.06f, x + 0.06f, FloorY, doorTop, z1 - 0.12f, z1 + 0.05f, Frame);
        b.Slab(-gap - 0.06f, gap + 0.06f, doorTop - 0.10f, doorTop + 0.05f, z1 - 0.12f, z1 + 0.05f, Frame);

        // stojak na rowery: jeden rower pod śniegiem i jedno samotne koło
        b.At(V(-5.9f, 0f, -9.6f), 10f);
        for (int i = 0; i < 6; i++)
        {
            float x = i * 0.42f - 1.05f;
            b.Tube(V(x, 0f, -0.28f), V(x, 0.72f, -0.28f), 0.018f, PitchProps.Steel);
            b.Tube(V(x, 0f, 0.28f), V(x, 0.72f, 0.28f), 0.018f, PitchProps.Steel);
            b.Tube(V(x, 0.72f, -0.28f), V(x, 0.72f, 0.28f), 0.018f, PitchProps.Steel);
        }
        b.Tube(V(-1.15f, 0.04f, -0.28f), V(1.15f, 0.04f, -0.28f), 0.022f, PitchProps.Steel);
        b.Tube(V(-1.15f, 0.04f, 0.28f), V(1.15f, 0.04f, 0.28f), 0.022f, PitchProps.Steel);
        Bike(b);

        var rot = new Color("c43a2c");
        ClassroomProps.Text(root, "UCZELNI", 1.9f, rot, V(-1.1f, 14.75f, z1 - 0.1f), Vector3.Zero).Shaded = true;
        ClassroomProps.Text(root, "A", 1.9f, rot, V(3.75f, 14.30f, z1 - 0.05f), V(0f, 0f, -27f)).Shaded = true;
        ClassroomProps.Text(root, "WYDZIAŁ NAUK ŚCISŁYCH", 0.36f, new Color("3b2a1c"), V(0f, 4.60f, z1 + 0.02f), Vector3.Zero).Shaded = true;
        ClassroomProps.Text(root, "i przybliżonych", 0.27f, new Color("6b4a30"), V(0f, 4.22f, z1 + 0.02f), Vector3.Zero).Shaded = true;

        var p = new Portal
        {
            DoorL = Leaf(root, -1f, gap, doorTop, z1), DoorR = Leaf(root, 1f, gap, doorTop, z1),
            Hall = new OmniLight3D { Name = "Hol", Position = V(0f, 2.1f, z1 + 0.5f), OmniRange = 4.2f, LightColor = new Color("ffcf87"), LightEnergy = 0.5f, ShadowEnabled = false },
        };
        root.AddChild(p.Hall);
        Clock(b, root, p);
        return p;
    }

    static Node3D Leaf(Node3D root, float side, float gap, float top, float z)
    {
        var d = MeshKit.Pivot(root, V(side * (gap - 0.06f), FloorY, z - 0.03f), side < 0f ? "DrzwiL" : "DrzwiP");
        float w = gap - 0.075f, h = top - FloorY - 0.11f, x = -side * w * 0.5f;
        var b = new ClassroomProps.Batch();
        foreach (float e in new[] { 0.055f, w - 0.055f }) b.Box(V(0.11f, h, 0.05f), Frame, V(-side * e, h * 0.5f, 0f));
        foreach (var (y, t) in new[] { (0.16f, 0.32f), (1.02f, 0.10f), (h - 0.06f, 0.12f) }) b.Box(V(w, t, 0.05f), Frame, V(x, y, 0f));
        b.Box(V(w - 0.2f, h - 0.4f, 0.012f), MeshKit.Mat(new Color("f2cd8b"), 0.2f, 0f, 0.35f), V(x, h * 0.5f + 0.1f, 0f), default, false);
        b.Tube(b.RoundM, V(-side * (w - 0.075f), 0.85f, 0.065f), V(-side * (w - 0.075f), 1.32f, 0.065f), 0.013f, MeshKit.Mat(new Color("d5b25a"), 0.3f, 0.5f));
        if (side > 0f)
        {
            b.Box(V(0.40f, 0.30f, 0.004f), Palette.Paper, V(x, 1.62f, 0.030f), V(0f, 0f, 2f), false);
            ClassroomProps.Text(d, "Otworzyć", 0.066f, Palette.Ink, V(x, 1.685f, 0.034f), V(0f, 0f, 2f)).Shaded = true;
            ClassroomProps.Text(d, "PRZED", 0.080f, Palette.Red, V(x, 1.620f, 0.034f), V(0f, 0f, 2f)).Shaded = true;
            ClassroomProps.Text(d, "wejściem", 0.066f, Palette.Ink, V(x, 1.550f, 0.034f), V(0f, 0f, 2f)).Shaded = true;
        }
        b.Flush(d);
        return d;
    }

    static void Clock(ClassroomProps.Batch b, Node3D root, Portal p)
    {
        b.At(V(0f, ClockY, PortalZ));
        b.Round(V(2f * ClockR + 0.20f, 0.10f, 2f * ClockR + 0.20f), new Color("3a3f45"), V(0f, 0f, 0.05f), V(90f, 0f, 0f));
        b.Put(b.RoundM, MeshKit.Mat(new Color("f7f3e6"), 0.6f, 0f, 0.12f), ClassroomProps.Xf(V(0f, 0f, 0.105f), V(2f * ClockR, 0.02f, 2f * ClockR), V(90f, 0f, 0f)), false);
        for (int i = 0; i < 60; i++)
        {
            float a = i * Mathf.Tau / 60f, len = i % 15 == 0 ? 0.17f : i % 5 == 0 ? 0.12f : 0.045f, w = i % 5 == 0 ? 0.036f : 0.012f;
            b.Box(V(w, len, 0.01f), Palette.Ink, V(Mathf.Sin(a), Mathf.Cos(a), 0f) * (ClockR - 0.05f - len * 0.5f) + V(0f, 0f, 0.118f), V(0f, 0f, -Mathf.RadToDeg(a)), false);
        }
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0f, ClockR + 0.07f, 0.09f), V(0.90f, 0.15f, 0.24f)));
        Node3D Hand(float len, float w, float z, string name)
        {
            var h = MeshKit.Pivot(root, V(0f, ClockY, PortalZ + z), name);
            MeshKit.Box(h, V(w, len, 0.012f), Palette.Ink, V(0f, len * 0.5f - 0.08f, 0f));
            return h;
        }
        p.Hour = Hand(0.50f, 0.062f, 0.130f, "Godzina");
        p.Minute = Hand(0.74f, 0.040f, 0.145f, "Minuta");
        b.Round(V(0.09f, 0.03f, 0.09f), Palette.Red, V(0f, 0f, 0.160f), V(90f, 0f, 0f), false);
    }

    static void Bike(ClassroomProps.Batch b)
    {
        var frame = new Color("3f7f7a");
        var o = b.Origin;
        void Hoop(Vector3 c, float r)
        {
            const int n = 22;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.Tau / n, a2 = (i + 1) * Mathf.Tau / n;
                b.Tube(c + V(0f, Mathf.Cos(a), Mathf.Sin(a)) * r, c + V(0f, Mathf.Cos(a2), Mathf.Sin(a2)) * r, 0.014f, Black);
                if (i % 2 == 0) b.Tube(c, c + V(0f, Mathf.Cos(a), Mathf.Sin(a)) * r, 0.0025f, PitchProps.Steel, false);
            }
        }
        const float x = -0.84f;
        Hoop(V(x, 0.33f, -0.10f), 0.32f);
        Hoop(V(x, 0.33f, 0.95f), 0.32f);
        b.Tube(V(x, 0.33f, 0.95f), V(x, 0.80f, 0.68f), 0.016f, frame);
        b.Tube(V(x, 0.30f, 0.48f), V(x, 0.80f, 0.68f), 0.018f, frame);
        b.Tube(V(x, 0.30f, 0.48f), V(x, 0.33f, 0.95f), 0.014f, frame);
        b.Tube(V(x, 0.74f, 0.66f), V(x, 0.80f, 0.12f), 0.018f, frame);
        b.Tube(V(x, 0.30f, 0.48f), V(x, 0.74f, 0.10f), 0.020f, frame);
        b.Tube(V(x, 0.33f, -0.10f), V(x, 0.95f, 0.13f), 0.016f, frame);
        b.Tube(V(x - 0.25f, 0.98f, 0.16f), V(x + 0.25f, 0.98f, 0.16f), 0.014f, Black);
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(x, 0.90f, 0.70f), V(0.20f, 0.17f, 0.32f)));                      // siodełko pod czapą
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(x, 1.01f, 0.16f), V(0.50f, 0.07f, 0.09f)));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(x, 0.80f, 0.38f), V(0.07f, 0.06f, 0.50f)));
        // po drugim rowerze zostało przypięte koło
        Hoop(V(0.42f, 0.33f, 0.02f), 0.32f);
        b.Tube(V(0.42f, 0.45f, -0.28f), V(0.42f, 0.55f, -0.24f), 0.030f, Palette.Clothes[2]);
        b.Origin = o;
    }

    // ================= aleja =================

    /// Bloki, drzewa, latarnie, auta pod śniegiem, zaspy wzdłuż alei i ta jedna na placu.
    public static void Alley(ClassroomProps.Batch b, PitchProps.Sheets s, Node3D root)
    {
        PitchProps.Block(s, b, V(31f, 0f, 24f), -90f, V(34f, 16.1f, 11f), new Color("f2e2bd"), 0f, true);
        PitchProps.Block(s, b, V(38f, 0f, 68f), -82f, V(27f, 32.6f, 12f), new Color("f3efe2"), 1f, true);
        PitchProps.Block(s, b, V(-31f, 0f, 38f), 90f, V(33f, 16.1f, 11f), new Color("f0cdb4"), 2f, true);
        PitchProps.Block(s, b, V(-40f, 0f, 82f), 84f, V(27f, 32.6f, 12f), new Color("e4ebee"), 3f, true);
        PitchProps.Block(s, b, V(12f, 0f, 124f), 180f, V(33f, 16.1f, 11f), new Color("f4e6c8"), 1f, true);
        PitchProps.Block(s, b, V(-27f, 0f, 118f), 160f, V(27f, 16.1f, 11f), new Color("f2e2bd"), 2f, true);

        var r = new Random(21);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        var twig = new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 1 };
        var bark = MeshKit.Mat(new Color("5a4a40"));
        var none = new ClassroomProps.Batch();                // drzewa z miejsca po sklepie: losują się jak zawsze, ale nikt ich nie sadzi
        for (int i = 0; i < 12; i++)
            foreach (float side in new[] { -1f, 1f })
            {
                float z = 13f + i * 8.4f + (side > 0f ? 4.2f : 0f) + R(-0.6f, 0.6f), k = R(0.85f, 1.12f);
                var t = side < 0f && Mathf.Abs(z - YardShop.Z) < 12f ? none : b;
                t.At(V(side * R(4.5f, 5.0f), 0f, z), R(0f, 360f));
                t.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(Vector3.Zero, V(1.4f, 0.30f, 1.4f)), false);
                PitchProps.Branch(t, twig, bark, Vector3.Zero, V(0.04f, 1f, 0.03f).Normalized(), 2.5f * k, 0.15f * k, 4, side < 0f, r);
            }
        foreach (var (x, z, k) in new[] { (-10.5f, 2f, 1.15f), (11.5f, 1f, 1.1f), (-14f, -7f, 1f), (13.5f, -9f, 0.95f) })
        {
            b.At(V(x, 0f, z), R(0f, 360f));
            b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(Vector3.Zero, V(1.8f, 0.4f, 1.8f)), false);
            PitchProps.Branch(b, twig, bark, Vector3.Zero, V(-0.03f, 1f, 0.05f).Normalized(), 2.8f * k, 0.17f * k, 4, true, r);
        }

        b.At(Vector3.Zero);
        for (float z = 8.6f; z < 112f; z += R(0.9f, 1.7f))
        {
            // przy dojściu do sklepu odśnieżone
            PitchProps.Heap(Mathf.Abs(z - YardShop.Z) < 2.2f ? none : b, V(-2.65f - R(0f, 0.35f), 0f, z), R(0.9f, 1.4f), R(0.26f, 0.62f), R(1.2f, 2.3f));
            PitchProps.Heap(b, V(2.65f + R(0f, 0.35f), 0f, z + R(-0.4f, 0.4f)), R(0.9f, 1.4f), R(0.26f, 0.62f), R(1.2f, 2.3f));
        }
        for (float z = 7.5f; z > -10.5f; z -= R(1.0f, 1.8f))
            foreach (float side in new[] { -1f, 1f }) PitchProps.Heap(b, V(side * (8.9f + R(0f, 0.5f)), 0f, z), R(1.1f, 1.8f), R(0.35f, 0.8f), R(1.4f, 2.4f));
        for (float x = 3.4f; x < 8.6f; x += R(1.0f, 1.6f))
            foreach (float side in new[] { -1f, 1f }) PitchProps.Heap(b, V(side * x, 0f, 8.7f + R(0f, 0.4f)), R(1.2f, 1.9f), R(0.3f, 0.6f), R(0.9f, 1.4f));
        for (float x = 4.2f; x < 22f; x += R(1.4f, 2.4f))
            foreach (float side in new[] { -1f, 1f }) PitchProps.Heap(b, V(side * x, 0f, FrontZ + R(0.3f, 0.6f)), R(1.8f, 2.8f), R(0.3f, 0.6f), R(0.9f, 1.4f));

        for (int i = 0; i < 6; i++) Lamp(b, V(i % 2 == 0 ? 3.55f : -3.55f, 0f, 9.5f + i * 17f), i % 2 == 0 ? -1f : 1f);
        for (int i = 0; i < 9; i++) Car(b, V(8.7f, 0f, 17f + i * 6.4f + R(-0.4f, 0.4f)), R(-3f, 3f), Palette.Clothes[(i * 3 + 2) % Palette.Clothes.Length], i % 4 == 1);
        Bench(b, V(-3.75f, 0f, 56f), 90f);
        Bench(b, V(-6.2f, 0f, 2.6f), 60f);
        Bin(b, V(-3.7f, 0f, 53.6f));

        // zaspa, do której prowadzi ślizgawka
        b.At(HeapAt);
        foreach (var (p, d) in new[]
        {
            (V(0f, 0f, 0f), V(3.1f, 2.36f, 2.7f)), (V(1.0f, 0f, 0.35f), V(2.3f, 1.7f, 2.1f)), (V(-0.75f, 0f, -0.65f), V(1.9f, 1.35f, 1.7f)), (V(0.35f, 0f, 1.05f), V(2.3f, 1.1f, 1.5f)),
            (V(-0.95f, 0f, 0.55f), V(1.4f, 0.75f, 1.3f)), (V(1.7f, 0f, -0.7f), V(1.9f, 1.0f, 1.7f)),
        }) b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(p, d));
        for (int i = 0; i < 26; i++)
        {
            float a = R(0f, Mathf.Tau), d = R(1.3f, 2.5f);
            b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(Mathf.Cos(a) * d, 0.03f, Mathf.Sin(a) * d * 0.85f), Vector3.One * R(0.08f, 0.24f)));
        }

        // tabliczka
        b.At(SignAt, SignYaw);
        b.Tube(b.RoundM, V(0f, 0f, 0f), V(0f, SignY + 0.52f, 0f), 0.030f, MeshKit.Mat(PitchProps.Steel, 0.5f, 0.4f));
        b.Box(V(1.30f, 0.90f, 0.025f), new Color("f6f2e6"), V(0f, SignY, 0.040f));
        b.Box(V(1.36f, 0.96f, 0.018f), new Color("c43a2c"), V(0f, SignY, 0.032f));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0.20f, SignY + 0.485f, 0.035f), V(0.85f, 0.10f, 0.12f)));
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(SignYaw));
        void Line(string t, float h, Color c, float y) => ClassroomProps.Text(root, t, h, c, SignAt + turn * V(0f, SignY + y, 0.056f), V(0f, SignYaw, 0f)).Shaded = true;
        Line("ZAKAZ", 0.24f, new Color("b2281d"), 0.265f);
        Line("PARKOWANIA", 0.165f, Palette.Ink, 0.075f);
        Line("HULAJNÓG", 0.200f, Palette.Ink, -0.115f);
        Line("zaspa to też parking", 0.105f, new Color("6b4a30"), -0.315f);
    }

    static void Lamp(ClassroomProps.Batch b, Vector3 at, float to)
    {
        b.At(at);
        b.Round(V(0.24f, 0.5f, 0.24f), PitchProps.Dark, V(0f, 0.25f, 0f));
        b.Tube(b.RoundM, V(0f, 0f, 0f), V(0f, 4.6f, 0f), 0.05f, MeshKit.Mat(PitchProps.Dark, 0.6f));
        b.Tube(b.RoundM, V(0f, 4.55f, 0f), V(to * 0.8f, 4.85f, 0f), 0.035f, MeshKit.Mat(PitchProps.Dark, 0.6f));
        b.Box(V(0.60f, 0.10f, 0.26f), PitchProps.Dark, V(to * 1.0f, 4.86f, 0f));
        b.Box(V(0.50f, 0.03f, 0.20f), new Color("dfe6ea"), V(to * 1.0f, 4.80f, 0f), default, false);
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(to * 1.0f, 4.92f, 0f), V(0.62f, 0.14f, 0.28f)));
    }

    static void Bench(ClassroomProps.Batch b, Vector3 at, float yaw)
    {
        b.At(at, yaw);
        foreach (float x in new[] { -0.7f, 0.7f }) b.Box(V(0.08f, 0.44f, 0.42f), PitchProps.Concrete, V(x, 0.22f, 0f));
        for (int i = 0; i < 4; i++) b.Box(V(1.8f, 0.04f, 0.09f), Palette.Wood, V(0f, 0.46f, -0.165f + i * 0.11f));
        for (int i = 0; i < 3; i++) b.Box(V(1.8f, 0.09f, 0.035f), Palette.Wood, V(0f, 0.62f + i * 0.13f, -0.24f - 0.03f * i), V(-12f, 0f, 0f));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0.1f, 0.48f, 0f), V(1.7f, 0.20f, 0.44f)));
    }

    static void Bin(ClassroomProps.Batch b, Vector3 at)
    {
        b.At(at);
        b.Round(V(0.40f, 0.72f, 0.40f), new Color("4b6b57"), V(0f, 0.40f, 0f));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0f, 0.76f, 0f), V(0.42f, 0.24f, 0.42f)));
    }

    /// Auto pod śniegiem, bokiem do alei. small: krótsze, z pudełkowatym tyłem.
    static void Car(ClassroomProps.Batch b, Vector3 at, float yaw, Color c, bool small)
    {
        float len = small ? 3.1f : 4.0f, w = small ? 1.4f : 1.65f;
        b.At(at, yaw);
        StandardMaterial3D paint = MeshKit.Mat(c.Darkened(0.12f), 0.55f), glass = MeshKit.Mat(new Color("31404d"), 0.15f, 0.2f);
        b.Box(V(w, 0.50f, len), paint, V(0f, 0.55f, 0f));
        foreach (float e in new[] { -1f, 1f })
        {
            b.Tube(b.RoundM, V(-w * 0.5f, 0.60f, e * len * 0.5f), V(w * 0.5f, 0.60f, e * len * 0.5f), 0.20f, paint);
            b.Tube(b.RoundM, V(-w * 0.52f, 0.40f, e * (len * 0.5f + 0.14f)), V(w * 0.52f, 0.40f, e * (len * 0.5f + 0.14f)), 0.075f, MeshKit.Mat(PitchProps.Dark, 0.7f));
        }
        b.Box(V(w * 0.90f, 0.48f, len * 0.50f), glass, V(0f, 1.02f, len * 0.06f));
        foreach (float z in new[] { -0.19f, 0.06f, 0.31f }) b.Box(V(w * 0.915f, 0.48f, 0.07f), paint, V(0f, 1.02f, len * z));
        b.Box(V(w * 0.90f, 0.06f, len * 0.50f), paint, V(0f, 1.28f, len * 0.06f));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0f, 1.30f, len * 0.06f), V(w * 0.98f, 0.34f, len * 0.56f)));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0f, 0.80f, -len * 0.36f), V(w * 0.95f, 0.18f, len * 0.30f)));
        foreach (float z in new[] { -0.31f, 0.31f })
            foreach (float x in new[] { -1f, 1f })
            {
                b.Round(V(0.62f, 0.20f, 0.62f), Black, V(x * (w * 0.5f - 0.06f), 0.31f, z * len), V(0f, 0f, 90f));
                b.Round(V(0.34f, 0.21f, 0.34f), PitchProps.Steel, V(x * (w * 0.5f - 0.05f), 0.31f, z * len), V(0f, 0f, 90f), false);
            }
        foreach (float x in new[] { -1f, 1f }) b.Round(V(0.17f, 0.05f, 0.17f), new Color("f3eeda"), V(x * w * 0.36f, 0.62f, -len * 0.5f - 0.19f), V(90f, 0f, 0f), false);
        PitchProps.Heap(b, V(-w * 0.62f, 0f, 0f), 0.7f, 0.45f, len * 1.05f);
    }
}
