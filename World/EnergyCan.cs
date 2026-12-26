using Godot;

namespace OstatniaLawka;

/// Energol marki własnej sklepu Gromp: „Kumulator”, pół litra. Stoi na y = 0, oś w górę.
public sealed class EnergyCan
{
    public const float H = 0.185f, R = 0.034f;
    public readonly Node3D Root;
    readonly Node3D _tab;

    public EnergyCan(Node3D parent, string name)
    {
        Color dark = new("10261c"), green = new("2fb25f"), toad = new("a9c24a"), yellow = new("ffd23c");
        var steel = MeshKit.Mat(new Color("c9ced2"), 0.30f, 0.55f);
        Root = MeshKit.Pivot(parent, Vector3.Zero, name);
        void Ring(float top, float bottom, float y, float h, Material m)
            => MeshKit.Add(Root, new CylinderMesh { TopRadius = top, BottomRadius = bottom, Height = h, RadialSegments = 28, Rings = 1 }, m, V(0f, y + 0.5f * h, 0f));
        Ring(R * 0.93f, R * 0.78f, 0f, 0.009f, steel);
        Ring(R, R * 0.93f, 0.009f, 0.007f, MeshKit.Mat(green, 0.35f, 0.2f));
        Ring(R, R, 0.016f, 0.012f, MeshKit.Mat(green, 0.35f, 0.2f));
        Ring(R, R, 0.028f, 0.122f, MeshKit.Mat(dark, 0.32f, 0.25f));
        Ring(R, R, 0.150f, 0.010f, MeshKit.Mat(green, 0.35f, 0.2f));
        Ring(R * 0.80f, R, 0.160f, 0.018f, steel);
        Ring(R * 0.84f, R * 0.84f, 0.178f, 0.005f, steel);
        MeshKit.Add(Root, new CylinderMesh { TopRadius = 0.011f, BottomRadius = 0.011f, Height = 0.0012f, RadialSegments = 14, Rings = 1 }, MeshKit.Mat(new Color("15181a"), 0.9f), V(0f, H - 0.0014f, 0.013f), null, "Otwor").Visible = false;
        _tab = MeshKit.Pivot(Root, V(0f, H - 0.001f, 0f), "Zawleczka");
        MeshKit.Box(_tab, V(0.013f, 0.0022f, 0.024f), green, V(0f, 0.0012f, -0.004f));

        // z obu stron to samo: ropucha i nazwa pionowo
        foreach (float s in new[] { -1f, 1f })
        {
            var side = MeshKit.Pivot(Root, Vector3.Zero, s < 0f ? "Przod" : "Tyl");
            side.RotationDegrees = V(0f, s < 0f ? 180f : 0f, 0f);
            void Blob(Color c, Vector3 at, Vector3 size) => PitchProps.Quiet(MeshKit.Ball(side, size, c, at));
            Blob(toad, V(0f, 0.131f, R - 0.003f), V(0.040f, 0.023f, 0.012f));
            foreach (float e in new[] { -1f, 1f })
            {
                Blob(toad, V(e * 0.011f, 0.142f, R - 0.003f), V(0.014f, 0.014f, 0.012f));
                Blob(new Color("fdf8e4"), V(e * 0.011f, 0.143f, R + 0.0015f), V(0.009f, 0.009f, 0.006f));
                Blob(dark, V(e * 0.011f, 0.143f, R + 0.0040f), V(0.004f, 0.005f, 0.002f));
            }
            PitchProps.Quiet(MeshKit.Box(side, V(0.022f, 0.0016f, 0.002f), dark, V(0f, 0.127f, R + 0.0028f)));
            var t = ClassroomProps.Text(side, "KUMULATOR", 0.0165f, yellow, V(0f, 0.068f, R + 0.0012f), V(0f, 0f, 90f));
            t.Font = UiKit.PlainBold;
            t.Shaded = true;
        }
    }

    /// Zawleczka podniesiona i dziura w wieczku.
    public bool Open
    {
        set
        {
            _tab.RotationDegrees = V(value ? 14f : 0f, 0f, 0f);
            Root.GetNode<Node3D>("Otwor").Visible = value;
        }
    }

    static Vector3 V(float x, float y, float z) => new(x, y, z);
}
