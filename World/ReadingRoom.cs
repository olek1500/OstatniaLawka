using System;
using Godot;

namespace OstatniaLawka;

/// Czytelnia: regały, lada, katalog, ksero i książki, które da się zrzucić z regalika przy ławce.
/// Stoi w tej samej sali co zwykłe lekcje (ściany, okna, zegar i drzwi daje Classroom). Wymiary bierze z LibraryPlan.
public partial class ReadingRoom : Node3D, IModule
{
    /// Okładki. Pierwsze pięć to książki do rzucania.
    public static readonly Color[] Covers =
    {
        new("c8553d"), new("3d6f8e"), new("e0a63a"), new("5f7f56"), new("7d5a86"), new("8a4a36"), new("2f5d50"), new("b8738a"), new("33475b"), new("d8d2c2"), new("a9773c"),
    };
    static readonly Color Frame = Palette.WoodDark, Plank = Palette.Wood, Brass = new("c9a24a"), Shade = new("2f7a58"), Rug = new("8c3a35"), RugEdge = new("d2b27a");

    readonly Node3D[] _rack = new Node3D[LibraryState.MaxBooks], _loose = new Node3D[LibraryState.MaxBooks];
    readonly Vector3[] _spin = new Vector3[LibraryState.MaxBooks];
    readonly StandardMaterial3D _scanMat = MeshKit.NewMat(new Color("d8ffe9"), 0.4f, 0f, 1f), _ledMat = MeshKit.NewMat(new Color("5fd08a"), 0.4f, 0f, 1f);
    MeshInstance3D _scan = null!, _sheet = null!;
    OmniLight3D _scanLight = null!;
    bool _built, _copy;
    float _copyA, _copyT, _time;

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    public void Build()
    {
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;
        _built = true;
        var b = new ClassroomProps.Batch();
        var r = new Random(5);
        BuildShelves(b, r);
        BuildCounter(b, r);
        BuildCatalog(b);
        BuildCopier(b);
        BuildRack(b, r);
        BuildLamps(b);
        BuildRugs(b);
        b.Flush(this);
        for (int i = 0; i < _loose.Length; i++)
        {
            _loose[i] = BookNode(this, i);
            _spin[i] = V(5f + i, 7f - i * 1.3f, 4f + 0.7f * i);
        }
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        Visible = _built && cfg.Where == Place.Library;
        _copy = false;
        _copyA = _copyT = 0f;
        if (Visible) Pose(0f);
    }

    /// Ktoś kseruje: światło jeździ pod klapą, a ze środka wychodzą kartki.
    public void SetCopier(bool on) { _copy = on; if (on) _copyT = 0f; }

    public void Tick(float dt)
    {
        if (!Visible) return;
        _time += dt;
        Pose(dt);
    }

    void Pose(float dt)
    {
        var l = G.L;
        int gone = l.Lent - l.Books + (l.Raise > 0.42f ? 1 : 0);
        for (int i = 0; i < _rack.Length; i++) _rack[i].Visible = i < l.Lent && i >= gone;
        for (int i = 0; i < _loose.Length; i++)
        {
            ref var b = ref l.Loose[i];
            bool seen = b.Stage is BookStage.Flying or BookStage.Falling or BookStage.Lying;
            _loose[i].Visible = seen;
            if (!seen) continue;
            _loose[i].Position = b.Pos;
            float yaw = 0.7f + 2.1f * i;
            if (b.Stage == BookStage.Lying) _loose[i].Rotation = V(0f, yaw, 0f);
            else if (b.Stage == BookStage.Flying) _loose[i].Rotation = _spin[i] * b.T;
            else _loose[i].Rotation = V(_spin[i].X * b.Flight.Time, yaw, _spin[i].Z * b.Flight.Time) * V(1f - Mathf.Min(1f, b.T * 4f), 1f, 1f - Mathf.Min(1f, b.T * 4f));
        }

        _copyA = MeshKit.Damp(_copyA, _copy ? 1f : 0f, 6f, dt);
        _copyT += dt;
        float cycle = _copyT % 1.5f / 1.5f, go = cycle < 0.7f ? cycle / 0.7f : 1f - (cycle - 0.7f) / 0.3f;
        _scan.Position = V(Mathf.Lerp(-0.27f, 0.27f, go), 0.963f, 0.302f) ;
        _scanMat.EmissionEnergyMultiplier = 0.05f + 5f * _copyA;
        _ledMat.EmissionEnergyMultiplier = 0.5f + 2.5f * _copyA * (0.5f + 0.5f * Mathf.Sin(_time * 14f));
        _scanLight.Visible = _copyA > 0.02f;
        _scanLight.LightEnergy = 1.1f * _copyA * (0.6f + 0.4f * go);
        _sheet.Visible = _copyA > 0.3f;
        _sheet.Position = V(0.36f + 0.16f * Mathf.Min(1f, cycle * 1.6f), 0.60f, 0.02f);
    }

