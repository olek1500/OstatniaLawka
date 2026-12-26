using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;
using Tch = OstatniaLawka.TeacherModel.Ch;
using Lip = OstatniaLawka.TeacherModel.Lip;
using Hold = OstatniaLawka.TeacherModel.Hold;

namespace OstatniaLawka;

/// Co się dzieje w szatni. Sleep: blondyn leży sam. Come: wykładowcy idą do niego. Talk: stoją nad nim. Lift: podnoszą. Carry: wynoszą na korytarz.
public enum CloakAct { Sleep, Come, Talk, Lift, Carry }

/// Szatnia po Wigilii: wieszaki, ławka, mały blondyn na podłodze i dwóch wykładowców, którzy go zabierają. Stoi w Layout.CloakOrigin.
/// Kamerę i kwestie prowadzi Finale, tu są tylko obrazy i drogi. Drogi liczą się też bez obrazu, żeby testy szły tym samym tempem.
public partial class Cloakroom : Node3D, IModule
{
    /// Numery do Speak: blondyn, dr Barszcz, prof. Komisja.
    public const int Blond = 0, Host = 1, Prof = 2;

    static Vector3 V(float x, float y, float z) => new(x, y, z);
    const float HalfW = 3.6f, BackZ = -3f, FrontZ = 3.2f, Ceil = 2.9f, Wall = 0.12f, Rail = 1.25f;
    const float GateL = 1.05f, GateR = 3.15f, GateTop = 2.25f, HallZ = -5.6f;       // przejście na korytarz
    const float Pace = 1.45f, CarryPace = 0.95f, LiftTime = 2.0f, Side = 0.47f, Hang = 0.15f;

    static readonly Vector3 Spot = V(-0.40f, 0f, -0.55f);                           // gdzie leży i skąd go podnoszą
    static readonly Vector3[] HostWay = { V(2.35f, 0f, -5.3f), V(2.25f, 0f, -3.0f), V(1.15f, 0f, -0.75f), V(-0.02f, 0f, -0.05f) };
    static readonly Vector3[] ProfWay = { V(1.80f, 0f, -6.2f), V(1.75f, 0f, -3.0f), V(0.55f, 0f, -1.12f), V(-0.72f, 0f, -1.00f) };
    static readonly Vector3[] OutWay = { Spot, V(1.70f, 0f, -2.35f), V(2.05f, 0f, -3.2f), V(2.05f, 0f, -5.5f) };
    // leży na plecach głową w prawo: góra ciała = +X, twarz = do sufitu
    static readonly Transform3D Lying = new(new Basis(V(0f, 0f, -1f), V(1f, 0f, 0f), V(0f, -1f, 0f)) * new Basis(Vector3.Up, 0.10f), V(-1.72f, 0.235f, -0.50f));
    static readonly Vector3 HatFloor = V(-0.02f, 0.05f, -0.42f), CupFloor = V(-0.92f, 0.036f, -0.12f);

    sealed class Man
    {
        public TeacherModel M = null!;
        public Vector3 Pos;
        public float Yaw, Walk, Gait, Talk, Clock;
    }

    StudentModel _kid = null!;
    readonly Man[] _men = { new(), new() };
    Node3D _hat = null!, _hatFloor = null!;
    PartyProps.RedCup _cup = null!;
    readonly StandardMaterial3D[] _bulbs = new StandardMaterial3D[4];
    bool _built, _staged;
    CloakAct _act;
    float _t, _time, _yaw, _kidTalk, _breath;
    Vector3 _center;

    // ================= publiczne API =================

    static Vector3 World(Vector3 local) => Layout.CloakOrigin + local;

    /// Ujęcia dla Finale, w układzie świata.
    public static Vector3 Entry => World(V(2.75f, 1.58f, 2.75f));
    public static Vector3 Closer => World(V(0.55f, 1.42f, 1.20f));
    public static Vector3 Cover => World(V(-2.42f, 1.24f, 2.12f));
    public static Vector3 After => World(V(-0.75f, 1.38f, 1.00f));
    public static Vector3 HatAt => World(HatFloor);
    public static Vector3 SignAt => World(V(-1.35f, 1.72f, BackZ));
    public static Vector3 GateAt => World(V(2.05f, 1.25f, -3.4f));
    public static Vector3 SpotAt => World(Spot);

    /// Twarz blondyna: leżącego albo niesionego.
    public Vector3 Face => World(_built ? _kid.Transform * _kid.HeadCenter : _act <= CloakAct.Talk ? V(-0.35f, 0.32f, -0.5f) : _center + V(0f, 1.45f, 0f));
    public Vector3 HeadOf(int who) => who == Blond ? Face : _built ? _men[who - 1].M.HeadPos : World(_men[who - 1].Pos + V(0f, 1.6f, 0f));
    public Vector3 FeetOf(int who) => World(who == Blond ? _center : _men[who - 1].Pos);

    /// Bieżący ruch dobiegł końca.
    public bool Done { get; private set; }
    public bool Staged => _staged;
    public bool Walking => _staged && !Done && _act is CloakAct.Come or CloakAct.Carry;

