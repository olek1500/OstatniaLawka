using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Knajpa po egzaminie: stolik, trójka znajomych, kapuś i kufle. Stoi w Layout.PubOrigin, widać ją tylko w scenie "Na piwo".
/// Kamerę prowadzi Finale (Seat, Look, HeadOf). Reszta sama: kto siedzi, ten pije, gada, śmieje się i patrzy na mówiącego.
public partial class PubRoom : Node3D, IModule
{
    /// Numery do Say i HeadOf: 0 różowy sweter, 1 fioletowa bluza, 2 blondynka w zielonym, 3 kapuś.
    const int Snitch = 3, Player = -1, Nobody = -2;

    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static readonly Vector3 Eye = new(0f, 1.2f, 0.95f), Aim = new(0f, 1.03f, -0.6f);

    // Do strojenia: rozsadzenie, czasy, światło.
    static readonly float[] Around = { -76f, -32f, 76f, 32f };                 // stopnie od osi -Z, + w prawo z miejsca gracza
    static readonly float[] ClinkAngle = { -108f, -36f, 108f, 36f };           // kufle przy stuknięciu stoją co 72 stopnie
    static readonly float[] BaseLean = { 11f, 15f, 9f, 4f };
    const float SeatR = 0.80f, ClinkR = 0.079f, ClinkY = 0.93f;
    const float ToastTime = 2.2f, ClinkAt = 0.6f, SipTime = 1.6f, GuestSip = 2.3f, Lag = 0.12f;
    const float LampY = 2.0f, KeyE = 2.7f, FillE = 0.55f, BarE = 1.3f, WallE = 0.7f, DuskE = 0.7f;
    static readonly Vector3 RestMug = new(0.135f, PubProps.TableY + 0.004f, -0.415f), RestNear = new(0.050f, PubProps.TableY + 0.004f, -0.400f);   // względem krzesła
    static readonly Vector3 MyRest = new(0.215f, PubProps.TableY + 0.004f, 0.250f);
    static readonly Vector3 GuestBar = new(0f, -0.026f, -0.042f), MyBar = new(0f, -0.028f, -0.045f);   // gdzie w dłoni jest ucho kufla

    sealed class Guest
    {
        public StudentModel M = null!;
        public PubProps.Mug Mug = null!;
        public Transform3D At, Inv;            // krzesło w układzie sali i odwrotnie
        public Vector3 Clink;                  // dno kufla przy stuknięciu, względem krzesła
        public int Eyes = Player;              // na kogo patrzy
        public float EyesIn, Clock;
        public float SipT = -1f, SipIn;
        public float LaughT, Laugh;
        public float SpecsT = -1f, SpecsIn;    // kapuś poprawia okulary
    }

    readonly Guest[] _guests = new Guest[4];
    Random _vis = new(17);
    bool _headless, _staged;
    float _time;

    float _toast = -1f, _sip = -1f, _sulk;
    int _talk = Nobody;
    float _talkT, _talkFor, _quiet;

    // gracz: kufel na sprężynie, dłoń przyklejona do ucha
    Node3D _me = null!;
    HandModel _hand = null!;
    MeshInstance3D _arm = null!;
    PubProps.Mug _mug = null!;
    Vector3 _mugAt, _mugV;
    float _tip, _tipV, _near;

    readonly MeshInstance3D[] _drops = new MeshInstance3D[9];
    readonly Vector3[] _dropAt = new Vector3[9], _dropV = new Vector3[9];
    float _splash = -1f;

    StandardMaterial3D[] _snow = Array.Empty<StandardMaterial3D>(), _bulbs = Array.Empty<StandardMaterial3D>();
    SpotLight3D _key = null!;

    // ================= publiczne API =================

    /// Skąd patrzy gracz i na co, w układzie świata.
    public Vector3 Seat => Layout.PubOrigin + Eye;
    public Vector3 Look => Layout.PubOrigin + Aim;
    /// Kufle zetknęły się od ostatniego Toast (do zgrania dźwięku).
    public bool Clinked { get; private set; }

    /// Środek głowy do kadrowania, w układzie świata. Połowa ruchu głowy jest wytłumiona, żeby kadr nie pływał.
    public Vector3 HeadOf(int who)
    {
        if (who == Gufer) return Layout.PubOrigin + GuferHead;
        if (who < 0 || who >= Around.Length) return Seat;
        var rest = Chair(who) * V(0f, 1.15f, -0.07f);
        var g = _guests[who];
        return Layout.PubOrigin + (g == null || !_staged ? rest : rest.Lerp(Head(g), 0.5f));
    }

    public void Stage(bool on)
    {
        if (on == _staged) return;
        _staged = on;
        Visible = on;
        _toast = _sip = _splash = -1f;
        _talk = Nobody;
        _talkT = _talkFor = _quiet = _sulk = 0f;
        Clinked = false;
        ResetGufer();
        ResetAlone();
        if (on && !_headless) Settle();
    }

