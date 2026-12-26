using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Away: nie ma go. Come: idzie od baru. Offer: stoi za stołem i pokazuje butelkę. Leave: wraca do baru.
public enum GuferAct { Away, Come, Offer, Leave }

/// Gufer podchodzi do stolika z butelką, a po zgodzie polewa. Drogę liczy też bez obrazu, żeby testy szły tym samym tempem.
public partial class PubRoom
{
    /// Numer Gufera do Say i HeadOf, po czwórce przy stole.
    public const int Gufer = 4;
    const float GuferPace = 1.15f, GuferStep = 0.24f, PourEach = 0.62f, PourFrom = 0.35f;

    static readonly Vector3[] GuferWay = { V(3.15f, 0f, -0.55f), V(1.55f, 0f, -0.92f), V(0.95f, 0f, -1.10f), V(0f, 0f, -1.16f) };
    static readonly Transform3D GuferHeld = NightProps.Held(NightProps.BottleR, 0.10f);

    StudentModel _guf = null!;
    GuferAct _gufAct;
    float _gufDist, _gufYaw, _gufT, _gufClock;
    Node3D _round = null!, _pourer = null!;
    HandModel _pourHand = null!;
    MeshInstance3D _pourArm = null!, _stream = null!;
    readonly NightProps.Shot[] _shots = new NightProps.Shot[5];
    float _pour = -1f;

    static float GuferLen
    {
        get { float d = 0f; for (int i = 1; i < GuferWay.Length; i++) d += GuferWay[i - 1].DistanceTo(GuferWay[i]); return d; }
    }

    /// Doszedł tam, dokąd szedł.
    public bool GuferDone => _gufAct switch { GuferAct.Come => _gufDist >= GuferLen, GuferAct.Leave => _gufDist <= 0f, _ => true };
    /// Kieliszki pełne.
    public bool Poured => _pour >= PourFrom + _shots.Length * PourEach;
    /// Kadr na polewanie.
    public static Vector3 PourSeat => Layout.PubOrigin + V(-0.05f, 1.06f, 0.92f);
    public static Vector3 PourLook => Layout.PubOrigin + V(-0.05f, 0.80f, 0.32f);

    public void GuferDo(GuferAct act)
    {
        if (!_staged) return;
        if (act == GuferAct.Come) { _gufDist = 0f; _gufYaw = Mathf.Pi * 0.5f; _gufClock = 0f; }
        else if (act == GuferAct.Offer) _gufDist = GuferLen;
        _gufAct = act;
        _gufT = 0f;
        if (_headless) return;
        _guf.Visible = act != GuferAct.Away;
        if (act != GuferAct.Come) return;
        _guf.ResetPose(77);
        for (int i = 0; i < 20; i++) { PoseGufer(0.05f); _guf.Animate(0.05f); }
    }

    /// Kieliszki na stole i butelka nad nimi. Włączać w cięciu, bo pojawiają się od razu.
    public void PourRound()
    {
        if (!_staged) return;
        _pour = 0f;
        if (_headless) return;
        _guf.Visible = false;                    // w tym kadrze widać tylko jego rękę
        _round.Visible = true;
        foreach (var s in _shots) s.Level = 0f;
        PosePour();
    }

    void ResetGufer()
    {
        _gufAct = GuferAct.Away;
        _gufDist = _gufT = 0f;
        _pour = -1f;
        if (_headless) return;
        _guf.Visible = _round.Visible = false;
    }

    static (Vector3 at, Vector3 dir) GuferAt(float dist)
    {
        for (int i = 1; i < GuferWay.Length; i++)
        {
            var d = GuferWay[i] - GuferWay[i - 1];
            float len = d.Length();
            if (dist <= len) return (GuferWay[i - 1] + d * (dist / len), d / len);
            dist -= len;
        }
        return (GuferWay[^1], (GuferWay[^1] - GuferWay[^2]).Normalized());
    }

