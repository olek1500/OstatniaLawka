using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Pobudka pod Grompem po złym vapie: gracz leży przed wejściem, wstaje, maca się po kieszeniach, kupuje nowego vape'a i wychodzi z nim na mróz.
public partial class Yard
{
    const float LieY = 0.165f, RiseFor = 1.7f, StrollPace = 1.15f, StrollStride = 0.19f;
    /// Od tylu sekund ma nowego vape'a w dłoni przy ladzie.
    public const float TakeAt = 1.25f;

    static readonly Vector3 LieAt = V(-4.55f, LieY, 44.35f), StandAt = V(-3.75f, 0f, 44.35f), PuffSpot = V(-3.05f, 0f, 44.55f);
    static readonly Transform3D LiesBack = new(new Basis(V(0f, 0f, -1f), V(1f, 0f, 0f), V(0f, -1f, 0f)) * new Basis(Vector3.Up, 0.12f), LieAt);
    static readonly Vector3[] InAgain = { StandAt, V(-4.6f, 0f, 44.05f), V(-5.6f, 0f, 44f), V(-10.6f, 0f, 44f) };
    static readonly Vector3[] OutAgain = { V(-7.4f, 0f, 44f), V(-5.6f, 0f, 44f), V(-4.2f, 0f, 44.2f), PuffSpot };
    static readonly Vector3 Counter = InShop(2.69f, 1.0f, -1.42f);

    Node3D _fresh = null!, _stand = null!, _freshInHand = null!;
    StandardMaterial3D _freshLed = null!;
    HandModel _buyHand = null!;
    MeshInstance3D _buyArm = null!;
    bool _alone;                                  // kadr oczami gracza: jego samego nie widać

    static bool Woken(YardAct act) => act >= YardAct.Wake;

    /// Punkt z układu sklepu w układzie placu.
    static Vector3 InShop(float x, float y, float z) => YardShop.DoorAt + V(z, y, -x);

    // kadry
    public static Vector3 WakeEye => World(V(-3.02f, 0.34f, 44.36f));
    public static Vector3 WakeLook => World(V(-6.0f, 3.20f, 45.75f));
    public static Vector3 WakeSide => World(V(-1.35f, 0.85f, 46.35f));
    public static Vector3 WakeSideLook => World(V(-4.15f, 0.62f, 44.35f));
    public static Vector3 RiseSide => World(V(-1.35f, 1.42f, 46.05f));
    public static Vector3 RiseLook => World(V(-4.0f, 1.22f, 44.30f));
    public static Vector3 BuyEye => World(InShop(2.42f, 1.60f, -0.62f));
    public static Vector3 BuyLook => World(Counter + V(-0.06f, 0.10f, 0.02f));
    public static Vector3 FreshSide => World(V(-0.55f, 1.40f, 42.95f));
    public static Vector3 FreshLook => World(V(-3.65f, 1.86f, 45.05f));
    public static Vector3 ToadLook => World(V(-5.9f, 3.35f, 46.95f));

    /// Kadr oczami gracza: postać znika.
    public void Unseen(bool on)
    {
        _alone = on;
        if (_built) Settle();
    }

    void BuildWake()
    {
        // stojak z nowymi vape'ami na ladzie, widać go tylko przy zakupie
        _stand = MeshKit.Pivot(this, Counter, "StojakZVapeami");
        _stand.RotationDegrees = V(0f, 90f, 0f);
        MeshKit.Box(_stand, V(0.27f, 0.020f, 0.12f), new Color("f4ead2"), V(0f, 0.010f, 0f));
        MeshKit.Box(_stand, V(0.27f, 0.20f, 0.010f), new Color("0f5a35"), V(0f, 0.115f, -0.055f), V(-8f, 0f, 0f));
        void Tag(string t, float h, Color c, float y)
        {
            var l = ClassroomProps.Text(_stand, t, h, c, V(0f, y, -0.055f + 0.0075f - 0.14f * (y - 0.115f)), V(-8f, 0f, 0f));
            l.Font = UiKit.PlainBold;
            l.DoubleSided = false;
        }
        Tag("NOWE VAPE'Y", 0.030f, new Color("fff4cf"), 0.190f);
        Tag("39,99  nie patrzą", 0.020f, new Color("ffd23c"), 0.158f);
        Color[] colors = { new("3f9fd8"), new("3fc27a"), new("f07ab0") };
        for (int i = 0; i < 3; i++)
        {
            var v = Device(_stand, colors[i], out var led);
            v.Transform = new Transform3D(new Basis(Vector3.Back, -Mathf.Pi / 2f), V((i - 1) * 0.082f, 0.082f, 0.005f));
            if (i == 1) _fresh = v;
        }
        _freshInHand = Device(_me.GetNode<Node3D>("DlonP"), colors[1], out _freshLed);
        _freshInHand.Position = V(-0.004f, -0.036f, -0.062f);
        _buyHand = new HandModel(this, 1f, Me.Skin, Me.Top, Me.Top.Darkened(0.28f), "DlonPrzyLadzie");
        _buyArm = MeshKit.Cyl(this, 0.066f, 0.047f, 1f, Me.Top, Vector3.Zero, null, 20, "RamiePrzyLadzie");
        _buyHand.Root.Visible = _buyArm.Visible = _stand.Visible = _freshInHand.Visible = false;
    }

