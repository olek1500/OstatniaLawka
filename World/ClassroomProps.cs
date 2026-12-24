using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Rekwizyty i tekstury sali. Wszystko, co się powtarza, idzie przez Batch (MultiMesh na siatkę + materiał).
public static class ClassroomProps
{
    static readonly Color Cream = new("efe6d2"), Coffee = new("3a2417"), Terracotta = new("b5623e");
    static readonly Color Leaf = new("4f7d3e"), LeafDark = new("35602f"), Gold = new("c9a24a");

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// Zbiera klocki o wspólnej siatce i materiale, na końcu robi z nich MultiMesh.
    public sealed class Batch
    {
        readonly Dictionary<(Mesh mesh, Material mat, bool shadow), List<Transform3D>> _items = new();

        public readonly BoxMesh BoxM = new() { Size = Vector3.One };
        public readonly CylinderMesh TubeM = new() { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 10, Rings = 1 };
        public readonly CylinderMesh RoundM = new() { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 32, Rings = 1 };
        public readonly SphereMesh BallM = new() { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 10 };
        public readonly TorusMesh HandleM = new() { InnerRadius = 0.32f, OuterRadius = 0.5f, Rings = 18, RingSegments = 8 };
        public readonly QuadMesh QuadM = new() { Size = Vector2.One };
        public readonly PlaneMesh TopM = new() { Size = Vector2.One };

        /// Układ lokalny kolejnych klocków (np. krzesło, ławka).
        public Transform3D Origin = Transform3D.Identity;

