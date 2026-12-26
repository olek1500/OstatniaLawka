using System;
using Godot;
using Batch = OstatniaLawka.ClassroomProps.Batch;

namespace OstatniaLawka;

/// Rekwizyty na Wigilię: stół ze złączonych ławek, jedzenie, choinka, ozdoby, kubeczki i czapka Mikołaja.
public static class PartyProps
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static readonly Color CupRed = new("c4252b"), Cloth = new("a8242c"), ClothEdge = new("f0e6d2"), Pine = new("2f5b3c"), PineDark = new("234a31"), Bake = new("c98a45"), Crust = new("9c5f2a");
    public static readonly Color[] Bulbs = { new("ff5a4a"), new("ffd25a"), new("5fc7ff"), new("7fe08a") };
    const float Top = PartyPlan.TopY;

    // ================= kubeczek =================

    /// Czerwony kubeczek z białym środkiem. Początek układu to środek dna.
    public sealed class RedCup
    {
        public readonly Node3D Root;
        readonly MeshInstance3D _drink;
        float _level = -1f;
        static readonly CylinderMesh Out = new() { TopRadius = PartyPlan.CupR, BottomRadius = PartyPlan.CupR * 0.70f, Height = PartyPlan.CupH, RadialSegments = 28, Rings = 1, CapTop = false };
        static readonly CylinderMesh In = new() { TopRadius = PartyPlan.CupR * 0.955f, BottomRadius = PartyPlan.CupR * 0.665f, Height = PartyPlan.CupH - 0.006f, RadialSegments = 28, Rings = 1, CapTop = false };
        static readonly TorusMesh Rim = new() { InnerRadius = PartyPlan.CupR * 0.94f, OuterRadius = PartyPlan.CupR * 1.05f, Rings = 28, RingSegments = 8 };
        static readonly TorusMesh Groove = new() { InnerRadius = PartyPlan.CupR * 0.80f, OuterRadius = PartyPlan.CupR * 0.90f, Rings = 28, RingSegments = 6 };
        static readonly CylinderMesh Disc = new() { TopRadius = 1f, BottomRadius = 1f, Height = 0.0015f, RadialSegments = 24, Rings = 1 };
        static StandardMaterial3D? _inside, _vodka;

        public RedCup(Node3D parent, string name)
        {
            if (_inside == null)
            {
                _inside = MeshKit.NewMat(new Color("f7f3ea"), 0.7f);
                _inside.CullMode = BaseMaterial3D.CullModeEnum.Front;
                _vodka = MeshKit.NewMat(new Color(0.80f, 0.90f, 0.97f, 0.62f), 0.06f, 0f, 0.12f);
            }
            Root = MeshKit.Pivot(parent, Vector3.Zero, name);
            var red = MeshKit.Mat(CupRed, 0.42f);
            MeshKit.Add(Root, Out, red, V(0f, PartyPlan.CupH * 0.5f, 0f));
            MeshKit.Add(Root, In, _inside, V(0f, PartyPlan.CupH * 0.5f + 0.003f, 0f)).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            MeshKit.Add(Root, Rim, MeshKit.Mat(new Color("f7f3ea"), 0.6f), V(0f, PartyPlan.CupH, 0f));
            MeshKit.Add(Root, Groove, red, V(0f, PartyPlan.CupH * 0.42f, 0f)).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _drink = MeshKit.Add(Root, Disc, _vodka!, Vector3.Zero);
            _drink.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            Level = 0f;
        }

        /// 0..1 ile nalane.
        public float Level
        {
            get => _level;
            set
            {
                value = Mathf.Clamp(value, 0f, 1f);
                if (Mathf.Abs(value - _level) < 0.0005f) return;
                _level = value;
                _drink.Visible = value > 0.02f;
                float r = PartyPlan.CupR * Mathf.Lerp(0.68f, 0.94f, value);
                _drink.Position = V(0f, 0.008f + (PartyPlan.CupH - 0.016f) * value, 0f);
                _drink.Scale = V(r, 1f, r);
            }
        }
    }

    /// Kubeczek leżący albo stojący na stole tylko dla ozdoby.
    static void SpareCup(Batch b, Vector3 at, bool fallen, float yaw)
    {
        b.At(at, yaw);
        var m = new CylinderMesh { TopRadius = PartyPlan.CupR, BottomRadius = PartyPlan.CupR * 0.70f, Height = PartyPlan.CupH, RadialSegments = 24, Rings = 1 };
        var basis = fallen ? new Basis(Vector3.Right, 1.48f) : new Basis(Vector3.Right, Mathf.Pi);
        b.Put(m, MeshKit.Mat(CupRed, 0.42f), new Transform3D(basis, V(0f, fallen ? PartyPlan.CupR * 0.86f : PartyPlan.CupH * 0.5f, 0f)));
    }

    // ================= czapka =================

    /// Czapka Mikołaja na głowę o promieniu r (w poziomie). Początek układu: środek otoku.
    public static Node3D SantaHat(Node3D parent, Vector3 at, float r, float flop, string name)
    {
        var root = MeshKit.Pivot(parent, at, name);
        root.RotationDegrees = V(-9f, 0f, 0f);
        var red = MeshKit.Mat(new Color("b3202a"), 0.95f);
        var fur = new Color("f6f1e6");
        MeshKit.Add(root, new TorusMesh { InnerRadius = r * 0.82f, OuterRadius = r * 1.14f, Rings = 28, RingSegments = 12 }, MeshKit.Mat(fur, 1f), V(0f, 0f, 0f)).Scale = V(1f, 1.15f, 1f);
        // stożek z trzech członów, każdy bardziej opada na bok
        Vector3 p = V(0f, 0.01f, 0f);
        float rr = r * 0.98f, len = r * 0.72f, lean = 6f;
        for (int i = 0; i < 4; i++)
        {
            var seg = new Basis(Vector3.Back, Mathf.DegToRad(-flop * lean));
            var dir = seg * Vector3.Up;
            float next = rr * (i == 3 ? 0.30f : 0.70f);
            var part = MeshKit.Add(root, new CylinderMesh { BottomRadius = rr, TopRadius = next, Height = len, RadialSegments = 24, Rings = 1 }, red, p + dir * (len * 0.5f));
            part.Basis = seg;
            p += dir * len * 0.96f;
            MeshKit.Ball(root, Vector3.One * next * 2f, new Color("b3202a"), p);
            rr = next;
            len *= 0.86f;
            lean += 30f;
        }
        MeshKit.Ball(root, Vector3.One * r * 0.52f, fur, p);
        return root;
    }

    /// Opaska z porożem renifera.
    public static void Antlers(Node3D parent, Vector3 at, float r)
    {
        var root = MeshKit.Pivot(parent, at, "Rogi");
        var c = new Color("7a4d2b");
        MeshKit.Add(root, new TorusMesh { InnerRadius = r * 0.98f, OuterRadius = r * 1.07f, Rings = 24, RingSegments = 6 }, MeshKit.Mat(new Color("a8242c"), 0.9f), Vector3.Zero, V(90f, 0f, 0f));
        for (int s = -1; s <= 1; s += 2)
        {
            var side = MeshKit.Pivot(root, V(s * r * 0.55f, r * 0.80f, 0f));
            side.RotationDegrees = V(0f, 0f, s * -24f);
            MeshKit.Capsule(side, 0.011f, 0.15f, c, V(0f, 0.07f, 0f));
            MeshKit.Capsule(side, 0.009f, 0.08f, c, V(s * 0.024f, 0.075f, 0f), V(0f, 0f, s * -48f));
            MeshKit.Capsule(side, 0.009f, 0.07f, c, V(s * -0.018f, 0.105f, 0f), V(0f, 0f, s * 40f));
        }
    }

    // ================= stół =================

    /// Szesnaście ławek dosuniętych do siebie w jeden blat. Szpary między nimi mają być widoczne.
    public static void Table(Batch b, Random r)
    {
        var top = ClassroomProps.DeskTopMaterial();
        float dx = Layout.DeskSize.X, dz = Layout.DeskSize.Z;
        for (int c = 0; c < 2; c++)
            for (int k = 0; k < 8; k++)
            {
                float x = PartyPlan.X0 + dx * (c + 0.5f), z = PartyPlan.Z0 + dz * (k + 0.5f);
                ClassroomProps.Desk(b, x, z, top, r.Next(2) == 0, k == 0);
            }
        b.At(Vector3.Zero);
        float mid = (PartyPlan.X0 + PartyPlan.X1) * 0.5f;
        b.Slab(mid - 0.004f, mid + 0.004f, Top - 0.02f, Top + 0.0012f, PartyPlan.Z0, PartyPlan.Z1, Palette.WoodDark, false);

        // czerwony bieżnik przez środek, od końca stołu prawie do gracza, z przodu zwisa
        const float w = 0.34f, z1 = 2.72f;
        b.Slab(mid - w, mid + w, Top + 0.001f, Top + 0.0045f, PartyPlan.Z0 - 0.004f, z1, Cloth, false);
        b.Slab(mid - w, mid + w, Top - 0.20f, Top + 0.0045f, PartyPlan.Z0 - 0.008f, PartyPlan.Z0 - 0.004f, Cloth, false);
        for (int s = -1; s <= 1; s += 2)
            b.Slab(mid + s * (w - 0.03f) - 0.008f, mid + s * (w - 0.03f) + 0.008f, Top + 0.0045f, Top + 0.0052f, PartyPlan.Z0, z1 - 0.03f, ClothEdge, false);
        b.Slab(mid - w + 0.03f, mid + w - 0.03f, Top + 0.0045f, Top + 0.0052f, z1 - 0.046f, z1 - 0.03f, ClothEdge, false);
        for (int i = 0; i < 9; i++)                                // haftowane gwiazdki
            foreach (float a in new[] { 0f, 60f, 120f })
                b.Box(V(0.052f, 0.0008f, 0.006f), ClothEdge, V(mid + (i % 2 == 0 ? -0.22f : 0.22f), Top + 0.005f, 2.5f - i * 0.31f), V(0f, a, 0f), false);
    }

    internal static void Plate(Batch b, Vector3 at, float d, Color c)
    {
        b.At(at);
        b.Round(V(d * 0.62f, 0.008f, d * 0.62f), c, V(0f, 0.004f, 0f), default, false);
        b.Round(V(d, 0.006f, d), c, V(0f, 0.011f, 0f));
        b.Round(V(d * 0.76f, 0.003f, d * 0.76f), c.Darkened(0.07f), V(0f, 0.0145f, 0f), default, false);
    }

    static void Croissant(Batch b, Vector3 at, float yaw)
    {
        b.At(at, yaw);
        for (int i = -3; i <= 3; i++)
        {
            float a = i * 0.36f, d = 0.050f - 0.0075f * Mathf.Abs(i);
            b.Put(b.BallM, MeshKit.Mat(i % 2 == 0 ? Bake : Crust, 0.6f), new Transform3D(new Basis(Vector3.Up, -a) * Basis.FromScale(V(0.036f, d, d * 1.15f)), V(0.062f * Mathf.Sin(a), d * 0.45f, 0.062f * (1f - Mathf.Cos(a)))));
        }
    }

    internal static void Gingerbread(Batch b, Vector3 at, float yaw, int kind)
    {
        b.At(at, yaw);
        var c = new Color("8a4f28");
        var ice = new Color("fbf6ec");
        if (kind == 0)                                             // serce
        {
            b.Round(V(0.040f, 0.010f, 0.040f), c, V(-0.015f, 0.005f, -0.010f));
            b.Round(V(0.040f, 0.010f, 0.040f), c, V(0.015f, 0.005f, -0.010f));
            b.Box(V(0.043f, 0.010f, 0.043f), c, V(0f, 0.005f, 0.006f), V(0f, 45f, 0f));
            b.Round(V(0.012f, 0.002f, 0.012f), Palette.Red, V(0f, 0.011f, 0f), default, false);
        }
        else if (kind == 1)                                        // gwiazdka
            foreach (float a in new[] { 0f, 60f, 120f }) { b.Box(V(0.074f, 0.010f, 0.022f), c, V(0f, 0.005f, 0f), V(0f, a, 0f)); b.Box(V(0.050f, 0.002f, 0.004f), ice, V(0f, 0.011f, 0f), V(0f, a, 0f), false); }
        else                                                       // ludzik
        {
            b.Round(V(0.034f, 0.010f, 0.034f), c, V(0f, 0.005f, -0.034f));
            b.Box(V(0.030f, 0.010f, 0.046f), c, V(0f, 0.005f, 0f));
            b.Box(V(0.080f, 0.010f, 0.017f), c, V(0f, 0.005f, -0.008f));
            b.Box(V(0.017f, 0.010f, 0.040f), c, V(-0.012f, 0.005f, 0.034f), V(0f, -14f, 0f));
            b.Box(V(0.017f, 0.010f, 0.040f), c, V(0.012f, 0.005f, 0.034f), V(0f, 14f, 0f));
            for (int i = 0; i < 2; i++) b.Ball(0.006f, ice, V(0f, 0.011f, -0.006f + i * 0.014f), false);
            b.Ball(0.005f, ice, V(-0.007f, 0.011f, -0.037f), false); b.Ball(0.005f, ice, V(0.007f, 0.011f, -0.037f), false);
        }
    }

    internal static void Bottle(Batch b, Vector3 at, Color drink, Color label, float full, float h = 0.31f)
    {
        b.At(at);
        const float r = 0.043f;
        var glass = MeshKit.Mat(new Color(drink.Lightened(0.55f), 0.42f), 0.1f);
        b.Round(V(r * 1.86f, h * 0.62f * full, r * 1.86f), drink, V(0f, h * 0.31f * full + 0.004f, 0f));
        b.Put(b.RoundM, glass, new Transform3D(Basis.FromScale(V(r * 2f, h * 0.64f, r * 2f)), V(0f, h * 0.32f, 0f)), false);
        b.Put(b.BallM, glass, new Transform3D(Basis.FromScale(V(r * 2f, r * 1.7f, r * 2f)), V(0f, h * 0.64f, 0f)), false);
        b.Put(b.RoundM, glass, new Transform3D(Basis.FromScale(V(0.029f, h * 0.24f, 0.029f)), V(0f, h * 0.84f, 0f)), false);
        b.Round(V(r * 2.03f, h * 0.24f, r * 2.03f), label, V(0f, h * 0.33f, 0f), default, false);
        b.Round(V(0.032f, 0.020f, 0.032f), label.Darkened(0.2f), V(0f, h * 0.97f, 0f));
    }

    internal static void Mandarin(Batch b, Vector3 at)
    {
        b.At(at);
        b.Put(b.BallM, MeshKit.Mat(new Color("ee8a26"), 0.55f), new Transform3D(Basis.FromScale(V(0.058f, 0.050f, 0.058f)), V(0f, 0.025f, 0f)));
        b.Round(V(0.008f, 0.004f, 0.008f), Pine, V(0f, 0.050f, 0f), default, false);
    }

    static void Bowl(Batch b, Vector3 at, float d, float h, Color c, Color inside)
    {
        b.At(at);
        b.Put(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.30f, Height = 1f, RadialSegments = 28, Rings = 1 }, MeshKit.Mat(c, 0.5f), new Transform3D(Basis.FromScale(V(d, h, d)), V(0f, h * 0.5f, 0f)));
        b.Round(V(d * 0.90f, 0.004f, d * 0.90f), inside, V(0f, h + 0.0005f, 0f), default, false);
    }

    /// Wszystko, co da się zjeść. Pusty zostaje kawałek przed graczem: tam stoją kubeczki i termos.
    public static void Food(Batch b, Random r)
    {
        float mid = (PartyPlan.X0 + PartyPlan.X1) * 0.5f;
        Color white = new("f4f0e6"), blue = new("dfe8ee");
        // środek: barszcz z uszkami, makowiec, sernik, mandarynki, pierniki
        Bowl(b, V(mid, Top + 0.005f, 1.28f), 0.30f, 0.13f, white, new Color("8c1524"));
        for (int i = 0; i < 6; i++) b.Put(b.BallM, MeshKit.Mat(new Color("ecd9b0"), 0.7f), new Transform3D(new Basis(Vector3.Up, i * 1.1f) * Basis.FromScale(V(0.040f, 0.018f, 0.028f)), V(0.085f * Mathf.Sin(i * 1.05f), 0.135f, 0.085f * Mathf.Cos(i * 1.05f))), false);
        b.Tube(V(0.05f, 0.13f, 0.02f), V(0.19f, 0.25f, -0.05f), 0.006f, Palette.MetalLight);

        Plate(b, V(mid + 0.02f, Top + 0.005f, 2.02f), 0.33f, blue);
        for (int i = 0; i < 5; i++)                                // plastry makowca
        {
            b.At(V(mid + 0.02f, Top + 0.022f, 2.02f), 8f);
            b.Round(V(0.085f, 0.022f, 0.085f), Bake, V(-0.095f + i * 0.047f, 0.040f, 0f), V(0f, 0f, 72f));
            b.Round(V(0.064f, 0.0235f, 0.064f), new Color("2b2430"), V(-0.095f + i * 0.047f, 0.040f, 0f), V(0f, 0f, 72f), false);
            b.Round(V(0.030f, 0.0245f, 0.030f), Bake, V(-0.095f + i * 0.047f, 0.040f, 0f), V(0f, 0f, 72f), false);
        }
        Plate(b, V(mid - 0.04f, Top + 0.005f, 0.50f), 0.30f, white);
        for (int i = 0; i < 7; i++) Mandarin(b, V(mid - 0.04f + (i < 6 ? 0.075f * Mathf.Sin(i * 1.05f) : 0f), Top + (i < 6 ? 0.018f : 0.058f), 0.50f + (i < 6 ? 0.075f * Mathf.Cos(i * 1.05f) : 0f)));
        Plate(b, V(mid + 0.60f, Top, 0.86f), 0.27f, white);
        for (int i = 0; i < 5; i++) Croissant(b, V(mid + 0.60f + 0.062f * Mathf.Sin(i * 1.26f), Top + 0.015f, 0.86f + 0.062f * Mathf.Cos(i * 1.26f)), i * 72f);
        Plate(b, V(mid - 0.66f, Top, 1.72f), 0.27f, white);
        for (int i = 0; i < 4; i++) Croissant(b, V(mid - 0.66f + 0.058f * Mathf.Sin(i * 1.57f), Top + 0.015f, 1.72f + 0.058f * Mathf.Cos(i * 1.57f)), i * 90f + 20f);
        Plate(b, V(mid + 0.34f, Top, 2.62f), 0.26f, blue);
        for (int i = 0; i < 6; i++) Gingerbread(b, V(mid + 0.34f + (i < 5 ? 0.075f * Mathf.Sin(i * 1.26f) : 0f), Top + (i < 5 ? 0.016f : 0.027f), 2.62f + (i < 5 ? 0.075f * Mathf.Cos(i * 1.26f) : 0f)), i * 64f + 10f, i % 3);
        Plate(b, V(mid - 0.62f, Top, 0.62f), 0.24f, blue);
        for (int i = 0; i < 5; i++) Gingerbread(b, V(mid - 0.62f + 0.065f * Mathf.Sin(i * 1.26f), Top + 0.016f, 0.62f + 0.065f * Mathf.Cos(i * 1.26f)), i * 50f, (i + 1) % 3);
        Plate(b, V(-1.98f, Top, 3.20f), 0.20f, white);             // talerzyk gracza
        Gingerbread(b, V(-2.01f, Top + 0.016f, 3.19f), 20f, 2);
        Gingerbread(b, V(-1.95f, Top + 0.016f, 3.23f), -30f, 0);
        Bowl(b, V(mid + 0.55f, Top, 1.95f), 0.20f, 0.075f, Palette.Clothes[1], new Color("e6b85a"));
        for (int i = 0; i < 12; i++) b.Put(b.BallM, MeshKit.Mat(new Color("edc266"), 0.7f), new Transform3D(new Basis(Vector3.Up, i * 0.9f) * new Basis(Vector3.Right, 0.4f * Mathf.Sin(i * 2.1f)) * Basis.FromScale(V(0.050f, 0.008f, 0.038f)), V((float)(r.NextDouble() - 0.5) * 0.13f, 0.078f + 0.012f * (i % 3), (float)(r.NextDouble() - 0.5) * 0.13f)), false);

        // napoje
        Bottle(b, V(mid + 0.16f, Top + 0.005f, 0.92f), new Color("9c1f3c"), new Color("f0e4c8"), 0.8f);
        Bottle(b, V(mid - 0.20f, Top + 0.005f, 1.66f), new Color("d9822b"), new Color("5f7f56"), 0.55f);
        Bottle(b, V(mid + 0.24f, Top + 0.005f, 1.62f), new Color("3a1c12"), new Color("b8322a"), 0.7f, 0.33f);
        Bottle(b, V(mid - 0.16f, Top + 0.005f, 0.02f), new Color("9c1f3c"), new Color("f0e4c8"), 0.35f);
        Bottle(b, V(mid + 0.12f, Top + 0.005f, -0.06f), new Color("d9822b"), new Color("5f7f56"), 0.9f);
        SpareCup(b, V(mid + 0.02f, Top + 0.005f, 2.40f), true, 35f);
        SpareCup(b, V(mid - 0.26f, Top + 0.005f, 0.98f), false, 0f);
        SpareCup(b, V(mid - 0.30f, Top + 0.005f, 0.24f), true, -60f);

        // serwetki i talerzyki przy ludziach
        for (int i = 0; i < PartyPlan.Guests; i++)
        {
            var (p, yaw) = PartyPlan.Seats[i];
            b.At(V(p.X, Top, p.Z), yaw);
            b.Box(V(0.125f, 0.0016f, 0.125f), i % 2 == 0 ? new Color("d8433f") : new Color("3f7d54"), V(-0.10f, 0.0010f, -0.60f), V(0f, 14f - i * 7f, 0f), false);
            var plate = b.Origin * V(-0.10f, 0.002f, -0.60f);
            Plate(b, plate, 0.17f, white);
            if (i % 3 != 1) Gingerbread(b, plate + V(0f, 0.015f, 0f), i * 47f, i % 3);
            else { b.At(plate, i * 40f); b.Box(V(0.055f, 0.030f, 0.060f), new Color("f0dca4"), V(0f, 0.030f, 0f)); b.Box(V(0.056f, 0.006f, 0.061f), Crust, V(0f, 0.017f, 0f), default, false); }   // sernik
        }
    }

    // ================= choinka i ozdoby =================

    /// Choinka z gwiazdą i prezentami. Zwraca materiały lampek, po jednym na kolor.
    public static void Tree(Batch b, Vector3 at, StandardMaterial3D[] bulbs, Random r, bool gifts = true)
    {
        b.At(at);
        b.Round(V(0.36f, 0.24f, 0.36f), new Color("a8242c"), V(0f, 0.12f, 0f));
        b.Round(V(0.33f, 0.02f, 0.33f), new Color("3a2a1c"), V(0f, 0.235f, 0f), default, false);
        b.Round(V(0.075f, 0.40f, 0.075f), Palette.WoodDark, V(0f, 0.40f, 0f));
        float y = 0.42f;
        for (int k = 0; k < 6; k++)                                // piętra, każde z kilkunastu opadających gałęzi
        {
            float R = 0.66f - 0.095f * k, h = 0.40f - 0.022f * k;
            b.Put(new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 18, Rings = 1 }, MeshKit.Mat(k % 2 == 0 ? Pine : PineDark, 0.95f), new Transform3D(new Basis(Vector3.Up, k * 0.3f) * Basis.FromScale(V(R * 1.72f, h, R * 1.72f)), V(0f, y + h * 0.5f, 0f)));
            int n = 15 - k;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Tau * i / n + k * 0.4f, drop = 0.045f;
                Vector3 dir = V(Mathf.Sin(a), 0f, Mathf.Cos(a));
                b.Tube(V(0f, y + h * 0.42f, 0f) + dir * R * 0.42f, V(0f, y - drop, 0f) + dir * R, 0.036f - 0.002f * k, (i + k) % 2 == 0 ? Pine : PineDark);
                if (i % 2 == 0) b.Put(b.BallM, bulbs[(i / 2 + k) % bulbs.Length], new Transform3D(Basis.FromScale(Vector3.One * 0.034f), V(0f, y + 0.055f, 0f) + dir * R * 0.90f), false);
                else if (i % 4 == 1) b.Put(b.BallM, MeshKit.Mat(new[] { new Color("c8372f"), new Color("d9a63a"), new Color("d8dde2") }[(i / 4 + k) % 3], 0.18f, 0.55f), new Transform3D(Basis.FromScale(Vector3.One * 0.070f), V(0f, y - 0.075f, 0f) + dir * R * 0.95f));
            }
            y += h * 0.72f;
        }
        for (int i = 0; i < 5; i++)                                // gwiazda
            b.Put(new PrismMesh { Size = V(0.050f, 0.115f, 0.022f) }, bulbs[1], new Transform3D(new Basis(Vector3.Back, i * Mathf.Tau / 5f), V(0.055f * -Mathf.Sin(i * Mathf.Tau / 5f), y + 0.13f + 0.055f * Mathf.Cos(i * Mathf.Tau / 5f), 0f)));
        if (!gifts) return;
        Gift(b, at + V(-0.62f, 0f, 0.42f), 18f, V(0.30f, 0.20f, 0.24f), new Color("2f6d8e"), new Color("f0d874"));
        Gift(b, at + V(-0.28f, 0f, 0.66f), -12f, V(0.22f, 0.14f, 0.22f), new Color("c23b34"), new Color("f4efe2"));
        Gift(b, at + V(-0.62f, 0.20f, 0.42f), 40f, V(0.17f, 0.10f, 0.15f), new Color("5f7f56"), new Color("d8433f"));
        Gift(b, at + V(0.30f, 0f, 0.62f), 28f, V(0.26f, 0.28f, 0.20f), new Color("e0a63a"), new Color("7d2130"));
    }

    internal static void Gift(Batch b, Vector3 at, float yaw, Vector3 s, Color c, Color ribbon)
    {
        b.At(at, yaw);
        b.Box(s, c, V(0f, s.Y * 0.5f, 0f));
        b.Box(V(0.030f, s.Y + 0.004f, s.Z + 0.004f), ribbon, V(0f, s.Y * 0.5f, 0f), default, false);
        b.Box(V(s.X + 0.004f, s.Y + 0.004f, 0.030f), ribbon, V(0f, s.Y * 0.5f, 0f), default, false);
        for (int i = -1; i <= 1; i += 2) b.Put(b.BallM, MeshKit.Mat(ribbon), new Transform3D(new Basis(Vector3.Back, i * 0.5f) * Basis.FromScale(V(0.075f, 0.032f, 0.040f)), V(i * 0.034f, s.Y + 0.018f, 0f)));
    }

    /// Sznur lampek zwisający między dwoma punktami.
    public static void Lights(Batch b, Vector3 a, Vector3 z, float sag, int n, StandardMaterial3D[] bulbs)
    {
        b.At(Vector3.Zero);
        Vector3 was = a;
        for (int i = 1; i <= n; i++)
        {
            float t = (float)i / n;
            var p = a.Lerp(z, t) - V(0f, sag * 4f * t * (1f - t), 0f);
            b.Tube(was, p, 0.0035f, new Color("2f4a38"), false);
            if (i < n) b.Put(b.BallM, bulbs[i % bulbs.Length], new Transform3D(Basis.FromScale(V(0.026f, 0.038f, 0.026f)), p - V(0f, 0.022f, 0f)), false);
            was = p;
        }
    }

    /// Gwiazdka z papieru na nitce pod sufitem.
    public static void PaperStar(Batch b, Vector3 at, float size, float yaw, Color c)
    {
        b.At(at, yaw);
        b.Tube(V(0f, size * 0.5f, 0f), V(0f, Layout.Height - at.Y, 0f), 0.0015f, Palette.Paper, false);
        for (int i = 0; i < 6; i++)
            b.Put(new PrismMesh { Size = V(size * 0.27f, size * 0.52f, 0.010f) }, MeshKit.Mat(c, 0.95f), new Transform3D(new Basis(Vector3.Back, i * Mathf.Tau / 6f), V(-Mathf.Sin(i * Mathf.Tau / 6f), Mathf.Cos(i * Mathf.Tau / 6f), 0f) * size * 0.24f));
    }

    /// Śnieżynka wycięta z papieru, przyklejona do szyby (x = okna).
    public static void Snowflake(Batch b, Vector3 at, float size)
    {
        b.At(at, 90f);
        var c = new Color("fbfaf4");
        for (int i = 0; i < 3; i++)
        {
            b.Box(V(size, size * 0.075f, 0.003f), c, Vector3.Zero, V(0f, 0f, i * 60f), false);
            for (int s = -1; s <= 1; s += 2)
            {
                var o = new Basis(Vector3.Back, Mathf.DegToRad(i * 60f)) * V(s * size * 0.30f, 0f, 0f);
                b.Box(V(size * 0.24f, size * 0.055f, 0.003f), c, o, V(0f, 0f, i * 60f + 55f), false);
                b.Box(V(size * 0.24f, size * 0.055f, 0.003f), c, o, V(0f, 0f, i * 60f - 55f), false);
            }
        }
    }

    /// Dwie zapasowe ławki pod ścianą przy drzwiach: garnek, sterta talerzy, magnetofon i krzesła jedno na drugim.
    public static void Sideboard(Batch b)
    {
        var top = ClassroomProps.DeskTopMaterial();
        ClassroomProps.Desk(b, 2.95f, 4.0f, top, false, true);
        Vector3 d = V(2.95f, Top, 4.0f);
        b.At(d);
        b.Round(V(0.30f, 0.21f, 0.30f), new Color("c9ced2"), V(-0.42f, 0.105f, 0f));
        b.Round(V(0.31f, 0.018f, 0.31f), new Color("aeb4b9"), V(-0.42f, 0.218f, 0f));
        b.Ball(0.035f, Palette.Ink, V(-0.42f, 0.24f, 0f));
        for (int i = 0; i < 7; i++) b.Round(V(0.21f, 0.007f, 0.21f), new Color("f4f0e6"), V(-0.05f, 0.005f + i * 0.0085f, 0.04f), default, i == 6);
        b.Box(V(0.44f, 0.20f, 0.13f), new Color("3a3f4a"), V(0.40f, 0.10f, -0.02f), V(0f, -10f, 0f));
        for (int s = -1; s <= 1; s += 2) b.Round(V(0.13f, 0.012f, 0.13f), Palette.MetalLight, V(0.40f + s * 0.135f, 0.095f, -0.088f + s * 0.024f), V(90f, 0f, 10f), false);
        b.Tube(V(0.20f, 0.20f, 0.015f), V(0.20f, 0.265f, 0.015f), 0.008f, Palette.MetalLight); b.Tube(V(0.60f, 0.20f, -0.055f), V(0.60f, 0.265f, -0.055f), 0.008f, Palette.MetalLight);
        b.Tube(V(0.20f, 0.265f, 0.015f), V(0.60f, 0.265f, -0.055f), 0.010f, Palette.MetalLight);
        for (int i = 0; i < 4; i++) ClassroomProps.Chair(b, V(3.45f, i * 0.115f, 1.9f), -90f);
        for (int i = 0; i < 3; i++) ClassroomProps.Chair(b, V(3.45f, i * 0.115f, 1.35f), -90f);
    }
}
