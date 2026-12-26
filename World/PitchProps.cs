using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Rekwizyty, siatki i shadery orlika. Wszystko powstaje raz, w Pitch.Build().
public static class PitchProps
{
    // Linie boiska w metrach, te same liczby są w TurfCode. Murawa sięga dalej, bo trener stoi tuż za linią boczną.
    public const float SideX = 7.2f, FenceX = 11.2f, FenceNear = 7.6f, FenceFar = -33.2f, FenceH = 4f, StopH = 6f;
    public const float PostR = 0.05f;

    public static readonly Color Snow = new("dde5ee"), FenceGreen = new("3d7a58"), Steel = new("aab4ba"), Concrete = new("b9b6ac");
    internal static readonly Color Dark = new("2b3138"), SeatBlue = new("3f7fb5"), Bark = new("5a4a40");

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    // ================= shadery =================

    internal const string Noise = @"
float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
";

    /// Kolor murawy w punkcie p (x i z świata), gdy piksel ma f metrów. Wspólny dla podłoża i dla kępek trawy.
    const string TurfCode = Noise + @"
const float SIDE = 7.2;
const float MID = -13.0;
const float HALF_L = 17.0;
const float LINE = 0.11;
const vec3 SNOW = vec3(0.68, 0.74, 0.82);

// Jaką część piksela zakrywa pas szerokości w, którego środek leży d metrów stąd.
float cover(float d, float w, float f) {
	return clamp(0.5 * (w + f) - abs(d), 0.0, min(w, f)) / f;
}

float lines(vec2 p, vec2 f) {
	vec2 q = vec2(abs(p.x), HALF_L - abs(p.y - MID)); // x: od osi boiska, y: w głąb od bliższej bramki
	float e = 0.5 * LINE;
	float in_x = step(q.x, SIDE + e);
	float in_y = step(-e, q.y);
	float m = cover(q.x - SIDE, LINE, f.x) * in_y;
	m = max(m, cover(q.y, LINE, f.y) * in_x);
	m = max(m, cover(p.y - MID, LINE, f.y) * in_x);
	float r = length(vec2(p.x, p.y - MID));
	float fr = mix(f.x, f.y, abs(p.y - MID) / max(r, 0.01));
	m = max(m, cover(r - 3.0, LINE, fr));
	m = max(m, cover(r, 0.3, fr));
	m = max(m, cover(q.x - 5.0, LINE, f.x) * in_y * step(q.y, 6.5 + e));
	m = max(m, cover(q.y - 6.5, LINE, f.y) * step(q.x, 5.0 + e));
	m = max(m, cover(length(vec2(q.x, q.y - 5.0)), 0.24, f.y));
	return m;
}

vec3 turf(vec2 p, vec2 f) {
	float tri = abs(fract((p.y - MID) / 6.8) - 0.5) * 2.0;
	float e = max(0.02, f.y / 3.4);
	vec3 c = mix(vec3(0.060, 0.185, 0.042), vec3(0.100, 0.270, 0.058), smoothstep(0.5 - e, 0.5 + e, tri));
	c *= 0.88 + 0.24 * noise(p * 0.45);
	c = mix(c, vec3(0.74, 0.78, 0.74), lines(p, f) * (0.80 + 0.18 * noise(p * 5.0)));
	// Resztki śniegu tam, gdzie nikt nie biega.
	float rim = max(abs(p.x) - 8.7, max(p.y - 6.0, -31.4 - p.y));
	return mix(c, SNOW, smoothstep(0.62, 0.86, rim + 0.75 * noise(p * 1.7)));
}
";

    const string TurfShader = "shader_type spatial;\n" + TurfCode + @"
varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	vec2 f = fwidth(at) + 0.0005;
	vec3 c = turf(at, f);
	float fine = clamp(1.3 - 22.0 * max(f.x, f.y), 0.0, 1.0); // z daleka źdźbła zlewają się w jeden kolor
	float blades = 0.6 * noise(at * vec2(83.0, 37.0)) + 0.4 * noise(at * vec2(29.0, 61.0));
	ALBEDO = c * (1.0 + (blades - 0.5) * 0.7 * fine);
	ROUGHNESS = 0.95;
	SPECULAR = 0.15;
}
";

    const string TuftShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + TurfCode + @"
varying flat vec3 tone;

void vertex() {
	vec2 at = MODEL_MATRIX[3].xz;
	tone = turf(at, vec2(0.03)) * (0.85 + 0.3 * hash(at * 7.0));
}

void fragment() {
	ALBEDO = tone * mix(0.75, 1.40, UV.y);
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz); // świeci tak samo jak murawa pod spodem
	ROUGHNESS = 0.95;
	SPECULAR = 0.1;
}
";

    const string GroundShader = "shader_type spatial;\n" + Noise + @"
varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	float n = 0.62 * noise(at * 0.17) + 0.38 * noise(at * 0.8);
	vec3 grass = mix(vec3(0.17, 0.16, 0.065), vec3(0.115, 0.15, 0.05), noise(at * 0.5)) * (0.75 + 0.5 * noise(at * 5.0));
	vec3 snow = vec3(0.68, 0.74, 0.82) * (0.93 + 0.09 * noise(at * 2.3));
	ALBEDO = mix(grass, snow, smoothstep(0.36, 0.46, n));
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
}
";

    /// Siatka z oczkami: bramki (kwadraty) i płot (romby). UV w metrach, UV2.x = luz (0 przy ramie, 1 w środku płachty).
    const string NetShader = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec3 tint : source_color = vec3(1.0);
uniform float cell = 0.12;
uniform float wire = 0.006;
uniform float slant = 0.0;
uniform float wind = 0.0;
uniform float phase = 0.0;
uniform float push = 0.0; // o ile metrów piłka wypycha siatkę
uniform vec3 hit = vec3(0.0, 1.0, 1.1);

