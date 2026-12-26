using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// None: nic nie leży. Floor: leży pod krzesłem i mruga. Hold: gracz ogląda go z bliska. Puff: zaciąga się i wypuszcza tęczę.
public enum VapeAct { None, Floor, Hold, Puff }

/// Odmowa: kapuś się śmieje, wszyscy idą za Guferem, a gracz zostaje przy stole sam. Prawie sam, bo pod krzesłem kapusia coś leży.
public partial class PubRoom
{
    const float GoPace = 1.25f, GoStep = 0.235f, RiseTime = 0.7f;
    /// Zaciąga się przez tyle sekund, wypuszcza od BlowAt.
    public const float PuffIn = 1.5f, BlowAt = 2.1f;

    static readonly float[] GoAt = { 0.9f, 1.7f, 0.2f, 3.4f };                 // kto kiedy wstaje; kapuś ostatni
    static readonly Vector3 GoOut = V(3.05f, 0f, -0.42f), VapeFloor = V(0.40f, 0.014f, -0.60f);
    static readonly Transform3D VapeLying = new(Rot(Vector3.Up, -32f) * Rot(Vector3.Right, -90f), VapeFloor), VapeHeld = NightProps.Held(NightProps.EvilVape.R, -0.014f);

    float _gone = -1f, _mock, _vapeT, _drift;
    VapeAct _vapeAct;
    NightProps.EvilVape _evil = null!;
    HandModel _evilHand = null!;
    MeshInstance3D _evilArm = null!;
    Node3D _evilRoot = null!;
    YardProps.Puffs _rainbow = null!;
    readonly PubProps.Mug[] _left = new PubProps.Mug[5];
    readonly System.Random _dice = new(41);

    static Vector3[] GoWay(int i)
    {
        var from = Chair(i).Origin;
        return i switch
        {
            0 => new[] { from, V(-1.05f, 0f, -0.75f), V(-0.25f, 0f, -1.32f), V(0.95f, 0f, -1.12f), GoOut },
            1 => new[] { from, V(-0.45f, 0f, -1.15f), V(0.95f, 0f, -1.05f), GoOut },
            2 => new[] { from, V(1.25f, 0f, -0.38f), GoOut },
            _ => new[] { from, V(0.85f, 0f, -0.92f), V(1.60f, 0f, -0.75f), GoOut },
        };
    }

    static float Length(Vector3[] way)
    {
        float d = 0f;
        for (int i = 1; i < way.Length; i++) d += way[i - 1].DistanceTo(way[i]);
        return d;
    }

    static float GoTime(int i) => GoAt[i] + RiseTime + Length(GoWay(i)) / GoPace;

    /// Przy stole nie ma już nikogo.
    public bool Empty { get { if (_gone < 0f) return false; for (int i = 0; i < GoAt.Length; i++) if (_gone < GoTime(i)) return false; return true; } }
    bool Goes(int i) => _gone >= GoAt[i];

    /// Kadry na zły vape: spod stołu i z bliska.
    public static Vector3 UnderFrom => Layout.PubOrigin + V(0.15f, 0.47f, 0.27f);
    public static Vector3 UnderLook => Layout.PubOrigin + VapeFloor + V(0f, 0.12f, 0f);
    public static Vector3 EvilFrom => Layout.PubOrigin + VapeFloor + V(-0.15f, 0.17f, 0.25f);
    public static Vector3 EvilLook => Layout.PubOrigin + VapeFloor + V(0.030f, 0.010f, -0.050f);

    /// Kapuś śmieje się z gracza przez tyle sekund.
    public void Mock(float seconds)
    {
        if (!_staged) return;
        _mock = seconds;
        _sulk = 0f;
        if (_headless) return;
        _guests[Snitch].LaughT = seconds;
        _guests[Snitch].Eyes = Player;
        _guests[Snitch].EyesIn = seconds;
        _guests[Snitch].SipT = _guests[Snitch].SpecsT = -1f;
    }

    /// Wszyscy wstają i wychodzą za Guferem.
    public void Go()
    {
        if (_staged && _gone < 0f) _gone = 0f;
    }

    public void VapeDo(VapeAct act)
    {
        if (!_staged) return;
        _vapeAct = act;
        _vapeT = 0f;
        if (!_headless) PoseVape(0f);
    }