    /// Wszyscy unoszą kufle, stuknięcie po 0,6 s, potem łyk. Powtórzone w trakcie unoszenia nic nie zmienia.
    public void Toast()
    {
        if (!_staged || _toast is >= 0f and < 1f) return;
        _toast = 0f;
        _sip = -1f;
        Clinked = false;
        if (_headless) return;
        foreach (var g in _guests) { g.SipT = g.SpecsT = -1f; g.SipIn = Rand(4f, 8f); }
    }

    /// Mówi who przez tyle sekund: reszta patrzy na niego. 4 to Gufer, inna liczba spoza 0..3 znaczy, że mówi gracz.
    public void Say(int who, float seconds)
    {
        if (!_staged) return;
        _talk = who >= 0 && who <= Gufer ? who : Player;
        _talkT = 0f;
        _talkFor = Mathf.Max(0.2f, seconds);
        if (_headless) return;
        for (int i = 0; i < _guests.Length; i++)
        {
            var g = _guests[i];
            g.EyesIn = i == _talk ? 0f : Rand(0.05f, 0.40f);
            if (i == _talk) { g.SpecsT = -1f; g.LaughT = 0f; if (g.SipT >= 0f) g.SipT = Mathf.Max(g.SipT, 0.72f * GuestSip); g.SipIn = _talkFor + Rand(1f, 3f); }
        }
    }

    /// Gracz pije: kufel podchodzi do kamery i wraca. Reszta w tym czasie patrzy na niego.
    public void Sip()
    {
        if (!_staged || _toast >= 0f || _sip is >= 0f and < 1f) return;
        _sip = 0f;
        if (_headless) return;
        foreach (var g in _guests) g.EyesIn = Rand(0.05f, 0.45f);
    }

    // ================= moduł =================

