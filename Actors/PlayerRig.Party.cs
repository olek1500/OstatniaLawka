using Godot;

namespace OstatniaLawka;

/// Wigilia: lewa ręka bierze termos i przechyla go nad pustym kubeczkiem. Ten sam klawisz co spluwka, która na Wigilię nie wchodzi.
/// Uniesienie trzyma to samo pole co książka w bibliotece (_book), bo lewa ręka jest jedna. Tylko ten plik zapisuje G.P.Raise.
public partial class PlayerRig
{
    const float ThermosUp = 0.42f, ThermosDown = 0.30f, ThermosGrab = 0.34f, ThermosTilt = 0.74f;   // Grab, Tilt: w tych częściach ruchu dłoń łapie i przechyla
    const float ThermosH = 0.252f, ThermosR = 0.041f;
    /// Domyślny punkt spojrzenia na Wigilii: środek stołu.
    static readonly Vector3 PartyLook = new(-1.62f, 0.78f, -0.9f);
    // Termos stoi w dłoni osią wzdłuż kciuka. Początek układu termosu to środek dna.
    static readonly Transform3D ThermosInHand = new(new Basis(new Vector3(0f, -1f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f)), new Vector3(-0.125f, -0.060f, -0.036f));
    static readonly Transform3D ThermosRest = new(new Basis(Vector3.Up, 0.10f), PartyPlan.Thermos);
    static readonly Transform3D ThermosHigh = Tilted(-0.55f, PartyPlan.CupAt[0] + new Vector3(-0.045f, 0.245f, 0.012f));
    static readonly Transform3D ThermosPour = Tilted(-1.48f, PartyPlan.CupAt[0] + new Vector3(-0.012f, 0.205f, 0.004f));

    Node3D _thermos = null!, _stream = null!;
    MeshInstance3D _splash = null!;

    Vector3 Home => _party ? PartyLook : HomeLook;
    bool _party;                                       // ta lekcja to Wigilia

    /// Termos przechylony o kąt w prawo, z wylewem w punkcie spout.
    static Transform3D Tilted(float angle, Vector3 spout)
    {
        var b = new Basis(new Vector3(-0.10f, 0f, 1f).Normalized(), angle);
        return new Transform3D(b, spout - b.Y * ThermosH);
    }

    /// Multiplayer: termos jest jeden na stół, więc rig rysuje go tylko wtedy, gdy stoi przed lokalnym graczem.
    public bool ThermosHere { set => _thermos.Visible = value; }

    /// Gdzie jest termos przy uniesieniu k (0 = stoi, 1 = leje), w układzie ławki z gry solo.
    public static Transform3D ThermosAt(float k)
    {
        if (k < ThermosGrab) return ThermosRest;
        float up = Smooth((k - ThermosGrab) / (ThermosTilt - ThermosGrab)), tilt = Smooth((k - ThermosTilt) / (1f - ThermosTilt));
        var pose = Mix(ThermosRest, ThermosHigh, up);
        pose.Origin += new Vector3(0f, 0.05f * Mathf.Sin(up * Mathf.Pi), 0f);
        return Mix(pose, ThermosPour, tilt);
    }

    public static Node3D MakeThermos(Node3D parent)
    {
        var _thermos = MeshKit.Pivot(parent, PartyPlan.Thermos, "Termos");
        var steel = MeshKit.NewMat(new Color("aeb6bd"), 0.32f, 0.75f);
        var green = MeshKit.NewMat(new Color("2f6b4a"), 0.5f);
        void Ring(float r0, float r1, float y0, float y1, Material m) => MeshKit.Add(_thermos, new CylinderMesh { BottomRadius = r0, TopRadius = r1, Height = y1 - y0, RadialSegments = 28 }, m, new Vector3(0f, (y0 + y1) * 0.5f, 0f));
        Ring(ThermosR * 0.96f, ThermosR, 0f, 0.016f, steel);
        Ring(ThermosR, ThermosR, 0.016f, 0.186f, green);
        Ring(ThermosR, 0.030f, 0.186f, 0.212f, steel);
        Ring(0.029f, 0.029f, 0.212f, 0.238f, steel);
        Ring(0.026f, 0.024f, 0.238f, ThermosH, MeshKit.NewMat(Palette.Ink, 0.6f));
        // plaster z napisem: kto pyta, ten nie dostanie
        MeshKit.Box(_thermos, new Vector3(0.052f, 0.030f, 0.004f), Palette.Paper, new Vector3(0f, 0.118f, ThermosR - 0.0005f), new Vector3(0f, 0f, -4f));
        var tag = new Label3D { Text = "HERBATA", FontSize = 40, PixelSize = 0.00026f, Modulate = Palette.Ink, OutlineSize = 0, Shaded = true, Position = new Vector3(0f, 0.118f, ThermosR + 0.0022f), RotationDegrees = new Vector3(0f, 0f, -4f) };
        _thermos.AddChild(tag);
        return _thermos;
    }

