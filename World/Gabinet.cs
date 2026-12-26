using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;
using Tch = OstatniaLawka.TeacherModel.Ch;
using Lip = OstatniaLawka.TeacherModel.Lip;

namespace OstatniaLawka;

/// Co się dzieje w gabinecie. Listen: rozmowa. Excel: Kapuś poprawia okulary i odwraca laptop. Read: Entropia czyta.
/// Reach: wyciąga kartkę spod teczki. Slide: sunie ją po biurku. Reveal: cofa dłoń. Verdict: cisza i pretensja. Lamp: gasi lampkę.
public enum GabinetAct { Listen, Excel, Read, Reach, Slide, Reveal, Verdict, Lamp }

/// Gabinet dr. Entropii ze scenki przed Termodynamiką. Stoi daleko od reszty, tworzy go i zwalnia Finale.PlayKapus.
/// Kamerę i kwestie prowadzi Finale, tu są obraz i ruch. Entropia siedzi od strony -Z, Kapuś od +Z, drzwi na korytarz są w ścianie +X.
public partial class Gabinet : Node3D
{
    /// Numery do Speak.
    public const int Kid = 0, Prof = 1;

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    static readonly Vector3 Origin = new(240f, 0f, 0f);                        // za szatnią (180), przed placem (400)
    const float Left = -2f, Right = 2.1f, Back = -1.9f, Front = 2f, Ceil = 2.6f, Wall = 0.12f, Hall = 4.2f, Rail = 1.05f;
    const float DoorA = -0.45f, DoorB = 0.55f, DoorTop = 2.06f;                 // otwór drzwi wzdłuż z, zawias w DoorB
    const float Top = 0.76f, DeskW = 0.8f, DeskD = 0.36f;                       // blat: wysokość i połówki wymiarów
    static readonly Vector3 KidAt = V(0f, 0f, 0.70f), ProfAt = V(0f, 0f, -0.72f);
    static readonly Vector3 LaptopAt = V(0.38f, Top, 0.14f), LampAt = V(-0.60f, Top, -0.18f), LampHead = V(-0.36f, 1.17f, -0.10f);

    // kartka: pod teczką, wysunięta spod niej, przed Kapusiem
    const float SlipX = -0.02f, SlipHidden = -0.24f, SlipOut = -0.10f, SlipEnd = 0.10f, SlipY = Top + 0.0026f;
    /// Kiedy kartka staje, licząc od Slide, i kiedy gaśnie lampka, licząc od Lamp.
    public const float SlideTime = 1.4f, ClickAt = 0.6f;

    const float LampE = 1.45f, BounceE = 0.51f, ScreenE = 0.19f;

    StudentModel _kid = null!;
    TeacherModel _prof = null!;
    Node3D _laptop = null!, _slip = null!, _door = null!;
    SpotLight3D _lamp = null!;
    OmniLight3D _bounce = null!;
    StandardMaterial3D _bulb = null!;
    bool _built;
    GabinetAct _act;
    float _t, _time, _kidTalk, _kidSaid, _profTalk, _lit = 1f;
    Vector3 _handR, _handL;

    // ================= publiczne API =================

    public static Vector3 World(Vector3 local) => Origin + local;
    /// Głowy i podłoga pod Entropią w układzie świata, do dźwięku. Stałe, więc działają też bez obrazu.
    public static Vector3 KidHead => World(V(0f, 1.16f, 0.60f));
    public static Vector3 ProfHead => World(V(0f, 1.32f, -0.74f));
    public static Vector3 ProfFeet => World(ProfAt);

    /// Własne, ciemne otoczenie kadru; null, gdy gra chodzi bez obrazu.
    public Godot.Environment? Env { get; private set; }

    /// Nowy etap. Przewinięty poprzedni od razu ma swój stan końcowy.
    public void Act(GabinetAct act) { _act = act; _t = 0f; }

    /// Mówi who przez tyle sekund.
    public void Speak(int who, float seconds)
    {
        if (who == Prof) { _profTalk = seconds; return; }
        _kidTalk = seconds;
        _kidSaid = 0f;
    }

    // ================= budowa =================

    /// Raz, po dodaniu do drzewa.
    public void Build()
    {
        Position = Origin;
        if (DisplayServer.GetName() == "headless") return;
        _built = true;
        _bulb = MeshKit.NewMat(new Color("ffe2a8"), 0.5f, 0f, 3f);
        var b = new ClassroomProps.Batch();
        Shell(b);
        Shelf(b);
        Decor(b);
        Desk(b);
        b.Flush(this);
        Signs();
        BuildDoor();
        BuildLaptop();
        BuildSlip();
        BuildPeople();
        BuildLight();
        _handR = V(-0.20f, Top + 0.03f, -0.27f);
        _handL = V(0.24f, Top + 0.02f, -0.27f);
        for (int i = 0; i < 40; i++) { PoseKid(); _kid.Animate(0.05f); }
        PoseProf(0f);
        _prof.Settle();
        _prof.Apply(0.01f);
        Things(0f);
    }