    public void Build()
    {
        Position = Layout.PubOrigin;
        Visible = false;
        _headless = DisplayServer.GetName() == "headless";
        if (_headless) return;                                  // boty nie potrzebują obrazu, a API liczy się ze stałych

        var rests = new Vector3[Around.Length + 1];
        for (int i = 0; i < Around.Length; i++) rests[i] = Chair(i) * Rest(i);
        rests[^1] = MyRest;

        var b = new ClassroomProps.Batch();
        PubProps.Shell(b, this);
        _snow = PubProps.Window(b, this);
        PubProps.Offer(b, this);
        PubProps.Dartboard(b, this);
        PubProps.Bar(b, this);
        PubProps.Clutter(b, this);
        PubProps.Table(b, this, rests);
        PubProps.Pendant(b, LampY);
        for (int i = 0; i < Around.Length; i++) PubProps.PubChair(b, Chair(i).Origin, 180f - Around[i]);
        b.Flush(this);
        _bulbs = PubProps.Lights(this);

        BuildGuests();
        BuildPlayer();
        BuildGufer();
        BuildAlone();
        BuildLight();
        for (int i = 0; i < _drops.Length; i++)
        {
            float d = 0.007f + 0.003f * (i % 3);
            _drops[i] = MeshKit.Ball(this, V(d, d, d), Palette.Chalk, Vector3.Zero);
            _drops[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _drops[i].Visible = false;
        }
        Bus.FinaleSaid += OnSaid;
    }

    public override void _ExitTree() => Bus.FinaleSaid -= OnSaid;

    public void ResetForLevel(LevelConfig cfg) => Stage(false);

    /// Kwestia gracza: wszyscy patrzą w kamerę.
    void OnSaid(string who, string what)
    {
        if (_staged && who == "Ty") Say(Player, 0.9f + what.Length * 0.055f);
    }

    /// Blondynka trzyma kufel bliżej siebie, bo z prawej ma łokieć kapusia.
    static Vector3 Rest(int i) => i == 2 ? RestNear : RestMug;

    static Transform3D Chair(int i)
    {
        float a = Mathf.DegToRad(Around[i]);
        return new Transform3D(new Basis(Vector3.Up, Mathf.Pi - a), V(Mathf.Sin(a) * SeatR, 0f, -Mathf.Cos(a) * SeatR));
    }

    static Vector3 Ring(float deg, float r, float y) => V(Mathf.Sin(Mathf.DegToRad(deg)) * r, y, -Mathf.Cos(Mathf.DegToRad(deg)) * r);

    /// Kufel w układzie dłoni: ucho w garści, góra kufla od strony kciuka.
    static Transform3D Held(Vector3 bar)
    {
        var turn = new Basis(Vector3.Up, Vector3.Left, Vector3.Back);
        return new Transform3D(turn, bar - turn * V(PubProps.GripX, PubProps.GripY, 0f));
    }

    static readonly Transform3D GuestHeld = Held(GuestBar), MyHeldInv = Wrist(15f) * Held(MyBar).AffineInverse();

    /// Nadgarstek ugięty wokół ucha: przedramię opada do krawędzi stołu, a kufel stoi prosto.
    static Transform3D Wrist(float deg)
    {
        var grip = V(PubProps.GripX, PubProps.GripY, 0f);
        var bend = Rot(Vector3.Right, deg);
        return new Transform3D(bend, grip - bend * grip);
    }

    /// Ci sami ludzie co w sali (Students.Build). Kolejność jak numery do Say.
    internal static StudentLook[] Looks()
    {
        var c = Palette.Clothes;
        var h = Palette.Hair;
        var k = Palette.Skin;
        return new StudentLook[]
        {
            new() { Style = StudentHair.Bun, Cut = StudentTop.Pattern, Skin = k[0], Hair = h[5], Top = c[7], Accent = c[5], Trousers = c[1], Bag = c[0], Wide = 0.92f, Tall = 0.97f },
            new() { Style = StudentHair.HoodUp, Skin = k[1], Hair = h[4], Top = c[4], Accent = c[5], Trousers = c[6], Bag = c[2], Wide = 0.95f, Tall = 0.97f },
            new() { Style = StudentHair.Long, Cut = StudentTop.Crew, Skin = k[0], Hair = h[3], Top = c[3], Accent = c[2], Trousers = c[1], Bag = c[7], Wide = 0.93f, Tall = 0.98f, BagSide = -1f },
            new() { Style = StudentHair.Slick, Cut = StudentTop.Vest, Skin = k[0], Hair = h[4], Top = new Color("2c3a5a"), Accent = Palette.Paper, Trousers = c[6], Bag = Palette.WoodDark, Wide = 0.93f, Tall = 1.02f, Glasses = true, Brow = 0.8f },
        };
    }

    /// Kaptur jest skorupą bez środka: od przodu trzeba mu dać podszewkę.
    internal static void Lining(StudentModel m, StudentLook look)
    {
        if (look.Style == StudentHair.HoodUp)
            MeshKit.Ball(m.GetNode<Node3D>("Tulow/Glowa/Czaszka"), V(0.262f, 0.322f, 0.100f), look.Top.Darkened(0.45f), V(0f, 0.004f, 0.034f), null, "Podszewka");
    }

    void BuildGuests()
    {
        var looks = Looks();
        Color lager = new("e09a2c"), dark = new("4a2413"), honey = new("cf7a24");
        Color[] beer = { honey, dark, lager, lager };
        for (int i = 0; i < _guests.Length; i++)
        {
            var at = Chair(i);
            var m = new StudentModel { Name = $"Gosc_{i}", Transform = at };
            AddChild(m);
            m.Build(looks[i]);
            Lining(m, looks[i]);
            var mug = new PubProps.Mug(m.GetNode<Node3D>("DlonP"), beer[i], new Color("fbf3e0"));
            mug.Root.Transform = GuestHeld;
            _guests[i] = new Guest { M = m, Mug = mug, At = at, Inv = at.AffineInverse(), Clink = at.AffineInverse() * Ring(ClinkAngle[i], ClinkR, ClinkY) };
        }
    }

    void BuildPlayer()
    {
        _me = MeshKit.Pivot(this, Vector3.Zero, "Gracz");
        var sleeve = Palette.Clothes[1];
        _hand = new HandModel(_me, 1f, Palette.Skin[0], sleeve, sleeve.Darkened(0.28f), "DlonZKuflem");
        _hand.Snap(0.80f, 0.82f, 0.84f, 0.55f, 0f);
        _arm = MeshKit.Cyl(_me, 0.060f, 0.046f, 1f, sleeve, Vector3.Zero, null, 20, "Ramie");
        _mug = new PubProps.Mug(_me, new Color("e09a2c"), new Color("fbf3e0"));
    }

    void BuildLight()
    {
        // Jedyne światło z cieniem: lampa nad środkiem stołu, oświetla blat i twarze dookoła.
        _key = new SpotLight3D
        {
            Name = "Lampa", SpotRange = 4.2f, SpotAttenuation = 0.9f, SpotAngle = 74f, SpotAngleAttenuation = 1.1f, LightColor = new Color("ffc888"), LightEnergy = KeyE,
            LightSpecular = 0.5f, LightVolumetricFogEnergy = 0.6f, ShadowEnabled = true, ShadowBlur = 1.6f,
            Transform = new Transform3D(Godot.Basis.LookingAt(Vector3.Down, Vector3.Forward), V(0f, LampY - 0.05f, 0f)),
        };
        AddChild(_key);
        Omni("Zza gracza", V(0.25f, 1.75f, 1.35f), 3.4f, FillE, "ffcf9c");
        Omni("Bar", V(2.05f, 1.95f, -1.55f), 2.8f, BarE, "ffab55");
        Omni("Sciana", V(-0.15f, 2.25f, -1.75f), 2.6f, WallE, "ffbf80");
        Omni("Zmierzch", V(-1.83f, 1.55f, -2.10f), 1.9f, DuskE, "8fa6e0");
        Omni("Lewa", V(-2.5f, 1.9f, -0.4f), 2.6f, 0.6f, "ffb070");
        Omni("Prawa", V(2.5f, 1.9f, 0.1f), 2.6f, 0.6f, "ffb070");
    }

    void Omni(string name, Vector3 at, float range, float energy, string color) => AddChild(new OmniLight3D
    {
        Name = name, Position = at, OmniRange = range, OmniAttenuation = 0.8f, LightEnergy = energy, LightColor = new Color(color),
        LightSpecular = 0.15f, LightVolumetricFogEnergy = 0f, ShadowEnabled = false,
    });

    // ================= pętla =================

    /// Scena od pierwszej klatki siedzi z kuflami w dłoniach, bez dolatywania z pozy szkolnej.
    void Settle()
    {
        _vis = new Random(17);
        _time = 0f;
        for (int i = 0; i < _guests.Length; i++)
        {
            var g = _guests[i];
            g.M.ResetPose(40 + i * 7);
            g.Mug.Level = i == Snitch ? 1f : 0.96f - 0.03f * i;
            g.Clock = i * 3.7f;
            g.Eyes = Player;
            g.EyesIn = Rand(0.6f, 2.5f);
            g.SipT = g.SpecsT = -1f;
            g.SipIn = 5f + i * 2.3f;
            g.SpecsIn = 3.5f;
            g.LaughT = g.Laugh = 0f;
        }
        for (int step = 0; step < 24; step++)
            for (int i = 0; i < _guests.Length; i++) { Pose(i, 0.05f); _guests[i].M.Animate(0.05f); }
        _mug.Level = 1f;
        _mugAt = MyRest;
        _mugV = Vector3.Zero;
        _tip = _tipV = _near = 0f;
        foreach (var d in _drops) d.Visible = false;
        PosePlayer(0f);
    }

    public void Tick(float dt)
    {
        if (!_staged) return;
        if (G.S.Phase != GamePhase.Ending) { Stage(false); return; }
        _time += dt;
        TickCues(dt);
        TickGufer(dt);
        TickAlone(dt);
        if (_headless || dt <= 0f) return;

        for (int i = 0; i < _guests.Length; i++)
        {
            if (Goes(i)) { PoseGoing(i, dt); continue; }
            Live(i, dt);
            Pose(i, dt);
            _guests[i].M.Animate(dt);
        }
        PosePlayer(dt);
        PoseDrops(dt);

        for (int i = 0; i < _snow.Length; i++)
            _snow[i].Uv1Offset = V(0.020f * Mathf.Sin(_time * (0.35f + 0.2f * i)), -Mathf.PosMod(_time * (0.075f + 0.055f * i), 1f), 0f);
        for (int i = 0; i < _bulbs.Length; i++) _bulbs[i].EmissionEnergyMultiplier = 1.7f + 0.7f * Mathf.Sin(_time * 1.3f + i * Mathf.Tau / 3f);
        _key.LightEnergy = KeyE * (1f + 0.012f * Mathf.Sin(_time * 7.3f) * Mathf.Sin(_time * 1.9f));
    }

    /// Zegary toastu, łyku i mówienia. Chodzą też bez obrazu.
    void TickCues(float dt)
    {
        _sulk = Mathf.Max(0f, _sulk - dt);
        if (_toast >= 0f)
        {
            float was = _toast;
            _toast += dt;
            if (was < ClinkAt && _toast >= ClinkAt) { Clinked = true; if (!_headless) Splash(); }
            if (was < 1.35f && _toast >= 1.35f && !_headless)
            {
                _mug.Level -= 0.14f;
                foreach (var g in _guests) g.Mug.Level -= 0.13f;
            }
            if (_toast >= ToastTime) { _toast = -1f; Cheer(0.9f, 0.7f); }
        }
        if (_sip >= 0f)
        {
            float was = _sip;
            _sip += dt;
            if (was < 0.55f * SipTime && _sip >= 0.55f * SipTime && !_headless) _mug.Level -= 0.14f;
            if (_sip >= SipTime) _sip = -1f;
        }
        if (_talk != Nobody)
        {
            _talkT += dt;
            if (_talkT < _talkFor) return;
            if (_talk == Player) { _sulk = 2.6f; Cheer(1.8f, 1f); }          // gracz rzucił żart, najdłużej trawi go kapuś
            else Cheer(0.8f, 0.45f);
            _talk = Nobody;
            _quiet = 0f;
        }
        else if (_toast < 0f && _gone < 0f && (_quiet += dt) > 4.2f && !_headless)
            Say(_vis.Next(3), Rand(1.1f, 2.2f));                                // cisza przy stole nie trwa długo
    }

    void Cheer(float seconds, float chance)
    {
        if (_headless) return;
        for (int i = 0; i < _guests.Length; i++)
            if (_vis.NextDouble() < chance) _guests[i].LaughT = seconds * Rand(0.75f, 1.15f);
    }

    float Rand(float a, float b) => a + (float)_vis.NextDouble() * (b - a);

    static float Ease(float k)
    {
        k = Mathf.Clamp(k, 0f, 1f);
        return k * k * (3f - 2f * k);
    }

    static Basis Rot(Vector3 axis, float deg) => new(axis, Mathf.DegToRad(deg));

    /// Droga kufla w toaście: do środka stołu, do ust, z powrotem. tip = przechył 0..1.
    static (float mid, float mouth, float back, float tip) ToastPath(float t)
    {
        t += Lag;
        return (Ease(t / 0.58f), Ease((t - 0.88f) / 0.36f), Ease((t - 1.76f) / 0.42f), Ease((t - 1.12f) / 0.24f) * (1f - Ease((t - 1.62f) / 0.26f)));
    }

    static (float mid, float mouth, float back, float tip) SipPath(float t, float time)
    {
        float k = (t + Lag) / time;
        return (0f, Ease(k / 0.34f), Ease((k - 0.74f) / 0.28f), Ease((k - 0.30f) / 0.18f) * (1f - Ease((k - 0.66f) / 0.16f)));
    }

    /// Odskok kufli po stuknięciu.
    float Bounce => _toast is > ClinkAt and < ClinkAt + 0.2f ? Mathf.Sin((_toast - ClinkAt) / 0.2f * Mathf.Pi) : 0f;

    /// Dno kufla względem oczu albo czaszki, gdy bliższy brzeg dotyka ust, a kufel jest przechylony o tilt stopni.
    static Vector3 FootAtMouth(Vector3 mouth, float tilt)
    {
        float s = Mathf.Sin(Mathf.DegToRad(tilt)), c = Mathf.Cos(Mathf.DegToRad(tilt));
        return mouth - V(0f, c, s) * PubProps.MugH - V(0f, -s, c) * PubProps.MugR;
    }

    // ================= goście =================

    static Vector3 Head(Guest g) => g.At * g.M.HeadCenter;

    Vector3 PointOf(int who) => who == Gufer ? GuferHead : who >= 0 ? Head(_guests[who]) : Eye;

    /// Co kto robi: na kogo patrzy, kiedy łyk, kiedy śmiech.
    void Live(int i, float dt)
    {
        var g = _guests[i];
        g.LaughT = Mathf.Max(0f, g.LaughT - dt);
        g.Laugh = MeshKit.Damp(g.Laugh, g.LaughT > 0f ? 1f : 0f, 9f, dt);

        if ((g.EyesIn -= dt) <= 0f)
        {
            bool aside = _vis.NextDouble() < 0.15;
            int other = (i + 1 + _vis.Next(3)) % 4;
            if (_talk == i) { g.Eyes = _vis.NextDouble() < 0.6 ? Player : other; g.EyesIn = Rand(0.7f, 1.6f); }
            else if (_sip >= 0f) { g.Eyes = Player; g.EyesIn = Rand(1.4f, 2.2f); }
            else if (_talk != Nobody) { g.Eyes = aside ? other : _talk; g.EyesIn = aside ? 0.5f : Rand(1.2f, 2.4f); }
            else { g.Eyes = _vis.Next(3) == 0 ? Player : other; g.EyesIn = Rand(1.4f, 3.6f); }
        }

        if (g.SipT >= 0f)
        {
            float was = g.SipT;
            g.SipT += dt;
            if (was < 0.55f * GuestSip && g.SipT >= 0.55f * GuestSip) g.Mug.Level -= 0.07f;
            if (g.SipT >= GuestSip) g.SipT = -1f;
        }
        else if (_toast < 0f && _talk != i && g.LaughT <= 0f && g.SpecsT < 0f && (g.SipIn -= dt) <= 0f)
        {
            g.SipT = 0f;
            g.SipIn = Rand(6f, 12f);
        }

        if (i != Snitch) return;
        if (g.SpecsT >= 0f) { g.SpecsT += dt; if (g.SpecsT > 1.1f) g.SpecsT = -1f; }
        else if (g.SipT < 0f && _toast < 0f && _talk != i && (g.SpecsIn -= dt) <= 0f) { g.SpecsT = 0f; g.SpecsIn = Rand(6f, 11f); }
    }

    void Pose(int i, float dt)
    {
        var g = _guests[i];
        var m = g.M;
        g.Clock += dt;
        float c = g.Clock;
        bool talks = _talk == i, sulks = i == Snitch && _sulk > 0.5f && _mock <= 0f;
        m.Neutral();
        m.Pen = m.Props = false;

        var (mid, mouth, back, tip) = _toast >= 0f ? ToastPath(_toast) : g.SipT >= 0f ? SipPath(g.SipT, GuestSip) : (0f, 0f, 0f, 0f);
        float reach = mid * (1f - mouth), drink = mouth * (1f - back);

        // tułów i wzrok
        float lean = Mathf.Lerp(BaseLean[i] + 1.5f * Mathf.Sin(c * 0.55f + i), 31f, reach);
        lean = Mathf.Lerp(lean, 1f, drink);
        lean -= 9f * g.Laugh * (1f - reach);
        if (talks) lean += 4f;
        m.Put(Ch.Lean, lean);
        m.Put(Ch.Side, 2.5f * Mathf.Sin(c * 0.4f + i * 2f) * (1f - reach));
        var at = _toast is >= 0f and < 0.85f ? V(0f, ClinkY + 0.12f, 0f) : sulks ? g.At * V(0.05f, 0.80f, -0.45f) : PointOf(g.Eyes);
        Gaze(g, at, talks ? 0.35f : 0.22f, 24f * reach, drink);
        m.Put(Ch.LookRoll, 4f * Mathf.Sin(c * 0.7f + i * 1.3f) + 5f * g.Laugh * Mathf.Sin(i * 2.1f + 1f));
        if (!talks && _talk != Nobody && g.Laugh < 0.3f) m.AddPitch = 3.2f * Mathf.Max(0f, Mathf.Sin(c * 5.2f)) * Mathf.Max(0f, Mathf.Sin(c * 0.9f + i));    // potakuje

        // prawa ręka z kuflem
        float tilt = 54f * tip - 9f * reach;
        var foot = Rest(i).Lerp(g.Clink + V(0f, 0.02f, 0.045f) * Bounce, mid);
        foot = foot.Lerp(m.HeadPoint(FootAtMouth(V(0f, -0.070f, -0.124f), Mathf.Max(0f, tilt))), mouth).Lerp(Rest(i), back);
        foot.Y += 0.05f * Mathf.Sin(back * Mathf.Pi);
        if (talks && _toast < 0f && g.SipT < 0f) foot += V(0f, 0.018f + 0.012f * Mathf.Sin(c * 5.1f), 0f) * Ease(_talkT / 0.4f);   // gada i kołysze kuflem
        float face = m.Now(Ch.LookYaw) * drink;
        Hold(g, foot, tilt, face, Mathf.Lerp(18f, 26f, drink));

        LeftHand(i, c, talks, reach, drink);
        Mood(i, c, talks, sulks, drink);

        if (_toast >= 0f) { m.Omega = 15f; m.Zeta = 0.95f; }
        else if (g.SipT >= 0f) { m.Omega = 11f; m.Zeta = 0.95f; }
        else { m.Omega = g.SpecsT >= 0f ? 12f : g.Laugh > 0.2f ? 10f : 7f; m.Zeta = 0.85f; }
    }

    /// Głowa i trochę tułowia w stronę punktu; czego szyja nie dociągnie, dociągają źrenice.
    static void Gaze(Guest g, Vector3 world, float share, float reach, float drink)
    {
        var d = g.Inv * world - g.M.HeadCenter;
        float yaw = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), pitch = -Mathf.RadToDeg(Mathf.Atan2(d.Y, Mathf.Sqrt(d.X * d.X + d.Z * d.Z)));
        yaw = Mathf.Clamp(yaw, -100f, 100f) * (1f - 0.75f * drink);
        float twist = Mathf.Clamp(yaw * share, -30f, 30f) * (1f - drink) + reach, look = Mathf.Clamp(yaw, twist - 70f, twist + 70f);
        g.M.Put(Ch.Twist, twist);
        g.M.Put(Ch.LookYaw, look);
        g.M.Put(Ch.LookPitch, Mathf.Lerp(Mathf.Clamp(pitch, -25f, 40f), -9f, drink));
        g.M.Put(Ch.PupX, Mathf.Clamp((look - yaw) / 20f, -1f, 1f));
    }

