using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Urywki z imprezy, w kolejności, w jakiej gracz je pamięta. Toast: pięć kieliszków nad kamerą. Dance: tańczą. Speech: kapuś przemawia ze stołu.
/// Conga: wąż przez pokój. Cone: Gufer z pachołkiem na głowie. Floor: gracz leży i patrzy, jak nad nim stoją.
public enum PartyAct { Toast, Dance, Speech, Conga, Cone, Floor }

/// Mieszkanie Gufera po północy. Kolorowe światła płyną powoli, nic nie mruga.
public partial class AfterParty : NightSet
{
    /// Numery do Talk jak przy stole w knajpie: 0 Kumpela, 1 Śpioch, 2 Obrończyni, 3 Kapuś, 4 Gufer.
    const int Sleepy = 1, Snitch = 3, Gufer = 4;
    const float HalfW = 3.1f, BackZ = -2.5f, FrontZ = 2.7f, Ceil = 2.65f, TopY = 0.42f;
    /// Uderzeń na minutę, tyle samo co w SynthNight.Disco.
    public const float Bpm = 122f;
    const float ClinkAt = 0.95f;

    static readonly Vector3 BallAt = V(0f, 2.18f, -0.35f), TableAt = V(0.15f, 0f, -0.95f), SofaAt = V(-1.35f, 0f, -2.0f);
    static readonly Transform3D ShotHeld = NightProps.Held(NightProps.ShotR, 0.030f), BottleHeld = NightProps.Held(NightProps.BottleR, 0.10f);
    static readonly Color[] Neon = { new("ff3d8b"), new("3fb8ff"), new("ffb02e"), new("8b5cff"), new("38e0a0") };

    PartyAct _act;
    Node3D _ball = null!, _tie = null!, _cone = null!, _spin = null!;
    readonly Node3D[] _shots = new Node3D[5];
    Node3D _bottle = null!;
    readonly OmniLight3D[] _lamps = new OmniLight3D[4];
    OmniLight3D _siren = null!, _face = null!;
    MultiMesh _dots = null!;
    readonly Vector3[] _rays = new Vector3[90];
    readonly StandardMaterial3D[] _bulbs = new StandardMaterial3D[5];

    protected override Vector3 Home => Layout.PartyOrigin;
    static Vector3 World(Vector3 v) => Layout.PartyOrigin + v;

    // ================= kadry =================

    /// Kieliszki się zetknęły.
    public bool Clinked => On && _act == PartyAct.Toast && T >= ClinkAt;

    public static (Vector3 at, Vector3 look, float fov) Frame(PartyAct act) => act switch
    {
        PartyAct.Toast => (World(V(0f, 0.66f, 0.70f)), World(V(0f, 1.62f, 0.62f)), 84f),
        PartyAct.Dance => (World(V(0.55f, 1.22f, 2.35f)), World(V(-0.10f, 1.08f, -0.6f)), 58f),
        PartyAct.Speech => (World(V(0.52f, 0.98f, 0.98f)), World(TableAt + V(-0.05f, 1.42f, 0f)), 56f),
        PartyAct.Conga => (World(V(1.7f, 1.30f, 1.9f)), World(V(-0.3f, 1.12f, 0f)), 60f),
        PartyAct.Cone => (World(V(1.05f, 1.42f, 1.55f)), World(V(1.55f, 1.50f, 0.30f)), 46f),
        _ => (World(V(0.10f, 0.16f, 1.30f)), World(V(0.02f, 1.10f, 0.72f)), 80f),
    };

    public void Do(PartyAct act)
    {
        if (!On) return;
        _act = act;
        T = 0f;
        if (!Built) return;
        foreach (var a in Cast) a.M.Visible = true;
        Seat();
        Snap();
    }