    static void Shell(ClassroomProps.Batch b)
    {
        Color upper = new("b9ab8c"), lower = new("4f5f55"), stripe = new("37453d"), frame = new("6b4427");
        void Pane(float x0, float x1, float z0, float z1, float from = 0f)
        {
            if (from < Rail) b.Slab(x0, x1, from, Rail, z0, z1, lower);
            b.Slab(x0, x1, Mathf.Max(Rail, from), Ceil, z0, z1, upper);
        }
        b.At(Vector3.Zero);
        b.Slab(Left - Wall, Hall + Wall, -0.1f, 0f, Back - Wall, Front + Wall, new Color("6a4429"));
        b.Slab(Left - Wall, Hall + Wall, Ceil, Ceil + Wall, Back - Wall, Front + Wall, new Color("a89f8c"));
        Pane(Left - Wall, Hall + Wall, Back - Wall, Back);
        Pane(Left - Wall, Hall + Wall, Front, Front + Wall);
        Pane(Left - Wall, Left, Back, Front);
        Pane(Hall, Hall + Wall, Back, Front);
        Pane(Right, Right + Wall, Back, DoorA);
        Pane(Right, Right + Wall, DoorB, Front);
        Pane(Right, Right + Wall, DoorA, DoorB, DoorTop);
        b.Slab(Left, Right, Rail, Rail + 0.03f, Back, Back + 0.012f, stripe, false);
        b.Slab(Left, Right, Rail, Rail + 0.03f, Front - 0.012f, Front, stripe, false);
        b.Slab(Left, Left + 0.012f, Rail, Rail + 0.03f, Back, Front, stripe, false);
        foreach (float z in new[] { DoorA - 0.03f, DoorB + 0.03f }) b.Slab(Right - 0.02f, Right + Wall + 0.02f, 0f, DoorTop + 0.06f, z - 0.03f, z + 0.03f, frame);
        b.Slab(Right - 0.02f, Right + Wall + 0.02f, DoorTop, DoorTop + 0.06f, DoorA, DoorB, frame);
        // klepki, żeby podłoga nie była gładką plamą
        for (int i = 0; i < 20; i++) b.Slab(Left + 0.205f * i, Left + 0.205f * i + 0.006f, 0f, 0.002f, Back, Front, new Color("4a2e1b"), false);
        b.Slab(-1.35f, 1.2f, 0f, 0.012f, -1.25f, 1.35f, new Color("6e2f2b"), false);
        b.Slab(-1.25f, 1.1f, 0f, 0.014f, -1.15f, 1.25f, new Color("8a4438"), false);
    }

    static readonly Color[] Binder = { new("35536b"), new("7a2f2b"), new("4d6b4a"), new("2f3238"), new("b07a35"), new("5b4a6a") };

    /// Regał z segregatorami za plecami Entropii. Entropia rośnie, więc nie wszystkie stoją prosto.
    static void Shelf(ClassroomProps.Batch b)
    {
        const float x0 = -1.85f, x1 = 0.30f, z0 = Back, z1 = Back + 0.29f;
        var r = new Random(7);
        b.At(Vector3.Zero);
        b.Slab(x0, x1, 0f, 2.12f, z0, z0 + 0.015f, new Color("4a2f1c"));
        foreach (float x in new[] { x0, -0.78f, x1 }) b.Slab(x - 0.015f, x + 0.015f, 0f, 2.12f, z0, z1, Palette.WoodDark);
        for (int row = 0; row < 6; row++) b.Slab(x0, x1, 0.06f + 0.41f * row, 0.085f + 0.41f * row, z0, z1, Palette.WoodDark);
        for (int row = 0; row < 5; row++)
        {
            float y = 0.085f + 0.41f * row;
            for (float x = x0 + 0.07f; x < x1 - 0.06f; x += 0.078f)
            {
                if (Mathf.Abs(x + 0.78f) < 0.06f || r.NextDouble() < 0.12) continue;
                float h = 0.29f + 0.03f * (float)r.NextDouble(), tilt = r.NextDouble() < 0.14 ? 7f : 0f;
                var c = Binder[r.Next(Binder.Length)];
                b.Box(V(0.066f, h, 0.23f), c, V(x, y + h * 0.5f, z0 + 0.14f), V(0f, 0f, tilt));
                b.Box(V(0.040f, 0.10f, 0.003f), Palette.Paper, V(x, y + h * 0.62f, z0 + 0.257f), V(0f, 0f, tilt), false);
            }
        }
        for (int i = 0; i < 6; i++) ClassroomProps.Book(b, V(-1.3f + 0.012f * (i % 3), 2.135f + 0.032f * i, z0 + 0.15f), 78f + 9f * (i % 4), Binder[i], 0.032f);
    }