    /// Dłoń ustawiona tak, żeby kufel stał dnem w foot, przechylony o tilt ku pijącemu; turn obraca ucho wokół osi kufla.
    static void Hold(Guest g, Vector3 foot, float tilt, float face, float turn)
    {
        var basis = Rot(Vector3.Up, face) * Rot(Vector3.Right, tilt) * Rot(Vector3.Up, turn) * GuestHeld.Basis.Inverse();
        var e = basis.GetEuler();
        g.M.HandR(foot - basis * GuestHeld.Origin, V(Mathf.RadToDeg(e.X), Mathf.RadToDeg(e.Y), Mathf.RadToDeg(e.Z)), 0.78f);
    }

    void LeftHand(int i, float c, bool talks, float reach, float drink)
    {
        var g = _guests[i];
        var m = g.M;
        if (i == Snitch && g.SpecsT >= 0f)
        {
            // palec na mostku okularów
            float push = Mathf.Sin(Mathf.Clamp((g.SpecsT - 0.35f) / 0.4f, 0f, 1f) * Mathf.Pi);
            m.HandL(m.HeadPoint(V(-0.040f, -0.088f + 0.012f * push, -0.110f)), V(66f, -16f, 0f), 1f);
            m.Put(Ch.LIndex, 1f);
            return;
        }
        if (i == Snitch && _mock > 0f)
        {
            // wytyka palcem przez stół i nie może przestać
            m.HandL(V(-0.10f, 1.06f + 0.03f * Mathf.Sin(c * 15f), -0.50f), V(4f + 6f * Mathf.Sin(c * 15f), 12f, 0f), 1f);
            m.Put(Ch.LIndex, 1f);
            return;
        }
        if (talks)
        {
            float on = Ease(_talkT / 0.35f) * Ease((_talkFor - _talkT) / 0.3f + 0.2f);
            var rest = V(-0.17f, 0.790f, -0.36f);
            if (i == Snitch)
            {
                // wykład z podniesionym palcem
                m.HandL(rest.Lerp(V(-0.21f, 0.97f + 0.025f * Mathf.Sin(c * 7f), -0.34f), on), V(68f + 9f * Mathf.Sin(c * 7f), -8f, 0f), 1f);
                m.Put(Ch.LIndex, 1f);
                return;
            }
            var open = V(-0.25f + 0.05f * Mathf.Sin(c * 3.1f), 0.93f + 0.045f * Mathf.Sin(c * 4.3f + 1f), -0.35f + 0.04f * Mathf.Cos(c * 2.6f));
            m.HandL(rest.Lerp(open, on), V(26f + 14f * Mathf.Sin(c * 4.3f), -14f + 12f * Mathf.Sin(c * 3.1f), 80f + 28f * Mathf.Sin(c * 2.2f)), 0.22f);
            return;
        }
        if (g.Laugh > 0.4f && i == 1)
        {
            m.HandL(V(-0.17f, 0.800f + 0.045f * Mathf.Abs(Mathf.Sin(c * 9f)), -0.36f), V(4f, -20f, 0f), 0.05f);       // klepie w stół
            return;
        }
        if (i == 0 && reach < 0.05f && drink < 0.05f && g.Laugh < 0.2f)
        {
            // policzek na dłoni
            m.Put(Ch.Lean, 22f);
            m.Put(Ch.LookRoll, 8f);
            m.HandL(m.HeadPoint(V(-0.088f, -0.150f, -0.045f)), V(82f, m.Now(Ch.LookYaw) - 78f, 0f), 0.35f);
            return;
        }
        if (i == Snitch) m.HandL(V(0.005f, 0.800f, -0.335f), V(-2f, -38f, 62f), 0.35f);                                 // pilnuje kufla obiema rękami
        else m.HandL(V(-0.13f, 0.787f, -0.38f), V(-4f, -44f, 0f), i == 1 ? 0.45f : 0.12f);
    }