    /// Książka jak w ręku gracza: gruba okładka, papier i naklejka biblioteczna.
    static Node3D BookNode(Node3D parent, int i)
    {
        var n = MeshKit.Pivot(parent, Vector3.Zero, $"Ksiazka{i}");
        MeshKit.Box(n, V(0.150f, 0.040f, 0.208f), Covers[i], Vector3.Zero);
        MeshKit.Box(n, V(0.146f, 0.030f, 0.202f), Palette.Paper, V(0.005f, 0f, 0f));
        MeshKit.Box(n, V(0.080f, 0.0412f, 0.045f), Palette.Paper, V(-0.008f, 0f, -0.035f));
        return n;
    }

    // ---------- regały ----------

    /// Regał z książkami przodem do lokalnego +Z, środek podstawy w układzie b.Origin.
    static void Shelf(ClassroomProps.Batch b, float w, float h, float depth, int levels, Random r)
    {
        const float t = 0.03f;
        float R(float a, float c) => a + (float)r.NextDouble() * (c - a);
        b.Box(V(t, h, depth), Frame, V(-w * 0.5f + t * 0.5f, h * 0.5f, 0f));
        b.Box(V(t, h, depth), Frame, V(w * 0.5f - t * 0.5f, h * 0.5f, 0f));
        b.Box(V(w, 0.04f, depth + 0.03f), Frame, V(0f, h - 0.02f, 0f));
        b.Box(V(w, 0.09f, depth - 0.02f), Frame, V(0f, 0.045f, 0f));
        b.Box(V(w - t, h - 0.05f, 0.012f), Frame.Darkened(0.25f), V(0f, h * 0.5f, -depth * 0.5f + 0.008f), default, false);
        float step = (h - 0.13f) / levels;
        for (int k = 0; k < levels; k++)
        {
            float y = 0.09f + k * step;
            if (k > 0) b.Box(V(w - t, 0.022f, depth - 0.01f), Plank, V(0f, y - 0.011f, 0f), default, false);
            float x = -w * 0.5f + t + 0.012f, end = w * 0.5f - t - 0.02f, top = step - 0.05f;
            while (x < end - 0.05f)
            {
                double what = r.NextDouble();
                if (what < 0.035) { x += R(0.05f, 0.13f); continue; }                  // wypożyczone
                if (what < 0.07 && x < end - 0.24f)                                    // stosik na płask
                {
                    float up = 0f;
                    for (int j = r.Next(2, 5); j > 0 && up < top - 0.05f; j--)
                    {
                        float th = R(0.03f, 0.05f);
                        b.Box(V(0.2f, th, depth * 0.72f), Cover(r), V(x + 0.105f, y + up + th * 0.5f, 0.02f), V(0f, R(-6f, 6f), 0f), false);
                        up += th;
                    }
                    x += 0.225f;
                    continue;
                }
                float bw = R(0.028f, 0.058f), bh = Mathf.Min(top, R(0.68f, 1f) * top), bd = depth * R(0.62f, 0.8f);
                float lean = what > 0.96 ? -9f : 0f;
                var c = Cover(r);
                b.Box(V(bw, bh, bd), c, V(x + bw * 0.5f + (lean < 0f ? 0.02f : 0f), y + bh * 0.5f, depth * 0.5f - 0.035f - bd * 0.5f), V(0f, 0f, lean), false);
                if (r.Next(3) == 0 && lean == 0f)
                    b.Box(V(bw * 0.72f, 0.032f, 0.003f), r.Next(3) == 0 ? Brass : Palette.Paper, V(x + bw * 0.5f, y + bh * (r.Next(2) == 0 ? 0.24f : 0.74f), depth * 0.5f - 0.0345f), default, false);
                x += bw + (lean < 0f ? 0.055f : 0.003f);
            }
        }
    }

    static Color Cover(Random r)
    {
        var c = Covers[r.Next(Covers.Length)];
        return r.Next(3) == 0 ? c.Darkened(0.18f) : c;
    }

