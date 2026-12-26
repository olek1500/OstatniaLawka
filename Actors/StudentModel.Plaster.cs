using Godot;

namespace OstatniaLawka;

/// Plaster na czole: pasek wygięty po czaszce, wypukły opatrunek i dziurki na skrzydełkach.
/// Ułożony pod kapusia (StudentHair.Slick i okulary): niższy koniec między brwiami, wyższy nad prawą brwią, pod linią włosów.
/// Prawa strona, bo przez prawe ramię ogląda się na gracza, przedziałek ma po lewej, a zsunięte okulary podjeżdżają też z lewej.
public partial class StudentModel
{
    const float PlasterX = 0.016f, PlasterY = 0.0695f, PlasterTilt = 16f;   // środek względem środka czaszki, stopnie
    const float StripTop = 0.0014f, PadTop = 0.0030f;                       // wysokość nad skórą
    static readonly Color PlasterBeige = new("cd976a"), PlasterPad = new("e9cfa9"), PlasterHole = new("8f5f3e");
    static ArrayMesh? _stripMesh, _padMesh;

    Node3D _skull = null!;
    Node3D? _plaster;

    /// Wołać po Build. Siatka powstaje przy pierwszym włączeniu; ResetPose i Neutral jej nie ruszają.
    public bool Plaster
    {
        get => _plaster is { Visible: true };
        set
        {
            if (value && _plaster == null) BuildPlaster();
            if (_plaster != null) _plaster.Visible = value;
        }
    }

    void BuildPlaster()
    {
        _plaster = MeshKit.Pivot(_skull, Vector3.Zero, "Plaster");
        _stripMesh ??= Patch(new Vector2(0.0198f, 0f), 0.0092f, -0.0012f, StripTop);
        _padMesh ??= Patch(new Vector2(0.0075f, 0.0050f), 0.0025f, 0.0006f, PadTop);
        foreach (var (mesh, color) in new[] { (_stripMesh, PlasterBeige), (_padMesh, PlasterPad) })
            MeshKit.Add(_plaster, mesh, MeshKit.Mat(color, 0.8f), Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        // dziurki: kulki prawie całe schowane w pasku, wystaje sam ciemny krążek; środkowy rząd przesunięty
        foreach (float side in new[] { -1f, 1f })
            for (int row = -1; row <= 1; row++)
                for (int i = 0; i < 3; i++)
                    Blob(_plaster, Vector3.One * 0.0030f, PlasterHole, OnForehead(side * (0.0135f + 0.0040f * i + (row == 0 ? 0.0020f : 0f)), 0.0045f * row, StripTop - 0.0010f));
    }

    /// Punkt plastra (u wzdłuż, w w poprzek) położony na czaszce i odsunięty o h wzdłuż jej normalnej.
    static Vector3 OnForehead(float u, float w, float h)
    {
        float a = Mathf.DegToRad(PlasterTilt), c = Mathf.Cos(a), s = Mathf.Sin(a);
        float x = PlasterX + u * c - w * s, y = PlasterY + u * s + w * c;
        var p = new Vector3(x, y, FaceZ(x, y));
        return p + (p / (SkullR * SkullR)).Normalized() * h;
    }

    /// Zaokrąglony prostokąt na czole: core = półboki bez zaokrągleń, r = promień rogów, rim i top = wysokość brzegu i wierzchu.
    /// Zamknięty od spodu pod skórą, żeby Surf dobrze ustalił zwrot ścianek.
    static ArrayMesh Patch(Vector2 core, float r, float rim, float top) => Surf(48, 8, (a, v) =>
    {
        if (v >= 1f) return OnForehead(0f, 0f, -0.004f);
        float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
        float u = core.X * Mathf.Clamp(2.5f * cos, -1f, 1f) + r * cos, w = core.Y * Mathf.Clamp(2.5f * sin, -1f, 1f) + r * sin;
        // pięć rzędów wierzchu, zaokrąglona krawędź, brzeg
        var (k, h) = v > 0.8f ? (1f, rim) : v > 0.7f ? (0.965f, Mathf.Lerp(rim, top, 0.8f)) : (0.9f * v / 0.625f, top);
        return OnForehead(u * k, w * k, h);
    });
}