    /// Taki sam kształt jak vape gracza z przyjazdu, w innym kolorze. Ustnik po stronie -X.
    static Node3D Device(Node3D parent, Color c, out StandardMaterial3D led)
    {
        var p = MeshKit.Pivot(parent, Vector3.Zero, "NowyVape");
        MeshKit.Box(p, V(0.105f, 0.026f, 0.040f), c, V(0.010f, 0f, 0f));
        MeshKit.Box(p, V(0.030f, 0.016f, 0.022f), Palette.VapeTip, V(-0.056f, 0f, 0f));
        led = MeshKit.NewMat(Palette.VapeLed, 0.4f, 0f, 1f);
        MeshKit.Add(p, new BoxMesh { Size = V(0.034f, 0.004f, 0.012f) }, led, V(0.030f, 0.0145f, 0f));
        return p;
    }

    void WakeStart(YardAct act)
    {
        _speed = _pace = 0f;
        (_meAt, _meYaw) = act switch
        {
            YardAct.Wake or YardAct.Rise => (StandAt, Mathf.DegToRad(-62f)),
            YardAct.Again => (InAgain[0], Heading(InAgain, 0f)),
            YardAct.Buy => (InShop(2.42f, 0f, -0.62f), 0f),
            _ => (OutAgain[0], Heading(OutAgain, 0f)),
        };
        Done = act == YardAct.Wake;
    }

    static float FreshYaw => Mathf.Atan2(-(FreshSide - World(PuffSpot)).X, -(FreshSide - World(PuffSpot)).Z);

    void Stroll(float dt)
    {
        switch (_act)
        {
            case YardAct.Rise: Done = _t >= RiseFor; break;
            case YardAct.Buy: Done = _t >= TakeAt + 1.1f; break;
            case YardAct.Again or YardAct.Fresh:
            {
                var way = _act == YardAct.Again ? InAgain : OutAgain;
                float left = Length(way) - _dist;
                _pace = MeshKit.Damp(_pace, _act == YardAct.Fresh ? Mathf.Clamp(left * 2.6f, 0.3f, StrollPace) : StrollPace, 5f, dt);
                if (left <= 0.01f) _pace = 0f;
                _dist += _pace * dt;
                _meAt = Along(way, _dist);
                _meAt.Y = 0.045f * Smooth(-4.8f, -5.4f, _meAt.X) * (1f - 0.4f * Smooth(-6.3f, -6.7f, _meAt.X));
                Turn(_act == YardAct.Fresh && left < 0.7f ? FreshYaw : Heading(way, _dist), 6f, dt);
                if (left <= (_act == YardAct.Again ? 2.6f : 0.01f)) Done = true;
                break;
            }
        }
    }

    /// Bierze bucha z nowego: tym razem dym jest po prostu biały.
    public void FreshPuff() => _vapeT = VapeTime;