    void BuildShelves(ClassroomProps.Batch b, Random r)
    {
        const float half = LibraryPlan.ShelfHalf, w = LibraryPlan.ShelfX1 - LibraryPlan.ShelfX0, x = (LibraryPlan.ShelfX0 + LibraryPlan.ShelfX1) * 0.5f;
        string[] names = { "KRYMINAŁY\n(także indeksy)", "MATEMATYKA\n(nietknięta)", "NOWOŚCI\n1998" };
        for (int i = 0; i < LibraryPlan.ShelfZ.Length; i++)
        {
            float z = LibraryPlan.ShelfZ[i];
            for (int side = -1; side <= 1; side += 2)
                for (int k = -1; k <= 1; k += 2)
                {
                    b.At(V(x + k * w * 0.25f, 0f, z + side * half * 0.5f), side > 0 ? 0f : 180f);
                    Shelf(b, w * 0.5f, LibraryPlan.ShelfH, half, 5, r);
                }
            // szczyt od strony przejścia: tabliczka działu
            b.At(Vector3.Zero);
            b.Box(V(0.02f, LibraryPlan.ShelfH - 0.02f, 2f * half + 0.01f), Plank, V(LibraryPlan.ShelfX0 - 0.008f, LibraryPlan.ShelfH * 0.5f, z));
            b.Box(V(0.012f, 0.27f, 0.4f), Palette.Paper, V(LibraryPlan.ShelfX0 - 0.024f, 1.58f, z), default, false);
            b.Box(V(0.014f, 0.03f, 0.4f), Palette.Red, V(LibraryPlan.ShelfX0 - 0.025f, 1.70f, z), default, false);
            Sign(names[i], 0.066f, Palette.Ink, V(LibraryPlan.ShelfX0 - 0.034f, 1.565f, z), -90f);
            // kilka książek położonych na wierzchu
            for (int k = 0; k < 4; k++)
                ClassroomProps.Book(b, V(LibraryPlan.ShelfX0 + 0.3f + k * 0.5f, LibraryPlan.ShelfH, z + 0.05f * (k % 2)), 20f * k - 30f, Cover(r), 0.05f);
        }

        const float depth = 5f + LibraryPlan.WallZ;                              // regał za ladą, od okien po znak zakazu przy drzwiach
        float unit = (LibraryPlan.WallX1 - LibraryPlan.WallX0) / 5f;
        for (int i = 0; i < 5; i++)
        {
            b.At(V(LibraryPlan.WallX0 + unit * (i + 0.5f), 0f, -5f + depth * 0.5f + 0.004f));
            Shelf(b, unit, LibraryPlan.WallH, depth, 6, r);
        }
        // drabinka na szynie
        b.At(Vector3.Zero);
        b.Tube(V(LibraryPlan.WallX0, 2.18f, LibraryPlan.WallZ + 0.03f), V(LibraryPlan.WallX1, 2.18f, LibraryPlan.WallZ + 0.03f), 0.012f, Brass);
        const float lx = 2.12f;
        for (int s = -1; s <= 1; s += 2) b.Tube(V(lx + 0.19f * s, 0f, -4.30f), V(lx + 0.17f * s, 2.24f, -4.63f), 0.02f, Plank);
        for (int k = 1; k < 7; k++)
        {
            float y = 0.31f * k, z = Mathf.Lerp(-4.30f, -4.63f, y / 2.24f);
            b.Tube(V(lx - 0.18f, y, z), V(lx + 0.18f, y, z), 0.014f, Plank);
        }
    }

    void Sign(string text, float size, Color c, Vector3 at, float yaw)
    {
        var t = ClassroomProps.Text(this, text, size, c, at, V(0f, yaw, 0f));
        t.Shaded = true;
        t.DoubleSided = false;
        t.HorizontalAlignment = HorizontalAlignment.Center;
    }

    // ---------- lada ----------

