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
        Text(parent, "UKŁAD OKRESOWY", 0.1f, Palette.Ink, c + V(0f, 0.39f, -0.008f), V(0f, 180f, 0f)).Shaded = true;
    }

    public const float DoorHalf = 0.47f, DoorTop = 2.05f;

    /// Drzwi na ścianie x = +4 i tablica wyjścia nad nimi. Zwraca zawias skrzydła (obrót o -kąt wokół Y otwiera do sali).
    public static Node3D Door(Batch b, Node3D parent, float zc, Material exit)
    {
        const float x = 4f, hw = DoorHalf, top = DoorTop;
        b.At(Vector3.Zero);
        b.Slab(x - 0.05f, x + 0.01f, 0f, top + 0.09f, zc - hw - 0.09f, zc - hw, Cream);
        b.Slab(x - 0.05f, x + 0.01f, 0f, top + 0.09f, zc + hw, zc + hw + 0.09f, Cream);
        b.Slab(x - 0.05f, x + 0.01f, top, top + 0.09f, zc - hw, zc + hw, Cream);
        b.Box(V(0.05f, 0.17f, 0.46f), exit, V(x - 0.03f, 2.34f, zc), default, false);
        Text(parent, "WYJŚCIE", 0.11f, Palette.Paper, V(x - 0.057f, 2.34f, zc), V(0f, -90f, 0f));

        var hinge = MeshKit.Pivot(parent, V(x, 0f, zc - hw), "Drzwi");
        const float w = 2f * hw;
        var d = new Batch();
        d.Slab(-0.025f, 0.01f, 0.01f, top - 0.004f, 0.003f, w - 0.003f, new Color("96683c"));
        for (int i = -1; i <= 1; i += 2)              // płyciny z obu stron, bo otwarte skrzydło widać też od tyłu
        {
            float fx = i < 0 ? -0.03f : 0.015f;
            d.Slab(fx - 0.004f, fx + 0.004f, 0.2f, 0.95f, 0.13f, w - 0.13f, new Color("a87746"));
            d.Slab(fx - 0.004f, fx + 0.004f, 1.1f, 1.88f, 0.13f, w - 0.13f, new Color("a87746"));
            float ox = i < 0 ? -0.07f : 0.055f;
            d.Box(V(0.012f, 0.2f, 0.045f), Palette.MetalLight, V(i < 0 ? -0.032f : 0.017f, 1.03f, w - 0.07f));
            d.Tube(V(ox, 1.05f, w - 0.07f), V(ox, 1.05f, w - 0.19f), 0.011f, Palette.MetalLight);
            d.Tube(V(0f, 1.05f, w - 0.07f), V(ox, 1.05f, w - 0.07f), 0.01f, Palette.MetalLight);
        }
        d.Flush(hinge);
        return hinge;
    }

    /// Korytarz za drzwiami, widziany tylko przez szparę. Materiały: ściana, lamperia, podłoga, drzwi naprzeciwko.
    public static void Corridor(Batch b, Material wall, Material low, Material floor, Material door)
    {
        const float x0 = 4.25f, x1 = 6.1f, z0 = -8.8f, z1 = -2.4f, h = 2.7f;
        void S(Material m, float ax, float bx, float ay, float by, float az, float bz) =>
            b.Box(V(bx - ax, by - ay, bz - az), m, V((ax + bx) * 0.5f, (ay + by) * 0.5f, (az + bz) * 0.5f), default, false);
        b.At(Vector3.Zero);
        S(floor, 4f, x1, -0.05f, 0f, z0, z1);
        S(wall, x0, x1, h, h + 0.05f, z0, z1);
        S(low, x1, x1 + 0.05f, 0f, 1.35f, z0, z1);
        S(wall, x1, x1 + 0.05f, 1.35f, h, z0, z1);
        S(low, x0, x1, 0f, 1.35f, z0 - 0.05f, z0);
        S(wall, x0, x1, 1.35f, h, z0 - 0.05f, z0);
        S(wall, x0, x1, 0f, h, z1, z1 + 0.05f);
        S(door, x1 - 0.02f, x1, 0f, 2.05f, -6.6f, -5.7f);
        S(wall, x1 - 0.03f, x1 - 0.02f, 1.5f, 1.72f, -6.28f, -6.02f);
        S(door, x1 - 0.42f, x1 - 0.06f, 0.42f, 0.46f, -5.4f, -4.2f);   // ławka, na której się czeka na wpis
        S(door, x1 - 0.4f, x1 - 0.08f, 0f, 0.42f, -5.3f, -5.24f);
        S(door, x1 - 0.4f, x1 - 0.08f, 0f, 0.42f, -4.36f, -4.3f);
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

    // ---------- zdarzenia losowe ----------

    static ImageTexture TexA(int n, System.Func<float, float, float> alpha)
    {
        var data = new byte[n * n * 4];
        int k = 0;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                data[k++] = 255; data[k++] = 255; data[k++] = 255;
                data[k++] = B(alpha((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f));
            }
        var img = Image.CreateFromData(n, n, false, Image.Format.Rgba8, data);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    /// Miękki, postrzępiony obłok pary (biały, kształt w alfie).
    public static ImageTexture PuffTexture() => TexA(128, (x, y) =>
    {
        float wx = x + 0.35f * (Noise(x * 2.4f + 9f, y * 2.4f + 9f, 71) - 0.5f);
        float wy = y + 0.35f * (Noise(x * 2.4f + 9f, y * 2.4f + 9f, 73) - 0.5f);
        float body = Mathf.Clamp(1f - Mathf.Sqrt(wx * wx + wy * wy) / 0.92f, 0f, 1f);
        float grain = 0.55f * Noise(x * 3.5f + 20f, y * 3.5f + 20f, 79) + 0.45f * Noise(x * 8f + 20f, y * 8f + 20f, 83);
        float edge = Mathf.Clamp((1f - Mathf.Sqrt(x * x + y * y)) / 0.2f, 0f, 1f);
        return body * body * (3f - 2f * body) * (0.45f + 0.8f * grain) * edge;
    });

    /// Prostokątna przesłona rzutnika. Symetryczna, więc nie zależy od tego, jak silnik odwraca obraz.
    public static ImageTexture BeamMask(float hx, float hy) => Tex(256, 256, (px, py) =>
    {
        float x = Mathf.Abs((px + 0.5f) / 128f - 1f), y = Mathf.Abs((py + 0.5f) / 128f - 1f);
        float a = Mathf.Clamp((hx - x) / 0.03f + 0.5f, 0f, 1f) * Mathf.Clamp((hy - y) / 0.03f + 0.5f, 0f, 1f);
        return new Color(a, a, a);
    });

    /// Płótno slajdu: 16 x 9 jednostek, y w dół, wygładzone krawędzie.
    sealed class Canvas
    {
        const int W = 640, H = 360;
        const float K = 40f;
        readonly Color[] _px = new Color[W * H];

        public Canvas(Color paper, Color barLeft, Color barRight, float barH)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    _px[y * W + x] = y < barH * K ? barLeft.Lerp(barRight, x / (float)W) : paper;
        }

        void Paint(float x0, float y0, float x1, float y1, Color c, System.Func<float, float, float> inside)
        {
            int ax = Mathf.Max(0, Mathf.FloorToInt(x0) - 1), bx = Mathf.Min(W - 1, Mathf.CeilToInt(x1) + 1);
            int ay = Mathf.Max(0, Mathf.FloorToInt(y0) - 1), by = Mathf.Min(H - 1, Mathf.CeilToInt(y1) + 1);
            for (int y = ay; y <= by; y++)
                for (int x = ax; x <= bx; x++)
                {
                    float a = Mathf.Clamp(inside(x + 0.5f, y + 0.5f) + 0.5f, 0f, 1f);
                    if (a > 0f) _px[y * W + x] = _px[y * W + x].Lerp(c, a);
                }
        }

        public void Line(float x0, float y0, float x1, float y1, float w, Color c)
        {
            var a = new Vector2(x0, y0) * K;
            var d = new Vector2(x1, y1) * K - a;
            float r = w * K * 0.5f, len2 = Mathf.Max(d.LengthSquared(), 0.0001f);
            Paint(Mathf.Min(x0, x1) * K - r, Mathf.Min(y0, y1) * K - r, Mathf.Max(x0, x1) * K + r, Mathf.Max(y0, y1) * K + r, c, (x, y) =>
            {
                var q = new Vector2(x, y) - a;
                return r - (q - d * Mathf.Clamp(q.Dot(d) / len2, 0f, 1f)).Length();
            });
        }

        public void Rect(float x0, float y0, float x1, float y1, Color c) =>
            Paint(x0 * K, y0 * K, x1 * K, y1 * K, c, (x, y) => Mathf.Min(Mathf.Min(x - x0 * K, x1 * K - x), Mathf.Min(y - y0 * K, y1 * K - y)));

        public void Disc(float cx, float cy, float r, Color c) =>
            Paint((cx - r) * K, (cy - r) * K, (cx + r) * K, (cy + r) * K, c, (x, y) => r * K - new Vector2(x - cx * K, y - cy * K).Length());

        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            a *= K; b *= K; c *= K;
            float s = Mathf.Sign((b - a).Cross(c - a));
            float Side(Vector2 p, Vector2 q, Vector2 m) => s * (q - p).Normalized().Cross(m - p);
            Paint(Mathf.Min(a.X, Mathf.Min(b.X, c.X)), Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y)), Mathf.Max(a.X, Mathf.Max(b.X, c.X)), Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y)), col,
                (x, y) => { var m = new Vector2(x, y); return Mathf.Min(Side(a, b, m), Mathf.Min(Side(b, c, m), Side(c, a, m))); });
        }

        public void Arrow(float x0, float y0, float x1, float y1, float w, Color c)
        {
            var e = new Vector2(x1, y1);
            var d = (e - new Vector2(x0, y0)).Normalized();
            var n = new Vector2(-d.Y, d.X);
            var neck = e - d * (w * 4f);
            Line(x0, y0, neck.X, neck.Y, w, c);
            Tri(e, neck + n * (w * 2.2f), neck - n * (w * 2.2f), c);
        }

        /// Wykres funkcji v(u) od u0 do u1.
        public void Plot(float u0, float u1, float w, Color c, System.Func<float, float> f)
        {
            const int n = 70;
            float pu = u0, pv = f(u0);
            for (int i = 1; i <= n; i++)
            {
                float u = Mathf.Lerp(u0, u1, i / (float)n), v = f(u);
                Line(pu, pv, u, v, w, c);
                pu = u; pv = v;
            }
        }

        public ImageTexture Bake() => Tex(W, H, (x, y) => _px[y * W + x]);
    }

    public const int SlideCount = 5;
    static readonly Color SlideInk = new("20304f"), SlideRed = new("d23b2a"), SlideGreen = new("2f8a4c");

    /// Slajdy w szablonie, który pamięta poprzedni system operacyjny. Napisy dokłada SlideText.
    public static ImageTexture SlideTexture(int n)
    {
        var c = new Canvas(new Color("f7f5ec"), new Color("1b2f7a"), new Color("4f86d9"), 1.8f);
        switch (n)
        {
            case 0:
                c.Line(1.6f, 7f, 11.2f, 7f, 0.05f, new Color("9aa3b5"));
                c.Plot(1.6f, 11.2f, 0.13f, SlideRed, u => 7f - 1.15f * Mathf.Exp(-0.28f * (u - 1.6f)) * Mathf.Cos(3.4f * (u - 1.6f)));
                break;
            case 1:
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? 3.2f : 12.8f;
                    c.Tri(new Vector2(x, 5.1f), new Vector2(x - 0.6f, 6.1f), new Vector2(x + 0.6f, 6.1f), SlideInk);
                    if (i == 1) { c.Disc(x - 0.35f, 6.3f, 0.17f, SlideInk); c.Disc(x + 0.35f, 6.3f, 0.17f, SlideInk); }
                    c.Line(x - 0.9f, i == 0 ? 6.18f : 6.54f, x + 0.9f, i == 0 ? 6.18f : 6.54f, 0.08f, SlideInk);
                    c.Arrow(x, 8.6f, x, 6.8f, 0.16f, SlideGreen);
                }
                c.Rect(2.2f, 4.5f, 13.8f, 5.1f, new Color("c98a4b"));
                c.Line(2.2f, 4.5f, 13.8f, 4.5f, 0.07f, SlideInk);
                c.Line(2.2f, 5.1f, 13.8f, 5.1f, 0.07f, SlideInk);
                c.Arrow(6f, 2.3f, 6f, 4.4f, 0.2f, SlideRed);
                c.Arrow(10.4f, 2.7f, 10.4f, 4.4f, 0.2f, SlideRed);
                break;
            case 2:
                c.Arrow(2f, 7.7f, 2f, 2.2f, 0.1f, SlideInk);
                c.Arrow(2f, 7.7f, 14.8f, 7.7f, 0.1f, SlideInk);
                for (int i = 1; i < 7; i++) c.Line(2f + i * 1.75f, 7.55f, 2f + i * 1.75f, 7.85f, 0.07f, SlideInk);
                c.Plot(2.05f, 14f, 0.17f, SlideRed, u => 7.5f - 4.5f * Mathf.Exp(-(u - 2.05f) / 1.5f) - 2f * Mathf.Exp(-(u - 10.2f) * (u - 10.2f) / 0.28f));
                break;
            case 3:
                c.Rect(2f, 2.5f, 2.35f, 6.5f, SlideInk);
                for (int i = 0; i < 8; i++) c.Line(2f, 2.7f + i * 0.5f, 1.5f, 3.1f + i * 0.5f, 0.06f, SlideInk);
                c.Line(2f, 6.5f, 14.2f, 6.5f, 0.1f, SlideInk);
                float px = 2.35f, py = 5f;
                for (int i = 1; i <= 13; i++)
                {
                    float nx = 2.35f + i * 0.39f, ny = i == 1 || i > 11 ? 5f : i % 2 == 0 ? 4.3f : 5.7f;
                    c.Line(px, py, nx, ny, 0.12f, SlideRed);
                    px = nx; py = ny;
                }
                c.Rect(7.4f, 3.7f, 10.6f, 6.44f, SlideInk);
                c.Rect(7.52f, 3.82f, 10.48f, 6.32f, new Color("e6b04a"));
                c.Arrow(9f, 2.8f, 11.8f, 2.8f, 0.14f, SlideGreen);
                break;
            default:
                c.Line(2.4f, 4.95f, 13.6f, 4.95f, 0.08f, new Color("4f86d9"));
                c.Plot(4.6f, 11.4f, 0.12f, SlideRed, u => 7.75f + 0.18f * Mathf.Sin(5f * u));
                break;
        }
        return c.Bake();
    }

    /// Napisy slajdu nad teksturą. unit = metry na jednostkę slajdu, środek slajdu w zerze.
    public static Node3D SlideText(Node3D parent, int n, Font font, float unit)
    {
        var root = MeshKit.Pivot(parent, Vector3.Zero, "Slajd" + n);
        void T(string s, float h, Color c, float u, float v)
        {
            var l = Text(root, s, h, c, V((u - 8f) * unit, (4.5f - v) * unit, 0f), Vector3.Zero);
            l.Font = font;
        }
        string[] titles = { "DRGANIA", "Belka i jej problemy", "Uwaga słuchaczy", "Masa na sprężynie", "KONIEC" };
        T(titles[n], 0.19f, new Color("ffe66b"), 8f, 0.92f);
        switch (n)
        {
            case 0:
                T("wprowadzenie do wstępu", 0.18f, SlideInk, 8f, 3.5f);
                T("część pierwsza", 0.14f, SlideRed, 8f, 4.9f);
                break;
            case 1:
                T("F₁", 0.17f, SlideRed, 6.9f, 2.9f);
                T("F₂", 0.17f, SlideRed, 11.3f, 3.2f);
                T("Ra", 0.15f, SlideGreen, 4.1f, 7.8f);
                T("Rb", 0.15f, SlideGreen, 11.8f, 7.8f);
                T("ΣF = 0", 0.17f, SlideInk, 8f, 7f);
                break;
            case 2:
                T("„kolokwium”", 0.14f, SlideInk, 10.2f, 4.7f);
                T("start", 0.13f, SlideInk, 3.9f, 3f);
                break;
            case 3:
                T("k", 0.19f, SlideRed, 4.9f, 3.4f);
                T("m", 0.26f, SlideInk, 9f, 5f);
                T("x(t)", 0.15f, SlideGreen, 12.9f, 2.8f);
                T("m·ẍ + k·x = 0", 0.19f, SlideInk, 7.4f, 7.6f);
                break;
            default:
                T("Dziękuję za uwagę...", 0.21f, SlideInk, 8f, 3.7f);
                T("to był wstęp", 0.21f, SlideRed, 8f, 6.2f);
                break;
        }
        return root;
    }

    /// Rzutnik na wysięgniku. Obiektyw w (0, 0, 0), świeci w stronę -Z.
    public static void Projector(Batch b, Vector3 lens, Material glow)
    {
        b.At(lens);
        b.Box(V(0.34f, 0.12f, 0.3f), Cream, V(0f, 0.03f, 0.19f), default, false);
        b.Box(V(0.36f, 0.03f, 0.32f), Palette.MetalLight, V(0f, -0.03f, 0.19f), default, false);
        b.Round(V(0.085f, 0.05f, 0.085f), Palette.VapeTip, V(0f, 0.02f, 0.025f), V(90f, 0f, 0f), false);
        b.Put(b.RoundM, glow, Xf(V(0f, 0.02f, -0.002f), V(0.06f, 0.006f, 0.06f), V(90f, 0f, 0f)), false);
        for (int i = 0; i < 5; i++) b.Box(V(0.004f, 0.05f, 0.016f), Palette.Metal, V(0.171f, 0.035f, 0.1f + i * 0.036f), default, false);
        b.Tube(V(0f, 0.09f, 0.19f), V(0f, Layout.Height - lens.Y, 0.19f), 0.018f, Palette.MetalLight, false);
        b.Round(V(0.13f, 0.012f, 0.13f), Palette.MetalLight, V(0f, Layout.Height - lens.Y - 0.006f, 0.19f), default, false);
    }

    /// Roleta zewnętrzna na jedno okno. Zero na dole otworu, podnosi się przesunięciem w górę.
    public static void Shutter(Batch b, float width, float height)
    {
        const float step = 0.089f;
        var slat = new Color("b7b09d");
        int n = Mathf.CeilToInt(height / step);
        for (int i = 0; i < n; i++)
            b.Box(V(0.014f, step * 0.99f, width), i % 2 == 0 ? slat : new Color("aaa390"), V(0f, (i + 0.5f) * step, 0f), V(0f, 0f, 7f));
        b.Box(V(0.03f, 0.04f, width), Palette.MetalLight, V(0f, 0.02f, 0f));
    }

    public sealed class KettleRig
    {
        public Node3D Root = null!, Pot = null!, Lid = null!;
        public StandardMaterial3D Lamp = null!;
        public Vector3 Spout;              // w układzie rodzica
    }

    /// Czajnik na desce łączącej dwa parapety, z listwą, kubkami i prośbą od katedry.
    public static KettleRig Kettle(Node3D parent)
    {
        var k = new KettleRig { Root = MeshKit.Pivot(parent, Vector3.Zero, "Kacik kawowy"), Lamp = MeshKit.NewMat(new Color("ff8a2a"), 0.4f, 0f, 0.2f) };
        var at = Layout.KettlePos;
        const float top = 0.978f, yaw = 30f;
        var b = new Batch();
        b.Slab(-3.985f, -3.55f, 0.956f, top, 2.66f, 3.36f, Palette.Wood);
        b.Slab(-3.553f, -3.547f, 0.952f, top + 0.002f, 2.66f, 3.36f, Palette.WoodDark);
        b.Tube(V(-3.6f, 0.95f, 3.1f), V(-3.98f, 0.62f, 3.1f), 0.012f, Palette.Metal);
        b.Round(V(0.18f, at.Y - top, 0.18f), Palette.VapeTip, V(at.X, (at.Y + top) * 0.5f, at.Z));
        // listwa i przewody
        b.Box(V(0.055f, 0.034f, 0.25f), Palette.Paper, V(-3.925f, top + 0.017f, 3.215f));
        for (int i = 0; i < 3; i++) b.Round(V(0.04f, 0.003f, 0.04f), Palette.Metal, V(-3.925f, top + 0.0345f, 3.14f + i * 0.055f), default, false);
        b.Box(V(0.03f, 0.012f, 0.026f), MeshKit.Mat(Palette.Red, 0.5f, 0f, 0.9f), V(-3.925f, top + 0.037f, 3.31f), default, false);
        b.Tube(V(at.X - 0.07f, top + 0.012f, at.Z + 0.05f), V(-3.925f, top + 0.045f, 3.14f), 0.006f, Palette.Ink);
        b.Tube(V(-3.96f, top + 0.012f, 3.34f), V(-3.985f, 0.9f, 3.345f), 0.006f, Palette.Paper);
        b.Tube(V(-3.985f, 0.9f, 3.345f), V(-3.985f, 0.3f, 3.33f), 0.006f, Palette.Paper);
        b.Box(V(0.02f, 0.08f, 0.08f), Palette.Paper, V(-3.99f, 0.3f, 3.33f));
        Mug(b, V(-3.65f, top, 2.8f), Palette.Clothes[1], 200f);
        Mug(b, V(-3.82f, top, 2.74f), Palette.Clothes[2], 80f);
        Mug(b, V(-3.64f, top, 3.24f), Palette.Clothes[4], 320f);
        b.At(V(-3.546f, 0.915f, 3.02f), 90f);
        b.Box(V(0.27f, 0.1f, 0.003f), Palette.Paper, Vector3.Zero, V(0f, 0f, 2f), false);
        b.Flush(k.Root);
        Text(k.Root, "NIE DOTYKAĆ\nwłasność katedry", 0.03f, Palette.Ink, V(-3.542f, 0.915f, 3.02f), V(0f, 90f, 2f)).Shaded = true;

        k.Pot = MeshKit.Pivot(k.Root, at, "Czajnik");
        k.Pot.RotationDegrees = V(0f, yaw, 0f);
        var enamel = new Color("e9dcc2");
        var p = new Batch();
        var belly = new CylinderMesh { TopRadius = 0.064f, BottomRadius = 0.084f, Height = 0.16f, RadialSegments = 28, Rings = 1 };
        p.Put(belly, MeshKit.Mat(enamel, 0.35f), Xf(V(0f, 0.085f, 0f), Vector3.One));
        p.Round(V(0.172f, 0.014f, 0.172f), Palette.Red, V(0f, 0.012f, 0f));
        p.Round(V(0.13f, 0.01f, 0.13f), Palette.Red, V(0f, 0.168f, 0f));
        p.Tube(V(0.055f, 0.1f, 0f), V(0.125f, 0.162f, 0f), 0.019f, enamel);
        p.Tube(V(-0.055f, 0.15f, 0f), V(-0.125f, 0.156f, 0f), 0.011f, Palette.VapeTip);
        p.Tube(V(-0.125f, 0.156f, 0f), V(-0.137f, 0.06f, 0f), 0.013f, Palette.VapeTip);
        p.Tube(V(-0.137f, 0.06f, 0f), V(-0.076f, 0.04f, 0f), 0.011f, Palette.VapeTip);
        p.Put(p.BallM, k.Lamp, Xf(V(0.022f, 0.045f, 0.079f), V(0.022f, 0.022f, 0.012f)), false);
        p.Flush(k.Pot);
        k.Lid = MeshKit.Pivot(k.Pot, V(-0.055f, 0.173f, 0f), "Pokrywka");        // zawias od strony ucha
        MeshKit.Cyl(k.Lid, 0.05f, 0.06f, 0.018f, enamel, V(0.055f, 0.009f, 0f), null, 24);
        MeshKit.Ball(k.Lid, V(0.03f, 0.03f, 0.03f), Palette.VapeTip, V(0.055f, 0.03f, 0f));
        k.Spout = at + new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * V(0.13f, 0.168f, 0f);
        return k;
    }

    /// Czujnik dymu na suficie; zwraca diodę do animowania.
    public static StandardMaterial3D Sensor(Node3D parent, Vector3 pos)
    {
        MeshKit.Cyl(parent, 0.075f, 0.06f, 0.035f, Palette.Paper, pos + V(0f, 0.012f, 0f), null, 28);
        MeshKit.Cyl(parent, 0.045f, 0.036f, 0.026f, Cream, pos + V(0f, -0.018f, 0f), null, 24);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Tau / 8f;
            MeshKit.Box(parent, V(0.012f, 0.008f, 0.004f), Palette.Metal, pos + V(0.069f * Mathf.Sin(a), 0.006f, 0.069f * Mathf.Cos(a)), V(0f, Mathf.RadToDeg(a), 0f));
        }
        var led = MeshKit.NewMat(new Color("4fd06a"), 0.4f, 0f, 1f);
        MeshKit.Add(parent, new SphereMesh { Radius = 0.011f, Height = 0.022f, RadialSegments = 12, Rings = 6 }, led, pos + V(0.03f, -0.031f, 0.012f));
        foreach (var n in parent.GetChildren()) if (n is GeometryInstance3D g) g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return led;
    }

    /// Korkowa tablica ogłoszeń na jednym gwoździu. Zwraca gwóźdź, buja się wokół osi X.
    public static Node3D NoticeBoard(Node3D parent, Vector3 nail)
    {
        var root = MeshKit.Pivot(parent, nail, "Ogloszenia");
        var b = new Batch();
        const float w = 1.15f, h = 0.7f, cy = -0.55f;
        b.At(Vector3.Zero);
        b.Ball(0.022f, Palette.MetalLight, V(-0.012f, 0f, 0f));
        b.Tube(V(-0.004f, 0f, 0f), V(-0.004f, cy + h * 0.5f, -0.38f), 0.004f, Palette.Ink);
        b.Tube(V(-0.004f, 0f, 0f), V(-0.004f, cy + h * 0.5f, 0.38f), 0.004f, Palette.Ink);
        b.Box(V(0.02f, h, w), new Color("c79a62"), V(0f, cy, 0f));
        b.Box(V(0.034f, 0.045f, w + 0.05f), Palette.WoodDark, V(-0.004f, cy + h * 0.5f, 0f));
        b.Box(V(0.034f, 0.045f, w + 0.05f), Palette.WoodDark, V(-0.004f, cy - h * 0.5f, 0f));
        b.Box(V(0.034f, h, 0.045f), Palette.WoodDark, V(-0.004f, cy, -w * 0.5f));
        b.Box(V(0.034f, h, 0.045f), Palette.WoodDark, V(-0.004f, cy, w * 0.5f));
        (float z, float y, float pw, float ph, float rot, Color c)[] notes =
        {
            (-0.36f, -0.08f, 0.21f, 0.28f, 4f, Palette.Paper), (-0.09f, -0.1f, 0.2f, 0.2f, -7f, new Color("f0d874")),
            (0.15f, -0.07f, 0.21f, 0.29f, 2f, Palette.Paper), (0.4f, -0.12f, 0.17f, 0.17f, 9f, new Color("e79a9a")),
        };
        foreach (var n in notes)
        {
            b.Box(V(0.003f, n.ph, n.pw), n.c, V(-0.013f, cy + n.y, n.z), V(n.rot, 0f, 0f), false);
            b.Ball(0.02f, Palette.Red, V(-0.018f, cy + n.y + n.ph * 0.42f, n.z), false);
            for (int i = 0; i < 3; i++) b.Box(V(0.001f, 0.008f, n.pw * (0.7f - 0.15f * i)), Palette.Ink, V(-0.0152f, cy + n.y - 0.02f - 0.04f * i, n.z), V(n.rot, 0f, 0f), false);
        }
        b.Flush(root);
        Text(root, "OGŁOSZENIA", 0.12f, Palette.Ink, V(-0.014f, cy + 0.24f, 0f), V(0f, -90f, 0f)).Shaded = true;
        return root;
    }

    public sealed class SpeakerRig { public Node3D Root = null!, Cone = null!; public StandardMaterial3D Lamp = null!; }

    /// Głośnik radiowęzła: drewniana skrzynka, membrana na wierzchu, lampka.
    public static SpeakerRig Speaker(Node3D parent, Vector3 pos)
    {
        var s = new SpeakerRig { Root = MeshKit.Pivot(parent, pos, "Glosnik"), Lamp = MeshKit.NewMat(new Color("ff5a3a"), 0.4f, 0f, 0.1f) };
        var b = new Batch();
        b.Box(V(0.46f, 0.32f, 0.17f), Palette.WoodDark, V(0f, 0f, -0.01f));
        b.Box(V(0.41f, 0.27f, 0.01f), new Color("d8c79c"), V(0f, 0f, 0.078f), default, false);
        for (int i = -4; i <= 4; i++) b.Box(V(0.006f, 0.25f, 0.004f), new Color("b8a477"), V(i * 0.046f, 0f, 0.085f), default, false);
        b.Tube(V(0.16f, 0.16f, -0.06f), V(0.16f, Layout.Height - pos.Y, -0.06f), 0.007f, Palette.Ink, false);
        b.Put(b.BallM, s.Lamp, Xf(V(0.175f, -0.105f, 0.086f), Vector3.One * 0.024f), false);
        b.Flush(s.Root);
        s.Cone = MeshKit.Pivot(s.Root, V(-0.03f, 0f, 0.088f), "Membrana");
        var c = new Batch();
        c.Round(V(0.23f, 0.014f, 0.23f), Palette.VapeTip, Vector3.Zero, V(90f, 0f, 0f), false);
        c.Round(V(0.18f, 0.012f, 0.18f), new Color("4a4038"), V(0f, 0f, 0.008f), V(90f, 0f, 0f), false);
        c.Put(c.BallM, MeshKit.Mat(Palette.VapeTip), Xf(V(0f, 0f, 0.014f), V(0.075f, 0.075f, 0.04f)), false);
        c.Flush(s.Cone);
        return s;
    }

    /// Łuk "dźwięku" o promieniu 1, środek kąta w stronę sali (lewo-dół widziane z ławki).
    public static void SoundArc(Batch b, Material m, float centerDeg)
    {
        const int n = 9;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.DegToRad(centerDeg + (i - (n - 1) * 0.5f) * 9f);
            b.Box(V(0.07f, 0.17f, 0.02f), m, V(Mathf.Cos(a), Mathf.Sin(a), 0f), V(0f, 0f, Mathf.RadToDeg(a)), false);
        }
    }

    /// Nutka wycięta z zeszytu.
    public static Node3D PaperNote(Node3D parent, bool twin, Color c)
    {
        var root = MeshKit.Pivot(parent, Vector3.Zero, "Nutka");
        var b = new Batch();
        for (int i = 0; i < (twin ? 2 : 1); i++)
        {
            float x = i * 0.1f;
            b.Put(b.BallM, MeshKit.Mat(c), Xf(V(x, 0f, 0f), V(0.082f, 0.058f, 0.02f), V(0f, 0f, 18f)), false);
            b.Box(V(0.014f, 0.17f, 0.012f), c, V(x + 0.034f, 0.088f, 0f), default, false);
        }
        if (twin) b.Box(V(0.114f, 0.03f, 0.012f), c, V(0.084f, 0.165f, 0f), default, false);
        else b.Box(V(0.062f, 0.024f, 0.012f), c, V(0.06f, 0.148f, 0f), V(0f, 0f, -38f), false);
        b.Flush(root);
        return root;
    }

    public sealed class PigeonRig
    {
        public Node3D Root = null!, Body = null!, Head = null!, Folded = null!, Spread = null!;
        public Node3D WingL = null!, WingR = null!, TipL = null!, TipR = null!, LegL = null!, LegR = null!;
        public MeshInstance3D[] Lids = System.Array.Empty<MeshInstance3D>();
    }

    /// Gołąb. Łapki w zerze, dziób w stronę -Z.
    public static PigeonRig Pigeon(Node3D parent)
    {
        Color grey = new("98a1ae"), dark = new("566072"), slate = new("6d7686"), foot = new("cf6a58"), bar = new("353a45");
        var g = new PigeonRig { Root = MeshKit.Pivot(parent, Vector3.Zero, "Golab") };
        g.Body = MeshKit.Pivot(g.Root, V(0f, 0.128f, 0f));
        MeshKit.Ball(g.Body, V(0.138f, 0.128f, 0.24f), grey, Vector3.Zero, V(14f, 0f, 0f));
        MeshKit.Ball(g.Body, V(0.122f, 0.13f, 0.125f), slate, V(0f, 0.018f, -0.068f));
        MeshKit.Box(g.Body, V(0.08f, 0.014f, 0.13f), dark, V(0f, -0.012f, 0.158f), V(12f, 0f, 0f));
        MeshKit.Box(g.Body, V(0.092f, 0.013f, 0.03f), bar, V(0f, -0.026f, 0.224f), V(12f, 0f, 0f));

        g.Folded = MeshKit.Pivot(g.Body, Vector3.Zero);
        g.Spread = MeshKit.Pivot(g.Body, Vector3.Zero);
        for (int i = -1; i <= 1; i += 2)
        {
            MeshKit.Ball(g.Folded, V(0.034f, 0.092f, 0.215f), new Color("b3bac5"), V(i * 0.062f, 0.012f, 0.03f), V(12f, i * 5f, 0f));
            MeshKit.Box(g.Folded, V(0.008f, 0.062f, 0.014f), bar, V(i * 0.078f, 0.006f, 0.05f), V(12f, i * 5f, 0f));
            MeshKit.Box(g.Folded, V(0.008f, 0.05f, 0.014f), bar, V(i * 0.076f, 0f, 0.085f), V(12f, i * 5f, 0f));

            var wing = MeshKit.Pivot(g.Spread, V(i * 0.05f, 0.04f, -0.02f));
            MeshKit.Box(wing, V(0.18f, 0.014f, 0.13f), new Color("b3bac5"), V(i * 0.085f, 0f, 0.012f));
            MeshKit.Box(wing, V(0.17f, 0.016f, 0.02f), bar, V(i * 0.085f, 0f, 0.05f));
            var tip = MeshKit.Pivot(wing, V(i * 0.17f, 0f, 0f));
            MeshKit.Box(tip, V(0.17f, 0.01f, 0.1f), dark, V(i * 0.08f, 0f, 0.022f), V(0f, i * -12f, 0f));
            if (i < 0) { g.WingL = wing; g.TipL = tip; } else { g.WingR = wing; g.TipR = tip; }

            var leg = MeshKit.Pivot(g.Root, V(i * 0.03f, 0.078f, 0.012f));
            MeshKit.Cyl(leg, 0.007f, 0.007f, 0.076f, foot, V(0f, -0.038f, 0f), null, 8);
            for (int t = -1; t <= 1; t++) MeshKit.Box(leg, V(0.009f, 0.007f, 0.044f), foot, V(t * 0.012f, -0.074f, -0.018f), V(0f, t * -26f, 0f));
            MeshKit.Box(leg, V(0.009f, 0.007f, 0.024f), foot, V(0f, -0.074f, 0.012f));
            if (i < 0) g.LegL = leg; else g.LegR = leg;
        }

        g.Head = MeshKit.Pivot(g.Root, V(0f, 0.205f, -0.085f));
        MeshKit.Capsule(g.Head, 0.041f, 0.135f, new Color("3f7a68"), V(0f, -0.03f, 0.024f), V(24f, 0f, 0f));
        MeshKit.Ball(g.Head, V(0.094f, 0.05f, 0.094f), new Color("7c5a8e"), V(0f, -0.055f, 0.036f), V(24f, 0f, 0f));
        MeshKit.Ball(g.Head, V(0.076f, 0.074f, 0.084f), slate, V(0f, 0.035f, 0f));
        MeshKit.Cyl(g.Head, 0.002f, 0.012f, 0.04f, bar, V(0f, 0.026f, -0.056f), V(-98f, 0f, 0f), 10);
        MeshKit.Ball(g.Head, V(0.024f, 0.017f, 0.02f), Palette.Paper, V(0f, 0.037f, -0.041f));
        g.Lids = new MeshInstance3D[2];
        for (int i = -1; i <= 1; i += 2)
        {
            MeshKit.Ball(g.Head, V(0.016f, 0.026f, 0.026f), new Color("f08a2c"), V(i * 0.032f, 0.042f, -0.012f));
            MeshKit.Ball(g.Head, V(0.012f, 0.014f, 0.014f), Palette.Ink, V(i * 0.0372f, 0.042f, -0.014f));
            g.Lids[(i + 1) / 2] = MeshKit.Ball(g.Head, V(0.024f, 0.032f, 0.032f), slate, V(i * 0.032f, 0.042f, -0.012f));
        }
        return g;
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
