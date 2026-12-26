using System;
using Godot;

namespace OstatniaLawka;

/// Sklep Gromp przy alei: szklany front, zielony baner i ropucha, która siedzi na nim jak na liściu.
/// Wszystko liczone w układzie sklepu: x w prawo dla patrzącego z alei, z w stronę alei, front na z = 0.
public static class YardShop
{
    /// Środek witryny wzdłuż alei.
    public const float Z = 44f;
    /// Gdzie staje hulajnoga, środek drzwi i środek banera w układzie placu. Front patrzy w +X.
    public static readonly Vector3 StopAt = new(-1.45f, 0f, 44.6f), DoorAt = new(-6.2f, 0f, 44f), BannerAt = new(-6.2f, 3.35f, 44f);

    const float HalfW = 4.5f, Depth = 6f, Roof = 4.06f, Sill = 0.46f, GlassTop = 2.56f, DoorW = 0.96f, BannerH = 1.42f, BannerZ = 0.30f;
    static readonly Color Green = new("1c9150"), DarkGreen = new("0f5a35"), Cream = new("fff4cf"), Wall = new("efe6d2"), Frame = new("2c4a3b"), Skin = new("a9c24a"), SkinDark = new("7d9a34"), Belly = new("f6ecb4");

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// To, co się w sklepie rusza: drzwi.
    public sealed class Parts
    {
        internal readonly Node3D[] Wing = new Node3D[2];

        /// Rozsuwa drzwi, 0..1.
        public void Open(float k)
        {
            for (int i = 0; i < 2; i++) Wing[i].Position = V((i == 0 ? -1f : 1f) * (0.5f * DoorW + 0.86f * DoorW * Mathf.Clamp(k, 0f, 1f)), 0f, -0.09f);
        }
    }