    public void Stage(bool on)
    {
        if (on == _staged) return;
        _staged = on;
        Visible = on && _built;
        if (!on) return;
        _time = _kidTalk = _breath = 0f;
        for (int i = 0; i < 2; i++)
        {
            var m = _men[i];
            m.Pos = Way(i)[0];
            m.Yaw = Mathf.Pi;
            m.Walk = m.Gait = m.Talk = 0f;
            m.Clock = 3.7f * i;
        }
        Act(CloakAct.Sleep);
        if (!_built) return;
        _hat.Visible = true;
        _hatFloor.Visible = false;
        _kid.ResetPose(31);
        for (int n = 0; n < 40; n++) { Kid(0.05f); _kid.Animate(0.05f); }
        foreach (var m in _men) { m.M.Neutral(); m.M.Position = m.Pos; m.M.Settle(); m.M.Apply(0.01f); }
    }

    public void Act(CloakAct act)
    {
        _act = act;
        _t = 0f;
        Done = act is CloakAct.Sleep or CloakAct.Talk;
        _center = Spot;
        if (act > CloakAct.Come) for (int i = 0; i < 2; i++) _men[i].Pos = Way(i)[^1];
        if (act == CloakAct.Carry) for (int i = 0; i < 2; i++) _men[i].Pos = Beside(i);
        if (act >= CloakAct.Lift) _yaw = Heading(0f);
        if (!_built) return;
        if (act >= CloakAct.Lift) { _hat.Visible = false; _hatFloor.Visible = true; }
    }

    /// Mówi who przez tyle sekund.
    public void Speak(int who, float seconds)
    {
        if (who == Blond) _kidTalk = seconds; else _men[who - 1].Talk = seconds;
    }

    // ================= budowa =================

    public void Build()
    {
        Position = Layout.CloakOrigin;
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;
        _built = true;
        for (int i = 0; i < _bulbs.Length; i++) _bulbs[i] = MeshKit.NewMat(PartyProps.Bulbs[i], 0.4f, 0f, 1.6f);
        var r = new Random(12);
        var b = new ClassroomProps.Batch();
        Shell(b);
        Rack(b, -3.25f, 0.35f, -2.25f, r, 17);
        Rack(b, -3.45f, -0.60f, 1.42f, r, 0);
        Rack(b, 1.75f, 3.45f, 0.55f, r, 6);
        Peek(b, r);
        Bench(b);
        Pile(b);
        PartyProps.Lights(b, V(-HalfW + 0.05f, 2.62f, BackZ + 0.05f), V(1.0f, 2.62f, BackZ + 0.05f), 0.20f, 26, _bulbs);
        PartyProps.PaperStar(b, V(0.75f, 2.10f, BackZ + 0.10f), 0.30f, 0f, new Color("e0a63a"));
        PartyProps.PaperStar(b, V(-0.35f, 2.42f, 0.35f), 0.26f, 24f, new Color("c8372f"));
        b.Flush(this);
        Sign();
        BuildPeople();
        BuildLight();
    }

    void Shell(ClassroomProps.Batch b)
    {
        Color upper = new("e6dcc2"), lower = new("7b9a8c"), stripe = new("4d6a5e"), door = new("8a5a33"), dark = new("33413c");
        b.At(Vector3.Zero);
        b.Slab(-HalfW - Wall, HalfW + Wall, Ceil, Ceil + Wall, HallZ - 1.2f, FrontZ + Wall, new Color("ece6d6"));
        b.Slab(-HalfW - Wall, HalfW + Wall, -0.2f, -0.012f, HallZ - 1.2f, FrontZ + Wall, dark);
        // ściany: na dole olejna, wyżej tynk
        void Pane(float x0, float x1, float z0, float z1, float top = Ceil, float from = 0f)
        {
            if (from < Rail) b.Slab(x0, x1, from, Mathf.Min(Rail, top), z0, z1, lower);
            if (top > Rail) b.Slab(x0, x1, Mathf.Max(Rail, from), top, z0, z1, upper);
        }
        Pane(-HalfW - Wall, GateL, BackZ - Wall, BackZ);
        Pane(GateR, HalfW + Wall, BackZ - Wall, BackZ);
        Pane(GateL, GateR, BackZ - Wall, BackZ, Ceil, GateTop);
        Pane(-HalfW - Wall, -HalfW, BackZ - Wall, FrontZ + Wall);
        Pane(HalfW, HalfW + Wall, BackZ - Wall, FrontZ + Wall);
        Pane(-HalfW - Wall, HalfW + Wall, FrontZ, FrontZ + Wall);
        // korytarz za przejściem
        Pane(-HalfW, HalfW, HallZ - 1.2f, HallZ - 1.1f);
        Pane(-HalfW - Wall, -HalfW, HallZ - 1.2f, BackZ);
        Pane(HalfW, HalfW + Wall, HallZ - 1.2f, BackZ);
        b.Slab(-HalfW, GateL, Rail, Rail + 0.035f, BackZ, BackZ + 0.012f, stripe, false);
        b.Slab(GateR, HalfW, Rail, Rail + 0.035f, BackZ, BackZ + 0.012f, stripe, false);
        b.Slab(-HalfW, -HalfW + 0.012f, Rail, Rail + 0.035f, BackZ, FrontZ, stripe, false);
        b.Slab(HalfW - 0.012f, HalfW, Rail, Rail + 0.035f, BackZ, FrontZ, stripe, false);
        // futryna i krata zsunięta na bok
        foreach (float x in new[] { GateL, GateR }) b.Slab(x - 0.05f, x + 0.05f, 0f, GateTop + 0.05f, BackZ - Wall - 0.02f, BackZ + 0.02f, door);
        b.Slab(GateL - 0.05f, GateR + 0.05f, GateTop, GateTop + 0.10f, BackZ - Wall - 0.02f, BackZ + 0.02f, door);
        for (int i = 0; i < 6; i++) b.Tube(V(GateR + 0.09f + 0.055f * i, 0.04f, BackZ + 0.05f), V(GateR + 0.09f + 0.055f * i, GateTop, BackZ + 0.05f), 0.009f, Palette.Metal);
        b.Slab(GateL, GateR + 0.45f, GateTop + 0.01f, GateTop + 0.05f, BackZ + 0.03f, BackZ + 0.07f, Palette.Metal);
        // drzwi po drugiej stronie korytarza i gazetka
        b.Slab(1.55f, 2.55f, 0f, 2.05f, HallZ - 1.1f, HallZ - 1.06f, door);
        b.Slab(1.63f, 2.47f, 1.15f, 1.90f, HallZ - 1.06f, HallZ - 1.05f, new Color("c9dbe0"), false);
        b.Slab(-0.3f, 1.0f, 1.2f, 2.0f, HallZ - 1.1f, HallZ - 1.07f, new Color("b5824c"));

        // płytki w szachownicę
        Color pale = new("d9d2be"), red = new("a8634d");
        const float tile = 0.4f;
        int nx = Mathf.CeilToInt(2f * HalfW / tile), nz = Mathf.CeilToInt((FrontZ - HallZ + 1.2f) / tile);
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
                b.Box(V(tile - 0.008f, 0.02f, tile - 0.008f), (i + k) % 2 == 0 ? pale : red, V(-HalfW + (i + 0.5f) * tile, -0.010f, FrontZ - (k + 0.5f) * tile), default, false);
        // kałuże z roztopionego śniegu
        var wet = MeshKit.Mat(new Color(0.62f, 0.72f, 0.78f, 0.30f), 0.05f);
        foreach (var (p, s) in new[] { (V(1.5f, 0.002f, -1.6f), 0.55f), (V(1.9f, 0.002f, -2.4f), 0.36f), (V(0.9f, 0.002f, 0.9f), 0.42f) })
            b.Put(b.RoundM, wet, ClassroomProps.Xf(p, V(s, 0.002f, s * 0.7f)), false);
        // świetlówki
        foreach (float z in new[] { -1.4f, 1.2f })
        {
            b.Box(V(1.30f, 0.05f, 0.18f), new Color("f2f0ea"), V(-0.4f, Ceil - 0.03f, z), default, false);
            b.Box(V(1.24f, 0.03f, 0.05f), MeshKit.Mat(new Color("fff6e2"), 0.6f, 0f, 2.4f), V(-0.4f, Ceil - 0.07f, z), default, false);
        }
    }

