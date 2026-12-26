using Godot;

namespace OstatniaLawka;

/// Biblioteka: lewa ręka zdejmuje książkę z regalika przy ławce, trzyma ją nad ramieniem i rzuca tam, gdzie patrzy gracz.
/// Ten sam klawisz co spluwka, która do czytelni nie wchodzi. Pole G.L.Raise i celowanie zapisuje tylko ten plik.
public partial class PlayerRig
{
    const float BookTime = 0.55f, BookBack = 0.28f, BookGrab = 0.42f, BookReady = 0.9f;   // BookGrab: w tej części ruchu dłoń jest przy półce
    const float ThrowSpeed = 8.8f, ThrowUp = 0.2f, ThrowAnim = 0.42f;
    static readonly Vector3 ThrowFrom = new(-0.17f, 0.03f, -0.42f);
    static readonly Transform3D LeftRack = HandModel.Frame(LibraryPlan.Rack + new Vector3(0.12f, LibraryPlan.RackH - 0.03f, 0.10f), new Vector3(-0.72f, -0.20f, -0.66f), new Vector3(0.25f, 0.93f, -0.25f), -1f);
    static readonly Transform3D LeftBook = HandModel.Frame(new Vector3(-0.315f, -0.235f, -0.47f), new Vector3(0.26f, 0.90f, -0.34f), new Vector3(0.93f, -0.20f, 0.30f), -1f);
    static readonly Transform3D LeftThrown = HandModel.Frame(new Vector3(-0.13f, -0.10f, -0.58f), new Vector3(0.25f, 0.30f, -0.92f), new Vector3(0.93f, 0.25f, 0.30f), -1f);
    static readonly Transform3D BookInHand = new(Basis.FromEuler(new Vector3(-0.10f, 0.05f, 0.14f)), new Vector3(0.012f, 0.045f, -0.085f));

    float _book, _bookVis, _throwAge = Long;
    bool _bookLatch;                                       // po rzucie i na pustej półce trzeba puścić klawisz
    Node3D _bookNode = null!, _aimRoot = null!, _aimRing = null!;
    StandardMaterial3D _bookCover = null!, _ringMat = null!;
    readonly Node3D[] _aimDot = new Node3D[13];

    /// Prędkość książki rzuconej przy tym kierunku patrzenia: trochę w górę, żeby leciała łukiem.
    public static Vector3 BookVelocity(Vector3 forward) => (forward + Vector3.Up * ThrowUp).Normalized() * ThrowSpeed;

