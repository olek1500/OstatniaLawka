using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Rekwizyty zakończenia z Guferem: butelka, kieliszki, pachołek i on sam.
public static class NightProps
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static Basis Rot(Vector3 axis, float deg) => new(axis, Mathf.DegToRad(deg));

    public const float BottleH = 0.290f, BottleR = 0.037f, ShotH = 0.058f, ShotR = 0.022f;
    static readonly Color Sleeve = new("c8703a");
    public static Color GuferSleeve => Sleeve;

    /// Butelka czystej. Początek układu pod dnem.
    public static Node3D Bottle(Node3D parent, string name = "Butelka")
    {
        var root = MeshKit.Pivot(parent, Vector3.Zero, name);
        _bottle ??= ShopItems.Lathe(new[]
        {
            (0f, 0f), (0.034f, 0f), (BottleR, 0.006f), (BottleR, 0.165f), (0.033f, 0.188f), (0.017f, 0.215f), (0.0135f, 0.235f), (0.0135f, 0.272f), (0f, 0.272f),
        }, 28);
        var glass = MeshKit.Add(root, _bottle, MeshKit.Mat(new Color(0.80f, 0.90f, 0.97f, 0.42f), 0.06f, 0f, 0.05f), Vector3.Zero);
        glass.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        MeshKit.Cyl(root, 0.0378f, 0.0378f, 0.078f, new Color("f4efe0"), V(0f, 0.095f, 0f), null, 28);
        MeshKit.Cyl(root, 0.0381f, 0.0381f, 0.014f, Palette.Red, V(0f, 0.123f, 0f), null, 28);
        MeshKit.Cyl(root, 0.0381f, 0.0381f, 0.006f, Palette.Red, V(0f, 0.062f, 0f), null, 28);
        MeshKit.Cyl(root, 0.0155f, 0.0155f, 0.026f, Palette.Red, V(0f, 0.277f, 0f), null, 16);
        foreach (float side in new[] { 0f, 180f })
        {
            var face = MeshKit.Pivot(root, V(0f, 0.093f, 0f));
            face.RotationDegrees = V(0f, side, 0f);
            ClassroomProps.Text(face, "CZYSTA", 0.024f, Palette.Ink, V(0f, 0f, 0.0392f), Vector3.Zero).DoubleSided = false;
        }
        return root;
    }

    static ArrayMesh? _bottle, _shot;

    /// Kieliszek z grubym dnem.
    public sealed class Shot
    {
        public readonly Node3D Root;
        readonly MeshInstance3D _drink;
        float _level = -1f;

        public Shot(Node3D parent, string name = "Kieliszek")
        {
            Root = MeshKit.Pivot(parent, Vector3.Zero, name);
            _shot ??= ShopItems.Lathe(new[] { (0f, 0f), (0.017f, 0f), (0.0175f, 0.004f), (ShotR, ShotH), (0.0205f, ShotH), (0.0160f, 0.013f), (0f, 0.012f) }, 24);
            MeshKit.Add(Root, _shot, MeshKit.Mat(new Color(0.90f, 0.95f, 1f, 0.34f), 0.06f, 0f, 0.06f), Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _drink = MeshKit.Add(Root, new CylinderMesh { TopRadius = 0.0195f, BottomRadius = 0.0162f, Height = 1f, RadialSegments = 20, Rings = 1 }, MeshKit.Mat(new Color(0.78f, 0.90f, 0.98f, 0.62f), 0.05f, 0f, 0.16f), Vector3.Zero);
            _drink.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            Level = 1f;
        }

        public float Level
        {
            get => _level;
            set
            {
                value = Mathf.Clamp(value, 0f, 1f);
                if (value == _level) return;
                _level = value;
                _drink.Visible = value > 0.03f;
                float h = Mathf.Max(0.001f, 0.036f * value);
                _drink.Scale = V(1f, h, 1f);
                _drink.Position = V(0f, 0.013f + 0.5f * h, 0f);
            }
        }
    }

    /// Pachołek drogowy. Początek układu pod podstawą.
    public static Node3D Cone(Node3D parent, string name = "Pacholek")
    {
        var root = MeshKit.Pivot(parent, Vector3.Zero, name);
        Color orange = new("f0662a"), white = new("f7f3ea");
        MeshKit.Box(root, V(0.300f, 0.026f, 0.300f), orange.Darkened(0.12f), V(0f, 0.013f, 0f));
        float R(float y) => Mathf.Lerp(0.122f, 0.024f, y / 0.40f);
        float at = 0.026f;
        foreach (var (h, c) in new[] { (0.09f, orange), (0.075f, white), (0.065f, orange), (0.055f, white), (0.115f, orange) })
        {
            MeshKit.Cyl(root, R(at + h - 0.026f), R(at - 0.026f), h, c, V(0f, at + 0.5f * h, 0f), null, 28);
            at += h;
        }
        return root;
    }

    // ================= zły vape =================

    /// Czarny vape z różkami i dwiema skośnymi diodami, które wyglądają jak oczy. Początek układu pod spodem, oczy patrzą w +Z.
    public sealed class EvilVape
    {
        public const float H = 0.112f, R = 0.019f, Tip = H + 0.030f;
        public readonly Node3D Root;
        readonly StandardMaterial3D _eyes = MeshKit.NewMat(new Color("ff2b1c"), 0.4f, 0f, 1f), _rim = MeshKit.NewMat(new Color("8a2bd8"), 0.4f, 0f, 1f);
        readonly OmniLight3D _light;
        readonly Node3D[] _lids = new Node3D[2];
        float _awake = -1f;

        public EvilVape(Node3D parent, string name = "ZlyVape")
        {
            Root = MeshKit.Pivot(parent, Vector3.Zero, name);
            Color shell = new("17141c"), horn = new("5b1420");
            MeshKit.Box(Root, V(0.044f, H - 0.008f, 0.026f), shell, V(0f, 0.5f * H, 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                MeshKit.Cyl(Root, 0.013f, 0.013f, H - 0.008f, shell, V(s * 0.022f, 0.5f * H, 0f), null, 16);
                // różki
                var h = MeshKit.Pivot(Root, V(s * 0.021f, H - 0.006f, 0f));
                h.RotationDegrees = V(0f, 0f, s * -24f);
                MeshKit.Cyl(h, 0.0052f, 0.0085f, 0.014f, horn, V(0f, 0.006f, 0f), null, 14);
                var top = MeshKit.Pivot(h, V(0f, 0.012f, 0f));
                top.RotationDegrees = V(0f, 0f, s * 38f);
                MeshKit.Cyl(top, 0.0006f, 0.0052f, 0.017f, horn.Lightened(0.12f), V(0f, 0.0075f, 0f), null, 14);
                // oko: skośna dioda pod powieką z obudowy
                var eye = MeshKit.Pivot(Root, V(s * 0.0125f, 0.080f, 0.0132f));
                eye.RotationDegrees = V(0f, 0f, s * 24f);
                MeshKit.Add(eye, new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 10 }, _eyes, Vector3.Zero).Scale = V(0.0165f, 0.0092f, 0.004f);
                _lids[s < 0f ? 0 : 1] = MeshKit.Box(eye, V(0.021f, 0.013f, 0.0050f), shell, V(0f, 0.0050f, 0.0004f));
            }
            // zębata kratka pod oczami
            for (int i = 0; i < 6; i++) MeshKit.Box(Root, V(0.0036f, 0.0036f, 0.002f), new Color("ece3d0"), V((i - 2.5f) * 0.0052f, 0.0605f + (i % 2) * 0.0024f, 0.0130f), V(0f, 0f, 45f));
            MeshKit.Add(Root, new BoxMesh { Size = V(0.058f, 0.0022f, 0.0272f) }, _rim, V(0f, 0.022f, 0f));
            MeshKit.Cyl(Root, 0.0068f, 0.0105f, 0.032f, new Color("0c0b0f"), V(0f, H + 0.012f, 0f), null, 18);
            Root.AddChild(_light = new OmniLight3D { Name = "Zar", Position = V(0f, 0.085f, 0.06f), LightColor = new Color("ff3a2a"), OmniRange = 0.42f, OmniAttenuation = 1.2f, LightEnergy = 0f, LightSpecular = 0.2f, ShadowEnabled = false });
            Awake = 0f;
        }

        /// 0 śpi (oczy zamknięte), 1 patrzy, powyżej 1 żarzy się przy zaciągnięciu.
        public float Awake
        {
            get => _awake;
            set
            {
                if (value == _awake) return;
                _awake = value;
                float open = Mathf.Clamp(value, 0f, 1f);
                for (int i = 0; i < 2; i++) _lids[i].Position = V(0f, Mathf.Lerp(0.0004f, 0.0082f, open), 0.0004f);
                _eyes.EmissionEnergyMultiplier = 0.4f + 2.6f * value;
                _rim.EmissionEnergyMultiplier = 0.3f + 2.2f * value;
                _light.LightEnergy = 0.20f * value;
            }
        }
    }

    // ================= Gufer =================

    /// Kolega spod baru: burza brązowych loków i pomarańczowa bluza. Postać zmyślona, nikogo nie udaje.
    public static StudentModel Gufer(Node3D parent)
    {
        var look = new StudentLook
        {
            Style = StudentHair.Curly, Skin = Palette.Skin[0], Hair = new Color("6b4226"), Top = Sleeve, Accent = new Color("f1ede2"), Trousers = new Color("39465e"),
            Wide = 0.98f, Tall = 1.05f, Brow = 1.25f,
        };
        var m = new StudentModel { Name = "Gufer" };
        parent.AddChild(m);
        m.Build(look);
        Bare(m);
        Curls(m.GetNode<Node3D>("Tulow/Glowa/Czaszka"), look.Hair);
        return m;
    }

    /// Bez plecaka.
    public static void Bare(StudentModel m) => m.GetNode<Node3D>("Plecak").Visible = false;

    /// Dłuższe loki: spadają na czoło i odstają po bokach.
    static void Curls(Node3D skull, Color hair)
    {
        var ball = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 16, Rings = 8 };
        var ring = new TorusMesh { InnerRadius = 0.011f, OuterRadius = 0.027f, Rings = 18, RingSegments = 9 };
        Color[] tone = { hair, hair.Lightened(0.09f), hair.Darkened(0.12f), hair.Lightened(0.04f) };
        // (kąt od czoła, wysokość od czubka) w stopniach
        for (int i = 0; i < 46; i++)
        {
            float phi = i * 137.508f, k = (i + 0.5f) / 46f, c = Mathf.Cos(Mathf.DegToRad(phi));
            float th = Mathf.DegToRad(Mathf.Lerp(4f, c > 0.45f ? 58f : c > -0.2f ? 92f : 112f, Mathf.Sqrt(k)));
            float p = Mathf.DegToRad(phi), push = 0.046f + 0.014f * Mathf.Sin(i * 5.3f), size = 0.060f + 0.018f * Mathf.Abs(Mathf.Sin(i * 3.7f));
            var n = V(Mathf.Sin(th) * Mathf.Sin(p), Mathf.Cos(th), -Mathf.Sin(th) * Mathf.Cos(p));
            var at = V(n.X * (0.108f + push), n.Y * (0.138f + push), n.Z * (0.120f + push));
            var b = MeshKit.Add(skull, ball, MeshKit.Mat(tone[i % 4], 0.72f), at);
            b.Scale = V(size, size * 0.90f, size);
            if (i % 2 == 0) continue;
            var curl = MeshKit.Add(skull, ring, MeshKit.Mat(tone[(i + 1) % 4], 0.62f), at + n * (0.45f * size));
            curl.Basis = Basis.LookingAt(n, Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up) * Rot(Vector3.Right, 62f + 30f * Mathf.Sin(i * 2.1f));
        }
        // grzywka: kilka loków nad brwiami
        for (int i = 0; i < 6; i++)
        {
            float x = (i - 2.5f) * 0.034f, y = 0.092f + 0.010f * Mathf.Sin(i * 2.6f), z = -0.128f + 1.6f * x * x;
            MeshKit.Add(skull, ball, MeshKit.Mat(tone[(i + 2) % 4], 0.72f), V(x, y, z)).Scale = V(0.046f, 0.050f, 0.040f);
            MeshKit.Add(skull, ring, MeshKit.Mat(tone[i % 4], 0.62f), V(x + 0.006f, y - 0.016f, z - 0.014f), V(78f, 20f * (i - 2.5f), 0f));
        }
    }

    /// Podkrążone oczy.
    public static void Bags(StudentModel m, Color skin)
    {
        var skull = m.GetNode<Node3D>("Tulow/Glowa/Czaszka");
        foreach (float s in new[] { -1f, 1f })
            MeshKit.Ball(skull, V(0.042f, 0.017f, 0.012f), skin.Lerp(new Color("6f5475"), 0.55f), V(s * 0.043f, -0.014f, -0.1085f), V(0f, s * -20f, s * 6f));
    }

    // ================= trzymanie =================

    /// Rzecz stojąca w garści: r to jej promień, grip wysokość chwytu. Kciuk jest po stronie góry. Oś dłoni jak w StudentModel i HandModel.
    public static Transform3D Held(float r, float grip)
    {
        var turn = new Basis(Vector3.Up, Vector3.Left, Vector3.Back);
        return new Transform3D(turn, V(0f, -0.014f - r, -0.046f) - turn * V(0f, grip, 0f));
    }

    /// Prawa dłoń postaci tak, żeby trzymana rzecz stała dnem w foot (układ postaci) z obrotem basis.
    public static void Hold(StudentModel m, Transform3D held, Vector3 foot, Basis basis, float fist)
    {
        var b = basis * held.Basis.Inverse();
        var e = b.GetEuler();
        m.HandR(foot - b * held.Origin, V(Mathf.RadToDeg(e.X), Mathf.RadToDeg(e.Y), Mathf.RadToDeg(e.Z)), fist);
    }

    /// Stoi luźno, ręce wzdłuż ciała.
    public static void Stand(StudentModel m)
    {
        m.Neutral();
        m.Pen = m.Props = false;
        m.Stand = 1f;
        m.Put(Ch.Lean, 2f);
        m.Put(Ch.LookPitch, 2f);
        m.HandL(V(-0.27f, 0.80f, -0.06f), V(-70f, 0f, 0f), 0.35f);
        m.HandR(V(0.27f, 0.80f, -0.06f), V(-70f, 0f, 0f), 0.35f);
    }

    /// Usta mówiącego: sylaby i słowa, open 0..1.
    public static float Lips(float c) => 0.08f + 0.55f * (0.5f + 0.5f * Mathf.Sin(c * 14.5f)) * (0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(c * 4.7f + 0.8f * Mathf.Sin(c * 2.3f))));
}
