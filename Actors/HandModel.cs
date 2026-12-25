using Godot;

namespace OstatniaLawka;

/// Dłoń z przedramieniem z klocków. Lokalnie: palce w -Z, grzbiet dłoni w +Y, początek układu w śródręczu.
/// side = +1 prawa (kciuk po stronie -X), -1 lewa (kciuk po stronie +X).
public sealed class HandModel
{
    public const float ElbowZ = 0.31f;

    public readonly Node3D Root;
    readonly float _side;
    readonly Node3D[] _base = new Node3D[4], _tip = new Node3D[4];
    readonly Node3D _thumbBase, _thumbTip;

    // Ugięcie: wskazujący, środkowy, serdeczny z małym, kciuk (0 = prosty, 1 = zaciśnięty) i rozstaw palców.
    float _i, _m, _r, _t, _s;
    float _flat;
    bool _dirty = true;

    static readonly float[] FingerX = { -0.029f, -0.0095f, 0.0100f, 0.0285f };
    static readonly float[] FingerR = { 0.0098f, 0.0102f, 0.0098f, 0.0086f };
    static readonly float[] Len1 = { 0.038f, 0.043f, 0.040f, 0.032f };
    static readonly float[] Len2 = { 0.031f, 0.034f, 0.032f, 0.026f };
    static readonly Vector3 Along = new(90f, 0f, 0f); // walce i kapsuły stoją w Y, tu kładziemy je w Z

    public HandModel(Node3D parent, float side, Color skin, Color sleeve, Color cuff, string name)
    {
        _side = side;
        Root = MeshKit.Pivot(parent, Vector3.Zero, name);
        var nail = skin.Lightened(0.3f);

        MeshKit.Ball(Root, new Vector3(0.080f, 0.034f, 0.098f), skin, Vector3.Zero);
        MeshKit.Ball(Root, new Vector3(0.070f, 0.030f, 0.050f), skin, new Vector3(0f, 0.001f, -0.026f));
        MeshKit.Ball(Root, new Vector3(0.036f, 0.034f, 0.060f), skin, new Vector3(-0.024f * side, -0.007f, 0.012f), new Vector3(0f, 30f * side, 0f));
        MeshKit.Capsule(Root, 0.021f, 0.075f, skin, new Vector3(0f, -0.001f, 0.055f), Along);

        for (int k = 0; k < 4; k++)
        {
            float r = FingerR[k], l1 = Len1[k], l2 = Len2[k];
            float y = 0.001f - 0.002f * Mathf.Abs(k - 1.2f);
            _base[k] = MeshKit.Pivot(Root, new Vector3(FingerX[k] * side, y, k == 3 ? -0.036f : -0.040f));
            MeshKit.Capsule(_base[k], r, l1 + 2f * r, skin, new Vector3(0f, 0f, -l1 * 0.5f), Along);
            _tip[k] = MeshKit.Pivot(_base[k], new Vector3(0f, 0f, -l1));
            float rt = r * 0.93f;
            MeshKit.Capsule(_tip[k], rt, l2 + 2f * rt, skin, new Vector3(0f, 0f, -l2 * 0.5f), Along);
            MeshKit.Ball(_tip[k], new Vector3(0.0115f, 0.005f, 0.013f), nail, new Vector3(0f, r * 0.68f, -l2 * 0.98f));
        }

        _thumbBase = MeshKit.Pivot(Root, new Vector3(-0.030f * side, -0.008f, 0.008f));
        MeshKit.Capsule(_thumbBase, 0.0125f, 0.065f, skin, new Vector3(0f, 0f, -0.020f), Along);
        _thumbTip = MeshKit.Pivot(_thumbBase, new Vector3(0f, 0f, -0.040f));
        MeshKit.Capsule(_thumbTip, 0.0112f, 0.0504f, skin, new Vector3(0f, 0f, -0.014f), Along);
        MeshKit.Ball(_thumbTip, new Vector3(0.013f, 0.005f, 0.015f), nail, new Vector3(0f, 0.0078f, -0.026f));

        // Mankiet i rękaw. Rękaw jest pełny, więc urządzenie wsunięte do środka znika.
        MeshKit.Cyl(Root, 0.0345f, 0.0335f, 0.026f, cuff, new Vector3(0f, -0.001f, 0.088f), Along, 20);
        MeshKit.Cyl(Root, 0.046f, 0.0325f, 0.210f, sleeve, new Vector3(0f, -0.001f, 0.205f), Along, 20);
        MeshKit.Ball(Root, new Vector3(0.096f, 0.096f, 0.096f), sleeve, new Vector3(0f, -0.001f, ElbowZ));

        Snap(0.22f, 0.20f, 0.24f, 0.2f, 0.3f);
    }

    public Vector3 Elbow => Root.Transform * new Vector3(0f, 0f, ElbowZ);

    /// 0 = palce zginają się w obu stawach, 1 = tylko w drugim: płasko pod telefonem i dopiero za krawędzią w górę.
    public float Flat
    {
        get => _flat;
        set
        {
            if (value == _flat) return;
            _flat = value;
            _dirty = true;
        }
    }

    /// Ustawia chwyt natychmiast.
    public void Snap(float index, float middle, float ring, float thumb, float spread)
    {
        _i = index; _m = middle; _r = ring; _t = thumb; _s = spread;
        _dirty = true;
        Apply();
    }

    /// Dochodzi do chwytu wygładzonym ruchem.
    public void Grip(float index, float middle, float ring, float thumb, float spread, float rate, float dt)
    {
        float moved = Mathf.Abs(index - _i) + Mathf.Abs(middle - _m) + Mathf.Abs(ring - _r) + Mathf.Abs(thumb - _t) + Mathf.Abs(spread - _s);
        if (moved > 0.002f)
        {
            _i = MeshKit.Damp(_i, index, rate, dt);
            _m = MeshKit.Damp(_m, middle, rate * 0.92f, dt);
            _r = MeshKit.Damp(_r, ring, rate * 0.84f, dt);
            _t = MeshKit.Damp(_t, thumb, rate, dt);
            _s = MeshKit.Damp(_s, spread, rate, dt);
            _dirty = true;
        }
        Apply();
    }

    void Apply()
    {
        if (!_dirty) return;
        _dirty = false;
        for (int k = 0; k < 4; k++)
        {
            float c = k == 0 ? _i : k == 1 ? _m : k == 2 ? _r : Mathf.Min(1f, _r * 1.06f);
            float fan = -FingerX[k] * _side * 350f * _s * (1f - c);
            _base[k].RotationDegrees = new Vector3(-80f * c * (1f - _flat), fan, 0f);
            _tip[k].RotationDegrees = new Vector3(-95f * c, 0f, 0f);
        }
        _thumbBase.RotationDegrees = new Vector3(-10f - 38f * _t, (52f - 30f * _t) * _side, 0f);
        _thumbTip.RotationDegrees = new Vector3(-10f * _t, -38f * _t * _side, 0f);
    }

    /// Układ dłoni z kierunku palców i strony kciuka.
    public static Transform3D Frame(Vector3 pos, Vector3 fingers, Vector3 thumb, float side)
    {
        var f = fingers.Normalized();
        var t = (thumb - f * f.Dot(thumb)).Normalized();
        var x = -t * side;
        var z = -f;
        return new Transform3D(new Basis(x, z.Cross(x), z), pos);
    }
}
