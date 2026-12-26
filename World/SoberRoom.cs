using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Lie: gracz leży, wszystko widać jego oczami. Reach: ręka maca po szafce, aż trafi na saszetki. Sit: siedzi na łóżku i wkłada jedną pod wargę.
public enum SoberAct { Lie, Reach, Sit }

/// Izba wytrzeźwień o świcie: dwa łóżka, krata w oknie, regulamin i szafka, a na niej kubek wody i pudełko saszetek. Na drugim łóżku śpi Gufer z pachołkiem.
public partial class SoberRoom : NightSet
{
    const int Me = 0, Gufer = 1;
    const float HalfW = 2.35f, BackZ = -2.3f, FrontZ = 1.35f, Ceil = 2.75f, BedY = 0.47f, TopY = 0.565f, BedX = -1.55f;
    /// Od tylu sekund trzyma pudełko i ile trwa całe sięganie.
    public const float GrabAt = 2.35f, ReachTime = 3.6f;
    /// Kiedy saszetka znika pod wargą.
    public const float PouchAt = 1.9f;

    static readonly Vector3 EyeAt = V(0.02f, 0.70f, 0.80f), Stand = V(0.80f, 0f, 0.42f), TinAt = Stand + V(0.03f, TopY + 0.013f, -0.03f), CupAt = Stand + V(-0.09f, TopY, -0.13f);

    SoberAct _act;
    HandModel _hand = null!;
    MeshInstance3D _arm = null!;
    Node3D _tin = null!, _tinInHand = null!, _pouch = null!, _cup = null!;

    protected override Vector3 Home => Layout.SoberOrigin;
    static Vector3 World(Vector3 v) => Layout.SoberOrigin + v;

    // kadry: oczy gracza i to, na co patrzy, a potem on sam z boku
    public static Vector3 Pillow => World(EyeAt);
    public static Vector3 CeilingAt => World(V(0.10f, Ceil, -0.75f));
    public static Vector3 WindowAt => World(V(0.10f, 1.62f, BackZ));
    public static Vector3 GuferAt => World(V(BedX, 0.66f, 0.42f));
    public static Vector3 TableAt => World(Stand + V(-0.02f, TopY + 0.02f, -0.02f));
    public static Vector3 SideFrom => World(V(1.72f, 1.12f, -1.02f));
    public static Vector3 SideLook => World(V(0.20f, 0.96f, 0.06f));

    public void Do(SoberAct act)
    {
        if (!On) return;
        _act = act;
        T = 0f;
        if (!Built) return;
        Cast[Me].M.Visible = act == SoberAct.Sit;
        _hand.Root.Visible = _arm.Visible = act == SoberAct.Reach;
        Snap();
    }

    protected override void Pose(float dt)
    {
        Snore(Cast[Gufer]);
        if (_act == SoberAct.Sit) Tired(Cast[Me]);
        if (_act == SoberAct.Reach) Reach();
        else { _tin.Position = TinAt; _tin.Rotation = V(0f, 0.4f, 0f); _tin.Visible = _act == SoberAct.Lie; }
        _tinInHand.Visible = _act == SoberAct.Sit;
        _pouch.Visible = _act == SoberAct.Sit && T is > 0.5f and < PouchAt;
    }

    /// Leży na wznak i obejmuje pachołek.
    void Snore(Actor a)
    {
        var m = a.M;
        float c = Clock * 1.5f, deep = Mathf.Sin(c);
        m.Neutral();
        m.Pen = m.Props = false;
        m.Stand = 1f;
        m.Lay = 1f;
        m.Omega = 6f;
        m.AnkleL = V(-0.13f, 0.02f, 0.05f);
        m.AnkleR = V(0.16f, 0.06f, 0.05f);
        m.Put(Ch.Lean, 0f);
        m.HandL(V(0.04f, 1.16f + 0.008f * deep, -0.25f - 0.012f * deep), V(-10f, -60f, 60f), 0.3f);
        m.HandR(V(-0.02f, 1.02f + 0.008f * deep, -0.27f - 0.012f * deep), V(-10f, 60f, -60f), 0.3f);
        m.Put(Ch.LookYaw, -40f);
        m.Put(Ch.LookPitch, 6f);
        m.Put(Ch.LookRoll, -8f + 2f * deep);
        m.Face(a.Speaks ? 0.5f : 0.25f, a.Speaks ? 0.7f * NightProps.Lips(Clock * 0.6f) : 0.16f + 0.14f * deep, 0f, -0.2f, 0.05f);
    }

