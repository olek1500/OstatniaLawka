using System;
using Godot;
using Ch = OstatniaLawka.TeacherModel.Ch;
using Lip = OstatniaLawka.TeacherModel.Lip;
using Hold = OstatniaLawka.TeacherModel.Hold;

namespace OstatniaLawka;

/// Opiekun roku na Wigilii: chodzi wokół stołu z opłatkiem i gada z ludźmi. Sam obraz: pozycję, zajęcie, obrót i wzrok liczy Party (G.P i pola prowadzącego w G.S).
public partial class Tutor : Node3D, IModule
{
    const float Pi = Mathf.Pi, Tau = Mathf.Tau;
    const float Jolt = 0.16f, RunEnd = 1.25f;

    readonly Random _own = new(43);                          // obraz nie rusza G.Rng, od którego zależy przebieg lekcji
    TeacherModel _m = null!;
    Node3D _plate = null!, _wafer = null!;
    bool _built;                                             // w --headless modelu nie ma wcale

    GamePhase _phase = GamePhase.Menu;
    PartyTask _task;
    float _clock, _t, _phaseT, _talk, _laugh;
    Vector3 _pos, _look;
    float _yaw, _headYaw, _headPitch, _twist, _gait, _walk;

    public void Build()
    {
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;
        _m = new TeacherModel { Name = "Model", Hat = true };
        AddChild(_m);
        _m.Construct(Levels.Party.Look);
        PartyProps.SantaHat(_m.HeadNode, new Vector3(0f, _m.HeadHigh * 0.86f, 0.012f), _m.HeadWide * 1.02f, 1f, "Czapka");
        _plate = MeshKit.Pivot(this, Vector3.Zero, "Talerzyk");
        MeshKit.Cyl(_plate, 0.095f, 0.066f, 0.014f, new Color("f4f0e6"), Vector3.Zero, null, 28);
        MeshKit.Cyl(_plate, 0.072f, 0.072f, 0.002f, new Color("e2ddd0"), new Vector3(0f, 0.0075f, 0f), null, 28);
        for (int i = 0; i < 3; i++) MeshKit.Box(_plate, new Vector3(0.062f, 0.003f, 0.092f), new Color("fffdf6"), new Vector3(0.012f * (i - 1), 0.011f + 0.0032f * i, 0.006f * i), new Vector3(0f, 14f * i - 10f, 0f));
        _wafer = MeshKit.Add(this, new BoxMesh { Size = new Vector3(0.058f, 0.082f, 0.003f) }, MeshKit.NewMat(new Color("fffaf0"), 0.95f, 0f, 0.22f), Vector3.Zero, null, "Oplatek");
        for (int i = 0; i < 3; i++) MeshKit.Box(_wafer, new Vector3(0.003f, 0.040f, 0.0044f), new Color("e4d6b4"), Vector3.Zero, new Vector3(0f, 0f, 60f * i));     // wytłoczona gwiazdka
        _built = true;
        Bus.TeacherSaid += OnSaid;
    }

    public override void _ExitTree() => Bus.TeacherSaid -= OnSaid;

    public void ResetForLevel(LevelConfig cfg)
    {
        Visible = _built && cfg.Where == Place.Party;
        if (!Visible) return;
        _phase = G.S.Phase;
        _task = G.P.Task;
        _clock = _t = _phaseT = _talk = _laugh = 0f;
        _pos = G.S.TeacherPos;
        _yaw = _headYaw = G.P.Yaw;
        _headPitch = _twist = _gait = _walk = 0f;
        _look = Buddy;
        _wafer.Visible = false;
        _m.Neutral();
        Stand();
        _m.Settle();
    }

    // ------------------------------------------------------------------ pętla