    void Mood(int i, float c, bool talks, bool sulks, float drink)
    {
        var g = _guests[i];
        var m = g.M;
        float ha = g.Laugh;
        if (drink > 0.3f) m.Face(0.1f, 0.28f, 0.2f, 0f, 0.45f);
        else if (sulks) m.Face(-0.45f, 0f, 0.25f, 0.55f, 0.75f);                    // kujon wie, o kim mowa
        else if (talks)
        {
            float syl = 0.5f + 0.5f * Mathf.Sin(c * 14.5f), word = 0.5f + 0.5f * Mathf.Sin(c * 4.7f + 0.8f * Mathf.Sin(c * 2.3f));
            m.Face(i == Snitch ? 0.15f : 0.55f, 0.08f + 0.55f * syl * (0.35f + 0.65f * word), 0.35f + 0.35f * word, i == Snitch ? 0.25f : -0.1f, 0.95f);
        }
        else if (_toast is >= 0f and < 0.9f) m.Face(0.95f, 0.45f, 0.6f, -0.1f, 1f);
        else m.Face(i == Snitch ? 0.25f : 0.6f, 0f, 0.15f, 0f, 0.88f);
        if (ha <= 0.05f || drink > 0.3f || sulks) return;
        // śmiech: cały się trzęsie
        m.Face(1f, ha * (0.35f + 0.40f * Mathf.Abs(Mathf.Sin(c * 8.5f))), 0.55f, -0.25f, Mathf.Lerp(0.9f, i == Snitch ? 0.7f : 0.30f, ha));
        m.AddLean = 1.7f * ha * Mathf.Sin(c * 17f);
        m.AddPitch = -5f * ha + 1.5f * ha * Mathf.Sin(c * 17f + 1f);
    }