    /// Siedzi na brzegu łóżka, wór pod okiem, saszetka wędruje pod wargę.
    void Tired(Actor a)
    {
        var m = a.M;
        float c = Clock, up = Ease((T - 0.7f) / 0.8f) * (1f - Ease((T - PouchAt - 0.35f) / 0.7f));
        m.Neutral();
        m.Pen = m.Props = false;
        m.Omega = 6f;
        m.Put(Ch.Lean, 21f + 1.5f * Mathf.Sin(c * 1.3f) - 6f * up);
        m.Put(Ch.Side, -3f);
        m.Put(Ch.LookPitch, Mathf.Lerp(20f, 5f, up));
        m.Put(Ch.LookRoll, 6f + 2f * Mathf.Sin(c * 0.7f));
        m.Put(Ch.LookYaw, 10f);
        m.HandL(V(-0.13f, 0.62f, -0.36f), V(10f, -30f, 80f), 0.55f);
        m.HandR(V(0.15f, 0.64f, -0.34f).Lerp(m.HeadPoint(V(0.034f, -0.108f, -0.190f)), up), V(-10f, 20f, 0f).Lerp(V(44f, 44f, 0f), up), Mathf.Lerp(0.3f, 0.9f, up));
        // powieki opadają i co jakiś czas podnoszą się z trudem
        float lid = 0.42f + 0.14f * Mathf.Sin(c * 0.9f);
        bool in_ = T > PouchAt && T < PouchAt + 0.9f;
        m.Face(in_ ? 0.05f : -0.35f, a.Speaks ? 0.6f * NightProps.Lips(c * 0.8f) : up > 0.8f && !in_ ? 0.25f : 0f, -0.1f, 0.45f, lid);
    }

    /// Ręka zza prawego ramienia: brzeg szafki, kubek, bok i wreszcie pudełko, które wjeżdża przed oczy.
    void Reach()
    {
        (float t, Vector3 at)[] way =
        {
            (0f, V(0.52f, 0.36f, 0.72f)), (0.55f, Stand + V(0.10f, TopY + 0.085f, 0.13f)), (0.75f, Stand + V(0.10f, TopY + 0.034f, 0.12f)), (1.05f, Stand + V(-0.05f, TopY + 0.125f, -0.04f)),
            (1.25f, Stand + V(-0.06f, TopY + 0.110f, -0.05f)), (1.70f, Stand + V(0.10f, TopY + 0.100f, 0.03f)), (2.05f, TinAt + V(0f, 0.075f, 0.055f)), (GrabAt, TinAt + V(0f, 0.034f, 0.052f)),
            (2.6f, TinAt + V(-0.03f, 0.065f, 0.050f)), (3.3f, V(0.27f, 0.74f, 0.42f)),
        };
        int k = 1;
        while (k < way.Length - 1 && T > way[k].t) k++;
        var hand = way[k - 1].at.Lerp(way[k].at, Ease((T - way[k - 1].t) / (way[k].t - way[k - 1].t)));
        float take = Ease((T - 2.6f) / 0.7f), knock = Ease((T - 1.10f) / 0.12f) * (1f - Ease((T - 1.35f) / 0.45f));
        // po chwycie dłoń obraca się wnętrzem do góry i pudełko leży na niej wieczkiem do oczu
        var over = HandModel.Frame(Vector3.Zero, V(-0.05f, -0.22f, -1f), V(-1f, 0.05f, 0f), 1f).Basis.Orthonormalized().GetRotationQuaternion();
        var open = HandModel.Frame(Vector3.Zero, V(-0.42f, 0.50f, -0.75f), V(0.85f, 0.35f, -0.25f), 1f).Basis.Orthonormalized().GetRotationQuaternion();
        var frame = new Transform3D(new Basis(over.Slerp(open, take)), hand);
        _hand.Root.Transform = frame;
        float grab = Ease((T - GrabAt + 0.15f) / 0.2f);
        _hand.Snap(Mathf.Lerp(0.16f, 0.46f, grab) - 0.22f * take, Mathf.Lerp(0.14f, 0.48f, grab) - 0.22f * take, Mathf.Lerp(0.18f, 0.52f, grab) - 0.22f * take, Mathf.Lerp(0.15f, 0.45f, grab) - 0.2f * take, 0.4f);
        Vector3 elbow = _hand.Elbow, d = EyeAt + V(0.22f, -0.22f, 0.10f) - elbow;
        float len = Mathf.Max(0.02f, d.Length());
        var y = d / len;
        var x = y.Cross(Vector3.Back).Normalized();
        _arm.Transform = new Transform3D(new Basis(x, y * len, x.Cross(y)), elbow + 0.5f * d);
        _cup.Rotation = V(0f, 0f, 0.10f * knock * Mathf.Sin(T * 40f));
        _tin.Visible = true;
        if (T < GrabAt) { _tin.Position = TinAt; _tin.Rotation = V(0f, 0.4f, 0f); }
        else _tin.Transform = frame * _heldTin.InterpolateWith(OnPalm, take);
    }