    void BuildCounter(ClassroomProps.Batch b, Random r)
    {
        const float x = LibraryPlan.CounterX, h = LibraryPlan.CounterY, z0 = LibraryPlan.CounterZ0, z1 = LibraryPlan.CounterZ1;
        b.At(Vector3.Zero);
        b.Slab(-x - 0.04f, x + 0.04f, h - 0.045f, h, z0 - 0.03f, z1 + 0.04f, Frame);
        b.Slab(-x, x, 0.07f, h - 0.045f, z1 - 0.05f, z1, Plank);
        b.Slab(-x, x, 0f, 0.07f, z1 - 0.07f, z1 - 0.02f, Frame);
        b.Slab(-x, -x + 0.05f, 0f, h - 0.045f, z0, z1, Plank);
        b.Slab(x - 0.05f, x, 0f, h - 0.045f, z0, z1, Plank);
        b.Slab(-x + 0.05f, x - 0.05f, 0.45f, 0.48f, z0 + 0.05f, z1 - 0.05f, Plank);     // półka na zwroty
        for (int i = 0; i < 4; i++)                                                     // płyciny
        {
            float c = -x + (i + 0.5f) * x * 0.5f;
            b.Slab(c - 0.21f, c + 0.21f, 0.14f, h - 0.1f, z1, z1 + 0.014f, Frame.Lightened(0.08f));
            b.Slab(c - 0.17f, c + 0.17f, 0.18f, h - 0.14f, z1 + 0.012f, z1 + 0.02f, Plank);
        }
        // regulamin na froncie
        b.Slab(0.18f, 0.80f, 0.24f, 0.86f, z1 + 0.018f, z1 + 0.026f, Palette.Paper, false);
        Sign("CISZA", 0.17f, Palette.Red, V(0.49f, 0.70f, z1 + 0.03f), 0f);
        Sign("telefon: nie\nkanapka: nie\nszept: raczej nie", 0.062f, Palette.Ink, V(0.49f, 0.44f, z1 + 0.03f), 0f);

        // to, przy czym pracuje: karta, poduszka z tuszem, stosy książek po obu stronach
        float y = h + 0.001f;
        b.At(V(0.02f, y, -3.44f), 4f);
        b.Box(V(0.24f, 0.006f, 0.17f), Palette.Paper, V(0f, 0.003f, 0f), default, false);
        for (int i = 0; i < 4; i++) b.Box(V(0.18f, 0.001f, 0.003f), Palette.Sky, V(0f, 0.0065f, -0.05f + i * 0.03f), default, false);
        b.At(V(-0.23f, y, -3.41f), -8f);
        b.Box(V(0.14f, 0.018f, 0.1f), Palette.VapeTip, V(0f, 0.009f, 0f));
        b.Box(V(0.115f, 0.004f, 0.075f), new Color("5a3f96"), V(0f, 0.019f, 0f), default, false);
        for (int s = 0; s < 2; s++)
            for (int i = 0; i < 5 - 2 * s; i++)
                ClassroomProps.Book(b, V(s == 0 ? -0.50f : 0.62f, y + i * 0.046f, -3.22f), 9f * ((i * 5) % 4) - 14f, Cover(r), 0.046f);
        b.At(V(0.88f, y, -3.16f));                                                      // dzwonek „proszę nie dzwonić”
        b.Round(V(0.1f, 0.014f, 0.1f), Palette.WoodDark, V(0f, 0.007f, 0f));
        b.Ball(0.078f, Brass, V(0f, 0.022f, 0f));
        b.Round(V(0.014f, 0.03f, 0.014f), Palette.Ink, V(0f, 0.066f, 0f), default, false);
        Lamp(b, V(-0.80f, h, -3.18f), 0f, 1.25f);
        Glow(V(-0.80f, h + 0.42f, -3.10f), 3.1f, 0.75f);
        // krzesło, na którym nigdy nie siada
        ClassroomProps.Chair(b, V(-0.78f, 0f, -4.22f), 200f);
    }

    // ---------- katalog, globus ----------