    // ================= gracz =================

    /// Oczy gracza w układzie sali: kamera, o ile stoi przy jego krześle. Przy zbliżeniach z innego miejsca dłoń znika.
    (Transform3D eyes, bool here) MyEyes()
    {
        var cam = GetViewport().GetCamera3D();
        bool here = true;
        if (cam != null)
        {
            var g = cam.GlobalTransform;
            var at = g.Origin - Layout.PubOrigin;
            here = at.DistanceTo(Eye) < 0.45f;
            if (here) return (new Transform3D(g.Basis.Orthonormalized(), at), true);
        }
        return (new Transform3D(Godot.Basis.LookingAt(Aim - Eye, Vector3.Up), Eye), here);
    }

    void PosePlayer(float dt)
    {
        var (eyes, here) = MyEyes();
        here &= _vapeAct < VapeAct.Hold;
        if (_me.Visible != here) _me.Visible = here;

        var (mid, mouth, back, tip) = _toast >= 0f ? ToastPath(_toast) : _sip >= 0f ? SipPath(_sip, SipTime) : (0f, 0f, 0f, 0f);
        float reach = mid * (1f - mouth), drink = mouth * (1f - back), tilt = 50f * tip + 10f * drink - 7f * reach;

        var rest = MyRest + V(0f, 0.0015f * Mathf.Sin(_time * 1.4f), 0f) * (1f - drink);
        var foot = rest.Lerp(Ring(180f, ClinkR, ClinkY) + V(0.006f, 0.012f, 0.040f) * Bounce, mid);
        foot = foot.Lerp(eyes * FootAtMouth(V(0.004f, -0.098f, -0.082f), Mathf.Max(0f, tilt)), mouth).Lerp(rest, back);
        foot.Y += 0.04f * Mathf.Sin(back * Mathf.Pi);

        const float w = 15f, z = 0.95f;
        float f = 1f + 2f * dt * z * w, hoo = dt * w * w, inv = 1f / (f + dt * hoo);
        var x = (_mugAt * f + _mugV * dt + foot * (dt * hoo)) * inv;
        _mugV = (_mugV + (foot - _mugAt) * hoo) * inv;
        _mugAt = x;
        float q = (_tip * f + _tipV * dt + tilt * (dt * hoo)) * inv;
        _tipV = (_tipV + (tilt - _tip) * hoo) * inv;
        _tip = q;
        _near = MeshKit.Damp(_near, drink, 14f, dt);

        var basis = Godot.Basis.Identity.Slerp(eyes.Basis, Mathf.Clamp(_near, 0f, 1f)) * Rot(Vector3.Right, _tip) * Rot(Vector3.Up, Mathf.Lerp(30f, 24f, _near));
        var mug = new Transform3D(basis.Orthonormalized(), _mugAt);
        _mug.Root.Transform = mug;
        _hand.Root.Transform = mug * MyHeldInv;
        Stretch(_arm, _hand.Elbow, eyes.Origin + eyes.Basis * V(0.22f, -0.33f, 0.14f));
    }