    /// Kto gdzie stoi na początku ujęcia. Kto nie gra, śpi na kanapie albo go nie ma.
    void Seat()
    {
        var c = Cast;
        _tie.Visible = _act != PartyAct.Toast && _act != PartyAct.Dance;
        _cone.Visible = _act is PartyAct.Cone or PartyAct.Floor;
        _bottle.Visible = _act is PartyAct.Dance or PartyAct.Conga;
        foreach (var s in _shots) s.Visible = _act == PartyAct.Toast;
        _shots[Snitch].Visible |= _act == PartyAct.Speech;
        _siren.LightEnergy = 0f;
        Sofa(c[Sleepy]);
        switch (_act)
        {
            case PartyAct.Toast:
                for (int i = 0; i < 5; i++)
                {
                    float a = 90f + 72f * i, r = Mathf.DegToRad(a);
                    c[i].Put(V(Mathf.Sin(r) * 0.60f, 0f, 0.62f - Mathf.Cos(r) * 0.60f), 180f - a);
                }
                break;
            case PartyAct.Dance:
                c[0].Put(V(-0.75f, 0f, -0.10f), 165f); c[2].Put(V(0.35f, 0f, 0.10f), 200f); c[Snitch].Put(V(1.55f, 0f, -0.75f), 215f); c[Gufer].Put(V(-0.15f, 0f, -0.85f), 180f);
                break;
            case PartyAct.Speech:
                c[Snitch].Put(TableAt + V(0f, TopY, 0f), 190f); c[0].Put(V(-0.62f, 0f, -0.15f), -28f); c[2].Put(V(1.28f, 0f, -0.42f), 50f); c[Gufer].Put(V(-1.25f, 0f, -0.75f), -80f);
                break;
            case PartyAct.Conga: break;                       // ustawia Pose, bo idą
            case PartyAct.Cone:
                c[Gufer].Put(V(1.55f, 0f, 0.30f), 160f); c[0].Put(V(-0.35f, 0f, -0.55f), 160f); c[2].Put(V(0.40f, 0f, -0.95f), 215f); c[Snitch].Put(TableAt + V(0f, TopY, -0.05f), 160f);
                break;
            default:
                c[0].Put(V(-0.52f, 0f, 0.62f), 0f); c[2].Put(V(0.62f, 0f, 0.55f), 0f); c[Snitch].Put(V(0.05f, 0f, 0.18f), 0f); c[Gufer].Put(V(0.95f, 0f, 1.35f), 0f);
                foreach (int i in new[] { 0, 2, Snitch, Gufer }) { var d = V(0.10f, 0f, 1.20f) - c[i].At; c[i].Yaw = Mathf.Atan2(-d.X, -d.Z); c[i].Place(); }
                break;
        }
    }

    void Sofa(Actor a) => a.Put(SofaAt + V(-0.35f, 0.02f, 0.10f), 176f);

    // ================= gra =================

    protected override void Pose(float dt)
    {
        float beat = Clock * Bpm / 60f;
        Lights(beat);
        _spin.RotationDegrees = V(0f, Clock * 22f, 0f);
        for (int i = 0; i < Cast.Length; i++)
        {
            var a = Cast[i];
            if (i == Sleepy && _act != PartyAct.Toast && _act != PartyAct.Conga) { Sleep(a); continue; }
            switch (_act)
            {
                case PartyAct.Toast: Toast(i, a); break;
                case PartyAct.Conga: Conga(i, a, beat); break;
                case PartyAct.Speech when i == Snitch: Speech(a, beat); break;
                case PartyAct.Cone when i == Gufer: Coned(a); break;
                case PartyAct.Floor: Lean(i, a); break;
                default: Dance(i, a, beat); break;
            }
        }
        Mouths();
    }

    void Mouths()
    {
        foreach (var a in Cast) if (a.Speaks) { a.M.Put(Ch.MouthOpen, NightProps.Lips(Clock + a.Off)); a.M.Put(Ch.Smile, 0.6f); }
    }

    /// Pięć rąk spotyka się nad obiektywem, potem wszyscy piją do dna.
    void Toast(int i, Actor a)
    {
        var m = a.M;
        NightProps.Stand(m);
        m.Omega = 13f;
        float together = Ease((T - 0.15f) / 0.7f) * (1f - Ease((T - 1.25f) / 0.35f)), drink = Ease((T - 1.35f) / 0.35f), tip = Ease((T - 1.7f) / 0.2f) * (1f - Ease((T - 2.4f) / 0.3f)), c = Clock + a.Off;
        m.Put(Ch.Lean, Mathf.Lerp(12f + 14f * together, -4f, drink));
        m.Put(Ch.Side, 3f * Mathf.Sin(c * 1.3f));
        m.Put(Ch.LookPitch, Mathf.Lerp(38f, -20f, tip));
        m.Put(Ch.LookRoll, 7f * Mathf.Sin(c * 0.9f));
        var rest = V(0.17f, 1.12f, -0.26f);
        var mid = V(0.012f, 1.30f - (T > ClinkAt && T < ClinkAt + 0.12f ? 0.012f : 0f), -0.535f);
        float tilt = 75f * tip;
        var foot = rest.Lerp(mid, together).Lerp(m.HeadPoint(V(0f, -0.070f, -0.120f)) - Rot(Vector3.Right, tilt) * V(0f, NightProps.ShotH, NightProps.ShotR), drink);
        NightProps.Hold(m, ShotHeld, foot, Rot(Vector3.Right, tilt), 0.72f);
        m.HandL(V(-0.40f, 1.18f, 0.05f), V(-20f, 60f, 60f), 0.2f);                       // na barku sąsiada
        if (tip > 0.3f) m.Face(0f, 0.25f, 0.3f, 0.3f, 0.2f);
        else if (T > 2.4f) m.Face(-0.6f, 0.4f, 0.5f, 0.8f, 0.1f);                        // mocne
        else m.Face(1f, 0.55f, 0.6f, -0.2f, 0.95f);
    }

