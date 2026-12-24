using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Wspólna paleta i klocki, żeby wszystkie moduły wyglądały jak z jednej gry.
public static class Palette
{
    public static readonly Color WallUpper = new("e8dcc0"), WallLower = new("7f9b7a"), WallStripe = new("4f6b52");
    public static readonly Color Floor = new("a8713f"), FloorDark = new("8a5930"), Ceiling = new("efe9da");
    public static readonly Color Wood = new("c98a4b"), WoodDark = new("7a4d2b"), Metal = new("4a5a50"), MetalLight = new("a9b0ab");
    public static readonly Color Board = new("2f4f43"), BoardFrame = new("b07a45"), Chalk = new("f3efe2");
    public static readonly Color Paper = new("f6f1e3"), Ink = new("22252b"), Red = new("c8402f"), Sun = new("ffd9a0"), Sky = new("a9c4d6");
    public static readonly Color Vape = new("e2543a"), VapeTip = new("1c1d21"), VapeLed = new("7fe0ff");
    public static readonly Color[] Skin = { new("f0c8a4"), new("e2b08a"), new("c98f68"), new("8f5f42") };
    public static readonly Color[] Clothes = { new("c8553d"), new("3d6f8e"), new("e0a63a"), new("5f7f56"), new("7d5a86"), new("d8d2c2"), new("3a3f4a"), new("b8738a") };
    public static readonly Color[] Hair = { new("2a1d16"), new("5b3a22"), new("a9773c"), new("d8b46a"), new("1a1a1f"), new("8d3f22") };
}

public static class MeshKit
{
    static readonly Dictionary<(Color, float, float, float), StandardMaterial3D> Cache = new();

    /// Matowy jednolity materiał (współdzielony, nie modyfikuj zwróconego obiektu; do animacji koloru użyj NewMat).
    public static StandardMaterial3D Mat(Color c, float rough = 0.85f, float metal = 0f, float emission = 0f)
    {
        if (Cache.TryGetValue((c, rough, metal, emission), out var m)) return m;
        return Cache[(c, rough, metal, emission)] = NewMat(c, rough, metal, emission);
    }

    public static StandardMaterial3D NewMat(Color c, float rough = 0.85f, float metal = 0f, float emission = 0f)
    {
        var m = new StandardMaterial3D { AlbedoColor = c, Roughness = rough, Metallic = metal };
        if (c.A < 1f) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        if (emission > 0f) { m.EmissionEnabled = true; m.Emission = c; m.EmissionEnergyMultiplier = emission; }
        return m;
    }

    public static MeshInstance3D Add(Node3D parent, Mesh mesh, Material mat, Vector3 pos, Vector3? rotDeg = null, string? name = null)
    {
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = pos };
        if (rotDeg is { } r) mi.RotationDegrees = r;
        if (name != null) mi.Name = name;
        parent.AddChild(mi);
        return mi;
    }

    public static MeshInstance3D Box(Node3D p, Vector3 size, Color c, Vector3 pos, Vector3? rotDeg = null, string? name = null)
        => Add(p, new BoxMesh { Size = size }, Mat(c), pos, rotDeg, name);

    public static MeshInstance3D Cyl(Node3D p, float rTop, float rBottom, float h, Color c, Vector3 pos, Vector3? rotDeg = null, int sides = 16, string? name = null)
        => Add(p, new CylinderMesh { TopRadius = rTop, BottomRadius = rBottom, Height = h, RadialSegments = sides, Rings = 1 }, Mat(c), pos, rotDeg, name);

    /// h to pełna wysokość kapsuły razem z półkulami (jak w Godocie).
    public static MeshInstance3D Capsule(Node3D p, float r, float h, Color c, Vector3 pos, Vector3? rotDeg = null, string? name = null)
        => Add(p, new CapsuleMesh { Radius = r, Height = Mathf.Max(h, 2 * r), RadialSegments = 20, Rings = 6 }, Mat(c), pos, rotDeg, name);

    /// Elipsoida o średnicach size.
    public static MeshInstance3D Ball(Node3D p, Vector3 size, Color c, Vector3 pos, Vector3? rotDeg = null, string? name = null)
    {
        var m = Add(p, new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 24, Rings = 12 }, Mat(c), pos, rotDeg, name);
        m.Scale = size;
        return m;
    }

    public static Node3D Pivot(Node3D parent, Vector3 pos, string? name = null)
    {
        var n = new Node3D { Position = pos };
        if (name != null) n.Name = name;
        parent.AddChild(n);
        return n;
    }

    /// Wygładzanie wykładnicze niezależne od FPS.
    public static float Damp(float a, float b, float rate, float dt) => Mathf.Lerp(a, b, 1f - Mathf.Exp(-rate * dt));
    public static Vector3 Damp(Vector3 a, Vector3 b, float rate, float dt) => a.Lerp(b, 1f - Mathf.Exp(-rate * dt));
}