void vertex() {
	float loose = UV2.x;
	vec3 d = VERTEX - hit;
	float bump = exp(-dot(d, d) * 1.7) * sqrt(loose) * push;
	float wave = 0.6 * sin(1.9 * VERTEX.x + 1.3 * VERTEX.y + 1.7 * phase) + 0.4 * sin(3.7 * VERTEX.x - 2.6 * VERTEX.y + 4.1 * VERTEX.z + 2.9 * phase);
	VERTEX += NORMAL * wave * wind * loose + vec3(0.0, 0.12, 1.0) * bump;
}

void fragment() {
	vec2 p = mix(UV, vec2(UV.x + UV.y, UV.x - UV.y) * 0.7071, slant);
	vec2 f = fwidth(p) + 0.0001;
	vec2 d = abs(fract(p / cell - 0.5) - 0.5) * cell;
	vec2 c = clamp(0.5 * (vec2(wire) + f) - d, vec2(0.0), min(vec2(wire), f)) / f;
	c = mix(c, vec2(wire / cell), smoothstep(vec2(0.35), vec2(0.9), f / cell)); // z daleka zostaje sama mgiełka
	ALBEDO = tint;
	ALPHA = 1.0 - (1.0 - c.x) * (1.0 - c.y);
}
";

    /// Elewacja: UV w metrach od lewego dolnego rogu, UV2 = (numer koloru dodatku, wysokość ściany), COLOR = tynk.
    /// Od 10 w górę to ściana szczytowa bez okien, od 20 budynek uczelni.
    const string FacadeShader = "shader_type spatial;\n" + Noise + @"
varying flat vec2 kind;

vec3 accent(float i) {
	if (i < 0.5) return vec3(0.86, 0.36, 0.14);
	if (i < 1.5) return vec3(0.90, 0.60, 0.13);
	if (i < 2.5) return vec3(0.24, 0.50, 0.30);
	return vec3(0.16, 0.40, 0.60);
}

// Jaką część piksela zakrywa prostokąt.
float rect(vec2 p, vec2 lo, vec2 hi, vec2 f) {
	vec2 a = clamp((p - lo) / f + 0.5, vec2(0.0), vec2(1.0)) * clamp((hi - p) / f + 0.5, vec2(0.0), vec2(1.0));
	return a.x * a.y;
}

void vertex() {
	kind = UV2;
}

void fragment() {
	vec2 f = fwidth(UV) + 0.0005;
	float style = floor(kind.x / 10.0 + 0.01);
	vec3 acc = accent(kind.x - 10.0 * style);
	vec3 plaster = pow(COLOR.rgb, vec3(2.2)) * 0.78;
	vec3 c = plaster;
	float glass = 0.0;
	if (style > 0.5 && style < 1.5) {
		// Pasteloza: tęcza przez całą ścianę szczytową.
		float r = length(UV - vec2(0.0, 0.25 * kind.y)) / kind.y;
		float fr = f.y / kind.y;
		c = mix(c, acc, clamp((r - 0.34) / fr + 0.5, 0.0, 1.0));
		c = mix(c, mix(acc, vec3(0.9), 0.45), clamp((r - 0.46) / fr + 0.5, 0.0, 1.0));
		c = mix(c, plaster, clamp((r - 0.58) / fr + 0.5, 0.0, 1.0));
	} else {
		bool uni = style > 1.5;
		vec2 cell = uni ? vec2(3.0, 3.7) : vec2(3.0, 2.8);
		float base = uni ? 0.6 : 1.1;
		vec2 g = vec2(UV.x, UV.y - base) / cell;
		vec2 id = floor(g);
		vec2 q = fract(g) * cell;
		float h = hash(id + kind.y);
		float h2 = hash(id * 1.7 + 3.1);
		float col = mod(id.x, 4.0);
		float body = step(0.0, id.y) * step(UV.y, kind.y - 0.5);
		if (uni) {
			c = mix(c, vec3(0.17, 0.27, 0.16), rect(UV, vec2(-1.0), vec2(999.0, base + 0.75), f));
			c = mix(c, c * 0.8, rect(q, vec2(-1.0, 0.0), vec2(9.0, 0.16), f) * body);
		} else {
			c = mix(c, acc, body * step(0.5, col) * step(col, 1.5));
			c = mix(c, vec3(0.42, 0.41, 0.39), rect(UV, vec2(-1.0), vec2(999.0, base), f));
			c *= 1.0 - 0.22 * body * max(rect(q, vec2(-0.05), vec2(0.05, 9.0), f), rect(q, vec2(-0.05), vec2(9.0, 0.05), f));
		}
		vec2 lo = uni ? vec2(0.35, 0.95) : vec2(0.55, 0.85);
		vec2 hi = uni ? vec2(2.65, 3.05) : vec2(2.45, 2.25);
		if (!uni && col > 1.5 && col < 2.5) {
			// Loggia: ciemna wnęka, drzwi balkonowe i kolorowa balustrada.
			c = mix(c, plaster * 0.42, body * rect(q, vec2(0.15, 0.1), vec2(2.85, 2.5), f));
			lo = vec2(0.6, 0.3);
			hi = vec2(2.3, 2.2);
		}
		float frame = rect(q, lo, hi, f) * body;
		float mid = 0.5 * (lo.x + hi.x);
		float pane = max(rect(q, lo + 0.09, vec2(mid - 0.045, hi.y - 0.09), f), rect(q, vec2(mid + 0.045, lo.y + 0.09), hi - 0.09, f)) * body;
		c = mix(c, vec3(0.83, 0.82, 0.78), frame);
		// Szyba: odbite niebo, u jednych firanka, u innych światło.
		float up = (q.y - lo.y) / (hi.y - lo.y);
		vec3 inside = mix(vec3(0.035, 0.055, 0.085), vec3(0.20, 0.33, 0.50), clamp(0.25 + 0.9 * up * h2, 0.0, 1.0));
		vec3 cloth = h2 < 0.5 ? vec3(0.62, 0.60, 0.55) : mix(acc, vec3(0.5), 0.4);
		inside = mix(inside, cloth, step(0.45, h) * smoothstep(1.0 - 1.4 * h2 - 0.05, 1.0 - 1.4 * h2 + 0.05, up) * 0.8);
		inside = mix(inside, vec3(1.0, 0.72, 0.32), step(0.93, h));
		c = mix(c, inside * 0.72, pane);
		glass = pane;
		if (!uni && col > 1.5 && col < 2.5) {
			float rail = rect(q, vec2(0.1, 0.08), vec2(2.9, 1.12), f) * body;
			c = mix(c, mix(acc, vec3(0.75), 0.25), rail);
			glass *= 1.0 - rail;
		}
	}
	ALBEDO = c;
	ROUGHNESS = mix(0.92, 0.2, glass);
	SPECULAR = mix(0.2, 0.5, glass);
}
";

    const string SkyShader = "shader_type sky;\n" + Noise + @"
