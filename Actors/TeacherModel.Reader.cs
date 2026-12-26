using Godot;

namespace OstatniaLawka;

/// Strój i rekwizyty bibliotekarki: przygarbiona sylwetka w swetrze, okulary na łańcuszku, pieczątka i niesione książki.
/// Domyślnie wyłączone, ustawia je Librarian.
public partial class TeacherModel
{
    public bool Reader;                         // przed Construct
    public bool StampInHand;                    // pieczątka w prawej dłoni
    public int Stack;                           // ile książek niesie przed sobą, 0..3
    public bool BookInHand;                     // jedna książka w prawej dłoni

    Node3D _stampTool = null!, _oneBook = null!;
    readonly Node3D[] _stack = new Node3D[3];

    static Figure ReaderFigure() => new()
    {
        H = 1.60f, HeadH = 0.36f, HeadW = 0.153f, HeadD = 0.163f, Neck = 0.075f, NeckR = 0.044f, Torso = 0.47f,
        Sx = 0.172f, Cx = 0.158f, Cz = 0.135f, Wx = 0.146f, Wz = 0.122f, Hx = 0.196f, Hz = 0.158f,
        ArmR = 0.041f, LegR = 0.050f, ArmK = 1.0f, Stoop = 9f, Coat = 0.2f, Jaw = 0.2f, Eye = 1.02f, Ear = 0.85f,
        Step = 16f, Waddle = 1.6f, Swing = 0.6f, Lid = 34f, Brow = 5f, BrowThick = 0.0125f, ArmOut = 10f,
        Pose = Stance.Slouch, Tone = 0, Iris = new("4a5a72"), Shoes = new("5b3a2a"),
    };

    /// Świat: środek niesionego stosu, żeby dłonie wiedziały, gdzie go podtrzymać.
    public Vector3 StackAt(float side) => _torso.ToGlobal(new Vector3(side * 0.10f, 0.115f, -0.27f));

    void DressReader()
    {
        // łańcuszek od okularów: od zauszników luźno za kark
        float side = _headLoft.At(_headLoft.TAt(_eyeY)).x + 0.008f;
        var gold = MeshKit.Mat(new Color("d9b45a"), 0.35f, 0.4f);
        foreach (float s in new[] { -1f, 1f })
            for (int i = 0; i < 11; i++)
            {
                float k = i / 10f, sag = Mathf.Sin(k * Mathf.Pi);
                var at = new Vector3(s * Mathf.Lerp(side, 0.045f, k * k), _eyeY - 0.235f * Mathf.Sin(k * Mathf.Pi * 0.62f), Mathf.Lerp(-0.045f, 0.075f, k) - 0.02f * sag);
                Quiet(MeshKit.Add(_head, new SphereMesh { Radius = 0.0068f, Height = 0.0136f, RadialSegments = 8, Rings = 4 }, gold, at));
            }

        // pieczątka: drewniana gałka i płytka
        _stampTool = MeshKit.Pivot(_armR.Wr, new Vector3(-0.012f, -0.105f, -0.012f), "Pieczatka");
        MeshKit.Ball(_stampTool, new Vector3(0.036f, 0.036f, 0.036f), new Color("8c3a35"), new Vector3(0f, 0.012f, 0f));
        MeshKit.Cyl(_stampTool, 0.0085f, 0.012f, 0.045f, new Color("8c3a35"), new Vector3(0f, -0.022f, 0f), null, 12);
        MeshKit.Box(_stampTool, new Vector3(0.062f, 0.017f, 0.040f), Palette.WoodDark, new Vector3(0f, -0.050f, 0f));
        Quiet(MeshKit.Box(_stampTool, new Vector3(0.056f, 0.005f, 0.034f), new Color("5a3f96"), new Vector3(0f, -0.060f, 0f)));

        for (int i = 0; i < _stack.Length; i++)
        {
            _stack[i] = Volume(_torso, ReadingRoom.Covers[(i * 3 + 5) % ReadingRoom.Covers.Length]);
            _stack[i].Position = new Vector3(0.012f * (i % 2), 0.14f + 0.046f * i, -0.27f);
            _stack[i].RotationDegrees = new Vector3(0f, 90f + 7f * (i - 1), 0f);
        }
        _oneBook = Volume(_armR.Wr, ReadingRoom.Covers[1]);
        _oneBook.Position = new Vector3(-0.035f, -0.125f, -0.01f);
        _oneBook.RotationDegrees = new Vector3(0f, 0f, 90f);
    }

    static Node3D Volume(Node3D parent, Color c)
    {
        var n = MeshKit.Pivot(parent, Vector3.Zero, "Tom");
        MeshKit.Box(n, new Vector3(0.150f, 0.044f, 0.208f), c, Vector3.Zero);
        MeshKit.Box(n, new Vector3(0.146f, 0.033f, 0.202f), Palette.Paper, new Vector3(0.005f, 0f, 0f));
        return n;
    }

    void PoseReader()
    {
        _stampTool.Visible = StampInHand;
        _oneBook.Visible = BookInHand;
        for (int i = 0; i < _stack.Length; i++) _stack[i].Visible = i < Stack;
    }
}