    static void Decor(ClassroomProps.Batch b)
    {
        // okno z żaluzją: na dworze już niebiesko
        var dusk = MeshKit.Mat(new Color("4a6796"), 0.6f, 0f, 0.55f);
        b.At(Vector3.Zero);
        b.Box(V(0.01f, 1.10f, 1.40f), dusk, V(Left + 0.01f, 1.67f, 0f), default, false);
        foreach (float z in new[] { -0.72f, 0f, 0.72f }) b.Slab(Left, Left + 0.05f, 1.10f, 2.24f, z - 0.025f, z + 0.025f, new Color("8d816a"));
        foreach (float y in new[] { 1.10f, 2.24f }) b.Slab(Left, Left + 0.07f, y - 0.03f, y + 0.03f, -0.78f, 0.78f, new Color("8d816a"));
        for (int i = 0; i < 15; i++) b.Box(V(0.045f, 0.004f, 1.40f), new Color("c9bfa6"), V(Left + 0.085f, 1.42f + 0.055f * i, 0f), V(0f, 0f, 38f), false);
        ClassroomProps.Fern(b, V(-1.72f, 0.62f, 0.95f));
        b.At(Vector3.Zero);
        b.Slab(-1.95f, -1.45f, 0f, 0.62f, 0.70f, 1.20f, new Color("59635d"));       // metalowa szafka pod paprocią
        for (int i = 0; i < 2; i++) b.Slab(-1.46f, -1.44f, 0.08f + 0.28f * i, 0.32f + 0.28f * i, 0.74f, 1.16f, new Color("6b766f"));
        // płaszcz na haku i wzór w ramie, tło dla Kapusia
        b.Tube(V(0.42f, 1.72f, Front), V(0.42f, 1.74f, Front - 0.10f), 0.012f, Palette.MetalLight);
        b.Put(b.BallM, MeshKit.Mat(new Color("4a3a2c"), 0.95f), ClassroomProps.Xf(V(0.42f, 1.52f, Front - 0.11f), V(0.42f, 0.44f, 0.18f)));
        b.Put(b.BallM, MeshKit.Mat(new Color("443527"), 0.95f), ClassroomProps.Xf(V(0.42f, 1.10f, Front - 0.12f), V(0.46f, 1.15f, 0.20f)));
        b.Slab(-1.36f, -0.64f, 1.26f, 1.94f, Front - 0.025f, Front - 0.004f, new Color("3a2819"));
        b.Slab(-1.32f, -0.68f, 1.30f, 1.90f, Front - 0.030f, Front - 0.020f, new Color("d9cfb6"), false);
        // tabliczka przy drzwiach, od korytarza
        b.Slab(Right + Wall, Right + Wall + 0.012f, 1.33f, 1.57f, -1.02f, -0.56f, new Color("e8e0cb"));
    }

    static void Desk(ClassroomProps.Batch b)
    {
        b.At(Vector3.Zero);
        b.Slab(-DeskW, DeskW, Top - 0.04f, Top, -DeskD, DeskD, new Color("7a4a2a"));
        foreach (float x in new[] { -DeskW + 0.06f, DeskW - 0.06f }) b.Slab(x - 0.02f, x + 0.02f, 0f, Top - 0.04f, -DeskD + 0.04f, DeskD - 0.04f, Palette.WoodDark);
        b.Slab(-DeskW + 0.08f, DeskW - 0.08f, 0.22f, Top - 0.04f, -0.01f, 0.01f, Palette.WoodDark);
        b.Slab(-0.34f, 0.17f, Top, Top + 0.0015f, -0.345f, 0.20f, new Color("2f4a3c"), false);       // zielona podkładka, po niej sunie kartka

        // teczka, pod którą czeka kartka
        Folder(b, V(SlipX, Top + 0.0045f, -0.245f), 2f, new Color("c39a4a"));
        // sterta teczek po lewej ręce Entropii
        Color[] pile = { new("7a2f2b"), new("c39a4a"), new("35536b"), new("4d6b4a"), new("c39a4a") };
        for (int i = 0; i < pile.Length; i++) Folder(b, V(0.61f + 0.008f * (i % 2), Top + 0.018f * i, -0.21f), (i * 37 % 17) - 8f, pile[i]);
        for (int i = 0; i < 4; i++)
        {
            b.At(V(-0.56f + 0.01f * i, Top + 0.001f + 0.002f * i, 0.16f), 14f - 9f * i);
            b.Box(V(0.21f, 0.0015f, 0.297f), Palette.Paper.Darkened(0.03f * i), Vector3.Zero, default, false);
        }
        ClassroomProps.Mug(b, V(-0.46f, Top + 0.009f, 0.10f), new Color("a5443a"), 140f);
        ClassroomProps.Pen(b, V(-0.23f, Top + 0.0015f, -0.02f), 24f, Palette.Red);

        // lampka: ciężka podstawa, dwa ramiona, klosz pochylony nad środek biurka
        Color brass = new("b8923a");
        b.At(Vector3.Zero);
        b.Round(V(0.17f, 0.024f, 0.17f), new Color("26332c"), LampAt + V(0f, 0.012f, 0f));
        b.Round(V(0.022f, 0.012f, 0.022f), Palette.Red, LampAt + V(0.045f, 0.029f, 0.035f), default, false);
        Vector3 knee = LampAt + V(-0.07f, 0.27f, -0.04f), neck = LampHead + V(-0.02f, 0.075f, 0f);
        b.Tube(LampAt + V(0f, 0.02f, 0f), knee, 0.009f, brass);
        b.Tube(knee, neck, 0.009f, brass);
        b.Ball(0.030f, brass, knee);

        // krzesła: zwykłe dla petenta, fotel dla Entropii
        ClassroomProps.Chair(b, KidAt, 0f);
        b.At(ProfAt);
        b.Box(V(0.52f, 0.07f, 0.48f), new Color("3a2a26"), V(0f, 0.415f, -0.02f));
        b.Box(V(0.50f, 0.52f, 0.07f), new Color("3a2a26"), V(0f, 0.76f, -0.31f), V(-8f, 0f, 0f));
        b.Tube(V(0f, 0.05f, 0f), V(0f, 0.39f, 0f), 0.03f, Palette.Metal);
        b.Round(V(0.52f, 0.05f, 0.52f), Palette.Metal, V(0f, 0.03f, 0f));
        b.At(Vector3.Zero);
    }