uniform vec3 zenith : source_color = vec3(0.26, 0.50, 0.80);
uniform vec3 horizon : source_color = vec3(0.77, 0.88, 0.95);
uniform vec3 ground : source_color = vec3(0.86, 0.90, 0.95);
uniform vec3 to_sun = vec3(-0.6, 0.4, 0.6);

float clouds(vec2 p) {
	return 0.50 * noise(p) + 0.25 * noise(p * 2.3 + 5.2) + 0.15 * noise(p * 5.1 + 9.7) + 0.10 * noise(p * 11.3 + 2.4);
}

void sky() {
	vec3 d = EYEDIR;
	float h = max(d.y, 0.0);
	vec3 s = normalize(to_sun);
	vec3 c = mix(horizon, zenith, 1.0 - exp(-3.4 * h));
	c += vec3(1.0, 0.86, 0.62) * (0.22 * pow(max(dot(d, s), 0.0), 6.0) + 6.0 * smoothstep(0.9993, 0.9997, dot(d, s)));
	// Płaskie, puchate obłoki: jaśniejsze od strony słońca, chłodne od spodu.
	vec2 p = d.xz * 1.5 / (h + 0.22) + vec2(3.0, 1.0);
	float n = clouds(p);
	float body = smoothstep(0.545, 0.635, n) * smoothstep(0.03, 0.16, h);
	float lit = clamp(0.62 + 3.2 * (n - clouds(p + 0.16 * normalize(s.xz))), 0.0, 1.0);
	c = mix(c, mix(vec3(0.55, 0.65, 0.78), vec3(1.02, 1.0, 0.96), lit), 0.94 * body);
	// Las na horyzoncie domyka widok tam, gdzie kończy się osiedle.
	float a = atan(d.x, -d.z);
	float rim = 0.020 + 0.022 * noise(vec2(a * 9.0, 1.0)) + 0.012 * noise(vec2(a * 55.0, 4.0)) + 0.006 * noise(vec2(a * 190.0, 8.0));
	c = mix(c, mix(vec3(0.33, 0.40, 0.47), vec3(0.42, 0.50, 0.58), noise(vec2(a * 30.0, h * 60.0))), 1.0 - smoothstep(rim - 0.002, rim + 0.002, d.y));
	COLOR = mix(ground, c, smoothstep(-0.012, 0.004, d.y));
}
";

    internal static ShaderMaterial Shade(string code) => new() { Shader = new Shader { Code = code } };

    public static ShaderMaterial TurfMaterial() => Shade(TurfShader);
    internal static ShaderMaterial FacadeMaterial() => Shade(FacadeShader);
    public static ShaderMaterial GroundMaterial() => Shade(GroundShader);

    public static ShaderMaterial SkyMaterial(Vector3 toSun)
    {
        var m = Shade(SkyShader);
        m.SetShaderParameter("to_sun", toSun);
        return m;
    }

    /// order: przezroczyste rzeczy rysują się od najmniejszej liczby, dym ma 0, więc zawsze jest przed siatkami.
    public static ShaderMaterial NetMaterial(Color tint, float cell, float wire, bool slant, float wind, int order)
    {
        var m = Shade(NetShader);
        m.SetShaderParameter("tint", tint);
        m.SetShaderParameter("cell", cell);
        m.SetShaderParameter("wire", wire);
        m.SetShaderParameter("slant", slant ? 1f : 0f);
        m.SetShaderParameter("wind", wind);
        m.RenderPriority = order;
        return m;
    }

    // ================= płaty =================

    /// Zbiera czworokątne płaty w jedną siatkę z UV w metrach.
    public sealed class Sheets
    {
        readonly List<Vector3> _v = new(), _n = new();
        readonly List<Vector2> _uv = new(), _uv2 = new();
        readonly List<Color> _c = new();
        readonly List<int> _i = new();

        /// Rogi widziane z przodu: lewy dolny, prawy dolny, lewy górny, prawy górny. slack: UV2.x to luz siatki zamiast tag.X.
        public void Patch(Vector3 bl, Vector3 br, Vector3 tl, Vector3 tr, int nu, int nv, Color c, Vector2 tag, bool slack)
        {
            int at = _v.Count;
            var n = (br - bl).Cross(tl - bl).Normalized();
            float w = 0.5f * (bl.DistanceTo(br) + tl.DistanceTo(tr)), h = 0.5f * (bl.DistanceTo(tl) + br.DistanceTo(tr));
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = (float)i / nu, v = (float)j / nv;
                    _v.Add(bl.Lerp(br, u).Lerp(tl.Lerp(tr, u), v));
                    _n.Add(n);
                    _uv.Add(new Vector2(u * w, v * h));
                    _uv2.Add(slack ? new Vector2(Mathf.Min(1f, 16f * u * (1f - u) * v * (1f - v) * 1.6f), 0f) : tag);
                    _c.Add(c);
                }
            // Godot: przód ściany to kolejność zgodna z ruchem wskazówek zegara.
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = at + j * (nu + 1) + i, b = a + 1, d = a + nu + 1, e = d + 1;
                    _i.Add(a); _i.Add(d); _i.Add(e);
                    _i.Add(a); _i.Add(e); _i.Add(b);
                }
        }

        /// Pionowa ściana od punktu o wzdłuż ax, w układzie t.
        public void Wall(Transform3D t, Vector3 o, Vector3 ax, float h, Color c, float kind)
        {
            var up = V(0f, h, 0f);
            Patch(t * o, t * (o + ax), t * (o + up), t * (o + ax + up), 1, 1, c, new Vector2(kind, h), false);
        }

        public ArrayMesh Bake()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }

    internal static MeshInstance3D Quiet(MeshInstance3D m)
    {
        m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return m;
    }

    // ================= murawa =================

    public static void Ground(Node3D root)
    {
        Quiet(MeshKit.Add(root, new PlaneMesh { Size = new Vector2(170f, 170f) }, GroundMaterial(), V(0f, -0.05f, -5f), null, "Trawnik"));
        const float z0 = FenceFar + 0.4f, z1 = FenceNear - 0.4f;
        Quiet(MeshKit.Add(root, new PlaneMesh { Size = new Vector2(2f * FenceX - 0.8f, z1 - z0) }, TurfMaterial(), V(0f, 0f, 0.5f * (z0 + z1)), null, "Murawa"));
        Tufts(root);
    }

    /// Kępki sztucznej trawy, tylko tam, gdzie bramkarz widzi je z bliska. Dalej wystarcza kolor murawy.
    static void Tufts(Node3D root)
    {
        const int count = 9000, blades = 5;
        var r = new System.Random(31);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);

        var v = new Vector3[3 * blades];
        var n = new Vector3[v.Length];
        var uv = new Vector2[v.Length];
        for (int i = 0; i < blades; i++)
        {
            float a = R(0f, Mathf.Tau), lean = R(0.004f, 0.026f), ox = R(-0.02f, 0.02f), oz = R(-0.02f, 0.02f);
            var side = V(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.0055f;
            v[3 * i] = V(ox, 0f, oz) - side;
            v[3 * i + 1] = V(ox - Mathf.Sin(a) * lean, R(0.026f, 0.042f), oz + Mathf.Cos(a) * lean);
            v[3 * i + 2] = V(ox, 0f, oz) + side;
            uv[3 * i + 1] = new Vector2(0.5f, 1f);
        }
        for (int i = 0; i < n.Length; i++) n[i] = Vector3.Up;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v;
        arrays[(int)Mesh.ArrayType.Normal] = n;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        var buf = new float[12 * count];
        for (int i = 0; i < count; i++)
        {
            float d = 1f + 8.5f * Mathf.Pow((float)r.NextDouble(), 1.25f), a = R(-1.85f, 1.85f), yaw = R(0f, Mathf.Tau);
            float x = R(-2.2f, 2.2f) + d * Mathf.Sin(a), z = PitchState.KeeperZ - d * Mathf.Cos(a);
            float s = R(0.8f, 1.25f) * Mathf.Clamp((10f - d) / 4f, 0.05f, 1f), c = Mathf.Cos(yaw) * s, w = Mathf.Sin(yaw) * s;
            int k = 12 * i;
            buf[k] = c; buf[k + 2] = w; buf[k + 3] = x;
            buf[k + 5] = s;
            buf[k + 8] = -w; buf[k + 10] = c; buf[k + 11] = z;
        }
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
        mm.InstanceCount = count;
        mm.Buffer = buf;
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "Kepki",
            Multimesh = mm,
            MaterialOverride = Shade(TuftShader),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(V(-13f, -0.1f, -7f), V(26f, 0.3f, 14f)),
        });
    }

    // ================= bramki i płot =================

    const float GoalX = PitchState.HalfGoal + PostR, GoalY = PitchState.GoalH + PostR, NetTop = 0.95f, NetDeep = 1.2f;

    /// Rama bramki na linii z, siatka idzie w stronę +Z układu (yaw 180 = druga bramka).
    public static void GoalFrame(ClassroomProps.Batch b, float z, float yawDeg)
    {
        var white = new Color("f6f7f4");
        b.At(V(0f, 0f, z), yawDeg);
        for (int i = -1; i <= 1; i += 2)
        {
            float x = i * GoalX;
            b.Tube(V(x, 0f, 0f), V(x, GoalY + PostR, 0f), PostR, white);
            b.Tube(V(x, GoalY, 0f), V(x, GoalY - 0.04f, NetTop), 0.022f, Steel);
            b.Tube(V(x, GoalY - 0.04f, NetTop), V(x, 0.03f, NetDeep), 0.022f, Steel);
            b.Tube(V(x, 0.03f, 0f), V(x, 0.03f, NetDeep), 0.026f, Steel);
        }
        b.Tube(V(-GoalX, GoalY, 0f), V(GoalX, GoalY, 0f), PostR, white);
        b.Tube(V(-GoalX, GoalY - 0.04f, NetTop), V(GoalX, GoalY - 0.04f, NetTop), 0.018f, Steel);
        b.Tube(V(-GoalX, 0.03f, NetDeep), V(GoalX, 0.03f, NetDeep), 0.026f, Steel);
    }

    /// Siatka bramki w układzie bramki: linia to z = 0, tył w stronę +Z.
    public static ArrayMesh GoalNet()
    {
        var s = new Sheets();
        const float x = GoalX, top = GoalY - 0.04f, low = 0.03f;
        var c = Colors.White;
        s.Patch(V(-x, GoalY, 0f), V(x, GoalY, 0f), V(-x, top, NetTop), V(x, top, NetTop), 14, 3, c, Vector2.Zero, true);
        s.Patch(V(-x, low, NetDeep), V(x, low, NetDeep), V(-x, top, NetTop), V(x, top, NetTop), 20, 9, c, Vector2.Zero, true);
        s.Patch(V(-x, low, 0f), V(-x, low, NetDeep), V(-x, GoalY, 0f), V(-x, top, NetTop), 5, 8, c, Vector2.Zero, true);
        s.Patch(V(x, low, 0f), V(x, low, NetDeep), V(x, GoalY, 0f), V(x, top, NetTop), 5, 8, c, Vector2.Zero, true);
        return s.Bake();
    }

    /// Płot dookoła: słupki, poręcze i cztery płaty siatki. Za bramkami wyżej, żeby piłka nie wpadła komuś na balkon.
    public static void Fence(ClassroomProps.Batch b, Node3D root)
    {
        const float x = FenceX, z0 = FenceFar, z1 = FenceNear;
        b.At(Vector3.Zero);
        const int along = 14, across = 8;
        for (int i = 0; i <= along; i++)
        {
            float z = Mathf.Lerp(z0, z1, (float)i / along);
            bool corner = i == 0 || i == along;
            for (int s = -1; s <= 1; s += 2) b.Tube(V(s * x, 0f, z), V(s * x, corner ? StopH : FenceH, z), corner ? 0.06f : 0.04f, FenceGreen);
        }
        for (int i = 1; i < across; i++)
        {
            float px = Mathf.Lerp(-x, x, (float)i / across);
            b.Tube(V(px, 0f, z0), V(px, StopH, z0), 0.05f, FenceGreen);
            b.Tube(V(px, 0f, z1), V(px, StopH, z1), 0.05f, FenceGreen, false); // cień płotu zza pleców myliłby się z liniami
        }
        for (int s = -1; s <= 1; s += 2)
        {
            b.Tube(V(s * x, FenceH, z0), V(s * x, FenceH, z1), 0.03f, FenceGreen);
            b.Tube(V(s * x, 2f, z0), V(s * x, 2f, z1), 0.02f, FenceGreen, false);
        }
        foreach (float z in new[] { z0, z1 })
        {
            b.Tube(V(-x, StopH, z), V(x, StopH, z), 0.03f, FenceGreen, false);
            b.Tube(V(-x, 3f, z), V(x, 3f, z), 0.02f, FenceGreen, false);
        }

        var c = Colors.White;
        var sheet = new Sheets();
        sheet.Patch(V(-x, 0f, z0), V(x, 0f, z0), V(-x, StopH, z0), V(x, StopH, z0), 1, 1, c, Vector2.Zero, false);
        sheet.Patch(V(-x, 0f, z1), V(x, 0f, z1), V(-x, StopH, z1), V(x, StopH, z1), 1, 1, c, Vector2.Zero, false);
        sheet.Patch(V(-x, 0f, z1), V(-x, 0f, z0), V(-x, FenceH, z1), V(-x, FenceH, z0), 1, 1, c, Vector2.Zero, false);
        sheet.Patch(V(x, 0f, z0), V(x, 0f, z1), V(x, FenceH, z0), V(x, FenceH, z1), 1, 1, c, Vector2.Zero, false);
        Quiet(MeshKit.Add(root, sheet.Bake(), NetMaterial(FenceGreen, 0.075f, 0.007f, true, 0f, -10), Vector3.Zero, null, "SiatkaPlotu"));
    }

    // ================= wyposażenie =================

    internal static StandardMaterial3D SnowMat => MeshKit.Mat(Snow, 0.9f);

    /// Kopczyki śniegu odgarniętego z murawy pod płot.
    public static void SnowBanks(ClassroomProps.Batch b)
    {
        var r = new System.Random(12);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        b.At(Vector3.Zero);
        for (float z = FenceFar + 1.2f; z < FenceNear - 0.5f; z += R(1.1f, 2.1f))
        {
            Heap(b, V(-FenceX + R(0.35f, 0.75f), 0f, z), R(0.9f, 1.7f), R(0.35f, 0.75f), R(1.3f, 2.6f));
            Heap(b, V(FenceX - R(0.35f, 0.6f), 0f, z + R(-0.4f, 0.4f)), R(0.8f, 1.4f), R(0.3f, 0.65f), R(1.3f, 2.6f));
        }
        for (float x = -FenceX + 1f; x < FenceX - 0.5f; x += R(1.2f, 2.2f))
            Heap(b, V(x, 0f, FenceFar + R(0.35f, 0.7f)), R(1.4f, 2.6f), R(0.3f, 0.7f), R(0.9f, 1.5f));
    }

    internal static void Heap(ClassroomProps.Batch b, Vector3 p, float w, float h, float d) => b.Put(b.BallM, SnowMat, ClassroomProps.Xf(p, V(w, h, d)));

    /// Maszt z dwoma naświetlaczami skierowanymi na boisko (side: -1 lewy, 1 prawy).
    public static void Mast(ClassroomProps.Batch b, float side, float z)
    {
        const float h = 9.5f;
        b.At(V(side * (FenceX + 0.7f), 0f, z));
        b.Round(V(0.5f, 0.5f, 0.5f), Concrete, V(0f, 0.2f, 0f));
        b.Tube(V(0f, 0f, 0f), V(0f, h, 0f), 0.075f, Steel);
        b.Tube(V(0f, h - 0.15f, -0.75f), V(0f, h - 0.15f, 0.75f), 0.035f, Steel);
        for (int i = -1; i <= 1; i += 2)
        {
            var at = V(-side * 0.1f, h + 0.05f, i * 0.52f);
            b.Box(V(0.2f, 0.5f, 0.66f), Dark, at, V(0f, 0f, side * 38f));
            b.Box(V(0.03f, 0.42f, 0.58f), new Color("dfeaf2"), at + V(-side * 0.082f, -0.064f, 0f), V(0f, 0f, side * 38f), false);
            b.Box(V(0.24f, 0.07f, 0.62f), SnowMat, at + V(side * 0.16f, 0.22f, 0f), V(0f, 0f, side * 38f), false);
        }
    }

    /// Ławka rezerwowych z daszkiem, otwarta w stronę boiska (-X).
    public static void Dugout(ClassroomProps.Batch b, Vector3 at)
    {
        const float half = 1.9f, h = 1.95f, back = 0.75f;
        b.At(at);
        b.Slab(-0.55f, back + 0.1f, -0.02f, 0.05f, -half - 0.15f, half + 0.15f, Concrete, false);
        for (int i = -1; i <= 1; i++)
        {
            float z = i * half;
            b.Tube(V(back, 0f, z), V(back - 0.12f, h - 0.35f, z), 0.028f, Steel);
            b.Tube(V(back - 0.12f, h - 0.35f, z), V(back - 0.55f, h, z), 0.028f, Steel);
            b.Tube(V(back - 0.55f, h, z), V(-0.5f, h - 0.06f, z), 0.028f, Steel);
        }
        b.Tube(V(-0.5f, h - 0.06f, -half), V(-0.5f, h - 0.06f, half), 0.028f, Steel);
        var pane = MeshKit.Mat(new Color(0.70f, 0.86f, 0.95f, 0.35f), 0.2f);
        b.Box(V(0.02f, h - 0.4f, 2f * half), pane, V(back - 0.06f, (h - 0.35f) * 0.5f, 0f), V(0f, 0f, 4.3f), false);
        b.Box(V(0.72f, 0.02f, 2f * half), pane, V(-0.12f, h - 0.02f, 0f), V(0f, 0f, 5f), false);
        b.Box(V(0.7f, 0.09f, 2f * half - 0.1f), SnowMat, V(-0.1f, h + 0.045f, 0f), V(0f, 0f, 5f));

        for (int i = 0; i < 6; i++)
        {
            float z = -half + 0.36f + i * 0.62f;
            b.Box(V(0.42f, 0.05f, 0.46f), SeatBlue, V(0.22f, 0.45f, z));
            b.Box(V(0.05f, 0.4f, 0.46f), SeatBlue, V(0.44f, 0.68f, z), V(0f, 0f, -8f));
        }
        b.Tube(V(0.22f, 0.4f, -half + 0.1f), V(0.22f, 0.4f, half - 0.1f), 0.03f, Dark);
        for (int i = -1; i <= 1; i += 2) b.Tube(V(0.22f, 0f, i * 1.4f), V(0.22f, 0.4f, i * 1.4f), 0.03f, Dark);

        // Termos trenera, apteczka i worek piłek.
        b.Tube(V(0.2f, 0.475f, -1.2f), V(0.2f, 0.74f, -1.2f), 0.045f, Palette.Clothes[3]);
        b.Tube(V(0.2f, 0.74f, -1.2f), V(0.2f, 0.80f, -1.2f), 0.036f, Steel);
        b.Box(V(0.26f, 0.24f, 0.38f), new Color("f2f2ee"), V(0.18f, 0.6f, 0.98f), V(0f, 14f, 0f));
        b.Box(V(0.262f, 0.14f, 0.045f), new Color("3f9b62"), V(0.18f, 0.6f, 0.98f), V(0f, 14f, 0f), false);
        b.Box(V(0.262f, 0.045f, 0.14f), new Color("3f9b62"), V(0.18f, 0.6f, 0.98f), V(0f, 14f, 0f), false);
        b.Ball(0.22f, new Color("f4f4f0"), V(-0.25f, 0.16f, 1.45f));
        b.Ball(0.22f, Palette.Clothes[2], V(-0.05f, 0.16f, 1.62f));
        b.Ball(0.22f, new Color("f4f4f0"), V(-0.12f, 0.33f, 1.52f));
    }

    /// Ławeczka przy lewej linii: plecaki i kurtki grupy, bo szatnia jest zamknięta.
    public static void BagBench(ClassroomProps.Batch b, Vector3 at)
    {
        b.At(at);
        for (int i = 0; i < 3; i++) b.Box(V(0.11f, 0.04f, 5.2f), Palette.Wood, V(-0.14f + i * 0.14f, 0.44f, 0f));
        for (int i = -1; i <= 1; i++)
        {
            b.Box(V(0.4f, 0.05f, 0.08f), Palette.Metal, V(0f, 0.4f, i * 2.2f));
            b.Tube(V(-0.12f, 0f, i * 2.2f), V(-0.12f, 0.4f, i * 2.2f), 0.025f, Palette.Metal);
            b.Tube(V(0.12f, 0f, i * 2.2f), V(0.12f, 0.4f, i * 2.2f), 0.025f, Palette.Metal);
        }
        int[] bags = { 0, 2, 1, 4, 7, 3 };
        for (int i = 0; i < bags.Length; i++)
        {
            var c = Palette.Clothes[bags[i]];
            float z = -2.15f + i * 0.82f + (i % 2) * 0.12f;
            Backpack(b, i == 3 ? at + V(0.5f, 0f, z) : at + V(0f, 0.46f, z), 8f - i * 17f % 40f, c);
        }
        b.At(at);
        // Czyjaś kurtka zwisa z końca ławki.
        b.Box(V(0.44f, 0.05f, 0.5f), Palette.Clothes[1], V(0f, 0.49f, 2.45f), V(0f, 8f, 0f));
        b.Box(V(0.42f, 0.34f, 0.05f), Palette.Clothes[1], V(0.02f, 0.32f, 2.72f), V(6f, 8f, 0f));
    }

    /// Plecak na stojąco, kieszenią w stronę boiska (+X).
    static void Backpack(ClassroomProps.Batch b, Vector3 at, float yawDeg, Color c)
    {
        var dark = c.Darkened(0.25f);
        b.At(at, yawDeg);
        b.Box(V(0.2f, 0.3f, 0.32f), c, V(0f, 0.16f, 0f));
        b.Put(b.BallM, MeshKit.Mat(c), ClassroomProps.Xf(V(0f, 0.31f, 0f), V(0.21f, 0.24f, 0.33f)));
        b.Box(V(0.07f, 0.16f, 0.24f), dark, V(0.12f, 0.12f, 0f));
        b.Box(V(0.074f, 0.014f, 0.2f), Palette.Paper, V(0.12f, 0.17f, 0f), default, false);
        b.Tube(V(0f, 0.41f, -0.05f), V(0f, 0.46f, 0f), 0.01f, dark, false);
        b.Tube(V(0f, 0.41f, 0.05f), V(0f, 0.46f, 0f), 0.01f, dark, false);
    }

    /// Baner na płocie, przodem do środka boiska.
    public static void Banner(ClassroomProps.Batch b, Node3D root, string text, Vector3 at, float yawDeg, float width, float height, Color back, Color ink)
    {
        b.At(at, yawDeg);
        b.Box(V(width, height, 0.03f), back, Vector3.Zero, default, false);
        b.Box(V(width - 0.12f, 0.03f, 0.034f), ink, V(0f, 0.5f * height - 0.08f, 0f), default, false);
        b.Box(V(width - 0.12f, 0.03f, 0.034f), ink, V(0f, 0.08f - 0.5f * height, 0f), default, false);
        var face = new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)) * V(0f, 0.01f, 0.03f);
        var l = ClassroomProps.Text(root, text, 0.5f * height, ink, at + face, V(0f, yawDeg, 0f));
        l.Shaded = true;
    }

    /// Wrona: siedzi i ocenia. Dziób w stronę -Z.
    public static void Crow(ClassroomProps.Batch b, Vector3 at, float yawDeg)
    {
        var c = MeshKit.Mat(new Color("33373f"));
        var grey = MeshKit.Mat(new Color("8b9098"));
        b.At(at, yawDeg);
        b.Put(b.BallM, grey, ClassroomProps.Xf(V(0f, 0.17f, 0f), V(0.17f, 0.17f, 0.32f), V(24f, 0f, 0f)), false);
        b.Put(b.BallM, c, ClassroomProps.Xf(V(0f, 0.30f, -0.13f), V(0.12f, 0.12f, 0.14f)), false);
        b.Box(V(0.03f, 0.03f, 0.1f), c, V(0f, 0.295f, -0.23f), V(-8f, 0f, 0f), false);
        b.Box(V(0.09f, 0.025f, 0.2f), c, V(0f, 0.1f, 0.21f), V(-24f, 0f, 0f), false);
        for (int i = -1; i <= 1; i += 2)
        {
            b.Put(b.BallM, c, ClassroomProps.Xf(V(i * 0.075f, 0.17f, 0.03f), V(0.05f, 0.13f, 0.30f), V(24f, 0f, 0f)), false);
            b.Tube(V(i * 0.035f, 0f, 0f), V(i * 0.035f, 0.1f, 0f), 0.009f, Dark, false);
        }
    }

    // ================= osiedle =================

    /// Bloki, garaże, trzepak, drzewa i budynek uczelni. Dalej niż 78 m od bramki nic nie ma, bo kamera widzi do 80 m.
    public static void Estate(ClassroomProps.Batch b, Node3D root)
    {
        var s = new Sheets();
        Block(s, b, V(-27f, 0f, -56f), 25f, V(33f, 16.1f, 11f), new Color("f2e2bd"), 0f, true);
        Block(s, b, V(17f, 0f, -64f), -14f, V(21f, 32.6f, 12f), new Color("f3efe2"), 1f, true);
        Block(s, b, V(47f, 0f, -45f), -46f, V(27f, 16.1f, 11f), new Color("f0cdb4"), 2f, true);
        Block(s, b, V(-57f, 0f, -29f), 62f, V(27f, 32.6f, 12f), new Color("e4ebee"), 3f, true);
        Block(s, b, V(-52f, 0f, 14f), 98f, V(33f, 16.1f, 11f), new Color("f4e6c8"), 1f, true);
        Block(s, b, V(35f, 0f, -11f), -84f, V(36f, 12.2f, 12f), Palette.WallUpper, 20f, false);
        Quiet(MeshKit.Add(root, s.Bake(), FacadeMaterial(), Vector3.Zero, null, "Bloki"));
        Campus(b, root);

        // Garaże za dalszą bramką: każdy właściciel ma inny gust.
        for (int i = 0; i < 11; i++)
        {
            float w = 2.9f, x = -15.5f + i * w, h = 2.3f + 0.12f * (i * 5 % 3);
            b.At(V(x, 0f, -41.5f), 0f);
            b.Slab(-0.5f * w + 0.02f, 0.5f * w - 0.02f, 0f, h, -2.6f, 2.6f, i % 3 == 1 ? new Color("c9b79c") : Concrete, false);
            b.Slab(-0.5f * w + 0.28f, 0.5f * w - 0.28f, 0.05f, 2.02f, 2.6f, 2.66f, Palette.Clothes[(i * 3 + 1) % 6], false);
            b.Slab(-0.02f, 0.02f, 0.05f, 2.02f, 2.6f, 2.68f, Dark, false);
            b.Box(V(w, 0.16f, 5.4f), SnowMat, V(0f, h + 0.06f, 0f), default, false);
        }

        // Trzepak z dywanem.
        b.At(V(-14.6f, 0f, -21f), 38f);
        for (int i = -1; i <= 1; i += 2) b.Tube(V(i * 1.2f, 0f, 0f), V(i * 1.2f, 1.9f, 0f), 0.035f, Palette.Clothes[1]);
        b.Tube(V(-1.2f, 1.9f, 0f), V(1.2f, 1.9f, 0f), 0.035f, Palette.Clothes[1]);
        b.Tube(V(-1.2f, 1.2f, 0f), V(1.2f, 1.2f, 0f), 0.03f, Palette.Clothes[1]);
        b.Box(V(1.5f, 1.25f, 0.05f), new Color("9d3f38"), V(0.1f, 1.33f, 0.06f), V(2f, 0f, 0f));
        b.Box(V(1.2f, 0.95f, 0.055f), new Color("d9b25a"), V(0.1f, 1.33f, 0.06f), V(2f, 0f, 0f), false);
        b.Box(V(1.05f, 0.8f, 0.06f), new Color("9d3f38"), V(0.1f, 1.33f, 0.06f), V(2f, 0f, 0f), false);

        Trees(b);
    }

    internal static void Block(Sheets s, ClassroomProps.Batch b, Vector3 at, float yawDeg, Vector3 size, Color wall, float kind, bool flats)
    {
        var t = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), at);
        float x = 0.5f * size.X, z = 0.5f * size.Z, side = flats ? kind + 10f : kind;
        s.Wall(t, V(-x, 0f, z), V(size.X, 0f, 0f), size.Y, wall, kind);
        s.Wall(t, V(x, 0f, z), V(0f, 0f, -size.Z), size.Y, wall, side);
        s.Wall(t, V(-x, 0f, -z), V(0f, 0f, size.Z), size.Y, wall, side);
        b.At(at, yawDeg);
        b.Box(V(size.X + 0.3f, 0.5f, size.Z + 0.3f), SnowMat, V(0f, size.Y + 0.2f, 0f), default, false);
        if (!flats) return;
        for (int i = -1; i <= 1; i += 2)
        {
            b.Box(V(3.2f, 2.2f, 3.2f), wall, V(i * size.X * 0.27f, size.Y + 1.3f, 0f), default, false);
            b.Tube(V(i * size.X * 0.27f + 0.9f, size.Y + 2.3f, 0f), V(i * size.X * 0.27f + 0.9f, size.Y + 4.6f, 0f), 0.05f, Dark, false);
            b.Tube(V(i * size.X * 0.27f + 0.2f, size.Y + 4.1f, 0f), V(i * size.X * 0.27f + 1.6f, size.Y + 4.1f, 0f), 0.04f, Dark, false);
        }
    }

    /// Wejście do uczelni i napis na dachu, z którego odpada ostatnia litera.
    static void Campus(ClassroomProps.Batch b, Node3D root)
    {
        const float yaw = -84f;
        var at = V(35f, 0f, -11f);
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(yaw));
        b.At(at, yaw);
        b.Box(V(6f, 0.3f, 2.4f), Concrete, V(-6f, 3.4f, 7f), default, false);
        b.Box(V(6f, 0.12f, 2.4f), SnowMat, V(-6f, 3.6f, 7f), default, false);
        b.Box(V(4.6f, 3f, 0.2f), Palette.WoodDark, V(-6f, 1.6f, 6.02f), default, false);
        for (int i = 0; i < 4; i++) b.Box(V(0.9f, 2.5f, 0.24f), new Color("8fb6cf"), V(-7.65f + i * 1.1f, 1.45f, 6.03f), default, false);
        for (int i = -1; i <= 1; i += 2) b.Tube(V(-6f + i * 2.7f, 0f, 8f), V(-6f + i * 2.7f, 3.3f, 8f), 0.1f, Palette.WallUpper, false);
        b.Tube(V(-9f, 13f, 5.8f), V(7f, 13f, 5.8f), 0.06f, Dark, false);
        for (int i = 0; i < 6; i++) b.Tube(V(-8.6f + i * 3f, 12.2f, 5.8f), V(-8.6f + i * 3f, 13f, 5.8f), 0.05f, Dark, false);

        var red = new Color("c43a2c");
        ClassroomProps.Text(root, "UCZELNI", 3f, red, at + turn * V(-2f, 14.1f, 6f), V(0f, yaw, 0f)).Shaded = true;
        ClassroomProps.Text(root, "A", 3f, red, at + turn * V(5.7f, 13.45f, 6.05f), V(0f, yaw, -27f)).Shaded = true;
    }

    static void Trees(ClassroomProps.Batch b)
    {
        var r = new System.Random(5);
        var twig = new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 1 };
        var bark = MeshKit.Mat(Bark);
        (float x, float z, float s)[] list =
        {
            (-15.5f, 4f, 1f), (-14.4f, -8f, 1.1f), (-17.5f, -15f, 1.2f), (-15.5f, -27f, 1.05f), (-21f, -34f, 1.25f), (-24f, -4f, 1.15f),
            (15.2f, -20f, 1f), (16.5f, -29f, 1.15f), (19f, 2f, 1.05f), (-9f, -37f, 0.95f), (2.5f, -46.5f, 1.15f), (22f, -39f, 1.2f),
        };
        foreach (var t in list)
        {
            b.At(V(t.x, 0f, t.z), (float)r.NextDouble() * 360f);
            b.Put(b.BallM, SnowMat, ClassroomProps.Xf(Vector3.Zero, V(1.5f, 0.28f, 1.5f)), false);
            // Drzewa od strony słońca rzucają cień na boisko.
            Branch(b, twig, bark, Vector3.Zero, V(0.04f, 1f, 0.03f).Normalized(), 2.7f * t.s, 0.16f * t.s, 4, t.x < 0f && t.z > -30f && t.x > -20f, r);
        }
    }

    internal static void Branch(ClassroomProps.Batch b, Mesh twig, Material m, Vector3 p, Vector3 dir, float len, float rad, int depth, bool shadow, System.Random r)
    {
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        var e = p + dir * len;
        b.Tube(twig, p, e, rad, m, shadow && depth >= 2);
        if (depth == 0) return;
        int n = depth >= 3 ? 2 + r.Next(2) : 3;
        for (int i = 0; i < n; i++)
        {
            var side = V(R(-1f, 1f), R(0f, 0.7f), R(-1f, 1f));
            var nd = (dir + side * 0.85f).Normalized();
            Branch(b, twig, m, e.Lerp(p, R(0f, 0.3f)), nd, len * R(0.66f, 0.86f), rad * 0.6f, depth - 1, shadow, r);
        }
    }
}