    Vector3 GuferHead => _headless || _gufAct == GuferAct.Away ? GuferAt(_gufDist).at + V(0f, 1.46f, 0f) : _guf.Transform * _guf.HeadCenter;

    void BuildGufer()
    {
        _guf = NightProps.Gufer(this);
        _guf.Visible = false;
        NightProps.Bottle(_guf.GetNode<Node3D>("DlonP")).Transform = GuferHeld;

        _round = MeshKit.Pivot(this, Vector3.Zero, "Kolejka");
        for (int i = 0; i < _shots.Length; i++)
        {
            _shots[i] = new NightProps.Shot(_round);
            _shots[i].Root.Position = ShotAt(i);
        }
        _pourer = NightProps.Bottle(_round);
        _pourHand = new HandModel(_round, 1f, Palette.Skin[0], NightProps.GuferSleeve, NightProps.GuferSleeve.Darkened(0.2f), "DlonGufera");
        _pourHand.Snap(0.55f, 0.56f, 0.58f, 0.4f, 0f);
        _pourArm = MeshKit.Cyl(_round, 0.060f, 0.046f, 1f, NightProps.GuferSleeve, Vector3.Zero, null, 20, "RamieGufera");
        _stream = MeshKit.Cyl(_round, 0.0030f, 0.0022f, 1f, new Color(0.80f, 0.92f, 1f, 0.75f), Vector3.Zero, null, 8, "Struzka");
        _stream.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _round.Visible = false;
    }

    static Vector3 ShotAt(int i) => V(-0.235f + 0.088f * i, PubProps.TableY + 0.002f, 0.350f + 0.012f * Mathf.Abs(i - 2f));

    void TickGufer(float dt)
    {
        _gufT += dt;
        _gufClock += dt;
        if (_gufAct == GuferAct.Come) _gufDist = Mathf.Min(GuferLen, _gufDist + GuferPace * dt);
        else if (_gufAct == GuferAct.Leave && _gufT > 0.45f) _gufDist = Mathf.Max(0f, _gufDist - GuferPace * dt);
        if (_pour >= 0f) _pour += dt;
        if (_headless || dt <= 0f) return;
        if (_guf.Visible) { PoseGufer(dt); _guf.Animate(dt); }
        if (_round.Visible) PosePour();
    }