    void BuildParty()
    {
        _thermos = MakeThermos(this);
        var water = MeshKit.NewMat(new Color(0.86f, 0.94f, 1f, 0.72f), 0.08f);
        water.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        water.EmissionEnabled = true;
        water.Emission = new Color("cfe4f2");
        water.EmissionEnergyMultiplier = 0.25f;
        _stream = MeshKit.Pivot(this, Vector3.Zero, "Struga");
        var jet = MeshKit.Add(_stream, new CylinderMesh { BottomRadius = 0.0034f, TopRadius = 0.0062f, Height = 1f, RadialSegments = 10 }, water, new Vector3(0f, -0.5f, 0f));
        jet.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _splash = MeshKit.Add(this, new CylinderMesh { BottomRadius = 0.017f, TopRadius = 0.010f, Height = 0.007f, RadialSegments = 14 }, water, Vector3.Zero);
        _splash.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        ResetParty(false);
    }

    /// Wołane, gdy G.P.On ma jeszcze wartość z poprzedniej lekcji, dlatego dostaje ją z planu zajęć.
    void ResetParty(bool on)
    {
        _thermos.Visible = on;
        _thermos.Transform = ThermosRest;
        _stream.Visible = _splash.Visible = false;
    }

    /// Trzymanie podnosi i leje, puszczenie odstawia. Schylenie się albo kaszel też odstawia.
    void UpdatePour(float dt)
    {
        var i = G.In;
        if (!i.Tube) _bookLatch = false;
        bool can = _coughT <= 0f && _ventT <= 0f && !i.Duck && _duck < 0.2f;
        if (!_aiming)
        {
            if (i.Tube && !_bookLatch && can && !_wantRaise && _raise < Handover && _reachT <= 0f && !_fanning && _pouchT < 0f)
            {
                if (G.P.Queue[0].On) _aiming = true;
                else { _bookLatch = true; Bus.RaiseToast("Nikt teraz nie podaje kubeczka"); }
            }
        }
        else if (!can) { _aiming = false; _bookLatch = true; }
        else if (!i.Tube) _aiming = false;
        _book = Mathf.MoveToward(_book, _aiming ? 1f : 0f, dt / (_aiming ? ThermosUp : ThermosDown));
    }

    // ===================== obraz =====================

    /// Dłoń idzie do termosu, podnosi go nad kubeczek i przechyla.
    Transform3D PourHand(Transform3D rest, float dt)
    {
        _bookVis = MeshKit.Damp(_bookVis, _book, 26f, dt);
        if (_bookVis < 0.002f) { _thermos.Transform = ThermosRest; return rest; }
        var grab = ThermosInHand.AffineInverse();
        if (_bookVis < ThermosGrab)
        {
            _thermos.Transform = ThermosRest;
            return Mix(rest, ThermosRest * grab, Smooth(_bookVis / ThermosGrab));
        }
        var pose = ThermosAt(_bookVis);
        if (G.P.Pouring) pose.Origin += new Vector3(0f, 0.0016f * Mathf.Sin(_time * 31f), 0f);
        _thermos.Transform = pose;
        return pose * grab;
    }

    bool ThermosInGrip => _bookVis >= ThermosGrab * 0.8f;

    void UpdatePartyModel()
    {
        bool pour = G.P.Pouring && _phase == GamePhase.Playing;
        if (_stream.Visible != pour) _stream.Visible = _splash.Visible = pour;
        if (!pour) return;
        var spout = _thermos.Transform * new Vector3(0f, ThermosH, 0f);
        float level = PartyPlan.TopY + 0.010f + (PartyPlan.CupH - 0.016f) * Mathf.Min(G.P.Fill, 1f);
        _stream.Transform = new Transform3D(Basis.FromScale(new Vector3(1f + 0.12f * Mathf.Sin(_time * 47f), Mathf.Max(0.01f, spout.Y - level), 1f)), spout);
        _splash.Position = new Vector3(spout.X, level + 0.002f, spout.Z);
        _splash.Scale = Vector3.One * (1f + 0.25f * Mathf.Sin(_time * 53f));
    }
}
