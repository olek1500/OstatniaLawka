using System;
using Godot;

namespace OstatniaLawka;

/// Dziury w alei: układ dla mini gierki w scenie otwarcia i ich obraz. Miasto obrysowało je sprayem i na tym remont się skończył.
public static class YardHoles
{
    /// Środek w układzie placu i półosie: w poprzek i wzdłuż alei.
    public readonly record struct Hole(float X, float Z, float Rx, float Rz);

    /// Od pierwszej do ostatniej na drodze jadącego (z maleje). W każdym rzędzie da się przejechać, a między rzędami jest czas na zmianę toru.
    public static readonly Hole[] All =
    {
        new(0.35f, 101.0f, 0.44f, 0.50f),
        new(-0.80f, 95.0f, 0.46f, 0.42f),
        new(0.35f, 88.8f, 0.38f, 0.42f), new(1.35f, 88.3f, 0.40f, 0.46f),
        new(-1.05f, 82.6f, 0.52f, 0.46f),
        new(0.55f, 76.4f, 0.50f, 0.52f), new(1.62f, 77.0f, 0.28f, 0.34f),
        new(-0.65f, 70.2f, 0.42f, 0.44f), new(-1.58f, 69.7f, 0.32f, 0.38f),
        new(0.95f, 64.0f, 0.42f, 0.48f), new(0.02f, 63.4f, 0.32f, 0.36f),
        new(-1.20f, 57.6f, 0.44f, 0.48f), new(0.30f, 57.0f, 0.48f, 0.46f),
    };

    /// Koło w punkcie (x, z) siedzi w dziurze.
    public static bool Inside(in Hole h, float x, float z)
    {
        float dx = (x - h.X) / (h.Rx + 0.02f), dz = (z - h.Z) / h.Rz;
        return dx * dx + dz * dz < 1f;
    }

    /// Dół liczony z kąta patrzenia, bo aleja jest płaska: ściana z warstwami asfaltu, żwir i zamarznięta kałuża na dnie. Dookoła pęknięcia i pomarańczowy spray.
    const string HoleShader = "shader_type spatial;\nrender_mode shadows_disabled;\n" + PitchProps.Noise + @"
uniform vec2 radius = vec2(0.4);
uniform float seed = 0.0;
uniform vec3 to_sun = vec3(0.0, 1.0, 0.0);
varying vec3 world;
varying vec2 local;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	local = VERTEX.xz;
}

float edge(vec2 p) {
	float a = atan(p.y / radius.y, p.x / radius.x);
	return length(p / radius) + 0.16 * (noise(vec2(cos(a), sin(a)) * 1.7 + seed) - 0.5) + 0.08 * (noise(vec2(cos(a), sin(a)) * 6.0 + seed) - 0.5);
}

