using System;
using Godot;

namespace OstatniaLawka;

/// Wystrój knajpy i kufle. Układ lokalny PubRoom: środek stołu w (0, 0, 0), gracz siedzi od strony +Z, bar i okno są na ścianie -Z.
public static class PubProps
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);

    public const float TableR = 0.53f, TableY = 0.74f;
    const float HalfW = 3.4f, BackZ = -2.65f, FrontZ = 2.3f, Ceil = 2.75f, Wall = 0.25f, Rail = 0.95f;

    static readonly Color Plank = new("7d4a28"), PlankB = new("6f4123"), PlankC = new("8b5530"), Dark = new("3f2616"), Ochre = new("80634a"), Brass = new("c9a24a"), Cream = new("efe6d2"), Bulb = new("ffd08a");

    // ================= kufel =================

    public const float MugH = 0.132f, MugR = 0.043f, GripY = 0.068f, GripX = 0.074f;      // GripX: jak daleko od osi jest ucho
    const float BeerY0 = 0.014f, BeerH = 0.098f;

    /// Kufel: początek układu pod dnem, ucho w +X. Poziom piwa opada po każdym łyku.
    public sealed class Mug
    {
        public readonly Node3D Root;
        readonly MeshInstance3D _beer, _foam;
        float _level = -1f;

        static ArrayMesh? _glass, _ear, _head;
        static CylinderMesh? _fill;

        public Mug(Node3D parent, Color beer, Color foam)
        {
            Root = MeshKit.Pivot(parent, Vector3.Zero, "Kufel");
            var glass = MeshKit.Mat(new Color(0.95f, 0.97f, 1f, 0.12f), 0.08f);
            // gruba szklana skorupa: na zewnątrz brzuszek, w środku ścianka, żeby przy przechyle było widać wnętrze
            _glass ??= ShopItems.Lathe(new[]
            {
                (0f, 0f), (0.040f, 0f), (0.0445f, 0.006f), (0.0425f, 0.018f), (MugR, 0.045f), (0.0445f, 0.085f), (0.0435f, 0.124f), (0.0425f, MugH), (0.0395f, 0.130f), (0.0390f, 0.020f), (0f, 0.014f),
            }, 28);
            _ear ??= ShopItems.Rope(ShopItems.Smooth(20, V(0.040f, 0.108f, 0f), V(0.064f, 0.113f, 0f), V(GripX, 0.095f, 0f), V(GripX, 0.045f, 0f), V(0.063f, 0.026f, 0f), V(0.040f, 0.030f, 0f)), _ => 0.0068f, 10);
            // czapa piany: garbata kopuła, z jednej strony spływa po szkle
            _head ??= ShopItems.Surf(28, 10, (a, v) =>
            {
                float lump = 0.0022f * Mathf.Cos(5f * a + 1f) + 0.0016f * Mathf.Cos(9f * a + 9f * v), drip = Mathf.Max(0f, Mathf.Cos(a - 2.6f));
                lump *= Mathf.Min(1f, 2.5f * v);                          // na czubku gładko, bez zagnieceń
                float r = 0.0465f * Mathf.Sqrt(Mathf.Sin(Mathf.Min(v * 1.25f, 1f) * Mathf.Pi * 0.5f)) + lump * v;
                float y = v <= 0.8f ? 0.024f * Mathf.Cos(v * 1.25f * Mathf.Pi * 0.5f) + lump : -(v - 0.8f) * (0.040f + 0.16f * drip * drip * drip);
                return V(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
            });
            _fill ??= new CylinderMesh { TopRadius = 0.0385f, BottomRadius = 0.0380f, Height = 1f, RadialSegments = 24, Rings = 1 };

            var b = MeshKit.Add(Root, _glass, glass, Vector3.Zero);
            b.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            MeshKit.Add(Root, _ear, MeshKit.Mat(new Color(0.93f, 0.95f, 0.98f, 0.34f), 0.08f), Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _beer = MeshKit.Add(Root, _fill, MeshKit.Mat(beer, 0.25f, 0f, 0.30f), Vector3.Zero);
            _foam = MeshKit.Add(Root, _head, MeshKit.Mat(foam, 0.95f), Vector3.Zero);
            Level = 1f;
        }

        /// 1 = pełny z czapą nad brzegiem, 0 = dno.
        public float Level
        {
            get => _level;
            set
            {
                value = Mathf.Clamp(value, 0.12f, 1f);
                if (value == _level) return;
                _level = value;
                float h = BeerH * value;
                _beer.Scale = V(1f, h, 1f);
                _beer.Position = V(0f, BeerY0 + 0.5f * h, 0f);
                // poniżej brzegu piana musi zmieścić się w szkle
                float inside = Mathf.Clamp((1f - value) / 0.08f, 0f, 1f);
                _foam.Scale = V(Mathf.Lerp(1f, 0.80f, inside), Mathf.Lerp(1f, 0.55f, inside), Mathf.Lerp(1f, 0.80f, inside));
                _foam.Position = V(0f, BeerY0 + h + 0.018f, 0f);
            }
        }
    }

    // ================= tekstury =================

    static float Hash(int x, int y)
    {
        float s = Mathf.Sin(x * 127.1f + y * 311.7f) * 437.585f;
        return s - Mathf.Floor(s);
    }

    static ImageTexture? _bricks;

    /// Cegły: kafel 1 m x 0,64 m, osiem warstw. Obie ściany mają wspólną teksturę.
    static StandardMaterial3D Bricks(float w, float h)
    {
        Color[] tone = { new("6f4233"), new("66392d"), new("784a39"), new("5d352b"), new("82543f") };
        Color mortar = new("4d3c32");
        _bricks ??= ShopItems.Tex(256, 160, (x, y) =>
        {
            int row = y / 20, fy = y % 20, sx = (x + (row % 2) * 32) % 256, col = sx / 64, fx = sx % 64;
            float grain = 0.93f + 0.14f * Hash(x / 2, y / 2);
            if (fx < 3 || fy < 3) return mortar * grain;
            var c = tone[(int)(Hash(col * 7 + 3, row * 5 + 1) * tone.Length) % tone.Length];
            float edge = fx < 5 || fy < 5 ? 1.12f : fx > 61 || fy > 17 ? 0.86f : 1f;
            return c * (grain * edge);
        });
        return ShopItems.TexMat(_bricks, V(w, h / 0.64f, 1f), 0.95f);
    }

    /// Deski wzdłuż X: rows na kafel, słoje i ciemne szpary.
    static ImageTexture Boards(Color a, Color b, int rows)
    {
        int step = 160 / rows;
        return ShopItems.Tex(256, 160, (x, y) =>
        {
            int row = y / step, fy = y % step;
            float shift = Hash(row, 17) * 256f, u = x * Mathf.Tau / 256f;
            float wave = 2.2f * Mathf.Sin(u + shift) + 1.1f * Mathf.Sin(3f * u + shift * 1.7f);
            float ring = 0.5f + 0.5f * Mathf.Sin((fy + wave) * 0.85f + shift);
            var c = a.Lerp(b, 0.25f + 0.5f * Hash(row, 5) + 0.25f * ring);
            float gap = fy < 1 ? 0.45f : fy < 2 || fy == step - 1 ? 0.78f : 1f;
            return c * (gap * (0.95f + 0.08f * Hash(x / 6, y)));
        });
    }

    /// Wieczór za oknem: zmierzch, ośnieżone dachy, światła w oknach.
    static StandardMaterial3D Dusk()
    {
        Color top = new("16204a"), low = new("6a5a92"), glow = new("d98a6a"), roof = new("232a4a"), snow = new("aebbe0"), lit = new("ffcf7a");
        float Roof(int x) => 58f + 12f * Hash(x / 19, 3) + 0.45f * Mathf.Abs(x % 19 - 9);        // y dachu, im większe tym niżej
        var tex = ShopItems.Tex(96, 112, (x, y) =>
        {
            float r = Roof(x);
            if (y < r - 3f)
            {
                float k = y / 62f;
                var c = top.Lerp(low, Mathf.Min(1f, k * 1.2f)).Lerp(glow, Mathf.Clamp((k - 0.68f) * 1.6f, 0f, 0.55f));
                float mx = x - 70f, my = y - 18f;
                return mx * mx + my * my < 30f ? new Color("fff2cf") : c;
            }
            if (y < r + 1f) return snow;
            if (y > 103) return snow;
            int wx = x % 19, wy = (y - 70) % 13;
            bool pane = y > 73 && wx is (> 3 and < 8) or (> 10 and < 15);
            return pane && wy is (> 2 and < 9) && Hash(x / 19 * 3 + wx / 9, (y - 70) / 13) > 0.38f ? lit : roof;
        });
        var m = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = tex };
        return m;
    }

    /// Płatki śniegu na przezroczystym tle; PubRoom przesuwa tę teksturę w dół.
    static StandardMaterial3D Flakes(int seed, float size, Vector3 tile)
    {
        var r = new Random(seed);
        var at = new (float x, float y, float r)[26];
        for (int i = 0; i < at.Length; i++) at[i] = (6f + 116f * (float)r.NextDouble(), 6f + 116f * (float)r.NextDouble(), size * (0.7f + 0.6f * (float)r.NextDouble()));
        var img = Image.CreateEmpty(128, 128, false, Image.Format.Rgba8);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float a = 0f;
                foreach (var f in at)
                {
                    float dx = x - f.x, dy = y - f.y;
                    a = Mathf.Max(a, 1f - (dx * dx + dy * dy) / (f.r * f.r));
                }
                img.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp(a * 1.6f, 0f, 1f)));
            }
        img.GenerateMipmaps();
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoTexture = ImageTexture.CreateFromImage(img),
            AlbedoColor = new Color(0.92f, 0.95f, 1f, 0.85f),
            Uv1Scale = tile,
        };
    }

    /// Miękka plama światła na ścianie za lampkami i półką (dodawana, bez prawdziwej lampy).
    static StandardMaterial3D Halo(Color c, float power) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        AlbedoTexture = ShopItems.Tex(64, 64, (x, y) =>
        {
            float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f, k = Mathf.Max(0f, 1f - Mathf.Sqrt(dx * dx + dy * dy));
            return Colors.Black.Lerp(Colors.White, k * k * (3f - 2f * k));
        }),
        AlbedoColor = new Color(c, power),
    };

    // ================= sala =================

    /// Zamknięta bryła: słońce sali lekcyjnej świeci na całą scenę, więc ściany i sufit muszą je zatrzymać.
    public static void Shell(ClassroomProps.Batch b, Node3D root)
    {
        b.At(Vector3.Zero);
        b.Slab(-HalfW - Wall, HalfW + Wall, Ceil, Ceil + Wall, BackZ - Wall, FrontZ + Wall, new Color("6b4a30"));
        b.Slab(-HalfW - Wall, HalfW + Wall, -0.2f, -0.01f, BackZ - Wall, FrontZ + Wall, Dark);
        b.Slab(-HalfW - Wall, HalfW + Wall, -0.2f, Ceil, BackZ - Wall, BackZ, Dark);
        b.Slab(-HalfW - Wall, HalfW + Wall, -0.2f, Ceil, FrontZ, FrontZ + Wall, Ochre);
        b.Slab(-HalfW - Wall, -HalfW, -0.2f, Ceil, BackZ - Wall, FrontZ + Wall, Dark);
        b.Slab(HalfW, HalfW + Wall, -0.2f, Ceil, BackZ - Wall, FrontZ + Wall, Ochre);

        const float w = 2f * HalfW, l = FrontZ - BackZ, mid = (FrontZ + BackZ) * 0.5f, up = Ceil - Rail;
        Quiet(MeshKit.Add(root, new PlaneMesh { Size = new Vector2(w, l) }, ShopItems.TexMat(Boards(new Color("6d452a"), new Color("8a5a36"), 8), V(w / 1.6f, l / 1.1f, 1f), 0.6f), V(0f, 0f, mid), null, "Podloga"));
        Quiet(MeshKit.Add(root, new QuadMesh { Size = new Vector2(w, up) }, Bricks(w, up), V(0f, Rail + up * 0.5f, BackZ + 0.002f), null, "Cegly"));
        Quiet(MeshKit.Add(root, new QuadMesh { Size = new Vector2(l, up) }, Bricks(l, up), V(-HalfW + 0.002f, Rail + up * 0.5f, mid), V(0f, 90f, 0f), "CeglyBok"));

        // boazeria z listwą i belki pod sufitem
        Color[] board = { Plank, PlankB, PlankC, PlankB };
        for (int i = 0; i < 48; i++) b.Box(V(0.136f, Rail, 0.02f), board[i * 7 % 4], V(-HalfW + 0.0708f + i * 0.1417f, Rail * 0.5f, BackZ + 0.01f), default, false);
        for (int i = 0; i < 35; i++)
            for (int s = -1; s <= 1; s += 2)
                b.Box(V(0.02f, Rail, 0.136f), board[(i * 5 + 1) % 4], V(s * (HalfW - 0.01f), Rail * 0.5f, BackZ + 0.0708f + i * 0.1414f), default, false);
        b.Slab(-HalfW, HalfW, Rail, Rail + 0.045f, BackZ, BackZ + 0.045f, Dark);
        for (int s = -1; s <= 1; s += 2) b.Box(V(0.045f, 0.045f, l), Dark, V(s * (HalfW - 0.0225f), Rail + 0.0225f, mid));
        foreach (float x in new[] { -2.55f, -0.85f, 0.85f, 2.55f }) b.Box(V(0.15f, 0.17f, l), Dark, V(x, Ceil - 0.085f, mid));
    }

    static MeshInstance3D Quiet(MeshInstance3D m)
    {
        m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return m;
    }

    /// Okno z wieczorem, zasłonami i parapetem. Zwraca dwie warstwy śniegu.
    public static StandardMaterial3D[] Window(ClassroomProps.Batch b, Node3D root)
    {
        const float x = -1.83f, y = 1.63f, w = 1.02f, h = 1.12f;
        Quiet(MeshKit.Add(root, new QuadMesh { Size = new Vector2(w, h) }, Dusk(), V(x, y, BackZ + 0.012f), null, "Wieczor"));
        var snow = new[] { Flakes(3, 1.7f, V(1.5f, 1.65f, 1f)), Flakes(8, 2.1f, V(0.9f, 1f, 1f)) };
        for (int i = 0; i < 2; i++) Quiet(MeshKit.Add(root, new QuadMesh { Size = new Vector2(w, h) }, snow[i], V(x, y, BackZ + 0.018f + 0.008f * i)));

        b.At(V(x, y, BackZ));
        Color paint = new("d9c49c");
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(V(0.075f, h + 0.15f, 0.09f), paint, V(s * (w * 0.5f + 0.03f), 0f, 0.045f));
            b.Box(V(w + 0.13f, 0.075f, 0.09f), paint, V(0f, s * (h * 0.5f + 0.035f), 0.045f));
            b.Box(V(w * 0.40f, 0.030f, 0.012f), MeshKit.Mat(new Color("e6edf8"), 0.9f, 0f, 0.25f), V(s * w * 0.27f, -h * 0.5f + 0.015f, 0.040f), V(0f, 0f, s * -2.5f), false);   // śnieg w kątach szyby
            // zasłony: pionowe wałki, związane w połowie
            for (int i = 0; i < 5; i++)
            {
                float cx = s * (w * 0.5f + 0.13f - i * 0.045f), tie = s * (w * 0.5f + 0.115f - i * 0.012f);
                var red = i % 2 == 0 ? new Color("8e2f2a") : new Color("7a2623");
                b.Tube(V(cx, 0.66f, 0.125f + 0.012f * (i % 2)), V(tie, -0.10f, 0.13f), 0.030f, red);
                b.Tube(V(tie, -0.10f, 0.13f), V(s * (w * 0.5f + 0.13f - i * 0.030f), -0.62f, 0.125f + 0.012f * (i % 2)), 0.030f, red);
            }
            b.Box(V(0.105f, 0.035f, 0.085f), Brass, V(s * (w * 0.5f + 0.09f), -0.10f, 0.13f));
        }
        b.Box(V(0.040f, h, 0.045f), paint, V(0f, 0f, 0.045f));
        b.Box(V(w, 0.036f, 0.045f), paint, V(0f, 0.18f, 0.045f));
        b.Tube(V(-0.80f, 0.67f, 0.13f), V(0.80f, 0.67f, 0.13f), 0.014f, Brass);
        for (int s = -1; s <= 1; s += 2) b.Ball(0.045f, Brass, V(s * 0.80f, 0.67f, 0.13f));
        b.Box(V(w + 0.26f, 0.045f, 0.24f), paint, V(0f, -h * 0.5f - 0.085f, 0.12f));
        Candle(b, V(x + 0.30f, y - h * 0.5f - 0.062f, BackZ + 0.15f), 0.075f);
        ClassroomProps.Cactus(b, V(x - 0.24f, y - h * 0.5f - 0.062f, BackZ + 0.15f));
        return snow;
    }

    static void Candle(ClassroomProps.Batch b, Vector3 p, float h)
    {
        b.At(p);
        b.Round(V(0.075f, 0.008f, 0.075f), Brass, V(0f, 0.004f, 0f));
        b.Round(V(0.036f, h, 0.036f), Cream, V(0f, 0.008f + h * 0.5f, 0f));
        b.Put(b.BallM, MeshKit.Mat(new Color("ffb347"), 0.6f, 0f, 3.2f), ClassroomProps.Xf(V(0f, h + 0.026f, 0f), V(0.013f, 0.032f, 0.013f)), false);
    }

    /// Tablica z promocją dnia.
    public static void Offer(ClassroomProps.Batch b, Node3D root)
    {
        const float x = 0.02f, y = 1.70f, w = 0.96f, h = 0.68f;
        b.At(V(x, y, BackZ));
        b.Box(V(w, h, 0.03f), Palette.WoodDark, V(0f, 0f, 0.022f));
        b.Box(V(w - 0.09f, h - 0.09f, 0.01f), new Color("25332e"), V(0f, 0f, 0.036f));
        b.Box(V(w * 0.72f, 0.022f, 0.045f), Palette.WoodDark, V(0f, -h * 0.5f + 0.006f, 0.045f));
        b.Box(V(0.045f, 0.012f, 0.012f), Palette.Chalk, V(-0.14f, -h * 0.5f + 0.023f, 0.052f), V(0f, 14f, 0f), false);
        b.Box(V(0.036f, 0.012f, 0.012f), new Color("f3c766"), V(-0.05f, -h * 0.5f + 0.023f, 0.050f), V(0f, -20f, 0f), false);
        const float z = BackZ + 0.0435f;
        ShopItems.Write(root, "Dziś:", 0.115f, Palette.Chalk, V(x - 0.24f, y + 0.185f, z), V(0f, 0f, 3f));
        ShopItems.Write(root, "po egzaminie", 0.115f, Palette.Chalk, V(x, y + 0.035f, z), V(0f, 0f, 1f));
        ShopItems.Write(root, "-20%", 0.205f, new Color("f3c766"), V(x - 0.02f, y - 0.155f, z), V(0f, 0f, -2f));
        // kredowy kufelek
        b.At(V(x + 0.27f, y + 0.195f, BackZ + 0.042f), 0f);
        foreach (float s in new[] { -0.030f, 0.030f }) b.Box(V(0.007f, 0.085f, 0.002f), Palette.Chalk, V(s, 0f, 0f), default, false);
        b.Box(V(0.062f, 0.007f, 0.002f), Palette.Chalk, V(0f, -0.042f, 0f), default, false);
        for (int i = 0; i < 3; i++) b.Ball(0.026f, Palette.Chalk, V((i - 1) * 0.022f, 0.046f + 0.005f * (i % 2), -0.010f), false);
        b.Box(V(0.028f, 0.007f, 0.002f), Palette.Chalk, V(0.044f, 0.020f, 0f), default, false);
        b.Box(V(0.028f, 0.007f, 0.002f), Palette.Chalk, V(0.044f, -0.018f, 0f), default, false);
        b.Box(V(0.007f, 0.044f, 0.002f), Palette.Chalk, V(0.058f, 0f, 0f), default, false);
    }

    /// Tarcza: tekstura we współrzędnych biegunowych (x = kąt, y = promień), więc pola mają ostre brzegi.
    public static void Dartboard(ClassroomProps.Batch b, Node3D root)
    {
        const float R = 0.215f;
        var at = V(-0.86f, 1.87f, BackZ);
        Color black = new("1d1b19"), cream = new("e9dcb8"), red = new("b8342a"), green = new("2f6b45");
        var tex = ShopItems.Tex(160, 64, (x, y) =>
        {
            float q = (y + 0.5f) / 64f;
            bool odd = ((x + 4) / 8) % 2 == 0;
            if (q < 0.05f) return red;
            if (q < 0.11f) return green;
            if (q > 0.86f) return black;
            bool band = q is (> 0.46f and < 0.53f) or > 0.79f;
            return band ? (odd ? red : green) : odd ? black : cream;
        });
        var disc = ShopItems.Surf(60, 6, (a, v) => V(Mathf.Sin(a) * R * v, Mathf.Cos(a) * R * v, 0.012f * (1f - v * v)));
        b.At(at);
        b.Round(V(0.50f, 0.03f, 0.50f), Dark, V(0f, 0f, 0.015f), V(90f, 0f, 0f));
        b.Round(V(0.45f, 0.03f, 0.45f), black, V(0f, 0f, 0.030f), V(90f, 0f, 0f));
        MeshKit.Add(root, disc, ShopItems.TexMat(tex, Vector3.One, 0.9f), at + V(0f, 0f, 0.046f), null, "Tarcza");
        Dart(b, at + V(0.045f, 0.035f, 0.055f), new Color("d0453a"), 8f, -14f);
        Dart(b, at + V(-0.085f, -0.060f, 0.053f), new Color("e0a63a"), -10f, -18f);
        Dart(b, at + V(0.305f, -0.165f, 0.004f), new Color("3d8ec9"), 16f, -24f);                 // ta poszła w ścianę
    }

    static void Dart(ClassroomProps.Batch b, Vector3 p, Color c, float yaw, float drop)
    {
        b.Origin = new Transform3D(Basis.FromEuler(V(Mathf.DegToRad(-drop), Mathf.DegToRad(yaw), 0f)), p);
        b.Tube(Vector3.Zero, V(0f, 0f, 0.035f), 0.0022f, Palette.MetalLight, false);
        b.Tube(V(0f, 0f, 0.030f), V(0f, 0f, 0.075f), 0.0060f, Brass, false);
        b.Tube(V(0f, 0f, 0.075f), V(0f, 0f, 0.120f), 0.0030f, Palette.Ink, false);
        b.Box(V(0.040f, 0.0025f, 0.034f), c, V(0f, 0f, 0.128f), default, false);
        b.Box(V(0.0025f, 0.040f, 0.034f), c, V(0f, 0f, 0.128f), default, false);
    }

    // ================= bar =================

    public static void Bar(ClassroomProps.Batch b, Node3D root)
    {
        const float x0 = 0.92f, x1 = HalfW, zf = -1.72f, zb = -2.10f, top = 1.06f;
        b.At(Vector3.Zero);
        // lada
        b.Slab(x0, x1, 0f, top - 0.05f, zb, zf - 0.04f, PlankB);
        for (int i = 0; i < 7; i++)
        {
            float cx = x0 + 0.20f + i * 0.36f;
            b.Box(V(0.30f, 0.62f, 0.02f), PlankC, V(cx, 0.54f, zf - 0.036f));
            b.Box(V(0.22f, 0.54f, 0.02f), Plank, V(cx, 0.54f, zf - 0.028f), default, false);
        }
        b.Slab(x0 - 0.05f, x1, top - 0.05f, top, zb - 0.04f, zf + 0.06f, new Color("9a5f33"));
        b.Tube(V(x0 - 0.02f, 0.20f, zf + 0.10f), V(x1, 0.20f, zf + 0.10f), 0.020f, Brass);
        for (int i = 0; i < 3; i++) b.Tube(V(x0 + 0.25f + i * 1.0f, 0.20f, zf - 0.02f), V(x0 + 0.25f + i * 1.0f, 0.20f, zf + 0.10f), 0.013f, Brass);

        // nalewak z trzema rączkami
        b.At(V(1.36f, top, -1.90f));
        b.Round(V(0.13f, 0.02f, 0.13f), Brass, V(0f, 0.01f, 0f));
        b.Tube(b.RoundM, V(0f, 0f, 0f), V(0f, 0.30f, 0f), 0.030f, MeshKit.Mat(Brass, 0.3f, 0.4f));
        b.Tube(b.RoundM, V(-0.19f, 0.31f, 0f), V(0.19f, 0.31f, 0f), 0.038f, MeshKit.Mat(Brass, 0.3f, 0.4f));
        for (int i = -1; i <= 1; i++)
        {
            b.Tube(V(i * 0.13f, 0.31f, 0f), V(i * 0.13f, 0.30f, 0.075f), 0.012f, Palette.MetalLight);
            b.Tube(V(i * 0.13f, 0.30f, 0.072f), V(i * 0.13f, 0.245f, 0.080f), 0.010f, Palette.MetalLight);
            b.Tube(b.RoundM, V(i * 0.13f, 0.335f, 0.020f), V(i * 0.13f, 0.455f, 0.036f), 0.017f, MeshKit.Mat(i == 0 ? Palette.Red : i < 0 ? new Color("27504a") : Cream, 0.4f));
        }

        // półki podświetlone od dołu, tył z desek
        for (int i = 0; i < 17; i++) b.Box(V(0.140f, 1.10f, 0.014f), i % 3 == 0 ? new Color("4a2d1a") : new Color("55341e"), V(1.06f + i * 0.1417f, 1.70f, BackZ + 0.012f), default, false);
        b.Slab(0.96f, 1.00f, 1.12f, 2.27f, BackZ, BackZ + 0.20f, PlankC);
        b.Slab(0.94f, x1, 2.25f, 2.30f, BackZ, BackZ + 0.23f, PlankC);
        var strip = MeshKit.Mat(new Color("ffbf6b"), 0.6f, 0f, 1.5f);
        var wash = Halo(new Color("ffa851"), 0.30f);
        foreach (float y in Shelves)
        {
            b.Slab(1.00f, x1, y - 0.026f, y, BackZ + 0.01f, BackZ + 0.20f, PlankC);
            b.Box(V(x1 - 1.04f, 0.007f, 0.010f), strip, V((x1 + 1.04f) * 0.5f, y + 0.004f, BackZ + 0.030f), default, false);
            for (int i = 0; i < 3; i++) b.Put(b.QuadM, wash, ClassroomProps.Xf(V(1.45f + i * 0.78f, y + 0.16f, BackZ + 0.022f), V(1.15f, 0.62f, 1f)), false);
        }
        Stock(b);

        // szklanki do góry dnem, stołki, lampki nad ladą
        var clear = MeshKit.Mat(new Color(0.88f, 0.94f, 1f, 0.32f), 0.1f);
        var cup = new CylinderMesh { TopRadius = 0.030f, BottomRadius = 0.036f, Height = 0.115f, RadialSegments = 18, Rings = 1 };
        for (int i = 0; i < 7; i++) b.At(Vector3.Zero).Put(cup, clear, ClassroomProps.Xf(V(1.76f + i * 0.082f, top + 0.0575f, -1.99f - 0.045f * (i % 2)), Vector3.One), false);
        foreach (float sx in new[] { 1.42f, 2.16f, 2.90f })
        {
            b.At(V(sx, 0f, -1.36f), sx * 40f);
            b.Round(V(0.34f, 0.055f, 0.34f), new Color("8e2f2a"), V(0f, 0.735f, 0f));
            b.Round(V(0.35f, 0.022f, 0.35f), Dark, V(0f, 0.700f, 0f));
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Pi * (0.25f + 0.5f * i);
                b.Tube(V(Mathf.Sin(a) * 0.10f, 0.69f, Mathf.Cos(a) * 0.10f), V(Mathf.Sin(a) * 0.19f, 0f, Mathf.Cos(a) * 0.19f), 0.016f, Dark);
            }
        }
        var globe = MeshKit.Mat(Bulb, 0.5f, 0f, 1.6f);
        foreach (float lx in new[] { 1.58f, 2.45f })
        {
            b.At(V(lx, 2.02f, -1.88f));
            b.Tube(V(0f, 0.06f, 0f), V(0f, Ceil - 2.02f, 0f), 0.005f, Palette.Ink, false);
            b.Round(V(0.060f, 0.045f, 0.060f), Brass, V(0f, 0.075f, 0f), default, false);
            b.Put(b.BallM, globe, ClassroomProps.Xf(Vector3.Zero, Vector3.One * 0.135f), false);
        }
    }

    static readonly float[] Shelves = { 1.42f, 1.85f };

    /// Butelki bez nazw: trzy kształty, kolorowe etykiety.
    static void Stock(ClassroomProps.Batch b)
    {
        var tall = ShopItems.Lathe(new[] { (0f, 0f), (0.034f, 0f), (0.036f, 0.006f), (0.036f, 0.165f), (0.030f, 0.195f), (0.014f, 0.225f), (0.013f, 0.285f), (0.016f, 0.287f), (0.016f, 0.300f), (0f, 0.300f) }, 14);
        var stout = ShopItems.Lathe(new[] { (0f, 0f), (0.045f, 0f), (0.048f, 0.008f), (0.048f, 0.110f), (0.042f, 0.140f), (0.017f, 0.165f), (0.016f, 0.205f), (0.021f, 0.207f), (0.021f, 0.235f), (0f, 0.235f) }, 14);
        var round = ShopItems.Lathe(new[] { (0f, 0f), (0.030f, 0f), (0.050f, 0.025f), (0.057f, 0.070f), (0.046f, 0.115f), (0.016f, 0.150f), (0.014f, 0.215f), (0.019f, 0.218f), (0.019f, 0.240f), (0f, 0.240f) }, 14);
        ArrayMesh[] shape = { tall, stout, round };
        float[] r = { 0.036f, 0.048f, 0.055f }, label = { 0.085f, 0.060f, 0.066f };
        Color[] glass = { new("3f7a4a"), new("a85f22"), new("c98a2e"), new("4a7fa0"), new("8a2f2a"), new("d9d2b8"), new("5a3620") };
        var rnd = new Random(23);
        foreach (float y in Shelves)
            for (float x = 1.09f; x < HalfW - 0.06f;)
            {
                int k = rnd.Next(3);
                x += r[k];
                b.At(V(x, y, BackZ + 0.115f + 0.02f * (float)rnd.NextDouble()), -20f + 40f * (float)rnd.NextDouble());
                b.Put(shape[k], MeshKit.Mat(glass[rnd.Next(glass.Length)], 0.18f), Transform3D.Identity, false);
                b.Round(V(r[k] * 2f + 0.003f, 0.052f, r[k] * 2f + 0.003f), rnd.Next(3) == 0 ? Palette.Clothes[rnd.Next(5)] : Cream, V(0f, label[k], 0f), default, false);
                x += r[k] + 0.014f + 0.030f * (float)rnd.NextDouble();
            }
    }

    // ================= reszta wystroju =================

    /// Lampki na drucie wzdłuż ściany. Zwraca materiały żarówek do mrugania.
    public static StandardMaterial3D[] Lights(Node3D root)
    {
        Color[] c = { new("ffb347"), new("ff7a4d"), new("8fd6b0") };
        var mats = new StandardMaterial3D[3];
        for (int i = 0; i < 3; i++) mats[i] = MeshKit.NewMat(c[i], 0.5f, 0f, 2f);
        var b = new ClassroomProps.Batch();
        var wire = new Vector3[73];
        const int arcs = 6, last = 72;
        for (int i = 0; i <= last; i++)
        {
            float u = i / (float)last, sag = Mathf.PosMod(u * arcs, 1f);
            wire[i] = V(Mathf.Lerp(-HalfW + 0.05f, HalfW - 0.05f, u), 2.50f - 0.62f * sag * (1f - sag), BackZ + 0.26f);
            if (i % 2 == 0) continue;
            b.Put(b.BallM, mats[i / 2 % 3], ClassroomProps.Xf(wire[i] + V(0f, -0.030f, 0f), V(0.036f, 0.050f, 0.036f)), false);
            b.Round(V(0.018f, 0.018f, 0.018f), Palette.Ink, wire[i] + V(0f, -0.004f, 0f), default, false);
        }
        Quiet(MeshKit.Add(root, ShopItems.Rope(wire, _ => 0.0040f, 5), MeshKit.Mat(Palette.Ink), Vector3.Zero, null, "Drut"));
        b.Flush(root);
        return mats;
    }

    /// Lampa nad stołem; światło ustawia PubRoom tuż pod żarówką.
    public static void Pendant(ClassroomProps.Batch b, float y)
    {
        b.At(V(0f, y, 0f));
        b.Tube(V(0f, 0.10f, 0f), V(0f, Ceil - y, 0f), 0.006f, Palette.Ink, false);
        b.Put(new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.23f, Height = 0.14f, RadialSegments = 32, Rings = 1, CapBottom = false }, MeshKit.Mat(new Color("2f6b57"), 0.35f), ClassroomProps.Xf(V(0f, 0.085f, 0f), Vector3.One), false);
        b.Round(V(0.44f, 0.004f, 0.44f), Cream, V(0f, 0.018f, 0f), default, false);
        b.Put(b.BallM, MeshKit.Mat(new Color("ffe0a6"), 0.5f, 0f, 3f), ClassroomProps.Xf(V(0f, 0.022f, 0f), V(0.13f, 0.080f, 0.13f)), false);
    }

    /// Drugi stolik, beczka, wieszak z kurtkami i obrazki: ma być trochę zagracone.
    public static void Clutter(ClassroomProps.Batch b, Node3D root)
    {
        // stolik pod oknem, ktoś dopiero co wyszedł
        b.At(V(-1.72f, 0f, -1.80f));
        b.Round(V(0.72f, 0.035f, 0.72f), new Color("8a552f"), V(0f, 0.722f, 0f));
        b.Round(V(0.07f, 0.71f, 0.07f), Dark, V(0f, 0.355f, 0f));
        b.Round(V(0.40f, 0.035f, 0.40f), Dark, V(0f, 0.0175f, 0f));
        var clear = MeshKit.Mat(new Color(0.88f, 0.94f, 1f, 0.32f), 0.1f);
        var cup = new CylinderMesh { TopRadius = 0.042f, BottomRadius = 0.036f, Height = 0.13f, RadialSegments = 18, Rings = 1 };
        b.Put(cup, clear, ClassroomProps.Xf(V(-0.14f, 0.805f, 0.08f), Vector3.One), false);
        b.Put(cup, clear, ClassroomProps.Xf(V(0.17f, 0.805f, 0.02f), Vector3.One), false);
        b.Round(V(0.066f, 0.014f, 0.066f), Cream, V(0.17f, 0.752f, 0.02f), default, false);
        Candle(b, V(-1.70f, 0.74f, -1.92f), 0.10f);
        PubChair(b, V(-2.28f, 0f, -1.62f), -72f);
        PubChair(b, V(-1.20f, 0f, -1.98f), 100f);

        // beczka w kącie
        b.At(V(-2.98f, 0f, -2.22f));
        var barrel = ShopItems.Lathe(new[] { (0f, 0f), (0.215f, 0f), (0.255f, 0.18f), (0.270f, 0.36f), (0.255f, 0.54f), (0.215f, 0.72f), (0.195f, 0.72f), (0.195f, 0.70f), (0f, 0.70f) }, 24);
        b.Put(barrel, MeshKit.Mat(new Color("8d5a31"), 0.7f), Transform3D.Identity);
        foreach (float y in new[] { 0.10f, 0.24f, 0.48f, 0.62f }) b.Round(V(0.49f + 0.055f * Mathf.Sin(y / 0.72f * Mathf.Pi), 0.032f, 0.49f + 0.055f * Mathf.Sin(y / 0.72f * Mathf.Pi)), Palette.Metal, V(0f, y, 0f), default, false);
        ClassroomProps.Fern(b, V(-2.98f, 0.70f, -2.22f));

        // wieszak na lewej ścianie
        b.At(V(-HalfW, 0f, -1.20f), 90f);
        b.Box(V(1.10f, 0.09f, 0.025f), PlankC, V(0f, 1.72f, 0.0125f));
        Color[] coat = { new("35536b"), new("a5443a"), new("c08a35") };
        for (int i = 0; i < 4; i++)
        {
            float x = -0.42f + i * 0.28f;
            b.Tube(V(x, 1.72f, 0.02f), V(x, 1.74f, 0.09f), 0.009f, Brass);
            if (i == 3) break;
            b.Put(b.BallM, MeshKit.Mat(coat[i], 0.95f), ClassroomProps.Xf(V(x, 1.60f, 0.11f), V(0.27f, 0.22f, 0.15f)));
            b.Put(b.BallM, MeshKit.Mat(coat[i], 0.95f), ClassroomProps.Xf(V(x, 1.28f, 0.11f), V(0.31f, 0.78f, 0.17f)));
            for (int s = -1; s <= 1; s += 2) b.Tube(b.RoundM, V(x + s * 0.12f, 1.60f, 0.11f), V(x + s * 0.17f, 1.12f, 0.12f), 0.045f, MeshKit.Mat(coat[i].Darkened(0.12f), 0.95f));
        }
        b.Tube(b.RoundM, V(0.41f, 1.74f, 0.085f), V(0.36f, 1.22f, 0.07f), 0.035f, MeshKit.Mat(new Color("e6d9b8"), 0.95f));
        b.Tube(b.RoundM, V(0.42f, 1.74f, 0.085f), V(0.47f, 1.34f, 0.07f), 0.035f, MeshKit.Mat(new Color("d9c9a2"), 0.95f));

        // obrazki na prawej ścianie i nad wieszakiem
        Picture(b, V(HalfW, 1.72f, -0.95f), -90f, 0.52f, 0.40f, new Color("7fa0b8"), new Color("4f6b52"), 2f);
        Picture(b, V(HalfW, 1.86f, -0.25f), -90f, 0.32f, 0.42f, new Color("d9a25c"), new Color("7d4a35"), -3f);
        Picture(b, V(HalfW, 1.40f, -0.28f), -90f, 0.36f, 0.26f, new Color("c9b8d6"), new Color("5d5478"), 1.5f);
        Picture(b, V(HalfW, 1.70f, 0.42f), -90f, 0.46f, 0.34f, new Color("e2c078"), new Color("3f6f7f"), -1f);
        Picture(b, V(-HalfW, 1.62f, 0.05f), 90f, 0.50f, 0.38f, new Color("a9c4d6"), new Color("5f7f56"), -2f);
    }

    static void Picture(ClassroomProps.Batch b, Vector3 at, float yaw, float w, float h, Color sky, Color hill, float tilt)
    {
        b.Origin = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Basis(Vector3.Back, Mathf.DegToRad(tilt)), at);
        b.Box(V(w, h, 0.03f), Palette.WoodDark, V(0f, 0f, 0.015f));
        b.Box(V(w - 0.05f, h - 0.05f, 0.006f), Cream, V(0f, 0f, 0.031f), default, false);
        b.Box(V(w - 0.11f, h - 0.11f, 0.004f), sky, V(0f, 0f, 0.035f), default, false);
        float iw = w - 0.11f, ih = h - 0.11f;
        b.Box(V(iw, ih * 0.38f, 0.004f), hill, V(0f, -ih * 0.31f, 0.037f), default, false);
        b.Box(V(iw * 0.30f, iw * 0.30f, 0.004f), hill.Lightened(0.12f), V(-iw * 0.12f, -ih * 0.12f, 0.036f), V(0f, 0f, 45f), false);
        b.Box(V(iw * 0.20f, iw * 0.20f, 0.004f), hill.Lightened(0.05f), V(iw * 0.20f, -ih * 0.12f, 0.036f), V(0f, 0f, 45f), false);
        b.Round(V(0.05f, 0.004f, 0.05f), new Color("fff0c9"), V(iw * 0.28f, ih * 0.28f, 0.036f), V(90f, 0f, 0f), false);
    }

    /// Krzesło z drążków, przód -Z jak u StudentModel.
    public static void PubChair(ClassroomProps.Batch b, Vector3 pos, float yaw)
    {
        b.At(pos, yaw);
        b.Round(V(0.41f, 0.035f, 0.40f), PlankC, V(0f, 0.428f, 0f));
        for (int s = -1; s <= 1; s += 2)
        {
            b.Tube(V(s * 0.13f, 0.42f, -0.13f), V(s * 0.18f, 0f, -0.18f), 0.016f, Dark);
            b.Tube(V(s * 0.13f, 0.42f, 0.13f), V(s * 0.18f, 0f, 0.20f), 0.016f, Dark);
            b.Tube(V(s * 0.155f, 0.21f, -0.155f), V(s * 0.155f, 0.21f, 0.165f), 0.010f, Dark);
            b.Tube(V(s * 0.165f, 0.43f, 0.165f), V(s * 0.185f, 0.90f, 0.245f), 0.015f, Dark);
        }
        for (int i = -1; i <= 1; i++) b.Tube(V(i * 0.075f, 0.43f, 0.18f), V(i * 0.085f, 0.88f, 0.248f), 0.009f, PlankC);
        b.Box(V(0.42f, 0.085f, 0.022f), PlankC, V(0f, 0.90f, 0.248f), V(9f, 0f, 0f));
    }

    // ================= stół =================

    /// Stół z miską paluszków, świeczką, podstawkami i zdanym egzaminem. mugs: gdzie stoją kufle.
    public static void Table(ClassroomProps.Batch b, Node3D root, Vector3[] mugs)
    {
        b.At(Vector3.Zero);
        b.Round(V(2f * TableR, 0.044f, 2f * TableR), new Color("7a4826"), V(0f, TableY - 0.0235f, 0f));
        b.Round(V(0.12f, 0.70f, 0.12f), Dark, V(0f, 0.35f, 0f));
        b.Round(V(0.60f, 0.04f, 0.60f), Dark, V(0f, 0.02f, 0f));
        // blat: deski rzutowane z góry, z = 0,83 m na kafel
        var wood = ShopItems.TexMat(Boards(new Color("87502d"), new Color("a36a3d"), 5), V(0.9f, 1f, 1.2f), 0.42f);
        wood.Uv1Triplanar = true;
        Quiet(MeshKit.Add(root, new CylinderMesh { TopRadius = TableR - 0.006f, BottomRadius = TableR - 0.006f, Height = 0.004f, RadialSegments = 48, Rings = 1 }, wood, V(0f, TableY - 0.002f, 0f), null, "Blat"));

        for (int i = 0; i < mugs.Length; i++)
        {
            b.At(V(mugs[i].X, TableY, mugs[i].Z), i * 31f);
            b.Round(V(0.112f, 0.004f, 0.112f), new Color("cda873"), V(0f, 0.002f, 0f), default, false);
            b.Round(V(0.094f, 0.0045f, 0.094f), i % 2 == 0 ? new Color("a8402f") : new Color("2f5f52"), V(0f, 0.0022f, 0f), default, false);
        }
        b.At(V(0.03f, TableY, 0.30f), 24f);                                                            // zapasowa, krzywo
        b.Round(V(0.112f, 0.004f, 0.112f), new Color("cda873"), V(0f, 0.002f, 0f), default, false);
        b.Round(V(0.094f, 0.0045f, 0.094f), new Color("2f5f52"), V(0f, 0.0022f, 0f), default, false);

        // miska paluszków
        var bowl = ShopItems.Lathe(new[] { (0f, 0f), (0.040f, 0f), (0.044f, 0.010f), (0.072f, 0.030f), (0.086f, 0.058f), (0.082f, 0.060f), (0.066f, 0.034f), (0.036f, 0.016f), (0f, 0.014f) }, 28);
        var at = V(0.015f, TableY, -0.035f);
        b.At(at);
        b.Put(bowl, MeshKit.Mat(Palette.Clothes[1], 0.35f), Transform3D.Identity);
        Color bake = new("b5732f"), bakeB = new("9c5f26"), salt = new("f6efe0");
        for (int i = 0; i < 17; i++)
        {
            float a = i * 2.39996f, lean = 0.050f + 0.030f * Hash(i, 3), len = 0.105f + 0.045f * Hash(i, 9);
            var foot = V(-Mathf.Sin(a) * 0.022f, 0.022f, -Mathf.Cos(a) * 0.022f);
            var tip = foot + V(Mathf.Sin(a) * lean, 0.092f, Mathf.Cos(a) * lean).Normalized() * len;
            b.Tube(foot, tip, 0.0042f, i % 3 == 0 ? bakeB : bake);
            b.Ball(0.0088f, i % 3 == 0 ? bakeB : bake, tip, false);
            for (int k = 1; k < 4; k++) b.Ball(0.0036f, salt, foot.Lerp(tip, 0.4f + 0.17f * k) + V(0f, 0.002f, 0.004f), false);
        }
        b.At(V(0f, TableY + 0.0045f, 0f));
        b.Tube(V(0.115f, 0f, 0.060f), V(0.205f, 0f, 0.125f), 0.0042f, bake, false);
        b.Tube(V(-0.150f, 0f, -0.035f), V(-0.095f, 0f, -0.125f), 0.0042f, bakeB, false);
        for (int i = 0; i < 9; i++) b.Ball(0.0045f, i % 2 == 0 ? bake : salt, V(-0.02f + 0.30f * (Hash(i, 21) - 0.5f), -0.003f, 0.11f + 0.09f * Hash(i, 22)), false);
        Candle(b, V(-0.115f, TableY, -0.115f), 0.045f);

        // zdany egzamin, ktoś już postawił na nim kufel
        var sheet = V(-0.155f, TableY + 0.0015f, 0.225f);
        b.At(sheet, 16f);
        b.Box(V(0.150f, 0.0016f, 0.205f), Palette.Paper, Vector3.Zero, default, false);
        for (int i = 0; i < 5; i++) b.Box(V(0.080f - 0.010f * (i % 3), 0.0004f, 0.0028f), new Color("8d897f"), V(-0.020f, 0.0010f, -0.005f + i * 0.018f), default, false);
        b.Put(new TorusMesh { InnerRadius = 0.036f, OuterRadius = 0.039f, Rings = 28, RingSegments = 6 }, MeshKit.Mat(new Color("c9a878")), ClassroomProps.Xf(V(0.036f, 0.0008f, 0.058f), V(1f, 0.15f, 1f)), false);
        ShopItems.Write(root, "zdane!", 0.050f, Palette.Red, sheet + V(-0.012f, 0.0016f, -0.056f), V(-90f, 24f, 0f));
    }
}