    void BuildCatalog(ClassroomProps.Batch b)
    {
        var c = LibraryPlan.Catalog;
        b.At(c);
        b.Box(V(1.2f, 0.9f, 0.46f), Plank, V(0f, 0.53f, 0f));
        b.Box(V(1.26f, 0.035f, 0.52f), Frame, V(0f, 0.995f, 0f));
        b.Box(V(1.1f, 0.08f, 0.38f), Frame, V(0f, 0.04f, 0f));
        for (int col = 0; col < 6; col++)
            for (int row = 0; row < 5; row++)
            {
                float x = -0.485f + col * 0.194f, y = 0.19f + row * 0.17f;
                b.Box(V(0.176f, 0.15f, 0.016f), Frame.Lightened(0.12f), V(x, y, 0.232f), default, false);
                b.Box(V(0.09f, 0.038f, 0.006f), Palette.Paper, V(x, y + 0.03f, 0.243f), default, false);
                b.Ball(0.02f, Brass, V(x, y - 0.032f, 0.246f), false);
            }
        // jedna szufladka została wysunięta
        b.Box(V(0.17f, 0.14f, 0.24f), Frame.Lightened(0.12f), V(-0.097f, 0.53f, 0.34f));
        b.Box(V(0.14f, 0.012f, 0.2f), Palette.Paper, V(-0.097f, 0.603f, 0.34f), default, false);
        Sign("KATALOG", 0.1f, Palette.Paper, c + V(0f, 0.945f, 0.262f), 0f);
        ClassroomProps.Fern(b, c + V(-0.38f, 1.012f, 0f));

        // globus na pustym stoliku
        var g = V(Layout.DeskX[1] + 0.42f, Layout.DeskSize.Y, Layout.DeskZ[0] - 0.04f);
        b.At(g);
        b.Round(V(0.17f, 0.024f, 0.17f), Frame, V(0f, 0.012f, 0f));
        b.Tube(V(0f, 0.02f, 0f), V(0f, 0.09f, 0f), 0.012f, Brass);
        b.Ball(0.25f, new Color("5f93b0"), V(0f, 0.215f, 0f));
        b.Ball(0.17f, Covers[3], V(0.045f, 0.24f, 0.045f), false);
        b.Ball(0.12f, Covers[3], V(-0.066f, 0.19f, 0.035f), false);
        b.Ball(0.10f, Covers[2], V(0.02f, 0.155f, 0.06f), false);
        b.Tube(V(0.03f, 0.07f, 0f), V(-0.03f, 0.36f, 0f), 0.008f, Brass);
    }

    // ---------- ksero ----------

    void BuildCopier(ClassroomProps.Batch b)
    {
        var c = LibraryPlan.Copier;
        Color body = new("d9d6cb"), dark = new("4d5560");
        b.At(c);
        b.Box(V(0.68f, 0.56f, 0.58f), body, V(0f, 0.30f, 0f));
        b.Box(V(0.68f, 0.03f, 0.58f), dark, V(0f, 0.595f, 0f));
        b.Box(V(0.68f, 0.32f, 0.58f), body, V(0f, 0.77f, 0f));
        b.Box(V(0.64f, 0.022f, 0.01f), dark, V(0f, 0.44f, 0.291f), default, false);
        b.Box(V(0.64f, 0.022f, 0.01f), dark, V(0f, 0.24f, 0.291f), default, false);
        b.Box(V(0.66f, 0.035f, 0.56f), dark, V(0f, 0.962f, 0f));                // szczelina, w której jeździ światło
        b.Box(V(0.70f, 0.05f, 0.60f), body.Darkened(0.06f), V(0f, 1.005f, 0f));
        b.Box(V(0.22f, 0.012f, 0.1f), dark, V(0.2f, 0.88f, 0.31f), V(28f, 0f, 0f), false);
        b.Box(V(0.3f, 0.012f, 0.34f), dark, V(0.46f, 0.55f, 0.02f), V(0f, 0f, 10f));     // tacka
        for (int i = 0; i < 6; i++) b.Box(V(0.21f, 0.004f, 0.29f), Palette.Paper, V(-0.1f, 1.034f + 0.004f * i, 0.02f), V(0f, 5f * (i % 3) - 5f, 0f), false);
        b.Box(V(0.26f, 0.15f, 0.004f), Palette.Paper, V(-0.14f, 0.76f, 0.292f), V(0f, 0f, 2f), false);

        var n = MeshKit.Pivot(this, c, "Ksero");
        _scan = MeshKit.Add(n, new BoxMesh { Size = V(0.12f, 0.030f, 0.018f) }, _scanMat, V(0f, 0.963f, 0.302f));
        _scan.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        MeshKit.Add(n, new BoxMesh { Size = V(0.02f, 0.012f, 0.012f) }, _ledMat, V(0.26f, 0.915f, 0.30f));
        _sheet = MeshKit.Box(n, V(0.21f, 0.004f, 0.29f), Palette.Paper, V(0.4f, 0.6f, 0.02f));
        Sign("ksero 20 gr\n(nie działa)", 0.05f, Palette.Ink, c + V(-0.14f, 0.76f, 0.296f), 0f);
        _scanLight = new OmniLight3D { OmniRange = 2.6f, OmniAttenuation = 1f, LightColor = new Color("c9ffe2"), ShadowEnabled = false, LightVolumetricFogEnergy = 0.4f, Position = V(0f, 1.15f, 0.55f), Visible = false };
        n.AddChild(_scanLight);
    }