    /// Jak leżało pudełko w chwili chwytu: dalej jedzie z dłonią.
    static readonly Transform3D _heldTin = HandModel.Frame(TinAt + V(0f, 0.034f, 0.052f), V(-0.05f, -0.22f, -1f), V(-1f, 0.05f, 0f), 1f).AffineInverse() * new Transform3D(new Basis(Vector3.Up, 0.4f), TinAt);

    static readonly Transform3D OnPalm = new(new Basis(Vector3.Left, Vector3.Down, Vector3.Back) * Rot(Vector3.Up, 28f), V(0f, -0.036f, -0.045f));

    // ================= budowa =================

    static Node3D Tin(Node3D parent)
    {
        var mint = new Color("2f7f74");
        var root = MeshKit.Pivot(parent, Vector3.Zero, "Saszetki");
        MeshKit.Cyl(root, 0.036f, 0.036f, 0.014f, new Color("e4ece4"), V(0f, -0.004f, 0f), null, 32);
        MeshKit.Cyl(root, 0.0372f, 0.0372f, 0.011f, mint, V(0f, 0.007f, 0f), null, 32);
        MeshKit.Cyl(root, 0.032f, 0.032f, 0.0010f, mint.Lightened(0.16f), V(0f, 0.0128f, 0f), null, 32);
        ShopItems.Write(root, "SASZETKI", 0.0125f, Palette.Paper, V(0f, 0.0140f, 0f), V(-90f, 0f, 0f));
        ShopItems.Write(root, "szkodzą", 0.0085f, new Color("cfe6dc"), V(0f, 0.0140f, 0.014f), V(-90f, 0f, 0f));
        return root;
    }