    static void Folder(ClassroomProps.Batch b, Vector3 at, float yaw, Color c)
    {
        b.At(at, yaw);
        b.Box(V(0.31f, 0.002f, 0.225f), c.Darkened(0.12f), V(0f, 0.001f, 0f), default, false);
        b.Box(V(0.297f, 0.011f, 0.212f), Palette.Paper, V(0f, 0.0075f, 0f));
        b.Box(V(0.31f, 0.003f, 0.225f), c, V(0f, 0.0145f, 0f));
        b.Box(V(0.10f, 0.0008f, 0.045f), Palette.Paper, V(-0.06f, 0.0164f, 0.04f), default, false);
    }

    void Signs()
    {
        const float x = Right + Wall + 0.014f;
        ClassroomProps.Text(this, "dr inż. Entropia", 0.052f, Palette.Ink, V(x, 1.49f, -0.79f), V(0f, 90f, 0f));
        ClassroomProps.Text(this, "Konsultacje poufne", 0.036f, new Color("a8302a"), V(x, 1.405f, -0.79f), V(0f, 90f, 0f));
        ClassroomProps.Text(this, "ΔS ≥ 0", 0.17f, new Color("5a2a22"), V(-1f, 1.62f, Front - 0.032f), V(0f, 180f, 0f)).Shaded = true;
    }

    void BuildDoor()
    {
        _door = MeshKit.Pivot(this, V(Right + 0.06f, 0f, DoorB), "Drzwi");
        MeshKit.Box(_door, V(0.040f, DoorTop - 0.02f, 0.98f), new Color("7d5030"), V(0f, DoorTop * 0.5f, -0.49f));
        foreach (float y in new[] { 0.58f, 1.48f }) MeshKit.Box(_door, V(0.048f, 0.62f, 0.70f), new Color("6d4428"), V(0f, y, -0.49f));
        foreach (float s in new[] { -1f, 1f }) MeshKit.Capsule(_door, 0.010f, 0.12f, new Color("b8923a"), V(s * 0.045f, 1.03f, -0.87f), V(90f, 0f, 0f));
    }

    // ================= laptop z arkuszem =================