    void ResetAlone()
    {
        _gone = -1f;
        _mock = _vapeT = _drift = 0f;
        _vapeAct = VapeAct.None;
        if (_headless) return;
        foreach (var m in _left) m.Root.Visible = false;
        for (int i = 0; i < _guests.Length; i++) { _guests[i].M.Transform = _guests[i].At; _guests[i].M.Visible = _guests[i].Mug.Root.Visible = true; }
        _evil.Root.Visible = _evilRoot.Visible = false;
        _rainbow.Clear();
    }

    void BuildAlone()
    {
        Color lager = new("e09a2c"), dark = new("4a2413"), honey = new("cf7a24"), foam = new("fbf3e0");
        Color[] beer = { honey, dark, lager, lager, lager };
        for (int i = 0; i < _left.Length; i++)
        {
            _left[i] = new PubProps.Mug(this, beer[i], foam);
            _left[i].Root.Transform = i < 4 ? Chair(i) * new Transform3D(Rot(Vector3.Up, 18f), Rest(i)) : new Transform3D(Rot(Vector3.Up, 30f), MyRest);
            _left[i].Level = i == Snitch ? 0.85f : 0.16f + 0.05f * i;
        }
        _evil = new NightProps.EvilVape(this);
        _evilRoot = MeshKit.Pivot(this, Vector3.Zero, "DlonZeZlymVapem");
        var sleeve = Palette.Clothes[1];
        _evilHand = new HandModel(_evilRoot, 1f, Palette.Skin[0], sleeve, sleeve.Darkened(0.28f), "Dlon");
        _evilHand.Snap(0.74f, 0.76f, 0.80f, 0.55f, 0f);
        _evilArm = MeshKit.Cyl(_evilRoot, 0.060f, 0.046f, 1f, sleeve, Vector3.Zero, null, 20, "Ramie");
        _rainbow = new YardProps.Puffs(this, 220, true, -0.05f, 1.1f, "TeczowyDym");
    }

    void TickAlone(float dt)
    {
        _mock = Mathf.Max(0f, _mock - dt);
        _vapeT += dt;
        if (_gone >= 0f) _gone += dt;
        if (_headless || dt <= 0f) return;
        if (_vapeAct == VapeAct.None) return;
        PoseVape(dt);
        _rainbow.Tick(dt);
    }