    protected override void Raise()
    {
        Sky = Indoors("a9b8c9", 0.62f, 0.5f);
        var b = new ClassroomProps.Batch();
        Shell(b);
        Bed(b, 0f, false);
        Bed(b, BedX, true);
        Rest(b);
        b.Flush(this);
        Rules();

        // gracz bez kaptura i rozczochrany
        var look = new StudentLook { Style = StudentHair.Short, Skin = Palette.Skin[0].Lerp(new Color("c9cfb0"), 0.22f), Hair = Palette.Hair[1], Top = Palette.Clothes[1], Accent = Palette.Clothes[2], Trousers = Palette.Clothes[6] };
        var me = new StudentModel { Name = "Gracz" };
        AddChild(me);
        me.Build(look);
        NightProps.Bare(me);
        NightProps.Bags(me, look.Skin);
        Tufts(me.GetNode<Node3D>("Tulow/Glowa/Czaszka"), look.Hair);
        var guf = NightProps.Gufer(this);
        Cast = new[] { new Actor { M = me }, new Actor { M = guf } };
        Cast[Me].Put(V(0.33f, BedY + 0.055f - 0.45f, 0.10f), -90f);
        guf.Transform = new Transform3D(new Basis(V(-1f, 0f, 0f), V(0f, 0f, 1f), V(0f, 1f, 0f)) * Rot(Vector3.Up, 180f), V(BedX, BedY + 0.145f, -0.84f));
        var cone = NightProps.Cone(guf.GetNode<Node3D>("Tulow"));
        cone.Transform = new Transform3D(Rot(Vector3.Back, 12f), V(0.015f, 0.04f, -0.255f));

        _tin = Tin(this);
        _tinInHand = MeshKit.Pivot(me.GetNode<Node3D>("DlonL"), V(0f, -0.036f, -0.062f), "WDloni");
        Tin(_tinInHand);
        _pouch = MeshKit.Box(me.GetNode<Node3D>("DlonP"), V(0.026f, 0.010f, 0.016f), Palette.Paper, V(-0.012f, -0.030f, -0.082f));
        _hand = new HandModel(this, 1f, look.Skin, look.Top, look.Top.Darkened(0.28f), "Dlon");
        _arm = MeshKit.Cyl(this, 0.060f, 0.046f, 1f, look.Top, Vector3.Zero, null, 20, "Ramie");

        // świt zza kraty: jedyne światło z cieniem, kładzie pręty na pościeli
        AddChild(new SpotLight3D
        {
            Name = "Swit", SpotRange = 7f, SpotAngle = 30f, SpotAttenuation = 0.5f, SpotAngleAttenuation = 0.6f, LightColor = new Color("ffdcb0"), LightEnergy = 5.5f, ShadowEnabled = true, ShadowBlur = 0.7f,
            Transform = new Transform3D(Basis.LookingAt(V(-0.10f, -1.55f, 3.1f), Vector3.Up), V(0.30f, 2.45f, BackZ - 1.35f)),
        });
        Omni("Jarzeniowka", V(0.4f, Ceil - 0.25f, 0.1f), 4.5f, 0.75f, "d9ecff");
        Omni("Odbicie", V(1.7f, 1.2f, -1.2f), 2.8f, 0.55f, "ffe6cc");
    }

    static void Tufts(Node3D skull, Color hair)
    {
        // włosy po takiej nocy stoją, gdzie chcą
        var r = new Random(4);
        for (int i = 0; i < 15; i++)
        {
            float a = i * 2.4f, lat = Mathf.DegToRad(12f + 46f * (float)r.NextDouble());
            var d = V(Mathf.Sin(lat) * Mathf.Sin(a), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Cos(a) * 0.9f + 0.10f).Normalized();
            var p = MeshKit.Pivot(skull, d * 0.128f + V(0f, 0.012f, 0.008f));
            var up = (d + V((float)r.NextDouble() - 0.5f, 0.35f, (float)r.NextDouble() - 0.5f) * 0.9f).Normalized();
            var x = up.Cross(Mathf.Abs(up.Z) > 0.9f ? Vector3.Right : Vector3.Back).Normalized();
            p.Basis = new Basis(x, up, x.Cross(up));
            MeshKit.Cyl(p, 0.002f, 0.019f, 0.046f, i % 3 == 0 ? hair.Lightened(0.08f) : hair, V(0f, 0.014f, 0f), null, 9);
        }
    }