    void Dance(int i, Actor a, float beat)
    {
        var m = a.M;
        float c = Clock + a.Off, b = beat * Mathf.Pi + i, hop = Mathf.Abs(Mathf.Sin(b)), sw = Mathf.Sin(b);
        NightProps.Stand(m);
        m.Omega = 14f;
        m.Transform = new Transform3D(new Basis(Vector3.Up, a.Yaw + 0.35f * Mathf.Sin(c * 0.8f)), a.At + V(0.07f * Mathf.Sin(b), 0.055f * hop, 0f));
        m.Gait = b;
        m.Stride = 0.07f;
        m.Put(Ch.Twist, 16f * sw);
        m.Put(Ch.Side, 8f * Mathf.Sin(b + 0.6f));
        m.Put(Ch.Lean, 6f - 6f * hop);
        m.Put(Ch.LookRoll, 9f * Mathf.Sin(b * 0.5f));
        m.Put(Ch.LookPitch, 6f * sw);
        m.Face(1f, 0.25f + 0.35f * hop, 0.5f, -0.2f, i == Gufer ? 0.45f : 0.35f + 0.5f * hop);
        switch (i)
        {
            case 0:                                                                       // ręce w górze
                m.HandL(V(-0.30f + 0.10f * sw, 1.72f + 0.06f * hop, -0.10f), V(70f, 0f, 20f * sw), 0.1f);
                m.HandR(V(0.30f + 0.10f * sw, 1.72f - 0.06f * hop, -0.10f), V(70f, 0f, 20f * sw), 0.1f);
                break;
            case 2:                                                                       // łokcie na zmianę
                m.HandL(V(-0.24f, 1.02f + 0.13f * sw, -0.32f), V(40f, -20f, 40f), 0.9f);
                m.HandR(V(0.24f, 1.02f - 0.13f * sw, -0.32f), V(40f, 20f, -40f), 0.9f);
                break;
            case Gufer:                                                                   // z butelką nad głową
                NightProps.Hold(m, BottleHeld, V(0.26f + 0.06f * sw, 1.60f + 0.05f * hop, -0.14f), Rot(Vector3.Back, 14f * sw), 0.62f);
                m.HandL(V(-0.38f, 1.20f + 0.10f * sw, -0.22f), V(20f, 30f, 70f), 0.05f);
                break;
            default:                                                                      // kapuś: krok według instrukcji
                m.HandL(V(-0.16f, 1.02f + 0.05f * sw, -0.30f), V(10f, -10f, 0f), 0.8f);
                m.HandR(V(0.16f, 1.02f - 0.05f * sw, -0.30f), V(10f, 10f, 0f), 0.8f);
                m.Put(Ch.Twist, 5f * sw);
                m.Face(0.2f, 0f, 0.2f, 0.4f, 0.9f);
                break;
        }
    }

    /// Śpi na siedząco, z głową na oparciu.
    void Sleep(Actor a)
    {
        var m = a.M;
        m.Neutral();
        m.Pen = m.Props = false;
        float c = Clock * 1.6f;
        m.Put(Ch.Lean, -11f + 1.2f * Mathf.Sin(c));
        m.Put(Ch.Side, 9f);
        m.Put(Ch.LookPitch, -24f + 2f * Mathf.Sin(c));
        m.Put(Ch.LookRoll, 22f);
        m.HandL(V(-0.20f, 0.52f, -0.16f), V(-10f, -20f, 0f), 0.2f);
        m.HandR(V(0.20f, 0.52f, -0.16f), V(-10f, 20f, 0f), 0.2f);
        m.Face(0.2f, 0.22f + 0.12f * Mathf.Sin(c), 0f, 0f, 0.05f);
    }

    /// Kapuś na ławie, krawat na głowie.
    void Speech(Actor a, float beat)
    {
        var m = a.M;
        float c = Clock, pump = Mathf.Abs(Mathf.Sin(beat * Mathf.Pi));
        NightProps.Stand(m);
        m.Omega = 12f;
        m.Transform = new Transform3D(new Basis(Vector3.Up, a.Yaw + 0.25f * Mathf.Sin(c * 1.1f)), a.At + V(0.05f * Mathf.Sin(c * 1.7f), 0f, 0f));
        m.Put(Ch.Side, 9f * Mathf.Sin(c * 1.7f));
        m.Put(Ch.Lean, 4f + 5f * Mathf.Sin(c * 2.3f));
        m.Put(Ch.LookPitch, 20f);
        m.Put(Ch.LookRoll, -9f * Mathf.Sin(c * 1.7f));
        m.HandL(V(-0.27f, 1.60f + 0.07f * pump, -0.24f), V(75f, 0f, 0f), 1f);
        m.Put(Ch.LIndex, 1f);
        NightProps.Hold(m, ShotHeld, V(0.33f, 1.22f + 0.03f * Mathf.Sin(c * 5f), -0.30f), Rot(Vector3.Back, 16f * Mathf.Sin(c * 2.6f)), 0.72f);
        m.Face(0.9f, 0.5f, 0.7f, -0.2f, 0.6f);
        m.Put(Ch.Specs, 1f);
    }

