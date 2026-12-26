using System;
using Godot;
using Batch = OstatniaLawka.ClassroomProps.Batch;

namespace OstatniaLawka;

/// Szatnia po przejściu Wigilii: zawalony wieszak, ławka na grzbiecie, choinka na podłodze i wszystko, co z tego spadło.
/// Środek sali, przejście na korytarz i droga gracza zostają puste, bo tamtędy się chodzi (HostWay, ProfWay, OutWay).
public partial class Cloakroom
{
    static readonly Color Barszcz = new(0.46f, 0.05f, 0.10f, 0.72f), Water = new(0.70f, 0.80f, 0.88f, 0.34f);
    static readonly Color CupRed = new("c4252b"), Paper = new("f4f1e8");

    void Mess(Random r)
    {
        var b = new Batch();
        FallenRack(b, r);
        ThrownCoats(b, r);
        Cups(b);
        Dinner(b);
        Tapes(b);
        b.Flush(this);

        // ławka leży na plecach, nogi sterczą na salę
        Prop("Lawka", V(-1.78f, 0.178f, -1.40f), V(-90f, 3f, 0f), Bench);
        Prop("Choinka", V(-3.16f, 0.20f, -0.88f), V(-86f, 221f, 0f), t => PartyProps.Tree(t, Vector3.Zero, _bulbs, r, false), 0.62f);
        b = new Batch();
        Baubles(b);
        b.Flush(this);
        Prop("Termos", V(-0.98f, 0.045f, 0.36f), V(0f, 24f, 90f), Thermos);
        Prop("Butelka1", V(-1.86f, 0.044f, 0.10f), V(90f, 62f, 0f), t => PartyProps.Bottle(t, Vector3.Zero, new Color("d8dde2"), new Color("e8e2cf"), 0f));
        Prop("Butelka2", V(-0.42f, 0.044f, 0.72f), V(90f, -38f, 0f), t => PartyProps.Bottle(t, Vector3.Zero, new Color("a5283a"), new Color("f0d874"), 0f));
        Prop("Butelka3", V(1.42f, 0.044f, 0.16f), V(90f, 118f, 0f), t => PartyProps.Bottle(t, Vector3.Zero, new Color("d8dde2"), new Color("2f6d8e"), 0f));
        Prop("But", V(-2.12f, 0f, -0.86f), V(0f, 58f, 0f), HerringBoot);
        Prop("Pacholek", V(1.62f, 0f, -0.14f), V(0f, 20f, 0f), Cone);
        Prop("Prezent", V(0.98f, 0.012f, 0.42f), V(0f, 0f, 90f), t => PartyProps.Gift(t, Vector3.Zero, 24f, V(0.30f, 0.20f, 0.24f), new Color("2f6d8e"), new Color("f0d874")));
        PartyProps.SantaHat(this, V(1.62f, 0.49f, -0.14f), 0.075f, -1f, "CzapkaPacholka");

        // jarzeniówka wisi na jednym końcu
        Prop("Oprawa", V(-1.05f, Ceil - 0.03f, -1.4f), V(0f, 0f, -15f), t =>
        {
            t.Box(V(1.30f, 0.05f, 0.18f), new Color("f2f0ea"), V(0.65f, 0f, 0f), default, false);
            t.Box(V(1.24f, 0.03f, 0.05f), MeshKit.Mat(new Color("fff6e2"), 0.6f, 0f, 2.4f), V(0.65f, -0.04f, 0f), default, false);
        });
        ClassroomProps.Text(this, "SAWI TU BYŁ", 0.17f, new Color("b3202a"), V(0.38f, 1.62f, BackZ + 0.016f), V(0f, 0f, 7f)).Shaded = true;
    }

    /// Kilka klocków pod wspólnym węzłem, żeby dało się je przewrócić razem.
    void Prop(string name, Vector3 at, Vector3 rot, Action<Batch> make, float scale = 1f)
    {
        var node = MeshKit.Pivot(this, at, name);
        node.RotationDegrees = rot;
        node.Scale = Vector3.One * scale;
        var b = new Batch();
        make(b);
        b.Flush(node);
    }

    // ================= wieszak i kurtki =================