    void Shell(ClassroomProps.Batch b)
    {
        Color tile = new("cfdcd6"), grout = new("a9bab3"), paint = new("e9e6d8"), floor = new("8c9a94"), line = new("4f8a7a");
        const float w = 0.2f, rail = 1.42f;
        b.Slab(-HalfW - w, HalfW + w, Ceil, Ceil + w, BackZ - w, FrontZ + w, paint);
        b.Slab(-HalfW - w, HalfW + w, -0.2f, 0f, BackZ - w, FrontZ + w, floor);
        // tylna ściana z otworem na okno
        const float x0 = -0.45f, x1 = 0.75f, y0 = 1.42f, y1 = 2.32f;
        b.Slab(-HalfW - w, x0, 0f, Ceil, BackZ - w, BackZ, paint);
        b.Slab(x1, HalfW + w, 0f, Ceil, BackZ - w, BackZ, paint);
        b.Slab(x0, x1, 0f, y0, BackZ - w, BackZ, paint);
        b.Slab(x0, x1, y1, Ceil, BackZ - w, BackZ, paint);
        b.Slab(-HalfW - w, HalfW + w, 0f, Ceil, FrontZ, FrontZ + w, paint);
        b.Slab(-HalfW - w, -HalfW, 0f, Ceil, BackZ - w, FrontZ + w, paint);
        b.Slab(HalfW, HalfW + w, 0f, Ceil, BackZ - w, FrontZ + w, paint);
        // kafelki do wysokości ramion: płyta w kolorze fugi i na niej kafle
        void Tiles(Vector3 origin, Vector3 along, Vector3 normal, float len)
        {
            var turn = new Basis(along, Vector3.Up, normal);
            b.Origin = new Transform3D(turn, origin);
            b.Box(V(len, rail, 0.012f), grout, V(0.5f * len, 0.5f * rail, 0.006f), default, false);
            const float s = 0.20f;
            var white = MeshKit.Mat(tile, 0.25f);
            var alt = MeshKit.Mat(tile.Darkened(0.05f), 0.25f);
            for (int i = 0; i * s < len - 0.01f; i++)
                for (int j = 0; j < 7; j++)
                    b.Box(V(Mathf.Min(s, len - i * s) - 0.010f, s - 0.010f, 0.010f), (i * 5 + j * 3) % 7 == 0 ? alt : white, V(i * s + 0.5f * Mathf.Min(s, len - i * s), (j + 0.5f) * s, 0.014f), default, false);
            b.Box(V(len, 0.05f, 0.022f), MeshKit.Mat(line, 0.35f), V(0.5f * len, rail, 0.010f), default, false);
        }
        Tiles(V(-HalfW, 0f, BackZ), Vector3.Right, Vector3.Back, 2f * HalfW);
        Tiles(V(-HalfW, 0f, FrontZ), Vector3.Forward, Vector3.Right, FrontZ - BackZ);
        Tiles(V(HalfW, 0f, BackZ), Vector3.Back, Vector3.Left, FrontZ - BackZ);
        Tiles(V(HalfW, 0f, FrontZ), Vector3.Left, Vector3.Forward, 2f * HalfW);
        b.At(Vector3.Zero);
        for (int i = 0; i <= 12; i++) b.Box(V(0.008f, 0.002f, FrontZ - BackZ), floor.Darkened(0.2f), V(-HalfW + i * 0.39f, 0.001f, 0.5f * (FrontZ + BackZ)), default, false);
        for (int i = 0; i <= 9; i++) b.Box(V(2f * HalfW, 0.002f, 0.008f), floor.Darkened(0.2f), V(0f, 0.001f, BackZ + i * 0.39f), default, false);

        // okno: niebo o świcie, rama i krata
        float mx = 0.5f * (x0 + x1), my = 0.5f * (y0 + y1);
        var dawn = new Gradient();
        dawn.SetColor(0, new Color("7f9fd0"));
        dawn.SetColor(1, new Color("ffc48a"));
        dawn.AddPoint(0.55f, new Color("f3d3c4"));
        var sky = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = new GradientTexture2D { Gradient = dawn, FillFrom = Vector2.Zero, FillTo = new Vector2(0f, 1f), Width = 16, Height = 128 } };
        var pane = MeshKit.Add(this, new QuadMesh { Size = new Vector2(6f, 4.4f) }, sky, V(mx, my + 1.15f, BackZ - 1.6f), null, "Swit");
        pane.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        for (int i = 0; i < 6; i++) b.Box(V(0.42f, 0.35f + 0.13f * (i * 5 % 4), 0.02f), MeshKit.Mat(new Color("5c6a86"), 1f, 0f, 0.35f), V(mx - 1.25f + 0.50f * i, my - 0.62f, BackZ - 1.5f), default, false);
        foreach (float e in new[] { -1f, 1f })
        {
            b.Box(V(0.06f, y1 - y0 + 0.12f, 0.10f), new Color("f4f1e6"), V(mx + e * 0.5f * (x1 - x0 + 0.02f), my, BackZ - 0.03f));
            b.Box(V(x1 - x0 + 0.12f, 0.06f, 0.10f), new Color("f4f1e6"), V(mx, my + e * 0.5f * (y1 - y0 + 0.02f), BackZ - 0.03f));
        }
        for (int i = 0; i < 7; i++) b.Tube(V(x0 + 0.12f + i * 0.16f, y0, BackZ - 0.10f), V(x0 + 0.12f + i * 0.16f, y1, BackZ - 0.10f), 0.013f, new Color("4c5560"));
        foreach (float y in new[] { y0 + 0.25f, y1 - 0.25f }) b.Box(V(x1 - x0, 0.03f, 0.012f), new Color("4c5560"), V(mx, y, BackZ - 0.10f));

