using System;
using Godot;
using Ch = OstatniaLawka.TeacherModel.Ch;
using Lip = OstatniaLawka.TeacherModel.Lip;
using Hold = OstatniaLawka.TeacherModel.Hold;

namespace OstatniaLawka;

/// mgr Szelest z biblioteki. Sam obraz: pozycję, zajęcie, obrót i wzrok liczy Library (G.L i pola prowadzącego w G.S).
/// Obrót jak u prowadzącego: 0 = w stronę regału za ladą (-Z), Pi = przodem do sali.
public partial class Librarian : Node3D, IModule
{
    const float Pi = Mathf.Pi, Tau = Mathf.Tau;
    const float StampEvery = 0.95f, Jolt = 0.16f, RunEnd = 1.25f;
    static readonly Vector3 Card = new(0.02f, 1.012f, -3.44f), Pad = new(-0.23f, 1.03f, -3.41f), Rest = new(0.14f, 1.012f, -3.47f);

    readonly Random _own = new(41);                          // obraz nie rusza G.Rng, od którego zależy przebieg lekcji
    TeacherModel _m = null!;
    bool _built;                                             // w --headless modelu nie ma wcale

    GamePhase _phase = GamePhase.Menu;
    LibTask _task;
    float _clock, _t, _phaseT, _talk;
    Vector3 _pos, _look;
    float _yaw, _headYaw, _headPitch, _twist, _gait, _walk;
    bool _hush;                                              // tym razem ucisza palcem, a nie poprawia okularów

    public void Build()
    {
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;
        foreach (var l in Levels.All)
        {
            if (l.Where != Place.Library) continue;
            _m = new TeacherModel { Name = "Model", Reader = true };
            AddChild(_m);
            _m.Construct(l.Look);
            _built = true;
            break;
        }
        Bus.TeacherSaid += OnSaid;
    }

    public override void _ExitTree() => Bus.TeacherSaid -= OnSaid;

    public void ResetForLevel(LevelConfig cfg)
    {
        Visible = _built && cfg.Where == Place.Library;
        if (!Visible) return;
        _phase = G.S.Phase;
        _task = G.L.Task;
        _clock = _t = _phaseT = _talk = 0f;
        _pos = G.S.TeacherPos;
        _yaw = _headYaw = Pi;
        _headPitch = _twist = _gait = _walk = 0f;
        _look = Card;
        _m.Neutral();
        Stand();
        _m.Settle();
    }

    // ------------------------------------------------------------------ pętla

    public void Tick(float dt)
    {
        if (!Visible || dt <= 0f || Phases.Away(G.S.Phase)) return;
        var s = G.S;
        var l = G.L;
        if (s.Phase != _phase) { _phase = s.Phase; _phaseT = 0f; }
        if (l.Task != _task)
        {
            _task = l.Task;
            _t = 0f;
            if (_task == LibTask.Turn) _hush = l.Noise > 0.35f || _own.NextDouble() < 0.35;
        }
        _clock += dt;
        _t += dt;
        _phaseT += dt;

        _m.Neutral();
        _m.ChalkInHand = _m.StampInHand = _m.BookInHand = false;
        _m.TwistR = _m.TwistL = Vector3.Zero;
        _m.Stack = l.Carried;
        Vector3 before = _pos;
        float yaw = _yaw;
        _pos = s.TeacherPos;
        _yaw = l.Yaw;

        switch (_task)
        {
            case LibTask.Stamp: Stamping(); break;
            case LibTask.Tell: Tell(); break;
            case LibTask.Turn or LibTask.Look: Stare(); break;
            case LibTask.Carry: Carry(); break;
            case LibTask.Shelve: Shelve(); break;
            case LibTask.Back: Stroll(); break;
            case LibTask.Round: Round(); break;
            case LibTask.Hunt: Hunt(); break;
            case LibTask.Stare: Lean(); break;
            case LibTask.Fetch: Fetch(); break;
            case LibTask.Pick: Pick(); break;
            case LibTask.Mind: Point(); break;
            case LibTask.Catch: Catch(); break;
            default: Closing(); break;
        }
        Head(l.Sight, dt);
        Gait(before, Mathf.Abs(Mathf.Wrap(_yaw - yaw, -Pi, Pi)) / dt, dt);
        Talk(dt);
        _m.Layer(Ch.Lean, Mathf.Sin(_clock * 1.6f) * 0.5f);  // oddech
        _m.Layer(Ch.Shrug, Mathf.Sin(_clock * 1.6f + 0.6f) * 0.003f);
        _m.Layer(Ch.HeadYaw, Mathf.RadToDeg(_headYaw - _yaw));
        _m.Layer(Ch.HeadPitch, Mathf.RadToDeg(_headPitch));
        _m.LookAtPoint = _look;
        Stand();
        _m.Apply(dt);
    }