    // ---------- regalik gracza ----------

    void BuildRack(ClassroomProps.Batch b, Random r)
    {
        const float w = 0.62f, d = 0.24f, h = LibraryPlan.RackH - 0.20f;
        b.At(LibraryPlan.Rack, LibraryPlan.RackYaw);
        Shelf(b, w, h, d, 2, r);
        // podpórka i burta, żeby książki na wierzchu nie zjechały
        b.Box(V(w, 0.055f, 0.014f), Frame, V(0f, h + 0.027f, -d * 0.5f + 0.01f));
        for (int s = -1; s <= 1; s += 2) b.Box(V(0.014f, 0.14f, d - 0.04f), Brass, V(s * (w * 0.5f - 0.02f), h + 0.07f, 0f));
        var n = MeshKit.Pivot(this, LibraryPlan.Rack, "Regalik");
        n.RotationDegrees = V(0f, LibraryPlan.RackYaw, 0f);
        for (int i = 0; i < _rack.Length; i++)
        {
            _rack[i] = BookNode(n, i);
            _rack[i].Position = V(0.21f - 0.098f * i, h + 0.104f, 0.01f);
            _rack[i].RotationDegrees = V(90f, 0f, 90f - (i % 2 == 0 ? 3f : -4f));   // stoi grzbietem do gracza
        }
    }

    // ---------- lampki i chodniki ----------

    /// Zielona lampka z mosiężną nóżką.
    static void Lamp(ClassroomProps.Batch b, Vector3 at, float yaw, float k = 1f)
    {
        b.At(at, yaw);
        b.Round(V(0.11f, 0.018f, 0.09f) * k, Brass, V(0f, 0.009f, 0f) * k);
        b.Tube(V(0f, 0.01f, 0f) * k, V(0f, 0.27f, 0f) * k, 0.008f * k, Brass);
        b.Tube(b.TubeM, V(-0.105f, 0.285f, 0.01f) * k, V(0.105f, 0.285f, 0.01f) * k, 0.043f * k, MeshKit.Mat(Shade, 0.35f, 0f, 0.35f));
        b.Tube(b.TubeM, V(-0.09f, 0.262f, 0.014f) * k, V(0.09f, 0.262f, 0.014f) * k, 0.03f * k, MeshKit.Mat(new Color("fff0c2"), 0.5f, 0f, 1.6f), false);
    }

    void Glow(Vector3 at, float range, float energy)
        => AddChild(new OmniLight3D { Position = at, OmniRange = range, OmniAttenuation = 1.1f, LightEnergy = energy, LightColor = new Color("ffdf9e"), ShadowEnabled = false, LightVolumetricFogEnergy = 0.2f });

    void BuildLamps(ClassroomProps.Batch b)
    {
        foreach (var (c, k) in LibraryPlan.Seats)
        {
            if (k == 3) continue;
            float s = c == 0 ? -0.53f : 0.53f;
            var at = V(Layout.DeskX[c] + s, Layout.DeskSize.Y, Layout.DeskZ[k] - 0.15f);
            Lamp(b, at, 0f);
        }
        Glow(V(-3.03f, 1.15f, 0.95f), 2.2f, 0.45f);
        Glow(V(0.53f, 1.15f, 0.95f), 2.2f, 0.45f);
    }

    static void BuildRugs(ClassroomProps.Batch b)
    {
        b.At(Vector3.Zero);
        foreach (var (x0, x1, z0, z1) in new[] { (-1.62f, -0.90f, -2.1f, 4.75f), (0.88f, 1.60f, -2.1f, 4.75f), (-1.62f, 1.60f, -2.78f, -2.1f) })
            b.Slab(x0, x1, 0f, 0.007f, z0, z1, Rug, false);
        foreach (var (x0, x1, z0, z1) in new[]
        {
            (-1.58f, -1.54f, -2.74f, 4.71f), (-0.98f, -0.94f, -2.14f, 4.71f), (0.92f, 0.96f, -2.14f, 4.71f), (1.52f, 1.56f, -2.74f, 4.71f),
            (-1.58f, 1.56f, -2.74f, -2.70f), (-0.98f, 0.96f, -2.14f, -2.10f),
        }) b.Slab(x0, x1, 0f, 0.0095f, z0, z1, RugEdge, false);
    }
}