    static void Stretch(MeshInstance3D cyl, Vector3 a, Vector3 b)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 0.01f) return;
        var y = d / len;
        var x = y.Cross(Mathf.Abs(y.Z) > 0.95f ? Vector3.Right : Vector3.Back).Normalized();
        cyl.Transform = new Transform3D(new Basis(x, y * len, x.Cross(y)), (a + b) * 0.5f);
    }

    // ================= piana =================

    void Splash()
    {
        _splash = 0f;
        for (int i = 0; i < _drops.Length; i++)
        {
            float a = i * Mathf.Tau / _drops.Length + Rand(-0.3f, 0.3f), v = Rand(0.18f, 0.55f);
            _dropAt[i] = V(Mathf.Sin(a) * 0.05f, ClinkY + PubProps.MugH + 0.02f, Mathf.Cos(a) * 0.05f);
            _dropV[i] = V(Mathf.Sin(a) * v, Rand(0.9f, 1.7f), Mathf.Cos(a) * v);
            _drops[i].Position = _dropAt[i];
            _drops[i].Visible = true;
        }
    }

    void PoseDrops(float dt)
    {
        if (_splash < 0f) return;
        _splash += dt;
        const float top = PubProps.TableY + 0.004f;
        for (int i = 0; i < _drops.Length; i++)
        {
            if (_dropAt[i].Y <= top) continue;                          // leży na blacie
            _dropV[i] += V(0f, -9.8f * dt, 0f);
            var p = _dropAt[i] + _dropV[i] * dt;
            if (p.Y < top) p.Y = top;
            _dropAt[i] = p;
            _drops[i].Position = p;
        }
        if (_splash < 1.6f) return;
        _splash = -1f;
        foreach (var d in _drops) d.Visible = false;
    }
}