    /// Odstawia kufel, wstaje, obchodzi stół i znika za barem.
    void PoseGoing(int i, float dt)
    {
        var g = _guests[i];
        var m = g.M;
        if (!m.Visible) return;
        float t = _gone - GoAt[i], up = Ease(t / RiseTime);
        var way = GoWay(i);
        float len = Length(way), dist = Mathf.Max(0f, t - RiseTime) * GoPace;
        g.Mug.Root.Visible = false;
        _left[i].Root.Visible = true;
        if (dist >= len) { m.Visible = false; return; }
        g.Clock += dt;
        float left = dist;
        int k = 1;
        while (k < way.Length - 1 && left > way[k - 1].DistanceTo(way[k])) left -= way[k - 1].DistanceTo(way[k++]);
        var dir = (way[k] - way[k - 1]).Normalized();
        var at = way[k - 1] + dir * left;
        float yaw = m.Rotation.Y, want = t < RiseTime * 0.6f ? g.At.Basis.GetEuler().Y : Mathf.Atan2(-dir.X, -dir.Z);
        yaw = MeshKit.Damp(yaw, yaw + Mathf.Wrap(want - yaw, -Mathf.Pi, Mathf.Pi), 7f, dt);
        m.Transform = new Transform3D(new Basis(Vector3.Up, yaw), at);

        NightProps.Stand(m);
        m.Stand = up;
        m.Omega = 10f;
        float gait = dist * Mathf.Tau / (4f * GoStep), swing = dist > 0f ? 0.13f * Mathf.Sin(gait) : 0f;
        m.Gait = gait;
        m.Stride = dist > 0f ? GoStep : 0f;
        m.HandL(V(-0.26f, 0.80f, -0.06f - swing), V(-70f, 0f, 0f), 0.35f);
        m.HandR(V(0.26f, 0.80f, -0.06f + swing), V(-70f, 0f, 0f), 0.35f);
        m.Put(Ch.Lean, Mathf.Lerp(24f, 4f, up));
        m.Put(Ch.Side, 2.5f * Mathf.Sin(gait));
        m.Face(0.7f, 0f, 0.2f, 0f, 0.9f);
        if (i != Snitch) return;
        // idzie i ogląda się na gracza ze śmiechem
        var d = m.Transform.AffineInverse() * Eye - m.HeadCenter;
        m.Put(Ch.LookYaw, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), -75f, 75f));
        m.Face(1f, 0.35f + 0.4f * Mathf.Abs(Mathf.Sin(g.Clock * 8.5f)), 0.55f, -0.25f, 0.7f);
        m.AddLean = 1.7f * Mathf.Sin(g.Clock * 17f);
        m.HandL(V(-0.02f, 1.02f, -0.24f), V(20f, -40f, 60f), 0.3f);            // trzyma się za brzuch
    }

    /// Najpierw mruga z podłogi, potem jest w dłoni przed oczami, a na końcu przy ustach.
    void PoseVape(float dt)
    {
        bool held = _vapeAct >= VapeAct.Hold;
        _evil.Root.Visible = true;
        _evilRoot.Visible = held;
        _left[4].Root.Visible = held;
        _left[4].Level = _mug.Level;
        if (!held)
        {
            // budzi się: mrugnięcie, przerwa, dwa mrugnięcia i już patrzy
            float t = _vapeT, blink = Ease((t - 0.7f) / 0.12f) * (1f - Ease((t - 0.95f) / 0.12f)) + Ease((t - 1.8f) / 0.10f) * (1f - Ease((t - 1.98f) / 0.10f)) + Ease((t - 2.3f) / 0.5f);
            _evil.Root.Transform = VapeLying;
            _evil.Awake = Mathf.Min(1f, blink);
            return;
        }
        var (eyes, _) = MyEyes();
        bool puff = _vapeAct == VapeAct.Puff;
        float rise = puff ? 1f : Ease(_vapeT / 0.7f), c = _time;
        float lip = puff ? Ease(_vapeT / 0.45f) * (1f - Ease((_vapeT - PuffIn - 0.25f) / 0.5f)) : 0f, down = puff ? Ease((_vapeT - PuffIn - 0.5f) / 0.6f) : 0f;
        var show = V(0.026f, -0.090f - 0.30f * (1f - rise) - 0.10f * down, -0.300f);
        var lips = V(0.004f, -0.085f - NightProps.EvilVape.Tip * 0.93f, -0.085f);
        var at = show.Lerp(lips, lip) + V(0.0015f * Mathf.Sin(c * 1.7f), 0.0018f * Mathf.Sin(c * 2.3f), 0f);
        var turn = Rot(Vector3.Up, Mathf.Lerp(7f * Mathf.Sin(c * 0.8f), 0f, lip)) * Rot(Vector3.Right, Mathf.Lerp(-6f, 24f, lip)) * Rot(Vector3.Back, Mathf.Lerp(5f, 0f, lip));
        var vape = eyes * new Transform3D(turn, at);
        _evil.Root.Transform = vape;
        _evil.Awake = puff && _vapeT is > 0.35f and < PuffIn + 0.1f ? 1.4f + 0.8f * Mathf.Sin(_vapeT * 9f) : 1f;
        _evilHand.Root.Transform = vape * new Transform3D(Rot(Vector3.Up, 48f), Vector3.Zero) * VapeHeld.AffineInverse();
        Stretch(_evilArm, _evilHand.Elbow, eyes.Origin + eyes.Basis * V(0.24f, -0.36f, 0.12f));

        // chmura w kolorach tęczy, coraz gęściej, aż nic poza nią nie widać
        if (!puff || _vapeT < BlowAt || dt <= 0f) return;
        _drift += dt * Mathf.Lerp(26f, 70f, Ease((_vapeT - BlowAt) / 1.6f));
        float R(float lo, float hi) => lo + (float)_dice.NextDouble() * (hi - lo);
        while (_drift >= 1f)
        {
            _drift -= 1f;
            float wide = Ease((_vapeT - BlowAt) / 1.8f);
            var from = eyes * V(R(-0.10f, 0.10f) * wide, -0.07f + R(-0.03f, 0.05f), -0.16f - 0.12f * wide);
            var go = eyes.Basis * V(R(-0.35f, 0.35f), R(-0.05f, 0.38f), Mathf.Lerp(-1.1f, -0.35f, wide));
            _rainbow.Emit(from, go, 0.05f, R(0.45f, 0.95f), R(1.8f, 3.0f), Color.FromHsv(Mathf.PosMod(_vapeT * 0.55f + R(-0.10f, 0.10f), 1f), 0.72f, 1f), 0.75f);
        }
    }
}