    void Stand()
    {
        _m.Position = _pos;
        _m.Rotation = new Vector3(0f, Mathf.Wrap(_yaw, -Pi, Pi), 0f);
    }

    // ------------------------------------------------------------------ za ladą

    /// Tusz, karta, tusz, karta. Uderzenie wypada dokładnie w G.L.Stamp = 0.
    void Stamping()
    {
        float t = Mathf.Min(G.L.Stamp, StampEvery), hit = 1f - Smooth(0.04f, 0.22f, t);
        float over = Smooth(0.08f, 0.34f, t) * (1f - Smooth(0.52f, 0.82f, t));           // dłoń wędruje nad poduszkę i z powrotem
        float lift = 0.05f + 0.10f * Mathf.Sin(Mathf.Clamp((t - 0.05f) / 0.35f, 0f, 1f) * Pi) + 0.17f * Smooth(0.5f, 0.78f, t);
        float fall = Smooth(0.84f, StampEvery, t);
        lift *= (1f - hit) * (1f - fall) * (1f - 0.9f * Bump(t, 0.43f, 0.07f));
        _m.StampInHand = true;
        _m.HandR = Card.Lerp(Pad, over) + new Vector3(0f, 0.004f + lift, 0f);
        _m.PoleR = new Vector3(1f, 0.1f, 0.3f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.85f); _m.Goal(Ch.ArmRX, 40f); _m.Goal(Ch.ElbowR, 70f);
        _m.HandL = Rest + new Vector3(0.03f * over, 0.02f * over, 0f);                   // podsuwa następną kartę
        _m.PoleL = new Vector3(-1f, -0.1f, 0.3f);
        _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.2f); _m.Goal(Ch.ArmLX, 40f); _m.Goal(Ch.ElbowL, 60f);
        _m.Goal(Ch.Lean, 15f + 4f * hit); _m.Goal(Ch.NeckOut, 10f);
        _m.Layer(Ch.HeadPitch, -2.5f * hit);
        _look = Card;
        _m.Goal(Ch.LidU, 20f);
        Face(Lip.Flat, 0f, 3f, 0f);
    }

    /// Pieczątka zastyga nad kartą, głowa powoli idzie w górę, brwi za nią.
    void Tell()
    {
        float up = Smooth(0.15f, Mathf.Max(0.4f, G.L.Length), _t);
        if (AtDesk)
        {
            _m.StampInHand = true;
            _m.HandR = Card + new Vector3(-0.05f, 0.20f + 0.01f * Mathf.Sin(_clock * 9f), 0f);
            _m.PoleR = new Vector3(1f, 0.1f, 0.3f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.85f); _m.Goal(Ch.ArmRX, 50f); _m.Goal(Ch.ElbowR, 80f);
            _m.HandL = Rest;
            _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.2f);
            _look = Card.Lerp(new Vector3(0f, 1.05f, 0f), up);
        }
        else _look = At(0f, 1.3f, 0.6f);
        _m.Goal(Ch.Lean, Mathf.Lerp(15f, 4f, up)); _m.Goal(Ch.Shrug, 0.035f); _m.Goal(Ch.HeadRoll, 9f);
        _m.Goal(Ch.LidU, 58f);
        Face(Lip.Small, 0.012f, -3f, 0.7f);
    }

    /// Patrzy po sali znad okularów: palec na ustach albo dłoń przy oprawce.
    void Stare()
    {
        var s = G.S;
        bool lured = s.Smoke > 0.25f || s.VapeRaise > 0.4f || G.L.Raise > 0.4f;
        _look = s.CameraPos;
        _m.Goal(Ch.Lean, lured ? 15f : 8f); _m.Goal(Ch.NeckOut, lured ? 17f : 11f);
        if (AtDesk)
        {
            _m.HandL = new Vector3(0.26f, 1.02f, -3.47f);
            _m.PoleL = new Vector3(-1f, -0.1f, 0.4f);
            _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.1f); _m.Goal(Ch.ArmLX, 40f);
        }
        if (_hush) Hush();
        else
        {
            _m.HandR = _m.AtEyes(0.085f, -0.012f, -0.045f + 0.006f * Mathf.Sin(_clock * 6f));      // poprawia okulary
            _m.PoleR = new Vector3(1f, -0.3f, 0f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.35f); _m.Goal(Ch.ArmRX, 80f); _m.Goal(Ch.ElbowR, 110f);
        }
        Squint(lured ? 20f : 12f);
    }

    /// „Ciii”: palec wskazujący przy ustach.
    void Hush()
    {
        _m.HandR = _m.AtEyes(0.012f, -0.122f, -0.075f);
        _m.PoleR = new Vector3(0.35f, -1f, 0.1f);          // łokieć w dół, żeby palec stanął pionowo
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.PointR, 1f); _m.Goal(Ch.CurlR, 0.9f); _m.Goal(Ch.ArmRX, 70f); _m.Goal(Ch.ElbowR, 115f);
        _m.Mouth = Lip.Small;
    }

    // ------------------------------------------------------------------ chodzi

    void HoldStack()
    {
        _m.HandR = _m.StackAt(1f); _m.HandL = _m.StackAt(-1f);
        _m.PoleR = new Vector3(1f, -0.8f, 0.4f); _m.PoleL = new Vector3(-1f, -0.8f, 0.4f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlR, 0.3f); _m.Goal(Ch.CurlL, 0.3f);
        _m.Goal(Ch.ArmRX, 30f); _m.Goal(Ch.ArmLX, 30f); _m.Goal(Ch.ElbowR, 85f); _m.Goal(Ch.ElbowL, 85f);
        _m.Goal(Ch.Lean, -2f);
    }

    void Carry()
    {
        HoldStack();
        _look = Glance();
        Face(Lip.Flat, 0f, 4f, 0f);
    }

    void Stroll()
    {
        if (G.L.Carried > 0) HoldStack();
        _look = Glance();
        Face(Lip.Flat, 0f, 3f, 0f);
    }

    /// Obchód: ręce za plecami, głowa chodzi od stolika do stolika.
    void Round()
    {
        _m.HoldR = _m.HoldL = Hold.Back;
        _m.PoleR = new Vector3(1f, -0.1f, 0.7f); _m.PoleL = new Vector3(-1f, -0.1f, 0.7f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlR, 0.5f); _m.Goal(Ch.CurlL, 0.5f);
        _m.Goal(Ch.Lean, 9f); _m.Goal(Ch.NeckOut, 12f);
        _look = Glance();
        if (G.S.Gaze > 0.5f) Squint(12f); else Face(Lip.Flat, 0.006f, 4f, 0.5f);
    }

    /// Wsuwa książki na półkę, jedną po drugiej, tyłem do sali.
    void Shelve()
    {
        float beat = _t % 1.7f, reach = Smooth(0.25f, 0.65f, beat) * (1f - Smooth(1.15f, 1.5f, beat));
        int n = (int)(_t / 1.7f);
        _m.Stack = Mathf.Max(1, G.L.Carried - n);
        _m.BookInHand = beat is > 0.12f and < 0.95f;
        var slot = At(0.10f + 0.12f * ((n * 2) % 3 - 1), _m.ShoulderY + (n % 2 == 0 ? 0.24f : -0.05f), 0.50f);
        _m.HandR = _m.StackAt(0.6f).Lerp(slot, reach);
        _m.PoleR = new Vector3(1f, -0.3f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.4f); _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ElbowR, 60f);
        _m.HandL = _m.StackAt(-1f);
        _m.PoleL = new Vector3(-1f, -0.8f, 0.4f);
        _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.ElbowL, 85f); _m.Goal(Ch.ArmLX, 30f);
        _m.Goal(Ch.Tip, 0.7f * reach * (n % 2 == 0 ? 1f : 0f));
        _look = slot;
        Face(Lip.Flat, 0.004f, 0f, 0f);
    }

    /// Idzie do gracza: pochylona, palec w górze, usta w kreskę.
    void Hunt()
    {
        _look = G.S.CameraPos;
        _m.HandR = At(0.24f, _m.ShoulderY + 0.20f + 0.03f * Mathf.Sin(_clock * 8f), 0.30f);
        _m.PoleR = new Vector3(1f, -0.8f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.PointR, 1f); _m.Goal(Ch.CurlR, 0.9f); _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ElbowR, 90f);
        _m.Goal(Ch.Lean, 15f); _m.Goal(Ch.NeckOut, 14f);
        Squint(18f);
    }

    /// Nad ławką gracza: dłoń na blacie, palec najpierw na ustach, potem na blacie.
    void Lean()
    {
        float k = Smooth(0f, 0.45f, _t);
        _look = G.S.CameraPos;
        _m.HandL = new Vector3(Layout.PlayerDesk.X + 0.6f, Layout.PlayerDesk.Y + 0.05f, Layout.PlayerDesk.Z + 0.06f);
        _m.PoleL = new Vector3(-0.9f, 0.1f, 0.5f);
        _m.Goal(Ch.IkL, k); _m.Goal(Ch.CurlL, 0.15f);
        _m.Goal(Ch.Lean, 26f * k); _m.Goal(Ch.NeckOut, 15f * k); _m.Goal(Ch.HeadRoll, 8f * Mathf.Sin(_t * 2.6f));
        if (_t < 1.5f) Hush();
        else
        {
            _m.HandR = At(0.14f, _m.ShoulderY - 0.2f + 0.03f * Mathf.Sin(_t * 14f), 0.42f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.PointR, 1f); _m.Goal(Ch.CurlR, 0.9f); _m.Goal(Ch.ArmRX, 50f);
        }
        Squint(18f);
        _m.Goal(Ch.BrowAsym, 1f);
    }

    // ------------------------------------------------------------------ rzucona książka

    /// Podskok, ręka na sercu, a potem drobnym krokiem tam, gdzie huknęło.
    void Fetch()
    {
        _look = G.L.Target + new Vector3(0f, 0.3f, 0f);
        float jump = Bump(_t, 0.12f, 0.08f);
        _m.Layer(Ch.HipY, 0.07f * jump);
        _m.Goal(Ch.Shrug, _t < 0.5f ? 0.06f : 0.015f);
        _m.Goal(Ch.Lean, _t < 0.45f ? -5f : 12f); _m.Goal(Ch.NeckOut, 12f);
        _m.HandR = At(0.01f, _m.ShoulderY - 0.10f, 0.17f);
        _m.PoleR = new Vector3(1f, -0.6f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.15f); _m.Goal(Ch.ArmRX, 40f); _m.Goal(Ch.ElbowR, 110f);
        _m.Goal(Ch.LidU, 62f);
        Face(_t < 0.5f ? Lip.Open : Lip.Small, 0.014f, -9f, 0f);
    }

    /// Schyla się po książkę, prostuje i zdmuchuje z niej kurz.
    void Pick()
    {
        float down = Smooth(0f, 0.55f, _t) * (1f - Smooth(0.75f, 1.2f, _t));
        _look = G.L.Target;
        if (_t < 0.8f)
        {
            _m.HandR = At(0.12f, 0.75f, 0.3f).Lerp(G.L.Target + new Vector3(0f, 0.05f, 0f), down);
            _m.PoleR = new Vector3(1f, 0f, 0.4f);
            _m.Goal(Ch.IkR, down); _m.Goal(Ch.CurlR, 0.3f);
        }
        else
        {
            HoldStack();
            _look = _m.StackAt(0f);
        }
        bool low = G.L.Target.Y < 0.5f;
        _m.Goal(Ch.Crouch, (low ? 0.75f : 0.05f) * down); _m.Goal(Ch.Lean, (low ? 48f : 24f) * down + 6f);
        Face(_t > 1.0f ? Lip.Small : Lip.Frown, 0.008f, -8f, 0f);
    }

    /// Zdarzenie na sali: palec w stronę winnego.
    void Point()
    {
        _look = G.L.Target;
        Vector3 sh = At(_m.ReachX - 0.14f, _m.ShoulderY, 0f);
        _m.HandR = sh + (G.L.Target - sh).Normalized() * (_m.ArmLength + 0.08f + 0.02f * Mathf.Sin(_clock * 9f));
        _m.PoleR = new Vector3(0.75f, -0.8f, 0.4f);
        _m.Goal(Ch.IkR, _t > 0.2f ? 1f : 0f); _m.Goal(Ch.PointR, 1f); _m.Goal(Ch.CurlR, 0.8f);
        if (G.L.Carried > 0) { _m.HandL = _m.StackAt(-1f); _m.Goal(Ch.IkL, 1f); }
        _m.Goal(Ch.Lean, 7f);
        Squint(15f);
    }

    // ------------------------------------------------------------------ koniec

    /// Podskok, bieg do ławki, a potem otwarta dłoń po kartę i palec prosto w gracza, na zmianę.
    void Catch()
    {
        float t = _phaseT, c = _clock;
        Vector3 cam = G.S.CameraPos;
        _look = cam;
        _m.Stack = 0;
        Face(Lip.Grit, -0.008f, 20f, 0f);
        _m.Goal(Ch.LidU, t < 0.5f ? 64f : 36f); _m.Goal(Ch.LidL, -28f); _m.Goal(Ch.Glare, 1f);
        if (t < Jolt)
        {
            _m.Layer(Ch.HipY, 0.11f * Mathf.Sin(t / Jolt * Pi));
            _m.Goal(Ch.Shrug, 0.07f);
            _m.Goal(Ch.ArmRZ, 60f); _m.Goal(Ch.ArmLZ, 60f); _m.Goal(Ch.ElbowR, 70f); _m.Goal(Ch.ElbowL, 70f);
            return;
        }
        if (t < RunEnd)
        {
            _m.Goal(Ch.Lean, 20f); _m.Goal(Ch.NeckOut, 8f);
            _m.Goal(Ch.ElbowR, 92f); _m.Goal(Ch.ElbowL, 92f); _m.Goal(Ch.CurlR, 1f); _m.Goal(Ch.CurlL, 1f);
            return;
        }
        _m.Goal(Ch.Grow, 1.06f);
        _m.Goal(Ch.Lean, 16f); _m.Goal(Ch.NeckOut, 10f); _m.Goal(Ch.Shrug, 0.02f);
        _m.HoldL = Hold.Hip;
        _m.PoleL = new Vector3(-1f, 0.05f, 0.45f);
        _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.7f);
        Vector3 toCam = (cam - _m.HeadPos).Normalized(), across = toCam.Cross(Vector3.Up).Normalized();
        bool open = (t - RunEnd) % 5f > 2.4f;
        _m.HandR = cam - toCam * (open ? 0.52f : 0.45f) + across * (open ? 0.22f : 0.14f) + new Vector3(0f, -0.12f + (open ? 0f : 0.025f * Mathf.Sin(c * 12f)), 0f);
        _m.PoleR = open ? new Vector3(0.3f, -1f, 0.15f) : new Vector3(0.75f, -0.8f, 0.5f);
        if (open) { _m.TwistR = new Vector3(0f, 85f, 0f); _m.Goal(Ch.CurlR, 0.08f + 0.4f * Mathf.Max(0f, Mathf.Sin(c * 8f))); }
        else _m.Goal(Ch.PointR, 1f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.ArmRX, 80f); _m.Goal(Ch.ElbowR, 60f);
    }

    /// Po dzwonku: „zamykamy”, macha w stronę drzwi.
    void Closing()
    {
        _look = new Vector3(0f, 1.2f, 1.5f);
        float w = Mathf.Sin(_clock * 7f);
        bool wave = _phaseT < 3.2f;
        _m.HandR = At(0.36f + 0.09f * w, _m.ShoulderY + 0.16f, 0.24f);
        _m.PoleR = new Vector3(1f, -0.6f, 0.2f);
        _m.Goal(Ch.IkR, wave ? 1f : 0f); _m.Goal(Ch.CurlR, 0.08f); _m.Goal(Ch.ArmRX, wave ? 60f : 6f); _m.Goal(Ch.ElbowR, wave ? 70f : 16f);
        if (G.L.Carried > 0) { _m.HandL = _m.StackAt(-1f); _m.Goal(Ch.IkL, 1f); }
        Face(Lip.Smirk, 0.008f, -4f, 0.4f);
    }

    // ------------------------------------------------------------------ pomocnicze

    bool AtDesk => _pos.DistanceTo(LibraryPlan.Post) < 0.35f;

    Vector3 Right => new(Mathf.Cos(_yaw), 0f, -Mathf.Sin(_yaw));
    static Vector3 Forward(float yaw) => new(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));

    /// Punkt względem stóp: w prawo, w górę, do przodu.
    Vector3 At(float right, float up, float fwd) => _pos + Right * right + new Vector3(0f, up, 0f) + Forward(_yaw) * fwd;

    /// Punkt na linii wzroku z Library, a gdy to gracz, to prosto w kamerę.
    Vector3 Glance()
    {
        Vector3 cam = G.S.CameraPos, far = _pos + Forward(G.L.Sight) * 2.6f + new Vector3(0f, 1.15f, 0f);
        return Mathf.Abs(Mathf.Wrap(Mathf.Atan2(-(cam.X - _pos.X), -(cam.Z - _pos.Z)) - G.L.Sight, -Pi, Pi)) < 0.2f ? cam : far;
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    static float Bump(float x, float at, float width) => Mathf.Exp(-(x - at) * (x - at) / (width * width));

    void Face(Lip lip, float browY, float tilt, float asym)
    {
        _m.Mouth = lip;
        _m.Goal(Ch.BrowY, browY);
        if (tilt != 0f) _m.Goal(Ch.BrowTilt, tilt);
        _m.Goal(Ch.BrowAsym, asym);
    }

    void Squint(float tilt)
    {
        Face(_m.Mouth == Lip.Small ? Lip.Small : Lip.Frown, -0.008f, tilt, 0.25f);
        _m.Goal(Ch.LidU, 14f);
        _m.Goal(Ch.LidL, -16f);
    }

    /// Głowa nie odkręca się od tułowia dalej niż o ok. 75 stopni. Pochylenie bierze z _look.
    void Head(float sight, float dt)
    {
        float rel = Mathf.Clamp(Mathf.Wrap(sight - _yaw, -Pi, Pi), -1.3f, 1.3f);
        _headYaw = MeshKit.Damp(Mathf.Clamp(_headYaw + Mathf.Round((_yaw - _headYaw) / Tau) * Tau, _yaw - 1.4f, _yaw + 1.4f), _yaw + rel, 20f, dt);
        Vector3 d = _look - _m.HeadPos;
        float flat = Mathf.Max(0.25f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z));
        _headPitch = MeshKit.Damp(_headPitch, Mathf.Clamp(Mathf.Atan2(d.Y, flat), -0.85f, 0.4f), 9f, dt);
    }

    void OnSaid(string line) => _talk = Mathf.Max(Voices.Length(Voices.Teacher(line)), Mathf.Clamp(0.35f + line.Length * 0.045f, 0.4f, 3.4f));

    void Talk(float dt)
    {
        if (_talk <= 0f) return;
        _talk -= dt;
        float beat = Mathf.Sin(_clock * 21f) + 0.7f * Mathf.Sin(_clock * 13.3f);
        _m.Mouth = beat > 0.3f ? Lip.Open : beat > -0.6f ? Lip.Small : _phase == GamePhase.Caught ? Lip.Grit : Lip.Flat;
        _m.Layer(Ch.HeadPitch, 1.5f * Mathf.Sin(_clock * 9f));
    }

    /// Cykl chodu z przebytej drogi: drobne kroki, przy pościgu bieg.
    void Gait(Vector3 before, float spin, float dt)
    {
        Vector3 v = (_pos - before) / dt;
        float speed = v.Length();
        bool moving = speed is > 0.06f and < 30f, turning = spin > 0.7f;
        float want = moving ? Mathf.Clamp(Mathf.Wrap(Mathf.Atan2(-v.X, -v.Z) - _yaw, -Pi, Pi), -0.85f, 0.85f) * Mathf.Min(1f, speed / 0.8f) : 0f;
        _twist = MeshKit.Damp(_twist, want, 6f, dt);
        _m.Layer(Ch.HipYaw, Mathf.RadToDeg(_twist));
        _m.Layer(Ch.TorsoYaw, Mathf.RadToDeg(-0.9f * _twist));

        float run = Smooth(2.4f, 5.5f, speed);
        float amount = moving ? Mathf.Clamp(speed / 1.1f, 0.4f, 1f) : turning ? 0.45f : 0f;
        _walk = MeshKit.Damp(_walk, amount, moving || turning ? 11f : 8f, dt);
        if (_walk < 0.004f) { _walk = 0f; return; }

        float a = Mathf.Lerp(_m.StepDeg, 34f, run);
        float cycle = 4f * _m.LegLength * Mathf.Sin(a * Pi / 180f) * Mathf.Lerp(0.55f, 1f, _walk) * Mathf.Lerp(1f, 1.35f, run);
        _gait = (_gait + Tau * dt * (moving ? Mathf.Min(speed / cycle, 3.6f) : 1.9f)) % Tau;
        float k = _walk, sn = Mathf.Sin(_gait), cs = Mathf.Cos(_gait), waddle = _m.Waddle * k;
        float knee = Mathf.Lerp(_m.KneeDeg, 70f, run), swing = G.L.Carried > 0 ? 0f : _m.Swing * k * Mathf.Lerp(18f, 50f, run);
        LegCycle(sn, cs, a * k, knee * k, Ch.ThighR, Ch.KneeR, Ch.FootR);
        LegCycle(-sn, -cs, a * k, knee * k, Ch.ThighL, Ch.KneeL, Ch.FootL);
        _m.Layer(Ch.HipX, -0.02f * cs * waddle);
        _m.Layer(Ch.HipRoll, 1.6f * cs * waddle);
        _m.Layer(Ch.TorsoRoll, 2.2f * cs * waddle);
        _m.Layer(Ch.HeadRoll, -1.2f * cs * waddle);
        _m.Layer(Ch.ArmRX, -swing * sn);
        _m.Layer(Ch.ArmLX, swing * sn);
        if (run > 0f) _m.Layer(Ch.HipY, 0.04f * run * Mathf.Abs(sn));
    }

    void LegCycle(float sn, float cs, float thigh, float knee, Ch t, Ch n, Ch f)
    {
        _m.Layer(t, thigh * sn + knee * 0.22f * Mathf.Max(0f, cs));
        _m.Layer(n, 4f * _walk + knee * Mathf.Max(0f, cs));
        _m.Layer(f, sn > 0f ? 11f * sn * _walk : 20f * sn * _walk);
    }
}