    void BuildLibrary()
    {
        _bookNode = MeshKit.Pivot(_body, Vector3.Zero, "Ksiazka");
        _bookCover = MeshKit.NewMat(ReadingRoom.Covers[0]);
        MeshKit.Add(_bookNode, new BoxMesh { Size = new Vector3(0.150f, 0.040f, 0.208f) }, _bookCover, Vector3.Zero);
        MeshKit.Box(_bookNode, new Vector3(0.146f, 0.030f, 0.202f), Palette.Paper, new Vector3(0.005f, 0f, 0f));
        MeshKit.Box(_bookNode, new Vector3(0.080f, 0.0412f, 0.045f), Palette.Paper, new Vector3(-0.008f, 0f, -0.035f));
        _bookNode.Visible = false;

        _aimRoot = MeshKit.Pivot(this, Vector3.Zero, "LukRzutu");
        var dark = MeshKit.NewMat(Palette.Ink, 1f);
        var light = MeshKit.NewMat(Palette.Paper, 1f);
        var rim = MeshKit.NewMat(Palette.Ink, 1f);              // widać tylko tył większej kulki, więc robi się obwódka
        rim.CullMode = BaseMaterial3D.CullModeEnum.Front;
        _ringMat = MeshKit.NewMat(Palette.Paper, 1f);
        dark.ShadingMode = light.ShadingMode = rim.ShadingMode = _ringMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        for (int k = 0; k < _aimDot.Length; k++)
        {
            _aimDot[k] = MeshKit.Pivot(_aimRoot, Vector3.Zero);
            Dot(_aimDot[k], 0.046f, rim);
            Dot(_aimDot[k], 0.030f, light);
        }
        // krąg widać też przez regały, bo najlepsze miejsca są właśnie za nimi
        foreach (var (m, order) in new[] { (dark, 1), (_ringMat, 2) })
        {
            m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            m.NoDepthTest = true;
            m.RenderPriority = order;
        }
        _aimRing = MeshKit.Pivot(_aimRoot, Vector3.Zero, "Cel");
        foreach (var (inner, outer, m, y) in new[] { (0.125f, 0.185f, dark, 0f), (0.135f, 0.175f, _ringMat, 0.006f) })
        {
            var r = MeshKit.Add(_aimRing, new TorusMesh { InnerRadius = inner, OuterRadius = outer, Rings = 32, RingSegments = 6 }, m, new Vector3(0f, y, 0f));
            r.Scale = new Vector3(1f, 0.25f, 1f);
            r.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        _aimRoot.Visible = false;
    }

    void ResetLibrary()
    {
        _book = _bookVis = 0f;
        _throwAge = Long;
        _bookLatch = false;
        _bookNode.Visible = _aimRoot.Visible = false;
    }

    /// Jak przy spluwce: trzymanie bierze i celuje, puszczenie rzuca. Schylenie się albo kaszel odkłada książkę na półkę.
    void UpdateBook(float dt)
    {
        var i = G.In;
        if (!i.Tube) _bookLatch = false;
        bool can = _coughT <= 0f && _ventT <= 0f && !i.Duck && _duck < 0.2f;
        if (!_aiming)
        {
            if (i.Tube && !_bookLatch && can && !_wantRaise && _raise < Handover && _book < 0.05f && _reachT <= 0f && !_fanning && _pouchT < 0f)
            {
                if (G.L.Books > 0) { _aiming = true; Bus.RaiseBookTaken(); }
                else { _bookLatch = true; Bus.RaiseToast("Półka jest już pusta"); }
            }
        }
        else if (!can) { _aiming = false; _bookLatch = true; }
        else if (!i.Tube)
        {
            _aiming = false;
            if (_book > BookReady) { ThrowBook(); return; }
        }
        _book = Mathf.MoveToward(_book, _aiming ? 1f : 0f, dt / (_aiming ? BookTime : BookBack));
    }

    void ThrowBook()
    {
        _throwAge = 0f;
        _book = 0f;
        Bus.RaiseBookThrown(Position + _camT * ThrowFrom, BookVelocity(-_camT.Basis.Z));
    }

    void PublishLibrary()
    {
        G.L.Raise = _book;
        G.L.AimFrom = Position + _camT * ThrowFrom;
        G.L.AimVel = BookVelocity(-_camT.Basis.Z);
    }

    // ===================== obraz =====================

    /// Najpierw dłoń idzie do półki, potem z książką nad ramię.
    Transform3D BookHand(Transform3D rest, float dt)
    {
        _throwAge = Mathf.Min(Long, _throwAge + dt);
        _bookVis = _book > 0f || _throwAge > ThrowAnim ? MeshKit.Damp(_bookVis, _book, 22f, dt) : 0f;
        if (_throwAge < ThrowAnim)
        {
            float k = _throwAge / ThrowAnim;
            var held = _camT * LeftBook;
            var gone = _camT * LeftThrown;
            return k < 0.28f ? Mix(held, gone, Smooth(k / 0.28f)) : Mix(gone, rest, Smooth((k - 0.28f) / 0.72f));
        }
        if (_bookVis < 0.002f) return rest;
        if (_bookVis < BookGrab) return Mix(rest, LeftRack, Smooth(_bookVis / BookGrab));
        float up = Smooth((_bookVis - BookGrab) / (1f - BookGrab));
        var pose = Mix(LeftRack, _camT * LeftBook, up);
        pose.Origin += _camT.Basis.Y * (0.05f * Mathf.Sin(up * Mathf.Pi));
        return pose;
    }

    bool BookInGrip => _bookVis >= BookGrab && _throwAge >= ThrowAnim;

    void UpdateBookModel()
    {
        bool held = BookInGrip && (_aiming || _book > 0f);
        if (_bookNode.Visible != held) _bookNode.Visible = held;
        if (held)
        {
            _bookCover.AlbedoColor = ReadingRoom.Covers[Mathf.Clamp(G.L.Lent - G.L.Books, 0, ReadingRoom.Covers.Length - 1)];
            _bookNode.Transform = _left.Root.Transform * BookInHand;
        }

        bool aim = _aiming && _book > 0.75f && _phase == GamePhase.Playing;
        if (_aimRoot.Visible != aim) _aimRoot.Visible = aim;
        if (!aim) return;
        var from = Position + _camT * ThrowFrom;               // w multiplayerze gracz siedzi też przy innych ławkach
        var vel = BookVelocity(-_camT.Basis.Z);
        var f = LibraryPlan.Fly(from, vel, G.S.TeacherPos);
        for (int k = 0; k < _aimDot.Length; k++)
        {
            float t = f.Time * (k + 1.6f + 0.6f * Mathf.PosMod(_time * 1.4f, 1f)) / (_aimDot.Length + 1.6f);
            var p = LibraryPlan.At(from, vel, t);
            _aimDot[k].Position = p - Position;
            _aimDot[k].Scale = Vector3.One * Mathf.Clamp(0.35f + 0.16f * p.DistanceTo(from), 0.3f, 1.3f);
        }
        Vector3 d = f.Rest - Layout.PlayerDesk - Position;
        float far = new Vector2(d.X, d.Z).Length();              // blisko: usłyszy, skąd; trochę dalej: idąc po książkę, zobaczy i gracza
        _ringMat.AlbedoColor = f.Kind is BookHit.Boss or BookHit.Student || far < Library.CloseBy ? Palette.Red : far < Library.InSight ? new Color("f0b43a") : new Color("9fd07a");
        _aimRing.Position = f.Rest - Position + new Vector3(0f, 0.012f, 0f);
        _aimRing.Scale = Vector3.One * (1.25f + 0.08f * Mathf.Sin(_time * 6f));
    }
}