    static float RailAt(float x) => Mathf.Lerp(RailHigh.Y, RailLow.Y, (x - RailHigh.X) / (RailLow.X - RailHigh.X));
    static readonly Vector3 RailHigh = V(-3.22f, 1.72f, -2.32f), RailLow = V(0.02f, 0.40f, -2.38f);

    /// Wieszak pod ścianą: prawa noga się złamała, belka zjechała i kurtki zsunęły się na jeden koniec.
    static void FallenRack(Batch b, Random r)
    {
        b.At(Vector3.Zero);
        b.Tube(V(-3.28f, 0f, -2.25f), RailHigh + V(0f, 0.06f, 0f), 0.022f, Palette.Metal);
        b.Tube(V(-3.25f, 0.03f, -2.49f), V(-3.25f, 0.03f, -2.01f), 0.020f, Palette.Metal);
        b.Tube(V(0.10f, 0.024f, -2.72f), V(-0.95f, 0.024f, -2.05f), 0.022f, Palette.Metal);                   // złamany słupek
        b.Tube(V(0.30f, 0.020f, -2.50f), V(0.42f, 0.020f, -2.94f), 0.020f, Palette.Metal);
        var rail = RailLow - RailHigh;
        float tilt = Mathf.RadToDeg(Mathf.Atan2(rail.Y, rail.X)), turn = Mathf.RadToDeg(Mathf.Atan2(-rail.Z, rail.X));
        b.Box(V(rail.Length(), 0.08f, 0.026f), Palette.Wood, (RailHigh + RailLow) * 0.5f, V(0f, turn, tilt));
        for (int i = 1; i < 17; i++)
        {
            var p = RailHigh.Lerp(RailLow, i / 17f);
            foreach (float s in new[] { -1f, 1f }) b.Tube(p, p + V(0.02f, 0.035f, s * 0.09f), 0.007f, Palette.MetalLight, false);
        }
        float[] left = { 0.07f, 0.15f, 0.22f, 0.34f, 0.40f, 0.47f, 0.53f, 0.60f };
        for (int i = 0; i < left.Length; i++) Coat(b, RailHigh.Lerp(RailLow, left[i]) + V(0f, -0.02f, i % 2 == 0 ? 0.13f : -0.13f), i % 2 == 0 ? 6f : 186f, Cloth[(i * 7 + 7) % Cloth.Length], i % 3 == 2 ? 0 : i % 3, r);
    }

    /// Kurtki na podłodze: sterta pod zjechaną belką i kilka rzuconych tam, gdzie kto stał.
    static void ThrownCoats(Batch b, Random r)
    {
        // sterta: im później spadła, tym wyżej leży
        foreach (var (x, y, z, yaw, c, kind) in new[]
        {
            (-0.42f, 0.00f, -2.08f, -86f, 9, 0), (0.04f, 0.00f, -2.62f, -98f, 1, 2), (-0.34f, 0.05f, -2.74f, -58f, 4, 0), (-0.02f, 0.10f, -2.32f, -112f, 2, 1),
            (0.10f, 0.09f, -2.44f, -70f, 8, 0), (-0.14f, 0.15f, -2.56f, -92f, 5, 0),
        }) Dropped(b, V(x, y, z), yaw, Cloth[c], kind, r);
        // po sali
        foreach (var (x, z, yaw, c, kind) in new[]
        {
            (-1.62f, 0.98f, 74f, 0, 1), (2.72f, -0.72f, -158f, 2, 2), (1.95f, 1.10f, 38f, 5, 0), (0.10f, 2.10f, -112f, 3, 0),
        }) Dropped(b, V(x, 0f, z), yaw, Cloth[c], kind, r);
        // szaliki
        Scarf(b, new Color("e0b84a"), new Color("a5443a"), V(-1.28f, 0f, 0.02f), V(-1.12f, 0f, 0.16f), V(-1.34f, 0f, 0.28f), V(-1.20f, 0f, 0.46f), V(-1.36f, 0f, 0.58f));
        Scarf(b, new Color("d9d2be"), new Color("2c5f6b"), V(0.42f, 0f, 0.52f), V(0.62f, 0f, 0.40f), V(0.74f, 0f, 0.58f), V(0.96f, 0f, 0.66f));
        // buty, każdy osobno
        foreach (var (x, z, yaw, roll, c) in new[] { (-1.30f, -1.10f, 150f, 0f, 8), (-1.98f, -1.14f, 20f, 90f, 8), (0.62f, 0.12f, -70f, 90f, 9), (-0.95f, 0.88f, 110f, 0f, 9), (2.36f, 0.16f, 12f, 90f, 4), (1.18f, 0.86f, 200f, 0f, 4) })
            Boot(b, V(x, 0f, z), yaw, roll, Cloth[c]);
    }