    void PoseGufer(float dt)
    {
        var m = _guf;
        var (at, dir) = GuferAt(_gufDist);
        bool back = _gufAct == GuferAct.Leave, walk = _gufAct is GuferAct.Come or GuferAct.Leave && !GuferDone && (!back || _gufT > 0.3f), talks = _talk == Gufer;
        if (back) dir = -dir;
        var to = walk || back ? dir : Eye - at;
        float want = Mathf.Atan2(-to.X, -to.Z), c = _gufClock;
        _gufYaw = MeshKit.Damp(_gufYaw, _gufYaw + Mathf.Wrap(want - _gufYaw, -Mathf.Pi, Mathf.Pi), 7f, dt);
        m.Transform = new Transform3D(new Basis(Vector3.Up, _gufYaw), at);

        NightProps.Stand(m);
        m.Omega = 9f;
        float gait = _gufDist * Mathf.Tau / (4f * GuferStep);
        if (walk)
        {
            m.Gait = gait;
            m.Stride = GuferStep;
            m.Put(Ch.Twist, 7f * Mathf.Sin(gait));
            m.Put(Ch.Side, 3f * Mathf.Sin(gait));                                   // buja się w biodrach
            m.HandL(V(-0.26f, 0.82f, -0.06f - 0.14f * Mathf.Sin(gait)), V(-70f, 0f, 0f), 0.35f);
        }
        // butelka: w drodze przy biodrze, przy stole uniesiona, żeby każdy zobaczył etykietę
        float show = _gufAct == GuferAct.Offer ? Ease(_gufT / 0.5f) : 0f;
        var foot = V(0.235f, 0.86f, -0.20f).Lerp(V(0.205f, 1.09f + 0.012f * Mathf.Sin(c * 2.3f), -0.36f), show);
        NightProps.Hold(m, GuferHeld, foot, Rot(Vector3.Back, 4f * Mathf.Sin(c * 1.9f)) * Rot(Vector3.Up, 20f * (1f - show)), 0.62f);
        if (_gufAct == GuferAct.Offer)
        {
            float beat = talks ? 1f : 0.25f;
            m.HandL(V(-0.27f, 1.08f + 0.03f * beat * Mathf.Sin(c * 4.1f), -0.33f), V(18f + 10f * beat * Mathf.Sin(c * 4.1f), 10f, 95f), 0.05f);  // otwarta dłoń: „no?”
            m.Put(Ch.LookRoll, 7f * Mathf.Sin(c * 0.9f));
            m.Put(Ch.Lean, 7f);
        }
        if (!walk && !back)
        {
            var d = m.Transform.AffineInverse() * (_talk is >= 0 and < Gufer ? Head(_guests[_talk]) : Eye) - m.HeadCenter;
            m.Put(Ch.LookYaw, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), -60f, 60f));
            m.Put(Ch.LookPitch, Mathf.Clamp(-Mathf.RadToDeg(Mathf.Atan2(d.Y, Mathf.Sqrt(d.X * d.X + d.Z * d.Z))), -10f, 40f));
        }
        if (talks) m.Face(0.65f, NightProps.Lips(c), 0.5f, -0.15f, 0.80f);
        else m.Face(0.85f, 0f, 0.35f + 0.25f * Mathf.Sin(c * 1.4f), -0.1f, 0.72f);     // zawsze trochę przymknięte powieki
    }

    /// Butelka idzie od kieliszka do kieliszka, leje i na końcu się podnosi.
    void PosePour()
    {
        float t = Mathf.Max(0f, _pour - PourFrom) / PourEach;
        int i = Mathf.Min((int)t, _shots.Length - 1);
        float k = t - i;
        bool done = Poured;
        for (int n = 0; n < _shots.Length; n++) _shots[n].Level = done || n < i ? 0.92f : n == i ? 0.92f * Ease((k - 0.22f) / 0.60f) : 0f;
        var from = ShotAt(Mathf.Max(0, i - 1));
        var over = from.Lerp(ShotAt(i), Ease(k / 0.24f)) + V(0f, NightProps.ShotH + 0.034f, 0f);
        float into = Ease(_pour / PourFrom), lift = Ease((_pour - PourFrom - _shots.Length * PourEach) / 0.4f);
        float roll = Mathf.Lerp(40f, 104f, into) - 42f * lift - 9f * Mathf.Sin(Mathf.Clamp(k / 0.24f, 0f, 1f) * Mathf.Pi) * (i > 0 ? 1f : 0f);
        over += V(0.02f, 0.10f, 0f) * (1f - into + lift);
        var turn = Rot(Vector3.Back, -roll);
        var bottle = new Transform3D(turn * Rot(Vector3.Up, 180f), over - turn * V(0f, NightProps.BottleH, 0f));
        _pourer.Transform = bottle;
        _pourHand.Root.Transform = bottle * GuferHeld.AffineInverse();
        Stretch(_pourArm, _pourHand.Elbow, _pourHand.Elbow + V(-0.10f, 0.22f, -0.42f));

        bool flows = !done && into >= 1f && k is > 0.20f and < 0.88f;
        _stream.Visible = flows;
        if (!flows) return;
        float bottom = ShotAt(i).Y + 0.014f + 0.036f * _shots[i].Level;
        _stream.Position = V(over.X, (over.Y + bottom) * 0.5f, over.Z);
        _stream.Scale = V(1f, over.Y - bottom, 1f);
    }
}