void fragment() {
	float r = edge(local);
	vec3 ray = normalize(world - CAMERA_POSITION_WORLD);
	vec2 q = local * 1.0 + seed * 3.0;
	float fine = noise(q * 38.0);
	vec3 c = vec3(0.10);
	float a = 0.0, rough = 0.9, spec = 0.2;
	if (r < 1.0) {
		// promień schodzi w dół, aż trafi w ścianę albo w dno
		const float DEEP = 0.15;
		vec2 slope = ray.xz / max(-ray.y, 0.05);
		float d = DEEP;
		bool wall = false;
		for (int i = 1; i <= 14; i++) {
			float k = DEEP * float(i) / 14.0;
			if (edge(local + slope * k) > 1.0) { d = k; wall = true; break; }
		}
		vec2 p = local + slope * d;
		float shade = edge(p + to_sun.xz / to_sun.y * d * 0.8) > 1.0 ? 0.42 : 1.0;
		if (wall) {
			c = mix(vec3(0.085, 0.08, 0.085), vec3(0.20, 0.15, 0.11), smoothstep(0.03, 0.07, d + 0.02 * fine));
			c *= 0.55 + 0.9 * max(0.0, dot(-normalize(p / (radius * radius)), normalize(to_sun.xz)));
		} else {
			float ice = smoothstep(0.80, 0.62, edge(p) + 0.25 * (noise(p * 9.0 + seed) - 0.5));
			c = mix(vec3(0.15, 0.12, 0.10) * (0.6 + 0.8 * noise(p * 30.0 + seed)), mix(vec3(0.24, 0.36, 0.46), vec3(0.62, 0.74, 0.84), 0.6 * smoothstep(0.08, 0.0, abs(noise(p * 7.0 + seed) - 0.5)) + 0.3 * noise(p * 4.0)), ice);
			rough = mix(0.95, 0.08, ice);
			spec = mix(0.2, 0.7, ice);
		}
		c *= shade;
		a = smoothstep(1.0, 0.985, r);
	} else {
		// kruszonka na krawędzi, pęknięcia i spray
		float crumb = smoothstep(1.16, 1.0, r + 0.22 * (fine - 0.5));
		float ang = atan(local.y, local.x);
		float crack = smoothstep(0.045, 0.0, abs(fract(ang * 1.11 + 0.35 * noise(q * 5.0) + seed) - 0.5) * r) * smoothstep(1.55, 1.05, r);
		float ring = smoothstep(0.105, 0.065, abs(r - 1.36) + 0.05 * (noise(q * 9.0) - 0.5)) * (0.72 + 0.28 * smoothstep(0.25, 0.6, fine));
		c = mix(vec3(0.05), vec3(0.045), crack);
		a = max(crumb * 0.9, crack * 0.8);
		c = mix(c, vec3(1.0, 0.29, 0.03), ring);
		a = max(a, ring * 0.94);
	}
	ALBEDO = c;
	ALPHA = a;
	ROUGHNESS = rough;
	SPECULAR = spec;
}
";

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// Wszystkie dziury pod jednym węzłem, żeby dało się je schować na czas innych ujęć.
    public static Node3D Build(Node3D root, Vector3 toSun)
    {
        var all = MeshKit.Pivot(root, Vector3.Zero, "Dziury");
        var b = new ClassroomProps.Batch();
        var r = new Random(17);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        var tar = MeshKit.Mat(new Color("2f3036"), 0.95f);
        for (int i = 0; i < All.Length; i++)
        {
            var h = All[i];
            var m = PitchProps.Shade(HoleShader);
            m.SetShaderParameter("radius", new Vector2(h.Rx, h.Rz));
            m.SetShaderParameter("seed", i * 1.37f + 0.4f);
            m.SetShaderParameter("to_sun", toSun);
            PitchProps.Quiet(MeshKit.Add(all, new PlaneMesh { Size = new Vector2(h.Rx, h.Rz) * 3.3f }, m, V(h.X, 0.006f, h.Z), null, "Dziura" + i));

            // odłamki asfaltu i śnieg zepchnięty na brzeg
            int n = 9 + (int)(h.Rx * 12f);
            for (int k = 0; k < n; k++)
            {
                float a = R(0f, Mathf.Tau), d = R(1.06f, 1.30f), size = R(0.022f, 0.062f);
                var at = V(h.X + Mathf.Cos(a) * h.Rx * d, 0.4f * size, h.Z + Mathf.Sin(a) * h.Rz * d);
                if (k % 3 != 0) b.Box(V(size * 1.5f, size * 0.8f, size), tar, at, V(R(-20f, 20f), R(0f, 360f), R(-20f, 20f)));
                else b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(at with { Y = 0f }, V(size * 3.4f, size * 1.5f, size * 2.6f)));
            }
        }
        Cone(b, V(-1.86f, 0f, 87.2f), 0f);
        Cone(b, V(1.74f, 0f, 58.8f), 83f);
        b.Flush(all);
        return all;
    }

    /// Pachołek. tip: o ile stopni ktoś go przewrócił.
    static void Cone(ClassroomProps.Batch b, Vector3 at, float tip)
    {
        Color hot = new("f2571b"), white = new("f1efe8");
        var turn = new Transform3D(new Basis(Vector3.Up, 0.7f) * new Basis(Vector3.Back, Mathf.DegToRad(tip)), at + V(0f, tip > 0f ? 0.15f : 0f, 0f));
        b.Origin = turn;
        b.Box(V(0.30f, 0.03f, 0.30f), hot, V(0f, 0.015f, 0f));
        for (int i = 0; i < 5; i++)
        {
            float lo = 0.03f + i * 0.088f, r0 = 0.105f - i * 0.0185f;
            b.Put(new CylinderMesh { BottomRadius = r0, TopRadius = r0 - 0.0185f, Height = 0.088f, RadialSegments = 20, Rings = 1 }, MeshKit.Mat(i is 1 or 3 ? white : hot, 0.6f), new Transform3D(Basis.Identity, V(0f, lo + 0.044f, 0f)));
        }
        b.At(Vector3.Zero);
    }
}