    void PoseWoken(StudentModel m, float dt, float syl)
    {
        float c = _time;
        if (_act is YardAct.Wake or YardAct.Rise)
        {
            // ze śniegu na nogi, a potem ręce szukają po kieszeniach
            float up = _act == YardAct.Rise ? Smooth(0f, 1.3f, _t) : 0f, pat = _act == YardAct.Rise ? Smooth(1.5f, 1.9f, _t) : 0f;
            var stands = new Transform3D(new Basis(Vector3.Up, _meYaw), _meAt);
            m.Transform = up <= 0f ? LiesBack : up >= 1f ? stands : LiesBack.InterpolateWith(stands, up).Translated(V(0f, 0.10f * Mathf.Sin(up * Mathf.Pi), 0f));
            m.Lay = 1f - up;
            m.AnkleL = V(-0.24f, -0.005f, 0.060f);
            m.AnkleR = V(0.18f, 0.075f, 0.060f);
            m.Stride = 0f;
            m.Omega = 8f;
            m.Put(Ch.Lean, Mathf.Lerp(0f, 4f, up) + 14f * Mathf.Sin(up * Mathf.Pi));
            float side = Mathf.Sin(c * 4.2f), hip = 0.035f * Mathf.Abs(Mathf.Sin(c * 8.4f));
            m.HandL(V(-0.58f, 1.22f, 0.085f).Lerp(V(-0.285f, 0.735f, -0.05f), up).Lerp(V(-0.185f - hip, 0.83f + 0.07f * side, -0.115f), pat), V(-80f, 20f, 0f).Lerp(V(-60f, -20f, 0f), up), 0.15f);
            m.HandR(V(0.54f, 1.04f, 0.085f).Lerp(V(0.285f, 0.735f, -0.05f), up).Lerp(V(0.185f + hip, 0.83f - 0.07f * side, -0.115f), pat), V(-80f, -20f, 0f).Lerp(V(-60f, 20f, 0f), up), 0.15f);
            m.Put(Ch.LookYaw, Mathf.Lerp(14f, 24f * Mathf.Sin(c * 1.4f) * pat, up));
            m.Put(Ch.LookPitch, Mathf.Lerp(4f, 6f + 22f * pat * (_mouth > 0f ? 0.2f : 1f), up));
            m.Put(Ch.LookRoll, Mathf.Lerp(-8f, 0f, up));
            float lid = Mathf.Lerp(0.38f + 0.16f * Mathf.Sin(c * 1.1f), 0.72f, up);
            m.Face(-0.35f * up, syl, 0.5f * pat, 0.45f * pat, lid);
            return;
        }
        float go = Mathf.Clamp(_pace / StrollPace, 0f, 1f);
        m.Transform = new Transform3D(new Basis(Vector3.Up, _meYaw), _meAt);
        m.Gait += Mathf.Tau * _pace * dt / (4f * StrollStride);
        m.Stride = Mathf.Lerp(0.03f, StrollStride, go);
        Hang(m, 0.12f * go);
        m.Put(Ch.Lean, 7f * go);
        m.Put(Ch.Side, 3.5f * Mathf.Sin(m.Gait) * go);
        m.Face(_act == YardAct.Fresh ? 0.45f : -0.1f, syl, 0f, 0f, 0.62f);
        if (_act != YardAct.Fresh) return;
        var carry = V(0.17f, 1.06f + 0.010f * go * Mathf.Sin(2f * m.Gait), -0.27f);
        float t = VapeTime - _vapeT, up2 = 0f, blow = 0f;
        if (_vapeT > 0f)
        {
            up2 = Smooth(0f, 0.42f, t) * (1f - Smooth(1.55f, 2.0f, t));
            blow = Smooth(1.75f, 1.95f, t) * (1f - Smooth(3.15f, 3.35f, t));
            m.Face(blow > 0.4f ? 0f : 0.2f, blow > 0.4f ? 0.34f : 0f, blow, -0.1f, t is > 0.45f and < 1.5f ? 0.25f : 0.7f);
            m.Put(Ch.LookYaw, 34f * blow);
            m.Put(Ch.LookPitch, -8f * blow);
        }
        m.HandR(carry.Lerp(m.HeadPoint(V(0.085f, -0.108f, -0.205f)), up2), V(-6f, 30f, 0f).Lerp(V(12f, 62f, 8f), up2), 0.82f);
        _freshLed.EmissionEnergyMultiplier = _vapeT > 0f && t is > 0.45f and < 1.5f ? 5f : 0.8f;
    }

    /// Woła Settle po każdej pozie: czyj vape gdzie leży i ręka przy ladzie.
    void ShowFresh()
    {
        bool buys = _act == YardAct.Buy;
        if (Woken(_act) && (_alone || buys)) _me.Visible = _bag.Visible = false;
        _freshInHand.Visible = _act == YardAct.Fresh;
        _stand.Visible = _buyHand.Root.Visible = _buyArm.Visible = buys;
        if (!buys) return;
        // dłoń sięga z dołu, zamyka się na środkowym i wraca z nim do kamery
        var eye = BuyEye - Layout.YardOrigin;
        Vector3 on = Counter + V(0.045f, 0.088f, -0.004f), rest = eye + V(-0.16f, -0.56f, -0.30f), show = eye + V(-0.44f, -0.29f, -0.030f);
        float reach = Smooth(0.15f, TakeAt - 0.15f, _t), back = Smooth(TakeAt + 0.1f, TakeAt + 0.85f, _t), grip = Smooth(TakeAt - 0.25f, TakeAt, _t);
        var at = rest.Lerp(on, reach).Lerp(show, back);
        var frame = HandModel.Frame(at, V(-1f, 0.10f, 0.22f), V(0.05f, 1f, 0.35f), 1f);
        _buyHand.Root.Transform = frame;
        _buyHand.Snap(Mathf.Lerp(0.18f, 0.62f, grip), Mathf.Lerp(0.18f, 0.66f, grip), Mathf.Lerp(0.2f, 0.70f, grip), Mathf.Lerp(0.1f, 0.5f, grip), 0.3f);
        Vector3 a = _buyHand.Elbow, d = eye + V(0.05f, -0.34f, -0.24f) - a;
        float len = Mathf.Max(0.02f, d.Length());
        var y = d / len;
        var x = y.Cross(Vector3.Back).Normalized();
        _buyArm.Transform = new Transform3D(new Basis(x, y * len, x.Cross(y)), a + 0.5f * d);
        var stood = _stand.Transform * new Transform3D(new Basis(Vector3.Back, -Mathf.Pi / 2f), V(0f, 0.082f, 0.005f));
        var grab = HandModel.Frame(on, V(-1f, 0.10f, 0.22f), V(0.05f, 1f, 0.35f), 1f);
        _fresh.Transform = _stand.Transform.AffineInverse() * (_t < TakeAt ? stood : frame * grab.AffineInverse() * stood);
    }
}
