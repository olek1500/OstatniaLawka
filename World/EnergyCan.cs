using Godot;

namespace OstatniaLawka;

/// Energol: smukła puszka 250 ml w skośne pola, na zmianę niebieskie i srebrnoszare. Bez żadnych napisów i znaczków,
/// z każdej strony taka sama. Stoi na y = 0, oś w górę.
public sealed class EnergyCan
{
    public const float H = 0.168f, R = 0.029f;
    const float Neck = 0.0240f, Foot = 0.0235f, Lid = H - 0.003f;                       // promień szyjki i stopki, wysokość wieczka
    const float Low = 0.007f, Mid = 0.080f, High = 0.158f, Zig = 0.012f, Slant = 40f;   // dół, środek i góra nadruku, ząb środkowej granicy, skos pionowych (stopnie na całą wysokość)
    const int Fields = 4, Cols = 9;                                                     // pola na obwodzie (parzyście), słupki siatki w polu
    static ArrayMesh? _skin;
    public readonly Node3D Root;
    readonly Node3D _tab;

    public EnergyCan(Node3D parent, string name)
    {
        var blue = MeshKit.Mat(new Color("1d4f9e"), 0.30f, 0.25f);
        var steel = MeshKit.Mat(new Color("d3d9df"), 0.26f, 0.30f);
        Root = MeshKit.Pivot(parent, Vector3.Zero, name);
        Root.AddChild(new MeshInstance3D { Name = "Blacha", Mesh = _skin ??= Skin(blue, MeshKit.Mat(new Color("aab4c0"), 0.30f, 0.30f), steel) });

        // stopka z wklęsłym dnem, wywinięty rant i wieczko
        MeshKit.Add(Root, new TorusMesh { InnerRadius = Foot - 0.005f, OuterRadius = Foot, Rings = 36, RingSegments = 10 }, steel, V(0f, 0.0025f, 0f));
        MeshKit.Add(Root, Disc(Foot - 0.003f, 0.002f), steel, V(0f, 0.004f, 0f));
        MeshKit.Add(Root, new TorusMesh { InnerRadius = Neck - 0.0024f, OuterRadius = Neck + 0.0012f, Rings = 36, RingSegments = 10 }, steel, V(0f, H - 0.0018f, 0f));
        MeshKit.Add(Root, Disc(Neck - 0.001f, 0.002f), steel, V(0f, Lid - 0.001f, 0f));
        var hole = MeshKit.Add(Root, Disc(0.0075f, 0.0008f), MeshKit.Mat(new Color("15181a"), 0.9f), V(0f, Lid, 0.0125f), null, "Otwor");
        hole.Scale = V(1.2f, 1f, 1f);
        hole.Visible = false;

        // niebieska zawleczka z uchem na palec
        _tab = MeshKit.Pivot(Root, V(0f, Lid + 0.0004f, 0f), "Zawleczka");
        MeshKit.Add(_tab, new BoxMesh { Size = V(0.0115f, 0.0016f, 0.011f) }, blue, V(0f, 0.0010f, 0.0005f));
        MeshKit.Add(_tab, new TorusMesh { InnerRadius = 0.0034f, OuterRadius = 0.0064f, Rings = 20, RingSegments = 8 }, blue, V(0f, 0.0010f, -0.0095f)).Scale = V(1f, 0.6f, 1.25f);
        MeshKit.Add(_tab, Disc(0.0022f, 0.0010f), steel, V(0f, 0.0022f, 0.0005f));
    }

    /// Zawleczka podniesiona i dziura w wieczku.
    public bool Open
    {
        set
        {
            _tab.RotationDegrees = V(value ? 16f : 0f, 0f, 0f);
            Root.GetNode<Node3D>("Otwor").Visible = value;
        }
    }

    /// Ścianka w jednej siatce: osobna powierzchnia na każdy kolor, sąsiednie pola mają wspólne wierzchołki na granicy.
    static ArrayMesh Skin(Material blue, Material silver, Material steel)
    {
        var mesh = new ArrayMesh();
        for (int color = 0; color < 3; color++)
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            st.SetMaterial(color == 0 ? blue : color == 1 ? silver : steel);
            for (int k = 0; k < Fields; k++)
            {
                float zig = k % 2 == 0 ? Zig : -Zig;
                if (color == 2)
                {
                    Field(st, k, 0.0025f, Low, 0f, 4);
                    Field(st, k, H - 0.002f, High, 0f, 4);
                }
                else Field(st, k, k % 2 == color ? High : Low, Mid, zig, 12);
            }
            st.Index();
            st.Commit(mesh);
        }
        return mesh;
    }

    /// Jedno pole: od poziomego brzegu edge do granicy inner, która na szerokości pola przechodzi od -zig do +zig.
    static void Field(SurfaceTool st, int k, float edge, float inner, float zig, int rows)
    {
        void Point(int i, int j)
        {
            // rzędy gęściej przy brzegu, bo tam ścianka się zwęża
            float s = i / (float)Cols, t = j / (float)rows, y = Mathf.Lerp(edge, inner + zig * (2f * s - 1f), t * t);
            float a = Mathf.DegToRad((k + s) * 360f / Fields + Slant * (Mathf.Clamp(y, Low, High) - Mid) / (High - Low));
            float slope = (Radius(y + 0.0004f) - Radius(y - 0.0004f)) / 0.0008f;
            var side = V(Mathf.Sin(a), 0f, Mathf.Cos(a));
            st.SetNormal((side - Vector3.Up * slope).Normalized());
            st.AddVertex(side * Radius(y) + Vector3.Up * y);
        }
        int near = edge > inner ? 0 : 1, far = 1 - near;   // przód trójkąta zawsze na zewnątrz
        for (int i = 0; i < Cols; i++)
            for (int j = 0; j < rows; j++)
            {
                Point(i, j + near); Point(i + 1, j + near); Point(i + 1, j + far);
                Point(i, j + near); Point(i + 1, j + far); Point(i, j + far);
            }
    }

    /// Promień ścianki na wysokości y: zaokrąglony dół, prosty walec, łagodna szyjka.
    static float Radius(float y)
        => y < Mid ? Mathf.Lerp(Foot, R, Mathf.Sin(Mathf.Clamp((y - 0.0025f) / 0.012f, 0f, 1f) * Mathf.Pi * 0.5f)) : Mathf.Lerp(R, Neck, Mathf.SmoothStep(0.143f, 0.163f, y));

    static CylinderMesh Disc(float r, float h) => new() { TopRadius = r, BottomRadius = r, Height = h, RadialSegments = 32, Rings = 1 };

    static Vector3 V(float x, float y, float z) => new(x, y, z);
}