    void Conga(int i, Actor a, float beat)
    {
        // kapuś prowadzi, reszta trzyma się poprzednika
        int[] order = { 2, 4, 1, 0, 3 };
        float s = -2.55f + 0.95f * T + 0.52f * order[i], b = beat * Mathf.Pi;
        var at = V(s, 0f, 0.10f + 0.28f * Mathf.Sin(s * 1.5f));
        float yaw = Mathf.Atan2(-1f, -0.42f * Mathf.Cos(s * 1.5f));
        var m = a.M;
        NightProps.Stand(m);
        m.Omega = 14f;
        m.Transform = new Transform3D(new Basis(Vector3.Up, yaw), at + V(0f, 0.05f * Mathf.Abs(Mathf.Sin(b)), 0f));
        m.Gait = b;
        m.Stride = 0.14f;
        m.Put(Ch.Side, 10f * Mathf.Sin(b));
        m.Put(Ch.Lean, 10f);
        m.Put(Ch.LookRoll, -8f * Mathf.Sin(b));
        m.Put(Ch.LookYaw, i == Snitch ? 0f : -26f + 10f * Mathf.Sin(Clock + i));
        m.Face(1f, 0.45f + 0.3f * Mathf.Abs(Mathf.Sin(b)), 0.6f, -0.2f, i == Sleepy ? 0.06f : 0.8f);         // Śpioch idzie, ale się nie obudził
        if (i == Snitch)
        {
            m.HandL(V(-0.24f, 1.62f, -0.18f), V(75f, 0f, 14f * Mathf.Sin(b)), 0.9f);
            m.HandR(V(0.24f, 1.62f, -0.18f), V(75f, 0f, 14f * Mathf.Sin(b)), 0.9f);
        }
        else
        {
            m.HandL(V(-0.15f, 1.24f, -0.40f), V(-12f, 0f, 0f), 0.2f);
            m.HandR(V(0.15f, 1.24f, -0.40f), V(-12f, 0f, 0f), 0.2f);
        }
        if (i != Gufer) return;
        NightProps.Hold(m, BottleHeld, V(0.30f, 1.58f, -0.10f), Rot(Vector3.Back, 14f * Mathf.Sin(b)), 0.62f);
    }

    /// Gufer z pachołkiem na głowie. Nie wie, o co chodzi.
    void Coned(Actor a)
    {
        var m = a.M;
        float c = Clock;
        NightProps.Stand(m);
        m.Omega = 7f;
        m.Put(Ch.Side, 4f * Mathf.Sin(c * 1.4f));
        m.Put(Ch.LookRoll, 6f * Mathf.Sin(c * 1.1f) + (a.Speaks ? 9f : 0f));
        m.Put(Ch.LookPitch, -2f);
        if (a.Speaks)
        {
            m.HandL(V(-0.40f, 1.10f, -0.26f), V(10f, 20f, 95f), 0.05f);                 // rozkłada ręce
            m.HandR(V(0.40f, 1.10f, -0.26f), V(10f, -20f, -95f), 0.05f);
            m.Face(0.2f, 0f, 1f, -0.4f, 0.85f);
        }
        else m.Face(0.6f, 0f, 0.4f, -0.1f, 0.55f);
    }

    /// Pochylają się nad graczem.
    void Lean(int i, Actor a)
    {
        var m = a.M;
        float c = Clock + a.Off;
        NightProps.Stand(m);
        m.Omega = 7f;
        m.Put(Ch.Lean, 30f + 3f * Mathf.Sin(c * 0.8f));
        m.Put(Ch.Side, 4f * Mathf.Sin(c * 0.7f));
        Gaze(a, V(0.10f, 0.16f, 1.30f));
        m.Put(Ch.LookRoll, 12f * Mathf.Sin(c * 0.6f + i));
        m.HandL(V(-0.18f, 0.80f, -0.30f), V(-50f, 0f, 0f), 0.3f);                       // oparci o kolana
        m.HandR(V(0.18f, 0.80f, -0.30f), V(-50f, 0f, 0f), 0.3f);
        if (i == Snitch) { m.HandL(V(-0.12f, 1.02f, -0.30f), V(20f, -30f, 60f), 0.6f); m.HandR(V(0.10f, 1.06f + 0.01f * Mathf.Sin(c * 9f), -0.32f), V(20f, 30f, -20f), 0.8f); m.Put(Ch.Specs, 1f); }
        m.Face(i == Gufer ? 0.7f : -0.2f, 0f, 0.8f, 0.5f, i == Gufer ? 0.6f : 1.1f);
    }

    // ================= światło =================

