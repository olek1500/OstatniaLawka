using System;
using Godot;

namespace OstatniaLawka;

/// Modele towarów ze sklepiku i drobne narzędzia do siatek, z których korzysta też Shopkeeper.
/// Towar stoi spodem w (0,0,0), przodem do kupującego (+Z). Podstawka zostaje na ladzie, gdy towar się unosi.
public static class ShopItems
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);

    static readonly Color Amber = new("e8a531"), Gold = new("c9a24a"), Kraft = new("c69a63"), Mint = new("2f7f74"), TapeBlue = new("2f5aa8");

    /// Drut grzałki. Wspólny, bo ShopRoom rozżarza go po najechaniu.
    public static readonly StandardMaterial3D CoilGlow = MeshKit.NewMat(new Color("ff7a34"), 0.45f, 0.2f, 0.5f);

    static SystemFont? _hand;
    /// Pismo odręczne na karteczkach, takie samo jak na tablicy.
    public static Font Hand => _hand ??= new SystemFont
    {
        FontNames = new[] { "Segoe Print", "Chalkboard SE", "Comic Sans MS", "Comic Neue", "Purisa" },
        GenerateMipmaps = true,
    };

    public static Label3D Write(Node3D parent, string text, float height, Color c, Vector3 pos, Vector3 rotDeg)
    {
        var l = ClassroomProps.Text(parent, text, height, c, pos, rotDeg);
        l.Font = Hand;
        l.DoubleSided = false;
        return l;
    }

    public static Node3D Make(Node3D parent, ItemId id)
    {
        var p = MeshKit.Pivot(parent, Vector3.Zero, "Towar" + id);
        var b = new ClassroomProps.Batch();
        switch (id)
        {
            case ItemId.Tube: Tube(b); break;
            case ItemId.Pellets: Pellets(b, p); break;
            case ItemId.Pouches: Pouches(b, p); break;
            case ItemId.Coil: Coil(b, p); break;
            case ItemId.Filter: Filter(b, p); break;
            default: LedCap(b, p); break;
        }
        b.Flush(p);
        return p;
    }

    // ---------- towary ----------

    static readonly Vector3 BarrelA = new(-0.145f, 0.068f, 0f), BarrelB = new(0.145f, 0.118f, 0f);
    static Vector3 Barrel(float t) => BarrelA + (BarrelB - BarrelA) * t;

    /// Spluwka: sześciokątna obudowa długopisu bez wkładu.
    static void Tube(ClassroomProps.Batch b)
    {
        var hex = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 1 };
        b.Tube(hex, Barrel(0f), Barrel(1f), 0.0235f, MeshKit.Mat(Amber, 0.35f));
        foreach (float t in new[] { 0f, 0.955f })                                      // kołnierze na końcach
            b.Tube(b.RoundM, Barrel(t), Barrel(t + 0.045f), 0.0265f, MeshKit.Mat(Palette.Ink, 0.4f));
        b.Tube(b.RoundM, Barrel(1f), Barrel(1.004f), 0.0165f, MeshKit.Mat(new Color("060607")), false);
        b.Tube(b.RoundM, Barrel(-0.004f), Barrel(0f), 0.0165f, MeshKit.Mat(new Color("060607")), false);
        for (int i = 0; i < 4; i++)                                                    // guma pod palce
            b.Tube(b.RoundM, Barrel(0.70f + i * 0.05f), Barrel(0.73f + i * 0.05f), 0.0262f, MeshKit.Mat(Palette.Red, 0.7f), false);
    }

    /// Zmięta kartka: kula o małej liczbie ścian.
    static SphereMesh Crumple() => new() { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 5 };

    static void Pellets(ClassroomProps.Batch b, Node3D p)
    {
        (float r, float y)[] bowl =
        {
            (0f, 0f), (0.058f, 0f), (0.062f, 0.010f), (0.095f, 0.036f), (0.122f, 0.074f), (0.127f, 0.092f),
            (0.119f, 0.093f), (0.112f, 0.074f), (0.082f, 0.040f), (0.04f, 0.024f), (0f, 0.022f),
        };
        MeshKit.Add(p, Lathe(bowl, 28), MeshKit.Mat(Palette.Clothes[1], 0.4f), Vector3.Zero);
        b.Round(V(0.262f, 0.006f, 0.262f), Palette.Paper, V(0f, 0.080f, 0f), default, false);  // biały pasek i kartki pod spodem
        var ball = Crumple();
        var r = new Random(3);
        void Wad(float x, float y, float z, float d)
        {
            var c = r.Next(3) == 0 ? Palette.Paper.Darkened(0.08f) : Palette.Paper;
            b.Put(ball, MeshKit.Mat(c, 0.95f), ClassroomProps.Xf(V(x, y, z), V(d, d * 0.9f, d), V(r.Next(360), r.Next(360), 0f)));
        }
        for (int i = 0; i < 7; i++) { float a = i * Mathf.Tau / 7f; Wad(Mathf.Sin(a) * 0.078f, 0.098f, Mathf.Cos(a) * 0.078f, 0.060f); }
        for (int i = 0; i < 4; i++) { float a = 0.5f + i * Mathf.Tau / 4f; Wad(Mathf.Sin(a) * 0.036f, 0.128f, Mathf.Cos(a) * 0.036f, 0.062f); }
        Wad(0.004f, 0.168f, 0.004f, 0.060f);
    }

    static void Pouches(ClassroomProps.Batch b, Node3D p)
    {
        // pudełko oparte, wieczkiem do kupującego
        var tin = MeshKit.Pivot(p, V(0f, 0.116f, -0.035f), "Pudelko");
        tin.RotationDegrees = V(62f, 0f, 0f);
        var t = new ClassroomProps.Batch();
        t.Round(V(0.238f, 0.034f, 0.238f), new Color("e4ece4"), V(0f, -0.010f, 0f));
        t.Round(V(0.246f, 0.022f, 0.246f), Mint, V(0f, 0.014f, 0f));
        t.Round(V(0.212f, 0.003f, 0.212f), Mint.Lightened(0.16f), V(0f, 0.0258f, 0f), default, false);
        for (int i = 0; i < 3; i++)                                                    // trzy listki zamiast marki
            t.Put(t.BallM, MeshKit.Mat(new Color("bfe6c9")), ClassroomProps.Xf(V((i - 1) * 0.03f, 0.0275f, -0.058f + 0.008f * Mathf.Abs(i - 1)), V(0.020f, 0.004f, 0.046f), V(0f, (1 - i) * 38f, 0f)), false);
        t.Box(V(0.128f, 0.0025f, 0.032f), Palette.Paper, V(0f, 0.0275f, 0.052f), default, false);
        t.Flush(tin);
        Write(tin, "SASZETKI", 0.036f, Palette.Paper, V(0f, 0.0285f, 0.004f), V(-90f, 0f, 0f));
        Write(tin, "szkodzą", 0.025f, Palette.Ink, V(0f, 0.0300f, 0.052f), V(-90f, 0f, 0f));
        b.Box(V(0.12f, 0.10f, 0.012f), Palette.WoodDark, V(0f, 0.048f, -0.095f), V(-14f, 0f, 0f));

        var pillow = Pillow(V(0.030f, 0.0085f, 0.016f), 0.5f, 0.5f);
        var white = MeshKit.Mat(new Color("fbfaf4"), 0.9f);
        b.Put(pillow, white, ClassroomProps.Xf(V(-0.062f, 0.009f, 0.098f), Vector3.One, V(0f, 24f, 0f)));
        b.Put(pillow, white, ClassroomProps.Xf(V(0.026f, 0.009f, 0.108f), Vector3.One, V(0f, -12f, 0f)));
        b.Put(pillow, white, ClassroomProps.Xf(V(-0.016f, 0.024f, 0.100f), Vector3.One, V(6f, 62f, 0f)));
    }

    static void Coil(ClassroomProps.Batch b, Node3D p)
    {
        var steel = MeshKit.Mat(new Color("9aa3a6"), 0.35f, 0.35f);
        b.Round(V(0.215f, 0.022f, 0.215f), Palette.Metal, V(0f, 0.011f, 0f));
        b.Put(b.RoundM, steel, ClassroomProps.Xf(V(0f, 0.028f, 0f), V(0.178f, 0.014f, 0.178f)));
        for (int i = -1; i <= 1; i += 2)
        {
            b.Box(V(0.020f, 0.088f, 0.030f), steel, V(i * 0.066f, 0.076f, 0f));
            b.Round(V(0.017f, 0.006f, 0.017f), Palette.Ink, V(i * 0.066f, 0.092f, 0.016f), V(90f, 0f, 0f), false);
            b.Round(V(0.020f, 0.006f, 0.020f), Gold, V(i * 0.050f, 0.037f, 0.058f), default, false);
        }
        const int turns = 6, step = 14;
        var wire = new Vector3[turns * step + 3];
        wire[0] = V(-0.066f, 0.112f, 0f);
        for (int i = 0; i <= turns * step; i++)
        {
            float a = i / (float)step * Mathf.Tau, u = i / (float)(turns * step);
            wire[i + 1] = V(Mathf.Lerp(-0.047f, 0.047f, u), 0.122f - Mathf.Cos(a) * 0.044f, Mathf.Sin(a) * 0.044f);
        }
        wire[^1] = V(0.066f, 0.112f, 0f);
        MeshKit.Add(p, Rope(wire, _ => 0.0068f, 7), CoilGlow, Vector3.Zero);
        // bawełna przewleczona przez środek
        var wick = Smooth(16, V(-0.112f, 0.052f, 0.030f), V(-0.090f, 0.100f, 0.014f), V(-0.045f, 0.122f, 0f), V(0.045f, 0.122f, 0f), V(0.090f, 0.100f, 0.014f), V(0.112f, 0.052f, 0.030f));
        MeshKit.Add(p, Rope(wick, s => 0.024f - 0.010f * Mathf.Abs(2f * s - 1f), 10), MeshKit.Mat(new Color("f7f3e8"), 1f), Vector3.Zero);
    }

    static void Filter(ClassroomProps.Batch b, Node3D p)
    {
        var tilt = MeshKit.Pivot(p, V(-0.030f, 0.018f, 0f), "Probowka");
        tilt.RotationDegrees = V(-6f, 0f, -13f);
        var t = new ClassroomProps.Batch();
        const float r = 0.036f;
        t.Ball(2f * r - 0.012f, new Color("f4efe2"), V(0f, r, 0f));
        t.Round(V(0.060f, 0.026f, 0.060f), new Color("f4efe2"), V(0f, 0.045f, 0f));
        t.Round(V(0.060f, 0.074f, 0.060f), new Color("24242a"), V(0f, 0.095f, 0f));
        t.Round(V(0.060f, 0.030f, 0.060f), new Color("7fae5a"), V(0f, 0.147f, 0f));
        t.Round(V(0.060f, 0.020f, 0.060f), new Color("f4efe2"), V(0f, 0.172f, 0f));
        t.Round(V(0.062f, 0.034f, 0.062f), Kraft, V(0f, 0.224f, 0f));                   // korek z rurką
        var rnd = new Random(9);
        var grain = Crumple();
        for (int i = 0; i < 26; i++)
        {
            float a = i * 2.4f, y = 0.064f + 0.062f * (float)rnd.NextDouble();
            t.Put(grain, MeshKit.Mat(new Color(i % 3 == 0 ? "3a3b44" : "17171b")), ClassroomProps.Xf(V(Mathf.Sin(a) * 0.0285f, y, Mathf.Cos(a) * 0.0285f), Vector3.One * 0.011f), false);
        }
        t.Flush(tilt);

        var glass = MeshKit.NewMat(new Color(0.80f, 0.94f, 1f, 0.24f), 0.04f);
        (float r, float y)[] wall = { (0f, 0f), (0.015f, 0.003f), (0.027f, 0.012f), (0.034f, 0.026f), (r, 0.042f), (r, 0.214f), (0.040f, 0.220f) };
        MeshKit.Add(tilt, Lathe(wall, 24), glass, Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        MeshKit.Add(tilt, new TorusMesh { InnerRadius = 0.033f, OuterRadius = 0.043f, Rings = 24, RingSegments = 8 }, MeshKit.Mat(new Color("cfe4ea"), 0.2f), V(0f, 0.218f, 0f));
        MeshKit.Add(tilt, Rope(Smooth(12, V(0f, 0.232f, 0f), V(0f, 0.268f, 0f), V(0.012f, 0.292f, 0f), V(0.056f, 0.308f, 0f)), _ => 0.009f, 9), MeshKit.Mat(Palette.Red, 0.5f), Vector3.Zero);
        // naklejka z pracowni
        MeshKit.Box(tilt, V(0.052f, 0.030f, 0.003f), Palette.Paper, V(0f, 0.170f, r + 0.002f), V(0f, 0f, 3f)).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Write(tilt, "chem.", 0.019f, Palette.Ink, V(0f, 0.170f, r + 0.0042f), V(0f, 0f, 3f));
    }

    static void LedCap(ClassroomProps.Batch b, Node3D p)
    {
        // światełko diody ucieka szparą spod naparstka
        b.Put(b.RoundM, MeshKit.Mat(Palette.VapeLed, 0.4f, 0f, 1.7f), ClassroomProps.Xf(V(0f, 0.004f, 0f), V(0.158f, 0.008f, 0.158f)), false);
        var cap = MeshKit.Pivot(p, V(0f, 0.010f, 0f), "Naparstek");
        cap.RotationDegrees = V(-5f, 0f, 4f);
        (float r, float y)[] body =
        {
            (0f, 0f), (0.080f, 0f), (0.084f, 0.006f), (0.084f, 0.014f), (0.078f, 0.020f), (0.072f, 0.070f), (0.063f, 0.120f), (0.054f, 0.140f), (0.036f, 0.153f), (0f, 0.158f),
        };
        MeshKit.Add(cap, Lathe(body, 30), MeshKit.Mat(new Color("d8b765"), 0.32f, 0.35f), Vector3.Zero);
        var t = new ClassroomProps.Batch();
        var pit = MeshKit.Mat(new Color("94742f"));
        for (int row = 0; row < 3; row++)                                              // dołki
            for (int i = 0; i < 16; i++)
            {
                float a = (i + row * 0.5f) * Mathf.Tau / 16f, y = 0.092f + row * 0.017f, rad = Mathf.Lerp(0.0682f, 0.0600f, row * 0.5f);
                t.Put(t.BallM, pit, ClassroomProps.Xf(V(Mathf.Sin(a) * rad, y, Mathf.Cos(a) * rad), Vector3.One * 0.0085f), false);
            }
        t.Flush(cap);
        // taśma izolacyjna z odklejonym końcem
        (float r, float y)[] band = { (0.0765f, 0.028f), (0.0805f, 0.029f), (0.0765f, 0.074f), (0.0725f, 0.075f) };
        MeshKit.Add(cap, Lathe(band, 30), MeshKit.Mat(TapeBlue, 0.35f), Vector3.Zero);
        var end = Smooth(8, V(0.030f, 0.051f, 0.074f), V(0.062f, 0.052f, 0.070f), V(0.092f, 0.055f, 0.080f), V(0.104f, 0.060f, 0.104f));
        MeshKit.Add(cap, Surf(7, 7, (u, v) => end[Mathf.RoundToInt(v * 7f)] + V(0f, (u - 0.5f) * 0.044f, -0.010f * u * (1f - u)), false), TapeBoth(), Vector3.Zero);
    }

    static StandardMaterial3D TapeBoth()
    {
        var m = MeshKit.NewMat(TapeBlue, 0.35f);
        m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        return m;
    }

    // ---------- podstawki ----------

    /// To, co zostaje na ladzie, gdy towar odlatuje: podstawka i drobiazgi obok. p to środek podstawki na wysokości blatu.
    /// Zwraca wysokość, na której stoi towar.
    public static float Stand(ClassroomProps.Batch b, ItemId id, Vector3 p, bool high)
    {
        float h;
        b.At(p);
        if (high)                                                                      // skrzynka po owocach, bliżej okienka
        {
            h = 0.135f;
            b.Box(V(0.300f, h - 0.012f, 0.250f), new Color("8a5930"), V(0f, (h - 0.012f) * 0.5f, 0f));
            b.Box(V(0.316f, 0.014f, 0.266f), Palette.Wood, V(0f, h - 0.007f, 0f));
        }
        else
        {
            h = 0.034f;
            b.Round(V(0.285f, 0.020f, 0.285f), Palette.WoodDark, V(0f, 0.010f, 0f));
            b.Round(V(0.268f, 0.016f, 0.268f), Palette.Wood, V(0f, 0.026f, 0f));
        }
        b.At(p + V(0f, h, 0f));
        switch (id)
        {
            case ItemId.Tube:
                foreach (float t in new[] { 0.22f, 0.78f })                             // widełki
                {
                    var at = Barrel(t);
                    var knot = V(at.X, at.Y - 0.036f, 0f);
                    b.Tube(V(at.X, 0f, 0f), knot, 0.0065f, Gold);
                    b.Tube(knot, V(at.X, at.Y + 0.010f, 0.034f), 0.0055f, Gold);
                    b.Tube(knot, V(at.X, at.Y + 0.010f, -0.034f), 0.0055f, Gold);
                }
                b.Tube(V(-0.085f, 0.005f, 0.088f), V(0.070f, 0.005f, 0.098f), 0.0045f, TapeBlue);   // wyjęty wkład
                b.Tube(V(0.070f, 0.005f, 0.098f), V(0.092f, 0.005f, 0.0995f), 0.0028f, Gold, false);
                break;
            case ItemId.Pellets:
                var wad = Crumple();
                b.Put(wad, MeshKit.Mat(Palette.Paper, 0.95f), ClassroomProps.Xf(V(-0.118f, 0.022f, 0.094f), Vector3.One * 0.046f, V(20f, 40f, 0f)));
                break;
            case ItemId.Filter:
                b.Box(V(0.135f, 0.034f, 0.085f), Palette.WoodDark, V(-0.022f, 0.017f, 0f));
                b.Round(V(0.088f, 0.002f, 0.070f), new Color("2a1b10"), V(-0.026f, 0.0350f, 0f), default, false);
                break;
            case ItemId.LedCap:
                var roll = new TorusMesh { InnerRadius = 0.020f, OuterRadius = 0.040f, Rings = 22, RingSegments = 8 };
                b.Put(roll, MeshKit.Mat(TapeBlue, 0.35f), ClassroomProps.Xf(V(-0.112f, 0.012f, 0.078f), Vector3.One));
                break;
        }
        return h;
    }

    // ---------- siatki ----------

    /// Bryła obrotowa z profilu (promień, wysokość).
    public static ArrayMesh Lathe((float r, float y)[] prof, int sides) => Surf(sides, prof.Length - 1, (a, v) =>
    {
        var q = prof[Mathf.RoundToInt(v * (prof.Length - 1))];
        return new Vector3(Mathf.Sin(a) * q.r, q.y, Mathf.Cos(a) * q.r);
    });

    /// Poduszka: superelipsoida o półosiach r.
    public static ArrayMesh Pillow(Vector3 r, float ev, float eh) => Surf(20, 12, (a, v) =>
    {
        float th = v * Mathf.Pi, ring = v <= 0f || v >= 1f ? 0f : Mathf.Pow(Mathf.Sin(th), ev);
        return new Vector3(r.X * ring * SignPow(Mathf.Sin(a), eh), r.Y * SignPow(Mathf.Cos(th), ev), -r.Z * ring * SignPow(Mathf.Cos(a), eh));
    });

    static float SignPow(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);

    /// n punktów gładkiej krzywej przez podane punkty.
    public static Vector3[] Smooth(int n, params Vector3[] p)
    {
        var o = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1) * (p.Length - 1);
            int k = Math.Min((int)t, p.Length - 2);
            o[i] = p[k].CubicInterpolate(p[k + 1], p[Math.Max(k - 1, 0)], p[Math.Min(k + 2, p.Length - 1)], t - k);
        }
        return o;
    }

    /// Zamknięta rurka przez punkty c; r(s) to promień dla s w 0..1.
    public static ArrayMesh Rope(Vector3[] c, Func<float, float> r, int sides = 8)
    {
        int m = c.Length;
        var n1 = new Vector3[m];
        var n2 = new Vector3[m];
        var side = Vector3.Zero;
        for (int i = 0; i < m; i++)
        {
            var d = (c[Math.Min(i + 1, m - 1)] - c[Math.Max(i - 1, 0)]).Normalized();
            if (i == 0) side = d.Cross(Mathf.Abs(d.Y) < 0.9f ? Vector3.Up : Vector3.Right);
            side = (side - d * side.Dot(d)).Normalized();
            n1[i] = side;
            n2[i] = d.Cross(side);
        }
        return Surf(sides, m + 1, (a, v) =>
        {
            int j = Mathf.RoundToInt(v * (m + 1)), i = Mathf.Clamp(j - 1, 0, m - 1);
            if (j == 0 || j == m + 1) return c[i];
            return c[i] + (n1[i] * Mathf.Cos(a) + n2[i] * Mathf.Sin(a)) * r(i / (float)(m - 1));
        });
    }

    /// Powierzchnia parametryczna, v w [0, 1] wzdłuż. wrap: pierwszy parametr to kąt [0, 2π) i brzegi się zszywają,
    /// bez wrap: ułamek [0, 1] i otwarty płat. Zwrot ścianek na zewnątrz ustala sama (bryła lub wypukły płat).
    public static ArrayMesh Surf(int nu, int nv, Func<float, float, Vector3> f, bool wrap = true)
    {
        int cols = nu + 1, rows = nv + 1;
        var p = new Vector3[cols * rows];
        var n = new Vector3[p.Length];
        var uv = new Vector2[p.Length];
        var center = Vector3.Zero;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                int at = j * cols + i;
                float v = j == nv ? 1f : (float)j / nv;
                p[at] = f(wrap ? (i % nu) * Mathf.Tau / nu : (float)i / nu, v);
                uv[at] = new Vector2((float)i / nu, v);
                center += p[at];
            }
        center /= p.Length;

        var idx = new int[nu * nv * 6];
        float volume = 0f;
        int w = 0;
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                int a = j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                volume += Tri(p, n, center, b, a, c) + Tri(p, n, center, b, c, d);
                idx[w++] = b; idx[w++] = a; idx[w++] = c;
                idx[w++] = b; idx[w++] = c; idx[w++] = d;
            }
        if (volume < 0f)
        {
            for (int i = 0; i < idx.Length; i += 3) (idx[i + 1], idx[i + 2]) = (idx[i + 2], idx[i + 1]);
            for (int i = 0; i < n.Length; i++) n[i] = -n[i];
        }

        // zszycie normalnych na szwie i na biegunach
        if (wrap)
        {
            for (int j = 0; j < rows; j++)
            {
                var s = n[j * cols] + n[j * cols + nu];
                n[j * cols] = n[j * cols + nu] = s;
            }
            for (int e = 0; e < 2; e++)
            {
                int row = e * nv * cols;
                if (p[row].DistanceTo(p[row + 1]) > 1e-5f || p[row].DistanceTo(p[row + nu / 2]) > 1e-5f) continue;
                var sum = Vector3.Zero;
                for (int i = 0; i < nu; i++) sum += n[row + i];
                for (int i = 0; i < cols; i++) n[row + i] = sum;
            }
        }
        for (int i = 0; i < n.Length; i++) n[i] = n[i].LengthSquared() > 1e-20f ? n[i].Normalized() : Vector3.Up;

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = p;
        arrays[(int)Mesh.ArrayType.Normal] = n;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// Dodaje normalną trójkąta (przód = zgodnie z ruchem wskazówek zegara) i zwraca jego udział w objętości.
    static float Tri(Vector3[] p, Vector3[] n, Vector3 center, int x, int y, int z)
    {
        var m = (p[z] - p[x]).Cross(p[y] - p[x]);
        n[x] += m; n[y] += m; n[z] += m;
        return (p[x] - center).Dot(m);
    }

    public static ImageTexture Tex(int w, int h, Func<int, int, Color> f)
    {
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                img.SetPixel(x, y, f(x, y));
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    public static StandardMaterial3D TexMat(Texture2D t, Vector3 scale, float rough = 0.9f)
    {
        var m = MeshKit.NewMat(Colors.White, rough);
        m.AlbedoTexture = t;
        m.Uv1Scale = scale;
        return m;
    }
}