        public Batch At(Vector3 pos, float yawDeg = 0f)
        {
            Origin = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), pos);
            return this;
        }

        public void Put(Mesh mesh, Material mat, Transform3D t, bool shadow = true)
        {
            var key = (mesh, mat, shadow);
            if (!_items.TryGetValue(key, out var list)) _items[key] = list = new List<Transform3D>();
            list.Add(Origin * t);
        }

        public void Box(Vector3 size, Color c, Vector3 pos, Vector3 rotDeg = default, bool shadow = true)
            => Put(BoxM, MeshKit.Mat(c), Xf(pos, size, rotDeg), shadow);

        public void Box(Vector3 size, Material m, Vector3 pos, Vector3 rotDeg = default, bool shadow = true)
            => Put(BoxM, m, Xf(pos, size, rotDeg), shadow);

        /// Prostopadłościan z zakresów współrzędnych.
        public void Slab(float x0, float x1, float y0, float y1, float z0, float z1, Color c, bool shadow = true)
            => Box(V(x1 - x0, y1 - y0, z1 - z0), c, V((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), default, shadow);

        /// Walec: size = (średnica, wysokość, średnica).
        public void Round(Vector3 size, Color c, Vector3 pos, Vector3 rotDeg = default, bool shadow = true)
            => Put(RoundM, MeshKit.Mat(c), Xf(pos, size, rotDeg), shadow);

        public void Ball(float d, Color c, Vector3 pos, bool shadow = true)
            => Put(BallM, MeshKit.Mat(c), Xf(pos, Vector3.One * d), shadow);

        public void Tube(Vector3 a, Vector3 b, float r, Color c, bool shadow = true)
            => Tube(TubeM, a, b, r, MeshKit.Mat(c, 0.5f, 0.2f), shadow);

        public void Tube(Mesh mesh, Vector3 a, Vector3 b, float r, Material m, bool shadow = true)
        {
            var d = b - a;
            float len = d.Length();
            if (len < 0.0001f) return;
            var y = d / len;
            var h = Mathf.Abs(y.Y) > 0.95f ? Vector3.Back : Vector3.Up;
            var x = h.Cross(y).Normalized();
            var z = x.Cross(y);
            var basis = new Basis(x, y, z) * Basis.FromScale(V(2f * r, len, 2f * r));
            Put(mesh, m, new Transform3D(basis, (a + b) * 0.5f), shadow);
        }

        public void Flush(Node3D parent)
        {
            foreach (var pair in _items)
            {
                var list = pair.Value;
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = pair.Key.mesh };
                mm.InstanceCount = list.Count;
                for (int i = 0; i < list.Count; i++) mm.SetInstanceTransform(i, list[i]);
                parent.AddChild(new MultiMeshInstance3D
                {
                    Multimesh = mm,
                    MaterialOverride = pair.Key.mat,
                    CastShadow = pair.Key.shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
            _items.Clear();
            Origin = Transform3D.Identity;
        }
    }

    public static Transform3D Xf(Vector3 pos, Vector3 size, Vector3 rotDeg = default)
    {
        var rot = Basis.FromEuler(V(Mathf.DegToRad(rotDeg.X), Mathf.DegToRad(rotDeg.Y), Mathf.DegToRad(rotDeg.Z)));
        return new Transform3D(rot * Basis.FromScale(size), pos);
    }

    // ---------- tekstury ----------

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xffffffu) / 16777215f;
        }
    }

    static float Noise(float x, float y, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Mathf.Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), fx);
        float b = Mathf.Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), fx);
        return Mathf.Lerp(a, b, fy);
    }

    static byte B(float v) => (byte)Mathf.Clamp(v * 255f, 0f, 255f);
    static int Mod(int a, int m) => ((a % m) + m) % m;

    static ImageTexture Tex(int w, int h, System.Func<int, int, Color> f)
    {
        var data = new byte[w * h * 3];
        int n = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = f(x, y);
                data[n++] = B(c.R);
                data[n++] = B(c.G);
                data[n++] = B(c.B);
            }
        var img = Image.CreateFromData(w, h, false, Image.Format.Rgb8, data);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    static StandardMaterial3D TexMat(Texture2D t, float rough) => new()
    {
        AlbedoTexture = t,
        Roughness = rough,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    /// Jodełka obrócona o 45 stopni, kafelkująca się bez szwu.
    public static StandardMaterial3D ParquetMaterial(float roomW, float roomL)
    {
        const int N = 1024, L = 5, Units = 20;      // klepka 1 x 5 jednostek, kafel = Units * sqrt(2) jednostek
        const float Plank = 0.07f;                  // szerokość klepki w metrach
        var tex = Tex(N, N, (px, py) =>
        {
            float a = (px + 0.5f) / N * Units, b = (py + 0.5f) / N * Units;
            float x = a + b, y = a - b;
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float fx = x - i, fy = y - j;
            int k = Mod(i - j, 2 * L);
            int ai, aj, o;
            float along, across;
            if (k < L) { ai = i - k; aj = j; o = 0; along = k + fx; across = fy; }
            else { ai = i; aj = j - (2 * L - 1 - k); o = 1; along = (2 * L - 1 - k) + fy; across = fx; }
            int s = Mod(ai + aj, 2 * Units), d = Mod(ai - aj, 2 * Units);
            float h1 = Hash(s, d, 11 + o), h2 = Hash(s, d, 23 + o);
            var c = Palette.FloorDark.Lerp(Palette.Floor, 0.35f + 0.65f * h1);
            float grain = 0.88f + 0.14f * Noise(across * 7f + h1 * 90f, along * 0.9f + h2 * 90f, 3)
                                + 0.08f * Noise(across * 24f + h2 * 70f, along * 1.7f + h1 * 70f, 5);
            float edge = Mathf.Min(Mathf.Min(across, 1f - across), Mathf.Min(along, L - along));
            float gap = Mathf.Clamp(edge / 0.05f, 0f, 1f);
            return c * (grain * (0.55f + 0.45f * gap));
        });
        var m = TexMat(tex, 0.48f);
        float tile = Units * Mathf.Sqrt(2f) * Plank;
        m.Uv1Scale = V(roomW / tile, roomL / tile, 1f);
        return m;
    }

    /// Blat: słoje wzdłuż X i kilka rys.
    public static StandardMaterial3D DeskTopMaterial()
    {
        var tex = Tex(768, 296, (px, py) =>
        {
            float x = px / 768f, y = py / 296f;
            float bend = Noise(x * 2.2f, y * 2f, 41) * 2.6f;
            float ring = 0.5f + 0.5f * Mathf.Sin((y * 9f + bend) * 6.2832f);
            float fine = Noise(x * 9f, y * 130f, 43);
            float v = 0.86f + 0.09f * ring + 0.12f * fine;
            float scratch = Noise(x * 5f + y * 60f, y * 2f - x * 3f, 47);
            if (scratch > 0.955f) v *= 1.07f;
            return Palette.Wood * v;
        });
        return TexMat(tex, 0.55f);
    }

    /// Zielona tablica z rozmazanym pyłem po gąbce.
    public static StandardMaterial3D BoardMaterial()
    {
        var tex = Tex(768, 228, (px, py) =>
        {
            float x = px / 768f * 4.4f, y = py / 228f * 1.3f;
            float sweep = Noise(x * 1.1f + y * 1.6f, y * 5.5f - x * 1.2f, 61);
            float dust = Noise(x * 14f, y * 14f, 67);
            float a = 0.02f + 0.10f * sweep * sweep + 0.025f * dust;
            return Palette.Board.Lerp(Palette.Chalk, a);
        });
        return TexMat(tex, 0.95f);
    }

    // ---------- meble ----------

    /// Ławka: środek blatu w (x, z). Panel z przodu dostają wszystkie poza ławką gracza (spod niej trzeba coś widzieć).
    public static void Desk(Batch b, float x, float z, Material top, bool flip, bool frontPanel)
    {
        var s = Layout.DeskSize;
        const float th = 0.032f;
        b.At(V(x, 0f, z));
        b.Box(V(s.X, th, s.Z), Palette.Wood, V(0f, s.Y - th * 0.5f - 0.001f, 0f));
        b.Put(b.TopM, top, Xf(V(0f, s.Y, 0f), V(s.X, 1f, s.Z), V(0f, flip ? 180f : 0f, 0f)), false);
        b.Tube(V(-s.X * 0.5f, s.Y - th * 0.5f, s.Z * 0.5f), V(s.X * 0.5f, s.Y - th * 0.5f, s.Z * 0.5f), th * 0.5f, Palette.WoodDark);
        b.Tube(V(-s.X * 0.5f, s.Y - th * 0.5f, -s.Z * 0.5f), V(s.X * 0.5f, s.Y - th * 0.5f, -s.Z * 0.5f), th * 0.5f, Palette.WoodDark);
        b.Box(V(1.06f, 0.014f, 0.32f), Palette.WoodDark, V(0f, s.Y - 0.14f, -0.04f));
        if (frontPanel) b.Box(V(1.08f, 0.27f, 0.014f), Palette.Wood, V(0f, 0.5f, -0.2f));
        for (int i = -1; i <= 1; i += 2)
        {
            float lx = i * 0.56f;
            b.Tube(V(lx, 0.02f, -0.19f), V(lx, s.Y - th, -0.19f), 0.014f, Palette.Metal);
            b.Tube(V(lx, 0.02f, 0.17f), V(lx, s.Y - th, 0.17f), 0.014f, Palette.Metal);
            b.Tube(V(lx, 0.016f, -0.23f), V(lx, 0.016f, 0.23f), 0.015f, Palette.Metal);
            b.Tube(V(lx, s.Y - 0.05f, -0.22f), V(lx, s.Y - 0.05f, 0.22f), 0.012f, Palette.Metal);
        }
        b.Tube(V(-0.56f, 0.2f, -0.19f), V(0.56f, 0.2f, -0.19f), 0.012f, Palette.Metal);
    }

    /// Krzesło, siedzisko na 0.45 m, oparcie od strony +Z.
    public static void Chair(Batch b, Vector3 pos, float yawDeg)
    {
        b.At(pos, yawDeg);
        b.Box(V(0.40f, 0.02f, 0.37f), Palette.Wood, V(0f, 0.44f, 0f));
        b.Tube(V(-0.2f, 0.437f, -0.185f), V(0.2f, 0.437f, -0.185f), 0.012f, Palette.Wood);
        b.Box(V(0.40f, 0.19f, 0.018f), Palette.Wood, V(0f, 0.79f, 0.205f), V(8f, 0f, 0f));
        for (int i = -1; i <= 1; i += 2)
        {
            b.Tube(V(i * 0.19f, 0f, -0.18f), V(i * 0.17f, 0.43f, -0.15f), 0.012f, Palette.Metal);
            b.Tube(V(i * 0.19f, 0f, 0.21f), V(i * 0.17f, 0.45f, 0.17f), 0.012f, Palette.Metal);
            b.Tube(V(i * 0.17f, 0.45f, 0.17f), V(i * 0.17f, 0.87f, 0.228f), 0.012f, Palette.Metal);
            b.Tube(V(i * 0.18f, 0.43f, -0.15f), V(i * 0.18f, 0.43f, 0.17f), 0.011f, Palette.Metal);
        }
    }

    public static void Mug(Batch b, Vector3 p, Color c, float yawDeg = 0f)
    {
        b.At(p, yawDeg);
        b.Round(V(0.078f, 0.09f, 0.078f), c, V(0f, 0.045f, 0f));
        b.Round(V(0.066f, 0.003f, 0.066f), Coffee, V(0f, 0.0905f, 0f), default, false);
        b.Put(b.HandleM, MeshKit.Mat(c), Xf(V(0.045f, 0.047f, 0f), Vector3.One * 0.062f, V(90f, 0f, 0f)));
    }

    public static void OpenNotebook(Batch b, Vector3 p, float yawDeg, Color cover)
    {
        b.At(p, yawDeg);
        b.Box(V(0.31f, 0.004f, 0.215f), cover, V(0f, 0.002f, 0f));
        b.Box(V(0.148f, 0.007f, 0.205f), Palette.Paper, V(-0.076f, 0.0075f, 0f), V(0f, 0f, 1.6f));
        b.Box(V(0.148f, 0.007f, 0.205f), Palette.Paper, V(0.076f, 0.0075f, 0f), V(0f, 0f, -1.6f));
        for (int i = 0; i < 5; i++)
            b.Box(V(0.09f + 0.02f * (i % 2), 0.0008f, 0.003f), Palette.Ink, V(-0.076f, 0.0116f, -0.07f + i * 0.028f), V(0f, 0f, 1.6f), false);
    }

    public static void Book(Batch b, Vector3 p, float yawDeg, Color c, float thick = 0.03f)
    {
        b.At(p, yawDeg);
        b.Box(V(0.16f, thick, 0.22f), c, V(0f, thick * 0.5f, 0f));
        b.Box(V(0.156f, thick * 0.72f, 0.214f), Palette.Paper, V(0.004f, thick * 0.5f, 0.005f), default, false);
    }

    public static void Pen(Batch b, Vector3 p, float yawDeg, Color c)
    {
        b.At(p, yawDeg);
        b.Tube(V(0f, 0.005f, -0.06f), V(0f, 0.005f, 0.06f), 0.0048f, c);
        b.Tube(V(0f, 0.005f, -0.072f), V(0f, 0.005f, -0.06f), 0.0025f, Palette.Ink, false);
    }

    public static void PencilCase(Batch b, Vector3 p, float yawDeg, Color c)
    {
        b.At(p, yawDeg);
        b.Tube(V(-0.09f, 0.03f, 0f), V(0.09f, 0.03f, 0f), 0.03f, c);
        b.Box(V(0.17f, 0.004f, 0.006f), Gold, V(0f, 0.0595f, 0f), default, false);
    }

    /// Drobiazgi na zwykłej ławce, po stronie tablicy, żeby nie wchodziły w ręce studentów.
    public static void DeskClutter(Batch b, float x, float z, bool occupied, System.Random r)
    {
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        Color C() => Palette.Clothes[r.Next(Palette.Clothes.Length)];
        float y = Layout.DeskSize.Y + 0.001f;
        int side = r.Next(2) == 0 ? -1 : 1;
        // Studenci mają własne zeszyty i długopisy (Students.cs).
        if (!occupied && r.NextDouble() < 0.8) OpenNotebook(b, V(x + R(-0.06f, 0.06f), y, z - 0.03f), R(-8f, 8f), C());
        if (!occupied && r.NextDouble() < 0.7) Pen(b, V(x + side * 0.24f, y, z + R(-0.06f, 0.04f)), R(-40f, 40f), C());
        switch (r.Next(4))
        {
            case 0: Mug(b, V(x - side * 0.44f, y, z - 0.12f), C(), R(0f, 360f)); break;
            case 1:
                Book(b, V(x + side * 0.45f, y, z - 0.08f), R(-12f, 12f), C(), 0.035f);
                Book(b, V(x + side * 0.45f, y + 0.035f, z - 0.08f), R(-20f, 20f), C(), 0.022f);
                break;
            case 2: PencilCase(b, V(x + side * 0.43f, y, z - 0.13f), R(-15f, 15f), C()); break;
            default: Book(b, V(x - side * 0.46f, y, z - 0.07f), R(-15f, 15f), C()); break;
        }
    }

    /// Bazgroły i drobiazgi na ławce gracza. Środek blatu przy kamerze zostaje pusty.
    public static void PlayerDeskDetails(Batch b, Node3D parent)
    {
        var d = Layout.PlayerDesk;
        float y = d.Y + 0.001f;
        Book(b, V(d.X - 0.5f, y, d.Z - 0.13f), 9f, Palette.Clothes[1], 0.035f);
        Book(b, V(d.X - 0.49f, y + 0.035f, d.Z - 0.13f), -6f, Palette.Clothes[2], 0.022f);
        Mug(b, V(d.X + 0.53f, y, d.Z - 0.15f), Palette.Clothes[0], 25f);

        var ink = new Color("4a2a14") { A = 0.85f };
        Carve(parent, "NUDA", 0.055f, V(d.X - 0.51f, y + 0.001f, d.Z + 0.1f), 14f, ink);
        Carve(parent, "sesja = ∞", 0.034f, V(d.X + 0.5f, y + 0.001f, d.Z + 0.03f), -9f, ink);
        Carve(parent, "tu spał student", 0.03f, V(d.X + 0.06f, y + 0.001f, d.Z - 0.19f), 2f, ink);
        Carve(parent, "2+2=5±ε", 0.028f, V(d.X + 0.49f, y + 0.001f, d.Z + 0.14f), 6f, ink);
        // kreski: ile zajęć już przetrwał
        b.At(V(d.X - 0.27f, y, d.Z - 0.19f), 5f);
        for (int i = 0; i < 4; i++) b.Box(V(0.003f, 0.0012f, 0.034f), ink, V(i * 0.011f, 0f, 0f), V(0f, 6f - i * 3f, 0f), false);
        b.Box(V(0.003f, 0.0012f, 0.058f), ink, V(0.0165f, 0.0004f, 0f), V(0f, 58f, 0f), false);
    }

    static void Carve(Node3D parent, string text, float h, Vector3 pos, float yawDeg, Color c)
    {
        var l = Text(parent, text, h, c, pos, V(-90f, yawDeg, 0f));
        l.Shaded = true;
    }

    /// Płaski napis 3D. height to rozmiar czcionki w metrach.
    public static Label3D Text(Node3D parent, string text, float height, Color c, Vector3 pos, Vector3 rotDeg)
    {
        const int fs = 48;
        var l = new Label3D
        {
            Text = text,
            FontSize = fs,
            PixelSize = height / fs,
            Modulate = c,
            OutlineSize = 0,
            Position = pos,
            RotationDegrees = rotDeg,
        };
        parent.AddChild(l);
        return l;
    }

    /// Biurko prowadzącego z papierami, jabłkiem i kubkiem.
    public static void TeacherDesk(Batch b, Material top)
    {
        var d = Layout.TeacherDesk;
        const float w = 1.5f, dep = 0.7f, th = 0.04f;
        b.At(V(d.X, 0f, d.Z));
        b.Box(V(w, th, dep), Palette.WoodDark, V(0f, d.Y - th * 0.5f - 0.001f, 0f));
        b.Put(b.TopM, top, Xf(V(0f, d.Y, 0f), V(w - 0.03f, 1f, dep - 0.03f)), false);
        b.Box(V(0.035f, d.Y - th, dep - 0.08f), Palette.Wood, V(-w * 0.5f + 0.05f, (d.Y - th) * 0.5f, 0f));
        b.Box(V(0.035f, d.Y - th, dep - 0.08f), Palette.Wood, V(w * 0.5f - 0.05f, (d.Y - th) * 0.5f, 0f));
        b.Box(V(w - 0.12f, 0.5f, 0.02f), Palette.Wood, V(0f, 0.46f, dep * 0.5f - 0.08f));   // osłona od strony sali
        b.Box(V(0.4f, 0.55f, dep - 0.12f), Palette.Wood, V(w * 0.5f - 0.27f, 0.43f, -0.01f)); // kontenerek
        for (int i = 0; i < 3; i++)
        {
            b.Box(V(0.36f, 0.16f, 0.012f), Palette.WoodDark, V(w * 0.5f - 0.27f, 0.25f + i * 0.18f, -dep * 0.5f + 0.05f));
            b.Box(V(0.1f, 0.014f, 0.02f), Palette.MetalLight, V(w * 0.5f - 0.27f, 0.25f + i * 0.18f, -dep * 0.5f + 0.036f));
        }

        float y = d.Y + 0.001f;
        for (int i = 0; i < 9; i++)
        {
            b.At(V(d.X - 0.34f, y + i * 0.005f, d.Z + 0.03f), ((i * 47) % 19) - 9f);
            b.Box(V(0.21f, 0.004f, 0.297f), i % 4 == 2 ? Cream : Palette.Paper, V(0f, 0.002f, 0f));
        }
        b.At(V(d.X + 0.02f, y, d.Z + 0.1f), 24f);
        b.Box(V(0.21f, 0.003f, 0.297f), Palette.Paper, V(0f, 0.0015f, 0f));
        for (int i = 0; i < 3; i++) b.Box(V(0.13f, 0.0008f, 0.004f), Palette.Red, V(-0.01f, 0.0034f, -0.09f + i * 0.05f), V(0f, i * 3f, 0f), false);
        Pen(b, V(d.X + 0.17f, y, d.Z + 0.05f), -35f, Palette.Red);
        Mug(b, V(d.X + 0.58f, y, d.Z - 0.05f), Palette.Clothes[1], 40f);

        // jabłko
        b.At(V(d.X + 0.36f, y, d.Z + 0.16f));
        b.Ball(0.085f, Palette.Red, V(0f, 0.04f, 0f));
        b.Tube(V(0f, 0.076f, 0f), V(0.008f, 0.102f, 0f), 0.0035f, Palette.WoodDark);
        b.Box(V(0.035f, 0.003f, 0.016f), Leaf, V(0.026f, 0.1f, 0f), V(0f, 15f, 24f));
    }

    /// Żeberkowy kaloryfer pod oknem, wzdłuż ściany x = -4.
    public static void Radiator(Batch b, Mesh rib, float zc, float width)
    {
        var paint = new Color("e6dfcc");
        var m = MeshKit.Mat(paint, 0.45f);
        b.At(V(-3.88f, 0f, zc));
        int n = Mathf.RoundToInt(width / 0.085f);
        for (int i = 0; i < n; i++)
        {
            float z = (i - (n - 1) * 0.5f) * 0.085f;
            b.Put(rib, m, new Transform3D(Basis.Identity, V(-0.04f, 0.45f, z)));
            b.Put(rib, m, new Transform3D(Basis.Identity, V(0.04f, 0.45f, z)));
        }
        float e = n * 0.5f * 0.085f;
        b.Tube(V(0f, 0.2f, -e), V(0f, 0.2f, e), 0.026f, paint);
        b.Tube(V(0f, 0.7f, -e), V(0f, 0.7f, e + 0.06f), 0.026f, paint);
        b.Tube(V(0f, 0f, -e + 0.1f), V(0f, 0.2f, -e + 0.1f), 0.018f, paint);
        b.Tube(V(0f, 0f, e - 0.1f), V(0f, 0.2f, e - 0.1f), 0.018f, paint);
        b.Tube(V(0f, 0.7f, e + 0.06f), V(0f, 0.7f, e + 0.11f), 0.032f, Palette.Red);
    }

    public static CapsuleMesh RadiatorRib() => new() { Radius = 0.035f, Height = 0.6f, RadialSegments = 10, Rings = 3 };

    public static void Fern(Batch b, Vector3 p)
    {
        b.At(p);
        var pot = new CylinderMesh { TopRadius = 0.105f, BottomRadius = 0.075f, Height = 0.15f, RadialSegments = 20, Rings = 1 };
        b.Put(pot, MeshKit.Mat(Terracotta), new Transform3D(Basis.Identity, V(0f, 0.075f, 0f)));
        b.Round(V(0.225f, 0.028f, 0.225f), Terracotta, V(0f, 0.146f, 0f));
        b.Round(V(0.19f, 0.004f, 0.19f), Coffee, V(0f, 0.161f, 0f), default, false);
        const int fronds = 17, segs = 6;
        for (int f = 0; f < fronds; f++)
        {
            float yaw = f * 137.5f;
            float reach = 0.75f + 0.25f * Mathf.Sin(f * 2.3f);
            b.At(p + V(0f, 0.155f, 0f), yaw);
            float pitch = 78f - (f % 3) * 14f;          // start prawie w górę, potem opada
            var at = Vector3.Zero;
            for (int s = 0; s < segs; s++)
            {
                float rad = Mathf.DegToRad(pitch);
                float len = 0.055f * reach;
                var dir = V(0f, Mathf.Sin(rad), Mathf.Cos(rad));
                var mid = at + dir * (len * 0.5f);
                float w = 0.052f * Mathf.Sin((s + 0.9f) / (segs + 0.4f) * Mathf.Pi);
                b.Box(V(w, 0.004f, len * 0.86f), (f + s) % 3 == 0 ? LeafDark : Leaf, mid, V(-pitch, 0f, 0f));
                at += dir * len;
                pitch -= 24f;
            }
        }
    }

    public static void Cactus(Batch b, Vector3 p)
    {
        b.At(p, 90f);
        var pot = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.052f, Height = 0.1f, RadialSegments = 18, Rings = 1 };
        var body = new CapsuleMesh { Radius = 0.045f, Height = 0.22f, RadialSegments = 14, Rings = 5 };
        var arm = new CapsuleMesh { Radius = 0.021f, Height = 0.09f, RadialSegments = 10, Rings = 4 };
        var green = MeshKit.Mat(new Color("5f8f56"));
        b.Put(pot, MeshKit.Mat(Palette.Clothes[1]), new Transform3D(Basis.Identity, V(0f, 0.05f, 0f)));
        b.Put(body, green, new Transform3D(Basis.Identity, V(0f, 0.19f, 0f)));
        b.Put(arm, green, new Transform3D(Basis.Identity, V(0.078f, 0.225f, 0f)));
        b.Tube(b.TubeM, V(0.03f, 0.19f, 0f), V(0.08f, 0.195f, 0f), 0.018f, green);
        b.Put(arm, green, new Transform3D(Basis.Identity, V(-0.074f, 0.19f, 0f)));
        b.Tube(b.TubeM, V(-0.03f, 0.158f, 0f), V(-0.076f, 0.162f, 0f), 0.018f, green);
        b.Ball(0.034f, Palette.Red, V(0.008f, 0.305f, 0f));
        for (int i = 0; i < 18; i++)
        {
            float a = i * 2.4f, h = 0.12f + (i % 6) * 0.028f;
            b.Box(V(0.003f, 0.003f, 0.014f), Palette.Paper, V(Mathf.Sin(a) * 0.048f, h, Mathf.Cos(a) * 0.048f), V(0f, Mathf.RadToDeg(a), 0f), false);
        }
    }

    /// Szafa i plansza dydaktyczna z tyłu sali.
    public static void BackWall(Batch b, Node3D parent)
    {
        b.At(V(2.85f, 0f, 4.72f), 180f);               // lokalne +Z patrzy na salę
        b.Box(V(1.5f, 2.05f, 0.5f), Palette.Wood, V(0f, 1.08f, 0f));
        b.Box(V(1.56f, 0.05f, 0.55f), Palette.WoodDark, V(0f, 2.12f, 0f));
        b.Box(V(1.54f, 0.08f, 0.53f), Palette.WoodDark, V(0f, 0.04f, 0f));
        for (int i = -1; i <= 1; i += 2)
        {
            b.Box(V(0.7f, 1.88f, 0.018f), new Color("b97b40"), V(i * 0.365f, 1.09f, 0.256f));
            b.Box(V(0.56f, 1.7f, 0.01f), Palette.Wood, V(i * 0.365f, 1.09f, 0.268f));
            b.Ball(0.035f, Gold, V(i * 0.055f, 1.05f, 0.285f));
        }
        b.Box(V(0.5f, 0.26f, 0.36f), new Color("b08b5c"), V(-0.35f, 2.275f, 0f), V(0f, 7f, 0f));
        b.Box(V(0.42f, 0.2f, 0.32f), new Color("9d7a50"), V(0.3f, 2.245f, 0.02f), V(0f, -11f, 0f));

        // układ okresowy
        var c = V(-0.2f, 1.88f, 4.985f);
        b.At(c, 180f);
        b.Box(V(1.7f, 1.0f, 0.008f), Palette.Paper, Vector3.Zero);
        b.Tube(V(-0.88f, 0.51f, 0.01f), V(0.88f, 0.51f, 0.01f), 0.017f, Palette.WoodDark);
        b.Tube(V(-0.88f, -0.51f, 0.01f), V(0.88f, -0.51f, 0.01f), 0.017f, Palette.WoodDark);
        b.Tube(V(-0.4f, 0.51f, 0f), V(0f, 0.72f, 0f), 0.003f, Palette.Ink);
        b.Tube(V(0.4f, 0.51f, 0f), V(0f, 0.72f, 0f), 0.003f, Palette.Ink);
        string[] rows =
        {
            "a................e", "ab..........cccdde", "ab..........cccdde", "abffffffffffccccde",
            "abffffffffffccccde", "abffffffffffccccde", "abffffffffffccccde", "..................", "...gggggggggggggg.", "...gggggggggggggg.",
        };
        for (int r = 0; r < rows.Length; r++)
            for (int k = 0; k < rows[r].Length; k++)
            {
                Color? col = rows[r][k] switch
                {
                    'a' => Palette.Clothes[0], 'b' => Palette.Clothes[2], 'c' => Palette.Clothes[3], 'd' => Palette.Clothes[1],
                    'e' => Palette.Clothes[4], 'f' => new Color("d9b98a"), 'g' => Palette.Clothes[7], _ => null,
                };
                if (col is { } cc) b.Box(V(0.078f, 0.066f, 0.004f), cc, V((k - 8.5f) * 0.088f, 0.27f - r * 0.076f, 0.005f), default, false);
            }
        Text(parent, "UKŁAD OKRESOWY", 0.1f, Palette.Ink, c + V(0f, 0.39f, -0.008f), V(0f, 180f, 0f));
    }

    /// Drzwi na ścianie x = +4 i tablica wyjścia nad nimi.
    public static void Door(Batch b, Node3D parent, float zc)
    {
        const float x = 4f, hw = 0.47f, top = 2.05f;
        b.At(Vector3.Zero);
        b.Slab(x - 0.05f, x + 0.01f, 0f, top + 0.09f, zc - hw - 0.09f, zc - hw, Cream);
        b.Slab(x - 0.05f, x + 0.01f, 0f, top + 0.09f, zc + hw, zc + hw + 0.09f, Cream);
        b.Slab(x - 0.05f, x + 0.01f, top, top + 0.09f, zc - hw, zc + hw, Cream);
        b.Slab(x - 0.025f, x + 0.01f, 0.01f, top, zc - hw, zc + hw, new Color("96683c"));
        b.Slab(x - 0.034f, x, 0.2f, 0.95f, zc - hw + 0.13f, zc + hw - 0.13f, new Color("a87746"));
        b.Slab(x - 0.034f, x, 1.1f, 1.88f, zc - hw + 0.13f, zc + hw - 0.13f, new Color("a87746"));
        b.Box(V(0.012f, 0.2f, 0.045f), Palette.MetalLight, V(x - 0.032f, 1.03f, zc + hw - 0.07f));
        b.Tube(V(x - 0.07f, 1.05f, zc + hw - 0.07f), V(x - 0.07f, 1.05f, zc + hw - 0.19f), 0.011f, Palette.MetalLight);
        b.Tube(V(x - 0.03f, 1.05f, zc + hw - 0.07f), V(x - 0.07f, 1.05f, zc + hw - 0.07f), 0.01f, Palette.MetalLight);
        b.Box(V(0.05f, 0.17f, 0.46f), MeshKit.Mat(new Color("2f8f5b"), 0.6f, 0f, 0.7f), V(x - 0.03f, 2.34f, zc), default, false);
        Text(parent, "WYJŚCIE", 0.11f, Palette.Paper, V(x - 0.057f, 2.34f, zc), V(0f, -90f, 0f));
    }

    /// Znak, o który tu wszystkim chodzi.
    public static void NoSmokingSign(Batch b, Vector3 p)
    {
        b.At(p);
        var ring = new TorusMesh { InnerRadius = 0.155f, OuterRadius = 0.2f, Rings = 36, RingSegments = 10 };
        b.Round(V(0.38f, 0.012f, 0.38f), Palette.Paper, V(0f, 0f, 0.006f), V(90f, 0f, 0f));
        b.Box(V(0.2f, 0.036f, 0.012f), Palette.Ink, V(-0.012f, -0.012f, 0.014f), default, false);
        b.Box(V(0.032f, 0.036f, 0.013f), new Color("e08a2f"), V(0.106f, -0.012f, 0.014f), default, false);
        b.Box(V(0.012f, 0.05f, 0.012f), Palette.Ink, V(0.1f, 0.045f, 0.014f), V(0f, 0f, 18f), false);
        b.Box(V(0.012f, 0.04f, 0.012f), Palette.Ink, V(0.102f, 0.083f, 0.014f), V(0f, 0f, -20f), false);
        b.Put(ring, MeshKit.Mat(Palette.Red), Xf(V(0f, 0f, 0.012f), V(1f, 0.6f, 1f), V(90f, 0f, 0f)), false);
        b.Box(V(0.34f, 0.036f, 0.014f), Palette.Red, V(0f, 0f, 0.019f), V(0f, 0f, -45f), false);
    }

    /// Skrzydło okna: zawias w z = 0, skrzydło biegnie w stronę -Z, płaszczyzna x = 0.
    public static void Sash(Batch b, Material glass, float width, float y0, float y1, Color paint)
    {
        const float t = 0.055f, d = 0.05f;
        float h = y1 - y0, ym = (y0 + y1) * 0.5f;
        b.Box(V(d, h, t), paint, V(0f, ym, -t * 0.5f));
        b.Box(V(d, h, t), paint, V(0f, ym, -width + t * 0.5f));
        b.Box(V(d, t, width - 2f * t), paint, V(0f, y0 + t * 0.5f, -width * 0.5f));
        b.Box(V(d, t, width - 2f * t), paint, V(0f, y1 - t * 0.5f, -width * 0.5f));
        b.Box(V(d * 0.8f, 0.03f, width - 2f * t), paint, V(0f, y0 + h * 0.68f, -width * 0.5f));
        b.Box(V(0.006f, h - 2f * t, width - 2f * t), glass, V(0f, ym, -width * 0.5f), default, false);
    }

    // ---------- za oknem ----------

    /// Blok z wielkiej płyty, przodem (+Z) do sali. Okna trafiają do dwóch materiałów: zgaszone i zapalone.
    public static void Tower(Batch b, Vector3 basePos, float yawDeg, Vector3 size, Material wall, Material snow, Material dark, Material lit, System.Random r)
    {
        b.At(basePos, yawDeg);
        b.Box(size, wall, V(0f, size.Y * 0.5f, 0f), default, false);
        b.Box(V(size.X + 0.3f, 0.45f, size.Z + 0.3f), snow, V(0f, size.Y + 0.2f, 0f), default, false);
        b.Box(V(2.4f, 1.9f, 2.4f), wall, V(size.X * 0.22f, size.Y + 0.95f, 0f), default, false);
        int floors = Mathf.FloorToInt((size.Y - 1.6f) / 2.8f), cols = Mathf.FloorToInt((size.X - 1f) / 2.5f);
        for (int f = 0; f < floors; f++)
            for (int c = 0; c < cols; c++)
            {
                var pos = V((c - (cols - 1) * 0.5f) * 2.5f, 2.3f + f * 2.8f, size.Z * 0.5f + 0.08f);
                b.Put(b.QuadM, r.NextDouble() < 0.24 ? lit : dark, Xf(pos, V(c % 3 == 1 ? 1.7f : 1.2f, 1.4f, 1f)), false);
            }
    }

    /// Nagie drzewo z rekurencyjnych gałęzi.
    public static void Tree(Batch b, Mesh twig, Material m, Vector3 root, float scale, System.Random r)
    {
        b.At(root, (float)r.NextDouble() * 360f);
        Branch(b, twig, m, Vector3.Zero, V(0.04f, 1f, 0.03f).Normalized(), 3.1f * scale, 0.17f * scale, 4, r);
    }

    static void Branch(Batch b, Mesh twig, Material m, Vector3 p, Vector3 dir, float len, float rad, int depth, System.Random r)
    {
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        var e = p + dir * len;
        b.Tube(twig, p, e, rad, m, false);
        if (depth == 0) return;
        int n = depth >= 3 ? 2 + r.Next(2) : 3;
        for (int i = 0; i < n; i++)
        {
            var side = V(R(-1f, 1f), R(-0.05f, 0.55f), R(-1f, 1f));
            var nd = (dir + side * 0.8f).Normalized();
            Branch(b, twig, m, e.Lerp(p, R(0f, 0.3f)), nd, len * R(0.58f, 0.8f), rad * 0.6f, depth - 1, r);
        }
    }
}