    void Lights(float beat)
    {
        bool floor = _act == PartyAct.Floor;
        float pulse = 0.82f + 0.18f * Mathf.Cos(beat * Mathf.Tau);                       // oddycha w rytmie, bez błysków
        for (int i = 0; i < _lamps.Length; i++)
        {
            float a = Clock * (0.35f + 0.08f * i) + i * Mathf.Tau / _lamps.Length, hue = Clock * 0.16f + i;
            var from = Neon[(int)hue % Neon.Length];
            _lamps[i].LightColor = from.Lerp(Neon[((int)hue + 1) % Neon.Length], Ease(hue - (int)hue));
            _lamps[i].Position = V(1.9f * Mathf.Sin(a), 2.15f, 0.1f + 1.6f * Mathf.Cos(a));
            _lamps[i].LightEnergy = (floor ? 0.8f : 1.35f) * pulse;
        }
        for (int i = 0; i < _bulbs.Length; i++) _bulbs[i].EmissionEnergyMultiplier = 1.5f + 0.6f * Mathf.Sin(Clock * 1.7f + i * 1.3f);

        // niebieskie światło zza okna: powolne i miękkie
        float blue = floor ? Ease((T - 5.2f) / 1.2f) : 0f;
        _siren.LightEnergy = blue * (1.6f + 1.5f * Mathf.Sin(Clock * 6.0f));

        // plamki z kuli: każdy promień kończy się na ścianie, suficie albo podłodze
        for (int i = 0; i < _rays.Length; i++)
        {
            var d = Rot(Vector3.Up, Clock * 22f) * _rays[i];
            float far = 20f;
            var n = Vector3.Up;
            void Hit(float at, float dir, Vector3 normal) { if (Mathf.Abs(dir) < 0.001f) return; float k = at / dir; if (k > 0f && k < far) { far = k; n = normal; } }
            Hit(HalfW - BallAt.X, d.X, Vector3.Left); Hit(-HalfW - BallAt.X, d.X, Vector3.Right);
            Hit(Ceil - BallAt.Y, d.Y, Vector3.Down); Hit(-BallAt.Y, d.Y, Vector3.Up);
            Hit(FrontZ - BallAt.Z, d.Z, Vector3.Forward); Hit(BackZ - BallAt.Z, d.Z, Vector3.Back);
            var p = BallAt + d * far + n * 0.012f;
            float size = 0.055f + 0.018f * far;
            _dots.SetInstanceTransform(i, new Transform3D(Basis.LookingAt(-n, Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up) * Basis.FromScale(Vector3.One * size), p));
            _dots.SetInstanceColor(i, new Color(Neon[i % Neon.Length].Lerp(Colors.White, 0.55f), 0.42f * pulse));
        }
    }

    // ================= budowa =================

    protected override void Raise()
    {
        Sky = Indoors("5b4a8c", 0.55f, 0.8f);
        var b = new ClassroomProps.Batch();
        Shell(b);
        Furniture(b);
        Mess(b);
        b.Flush(this);
        Friends();
        Dress();

        for (int i = 0; i < _lamps.Length; i++) _lamps[i] = Omni("Kolor" + i, V(0f, 2f, 0f), 4.2f, 1f, "ffffff");
        _face = Omni("Zza kamery", V(0.3f, 1.9f, 2.2f), 3.6f, 0.55f, "ffd9b0");
        Omni("Kuchnia", V(2.5f, 1.9f, -1.9f), 2.4f, 0.9f, "ffc070");
        _siren = Omni("Syrena", V(-1.6f, 1.6f, 2.2f), 6f, 0f, "2f6bff");
        BuildDots();
    }