    public static Parts Build(ClassroomProps.Batch b, PitchProps.Sheets s, Node3D root)
    {
        var p = new Parts();
        var shop = MeshKit.Pivot(root, DoorAt, "Gromp");
        shop.RotationDegrees = V(0f, 90f, 0f);
        var home = shop.Transform;

        b.Origin = home;
        Shell(b);
        Inside(b, shop);
        Posters(b, shop);
        Side(b, shop);
        Doors(p, shop);
        Banner(b, home);
        Yard(b, shop, home);
        b.Origin = home;
        var seat = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(6f)) * Basis.FromScale(Vector3.One * 1.12f), V(-3.02f, 2.62f, BannerZ + 0.10f));
        Toad(b, home * seat);
        Shield(b, home);
        Lights(shop);
        b.Origin = Transform3D.Identity;
        p.Open(0f);
        return p;
    }

    // ================= budynek =================

    static void Shell(ClassroomProps.Batch b)
    {
        const float back = -Depth;
        b.Slab(-HalfW, HalfW, 0f, Roof, back, back + 0.2f, Wall);
        foreach (float e in new[] { -1f, 1f })
        {
            b.Box(V(0.2f, Roof, Depth), Wall, V(e * (HalfW - 0.1f), 0.5f * Roof, 0.5f * back));
            b.Box(V(0.42f, GlassTop, 0.24f), Wall, V(e * (HalfW - 0.21f), 0.5f * GlassTop, -0.12f));                       // filary przy narożnikach
            float mid = e * 0.5f * (HalfW - 0.42f + DoorW + 0.10f), w = HalfW - 0.42f - DoorW - 0.10f;
            b.Box(V(w, Sill, 0.26f), new Color("8f8a7c"), V(mid, 0.5f * Sill, -0.13f));                                      // murek pod szybą
            b.Box(V(w, 0.05f, 0.40f), Frame, V(mid, Sill + 0.025f, -0.08f));
            b.Box(V(w * 0.94f, 0.07f, 0.24f), PitchProps.SnowMat, V(mid, Sill + 0.07f, 0.02f), default, false);
            b.Box(V(w, GlassTop - Sill, 0.02f), Pane, V(mid, 0.5f * (Sill + GlassTop), -0.13f), default, false);
            for (int i = 0; i <= 2; i++) b.Box(V(0.07f, GlassTop - Sill, 0.09f), Frame, V(mid + (i - 1) * 0.5f * (w - 0.07f), 0.5f * (Sill + GlassTop), -0.12f));
            b.Box(V(w, 0.06f, 0.09f), Frame, V(mid, GlassTop - 0.03f, -0.12f));
            b.Box(V(0.10f, GlassTop, 0.28f), Frame, V(e * (DoorW + 0.05f), 0.5f * GlassTop, -0.12f));                        // futryna
        }
        b.Box(V(2f * HalfW, Roof - GlassTop, 0.24f), Wall, V(0f, 0.5f * (Roof + GlassTop), -0.12f));
        b.Box(V(2f * DoorW, 0.12f, 0.30f), Frame, V(0f, GlassTop - 0.06f, -0.12f));
        b.Box(V(0.34f, 0.09f, 0.08f), PitchProps.Dark, V(0f, GlassTop - 0.05f, 0.06f), default, false);                      // czujnik drzwi
        b.Put(b.BallM, Hot("ff5a3c", 1.6f), ClassroomProps.Xf(V(0.10f, GlassTop - 0.05f, 0.10f), Vector3.One * 0.035f), false);

        // dach pod śniegiem
        b.Box(V(2f * HalfW + 0.2f, 0.14f, Depth + 0.3f), new Color("6c6a66"), V(0f, Roof + 0.05f, -0.5f * Depth + 0.1f));
        b.Box(V(2f * HalfW + 0.05f, 0.24f, Depth + 0.15f), PitchProps.SnowMat, V(0f, Roof + 0.22f, -0.5f * Depth + 0.1f));
        var r = new Random(8);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        for (float x = -HalfW + 0.3f; x < HalfW; x += R(0.55f, 0.95f))
            b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(x, Roof + 0.24f, R(0.10f, 0.22f)), V(R(1.1f, 1.7f), R(0.22f, 0.36f), R(0.5f, 0.75f))));
        b.Box(V(0.9f, 0.7f, 0.9f), PitchProps.Concrete, V(2.4f, Roof + 0.5f, -3.4f));                                        // klimatyzator
        b.Box(V(0.96f, 0.16f, 0.96f), PitchProps.SnowMat, V(2.4f, Roof + 0.9f, -3.4f));
        b.Tube(V(-1.4f, Roof, -4.2f), V(-1.4f, Roof + 1.1f, -4.2f), 0.09f, PitchProps.Steel);

        // sople pod banerem, nad samymi drzwiami ktoś je strącił
        var ice = MeshKit.Mat(new Color(0.80f, 0.91f, 0.98f, 0.78f), 0.08f);
        var cone = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.05f, Height = 1f, RadialSegments = 7, Rings = 1 };
        for (float x = -HalfW + 0.1f; x < HalfW; x += R(0.09f, 0.30f))
        {
            float len = R(0.08f, 0.34f) * (0.6f + 0.4f * Mathf.Sin(x * 2.3f));
            if (Mathf.Abs(x) > DoorW + 0.15f) b.Put(cone, ice, ClassroomProps.Xf(V(x, BannerAt.Y - 0.5f * BannerH - 0.5f * len, R(0.10f, BannerZ - 0.06f)), V(0.055f, len, 0.055f)), false);
        }
    }

    static StandardMaterial3D Pane => MeshKit.Mat(new Color(0.80f, 0.92f, 0.96f, 0.10f), 0.04f);
    static StandardMaterial3D Lit(Color c, float glow) => MeshKit.Mat(c, 0.6f, 0f, glow);

    static StandardMaterial3D Hot(string c, float glow) => Lit(new Color(c), glow);

    // ================= w środku =================

    static readonly string[] Goods = { "d8432f", "f0b429", "3f7fc0", "f6f1e3", "8a4fa0", "57a04b", "e87f2c", "e2708f", "2f9c95", "7a4d2b" };

    /// Widać to tylko przez szybę, więc wystarczą pudełka, a świecą lekko same z siebie.
    static void Inside(ClassroomProps.Batch b, Node3D shop)
    {
        var r = new Random(31);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        const float back = -Depth + 0.2f;
        b.Box(V(2f * HalfW - 0.4f, 0.04f, Depth - 0.3f), Hot("c9b48e", 0.25f), V(0f, 0.02f, 0.5f * back - 0.05f), default, false);
        b.Box(V(2f * HalfW - 0.4f, Roof, 0.02f), Hot("f2dcae", 0.42f), V(0f, 0.5f * Roof, back + 0.02f), default, false);
        b.Box(V(2f * HalfW - 0.4f, 0.04f, Depth - 0.3f), Hot("fbeecb", 0.45f), V(0f, 2.86f, 0.5f * back - 0.05f), default, false);
        foreach (float e in new[] { -1f, 1f }) b.Box(V(0.02f, Roof, Depth - 0.3f), Hot("f2dcae", 0.34f), V(e * (HalfW - 0.22f), 0.5f * Roof, 0.5f * back - 0.05f), default, false);
        for (int i = -1; i <= 1; i++) b.Box(V(1.7f, 0.05f, 0.24f), Hot("fff6dc", 1.45f), V(i * 2.7f, 2.82f, -2.0f), default, false);

        void Shelf(float x, float z, float w, float deep, int rows, float top)
        {
            b.Box(V(w, top, 0.05f), Hot("e8dcc2", 0.22f), V(x, 0.5f * top, z - 0.5f * deep), default, false);
            for (int k = 0; k <= rows; k++)
            {
                float y = 0.14f + k * (top - 0.16f) / rows;
                b.Box(V(w, 0.035f, deep), Hot("fffaf0", 0.30f), V(x, y, z), default, false);
                if (k == rows) break;
                b.Box(V(w, 0.05f, 0.012f), Lit(Green, 0.4f), V(x, y - 0.005f, z + 0.5f * deep + 0.004f), default, false);       // listwa z cenami
                float room = (top - 0.16f) / rows - 0.07f;
                for (float u = -0.5f * w + 0.06f; u < 0.5f * w - 0.24f;)
                {
                    var m = Hot(Goods[r.Next(Goods.Length)], 0.34f);
                    float pw = R(0.09f, 0.20f), ph = room * R(0.60f, 0.96f);
                    int n = 1 + r.Next(3);
                    bool can = r.Next(3) == 0;
                    for (int j = 0; j < n && u + pw < 0.5f * w - 0.02f; j++, u += pw + 0.012f)
                    {
                        var at = V(x + u + 0.5f * pw, y + 0.018f + 0.5f * ph, z + 0.5f * deep - 0.10f);
                        if (can) b.Put(b.TubeM, m, ClassroomProps.Xf(at, V(pw * 0.9f, ph, pw * 0.9f)), false);
                        else b.Box(V(pw, ph, 0.14f), m, at, default, false);
                    }
                }
            }
        }
        Shelf(-2.55f, back + 0.36f, 3.2f, 0.5f, 5, 2.30f);
        Shelf(2.75f, back + 0.36f, 2.9f, 0.5f, 5, 2.30f);
        Shelf(-2.9f, -1.65f, 2.0f, 0.42f, 3, 1.30f);

        // lodówka z napojami, na wprost drzwi
        b.Box(V(1.7f, 2.25f, 0.6f), PitchProps.Dark, V(0.1f, 1.12f, back + 0.36f), default, false);
        b.Box(V(1.56f, 1.95f, 0.02f), Hot("dff3ff", 0.95f), V(0.1f, 1.12f, back + 0.665f), default, false);
        for (int k = 0; k < 5; k++)
            for (int i = 0; i < 11; i++)
                b.Put(b.TubeM, Hot(Goods[(i / 2 + 3 * k) % Goods.Length], 0.35f), ClassroomProps.Xf(V(-0.60f + i * 0.14f, 0.34f + k * 0.38f, back + 0.74f), V(0.085f, 0.25f, 0.085f)), false);

        // lada: rolki z parówkami pod szybką, kasa i bułki
        const float cx = 2.55f, cz = -1.55f;
        b.Box(V(2.5f, 0.95f, 0.7f), Hot("b9793f", 0.12f), V(cx, 0.475f, cz), default, false);
        b.Box(V(2.5f, 0.24f, 0.02f), Lit(Green, 0.35f), V(cx, 0.76f, cz + 0.36f), default, false);
        b.Box(V(2.6f, 0.05f, 0.80f), Hot("f4ead2", 0.22f), V(cx, 0.975f, cz), default, false);
        b.Box(V(1.05f, 0.16f, 0.52f), MeshKit.Mat(PitchProps.Steel, 0.35f, 0.5f), V(cx - 0.55f, 1.08f, cz), default, false);
        for (int i = 0; i < 6; i++)
        {
            float z = cz - 0.20f + i * 0.08f;
            b.Tube(V(cx - 1.02f, 1.18f, z), V(cx - 0.08f, 1.18f, z), 0.022f, PitchProps.Steel, false);
            if (i < 5) for (int k = 0; k < 3; k++) b.Tube(b.TubeM, V(cx - 0.98f + k * 0.31f, 1.225f, z + 0.04f), V(cx - 0.74f + k * 0.31f, 1.225f, z + 0.04f), 0.032f, Hot("b4472a", 0.30f), false);
        }
        b.Box(V(1.05f, 0.34f, 0.012f), Pane, V(cx - 0.55f, 1.32f, cz + 0.27f), V(-14f, 0f, 0f), false);
        b.Box(V(1.09f, 0.03f, 0.50f), Hot("ffd37a", 0.9f), V(cx - 0.55f, 1.52f, cz - 0.02f), default, false);
        b.Box(V(0.36f, 0.24f, 0.30f), PitchProps.Dark, V(cx + 0.45f, 1.12f, cz), V(0f, 0f, 0f), false);
        b.Box(V(0.30f, 0.20f, 0.02f), Hot("9fe8c0", 0.8f), V(cx + 0.45f, 1.36f, cz - 0.02f), V(-18f, 0f, 0f), false);
        for (int i = 0; i < 5; i++) b.Put(b.BallM, Hot("d99a4e", 0.25f), ClassroomProps.Xf(V(cx + 0.80f + 0.09f * (i % 3), 1.05f + 0.07f * (i / 3), cz + 0.05f * (i % 2)), V(0.20f, 0.09f, 0.10f)), false);

        var menu = V(cx, 2.30f, cz - 0.05f);
        b.Box(V(2.1f, 0.44f, 0.05f), Lit(DarkGreen, 0.25f), menu, default, false);
        Write(shop, "HOT DOG   KAWA   KUM", 0.155f, Cream, menu + V(0f, 0f, 0.032f));
    }

    static Label3D Write(Node3D p, string text, float h, Color c, Vector3 at, Vector3 rot = default)
    {
        var l = ClassroomProps.Text(p, text, h, c, at, rot);
        l.Font = UiKit.PlainBold;
        return l;
    }

    // ================= drzwi, plakaty =================

    static void Doors(Parts p, Node3D shop)
    {
        for (int i = 0; i < 2; i++)
        {
            float e = i == 0 ? -1f : 1f, h = GlassTop - 0.14f;
            var w = p.Wing[i] = MeshKit.Pivot(shop, Vector3.Zero, i == 0 ? "DrzwiLewe" : "DrzwiPrawe");
            var b = new ClassroomProps.Batch();
            b.Box(V(DoorW, h, 0.014f), Pane, V(0f, 0.5f * h + 0.02f, 0f), default, false);
            foreach (float k in new[] { -1f, 1f }) b.Box(V(0.055f, h, 0.05f), Frame, V(k * (0.5f * DoorW - 0.028f), 0.5f * h + 0.02f, 0f));
            b.Box(V(DoorW, 0.12f, 0.05f), Frame, V(0f, 0.08f, 0f));
            b.Box(V(DoorW, 0.06f, 0.05f), Frame, V(0f, h, 0f));
            // pas na wysokości oczu, żeby nikt nie wszedł w szybę
            b.Box(V(DoorW - 0.11f, 0.10f, 0.018f), Lit(Green, 0.3f), V(0f, 1.18f, 0f), default, false);
            b.Tube(V(-e * 0.36f, 0.95f, 0.05f), V(-e * 0.36f, 1.45f, 0.05f), 0.016f, PitchProps.Steel);
            b.Flush(w);
        }
    }

    /// Boczna ściana wita jadącego jako pierwsza, więc też się przydaje: pas, malowany napis i strzałka do drzwi.
    static void Side(ClassroomProps.Batch b, Node3D shop)
    {
        const float x = -HalfW - 0.012f, mid = -0.5f * Depth;
        foreach (float e in new[] { -1f, 1f })
        {
            b.Box(V(0.05f, 0.36f, Depth), new Color("8f8a7c"), V(e * (HalfW + 0.005f), 0.18f, mid), default, false);
            b.Box(V(0.05f, 0.62f, Depth), Lit(Green, 0.20f), V(e * (HalfW + 0.005f), Roof - 0.33f, mid), default, false);
            b.Box(V(0.06f, 0.06f, Depth), Lit(Cream, 0.25f), V(e * (HalfW + 0.005f), Roof - 0.67f, mid), default, false);
        }
        void Paint(string t, float h, Color c, float y, float z)
        {
            var l = Write(shop, t, h, c, V(x - 0.022f, y, z), V(0f, -90f, 0f));
            l.Font = UiKit.HandBold;
            l.Shaded = true;
        }
        Paint("KUM", 1.35f, DarkGreen, 2.52f, mid - 0.75f);
        Paint("DO NAS!", 0.62f, new Color("c8402f"), 1.32f, mid - 0.45f);
        // strzałka w stronę alei
        var red = new Color("c8402f");
        b.Box(V(0.03f, 0.15f, 1.15f), red, V(x, 2.34f, mid + 1.72f), default, false);
        foreach (float e in new[] { -1f, 1f }) b.Box(V(0.03f, 0.15f, 0.62f), red, V(x, 2.34f + e * 0.19f, mid + 2.12f), V(e * 42f, 0f, 0f), false);
        // rynna i skrzynka z licznikiem
        b.Tube(b.TubeM, V(-HalfW - 0.07f, 0.1f, -Depth + 0.25f), V(-HalfW - 0.07f, Roof, -Depth + 0.25f), 0.05f, MeshKit.Mat(PitchProps.Steel, 0.5f, 0.3f));
        b.Box(V(0.16f, 0.62f, 0.46f), new Color("b9bdb8"), V(-HalfW - 0.06f, 1.02f, -0.62f));
        b.Box(V(0.02f, 0.14f, 0.16f), new Color("ffd23c"), V(-HalfW - 0.15f, 1.12f, -0.62f), default, false);
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(-HalfW - 0.07f, 1.35f, -0.62f), V(0.20f, 0.10f, 0.46f)));
    }

    static void Posters(ClassroomProps.Batch b, Node3D shop)
    {
        void Sheet(float x, float y, float w, float h, Color c, float tilt, params (string t, float h, Color c, float y)[] lines)
        {
            var turn = new Basis(Vector3.Back, Mathf.DegToRad(tilt));
            b.Box(V(w, h, 0.008f), Lit(c, 0.38f), V(x, y, -0.105f), V(0f, 0f, tilt), false);
            foreach (var l in lines) Write(shop, l.t, l.h, l.c, V(x, y, -0.094f) + turn * V(0f, l.y, 0f), V(0f, 0f, tilt));
        }
        Color red = new("d8372a"), yellow = new("ffd23c"), ink = new("23302a");
        Sheet(-3.40f, 1.42f, 1.06f, 1.22f, yellow, 2.5f, ("HOT DOG", 0.205f, red, 0.40f), ("2", 0.52f, red, 0.02f), ("w cenie 2", 0.175f, ink, -0.37f));
        Sheet(-1.86f, 1.72f, 0.74f, 0.50f, new Color("fbf6e8"), -2f, ("OTWARTE", 0.128f, DarkGreen, 0.11f), ("6–23", 0.21f, red, -0.09f));
        Sheet(-1.86f, 1.06f, 0.86f, 0.40f, Green, -1.5f, ("NOWY TOWAR", 0.112f, Cream, 0.07f), ("też drogi", 0.112f, yellow, -0.08f));
        Sheet(3.70f, 1.86f, 0.62f, 0.86f, new Color("f7d9e0"), 3f, ("PĄCZEK", 0.135f, new Color("9a2f55"), 0.24f), ("wczorajszy", 0.090f, ink, 0.04f), ("−5%", 0.21f, red, -0.20f));
    }

    // ================= baner =================

    /// Napis z grubych rurek z kulkami na zgięciach, więc wszędzie wygląda tak samo, niezależnie od czcionek w systemie.
    static void Banner(ClassroomProps.Batch b, Transform3D home)
    {
        float y = BannerAt.Y;
        b.Box(V(2f * HalfW + 0.24f, BannerH, BannerZ), Lit(Green, 0.55f), V(0f, y, 0.5f * BannerZ));
        foreach (float e in new[] { -1f, 1f }) b.Box(V(2f * HalfW + 0.28f, 0.07f, BannerZ + 0.06f), Lit(Cream, 0.5f), V(0f, y + e * (0.5f * BannerH - 0.01f), 0.5f * BannerZ));
        // tarcza jak słońce za ropuchą
        b.Put(b.RoundM, Lit(Cream, 0.62f), ClassroomProps.Xf(V(-3.02f, y + 0.22f, BannerZ - 0.02f), V(1.94f, 0.10f, 1.94f), V(90f, 0f, 0f)), false);

        var face = Lit(Cream, 0.95f);
        var edge = MeshKit.Mat(DarkGreen);
        float x = -1.62f;
        foreach (char c in "GROMP") x += Letter(b, home * new Transform3D(Basis.Identity, V(x, y, BannerZ + 0.03f)), c, face, edge) + 0.34f;
        b.Origin = home;
    }

    /// Litera od lewej krawędzi, środek w pionie na zerze. Zwraca szerokość.
    static float Letter(ClassroomProps.Batch b, Transform3D at, char c, Material face, Material edge)
    {
        const float h = 0.40f;
        var line = new System.Collections.Generic.List<Vector2>();
        var more = new System.Collections.Generic.List<Vector2>();
        void Arc(System.Collections.Generic.List<Vector2> to, float cx, float cy, float rx, float ry, float from, float till, int n)
        {
            for (int i = 0; i <= n; i++) { float a = Mathf.DegToRad(Mathf.Lerp(from, till, (float)i / n)); to.Add(new(cx + rx * Mathf.Cos(a), cy + ry * Mathf.Sin(a))); }
        }
        float w;
        switch (c)
        {
            case 'G': w = 0.86f; Arc(line, 0.43f, 0f, 0.43f, h, 48f, 352f, 18); line.Add(new(0.86f, -0.03f)); line.Add(new(0.50f, -0.03f)); break;
            case 'O': w = 0.92f; Arc(line, 0.46f, 0f, 0.46f, h, 0f, 360f, 22); break;
            case 'M': w = 0.96f; line.AddRange(new Vector2[] { new(0f, -h), new(0.07f, h), new(0.48f, -0.14f), new(0.89f, h), new(0.96f, -h) }); break;
            default:
                w = c == 'R' ? 0.72f : 0.68f;
                line.AddRange(new Vector2[] { new(0f, -h), new(0f, h), new(0.38f, h) });
                Arc(line, 0.38f, h - 0.235f, 0.30f, 0.235f, 90f, -90f, 9);
                line.Add(new(0f, h - 0.47f));
                if (c == 'R') more.AddRange(new Vector2[] { new(0.34f, h - 0.47f), new(0.72f, -h) });
                break;
        }
        b.Origin = at;
        void Stroke(System.Collections.Generic.List<Vector2> l, float r, float z, Material m)
        {
            for (int i = 0; i < l.Count; i++)
            {
                var a = V(l[i].X, l[i].Y, z);
                b.Put(b.BallM, m, ClassroomProps.Xf(a, Vector3.One * (2f * r)), false);
                if (i > 0) b.Tube(b.TubeM, V(l[i - 1].X, l[i - 1].Y, z), a, r, m, false);
            }
        }
        foreach (var l in new[] { line, more })
        {
            Stroke(l, 0.108f, 0.05f, face);
            Stroke(l, 0.150f, -0.06f, edge);
        }
        return w;
    }

    // ================= ropucha =================

    /// Siedzi przodem do +z, stopami na y = 0, szeroka na ok. 1,7. Sama rzeźba: niczym nie rusza i nic nie mówi.
    static void Toad(ClassroomProps.Batch b, Transform3D at)
    {
        const float glow = 0.16f;
        Material skin = Lit(Skin, glow), dark = Lit(SkinDark, glow), belly = Lit(Belly, glow), ink = MeshKit.Mat(new Color("1a1d18"), 0.25f);
        b.Origin = at;
        void Blob(Material m, Vector3 c, Vector3 d, Vector3 rot = default) => b.Put(b.BallM, m, ClassroomProps.Xf(c, d, rot));

        // tułów, brzuch, uda
        Blob(skin, V(0f, 0.52f, -0.08f), V(1.62f, 1.10f, 1.00f));
        Blob(belly, V(0f, 0.40f, 0.10f), V(1.22f, 0.84f, 0.86f));
        foreach (float e in new[] { -1f, 1f })
        {
            Blob(skin, V(e * 0.72f, 0.30f, 0.02f), V(0.58f, 0.62f, 0.86f), V(0f, e * 18f, e * -12f));
            Blob(dark, V(e * 0.80f, 0.06f, 0.36f), V(0.44f, 0.13f, 0.40f));
            // przednie łapy opierają się o brzeg banera
            b.Tube(b.TubeM, V(e * 0.48f, 0.50f, 0.26f), V(e * 0.40f, 0.10f, 0.50f), 0.105f, skin);
            for (int i = -1; i <= 1; i++)
            {
                var tip = V(e * 0.40f + i * 0.115f, 0.03f, 0.63f - 0.03f * i * i);
                b.Tube(b.TubeM, V(e * 0.40f, 0.09f, 0.50f), tip, 0.045f, skin);
                Blob(dark, tip, Vector3.One * 0.115f);
            }
        }

        // głowa: górna szczęka nad paszczą
        Blob(skin, V(0f, 1.02f, 0.06f), V(1.58f, 0.80f, 1.12f));
        const int n = 16;
        Vector3 Lip(int i)
        {
            float a = Mathf.Lerp(-80f, 80f, (float)i / n), k = Mathf.DegToRad(a);
            float y = 0.795f + 0.23f * Mathf.Pow(Mathf.Abs(a) / 80f, 2.6f), wide = Mathf.Sqrt(1f - Mathf.Pow((y - 1.02f) / 0.40f, 2f));       // przekrój głowy na tej wysokości
            return V(0.79f * wide * Mathf.Sin(k), y, 0.06f + 0.56f * wide * Mathf.Cos(k));
        }
        for (int i = 0; i < n; i++) { b.Tube(b.TubeM, Lip(i), Lip(i + 1), 0.026f, ink, false); Blob(ink, Lip(i), Vector3.One * 0.052f); }
        foreach (float e in new[] { -1f, 1f })
        {
            Blob(ink, V(e * 0.765f, 1.045f, 0.165f), V(0.07f, 0.13f, 0.09f), V(0f, 0f, e * -20f));                                // dołeczki po uśmiechu
            Blob(ink, V(e * 0.115f, 1.09f, 0.605f), V(0.055f, 0.038f, 0.04f));
            Blob(Lit(new Color("e98f7a"), 0.2f), V(e * 0.585f, 0.985f, 0.435f), V(0.20f, 0.12f, 0.10f), V(0f, e * 48f, 0f));   // rumieńce od mrozu
        }

        // oczy: wypukłe, z ciężką powieką, każde patrzy trochę gdzie indziej
        for (int i = 0; i < 2; i++)
        {
            float e = i == 0 ? -1f : 1f;
            var c = V(e * 0.44f, 1.46f, 0.16f);
            Blob(skin, c + V(0f, -0.04f, -0.05f), V(0.54f, 0.54f, 0.50f));
            Blob(Lit(new Color("fff6d8"), 0.35f), c + V(0f, 0f, 0.06f), Vector3.One * 0.44f);
            var look = V(e * 0.07f + 0.03f, i == 0 ? -0.045f : 0.015f, 0.265f);
            Blob(Lit(new Color("e39a24"), 0.3f), c + look * V(0.9f, 0.9f, 0.86f), V(0.25f, 0.25f, 0.10f), V(-look.Y * 200f, look.X * 200f, 0f));
            Blob(ink, c + look, V(0.19f, 0.115f, 0.07f), V(-look.Y * 200f, look.X * 200f, 0f));
            Blob(Lit(Colors.White, 0.8f), c + look + V(-0.045f, 0.045f, 0.035f), Vector3.One * 0.04f);
            Blob(dark, c + V(0f, i == 0 ? 0.11f : 0.15f, 0.005f), V(0.52f, 0.36f, 0.53f), V(i == 0 ? 16f : 8f, 0f, e * -7f));    // powieka
            b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(c + V(e * 0.03f, i == 0 ? 0.285f : 0.325f, -0.06f), V(0.42f, 0.14f, 0.38f)));
        }

        // brodawki
        foreach (var (x, y, z, d) in new[]
        {
            (0f, 1.40f, 0.20f, 0.13f), (-0.15f, 1.30f, 0.43f, 0.10f), (0.19f, 1.33f, 0.36f, 0.12f), (0.06f, 1.22f, 0.54f, 0.075f), (0.62f, 1.22f, 0.24f, 0.13f), (0.74f, 1.10f, 0.03f, 0.10f),
            (-0.66f, 1.21f, 0.20f, 0.11f), (-0.75f, 1.06f, 0f, 0.12f), (0.86f, 0.52f, 0.14f, 0.15f), (0.93f, 0.34f, 0.18f, 0.10f), (-0.88f, 0.50f, 0.16f, 0.13f), (-0.92f, 0.30f, 0.20f, 0.11f), (-0.80f, 0.68f, 0.05f, 0.09f), (0.78f, 0.70f, 0.08f, 0.09f),
        }) Blob(dark, V(x, y, z), Vector3.One * d);
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0.02f, 1.405f, -0.12f), V(0.62f, 0.16f, 0.52f)));

        // dolna szczęka i gardło
        Vector3 low = V(0f, 0.735f, 0.075f), sac = V(0f, 0.56f, 0.28f);
        Blob(belly, low, V(1.46f, 0.42f, 1.08f));
        Blob(belly, sac, V(0.94f, 0.42f, 0.58f));
    }

    /// Okrągły szyld prostopadły do ściany, z ropuchą po obu stronach: tak widzi go ktoś, kto dopiero nadjeżdża.
    static void Shield(ClassroomProps.Batch b, Transform3D home)
    {
        var at = V(-HalfW - 0.02f, 3.30f, 1.50f);
        b.Origin = home;
        b.Tube(V(at.X, at.Y + 0.62f, 0f), V(at.X, at.Y + 0.62f, at.Z + 0.2f), 0.035f, PitchProps.Dark);
        foreach (float z in new[] { -0.3f, 0.3f }) b.Tube(V(at.X, at.Y + 0.62f, at.Z + z), V(at.X, at.Y + 0.44f, at.Z + z), 0.018f, PitchProps.Dark);
        b.Put(b.RoundM, Lit(Green, 0.6f), ClassroomProps.Xf(at, V(1.12f, 0.16f, 1.12f), V(0f, 0f, 90f)));
        b.Put(b.RoundM, Lit(Cream, 0.7f), ClassroomProps.Xf(at, V(1.24f, 0.10f, 1.24f), V(0f, 0f, 90f)));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(at + V(0f, 0.60f, 0f), V(0.22f, 0.12f, 0.75f)));
        foreach (float e in new[] { -1f, 1f })
            Toad(b, home * new Transform3D(new Basis(Vector3.Up, e * Mathf.Pi / 2f) * Basis.FromScale(V(0.54f, 0.54f, 0.34f)), at + V(e * 0.12f, -0.44f, 0f)));
        b.Origin = home;
    }

    // ================= przed sklepem =================

    static void Yard(ClassroomProps.Batch b, Node3D shop, Transform3D home)
    {
        var r = new Random(14);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);

        // odśnieżony podest i wydeptane dojście z płyt
        b.Box(V(2f * HalfW, 0.05f, 1.1f), new Color("8d8c88"), V(0f, 0.012f, 0.55f), default, false);
        for (int k = 0; k < 7; k++)
            for (int i = -2; i <= 2; i++)
            {
                float g = R(0.30f, 0.42f);
                if (Mathf.Abs(i) == 2 && r.Next(3) == 0) continue;
                b.Box(V(0.49f, 0.03f, 0.49f), MeshKit.Mat(new Color(g, g * 0.99f, g * 0.96f)), V(i * 0.51f, 0.006f + R(0f, 0.008f), 1.36f + k * 0.51f), V(0f, R(-1.5f, 1.5f), 0f), false);
            }
        for (int i = 0; i < 26; i++) b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(R(-1.4f, 1.4f), 0.012f, R(1.2f, 4.7f)), V(R(0.15f, 0.55f), 0.035f, R(0.12f, 0.4f))), false);
        foreach (float e in new[] { -1f, 1f })
        {
            for (float z = 1.5f; z < 4.3f; z += R(0.5f, 0.8f)) PitchProps.Heap(b, V(e * (1.62f + R(0f, 0.2f)), 0f, z), R(0.5f, 0.8f), R(0.18f, 0.36f), R(0.7f, 1.1f));
            for (float x = 2.1f; x < 4.4f; x += R(0.6f, 1f)) PitchProps.Heap(b, V(e * x, 0f, 1.45f + R(0f, 0.3f)), R(0.9f, 1.4f), R(0.20f, 0.42f), R(0.6f, 0.9f));
            PitchProps.Heap(b, V(e * (HalfW + 0.45f), 0f, 0.1f), 1.5f, 1.05f, 2.3f);
            PitchProps.Heap(b, V(e * (HalfW + 0.25f), 0f, -2.6f), 1.2f, 0.7f, 3.6f);
        }
        b.Box(V(1.7f, 0.03f, 0.80f), new Color("2f3a34"), V(0f, 0.05f, 0.52f), default, false);                                   // wycieraczka
        for (int i = 0; i < 9; i++) b.Box(V(1.6f, 0.012f, 0.03f), new Color("46554c"), V(0f, 0.068f, 0.20f + i * 0.08f), default, false);

        // kosz
        b.Round(V(0.40f, 0.78f, 0.40f), Green, V(1.36f, 0.43f, 0.42f));
        b.Round(V(0.44f, 0.05f, 0.44f), PitchProps.Dark, V(1.36f, 0.83f, 0.42f));
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(1.36f, 0.85f, 0.42f), V(0.38f, 0.16f, 0.38f)));

        // paleta z solą
        b.Origin = home * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(4f)), V(2.75f, 0f, 0.55f));
        for (int i = -2; i <= 2; i++) b.Box(V(0.17f, 0.025f, 0.78f), Palette.Wood, V(i * 0.24f, 0.135f, 0f));
        foreach (float z in new[] { -0.32f, 0f, 0.32f }) b.Box(V(1.14f, 0.09f, 0.09f), Palette.WoodDark, V(0f, 0.075f, z));
        for (int k = 0; k < 3; k++)
            for (int i = 0; i < 2; i++)
            {
                if (k == 2 && i == 1) continue;
                var at = V(-0.28f + i * 0.56f, 0.23f + k * 0.15f, 0f);
                b.Put(b.BallM, MeshKit.Mat(new Color("eef2f4")), ClassroomProps.Xf(at, V(0.60f, 0.21f, 0.80f), V(0f, R(-4f, 4f), 0f)));
                b.Box(V(0.40f, 0.10f, 0.02f), new Color("2f6fb0"), at + V(0f, 0f, 0.375f), V(-8f, 0f, 0f), false);
            }
        var salt = MeshKit.Pivot(shop, V(2.75f, 0f, 0.55f), "Sol");
        salt.RotationDegrees = V(0f, 4f, 0f);
        for (int i = 0; i < 2; i++) Write(salt, "SÓL", 0.085f, Colors.White, V(-0.28f + i * 0.56f, 0.38f, 0.392f), V(-8f, 0f, 0f)).Shaded = true;
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(-0.26f, 0.63f, 0f), V(0.46f, 0.09f, 0.62f)));

        // stojak na rowery
        b.Origin = home * new Transform3D(Basis.Identity, V(-2.75f, 0f, 0.62f));
        for (int i = 0; i < 4; i++)
        {
            float x = -0.75f + i * 0.5f;
            const int n = 8;
            for (int k = 0; k < n; k++)
            {
                float a = Mathf.Pi * k / n, a2 = Mathf.Pi * (k + 1) / n;
                b.Tube(V(x, 0.42f + 0.30f * Mathf.Sin(a), 0.30f * Mathf.Cos(a)), V(x, 0.42f + 0.30f * Mathf.Sin(a2), 0.30f * Mathf.Cos(a2)), 0.022f, PitchProps.Steel);
            }
            foreach (float z in new[] { -0.30f, 0.30f }) b.Tube(V(x, 0f, z), V(x, 0.42f, z), 0.022f, PitchProps.Steel);
        }
        foreach (float z in new[] { -0.30f, 0.30f }) b.Tube(V(-0.95f, 0.05f, z), V(0.95f, 0.05f, z), 0.022f, PitchProps.Steel);

        // potykacz przy dojściu
        var stand = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(14f)), V(-1.75f, 0f, 2.55f));
        b.Origin = home * stand;
        foreach (float e in new[] { -1f, 1f })
        {
            b.Box(V(0.66f, 1.02f, 0.03f), Palette.WoodDark, V(0f, 0.51f, e * 0.17f), V(e * -14f, 0f, 0f));
            b.Box(V(0.58f, 0.86f, 0.012f), new Color("233a30"), V(0f, 0.53f, e * 0.185f), V(e * -14f, 0f, 0f), false);
        }
        b.Put(b.BallM, PitchProps.SnowMat, ClassroomProps.Xf(V(0f, 1.02f, 0f), V(0.62f, 0.09f, 0.16f)));
        var board = MeshKit.Pivot(shop, Vector3.Zero, "Potykacz");
        board.Transform = stand;
        void Chalk(string t, float h, Color c, float y) => Write(board, t, h, c, V(0f, y, 0.196f + (0.53f - y) * Mathf.Tan(Mathf.DegToRad(14f))), V(-14f, 0f, 0f)).Font = UiKit.HandBold;
        Chalk("KUM!", 0.20f, new Color("bfe07a"), 0.78f);
        Chalk("na kawę", 0.13f, Palette.Chalk, 0.57f);
        Chalk("3,99", 0.18f, new Color("ffd23c"), 0.35f);
        b.Origin = home;
    }

    /// Sklep stoi w cieniu bloku, więc świeci sam: baner, wnętrze i plama ciepła na śniegu. Bez cieni.
    static void Lights(Node3D shop)
    {
        void Lamp(Vector3 at, string c, float range, float energy)
            => shop.AddChild(new OmniLight3D { Position = at, LightColor = new Color(c), OmniRange = range, LightEnergy = energy, OmniAttenuation = 0.9f, LightSpecular = 0.15f, ShadowEnabled = false });
        Lamp(V(0f, 2.2f, -2.4f), "ffd9a0", 6.5f, 1.1f);
        Lamp(V(0f, 1.5f, 1.5f), "ffdba6", 4.6f, 0.75f);
        Lamp(V(0.1f, 1.45f, -4.85f), "dff3ff", 2.2f, 0.8f);                       // światło z lodówki
        Lamp(V(-1.9f, 4.4f, 2.6f), "fff0d2", 5.2f, 0.95f);
    }
}