    public void Tick(float dt)
    {
        if (!Visible || dt <= 0f || Phases.Away(G.S.Phase)) return;
        var s = G.S;
        var p = G.P;
        if (s.Phase != _phase) { _phase = s.Phase; _phaseT = 0f; }
        if (p.Task != _task) { _task = p.Task; _t = 0f; }
        _clock += dt;
        _t += dt;
        _phaseT += dt;

        _m.Neutral();
        _m.ChalkInHand = false;
        _m.TwistR = _m.TwistL = Vector3.Zero;
        Vector3 before = _pos;
        float yaw = _yaw;
        _pos = s.TeacherPos;
        _yaw = p.Yaw;

        bool plate = true;
        _wafer.Visible = false;
        switch (_task)
        {
            case PartyTask.Chat: Chat(dt); break;
            case PartyTask.Tell: Tell(); break;
            case PartyTask.Turn or PartyTask.Look: Stare(); break;
            case PartyTask.Stroll: Stroll(); break;
            case PartyTask.Visit: Visit(); break;
            case PartyTask.Share: Share(); break;
            case PartyTask.Carol: Conduct(); plate = false; break;
            case PartyTask.Mind: Point(); break;
            case PartyTask.Catch: Catch(); plate = false; break;
            default: Bye(); break;
        }
        if (plate) HoldPlate();
        Head(p.Sight, dt);
        Gait(before, Mathf.Abs(Mathf.Wrap(_yaw - yaw, -Pi, Pi)) / dt, dt);
        Talk(dt);
        _m.Layer(Ch.Lean, Mathf.Sin(_clock * 1.6f) * 0.5f);  // oddech
        _m.Layer(Ch.Shrug, Mathf.Sin(_clock * 1.6f + 0.6f) * 0.003f);
        _m.Layer(Ch.HeadYaw, Mathf.RadToDeg(_headYaw - _yaw));
        _m.Layer(Ch.HeadPitch, Mathf.RadToDeg(_headPitch));
        _m.LookAtPoint = _look;
        Stand();
        _m.Apply(dt);
        _plate.Visible = plate;
        if (plate) _plate.GlobalPosition = _m.PalmL + new Vector3(0f, 0.022f, 0f);
        if (_wafer.Visible)
        {
            _wafer.GlobalPosition = _m.PalmR + new Vector3(0f, 0.055f, 0f);
            _wafer.Rotation = new Vector3(0f, _yaw, 0f);
        }
    }

    void Stand()
    {
        _m.Position = _pos;
        _m.Rotation = new Vector3(0f, Mathf.Wrap(_yaw, -Pi, Pi), 0f);
    }