    void Shell(ClassroomProps.Batch b)
    {
        Color wall = new("565070"), low = new("453f5c"), floor = new("6b4a33");
        const float w = 0.2f;
        b.Slab(-HalfW - w, HalfW + w, Ceil, Ceil + w, BackZ - w, FrontZ + w, new Color("5d587a"));
        b.Slab(-HalfW - w, HalfW + w, -0.2f, 0f, BackZ - w, FrontZ + w, floor);
        b.Slab(-HalfW - w, HalfW + w, 0f, Ceil, BackZ - w, BackZ, wall);
        b.Slab(-HalfW - w, HalfW + w, 0f, Ceil, FrontZ, FrontZ + w, wall);
        b.Slab(-HalfW - w, -HalfW, 0f, Ceil, BackZ - w, FrontZ + w, low);
        b.Slab(HalfW, HalfW + w, 0f, Ceil, BackZ - w, FrontZ + w, low);
        for (int i = 0; i < 30; i++) b.Box(V(0.012f, 0.002f, FrontZ - BackZ), floor.Darkened(0.3f), V(-HalfW + 0.1f + i * 0.21f, 0.001f, 0.5f * (FrontZ + BackZ)), default, false);
        foreach (float z in new[] { BackZ + 0.02f, FrontZ - 0.02f }) b.Box(V(2f * HalfW, 0.10f, 0.03f), new Color("d8d0c4"), V(0f, 0.05f, z));

        // okno z nocnym miastem na lewej ścianie
        const float x = -HalfW + 0.02f, y = 1.55f, z0 = 0.4f;
        b.Box(V(0.02f, 1.25f, 1.70f), MeshKit.Mat(new Color("131a38"), 0.4f, 0f, 0.35f), V(x, y, z0), default, false);
        var r = new Random(5);
        for (int i = 0; i < 34; i++)
            b.Box(V(0.006f, 0.045f, 0.035f), MeshKit.Mat(new Color(r.Next(3) == 0 ? "9fd0ff" : "ffd58a"), 0.5f, 0f, 1.3f), V(x + 0.012f, y - 0.55f + 0.085f * r.Next(9), z0 - 0.78f + 0.078f * r.Next(20)), default, false);
        foreach (float e in new[] { -1f, 0f, 1f }) b.Box(V(0.06f, 1.31f, 0.06f), new Color("ded6ca"), V(x + 0.02f, y, z0 + e * 0.85f));
        foreach (float e in new[] { -1f, 1f }) b.Box(V(0.08f, 0.06f, 1.80f), new Color("ded6ca"), V(x + 0.02f, y + e * 0.64f, z0));

        // plakaty i napis
        b.Box(V(0.62f, 0.86f, 0.012f), new Color("e8c04a"), V(1.05f, 1.62f, BackZ + 0.01f), V(0f, 0f, 2f), false);
        b.Box(V(0.50f, 0.36f, 0.012f), new Color("c23f54"), V(1.05f, 1.74f, BackZ + 0.02f), V(0f, 0f, 2f), false);
        Label("ZALICZONE", 0.105f, new Color("2a2036"), V(1.05f, 1.36f, BackZ + 0.025f), V(0f, 0f, 2f));
        for (int i = 0; i < 9; i++)
        {
            // girlanda trójkątów z literami
            float u = (i - 4f) / 4f, gx = -0.95f + u * 1.55f, gy = 2.30f - 0.20f * (1f - u * u);
            b.Box(V(0.27f, 0.27f, 0.008f), Neon[i % Neon.Length], V(gx, gy, BackZ + 0.03f), V(0f, 0f, 45f + 7f * u), false);
            string s = "ZDANE!!!!";
            Label(s[i].ToString(), 0.21f, Colors.White, V(gx, gy - 0.005f, BackZ + 0.042f), V(0f, 0f, 7f * u));
        }
        // sznur lampek pod sufitem
        for (int i = 0; i < _bulbs.Length; i++) _bulbs[i] = MeshKit.NewMat(Neon[i], 0.4f, 0f, 1.5f);
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < 22; i++)
            {
                float u = i / 21f, sag = 0.10f * Mathf.Sin(u * Mathf.Pi * 4f) * Mathf.Sin(u * Mathf.Pi * 4f);
                var at = side == 0 ? V(Mathf.Lerp(-HalfW, HalfW, u), Ceil - 0.10f - sag, BackZ + 0.05f) : V(HalfW - 0.05f, Ceil - 0.10f - sag, Mathf.Lerp(BackZ, FrontZ, u));
                b.Put(b.BallM, _bulbs[i % _bulbs.Length], ClassroomProps.Xf(at, V(0.048f, 0.060f, 0.048f)), false);
            }
    }

    void Label(string text, float h, Color c, Vector3 at, Vector3 rot = default)
    {
        var l = ClassroomProps.Text(this, text, h, c, at, rot);
        l.Font = UiKit.HandBold;
        l.DoubleSided = false;
    }

    void Furniture(ClassroomProps.Batch b)
    {
        // kanapa
        Color sofa = new("3f7f83"), cushion = new("4d969a");
        b.At(SofaAt);
        b.Box(V(2.1f, 0.30f, 0.80f), sofa, V(0f, 0.20f, 0f));
        b.Box(V(2.1f, 0.62f, 0.22f), sofa, V(0f, 0.60f, -0.34f), V(-8f, 0f, 0f));
        foreach (float e in new[] { -1f, 1f })
        {
            b.Box(V(0.20f, 0.52f, 0.82f), sofa.Darkened(0.12f), V(e * 1.06f, 0.36f, 0f));
            b.Box(V(0.96f, 0.13f, 0.66f), cushion, V(e * 0.49f, 0.385f, 0.05f));
        }
        b.Box(V(0.36f, 0.34f, 0.12f), new Color("e0a63a"), V(0.72f, 0.60f, -0.12f), V(-14f, 0f, 14f));

        // ława
        b.At(TableAt);
        b.Box(V(1.15f, 0.05f, 0.62f), new Color("8b5a35"), V(0f, TopY - 0.025f, 0f));
        foreach (float ex in new[] { -1f, 1f }) foreach (float ez in new[] { -1f, 1f }) b.Box(V(0.05f, TopY - 0.05f, 0.05f), new Color("5a3920"), V(ex * 0.52f, 0.5f * (TopY - 0.05f), ez * 0.26f));

        // blat kuchenny z butelkami i miską
        b.At(V(2.55f, 0f, -1.7f));
        b.Box(V(0.95f, 0.88f, 1.45f), new Color("d9cdb8"), V(0f, 0.44f, 0f));
        b.Box(V(1.02f, 0.05f, 1.50f), new Color("7a5237"), V(0f, 0.905f, 0f));
        Color[] glass = { new("2f7a48"), new("a8542a"), new("d8e6ee"), new("7a2440"), new("2f7a48"), new("d8b040") };
        for (int i = 0; i < 9; i++)
        {
            float x = -0.30f + 0.16f * (i % 3), z = -0.55f + 0.17f * i % 1.1f, h = 0.20f + 0.03f * (i % 2);
            var m = MeshKit.Mat(glass[i % glass.Length], 0.18f, 0.1f);
            b.Put(b.RoundM, m, ClassroomProps.Xf(V(x, 0.93f + 0.5f * h, z), V(0.075f, h, 0.075f)));
            b.Put(b.RoundM, m, ClassroomProps.Xf(V(x, 0.93f + h + 0.04f, z), V(0.028f, 0.09f, 0.028f)));
        }
        // lodówka z magnesami
        b.At(V(2.72f, 0f, -0.45f));
        b.Box(V(0.68f, 1.75f, 0.70f), new Color("c9d3da"), V(0f, 0.875f, 0f));
        b.Box(V(0.02f, 0.02f, 0.66f), new Color("8a949c"), V(-0.345f, 1.16f, 0f), default, false);
        b.Tube(V(-0.37f, 1.25f, -0.26f), V(-0.37f, 1.60f, -0.26f), 0.014f, Palette.Metal);
        for (int i = 0; i < 7; i++) b.Box(V(0.012f, 0.055f, 0.055f), Neon[i % Neon.Length], V(-0.348f, 0.85f + 0.11f * (i % 4), -0.18f + 0.13f * (i % 3)), V(12f * (i - 3), 0f, 0f), false);

        // kolumny głośnikowe
        foreach (var (x, h) in new[] { (-2.75f, 1.25f), (0.62f + 1.02f, 0.95f) })
        {
            b.At(V(x, 0f, -2.22f), x < 0f ? 24f : -8f);
            b.Box(V(0.42f, h, 0.36f), new Color("1d1a24"), V(0f, 0.5f * h, 0f));
            foreach (var (y, d) in new[] { (0.28f, 0.32f), (h - 0.24f, 0.22f) })
            {
                b.Put(b.RoundM, MeshKit.Mat(new Color("3a3546")), ClassroomProps.Xf(V(0f, y, 0.185f), V(d, 0.02f, d), V(90f, 0f, 0f)), false);
                b.Ball(d * 0.42f, new Color("6a6480"), V(0f, y, 0.19f), false);
            }
        }
        b.At(Vector3.Zero);
    }

    /// Kubeczki, pudełka po pizzy, balony, konfetti.
    void Mess(ClassroomProps.Batch b)
    {
        var r = new Random(12);
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        var cup = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.36f, Height = 1f, RadialSegments = 18, Rings = 1 };
        var red = MeshKit.Mat(new Color("d8412f"), 0.5f);
        void Cup(Vector3 at, bool down)
        {
            float yaw = R(0f, 360f);
            b.Put(cup, red, down ? ClassroomProps.Xf(at + V(0f, 0.036f, 0f), V(0.082f, 0.115f, 0.082f), V(90f, yaw, 0f)) : ClassroomProps.Xf(at + V(0f, 0.058f, 0f), V(0.082f, 0.115f, 0.082f)));
        }
        b.At(Vector3.Zero);
        foreach (var (x, z) in new[] { (-0.42f, 0.18f), (0.40f, -0.20f), (0.46f, 0.16f) }) Cup(TableAt + V(x, TopY, z), false);
        for (int i = 0; i < 6; i++) Cup(V(2.32f + 0.10f * (i % 2), 0.93f, -1.15f + 0.09f * i), false);
        for (int i = 0; i < 9; i++) Cup(V(R(-2.6f, 2.3f), 0f, R(-1.4f, 2.3f)), true);
        for (int i = 0; i < 3; i++)
        {
            b.At(V(1.15f, 0.021f + 0.042f * i, -1.75f), 8f * i - 6f);
            b.Box(V(0.40f, 0.040f, 0.40f), new Color("d6b98c"), Vector3.Zero);
            b.Box(V(0.22f, 0.002f, 0.10f), new Color("b23a2c"), V(0f, 0.021f, 0f), default, false);
        }
        b.At(Vector3.Zero);
        for (int i = 0; i < 210; i++)
            b.Box(V(0.022f, 0.002f, 0.012f), Neon[i % Neon.Length], V(R(-2.9f, 2.9f), 0.003f + 0.0005f * (i % 5), R(-1.5f, 2.5f)), V(0f, R(0f, 180f), 0f), false);
        // balony pod sufitem
        for (int i = 0; i < 9; i++)
        {
            var at = V(R(-2.7f, 2.4f), Ceil - R(0.17f, 0.24f), R(-2.2f, 2.0f));
            if (at.DistanceTo(BallAt) < 0.7f) continue;
            b.Put(b.BallM, MeshKit.Mat(Neon[i % Neon.Length], 0.25f), ClassroomProps.Xf(at, V(0.27f, 0.33f, 0.27f)));
            b.Tube(at - V(0f, 0.16f, 0f), at - V(R(-0.05f, 0.05f), R(0.6f, 0.9f), 0f), 0.0025f, new Color("e6e0ee"), false);
        }
    }

    void Dress()
    {
        for (int i = 0; i < _shots.Length; i++)
        {
            _shots[i] = MeshKit.Pivot(Cast[i].M.GetNode<Node3D>("DlonP"), Vector3.Zero, "Kieliszek");
            _shots[i].Transform = ShotHeld;
            new NightProps.Shot(_shots[i]).Level = 0.85f;
        }
        _bottle = NightProps.Bottle(Cast[Gufer].M.GetNode<Node3D>("DlonP"));
        _bottle.Transform = BottleHeld;

        // krawat na głowie kapusia: opaska, węzeł i koniec na ramieniu
        var skull = Cast[Snitch].M.GetNode<Node3D>("Tulow/Glowa/Czaszka");
        _tie = MeshKit.Pivot(skull, V(0f, 0.072f, 0.004f), "Krawat");
        _tie.RotationDegrees = V(-9f, 0f, 0f);
        var silk = MeshKit.Mat(new Color("b5303c"), 0.6f);
        var band = MeshKit.Add(_tie, new TorusMesh { InnerRadius = 0.112f, OuterRadius = 0.130f, Rings = 40, RingSegments = 10 }, silk, Vector3.Zero);
        band.Scale = V(1f, 1.9f, 1.06f);
        MeshKit.Ball(_tie, V(0.040f, 0.036f, 0.030f), new Color("8f2230"), V(-0.108f, 0f, -0.062f));
        MeshKit.Box(_tie, V(0.010f, 0.17f, 0.040f), new Color("b5303c"), V(-0.142f, -0.088f, -0.058f), V(0f, 10f, -12f));
        MeshKit.Box(_tie, V(0.010f, 0.10f, 0.032f), new Color("8f2230"), V(-0.134f, -0.055f, -0.088f), V(0f, 10f, -8f));

        _cone = NightProps.Cone(Cast[Gufer].M.GetNode<Node3D>("Tulow/Glowa/Czaszka"));
        _cone.Transform = new Transform3D(Rot(Vector3.Back, 7f) * Rot(Vector3.Right, -5f), V(0f, 0.125f, 0.010f));

        // kula dyskotekowa z kwadratowych lusterek
        _ball = MeshKit.Pivot(this, BallAt, "Kula");
        MeshKit.Cyl(_ball, 0.004f, 0.004f, Ceil - BallAt.Y, Palette.Metal, V(0f, 0.5f * (Ceil - BallAt.Y), 0f), null, 8);
        _spin = MeshKit.Pivot(_ball, Vector3.Zero, "Lusterka");
        var g = new ClassroomProps.Batch();
        g.Ball(0.27f, new Color("55586a"), Vector3.Zero);
        var mirror = MeshKit.Mat(new Color("dfe6f4"), 0.12f, 0.75f, 0.10f);
        for (int row = 1; row < 11; row++)
        {
            float lat = Mathf.Pi * row / 11f, ring = Mathf.Sin(lat);
            int n = Mathf.Max(4, Mathf.RoundToInt(22f * ring));
            for (int i = 0; i < n; i++)
            {
                float lon = Mathf.Tau * i / n;
                var d = V(ring * Mathf.Sin(lon), Mathf.Cos(lat), ring * Mathf.Cos(lon));
                g.Put(g.BoxM, mirror, new Transform3D(Basis.LookingAt(-d, Mathf.Abs(d.Y) > 0.95f ? Vector3.Right : Vector3.Up) * Basis.FromScale(V(0.034f, 0.034f, 0.006f)), d * 0.137f), false);
            }
        }
        g.Flush(_spin);
    }

    void BuildDots()
    {
        var r = new Random(9);
        for (int i = 0; i < _rays.Length; i++)
        {
            float y = -0.85f + 1.55f * (float)r.NextDouble(), a = Mathf.Tau * (float)r.NextDouble(), ring = Mathf.Sqrt(1f - y * y);
            _rays[i] = V(ring * Mathf.Sin(a), y, ring * Mathf.Cos(a));
        }
        var g = new Gradient();
        g.SetColor(0, Colors.White);
        g.SetColor(1, new Color(1f, 1f, 1f, 0f));
        g.AddPoint(0.55f, new Color(1f, 1f, 1f, 0.85f));
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoTexture = new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f), Width = 64, Height = 64 },
        };
        _dots = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new QuadMesh { Size = Vector2.One } };
        _dots.InstanceCount = _rays.Length;
        AddChild(new MultiMeshInstance3D { Name = "Plamki", Multimesh = _dots, MaterialOverride = mat, CustomAabb = new Aabb(V(-4f, -1f, -4f), V(8f, 5f, 8f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