    static readonly Color[] Cloth = { new("35536b"), new("a5443a"), new("c08a35"), new("4d6b4a"), new("3a3f4a"), new("7d5a86"), new("8a5a3c"), new("b9b0a0"), new("2c5f6b"), new("6b2f3a") };

    /// Wieszak wzdłuż osi x: dwa słupki, belka z haczykami i półka na buty. count kurtek po obu stronach.
    static void Rack(ClassroomProps.Batch b, float x0, float x1, float z, Random r, int count)
    {
        b.At(Vector3.Zero);
        const float top = 1.74f;
        foreach (float x in new[] { x0, x1 })
        {
            b.Tube(V(x, 0f, z), V(x, top + 0.06f, z), 0.022f, Palette.Metal);
            b.Tube(V(x, 0.03f, z - 0.24f), V(x, 0.03f, z + 0.24f), 0.020f, Palette.Metal);
        }
        b.Slab(x0, x1, top - 0.03f, top + 0.05f, z - 0.013f, z + 0.013f, Palette.Wood);
        b.Slab(x0, x1, 0.17f, 0.19f, z - 0.15f, z + 0.15f, Palette.Metal);
        int hooks = Mathf.RoundToInt((x1 - x0) / 0.2f);
        for (int i = 0; i <= hooks; i++)
            foreach (float s in new[] { -1f, 1f }) b.Tube(V(Mathf.Lerp(x0 + 0.06f, x1 - 0.06f, i / (float)hooks), top, z), V(Mathf.Lerp(x0 + 0.06f, x1 - 0.06f, i / (float)hooks), top + 0.035f, z + s * 0.09f), 0.007f, Palette.MetalLight, false);
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(x0 + 0.22f, x1 - 0.22f, (i / 2 + 0.5f * (i % 2)) / Mathf.Max(1f, (count - 1) * 0.5f));
            Coat(b, V(x, top - 0.02f, z + (i % 2 == 0 ? 0.13f : -0.13f)), i % 2 == 0 ? 0f : 180f, Cloth[(i * 7 + count) % Cloth.Length], i % 3, r);
        }
        for (int i = 0; i < count / 3; i++) Boots(b, V(Mathf.Lerp(x0 + 0.3f, x1 - 0.3f, (i + 0.5f) / (count / 3)), 0.19f, z + 0.03f), Cloth[(i * 3 + 4) % Cloth.Length], (float)r.NextDouble() * 20f - 10f);
    }

    /// Kurtki tuż przed kamerą gracza: rozsunięte, żeby było przez co patrzeć.
    static void Peek(ClassroomProps.Batch b, Random r)
    {
        Coat(b, V(-2.72f, 1.72f, 1.54f), 12f, Cloth[0], 0, r);
        Coat(b, V(-3.00f, 1.72f, 1.36f), 30f, Cloth[6], 1, r);
        Coat(b, V(-0.98f, 1.72f, 1.52f), -14f, Cloth[1], 2, r);
        Coat(b, V(-0.78f, 1.72f, 1.34f), -30f, Cloth[2], 0, r);
    }

    static readonly ArrayMesh Body = ShopItems.Lathe(new[] { (0f, 0f), (0.185f, 0f), (0.195f, 0.05f), (0.165f, 0.42f), (0.175f, 0.66f), (0.150f, 0.76f), (0.075f, 0.82f), (0.045f, 0.85f), (0f, 0.85f) }, 20);

    /// Kurtka za wieszak: korpus, rękawy, kołnierz i zamek. kind 1: z szalikiem, 2: długi płaszcz z kapturem.
    static void Coat(ClassroomProps.Batch b, Vector3 hook, float yaw, Color c, int kind, Random r)
    {
        float len = kind == 2 ? 1.28f : 1f, sag = (float)r.NextDouble() * 6f - 3f;
        b.At(hook, yaw + sag);
        var m = MeshKit.Mat(c, 0.95f);
        b.Put(Body, m, new Transform3D(Basis.Identity.Scaled(V(1f, len, 0.52f)), V(0f, -0.87f * len - 0.02f, 0f)));
        var sleeve = MeshKit.Mat(c.Darkened(0.10f), 0.95f);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Tube(b.RoundM, V(s * 0.135f, -0.14f, 0f), V(s * 0.205f, -0.44f, 0.02f), 0.052f, sleeve);
            b.Tube(b.RoundM, V(s * 0.205f, -0.44f, 0.02f), V(s * 0.200f, -0.72f, 0.05f), 0.045f, sleeve);
            b.Ball(0.10f, c.Darkened(0.10f), V(s * 0.205f, -0.44f, 0.02f), false);
            b.Box(V(0.095f, 0.030f, 0.095f), c.Darkened(0.35f), V(s * 0.200f, -0.725f, 0.05f), default, false);
            b.Box(V(0.080f, 0.016f, 0.02f), c.Darkened(0.35f), V(s * 0.085f, -0.62f * len, 0.088f), V(-4f, 0f, s * 14f), false);
        }
        b.Box(V(0.012f, 0.62f * len, 0.010f), c.Darkened(0.4f), V(0f, -0.50f * len, 0.095f), V(-2f, 0f, 0f), false);
        b.Put(b.BallM, sleeve, ClassroomProps.Xf(V(0f, -0.10f, kind == 2 ? -0.055f : 0.01f), kind == 2 ? V(0.20f, 0.22f, 0.13f) : V(0.17f, 0.09f, 0.14f)));
        if (kind != 1) return;
        var wool = new Color("e6d9b8").Lerp(Cloth[r.Next(Cloth.Length)], 0.45f);
        b.Tube(b.RoundM, V(-0.07f, -0.08f, 0.06f), V(-0.085f, -0.62f, 0.115f), 0.034f, MeshKit.Mat(wool, 1f));
        b.Tube(b.RoundM, V(0.07f, -0.08f, 0.06f), V(0.075f, -0.50f, 0.112f), 0.034f, MeshKit.Mat(wool.Darkened(0.08f), 1f));
        b.Tube(b.RoundM, V(-0.08f, -0.08f, 0.055f), V(0.08f, -0.08f, 0.055f), 0.038f, MeshKit.Mat(wool, 1f));
    }

    static void Boots(ClassroomProps.Batch b, Vector3 at, Color c, float yaw)
    {
        b.At(at, yaw);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Tube(b.RoundM, V(s * 0.055f, 0.05f, -0.03f), V(s * 0.055f, 0.20f, -0.04f), 0.042f, MeshKit.Mat(c, 0.8f));
            b.Put(b.BallM, MeshKit.Mat(c, 0.8f), ClassroomProps.Xf(V(s * 0.055f, 0.045f, 0.03f), V(0.085f, 0.085f, 0.19f)));
            b.Box(V(0.088f, 0.018f, 0.20f), Palette.Ink, V(s * 0.055f, 0.010f, 0.025f), default, false);
        }
    }

    static void Bench(ClassroomProps.Batch b)
    {
        b.At(Vector3.Zero);
        for (int i = 0; i < 3; i++) b.Slab(-3.1f, 0.25f, 0.43f, 0.46f, -1.78f + 0.115f * i, -1.68f + 0.115f * i, Palette.Wood);
        foreach (float x in new[] { -2.95f, -1.45f, 0.10f })
        {
            b.Box(V(0.05f, 0.42f, 0.05f), Palette.Metal, V(x, 0.21f, -1.74f));
            b.Box(V(0.05f, 0.42f, 0.05f), Palette.Metal, V(x, 0.21f, -1.48f));
        }
        Boots(b, V(-2.45f, 0f, -1.45f), Cloth[8], 12f);
        Boots(b, V(-1.95f, 0f, -1.50f), Cloth[9], -160f);
        // plecak, puszka po mandarynkach i zapomniana czapka na ławce
        b.At(V(-2.55f, 0.46f, -1.62f), 14f);
        b.Put(b.BallM, MeshKit.Mat(Cloth[3], 0.95f), ClassroomProps.Xf(V(0f, 0.19f, 0f), V(0.32f, 0.42f, 0.22f)));
        b.Put(b.BallM, MeshKit.Mat(Cloth[3].Darkened(0.15f), 0.95f), ClassroomProps.Xf(V(0f, 0.12f, 0.09f), V(0.22f, 0.18f, 0.10f)));
        b.At(V(-1.60f, 0.46f, -1.60f));
        foreach (var (x, z) in new[] { (0f, 0f), (0.085f, 0.02f), (0.03f, 0.075f) }) b.Ball(0.075f, new Color("ef8a2c"), V(x, 0.036f, z));
    }

    /// Kurtki, na których leży blondyn.
    static void Pile(ClassroomProps.Batch b)
    {
        b.At(V(-0.62f, 0f, -0.52f), 4f);
        foreach (var (p, s, c, yaw) in new[]
        {
            (V(0.35f, 0.045f, 0.02f), V(0.86f, 0.13f, 0.72f), 1, 12f), (V(-0.10f, 0.040f, -0.10f), V(0.95f, 0.11f, 0.66f), 0, -20f),
            (V(0.10f, 0.036f, 0.20f), V(0.80f, 0.10f, 0.50f), 2, 32f), (V(0.62f, 0.035f, -0.14f), V(0.52f, 0.12f, 0.44f), 5, 0f),
        }) b.Put(b.BallM, MeshKit.Mat(Cloth[c], 0.95f), ClassroomProps.Xf(p, s, V(0f, yaw, 0f)));
        // rękawy rozrzucone po podłodze
        b.Put(b.BallM, MeshKit.Mat(Cloth[1].Darkened(0.1f), 0.95f), ClassroomProps.Xf(V(0.72f, 0.030f, 0.34f), V(0.50f, 0.075f, 0.15f), V(0f, -24f, 0f)));
        b.Put(b.BallM, MeshKit.Mat(Cloth[0].Darkened(0.1f), 0.95f), ClassroomProps.Xf(V(-0.46f, 0.030f, 0.30f), V(0.46f, 0.075f, 0.14f), V(0f, 36f, 0f)));
    }

    void Sign()
    {
        var b = new ClassroomProps.Batch();
        b.At(V(-1.35f, 1.98f, BackZ), 0f);
        b.Box(V(2.05f, 0.44f, 0.02f), new Color("f4efe0"), V(0f, 0f, 0.014f));
        b.Box(V(2.11f, 0.50f, 0.012f), new Color("4d6a5e"), V(0f, 0f, 0.007f));
        b.Flush(this);
        ClassroomProps.Text(this, "SZATNIA", 0.115f, new Color("a8302a"), V(-1.35f, 2.085f, BackZ + 0.027f), Vector3.Zero);
        ClassroomProps.Text(this, "Za rzeczy i osoby pozostawione", 0.082f, Palette.Ink, V(-1.35f, 1.955f, BackZ + 0.027f), Vector3.Zero);
        ClassroomProps.Text(this, "uczelnia nie odpowiada.", 0.082f, Palette.Ink, V(-1.35f, 1.850f, BackZ + 0.027f), Vector3.Zero);
    }

    void BuildPeople()
    {
        _kid = new StudentModel { Name = "Blondyn" };
        AddChild(_kid);
        _kid.Build(PartyRoom.Blond());
        _kid.GetNode<Node3D>("Plecak").Visible = false;
        _hat = PartyProps.SantaHat(_kid.GetNode<Node3D>("Tulow/Glowa/Czaszka"), V(0.012f, 0.074f, 0.006f), 0.112f, 1f, "Czapka");
        _hat.RotationDegrees = V(-4f, 0f, -14f);
        _hatFloor = PartyProps.SantaHat(this, HatFloor, 0.112f, 1f, "CzapkaNaPodlodze");
        _hatFloor.RotationDegrees = V(-18f, 40f, 22f);
        _cup = new PartyProps.RedCup(this, "Kubeczek");
        _cup.Level = 0.35f;
        TeacherLook[] looks = { Levels.Party.Look, Levels.All[^1].Look };
        for (int i = 0; i < 2; i++)
        {
            var m = _men[i].M = new TeacherModel { Name = i == 0 ? "Barszcz" : "Komisja", Hat = i == 0 };
            AddChild(m);
            m.Construct(looks[i]);
        }
        var host = _men[0].M;
        PartyProps.SantaHat(host.HeadNode, V(0f, host.HeadHigh * 0.86f, 0.012f), host.HeadWide * 1.02f, 1f, "Czapka");
    }

    void BuildLight()
    {
        AddChild(new SpotLight3D
        {
            Name = "Swietlowka", SpotRange = 5.6f, SpotAttenuation = 0.7f, SpotAngle = 72f, SpotAngleAttenuation = 0.9f, LightColor = new Color("fff0d2"), LightEnergy = 2.7f,
            LightSpecular = 0.35f, LightVolumetricFogEnergy = 0.3f, ShadowEnabled = true, ShadowBlur = 1.8f,
            Transform = new Transform3D(Basis.LookingAt(V(0.02f, -1f, -0.10f), Vector3.Forward), V(-0.1f, Ceil - 0.12f, -0.1f)),
        });
        Omni("Przod", V(0.6f, 2.2f, 1.9f), 4.6f, 0.75f, "ffe6c0");
        Omni("Lewa", V(-2.6f, 2.0f, -0.4f), 3.4f, 0.55f, "ffe2b8");
        Omni("Korytarz", V(2.1f, 2.2f, -4.3f), 3.6f, 1.5f, "ffd090");
        Omni("Lampki", V(-1.3f, 2.3f, -2.6f), 2.2f, 0.5f, "ff9a70");
    }

    void Omni(string name, Vector3 at, float range, float energy, string color) => AddChild(new OmniLight3D
    {
        Name = name, Position = at, OmniRange = range, OmniAttenuation = 0.9f, LightEnergy = energy, LightColor = new Color(color),
        LightSpecular = 0.15f, LightVolumetricFogEnergy = 0f, ShadowEnabled = false,
    });

    // ================= pętla =================

    public void ResetForLevel(LevelConfig cfg) => Stage(false);

    static Vector3[] Way(int man) => man == 0 ? HostWay : ProfWay;

    static float Length(Vector3[] way)
    {
        float len = 0f;
        for (int k = 1; k < way.Length; k++) len += way[k - 1].DistanceTo(way[k]);
        return len;
    }

    static Vector3 Along(Vector3[] way, float dist)
    {
        for (int k = 1; k < way.Length; k++)
        {
            float d = way[k - 1].DistanceTo(way[k]);
            if (dist <= d) return way[k - 1].Lerp(way[k], dist / d);
            dist -= d;
        }
        return way[^1];
    }

    static float Heading(float dist)
    {
        var d = Along(OutWay, dist + 0.5f) - Along(OutWay, Mathf.Max(0f, dist - 0.1f));
        return d.LengthSquared() > 0.01f ? Mathf.Atan2(-d.X, -d.Z) : 0f;
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    static float Turn(float a, float b, float rate, float dt) => MeshKit.Damp(a, a + Mathf.Wrap(b - a, -Mathf.Pi, Mathf.Pi), rate, dt);
    static Vector3 RightOf(float yaw) => V(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
    static Vector3 Ahead(float yaw) => V(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));

    /// Miejsce przy niesionym: Barszcz po prawej, Komisja po lewej.
    Vector3 Beside(int man) => _center + RightOf(_yaw) * (man == 0 ? Side : -Side);

    public void Tick(float dt)
    {
        if (!_staged || dt <= 0f) return;
        _t += dt;
        _time += dt;
        _breath += dt;
        _kidTalk = Mathf.Max(0f, _kidTalk - dt);
        float dist = _act == CloakAct.Carry ? Mathf.Max(0f, _t - 0.25f) * CarryPace : 0f;
        if (_act == CloakAct.Carry) { _center = Along(OutWay, dist); _yaw = Turn(_yaw, Heading(dist), 3f, dt); }
        for (int i = 0; i < 2; i++)
        {
            var m = _men[i];
            var was = m.Pos;
            m.Clock += dt;
            m.Talk = Mathf.Max(0f, m.Talk - dt);
            m.Pos = _act switch
            {
                CloakAct.Sleep => Way(i)[0],
                CloakAct.Come => Along(Way(i), _t * Pace),
                CloakAct.Talk => Way(i)[^1],
                _ => Way(i)[^1].Lerp(Beside(i), _act == CloakAct.Lift ? Smooth(0f, 0.7f, _t) : 1f),
            };
            var step = m.Pos - was;
            float want = _act >= CloakAct.Lift ? _yaw : _act == CloakAct.Come && step.LengthSquared() > 1e-8f ? Mathf.Atan2(-step.X, -step.Z) : Mathf.Atan2(-(Spot.X - 0.1f - m.Pos.X), -(Spot.Z - m.Pos.Z));
            m.Yaw = Turn(m.Yaw, want, _act == CloakAct.Lift ? 4f : 7f, dt);
            if (_built) Pose(i, step.Length() / dt, dt);
        }
        Done = _act switch
        {
            CloakAct.Come => _t * Pace >= Mathf.Max(Length(HostWay), Length(ProfWay)),
            CloakAct.Lift => _t >= LiftTime,
            CloakAct.Carry => dist >= Length(OutWay),
            _ => true,
        };
        if (!_built) return;
        Kid(dt);
        _kid.Animate(dt);
        Things();
        for (int i = 0; i < _bulbs.Length; i++) _bulbs[i].EmissionEnergyMultiplier = 1.5f + 0.9f * Mathf.Sin(_time * 1.6f + i * Mathf.Tau / 4f);
    }

    /// Kubeczek stoi mu na brzuchu i podnosi się z oddechem, a przy podnoszeniu spada. Czapka spada z głowy.
    void Things()
    {
        if (_act < CloakAct.Lift)
        {
            var chest = _kid.Transform * _kid.ChestCenter;
            _cup.Root.Position = chest + V(-0.16f, 0.108f + 0.012f * Mathf.Sin(_breath * 1.7f), 0.01f);
            _cup.Root.Rotation = V(0.05f * Mathf.Sin(_breath * 1.7f), 0f, 0.07f * Mathf.Sin(_breath * 1.7f + 0.6f));
            return;
        }
        float k = _act > CloakAct.Lift ? 1f : Smooth(0.35f, 0.8f, _t);
        _cup.Level = 0f;
        _cup.Root.Position = V(-0.75f, 0.48f, -0.45f).Lerp(CupFloor, k) + V(0f, 0.12f * Mathf.Sin(k * Mathf.Pi), 0f);
        _cup.Root.Rotation = V(0f, 0.7f, -1.48f * k);
        _hatFloor.Position = V(-0.1f, 0.55f, -0.5f).Lerp(HatFloor, _act > CloakAct.Lift ? 1f : Smooth(0.2f, 0.75f, _t));
    }

    // ================= blondyn =================

    Transform3D Carried => new(new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, -0.10f), _center + V(0f, Hang + 0.018f * Mathf.Sin(_men[0].Gait * 2f), 0f));

    void Kid(float dt)
    {
        var m = _kid;
        float up = _act < CloakAct.Lift ? 0f : _act == CloakAct.Lift ? Smooth(0.55f, 1.65f, _t) : 1f, c = _breath;
        m.Neutral();
        m.Pen = m.Props = false;
        m.Stand = 1f;
        m.Omega = 7f;
        bool talks = _kidTalk > 0f;
        float syl = talks ? 0.12f + 0.4f * Mathf.Abs(Mathf.Sin(c * 11f)) * (0.6f + 0.4f * Mathf.Sin(c * 3.1f)) : 0f;
        // leży: ręka rozrzucona, druga na brzuchu, głowa w stronę kamery
        Vector3 ll = V(-0.56f, 1.24f, 0.05f), rl = V(0.52f, 1.02f, 0.06f), lu = V(-0.62f, 1.40f, -0.10f), ru = V(0.62f, 1.40f, -0.10f);
        if (talks && up < 0.5f) ll = V(-0.36f, 1.18f + 0.05f * Mathf.Sin(c * 3f), -0.42f);         // tłumaczy ręką sufitowi
        m.HandL(ll.Lerp(lu, up), V(-80f, 20f, 0f).Lerp(V(-40f, 60f, 0f), up), 0.2f);
        m.HandR(rl.Lerp(ru, up), V(-80f, -20f, 0f).Lerp(V(-40f, -60f, 0f), up), 0.3f);
        m.Put(Ch.Lean, Mathf.Lerp(-2f + 1.6f * Mathf.Sin(c * 1.7f), 15f, up));
        m.Put(Ch.Side, up * 5f * Mathf.Sin(c * 1.9f));
        bool awake = talks && up > 0.5f;
        m.Put(Ch.LookYaw, Mathf.Lerp(38f + 4f * Mathf.Sin(c * 0.6f), awake ? 0f : 10f * Mathf.Sin(c * 1.5f), up));
        m.Put(Ch.LookPitch, Mathf.Lerp(8f, awake ? -14f : 46f, up));
        m.Put(Ch.LookRoll, Mathf.Lerp(-10f, 14f * Mathf.Sin(c * 1.3f), up));
        m.Gait = c * 5.5f;
        m.Stride = up * 0.10f;                                                                         // nóżki przebierają w powietrzu
        m.Face(talks ? 0.7f : 0.35f, talks ? syl : 0.14f + 0.12f * Mathf.Sin(c * 1.7f), talks ? 0.6f : 0f, -0.2f, talks ? 0.5f : 0.05f);
        m.Put(Ch.Cross, 0.9f);
        m.Stars = up > 0.9f ? 0f : 1f;
        m.Transform = up <= 0f ? Lying : up >= 1f ? Carried : Lying.InterpolateWith(Carried, up);
    }

    // ================= wykładowcy =================

    void Pose(int i, float speed, float dt)
    {
        var g = _men[i];
        var m = g.M;
        var other = _men[1 - i];
        m.Neutral();
        m.ChalkInHand = false;
        m.TwistR = m.TwistL = Vector3.Zero;
        float c = g.Clock, inner = i == 0 ? -1f : 1f;                                                  // po której stronie ma niesionego
        Vector3 kid = _kid.Transform * _kid.HeadCenter, look = kid;
        Lip lip = i == 0 ? Lip.Smile : Lip.Flat;
        float browY = 0.004f, tilt = i == 0 ? -4f : 5f;
        if (g.Talk > 0f)
        {
            float beat = Mathf.Sin(c * 21f) + 0.7f * Mathf.Sin(c * 13.3f);
            lip = beat > 0.3f ? Lip.Open : beat > -0.6f ? Lip.Small : lip;
            m.Layer(Tch.HeadPitch, 1.5f * Mathf.Sin(c * 9f));
            if (_act != CloakAct.Come && Mathf.Sin(c * 1.1f) > -0.2f) look = other.M.HeadPos - GlobalPosition;
        }
        else if (other.Talk > 0f && _act >= CloakAct.Talk) look = other.M.HeadPos - GlobalPosition;

        switch (_act)
        {
            case CloakAct.Sleep or CloakAct.Come:
                m.Goal(Tch.Lean, 5f);
                break;
            case CloakAct.Talk:
                m.Goal(Tch.Lean, i == 0 ? 15f : 9f);
                m.Goal(Tch.NeckOut, 6f);
                if (i == 0)
                {
                    m.HoldR = Hold.Hip; m.HoldL = Hold.Hip;
                    m.PoleR = V(1f, 0.05f, 0.45f); m.PoleL = V(-1f, 0.05f, 0.45f);
                    m.Goal(Tch.IkR, 1f); m.Goal(Tch.IkL, 1f); m.Goal(Tch.CurlR, 0.7f); m.Goal(Tch.CurlL, 0.7f);
                }
                else
                {
                    m.HoldR = Hold.Chin;                     // drapie się po brodzie, druga ręka trzyma łokieć
                    m.PoleR = V(0.7f, -1f, -0.2f);
                    m.Goal(Tch.IkR, 1f); m.Goal(Tch.CurlR, 0.6f); m.Goal(Tch.ArmRX, 50f); m.Goal(Tch.ElbowR, 130f);
                    m.HandL = GlobalPosition + g.Pos + RightOf(g.Yaw) * 0.10f + V(0f, m.ShoulderY - 0.36f, 0f) + Ahead(g.Yaw) * 0.22f;
                    m.PoleL = V(-1f, -0.6f, 0.2f);
                    m.Goal(Tch.IkL, 1f); m.Goal(Tch.CurlL, 0.4f); m.Goal(Tch.ArmLX, 40f); m.Goal(Tch.ElbowL, 95f);
                }
                break;
            default:
            {
                float down = _act == CloakAct.Lift ? Smooth(0f, 0.5f, _t) * (1f - Smooth(0.65f, 1.6f, _t)) : 0f;
                m.Goal(Tch.Crouch, 0.95f * down);
                m.Goal(Tch.Lean, 4f + 34f * down);
                m.Goal(Tch.Shrug, 0.015f);
                m.Goal(Tch.HeadRoll, -inner * 4f);
                // bliższa ręka pod plecami, dalsza trzyma go za nadgarstek na własnym barku
                Vector3 chest = _kid.Transform * _kid.ChestCenter, wrist = _kid.Transform * (i == 0 ? V(0.60f, 1.36f, -0.12f) : V(-0.60f, 1.36f, -0.12f));
                Vector3 back = chest - Ahead(_yaw) * 0.13f - V(0f, 0.10f, 0f);
                var near = GlobalPosition + (down > 0.5f ? chest + V(0f, 0.05f, 0f) : back);
                var far = GlobalPosition + wrist + V(0f, -0.02f, 0f);
                m.HandR = i == 0 ? far : near; m.HandL = i == 0 ? near : far;
                m.PoleR = i == 0 ? V(0.9f, -0.9f, -0.1f) : V(0.6f, -1f, 0.4f); m.PoleL = i == 0 ? V(-0.6f, -1f, 0.4f) : V(-0.9f, -0.9f, -0.1f);
                m.Goal(Tch.IkR, 1f); m.Goal(Tch.IkL, 1f); m.Goal(Tch.CurlR, 0.6f); m.Goal(Tch.CurlL, 0.6f);
                if (g.Talk <= 0f) look = _act == CloakAct.Lift ? kid : _center + Ahead(_yaw) * 3f + V(0f, 1.4f, 0f);
                if (down > 0.3f) { lip = Lip.Grit; browY = -0.006f; tilt = 12f; }
                break;
            }
        }
        m.Mouth = lip;
        m.Goal(Tch.BrowY, browY);
        m.Goal(Tch.BrowTilt, tilt);
        m.Goal(Tch.LidU, i == 0 ? 30f : 36f);

        // głowa za wzrokiem
        Vector3 eye = m.HeadPos - GlobalPosition, d = look - eye;
        float yaw = Mathf.Clamp(Mathf.Wrap(Mathf.Atan2(-d.X, -d.Z) - g.Yaw, -Mathf.Pi, Mathf.Pi), -1.3f, 1.3f);
        m.Goal(Tch.HeadYaw, Mathf.RadToDeg(yaw));
        m.Goal(Tch.HeadPitch, Mathf.RadToDeg(Mathf.Clamp(Mathf.Atan2(d.Y, Mathf.Max(0.25f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z))), -0.95f, 0.4f)));
        m.LookAtPoint = GlobalPosition + look;

        Gait(g, speed, dt);
        m.Layer(Tch.Lean, 0.5f * Mathf.Sin(c * 1.6f));
        m.Position = g.Pos;
        m.Rotation = V(0f, g.Yaw, 0f);
        m.Apply(dt);
    }

    /// Chód z przebytej drogi, jak u Tutor.
    void Gait(Man g, float speed, float dt)
    {
        var m = g.M;
        bool moving = speed > 0.06f;
        g.Walk = MeshKit.Damp(g.Walk, moving ? Mathf.Clamp(speed / 1.1f, 0.4f, 1f) : 0f, 9f, dt);
        if (g.Walk < 0.004f) { g.Walk = 0f; return; }
        float cycle = 4f * m.LegLength * Mathf.Sin(Mathf.DegToRad(m.StepDeg)) * Mathf.Lerp(0.55f, 1f, g.Walk);
        g.Gait = (g.Gait + Mathf.Tau * dt * Mathf.Min(speed / cycle, 3.6f)) % Mathf.Tau;
        float k = g.Walk, sn = Mathf.Sin(g.Gait), cs = Mathf.Cos(g.Gait), swing = m.Swing * k * 18f;
        Leg(m, sn, cs, k, Tch.ThighR, Tch.KneeR, Tch.FootR);
        Leg(m, -sn, -cs, k, Tch.ThighL, Tch.KneeL, Tch.FootL);
        m.Layer(Tch.HipX, -0.02f * cs * m.Waddle * k);
        m.Layer(Tch.HipRoll, 1.6f * cs * m.Waddle * k);
        m.Layer(Tch.TorsoRoll, 2.2f * cs * m.Waddle * k);
        if (_act >= CloakAct.Lift) return;
        m.Layer(Tch.ArmRX, -swing * sn);
        m.Layer(Tch.ArmLX, swing * sn);
    }

    static void Leg(TeacherModel m, float sn, float cs, float walk, Tch t, Tch n, Tch f)
    {
        float knee = m.KneeDeg * walk;
        m.Layer(t, m.StepDeg * walk * sn + knee * 0.22f * Mathf.Max(0f, cs));
        m.Layer(n, 4f * walk + knee * Mathf.Max(0f, cs));
        m.Layer(f, sn > 0f ? 11f * sn * walk : 20f * sn * walk);
    }
}