        // jarzeniówka i kratka wentylacyjna nad łóżkiem
        b.Box(V(0.16f, 0.05f, 1.25f), new Color("eef0ea"), V(0.25f, Ceil - 0.03f, -0.55f), default, false);
        b.Put(b.TubeM, MeshKit.Mat(new Color("f2fbff"), 0.5f, 0f, 1.7f), ClassroomProps.Xf(V(0.25f, Ceil - 0.075f, -0.55f), V(0.045f, 1.15f, 0.045f), V(90f, 0f, 0f)), false);
        for (int i = 0; i < 6; i++) b.Box(V(0.30f, 0.012f, 0.018f), new Color("8f9a96"), V(-0.55f, Ceil - 0.006f, -0.95f + 0.045f * i), default, false);

        // drzwi z judaszem po prawej
        b.At(V(HalfW - 0.03f, 0f, -1.25f), -90f);
        b.Box(V(0.92f, 2.05f, 0.05f), new Color("7f9a94"), V(0f, 1.03f, 0.01f));
        b.Box(V(0.30f, 0.16f, 0.02f), new Color("49605a"), V(0f, 1.55f, 0.045f), default, false);
        b.Ball(0.055f, Palette.MetalLight, V(-0.36f, 1.02f, 0.06f));
        b.At(Vector3.Zero);
    }

    static void Bed(ClassroomProps.Batch b, float x, bool blanketDown)
    {
        Color steel = new("b7c0c4"), sheet = new("eef0ea"), blanket = new("6f8296");
        b.At(V(x, 0f, 0f));
        foreach (float ex in new[] { -1f, 1f })
        {
            foreach (float z in new[] { -1.02f, 1.02f }) b.Tube(V(ex * 0.42f, 0f, z), V(ex * 0.42f, z > 0f ? 0.92f : 0.72f, z), 0.020f, steel);
            b.Tube(V(ex * 0.42f, 0.33f, -1.02f), V(ex * 0.42f, 0.33f, 1.02f), 0.020f, steel);
        }
        foreach (float z in new[] { -1.02f, 1.02f })
        {
            float top = z > 0f ? 0.92f : 0.72f;
            b.Tube(V(-0.42f, top, z), V(0.42f, top, z), 0.020f, steel);
            for (int i = -2; i <= 2; i++) b.Tube(V(i * 0.14f, 0.33f, z), V(i * 0.14f, top, z), 0.010f, steel);
        }
        b.Box(V(0.82f, 0.14f, 1.98f), sheet, V(0f, BedY - 0.07f, 0f));
        // poduszka i koc: u gracza przykrywa nogi, Gufer swój zrzucił
        b.Put(b.BallM, MeshKit.Mat(new Color("f7f7f2")), ClassroomProps.Xf(V(0f, BedY + 0.035f, 0.78f), V(0.72f, 0.17f, 0.46f)));
        if (blanketDown)
        {
            b.Put(b.BallM, MeshKit.Mat(blanket), ClassroomProps.Xf(V(0.62f, 0.05f, -0.25f), V(0.50f, 0.20f, 0.95f), V(0f, 12f, 0f)));
            return;
        }
        b.Box(V(0.88f, 0.05f, 1.30f), blanket, V(0f, BedY + 0.020f, -0.33f));
        foreach (float z in new[] { -0.90f, 0.12f }) b.Box(V(0.884f, 0.052f, 0.05f), blanket.Darkened(0.22f), V(0f, BedY + 0.0205f, z), default, false);
        b.Box(V(0.88f, 0.02f, 0.16f), sheet, V(0f, BedY + 0.045f, 0.30f), V(4f, 0f, 0f));
    }

    void Rest(ClassroomProps.Batch b)
    {
        // szafka z szufladą
        b.At(Stand);
        Color wood = new("c9a26a");
        b.Box(V(0.46f, 0.03f, 0.42f), wood.Lightened(0.08f), V(0f, TopY - 0.015f, 0f));
        b.Box(V(0.42f, TopY - 0.10f, 0.38f), wood, V(0f, 0.5f * (TopY + 0.04f), 0f));
        b.Box(V(0.36f, 0.14f, 0.012f), wood.Darkened(0.12f), V(0f, TopY - 0.13f, -0.194f), default, false);
        b.Ball(0.026f, Palette.Metal, V(0f, TopY - 0.13f, -0.208f), false);
        // rachunek
        b.Box(V(0.095f, 0.002f, 0.17f), Palette.Paper, V(0.14f, TopY + 0.002f, 0.10f), V(0f, 14f, 0f), false);
        b.At(Vector3.Zero);
        _cup = MeshKit.Pivot(this, CupAt, "Kubek");
        MeshKit.Add(_cup, ShopItems.Lathe(new[] { (0f, 0f), (0.030f, 0f), (0.032f, 0.004f), (0.037f, 0.086f), (0.034f, 0.086f), (0.029f, 0.010f), (0f, 0.009f) }, 24), MeshKit.Mat(new Color("cfd8dc"), 0.3f, 0.35f), Vector3.Zero);
        MeshKit.Cyl(_cup, 0.0335f, 0.0335f, 0.002f, new Color("a9cfe0"), V(0f, 0.066f, 0f), null, 24);

        // umywalka w kącie, z której kapie
        b.At(V(-HalfW + 0.30f, 0f, -1.75f));
        b.Put(b.BallM, MeshKit.Mat(new Color("f4f6f2"), 0.2f), ClassroomProps.Xf(V(0f, 0.82f, 0f), V(0.52f, 0.24f, 0.46f)));
        b.Round(V(0.40f, 0.02f, 0.34f), new Color("cfd8d4"), V(0.02f, 0.925f, 0f), default, false);
        b.Tube(V(-0.24f, 1.12f, 0f), V(-0.04f, 1.12f, 0f), 0.014f, Palette.MetalLight);
        b.Tube(V(-0.04f, 1.12f, 0f), V(-0.04f, 1.05f, 0f), 0.012f, Palette.MetalLight);
        b.Tube(V(0f, 0f, 0f), V(0f, 0.74f, 0f), 0.05f, new Color("f0f2ee"));
        b.At(Vector3.Zero);
    }

    /// Regulamin obok okna, naprzeciw obu łóżek.
    void Rules()
    {
        var p = MeshKit.Pivot(this, V(-1.35f, 1.86f, BackZ + 0.02f), "Regulamin");
        MeshKit.Box(p, V(1.26f, 0.80f, 0.02f), new Color("2f6f8a"), Vector3.Zero);
        MeshKit.Box(p, V(1.20f, 0.74f, 0.022f), Palette.Paper, V(0f, 0f, 0.001f));
        void L(string t, float h, Color c, float y, Font f)
        {
            var l = ClassroomProps.Text(p, t, h, c, V(0f, y, 0.0135f), Vector3.Zero);
            l.Font = f;
            l.DoubleSided = false;
            l.Shaded = true;
        }
        L("IZBA WYTRZEŹWIEŃ", 0.098f, new Color("1f5a78"), 0.275f, UiKit.PlainBold);
        L("REGULAMIN", 0.074f, Palette.Red, 0.155f, UiKit.PlainBold);
        L("1. Leżeć.", 0.078f, Palette.Ink, 0.035f, UiKit.PlainBold);
        L("2. Nie śpiewać.", 0.078f, Palette.Ink, -0.075f, UiKit.PlainBold);
        L("3. Pachołek oddać.", 0.078f, Palette.Ink, -0.185f, UiKit.PlainBold);
        L("Doba: 340 zł. Miło było.", 0.050f, new Color("5a5f66"), -0.300f, UiKit.PlainBold);
    }
}