    /// Kurtka na podłodze, zamkiem do góry. at: gdzie leży kołnierz, dół ucieka w stronę yaw.
    static void Dropped(Batch b, Vector3 at, float yaw, Color c, int kind, Random r)
        => Coat(b, new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Basis.FromScale(V(1.12f, 0.46f, 1f)) * new Basis(Vector3.Right, -Mathf.Pi / 2f), at + V(0f, 0.045f, 0f)), c, kind, r, 0.10f);

    static void Scarf(Batch b, Color wool, Color stripe, params Vector3[] way)
    {
        b.At(Vector3.Zero);
        for (int k = 1; k < way.Length; k++)
        {
            var d = way[k] - way[k - 1];
            float yaw = Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z)), len = d.Length();
            b.Round(V(0.110f, 0.020f, 0.110f), wool, way[k] + V(0f, 0.010f, 0f));                              // zagięcie
            for (int i = 0; i < 5; i++) b.Box(V(0.110f, 0.020f, len / 5f), MeshKit.Mat(i is 1 or 3 ? stripe : wool, 1f), way[k - 1].Lerp(way[k], (i + 0.5f) / 5f) + V(0f, 0.010f, 0f), V(0f, yaw, 0f));
        }
    }

    /// Jeden but. roll 90 = leży na boku.
    static void Boot(Batch b, Vector3 at, float yaw, float roll, Color c)
    {
        b.Origin = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Basis(Vector3.Back, Mathf.DegToRad(roll)), at + V(0f, roll != 0f ? 0.044f : 0f, 0f));
        var m = MeshKit.Mat(c, 0.8f);
        b.Tube(b.RoundM, V(0f, 0.05f, -0.03f), V(0f, 0.20f, -0.04f), 0.042f, m);
        b.Put(b.BallM, m, ClassroomProps.Xf(V(0f, 0.045f, 0.03f), V(0.085f, 0.085f, 0.19f)));
        b.Box(V(0.088f, 0.018f, 0.20f), Palette.Ink, V(0f, 0.010f, 0.025f), default, false);
        b.Round(V(0.066f, 0.004f, 0.066f), Palette.Ink, V(0f, 0.200f, -0.04f), default, false);
    }

    // ================= po kolacji =================

    static void Puddle(Batch b, Vector3 at, float size, Color c, float yaw)
    {
        b.At(at, yaw);
        var m = MeshKit.Mat(c, 0.05f);
        b.Put(b.RoundM, m, ClassroomProps.Xf(V(0f, 0.0022f, 0f), V(size, 0.0016f, size * 0.66f)), false);
        b.Put(b.RoundM, m, ClassroomProps.Xf(V(size * 0.44f, 0.0030f, size * 0.12f), V(size * 0.46f, 0.0016f, size * 0.34f)), false);
        b.Put(b.RoundM, m, ClassroomProps.Xf(V(-size * 0.52f, 0.0026f, -size * 0.20f), V(size * 0.16f, 0.0016f, size * 0.14f)), false);
    }

    static readonly CylinderMesh CupM = new() { TopRadius = PartyPlan.CupR, BottomRadius = PartyPlan.CupR * 0.70f, Height = PartyPlan.CupH, RadialSegments = 24, Rings = 1 };
    static readonly CylinderMesh CupInM = new() { TopRadius = PartyPlan.CupR * 0.92f, BottomRadius = PartyPlan.CupR * 0.92f, Height = 0.002f, RadialSegments = 24, Rings = 1 };

    /// Kubeczek: 0 stoi, 1 leży, 2 stoi do góry dnem, 3 zgnieciony.
    static void Cup(Batch b, float x, float z, float yaw, int how)
    {
        float h = PartyPlan.CupH, w = PartyPlan.CupR;
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * (how switch { 1 => new Basis(Vector3.Right, 1.48f), 2 => new Basis(Vector3.Right, Mathf.Pi), 3 => new Basis(Vector3.Right, 1.40f) * Basis.FromScale(V(1.15f, 0.72f, 0.45f)), _ => Basis.Identity });
        b.Origin = new Transform3D(turn, V(x, how switch { 1 => w * 0.88f, 3 => w * 0.44f, _ => h * 0.5f }, z));
        b.Put(CupM, MeshKit.Mat(CupRed, 0.42f), Transform3D.Identity);
        if (how != 2) b.Put(CupInM, MeshKit.Mat(Paper, 0.7f), new Transform3D(Basis.Identity, V(0f, h * 0.5f, 0f)), false);
    }

    static void Cups(Batch b)
    {
        foreach (var (x, z, yaw, how) in new[]
        {
            (-1.30f, -0.90f, 20f, 1), (-1.62f, -1.02f, 0f, 0), (-1.86f, -0.12f, 200f, 1), (-1.52f, 0.30f, 80f, 0), (-0.70f, 0.42f, 140f, 1), (-0.62f, 0.92f, 10f, 3),
            (0.12f, 0.52f, 250f, 1), (0.30f, 0.70f, 0f, 2), (0.82f, 0.18f, 60f, 1), (1.30f, 0.52f, 0f, 0), (1.92f, -0.42f, 310f, 1), (2.42f, 1.02f, 30f, 3), (-2.24f, 1.32f, 170f, 1), (0.42f, -2.70f, 40f, 1),
        }) Cup(b, x, z, yaw, how);
        // wieża, która jako jedyna przetrwała
        for (int i = 0; i < 3; i++) Cup(b, 2.56f + i * 0.086f, 0.12f, 0f, 2);
        Puddle(b, V(-0.62f, 0f, 0.26f), 0.36f, Barszcz, 24f);
        Puddle(b, V(0.70f, 0f, 0.26f), 0.30f, Barszcz, -40f);
        Puddle(b, V(-1.46f, 0f, -0.96f), 0.34f, Water, 8f);
        Puddle(b, V(-1.98f, 0f, -0.02f), 0.28f, Barszcz, 70f);
        Puddle(b, V(-0.86f, 0f, 0.52f), 0.30f, Water, 0f);
        Puddle(b, V(1.72f, 0f, -0.52f), 0.26f, Barszcz, 130f);
    }

    /// Talerz do góry dnem, pierogi, mandarynki i pierniki.
    static void Dinner(Batch b)
    {
        b.Origin = new Transform3D(new Basis(Vector3.Up, 0.4f) * new Basis(Vector3.Right, Mathf.Pi - 0.16f), V(0.24f, 0.036f, 0.98f));
        b.Round(V(0.24f, 0.006f, 0.24f), new Color("f4f0e6"), V(0f, 0.011f, 0f));
        b.Round(V(0.15f, 0.010f, 0.15f), new Color("e2dccb"), V(0f, 0.004f, 0f), default, false);
        PartyProps.Plate(b, V(-1.08f, 0f, -1.02f), 0.24f, new Color("f4f0e6"));
        foreach (var (x, y, z, yaw) in new[]
        {
            (0.12f, 0f, 1.12f, 20f), (0.36f, 0f, 1.10f, 130f), (0.02f, 0f, 0.86f, 75f), (0.46f, 0f, 0.84f, -30f), (-0.20f, 0f, 0.40f, 10f), (-1.10f, 0.014f, -1.03f, 40f), (-1.04f, 0.014f, -0.98f, 160f),
            (-0.98f, 0f, -1.16f, 80f), (-0.44f, 0f, 1.10f, 200f), (1.10f, 0f, 0.20f, 95f),
        }) Dumpling(b, V(x, y, z), yaw);
        foreach (var (x, z) in new[] { (-0.98f, 0.12f), (-1.72f, 0.52f), (0.92f, 1.02f), (1.18f, -0.02f), (-2.02f, 0.62f), (2.10f, -0.62f) }) PartyProps.Mandarin(b, V(x, 0f, z));
        int k = 0;
        foreach (var (x, z, yaw) in new[] { (-0.08f, 0.66f, 30f), (-1.42f, 0.10f, 110f), (0.58f, 0.66f, 250f), (-0.78f, 0.14f, 70f) }) PartyProps.Gingerbread(b, V(x, 0f, z), yaw, k++ % 3);
    }

    static void Dumpling(Batch b, Vector3 at, float yaw)
    {
        b.At(at, yaw);
        var dough = MeshKit.Mat(new Color("ecdcb4"), 0.6f);
        b.Put(b.BallM, dough, ClassroomProps.Xf(V(0f, 0.018f, 0f), V(0.088f, 0.036f, 0.050f)));
        for (int i = -3; i <= 3; i++) b.Put(b.BallM, dough, ClassroomProps.Xf(V(i * 0.0125f, 0.010f, 0.027f - 0.0018f * i * i), V(0.018f, 0.012f, 0.020f)), false);
    }

    /// Zimowy but, a w nim śledź. Nikt nie wie, czyj jest który.
    static void HerringBoot(Batch b)
    {
        b.Origin = new Transform3D(Basis.FromScale(Vector3.One * 1.25f), Vector3.Zero);
        var leather = MeshKit.Mat(new Color("7a4a2c"), 0.7f);
        b.Tube(b.RoundM, V(0f, 0.05f, -0.03f), V(0f, 0.22f, -0.035f), 0.050f, leather);
        b.Put(b.BallM, leather, ClassroomProps.Xf(V(0f, 0.050f, 0.040f), V(0.100f, 0.095f, 0.220f)));
        b.Box(V(0.100f, 0.022f, 0.235f), Palette.Ink, V(0f, 0.011f, 0.030f), default, false);
        b.Put(b.BallM, MeshKit.Mat(new Color("efe6d2"), 1f), ClassroomProps.Xf(V(0f, 0.222f, -0.035f), V(0.122f, 0.040f, 0.122f)));
        var scale = MeshKit.Mat(new Color("8fa5b5"), 0.22f, 0.55f);
        b.Put(b.BallM, scale, ClassroomProps.Xf(V(0.006f, 0.285f, -0.030f), V(0.040f, 0.200f, 0.066f), V(6f, 0f, -8f)));
        b.Put(b.BallM, MeshKit.Mat(new Color("dfe6ea"), 0.3f, 0.3f), ClassroomProps.Xf(V(0.006f, 0.280f, -0.014f), V(0.034f, 0.170f, 0.046f), V(6f, 0f, -8f)), false);
        for (int s = -1; s <= 1; s += 2) b.Put(new PrismMesh { Size = V(0.046f, 0.080f, 0.010f) }, scale, ClassroomProps.Xf(V(0.020f, 0.400f, -0.022f + s * 0.022f), Vector3.One, V(s * 32f + 180f, 90f, 0f)));
    }

    static void Thermos(Batch b)
    {
        Material steel = MeshKit.Mat(new Color("b9c0c4"), 0.35f, 0.5f), green = MeshKit.Mat(new Color("35614c"), 0.55f);
        void Ring(float r, float y0, float y1, Material m) => b.Put(b.RoundM, m, ClassroomProps.Xf(V(0f, (y0 + y1) * 0.5f, 0f), V(2f * r, y1 - y0, 2f * r)));
        Ring(0.040f, 0f, 0.016f, steel); Ring(0.041f, 0.016f, 0.186f, green); Ring(0.036f, 0.186f, 0.212f, steel); Ring(0.024f, 0.212f, 0.240f, MeshKit.Mat(Palette.Ink, 0.6f));
        b.Box(V(0.052f, 0.030f, 0.004f), Palette.Paper, V(0f, 0.118f, 0.0405f), default, false);
        Ring(0.041f, 0.33f, 0.385f, steel);                                                                       // zakrętka odtoczyła się dalej
    }

    /// Pachołek drogowy. W każdej szatni po imprezie jest pachołek.
    static void Cone(Batch b)
    {
        var orange = MeshKit.Mat(new Color("ee6a1f"), 0.6f);
        b.Box(V(0.34f, 0.030f, 0.34f), orange, V(0f, 0.015f, 0f));
        void Part(float y0, float y1, Material m)
        {
            float R(float y) => Mathf.Lerp(0.130f, 0.026f, (y - 0.03f) / 0.45f);
            b.Put(new CylinderMesh { BottomRadius = R(y0), TopRadius = R(y1), Height = y1 - y0, RadialSegments = 28, Rings = 1 }, m, new Transform3D(Basis.Identity, V(0f, (y0 + y1) * 0.5f, 0f)));
        }
        var white = MeshKit.Mat(Paper, 0.5f);
        Part(0.03f, 0.15f, orange); Part(0.15f, 0.23f, white); Part(0.23f, 0.31f, orange); Part(0.31f, 0.37f, white); Part(0.37f, 0.48f, orange);
    }

    // ================= ozdoby =================

    /// Bombki potoczyły się po całej sali, ziemia z doniczki została przy choince.
    static void Baubles(Batch b)
    {
        b.At(Vector3.Zero);
        Color[] c = { new("c8372f"), new("d9a63a"), new("d8dde2") };
        int i = 0;
        foreach (var (x, z) in new[] { (-1.92f, 0.86f), (-2.02f, 0.36f), (-1.40f, 0.72f), (-0.24f, 0.24f), (0.40f, 0.30f), (-0.90f, 1.12f), (1.12f, 0.62f), (-1.50f, -0.92f), (2.02f, 0.10f), (0.70f, 0.92f) })
            b.Put(b.BallM, MeshKit.Mat(c[i++ % 3], 0.18f, 0.55f), ClassroomProps.Xf(V(x, 0.034f, z), Vector3.One * 0.068f), true);
        var soil = MeshKit.Mat(new Color("3a2a1c"), 1f);
        foreach (var (x, z, d) in new[] { (-3.26f, -1.06f, 0.40f), (-3.06f, -1.16f, 0.24f), (-3.42f, -0.88f, 0.22f) }) b.Put(b.BallM, soil, ClassroomProps.Xf(V(x, 0.004f, z), V(d, 0.07f, d * 0.8f)));
    }

    /// Papier toaletowy przez pół sali i zerwane lampki.
    void Tapes(Batch b)
    {
        Tape(b, V(-2.10f, 0.72f, -2.46f), V(-2.06f, RailAt(-2.06f) + 0.05f, -2.34f), V(-2.02f, 0.62f, -2.10f), V(-1.98f, 0.37f, -1.90f), V(-1.94f, 0.36f, -1.80f), V(-1.92f, 0.012f, -1.32f), V(-1.70f, 0.012f, -0.98f), V(-2.02f, 0.012f, -0.72f));
        Tape(b, V(2.78f, 1.10f, 0.34f), V(2.76f, 1.80f, 0.50f), V(2.70f, 0.80f, 0.72f), V(2.62f, 0.012f, 0.88f), V(2.30f, 0.012f, 0.62f), V(2.02f, 0.012f, 0.30f));
        b.At(V(1.96f, 0.055f, 0.28f), 30f);
        b.Round(V(0.11f, 0.095f, 0.11f), Paper, Vector3.Zero, V(0f, 0f, 90f));
        b.Round(V(0.042f, 0.097f, 0.042f), new Color("a98a63"), Vector3.Zero, V(0f, 0f, 90f), false);
        // sznur trzyma się już tylko z lewej, prawy koniec leży na podłodze
        PartyProps.Lights(b, V(-HalfW + 0.05f, 2.62f, BackZ + 0.05f), V(-0.10f, 2.50f, BackZ + 0.05f), 0.13f, 18, _bulbs);
        PartyProps.Lights(b, V(-0.10f, 2.50f, BackZ + 0.05f), V(0.46f, 0.05f, BackZ + 0.14f), 0.05f, 12, _bulbs);
        PartyProps.Lights(b, V(0.46f, 0.05f, BackZ + 0.14f), V(0.62f, 0.03f, BackZ + 0.36f), 0f, 4, _bulbs);
    }

    static void Tape(Batch b, params Vector3[] way)
    {
        b.At(Vector3.Zero);
        var m = MeshKit.Mat(Paper, 1f);
        for (int k = 1; k < way.Length; k++)
        {
            Vector3 d = way[k] - way[k - 1], y = d.Normalized(), n = Mathf.Abs(y.Y) > 0.6f ? Vector3.Back : Vector3.Up, x = y.Cross(n).Normalized();
            b.Put(b.BoxM, m, new Transform3D(new Basis(x * 0.095f, y * (d.Length() + 0.004f), x.Cross(y) * 0.003f), (way[k] + way[k - 1]) * 0.5f));
        }
    }
}