    /// Lewa dłoń niesie talerzyk z opłatkiem na wysokości pasa.
    void HoldPlate()
    {
        _m.HoldL = Hold.World;
        _m.HandL = At(-0.20f, _m.ShoulderY - 0.24f, 0.30f);
        _m.PoleL = new Vector3(-0.8f, -0.9f, 0.3f);
        _m.TwistL = new Vector3(0f, 0f, 0f);
        _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.12f); _m.Goal(Ch.ArmLX, 30f); _m.Goal(Ch.ElbowL, 85f);
    }

    // ------------------------------------------------------------------ rozmowa

    static Vector3 Buddy => PartyPlan.Seats[PartyPlan.Spots[G.P.Spot].Guest].Pos + new Vector3(0f, 1.14f, 0f);

    /// Pochylony nad kimś z sali: gestykuluje, kiwa głową, śmieje się z własnych dowcipów.
    void Chat(float dt)
    {
        _look = Buddy;
        _laugh = Mathf.Max(0f, _laugh - dt);
        if (_laugh <= 0f && _talk <= 0f && _own.NextDouble() < 0.12 * dt) _laugh = 1.5f;
        float c = _clock, ha = _laugh > 0f ? 1f : 0f;
        _m.Goal(Ch.Lean, 13f + 2f * Mathf.Sin(c * 0.7f) - 16f * ha); _m.Goal(Ch.NeckOut, 7f); _m.Goal(Ch.HeadRoll, 6f * Mathf.Sin(c * 0.9f));
        _m.Layer(Ch.HeadPitch, 2.4f * Mathf.Max(0f, Mathf.Sin(c * 4.6f)) * Mathf.Max(0f, Mathf.Sin(c * 0.8f)));
        float beat = (c * 0.16f) % 1f;
        if (ha > 0f)
        {
            _m.HandR = At(0.06f, _m.ShoulderY - 0.30f + 0.02f * Mathf.Sin(c * 19f), 0.20f);        // trzyma się za brzuch
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.2f); _m.Goal(Ch.ArmRX, 30f); _m.Goal(Ch.ElbowR, 100f);
            _m.Layer(Ch.Shrug, 0.014f * Mathf.Abs(Mathf.Sin(c * 12f)));
            _m.Goal(Ch.LidU, 16f);
            Face(Lip.Open, 0.014f, -6f, 0f);
            return;
        }
        if (beat < 0.62f)                                    // dłoń rysuje w powietrzu to, o czym mówi
        {
            _m.HandR = At(0.26f + 0.07f * Mathf.Sin(c * 2.7f), _m.ShoulderY - 0.12f + 0.06f * Mathf.Sin(c * 3.9f), 0.34f + 0.04f * Mathf.Cos(c * 2.1f));
            _m.PoleR = new Vector3(0.9f, -0.8f, 0.2f);
            _m.TwistR = new Vector3(0f, 50f + 25f * Mathf.Sin(c * 3.1f), 0f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.18f); _m.Goal(Ch.ArmRX, 45f); _m.Goal(Ch.ElbowR, 90f);
        }
        else                                                 // klepie po ramieniu
        {
            _m.HandR = PartyPlan.Seats[PartyPlan.Spots[G.P.Spot].Guest].Pos.Lerp(_pos, 0.24f) with { Y = 0.98f + 0.03f * Mathf.Abs(Mathf.Sin(c * 5f)) };
            _m.PoleR = new Vector3(1f, -0.4f, 0.2f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.15f); _m.Goal(Ch.ArmRX, 45f); _m.Goal(Ch.ElbowR, 50f);
        }
        _m.Goal(Ch.LidU, 34f);
        Face(Lip.Smile, 0.008f, -5f, 0.2f);
    }

    /// Koniec rozmowy: prostuje się i mina powoli mu rzednie.
    void Tell()
    {
        float up = Smooth(0.1f, Mathf.Max(0.4f, G.P.Length), _t);
        _look = Buddy.Lerp(At(0f, 1.35f, 1.2f), up);
        _m.HandR = At(0.24f, _m.ShoulderY - 0.02f, 0.30f);   // uniesiony palec: „chwileczkę”
        _m.PoleR = new Vector3(1f, -0.8f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.PointR, 1f); _m.Goal(Ch.CurlR, 0.9f); _m.Goal(Ch.ArmRX, 55f); _m.Goal(Ch.ElbowR, 105f);
        _m.Goal(Ch.Lean, Mathf.Lerp(12f, -1f, up)); _m.Goal(Ch.Shrug, 0.02f); _m.Goal(Ch.LidU, 56f);
        Face(Lip.Small, 0.014f, -3f, 0.7f);
    }

    /// Rozgląda się po stole: ręka na biodrze, a gdy coś widzi, dłoń nad oczami.
    void Stare()
    {
        var s = G.S;
        bool lured = s.Smoke > 0.25f || s.VapeRaise > 0.4f || G.P.Raise > 0.4f;
        _look = s.CameraPos;
        _m.Goal(Ch.Lean, lured ? 13f : 2f); _m.Goal(Ch.NeckOut, lured ? 15f : 5f);
        if (lured)
        {
            _m.HandR = _m.AtEyes(0.07f, 0.055f, -0.075f);    // daszek z dłoni
            _m.PoleR = new Vector3(1f, -0.1f, 0f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.05f); _m.Goal(Ch.ArmRX, 85f); _m.Goal(Ch.ElbowR, 115f);
            Squint(18f);
            return;
        }
        _m.HoldR = Hold.Hip;
        _m.PoleR = new Vector3(1f, 0.05f, 0.45f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.7f);
        Face(Lip.Smirk, 0.006f, 2f, 0.6f);
        _m.Goal(Ch.LidU, 30f);
    }

    // ------------------------------------------------------------------ chodzi

    void Stroll()
    {
        _look = Glance();
        _m.Goal(Ch.Lean, 3f);
        Face(Lip.Smile, 0.006f, -3f, 0.2f);
    }

    /// Z opłatkiem do gracza: uśmiech od ucha do ucha i wyciągnięta ręka.
    void Visit()
    {
        _look = Glance();
        _wafer.Visible = true;
        _m.HandR = At(0.20f, _m.ShoulderY - 0.02f + 0.012f * Mathf.Sin(_clock * 7f), 0.36f);
        _m.PoleR = new Vector3(1f, -0.9f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.7f); _m.Goal(Ch.ArmRX, 50f); _m.Goal(Ch.ElbowR, 80f);
        _m.Goal(Ch.Lean, 5f);
        Face(Lip.Smile, 0.012f, -7f, 0f);
    }

    void Share()
    {
        float k = Smooth(0f, 0.45f, _t);
        Vector3 cam = G.S.CameraPos, to = (cam - _m.HeadPos).Normalized();
        _look = cam;
        _wafer.Visible = true;
        _m.HandR = At(0.20f, _m.ShoulderY - 0.05f, 0.36f).Lerp(cam - to * 0.50f + new Vector3(0f, -0.16f + 0.01f * Mathf.Sin(_clock * 5f), 0f), k);
        _m.PoleR = new Vector3(0.9f, -0.9f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.7f); _m.Goal(Ch.ArmRX, 55f); _m.Goal(Ch.ElbowR, 60f);
        _m.Goal(Ch.Lean, 8f * k); _m.Goal(Ch.Crouch, 0.72f * k); _m.Goal(Ch.NeckOut, 9f * k);     // zniża się na ugiętych nogach, żeby twarz weszła w kadr _m.Goal(Ch.HeadRoll, 6f * Mathf.Sin(_t * 2.2f));
        bool sees = G.S.VapeRaise > 0.2f || G.P.Raise > 0.2f || G.S.Smoke > 0.25f;
        if (sees) Squint(16f); else { _m.Goal(Ch.LidU, 24f); Face(Lip.Smile, 0.012f, -8f, 0f); }
    }

    /// Kolęda: obie ręce w powietrzu, oczy zamknięte, głowa odpływa.
    void Conduct()
    {
        float c = _clock * 2.6f, sw = Mathf.Sin(c), up = Mathf.Abs(Mathf.Cos(c));
        _look = At(0f, 1.9f, 1.5f);
        _m.HandR = At(0.34f + 0.14f * sw, _m.ShoulderY + 0.02f + 0.16f * up, 0.34f);
        _m.HandL = At(-0.34f - 0.14f * sw, _m.ShoulderY + 0.02f + 0.16f * up, 0.34f);
        _m.PoleR = new Vector3(1f, -0.6f, 0.2f); _m.PoleL = new Vector3(-1f, -0.6f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.PointR, 0.6f); _m.Goal(Ch.CurlR, 0.6f); _m.Goal(Ch.CurlL, 0.15f);
        _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ArmLX, 60f); _m.Goal(Ch.ElbowR, 70f); _m.Goal(Ch.ElbowL, 70f);
        _m.Goal(Ch.HeadRoll, 9f * sw); _m.Goal(Ch.TorsoRoll, 4f * sw); _m.Goal(Ch.Lean, -4f);
        _m.Goal(Ch.LidU, -30f); _m.Goal(Ch.LidL, -30f);      // zamknięte oczy
        Face(Mathf.Sin(_clock * 5.2f) > -0.2f ? Lip.Open : Lip.Small, 0.016f, -10f, 0f);
    }

    /// Zdarzenie na sali: palec w tamtą stronę.
    void Point()
    {
        _look = G.P.Target;
        Vector3 sh = At(_m.ReachX - 0.14f, _m.ShoulderY, 0f);
        _m.HandR = sh + (G.P.Target - sh).Normalized() * (_m.ArmLength + 0.08f + 0.02f * Mathf.Sin(_clock * 9f));
        _m.PoleR = new Vector3(0.75f, -0.8f, 0.4f);
        _m.Goal(Ch.IkR, _t > 0.2f ? 1f : 0f); _m.Goal(Ch.PointR, 1f); _m.Goal(Ch.CurlR, 0.8f);
        _m.Goal(Ch.Lean, 5f);
        Face(Lip.Open, 0.014f, -5f, 0.3f);
        _m.Goal(Ch.LidU, 54f);
    }

    // ------------------------------------------------------------------ koniec

    /// Podskok, bieg dookoła stołu, a potem na zmianę otwarta dłoń i palec prosto w gracza.
    void Catch()
    {
        float t = _phaseT, c = _clock;
        Vector3 cam = G.S.CameraPos;
        _look = cam;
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
        _m.Goal(Ch.Grow, 1.05f);
        _m.Goal(Ch.Lean, 14f); _m.Goal(Ch.NeckOut, 9f); _m.Goal(Ch.Shrug, 0.02f);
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

    /// Przed lekcją i po dzwonku: macha do wszystkich.
    void Bye()
    {
        _look = At(0f, 1.4f, 2f);
        float w = Mathf.Sin(_clock * 6f);
        _m.HandR = At(0.36f + 0.08f * w, _m.ShoulderY + 0.20f, 0.24f);
        _m.PoleR = new Vector3(1f, -0.6f, 0.2f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.08f); _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ElbowR, 70f);
        Face(Lip.Smile, 0.010f, -6f, 0f);
    }

    // ------------------------------------------------------------------ pomocnicze (jak w Librarian)

    Vector3 Right => new(Mathf.Cos(_yaw), 0f, -Mathf.Sin(_yaw));
    static Vector3 Forward(float yaw) => new(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));

    /// Punkt względem stóp: w prawo, w górę, do przodu.
    Vector3 At(float right, float up, float fwd) => _pos + Right * right + new Vector3(0f, up, 0f) + Forward(_yaw) * fwd;

    /// Punkt na linii wzroku z Party, a gdy to gracz, to prosto w kamerę.
    Vector3 Glance()
    {
        Vector3 cam = G.S.CameraPos, far = _pos + Forward(G.P.Sight) * 2.6f + new Vector3(0f, 1.2f, 0f);
        return Mathf.Abs(Mathf.Wrap(Mathf.Atan2(-(cam.X - _pos.X), -(cam.Z - _pos.Z)) - G.P.Sight, -Pi, Pi)) < 0.2f ? cam : far;
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    void Face(Lip lip, float browY, float tilt, float asym)
    {
        _m.Mouth = lip;
        _m.Goal(Ch.BrowY, browY);
        if (tilt != 0f) _m.Goal(Ch.BrowTilt, tilt);
        _m.Goal(Ch.BrowAsym, asym);
    }

    void Squint(float tilt)
    {
        Face(Lip.Frown, -0.008f, tilt, 0.25f);
        _m.Goal(Ch.LidU, 14f);
        _m.Goal(Ch.LidL, -16f);
    }

    void Head(float sight, float dt)
    {
        float rel = Mathf.Clamp(Mathf.Wrap(sight - _yaw, -Pi, Pi), -1.3f, 1.3f);
        _headYaw = MeshKit.Damp(Mathf.Clamp(_headYaw + Mathf.Round((_yaw - _headYaw) / Tau) * Tau, _yaw - 1.4f, _yaw + 1.4f), _yaw + rel, 20f, dt);
        Vector3 d = _look - _m.HeadPos;
        float flat = Mathf.Max(0.25f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z));
        _headPitch = MeshKit.Damp(_headPitch, Mathf.Clamp(Mathf.Atan2(d.Y, flat), -0.85f, 0.4f), 9f, dt);
    }

    void OnSaid(string line) { _talk = Mathf.Max(Voices.Length(Voices.Teacher(line)), Mathf.Clamp(0.35f + line.Length * 0.045f, 0.4f, 3.4f)); _laugh = 0f; }

    void Talk(float dt)
    {
        if (_talk <= 0f) return;
        _talk -= dt;
        float beat = Mathf.Sin(_clock * 21f) + 0.7f * Mathf.Sin(_clock * 13.3f);
        _m.Mouth = beat > 0.3f ? Lip.Open : beat > -0.6f ? Lip.Small : _phase == GamePhase.Caught ? Lip.Grit : Lip.Smile;
        _m.Layer(Ch.HeadPitch, 1.5f * Mathf.Sin(_clock * 9f));
        if (_talk <= 0f && _task == PartyTask.Chat) _laugh = 1.1f;                 // sam się śmieje z tego, co powiedział
    }

    /// Cykl chodu z przebytej drogi, przy pościgu bieg.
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
        float knee = Mathf.Lerp(_m.KneeDeg, 70f, run), swing = _m.Swing * k * Mathf.Lerp(18f, 50f, run);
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