    static StandardMaterial3D Flat(Color c) => new() { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

    /// Obrót 0: ekran do Kapusia. Po obrocie o 180 stopni: do Entropii.
    void BuildLaptop()
    {
        Color shell = new("3b3f46"), key = new("1d1f23");
        _laptop = MeshKit.Pivot(this, LaptopAt, "Laptop");
        MeshKit.Box(_laptop, V(0.335f, 0.014f, 0.23f), shell, V(0f, 0.008f, 0f));
        for (int row = 0; row < 4; row++)
            for (int i = 0; i < 11; i++) MeshKit.Box(_laptop, V(0.022f, 0.003f, 0.020f), key, V((i - 5) * 0.0265f, 0.016f, -0.072f + 0.025f * row));
        MeshKit.Box(_laptop, V(0.090f, 0.001f, 0.052f), shell.Lightened(0.12f), V(0f, 0.0155f, 0.072f));

        var lid = MeshKit.Pivot(_laptop, V(0f, 0.014f, -0.112f), "Klapa");
        lid.RotationDegrees = V(-18f, 0f, 0f);
        MeshKit.Box(lid, V(0.335f, 0.222f, 0.008f), shell, V(0f, 0.111f, -0.005f));
        MeshKit.Ball(lid, V(0.036f, 0.036f, 0.004f), new Color("d9cfb6"), V(0f, 0.115f, -0.0095f));
        Sheet(MeshKit.Pivot(lid, V(0f, 0.113f, 0f), "Arkusz"));
        _laptop.AddChild(new OmniLight3D
        {
            Name = "Poswiata", Position = V(0f, 0.16f, 0.12f), OmniRange = 1.15f, OmniAttenuation = 1.1f, LightEnergy = ScreenE, LightColor = new Color("d5f2e0"),
            LightSpecular = 0.3f, LightVolumetricFogEnergy = 0f, ShadowEnabled = false,
        });
    }

    static readonly string[][] Rows =
    {
        new[] { "Nowak", "2", "zapach", "100%" },
        new[] { "Kowalska", "3", "kaszel", "100%" },
        new[] { "Zieliński", "3", "mgła", "100%" },
        new[] { "Wiśniewska", "4", "mango", "100%" },
        new[] { "Mazur", "4", "okno", "50%" },
        new[] { "??? (przy oknie)", "ost.", "uśmiech", "50%" },
    };
    static readonly float[] ColX = { -0.149f, -0.036f, 0.010f, 0.088f };

    /// Arkusz: cztery wiersze pewne, dwa podejrzane, dokładnie jak w zeznaniu. Ekran ma 0.31 x 0.195 m.
    static void Sheet(Node3D p)
    {
        const float w = 0.31f, rowH = 0.0190f, first = 0.0430f;
        Color excel = new("1f7246"), ink = new("20262a"), line = new("c3cbc5");
        void Cell(float x, float y, float cw, float ch, Color c, float z) => MeshKit.Add(p, new BoxMesh { Size = V(cw, ch, 0.0004f) }, Flat(c), V(x, y, z)).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        void Write(string s, float x, float y, float size, Color c, bool bold = false)
        {
            var l = ClassroomProps.Text(p, s, size, c, V(x, y, 0.0022f), Vector3.Zero);
            l.HorizontalAlignment = HorizontalAlignment.Left;
            l.Font = bold ? UiKit.PlainBold : UiKit.Plain;
        }

        Cell(0f, 0f, w, 0.195f, new Color("f3f6f2"), 0.0004f);
        Cell(0f, 0.0890f, w, 0.0170f, excel, 0.0008f);
        Write("donos_v7_OSTATECZNY.xlsx", ColX[0], 0.0890f, 0.0105f, Colors.White, true);
        Cell(0f, 0.0725f, w, 0.0160f, new Color("e1e7e1"), 0.0008f);
        Write("fx   =LICZ.JEŻELI(rok; \"pali\")", ColX[0], 0.0725f, 0.0090f, ink);
        Cell(0f, 0.0545f, w, 0.0190f, new Color("bcd6c5"), 0.0008f);
        string[] head = { "Nazwisko", "Rząd", "Dowód", "Pewność" };
        for (int i = 0; i < 4; i++) Write(head[i], ColX[i], 0.0545f, 0.0110f, ink, true);
        for (int r = 0; r < Rows.Length; r++)
        {
            float y = first - 0.0075f - rowH * r;
            bool sure = r < 4;
            Cell(0f, y, w, rowH, sure ? new Color("f7faf6") : new Color("fff0c2"), 0.0008f);
            Cell(0.1185f, y, 0.073f, rowH, sure ? new Color("a9d8b3") : new Color("f3c65a"), 0.0010f);
            Cell(0f, y - rowH * 0.5f, w, 0.0006f, line, 0.0013f);
            for (int i = 0; i < 4; i++) Write(Rows[r][i], ColX[i], y, 0.0115f, ink, i == 3);
        }
        foreach (float x in new[] { -0.042f, 0.004f, 0.082f }) Cell(x, -0.0025f, 0.0006f, 0.133f, line, 0.0013f);
        Cell(0f, -0.0890f, w, 0.0170f, excel, 0.0008f);
        Write("Pewni: 4     Podejrzani: 2", ColX[0], -0.0890f, 0.0105f, Colors.White, true);
    }

    // ================= kartka z oceną =================

    /// Czyta się ją z miejsca Kapusia: góra napisu w stronę -Z.
    void BuildSlip()
    {
        _slip = MeshKit.Pivot(this, V(SlipX, SlipY, SlipHidden), "Kartka");
        MeshKit.Box(_slip, V(0.21f, 0.0012f, 0.148f), new Color("fbf7ea"), Vector3.Zero);
        void Write(string s, float size, Color c, float x, float z, Font f)
        {
            var l = ClassroomProps.Text(_slip, s, size, c, V(x, 0.0016f, z), V(-90f, 0f, 0f));
            l.Font = f;
            l.FontSize = 144;
            l.PixelSize = size / l.FontSize;
            l.Shaded = true;
        }
        Color ink = new("2b3350"), red = new("c4231a");
        Write("TERMODYNAMIKA", 0.0125f, ink, 0f, -0.060f, UiKit.PlainBold);
        Write("3,0", 0.077f, red, 0f, -0.002f, UiKit.HandBold);
        foreach (float z in new[] { -0.050f, 0.050f }) MeshKit.Box(_slip, V(0.186f, 0.0004f, 0.0010f), ink, V(0f, 0.0008f, z)).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Write("dr inż. Entropia", 0.0135f, ink, 0.045f, 0.061f, UiKit.Hand);
    }

    // ================= ludzie i światło =================

    void BuildPeople()
    {
        // ten sam Kapuś co w sali (Students.Build) i w knajpie
        var c = Palette.Clothes;
        _kid = new StudentModel { Name = "Kapus", Position = KidAt };
        AddChild(_kid);
        _kid.Build(new StudentLook
        {
            Style = StudentHair.Slick, Cut = StudentTop.Vest, Skin = Palette.Skin[0], Hair = Palette.Hair[4], Top = new Color("2c3a5a"), Accent = Palette.Paper,
            Trousers = c[6], Bag = Palette.WoodDark, Wide = 0.93f, Tall = 1.02f, Glasses = true, Brow = 0.8f,
        });
        _kid.ResetPose(19);
        _prof = new TeacherModel { Name = "Entropia", Position = ProfAt, Rotation = V(0f, Mathf.Pi, 0f) };
        AddChild(_prof);
        _prof.Construct(G.Level.Look);
        _prof.BuildSeat();
        _prof.Sit(true);
    }

    void BuildLight()
    {
        // klosz osobno, bo nie może zasłaniać własnego światła
        var aim = (V(0f, Top, 0.03f) - LampHead).Normalized();
        var shade = MeshKit.Pivot(this, LampHead, "Klosz");
        shade.Quaternion = new Quaternion(Vector3.Down, aim);
        var enamel = MeshKit.NewMat(new Color("2f6b4c"), 0.35f);
        enamel.CullMode = BaseMaterial3D.CullModeEnum.Disabled;                              // widać go też od spodu
        MeshKit.Add(shade, new CylinderMesh { TopRadius = 0.032f, BottomRadius = 0.098f, Height = 0.115f, RadialSegments = 32, Rings = 1, CapBottom = false }, enamel, V(0f, 0.045f, 0f))
            .CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        MeshKit.Add(shade, new SphereMesh { Radius = 0.032f, Height = 0.064f, RadialSegments = 20, Rings = 10 }, _bulb, V(0f, 0.004f, 0f)).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _lamp = new SpotLight3D
        {
            Name = "Lampka", SpotRange = 3.4f, SpotAttenuation = 0.9f, SpotAngle = 66f, SpotAngleAttenuation = 0.9f, LightColor = new Color("ffc27a"), LightEnergy = LampE,
            LightSpecular = 0.4f, LightVolumetricFogEnergy = 1.2f, ShadowEnabled = true, ShadowBlur = 1.5f,
            Transform = new Transform3D(Basis.LookingAt(aim, Vector3.Forward), LampHead + aim * 0.02f),
        };
        AddChild(_lamp);
        _bounce = Omni("Odbicie", V(0.10f, 1.02f, -0.04f), 2.1f, BounceE, "ffb878");     // ciepło od blatu na obu twarzach
        Omni("Kontra", V(1.25f, 1.95f, 0.05f), 2.9f, 0.30f, "ffe0ba");                     // lekko od strony kamery
        Omni("Zmierzch", V(-1.55f, 1.75f, 0f), 2.6f, 0.75f, "7f9ee0");
        Omni("Korytarz", V(3.35f, 2.15f, -0.95f), 2.4f, 0.55f, "a9c0d8");

        Env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("07080c"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("8a8fa8"), AmbientLightEnergy = 0.27f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 2.2f, TonemapExposure = 1.08f,
            SsaoEnabled = true, SsaoRadius = 0.5f, SsaoIntensity = 1.8f,
            GlowEnabled = true, GlowIntensity = 0.45f, GlowBloom = 0.02f, GlowHdrThreshold = 1.1f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            VolumetricFogEnabled = true, VolumetricFogDensity = 0.018f, VolumetricFogAlbedo = new Color("fff0dc"), VolumetricFogLength = 8f,
        };
    }

    OmniLight3D Omni(string name, Vector3 at, float range, float energy, string color)
    {
        var l = new OmniLight3D
        {
            Name = name, Position = at, OmniRange = range, OmniAttenuation = 0.9f, LightEnergy = energy, LightColor = new Color(color),
            LightSpecular = 0.15f, LightVolumetricFogEnergy = 0f, ShadowEnabled = false,
        };
        AddChild(l);
        return l;
    }

    // ================= pętla =================

    public void Tick(float dt)
    {
        if (!_built || dt <= 0f) return;
        _t += dt;
        _time += dt;
        _kidSaid += dt;
        _kidTalk = Mathf.Max(0f, _kidTalk - dt);
        _profTalk = Mathf.Max(0f, _profTalk - dt);
        Things(dt);
        PoseKid();
        _kid.Animate(dt);
        PoseProf(dt);
        _prof.Apply(dt);
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// Postęp ruchu, który trwa w etapie act od a do b sekund: przed nim 0, po nim 1.
    float During(GabinetAct act, float a, float b) => _act < act ? 0f : _act > act ? 1f : Smooth(a, b, _t);

    float Turned => During(GabinetAct.Excel, 0.80f, 1.90f);
    float SlipZ => Mathf.Lerp(Mathf.Lerp(SlipHidden, SlipOut, During(GabinetAct.Reach, 0.45f, 0.95f)), SlipEnd, During(GabinetAct.Slide, 0f, SlideTime));

    void Things(float dt)
    {
        _door.RotationDegrees = V(0f, 58f + 12f * Smooth(0f, 3f, _time), 0f);           // drzwi same się uchylają
        _laptop.RotationDegrees = V(0f, -180f * Turned, 0f);
        _slip.Position = V(SlipX, SlipY, SlipZ);
        _slip.RotationDegrees = V(0f, Mathf.Lerp(3f, -3f, During(GabinetAct.Slide, 0f, SlideTime)), 0f);
        bool off = _act == GabinetAct.Lamp && _t >= ClickAt;
        _lit = MeshKit.Damp(_lit, off ? 0f : 1f, 32f, dt);
        _lamp.LightEnergy = LampE * _lit;
        _bounce.LightEnergy = BounceE * _lit;
        _bulb.EmissionEnergyMultiplier = 3f * _lit;
    }

    static Vector3 KidFace => KidHead - Origin;
    static Vector3 ProfFace => ProfHead - Origin;
    Vector3 Slip => V(SlipX, Top, SlipZ);
    static Vector3 ScreenAt => LaptopAt + V(0f, 0.11f, 0.13f);

    // ================= Kapuś =================

    void KidLook(Vector3 at, float share)
    {
        var d = at - KidAt - _kid.HeadCenter;
        float yaw = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), pitch = -Mathf.RadToDeg(Mathf.Atan2(d.Y, Mathf.Sqrt(d.X * d.X + d.Z * d.Z)));
        _kid.Put(Ch.Twist, Mathf.Clamp(yaw * share, -25f, 25f));
        _kid.Put(Ch.LookYaw, Mathf.Clamp(yaw, -70f, 70f));
        _kid.Put(Ch.LookPitch, Mathf.Clamp(pitch, -25f, 42f));
    }

    void PoseKid()
    {
        var m = _kid;
        float c = _time;
        bool talks = _kidTalk > 0f;
        m.Neutral();
        m.Pen = m.Props = false;
        m.Omega = 9f;
        m.HandL(V(-0.10f, 0.790f, -0.36f), V(-4f, -38f, 0f), 0.35f);                       // dłonie grzecznie złożone
        m.HandR(V(0.10f, 0.790f, -0.36f), V(-4f, 38f, 0f), 0.35f);
        m.Put(Ch.Lean, 13f + Mathf.Sin(c * 0.8f));
        KidLook(ProfFace, 0.2f);
        float syl = talks ? 0.10f + 0.45f * Mathf.Abs(Mathf.Sin(c * 11f)) * (0.6f + 0.4f * Mathf.Sin(c * 3.1f)) : 0f;
        m.Face(0.35f, syl, 0.25f, 0.2f, 0.9f);

        switch (_act)
        {
            case GabinetAct.Listen:
                if (!talks) break;
                m.Put(Ch.Lean, 19f);
                if (_kidSaid < 1.35f)
                    m.HandL(V(-0.23f, 1.03f, -0.27f), V(80f, -6f, 0f), 0f);                  // czterech: cała dłoń w górze
                else
                {
                    m.HandL(V(-0.23f, 0.96f, -0.33f), V(12f, -10f, 0f), 0.05f);              // podejrzewam: dłoń się waha
                    m.Put(Ch.LRoll, 26f * Mathf.Sin(_kidSaid * 9f));
                    m.Put(Ch.LookRoll, 7f);
                    m.Face(0.15f, syl, 0.7f, 0.1f, 0.7f);
                }
                break;

            case GabinetAct.Excel:
                m.Omega = 12f;
                m.Face(0.75f, syl, 0.5f, 0f, 0.85f);
                if (_t < 0.75f)
                {
                    float push = Mathf.Sin(Mathf.Clamp((_t - 0.30f) / 0.4f, 0f, 1f) * Mathf.Pi);
                    m.HandL(m.HeadPoint(V(-0.040f, -0.088f + 0.012f * push, -0.110f)), V(66f, -16f, 0f), 1f);
                    m.Put(Ch.LIndex, 1f);
                    m.Glint = push;
                }
                if (_t > 0.45f && Turned < 0.62f)
                {
                    // ciągnie laptop za bliższy róg
                    var corner = LaptopAt + new Basis(Vector3.Up, -Mathf.Pi * Turned) * V(0.15f, 0.035f, 0.115f) - KidAt;
                    m.HandR(corner, V(-8f, 14f, 0f), 0.35f);
                    m.Put(Ch.Lean, 21f);
                    KidLook(LaptopAt, 0.35f);
                }
                break;

            case GabinetAct.Read or GabinetAct.Reach:
                m.Put(Ch.Lean, 5f);                                                          // duma: prosto i z uśmiechem
                m.Face(0.85f, 0f, 0.5f, 0f, 0.8f);
                m.Glint = 0.5f + 0.5f * Mathf.Sin(c * 5f);
                break;

            case GabinetAct.Slide or GabinetAct.Reveal:
                m.Put(Ch.Lean, 12f);
                KidLook(Slip, 0.1f);
                m.Face(_act == GabinetAct.Slide ? 0.7f : 0.3f, 0f, 0.6f, 0f, 1.05f);
                break;

            case GabinetAct.Verdict:
                m.Put(Ch.Specs, 0.75f * Smooth(0.35f, 0.6f, _t));                            // okulary zjeżdżają razem z miną
                if (_t < 0.95f)
                {
                    m.Put(Ch.Lean, 16f);
                    KidLook(Slip, 0.1f);
                    m.Face(Mathf.Lerp(0.3f, -0.55f, Smooth(0.1f, 0.6f, _t)), 0f, 0.2f, 0.4f, 1.1f);
                    break;
                }
                m.Put(Ch.Lean, 7f);
                m.Face(-0.6f, syl, 0.9f, 0.55f, 1.25f);
                if (!talks) break;
                m.Omega = 12f;
                m.Put(Ch.Lean, 15f);
                m.HandL(V(-0.21f, 1.00f + 0.025f * Mathf.Sin(c * 8f), -0.32f), V(68f + 9f * Mathf.Sin(c * 8f), -8f, 0f), 1f);
                m.Put(Ch.LIndex, 1f);
                break;

            case GabinetAct.Lamp:
                m.Put(Ch.Lean, 4f);
                m.Put(Ch.Specs, 0.75f);
                m.HandL(V(-0.21f, 0.93f, -0.32f), V(55f, -8f, 0f), 1f);                      // palec jeszcze wisi w powietrzu
                m.Put(Ch.LIndex, 0.8f);
                m.Face(-0.7f, 0.12f, 1f, 0.5f, 1.3f);
                break;
        }
    }

    // ================= Entropia =================

    /// Tu nie jest roztargniony: mało ruchu, opuszczone powieki, wzrok na Kapusiu.
    void PoseProf(float dt)
    {
        var m = _prof;
        float c = _time;
        m.Neutral();
        m.ChalkInHand = false;
        m.Layer(Tch.ThighR, 80f); m.Layer(Tch.KneeR, 80f);
        m.Layer(Tch.ThighL, 80f); m.Layer(Tch.KneeL, 80f);
        m.Goal(Tch.HipY, 0.10f);

        Vector3 look = KidFace, right = V(-0.20f, Top + 0.032f, -0.27f), left = V(0.24f, Top + 0.020f, -0.27f);
        float lean = 8f, lid = 36f, tilt = 8f, asym = 0f, browY = 0f, curl = 0.35f, rate = 11f;
        Lip lip = Lip.Flat;
        switch (_act)
        {
            case GabinetAct.Listen:
                if (_profTalk > 0f) { asym = 0.8f; lean = 13f; }
                break;
            case GabinetAct.Excel:
                if (_t > 1.4f) look = ScreenAt;
                break;
            case GabinetAct.Read:
                look = ScreenAt;
                lean = 15f; lid = 44f; browY = 0.010f;
                m.Layer(Tch.HeadPitch, -2.5f * Mathf.Sin(c * 3.2f));                         // wzrok schodzi po wierszach
                break;
            case GabinetAct.Reach:
                if (_t < 0.25f) look = ScreenAt;
                lean = 14f; curl = 0.08f;
                right = V(SlipX, Top + 0.028f, Mathf.Max(-0.13f, SlipZ + 0.025f));
                break;
            case GabinetAct.Slide:
                // dłoń zakrywa ocenę przez całą drogę
                lean = Mathf.Lerp(14f, 27f, During(GabinetAct.Slide, 0f, SlideTime));
                right = V(SlipX, Top + 0.016f, SlipZ + 0.025f);
                curl = 0.05f; rate = 40f;
                break;
            case GabinetAct.Reveal:
                lean = Mathf.Lerp(27f, 6f, Smooth(0.15f, 0.8f, _t));
                if (_t < 0.22f) right = V(SlipX, Top + 0.070f, SlipEnd - 0.02f);
                break;
            case GabinetAct.Verdict:
                lean = 2f; lid = 30f; curl = 0.5f;
                lip = _t > 1.9f && _kidTalk <= 0f ? Lip.Smirk : Lip.Flat;
                break;
            case GabinetAct.Lamp:
                lean = 13f; curl = 0.2f; lip = Lip.Smirk; rate = 14f;
                right = LampAt + V(0.045f, _t is > ClickAt - 0.08f and < ClickAt + 0.10f ? 0.040f : 0.062f, 0.035f);
                break;
        }
        if (_profTalk > 0f)
        {
            float beat = Mathf.Sin(c * 21f) + 0.7f * Mathf.Sin(c * 13.3f);
            lip = beat > 0.4f ? Lip.Open : beat > -0.6f ? Lip.Small : Lip.Flat;
            m.Layer(Tch.HeadPitch, 1.3f * Mathf.Sin(c * 9f));
        }

        m.Mouth = lip;
        m.Goal(Tch.Lean, lean);
        m.Goal(Tch.LidU, lid);
        m.Goal(Tch.BrowTilt, tilt);
        m.Goal(Tch.BrowAsym, asym);
        m.Goal(Tch.BrowY, browY);
        m.Layer(Tch.Lean, 0.5f * Mathf.Sin(c * 1.5f));
        m.Goal(Tch.IkR, 1f); m.Goal(Tch.IkL, 1f);
        m.Goal(Tch.CurlR, curl); m.Goal(Tch.CurlL, 0.3f);
        m.PoleR = V(1f, -0.25f, 0.5f); m.PoleL = V(-1f, -0.25f, 0.5f);
        _handR = MeshKit.Damp(_handR, right, rate, dt);
        _handL = MeshKit.Damp(_handL, left, 11f, dt);
        m.HandR = Origin + _handR;
        m.HandL = Origin + _handL;

        Vector3 d = look - (m.HeadPos - Origin);
        float yaw = Mathf.Clamp(Mathf.Wrap(Mathf.Atan2(-d.X, -d.Z) - Mathf.Pi, -Mathf.Pi, Mathf.Pi), -1.2f, 1.2f);
        m.Goal(Tch.HeadYaw, Mathf.RadToDeg(yaw));
        m.Goal(Tch.HeadPitch, Mathf.RadToDeg(Mathf.Clamp(Mathf.Atan2(d.Y, Mathf.Max(0.25f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z))), -0.8f, 0.4f)));
        m.LookAtPoint = Origin + look;
    }
}
