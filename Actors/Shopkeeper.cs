using System;
using Godot;

namespace OstatniaLawka;

/// Pani Krysia ze sklepiku. Front to lokalne -Z, stopy na y = 0, zbudowana od bioder w górę, bo resztę zasłania lada.
/// Punkty w publicznym API są w układzie rodzica (ShopRoom).
public partial class Shopkeeper : Node3D
{
    enum Act { Read, Sigh, Peek, Tidy, Rest, Greet, Consider, Sell, Refuse }
    enum Lip { Flat, Smile, Sad, Pout, Open }

    /// Kanały pozy: kąty w stopniach, Shrug i BrowUp w metrach, Asym, Blush, Paper, Bag i Fold jako ułamki.
    enum Ch { Lean, Side, Twist, Shrug, HeadPitch, HeadYaw, HeadRoll, LidU, LidL, BrowUp, BrowTilt, Asym, Blush, Paper, Bag, Fold, N }

    /// Dłoń: gdzie jest, dokąd celują palce i kciuk oraz chwyt (wskazujący, środkowy, reszta, kciuk).
    struct Pose
    {
        public Vector3 P, F, T;
        public float I, M, R, Th;
        public Pose(Vector3 p, Vector3 f, Vector3 t, float i, float m, float r, float th) { P = p; F = f; T = t; I = i; M = m; R = r; Th = th; }
    }

    const float HipY = 0.86f, NeckY = 0.64f, HeadK = 1.15f, UpperLen = 0.30f, HandK = 1.12f;
    public const float PackTime = 0.55f;          // tyle leci towar do torebki
    public const float SellTime = 2.25f, RefuseTime = 2.1f;
    const float GreetTime = 2.8f;

    static readonly Color Skin = new("efc3a0"), HairC = new("cbbcd6"), Sweater = new("2f7a80"), ApronC = new("f6ead0");
    static readonly Color Lipstick = new("c2385a"), Shade = new("7fb0cc"), Frame = new("5b2345"), Gold = new("d8ad46");

    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static float Rad(float d) => Mathf.DegToRad(d);

    /// Oczy klienta (kamera), ustawia ShopRoom.
    public Vector3 Customer = new(0f, 1.6f, 3f);
    /// Około -1..1: właśnie poprawia towar przed sobą i lekko nim kręci. 0 = nie rusza.
    public float Tidy { get; private set; }
    /// Wylot torebki, do której wpada towar.
    public Vector3 BagMouth => Transform * BagTop;
    static readonly Vector3 BagTop = new(-0.02f, 1.47f, -0.42f);

    Act _act = Act.Read;
    float _t, _time, _next = 6f, _speak, _blinkIn = 2f, _blink;
    bool _considering;
    Vector3 _item;
    readonly Random _rng = new(23);

    readonly float[] _x = new float[(int)Ch.N], _v = new float[(int)Ch.N], _g = new float[(int)Ch.N];
    readonly Pose[] _goal = new Pose[2], _now = new Pose[2];
    readonly Vector3[] _vel = new Vector3[2];
    Vector3 _gaze, _gazeGoal;
    Lip _lip = Lip.Flat;

    Node3D _torso = null!, _head = null!, _skull = null!, _paper = null!, _bag = null!, _bagTop = null!;
    readonly HandModel[] _hand = new HandModel[2];
    readonly Node3D[] _upper = new Node3D[2], _pupil = new Node3D[2], _lidU = new Node3D[2], _lidL = new Node3D[2], _brow = new Node3D[2], _cheek = new Node3D[2];
    readonly Node3D[] _lips = new Node3D[5];

    static float Side(int k) => k == 0 ? -1f : 1f;   // 0 = lewa ręka, 1 = prawa

    // ================= reakcje =================

    public void Greet() => Start(Act.Greet);

    public void Refuse() { _considering = false; Start(Act.Refuse); }

    public void Sell() { _considering = false; Start(Act.Sell); }

    /// Klient patrzy na towar w punkcie p. now = false: zajmie się tym dopiero po bieżącej czynności.
    public void Consider(Vector3 p, bool now = true)
    {
        _item = Transform.AffineInverse() * p;
        _considering = true;
        if (now && _act is not (Act.Sell or Act.Refuse)) Start(Act.Consider);
    }

    /// Klient przestał wybierać.
    public void Relax()
    {
        _considering = false;
        if (_act == Act.Consider) Start(Act.Rest);
    }

    /// Rusza ustami przez tyle sekund.
    public void Talk(float seconds) => _speak = seconds;

    void Start(Act a)
    {
        _act = a;
        _t = 0f;
        if (a == Act.Sell) { _x[(int)Ch.Fold] = _v[(int)Ch.Fold] = 0f; _x[(int)Ch.Bag] = Mathf.Min(_x[(int)Ch.Bag], 0.3f); }
    }

    /// Od razu przyjmuje pozę początkową: czyta gazetę.
    public void ResetPose()
    {
        _considering = false;
        _speak = _blink = 0f;
        Start(Act.Read);
        _next = 5f;
        Goals();
        Array.Copy(_g, _x, _g.Length);
        Array.Clear(_v, 0, _v.Length);
        for (int k = 0; k < 2; k++)
        {
            _now[k] = _goal[k];
            _vel[k] = Vector3.Zero;
            _hand[k].Snap(_now[k].I, _now[k].M, _now[k].R, _now[k].Th, 0.2f);
        }
        _gaze = _gazeGoal;
        Apply();
    }

    public void Animate(float dt)
    {
        if (dt <= 0f) return;
        _time += dt;
        _t += dt;
        _speak = Mathf.Max(0f, _speak - dt);
        Think();
        Goals();
        for (int i = 0; i < _x.Length; i++)
        {
            bool face = i >= (int)Ch.LidU && i <= (int)Ch.Asym;
            Spring(ref _x[i], ref _v[i], _g[i], face ? 24f : 11f, face ? 0.75f : 0.66f, dt);
        }
        for (int k = 0; k < 2; k++)
        {
            ref Pose n = ref _now[k];
            Pose g = _goal[k];
            Spring(ref n.P.X, ref _vel[k].X, g.P.X, 12f, 0.72f, dt);
            Spring(ref n.P.Y, ref _vel[k].Y, g.P.Y, 12f, 0.72f, dt);
            Spring(ref n.P.Z, ref _vel[k].Z, g.P.Z, 12f, 0.72f, dt);
            n.F = MeshKit.Damp(n.F, g.F, 12f, dt);
            n.T = MeshKit.Damp(n.T, g.T, 12f, dt);
            _hand[k].Grip(g.I, g.M, g.R, g.Th, 0.25f, 12f, dt);
        }
        _gaze = MeshKit.Damp(_gaze, _gazeGoal, 9f, dt);
        _blinkIn -= dt;
        if (_blinkIn <= 0f) { _blinkIn = 1.6f + 3.2f * (float)_rng.NextDouble(); _blink = 0.16f; }
        _blink = Mathf.Max(0f, _blink - dt);
        Apply();
    }

    /// Niejawna sprężyna, stabilna dla każdego dt.
    static void Spring(ref float x, ref float v, float goal, float w, float z, float dt)
    {
        float f = 1f + 2f * dt * z * w, hoo = dt * w * w, inv = 1f / (f + dt * hoo);
        float x1 = (f * x + dt * v + dt * hoo * goal) * inv;
        v = (v + hoo * (goal - x)) * inv;
        x = x1;
    }

    /// Kończy reakcje i losuje drobne zajęcia między czytaniem.
    void Think()
    {
        float len = _act switch
        {
            Act.Sigh => 2.6f,
            Act.Peek => 2.7f,
            Act.Tidy => 3.1f,
            Act.Rest => 1.4f,
            Act.Greet => GreetTime,
            Act.Sell => SellTime,
            Act.Refuse => RefuseTime,
            Act.Consider => 7.5f,                         // klient długo się namyśla, to ona wraca do gazety
            _ => _next,
        };
        if (_t < len) return;
        if (_act == Act.Consider) _considering = false;
        if (_considering) Start(Act.Consider);
        else if (_act == Act.Read)
        {
            double r = _rng.NextDouble();
            Start(r < 0.36 ? Act.Sigh : r < 0.66 ? Act.Peek : Act.Tidy);
        }
        else
        {
            Start(Act.Read);
            _next = 3.5f + 4f * (float)_rng.NextDouble();
        }
    }

    // ================= pozy =================

    void Goal(Ch c, float v) => _g[(int)c] = v;
    float X(Ch c) => _x[(int)c];
    static float Ramp(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp((x - a) / (b - a), 0f, 1f));

    void Goals()
    {
        Array.Clear(_g, 0, _g.Length);
        Goal(Ch.LidU, 34f); Goal(Ch.LidL, -44f);
        Goal(Ch.Side, 1.2f * Mathf.Sin(_time * 0.7f));
        _gazeGoal = Transform.AffineInverse() * Customer;
        _lip = Lip.Flat;
        Tidy = 0f;
        Clasp();

        switch (_act)
        {
            case Act.Read:
            case Act.Peek:
            case Act.Sigh:
                Reading();
                break;

            case Act.Tidy:
            {
                float reach = Ramp(0.1f, 0.6f, _t) * (1f - Ramp(2.4f, 2.9f, _t));
                Goal(Ch.Lean, 4f + 9f * reach);
                Goal(Ch.HeadPitch, -4f); Goal(Ch.HeadRoll, 7f * reach);
                Goal(Ch.LidU, 24f);
                _gazeGoal = V(0f, 1.18f, -0.60f);
                if (reach > 0.02f)
                {
                    Tidy = reach * Mathf.Sin((_t - 0.8f) * 5.2f) * Ramp(0.8f, 1.1f, _t);
                    _goal[1] = new Pose(V(0.09f + 0.02f * Tidy, 1.245f, -0.46f), V(-0.78f, -0.20f, -0.62f), V(-0.2f, 0.9f, -0.4f), 0.30f, 0.38f, 0.45f, 0.3f);
                }
                break;
            }

            case Act.Greet:
            {
                float up = Ramp(0f, 0.35f, _t);
                Goal(Ch.Lean, 7f * up); Goal(Ch.HeadRoll, 8f * up); Goal(Ch.HeadPitch, -5f);
                Goal(Ch.BrowUp, 0.016f * up); Goal(Ch.LidU, 46f); Goal(Ch.Blush, 0.7f * up);
                Goal(Ch.Paper, 1f - Ramp(0.15f, 0.45f, _t));
                _lip = _t > 0.3f ? Lip.Smile : Lip.Flat;
                float open = Ramp(0.5f, 0.8f, _t) * (1f - Ramp(2.1f, 2.5f, _t));
                if (open > 0.5f) _goal[1] = new Pose(V(0.31f, 1.20f, -0.41f), V(0.30f, 0.16f, -0.94f), V(1f, 0.15f, 0.25f), 0.10f, 0.14f, 0.2f, 0.05f);
                break;
            }

            case Act.Consider:
            {
                bool atItem = _t < 1.7f || (_t - 1.7f) % 4.2f > 1.5f;     // co jakiś czas zerka na klienta
                if (atItem) _gazeGoal = _item;
                float s = _item.X >= 0f ? 1f : -1f;
                Goal(Ch.Lean, 8f);
                Goal(Ch.Twist, Mathf.Clamp(-_item.X * 13f, -11f, 11f));
                Goal(Ch.HeadPitch, atItem ? -9f : -7f);                   // spojrzenie znad okularów
                Goal(Ch.HeadRoll, atItem ? -s * 5f : s * 6f);
                Goal(Ch.LidU, atItem ? 27f : 40f);
                Goal(Ch.BrowUp, atItem ? 0.004f : 0.017f); Goal(Ch.Asym, atItem ? 0.8f : 0.2f);
                Goal(Ch.Blush, 0.3f);
                _lip = atItem ? Lip.Flat : Lip.Smile;
                if (_t < 1.9f)                                            // pokazuje bliższą ręką
                    _goal[s > 0f ? 1 : 0] = new Pose(V(s * 0.31f, 1.20f, -0.45f), V(Mathf.Clamp(_item.X, -0.28f, 0.28f), 0.15f, -0.88f), V(-s * 0.35f, 1f, 0f), 0.05f, 0.55f, 0.7f, 0.35f);
                break;
            }

            case Act.Sell:
                Selling();
                break;

            case Act.Refuse:
            {
                float on = Ramp(0f, 0.25f, _t) * (1f - Ramp(1.7f, 2.05f, _t)), wag = Mathf.Sin((_t - 0.25f) * 13.5f) * Ramp(0.2f, 0.4f, _t) * on;
                Goal(Ch.Lean, 3f - 4f * on);
                Goal(Ch.HeadYaw, -8f * wag); Goal(Ch.HeadPitch, -8f * on); Goal(Ch.HeadRoll, 3f * on);
                Goal(Ch.LidU, Mathf.Lerp(34f, 18f, on)); Goal(Ch.BrowTilt, 17f * on); Goal(Ch.Asym, 0.35f * on);
                _lip = on > 0.4f ? Lip.Sad : Lip.Flat;
                if (on > 0.3f)
                    _goal[1] = new Pose(V(0.275f + 0.045f * wag, 1.48f, -0.27f), V(-0.10f + 0.42f * wag, 0.88f, -0.46f), V(-1f, -0.1f, 0f), 0f, 0.95f, 0.97f, 0.75f);
                break;
            }
        }
    }

    /// Dłonie splecione na fartuchu.
    void Clasp()
    {
        _goal[1] = new Pose(V(0.050f, 1.215f, -0.265f), V(-0.88f, 0.16f, -0.40f), V(0f, 0.9f, -0.35f), 0.42f, 0.45f, 0.48f, 0.3f);
        _goal[0] = new Pose(V(-0.045f, 1.195f, -0.275f), V(0.88f, 0.14f, -0.40f), V(0f, 0.9f, -0.35f), 0.42f, 0.45f, 0.48f, 0.3f);
    }

    void Reading()
    {
        Goal(Ch.Paper, 1f);
        Goal(Ch.Lean, 2f);
        Goal(Ch.HeadPitch, -3f);
        Goal(Ch.LidU, 21f);
        float drop = 0f, scan = (_time * 0.55f) % 1f;                                        // oczy jadą po wierszu i wracają
        _gazeGoal = V(Mathf.Lerp(0.13f, -0.13f, Mathf.Min(1f, scan * 1.15f)), 1.40f - 0.05f * ((_time * 0.11f) % 1f), -0.45f);

        if (_act == Act.Sigh)
        {
            float up = Ramp(0f, 0.9f, _t) * (1f - Ramp(1.0f, 1.35f, _t)), down = Ramp(1.05f, 1.4f, _t) * (1f - Ramp(2.1f, 2.6f, _t)), any = Mathf.Max(up, down);
            Goal(Ch.Shrug, 0.034f * up - 0.014f * down);
            Goal(Ch.HeadPitch, 8f * up - 9f * down);
            Goal(Ch.HeadRoll, -8f * down);
            Goal(Ch.Lean, 2f - 3f * up + 4f * down);
            Goal(Ch.LidU, Mathf.Lerp(21f, 4f, any));
            Goal(Ch.BrowUp, 0.014f * any); Goal(Ch.BrowTilt, -13f * any);
            _lip = down > 0.25f ? Lip.Pout : Lip.Flat;
            drop = 0.03f * down - 0.015f * up;
        }
        else if (_act == Act.Peek)
        {
            float on = Ramp(0.1f, 0.4f, _t) * (1f - Ramp(2.1f, 2.5f, _t));
            if (on > 0.4f) _gazeGoal = Transform.AffineInverse() * Customer;
            Goal(Ch.HeadPitch, -3f - 9f * on);
            Goal(Ch.BrowUp, 0.018f * on); Goal(Ch.Asym, 0.5f * on);
            Goal(Ch.LidU, Mathf.Lerp(21f, 48f, on));
            drop = 0.085f * on;
        }
        else if (_t % 3.6f > 3.25f) drop = -0.012f;                                          // strzepnięcie gazety

        for (int k = 0; k < 2; k++)
        {
            float s = Side(k);
            _goal[k] = new Pose(V(s * 0.262f, 1.40f - drop, -0.40f), V(-s * 0.36f, 0.46f, -0.81f), V(-s * 0.6f, 0.8f, 0.1f), 0.5f, 0.55f, 0.6f, 0.35f);
        }
    }

    /// Torebka w lewej ręce, towar wpada, prawa zawija brzeg i torebka leci do klienta.
    void Selling()
    {
        float grab = Ramp(PackTime + 0.05f, PackTime + 0.35f, _t), wind = Ramp(1.15f, 1.32f, _t), toss = Ramp(1.36f, 1.55f, _t), end = Ramp(1.85f, 2.2f, _t);
        Goal(Ch.Bag, 1f);
        Goal(Ch.Fold, Ramp(PackTime + 0.2f, PackTime + 0.55f, _t));
        Goal(Ch.Lean, 4f - 5f * wind + 14f * toss - 8f * end);
        Goal(Ch.HeadRoll, -6f + 12f * toss); Goal(Ch.HeadPitch, -4f);
        Goal(Ch.BrowUp, 0.012f); Goal(Ch.Blush, Ramp(0.2f, 0.7f, _t));
        Goal(Ch.LidU, Mathf.Lerp(28f, 44f, grab)); Goal(Ch.LidL, Mathf.Lerp(-44f, -30f, grab));
        if (_t < 1.0f) _gazeGoal = V(0f, 1.36f, -0.5f);
        _lip = _t > 0.35f ? Lip.Smile : Lip.Flat;

        if (end > 0.4f) return;                                                             // dłonie wracają na fartuch
        float dy = -0.05f * wind + 0.10f * toss, dz = 0.05f * wind - 0.17f * toss;
        _goal[0] = new Pose(V(-0.125f, 1.31f + dy, -0.40f + dz), V(0.30f, 0.40f, -0.80f), V(0.55f, 0.85f, 0f), 0.35f, 0.4f, 0.45f, 0.25f);
        _goal[1] = grab < 0.5f
            ? new Pose(V(0.245f, 1.44f, -0.36f), V(-0.35f, 0.50f, -0.85f), V(-0.4f, 0.9f, 0f), 0.15f, 0.2f, 0.25f, 0.1f)
            : new Pose(V(0.115f, 1.445f + dy, -0.40f + dz), V(-0.80f, 0.25f, -0.50f), V(-0.2f, 0.85f, -0.3f), 0.55f, 0.6f, 0.65f, 0.6f);
    }

    // ================= nakładanie pozy =================

    void Apply()
    {
        float lean = X(Ch.Lean);
        _torso.Position = V(0f, HipY + 0.0025f * Mathf.Sin(_time * 1.6f), 0f);
        _torso.Rotation = V(Rad(-lean), Rad(X(Ch.Twist)), Rad(X(Ch.Side)));
        var body = _torso.Transform;

        // szyja robi tylko część kierunku, resztę oczy, więc przy opuszczonej głowie patrzy znad okularów
        var neck = V(0f, NeckY + 0.3f * X(Ch.Shrug), -0.004f);
        var d = _gaze - body * (neck + V(0f, 0.21f * HeadK, -0.05f));
        float flat = Mathf.Max(0.05f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z));
        float yaw = Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), -62f, 62f) * 0.6f + X(Ch.HeadYaw);
        float pitch = Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(d.Y, flat)), -50f, 25f) * 0.5f + X(Ch.HeadPitch);
        _head.Position = neck;
        _head.Rotation = V(Rad(pitch + lean), Rad(yaw - X(Ch.Twist)), Rad(X(Ch.HeadRoll) - X(Ch.Side)));
        _head.Scale = Vector3.One * HeadK;
        ApplyFace((body * _head.Transform * _skull.Transform).AffineInverse() * _gaze);

        for (int k = 0; k < 2; k++)
        {
            Pose n = _now[k];
            var m = HandModel.Frame(n.P, n.F, n.T, Side(k));
            m.Basis = m.Basis * Godot.Basis.FromScale(Vector3.One * HandK);
            _hand[k].Root.Transform = m;
            var from = body * V(Side(k) * 0.190f, 0.535f + X(Ch.Shrug), 0.005f);
            var arm = _hand[k].Elbow - from;
            float len = Mathf.Max(0.05f, arm.Length());
            _upper[k].Transform = new Transform3D(Along(arm / len) * Godot.Basis.FromScale(V(1f, len / UpperLen, 1f)), from);
        }
        ApplyPaper();
        ApplyBag();
    }

    static Basis Along(Vector3 y)
    {
        var x = (Mathf.Abs(y.Z) < 0.95f ? y.Cross(Vector3.Back) : y.Cross(Vector3.Right)).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    void ApplyPaper()
    {
        float k = Mathf.Clamp(X(Ch.Paper), 0f, 1.1f);
        bool on = k > 0.03f;
        if (_paper.Visible != on) _paper.Visible = on;
        if (!on) return;
        // trzymana: środek między dłońmi; odkładana: zjeżdża za ladę
        var mid = V(0f, 1.40f, -0.40f);
        if (_act is Act.Read or Act.Peek or Act.Sigh) mid = mid.Lerp((_now[0].P + _now[1].P) * 0.5f, _act == Act.Read ? Mathf.Clamp(_t * 2f, 0f, 1f) : 1f);
        _paper.Position = V(mid.X, mid.Y + 0.02f - 0.62f * (1f - k), -0.425f + 0.06f * (1f - k));
        _paper.RotationDegrees = V(-9f - 40f * (1f - k) + 1.2f * Mathf.Sin(_time * 2.3f), 0f, 1.5f * Mathf.Sin(_time * 0.9f));
    }

    void ApplyBag()
    {
        bool on = _act == Act.Sell && _t < 1.95f;
        if (_bag.Visible != on) _bag.Visible = on;
        if (!on) return;
        float fold = Mathf.Clamp(X(Ch.Fold), 0f, 1f), rise = Mathf.Clamp(X(Ch.Bag), 0f, 1.15f);
        float plop = _t > PackTime ? Mathf.Exp(-9f * (_t - PackTime)) * Mathf.Sin(30f * (_t - PackTime)) : 0f;   // coś wpadło
        var held = V(BagTop.X, _now[0].P.Y - 0.045f - 0.5f * (1f - rise) - 0.02f * plop, _now[0].P.Z - 0.02f);
        // podanie: łukiem w stronę klienta i pod dolną krawędź kadru
        float fly = Mathf.Clamp((_t - 1.45f) / 0.5f, 0f, 1f);
        var p = held.Lerp(Transform.AffineInverse() * Customer + V(0.05f, -0.95f, 0.75f), fly);
        p.Y += 1.36f * fly * (1f - fly);
        _bag.Position = p;
        _bag.RotationDegrees = V(-14f * fly, 0f, 4f * plop + 26f * fly);
        _bag.Scale = V(1f + 0.10f * plop, 1f - 0.12f * plop, 1f + 0.10f * plop);
        _bagTop.Scale = V(1f, Mathf.Lerp(1f, 0.30f, fold), Mathf.Lerp(1f, 0.55f, fold));
    }

    void ApplyFace(Vector3 look)
    {
        float b = _blink > 0f ? Mathf.Sin(_blink / 0.16f * Mathf.Pi) : 0f, asym = X(Ch.Asym);
        float hi = Mathf.Lerp(X(Ch.LidU), -22f, b), lo = Mathf.Lerp(X(Ch.LidL), -20f, b);
        float puff = 1f + 0.22f * Mathf.Clamp(X(Ch.Blush), 0f, 1.2f);
        for (int k = 0; k < 2; k++)
        {
            float s = Side(k), more = k == 1 ? asym : -0.4f * asym;
            var d = look - V(s * EyeX, EyeY, EyeZ);
            float flat = Mathf.Max(0.02f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z));
            _pupil[k].Rotation = V(Mathf.Clamp(Mathf.Atan2(d.Y, flat), -0.55f, 0.55f), Mathf.Clamp(Mathf.Atan2(-d.X, -d.Z), -0.62f, 0.62f), 0f);
            _lidU[k].Rotation = V(Rad(Mathf.Clamp(hi + 12f * more, -24f, 70f)), 0f, 0f);
            _lidL[k].Rotation = V(Rad(lo), 0f, 0f);
            _brow[k].Position = V(s * EyeX, BrowY + X(Ch.BrowUp) + 0.016f * more, _browZ);
            _brow[k].Rotation = V(0f, Rad(-s * 16f), Rad(s * X(Ch.BrowTilt)));
            _cheek[k].Scale = V(puff, puff, puff);
        }

        var lip = _lip;
        if (_speak > 0f)
            lip = (((int)(_speak * 8.5f) * 7 + 3) % 5) switch { 0 => Lip.Open, 1 => Lip.Pout, 2 => Lip.Open, 3 => _lip, _ => Lip.Smile };
        for (int i = 0; i < _lips.Length; i++)
        {
            bool on = i == (int)lip;
            if (_lips[i].Visible != on) _lips[i].Visible = on;
        }
    }

    // ================= budowa =================

    static readonly Vector3 SkullR = new(0.160f, 0.186f, 0.162f);
    const float EyeX = 0.062f, EyeY = 0.022f, EyeR = 0.047f, BrowY = 0.093f, SkullUp = 0.184f;
    static readonly float EyeZ = FaceZ(EyeX, EyeY) + 0.020f;      // po SkullR, bo z niego liczy
    float _browZ;

    public void Build()
    {
        _torso = MeshKit.Pivot(this, V(0f, HipY, 0f), "Tulow");
        BuildTorso();
        _head = MeshKit.Pivot(_torso, V(0f, NeckY, 0f), "Glowa");
        _skull = MeshKit.Pivot(_head, V(0f, SkullUp, 0f), "Czaszka");
        BuildFace();
        BuildHair();
        BuildGlasses();
        for (int k = 0; k < 2; k++)
        {
            _hand[k] = new HandModel(this, Side(k), Skin, Sweater, Sweater.Lightened(0.14f), k == 0 ? "DlonL" : "DlonP");
            _upper[k] = MeshKit.Pivot(this, Vector3.Zero, k == 0 ? "RamieL" : "RamieP");
            MeshKit.Capsule(_upper[k], 0.060f, UpperLen + 0.11f, Sweater, V(0f, UpperLen * 0.5f, 0f));
        }
        // złoty zegarek na lewej ręce
        MeshKit.Cyl(_hand[0].Root, 0.036f, 0.036f, 0.010f, Gold, V(0f, -0.001f, 0.074f), V(90f, 0f, 0f), 18);
        MeshKit.Cyl(_hand[0].Root, 0.014f, 0.014f, 0.008f, Palette.Paper, V(0f, 0.036f, 0.074f), null, 16);
        BuildPaper();
        BuildBag();
        ResetPose();
    }

    static readonly float[] Ty = { -0.02f, 0.08f, 0.18f, 0.28f, 0.37f, 0.45f, 0.53f, 0.585f, 0.625f, 0.66f };
    static readonly float[] Tw = { 0.205f, 0.216f, 0.208f, 0.204f, 0.210f, 0.210f, 0.196f, 0.150f, 0.090f, 0.064f };
    static readonly float[] Td = { 0.158f, 0.166f, 0.158f, 0.152f, 0.158f, 0.150f, 0.128f, 0.104f, 0.076f, 0.060f };

    /// Punkt na tułowiu: a = 0 przód (-Z), dodatni w stronę +X.
    static Vector3 TorsoAt(float a, float y, float grow = 0f)
    {
        int i = 0;
        while (i < Ty.Length - 2 && y > Ty[i + 1]) i++;
        float t = Mathf.Clamp((y - Ty[i]) / (Ty[i + 1] - Ty[i]), 0f, 1f);
        int p = Math.Max(i - 1, 0), q = Math.Min(i + 2, Ty.Length - 1);
        float w = Mathf.CubicInterpolate(Tw[i], Tw[i + 1], Tw[p], Tw[q], t) + grow, d = Mathf.CubicInterpolate(Td[i], Td[i + 1], Td[p], Td[q], t) + grow;
        float bust = (y - 0.33f) / 0.10f, c = Mathf.Cos(a);
        if (c > 0f) d *= 1f + 0.30f * Mathf.Exp(-bust * bust) * c;
        return V(Mathf.Sin(a) * w, y, -c * d);
    }

    /// Połówka kąta, na jaką fartuch zachodzi na boki.
    static float ApronWide(float y) => Mathf.Lerp(1.28f, 0.66f, Mathf.SmoothStep(0.20f, 0.40f, y));

    void BuildTorso()
    {
        // prążki ściągacza na swetrze
        var knit = ShopItems.TexMat(ShopItems.Tex(16, 16, (x, y) => x % 8 < 2 ? Sweater.Darkened(0.16f) : (x + y) % 8 == 5 ? Sweater.Lightened(0.05f) : Sweater), V(26f, 9f, 1f), 0.95f);
        MeshKit.Add(_torso, ShopItems.Surf(30, 22, (a, v) =>
        {
            if (v <= 0f) return V(0f, Ty[0], 0f);
            if (v >= 1f) return V(0f, 0.655f, 0f);
            return TorsoAt(a, Mathf.Lerp(Ty[0], 0.655f, Mathf.Clamp((v * 22f - 1f) / 20f, 0f, 1f)));
        }), knit, Vector3.Zero);
        MeshKit.Cyl(_torso, 0.055f, 0.062f, 0.12f, Skin.Darkened(0.06f), V(0f, 0.665f, -0.004f), null, 20);
        foreach (float s in new[] { -1f, 1f })
        {
            MeshKit.Ball(_torso, V(0.142f, 0.142f, 0.142f), Sweater, V(s * 0.186f, 0.535f, 0.005f));
            Quiet(MeshKit.Box(_torso, V(0.078f, 0.012f, 0.056f), Palette.Paper, V(s * 0.044f, 0.628f, -0.082f), V(-34f, s * 24f, -s * 10f)));   // kołnierzyk
        }

        // fartuch w kwiaty: płat na przodzie, lamówka, falbanka, szelki
        const float bottom = -0.02f, top = 0.455f;
        MeshKit.Add(_torso, ShopItems.Surf(22, 16, (u, v) =>
        {
            float y = Mathf.Lerp(bottom, top, v);
            return TorsoAt((u * 2f - 1f) * ApronWide(y), y, 0.011f);
        }, false), ShopItems.TexMat(FlowerTexture(), V(3f, 2.6f, 1f)), Vector3.Zero);
        var trim = MeshKit.Mat(Palette.Red, 0.9f);
        var edge = new Vector3[13];
        for (int i = 0; i < edge.Length; i++) edge[i] = TorsoAt((i / 6f - 1f) * ApronWide(top), top, 0.013f);
        MeshKit.Add(_torso, ShopItems.Rope(edge, _ => 0.0065f), trim, Vector3.Zero);
        var b = new ClassroomProps.Batch();
        var strap = new Vector3[9];
        foreach (float s in new[] { -1f, 1f })
        {
            for (int i = 0; i < edge.Length; i++)
            {
                float y = Mathf.Lerp(bottom, top, i / 12f);
                edge[i] = TorsoAt(s * ApronWide(y), y, 0.013f);
                b.Ball(0.026f, i % 2 == 0 ? Palette.Red : Palette.Red.Lightened(0.12f), TorsoAt(s * ApronWide(y), y, 0.012f), false);
            }
            MeshKit.Add(_torso, ShopItems.Rope(edge, _ => 0.0065f), trim, Vector3.Zero);
            for (int i = 0; i < strap.Length; i++)
            {
                float u = i / 8f;
                strap[i] = TorsoAt(s * Mathf.Lerp(ApronWide(top) * 0.92f, 2.6f, u * u), Mathf.Lerp(top, 0.600f, Mathf.Sin(u * Mathf.Pi * 0.72f)), 0.010f);
            }
            MeshKit.Add(_torso, ShopItems.Rope(strap, _ => 0.012f), trim, Vector3.Zero);
        }
        // plakietka z imieniem
        var at = TorsoAt(0.42f, 0.36f, 0.016f);
        b.Box(V(0.096f, 0.040f, 0.005f), Palette.Paper, at, V(8f, -22f, 3f), false);
        b.Box(V(0.096f, 0.009f, 0.006f), Palette.Red, at + V(0f, 0.018f, -0.0005f), V(8f, -22f, 3f), false);
        b.Flush(_torso);
        ShopItems.Write(_torso, "Krysia", 0.028f, Palette.Ink, at + V(0.0025f, -0.004f, -0.0055f), V(-8f, 158f, -3f));
    }

    static ImageTexture FlowerTexture()
    {
        const int N = 128;
        var rnd = new Random(12);
        float R() => (float)rnd.NextDouble();
        Color[] petals = { new("d6455a"), new("e88aa0"), new("4f7fb0"), new("eab04a") };
        var at = new (float x, float y, float r, Color c, float turn)[16];
        for (int i = 0; i < at.Length; i++)
        {
            float cx = (i % 4 + 0.35f + 0.3f * R()) * 32f, cy = (i / 4 + 0.35f + 0.3f * R()) * 32f;
            at[i] = (cx, cy, 9f + 4f * R(), petals[(i * 7 + i / 4) % 4], 6f * R());
        }
        return ShopItems.Tex(N, N, (px, py) =>
        {
            var paint = ApronC;
            foreach (var f in at)
            {
                float dx = Mathf.PosMod(px - f.x + N * 0.5f, (float)N) - N * 0.5f, dy = Mathf.PosMod(py - f.y + N * 0.5f, (float)N) - N * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx) + f.turn;
                if (d < f.r * 0.30f) return new Color("f3d268");
                if (d < f.r * (0.62f + 0.38f * Mathf.Abs(Mathf.Cos(2.5f * a)))) return f.c;
                if (d < f.r * 1.45f && Mathf.Abs(Mathf.Sin(a * 0.5f)) < 0.17f) paint = new Color("6f9a55");   // listek
            }
            return paint;
        });
    }

    static MeshInstance3D Quiet(MeshInstance3D m) { m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; return m; }

    /// Punkt na czaszce: a od przodu, th od czubka, grow odsuwa na włosy.
    static Vector3 SkullAt(float a, float th, float grow)
    {
        float sy = Mathf.Cos(th), sr = Mathf.Sin(th), jaw = sy < 0f ? 1f - 0.12f * sy * sy : 1f;
        return V(sr * Mathf.Sin(a) * (SkullR.X + grow) * jaw, sy * (SkullR.Y + grow), -sr * Mathf.Cos(a) * (SkullR.Z + grow) * jaw);
    }

    static float FaceZ(float x, float y)
    {
        float ny = y / SkullR.Y, jaw = ny < 0f ? 1f - 0.12f * ny * ny : 1f, nx = x / (SkullR.X * jaw);
        return -SkullR.Z * jaw * Mathf.Sqrt(Mathf.Max(0.05f, 1f - nx * nx - ny * ny));
    }

    void BuildFace()
    {
        MeshKit.Add(_skull, ShopItems.Surf(30, 20, (a, v) => SkullAt(a, v * Mathf.Pi, 0f)), MeshKit.Mat(Skin, 0.75f), Vector3.Zero);
        MeshKit.Ball(_skull, V(0.176f, 0.110f, 0.150f), Skin.Darkened(0.03f), V(0f, -0.134f, -0.038f));              // drugi podbródek
        MeshKit.Ball(_skull, V(0.056f, 0.056f, 0.056f), Skin.Lerp(new Color("d86a58"), 0.28f), V(0f, -0.026f, FaceZ(0f, -0.026f) - 0.012f));
        MeshKit.Ball(_skull, V(0.034f, 0.060f, 0.034f), Skin, V(0f, 0.002f, FaceZ(0f, 0.002f) - 0.002f), V(-12f, 0f, 0f));
        Quiet(MeshKit.Ball(_skull, Vector3.One * 0.010f, new Color("5a3524"), V(-0.070f, -0.076f, FaceZ(0.070f, -0.076f))));   // pieprzyk

        // powieki: czasza obracana w osi X, kąt = wysokość krawędzi
        var dome = ShopItems.Surf(22, 9, (a, v) =>
        {
            float th = v * Mathf.Pi * 0.5f;
            return V(Mathf.Sin(th) * Mathf.Sin(a), Mathf.Cos(th), -Mathf.Sin(th) * Mathf.Cos(a));
        });
        var lash = new Vector3[11];
        for (int i = 0; i < lash.Length; i++)
        {
            float a = Mathf.Lerp(-1.45f, 1.45f, i / 10f);
            lash[i] = V(Mathf.Sin(a), 0f, -Mathf.Cos(a)) * (EyeR * 1.13f);
        }
        var liner = ShopItems.Rope(lash, u => 0.0042f - 0.0024f * Mathf.Abs(2f * u - 1f), 6);
        var arc = new Vector3[9];
        for (int i = 0; i < arc.Length; i++)
        {
            float q = i / 4f - 1f;
            arc[i] = V(q * 0.047f, 0.017f * (1f - q * q) - 0.006f, 0.010f * q * q);
        }
        var brow = ShopItems.Rope(arc, u => 0.0065f * (1f - 0.55f * Mathf.Abs(2f * u - 1f)), 7);
        _browZ = FaceZ(EyeX, BrowY) - 0.007f;

        for (int k = 0; k < 2; k++)
        {
            float s = Side(k);
            var eye = MeshKit.Pivot(_skull, V(s * EyeX, EyeY, EyeZ), k == 0 ? "OkoL" : "OkoP");
            Quiet(MeshKit.Add(eye, new SphereMesh { Radius = EyeR, Height = EyeR * 2f, RadialSegments = 24, Rings = 12 }, MeshKit.Mat(new Color("fbf8f0"), 0.35f), Vector3.Zero));
            _pupil[k] = MeshKit.Pivot(eye, Vector3.Zero, "Zrenica");
            Quiet(MeshKit.Ball(_pupil[k], V(EyeR * 1.06f, EyeR * 1.06f, EyeR * 0.64f), new Color("4a7a5c"), V(0f, 0f, -EyeR * 0.72f)));
            Quiet(MeshKit.Ball(_pupil[k], V(EyeR * 0.66f, EyeR * 0.66f, EyeR * 0.5f), new Color("0c0b0d"), V(0f, 0f, -EyeR * 0.82f)));
            Quiet(MeshKit.Ball(_pupil[k], Vector3.One * EyeR * 0.24f, Colors.White, V(EyeR * 0.2f, EyeR * 0.24f, -EyeR * 0.96f)));

            _lidU[k] = MeshKit.Pivot(eye, Vector3.Zero, "PowiekaG");
            Quiet(MeshKit.Add(_lidU[k], dome, MeshKit.Mat(Shade, 0.55f), Vector3.Zero)).Scale = Vector3.One * EyeR * 1.11f;
            Quiet(MeshKit.Add(_lidU[k], liner, MeshKit.Mat(Palette.Ink, 0.5f), Vector3.Zero));
            for (int i = 0; i < 3; i++)                                                                              // rzęsy
            {
                float a = s * (0.75f + i * 0.28f);
                Quiet(MeshKit.Capsule(_lidU[k], 0.0020f, 0.021f, Palette.Ink, V(Mathf.Sin(a), 0.10f, -Mathf.Cos(a)) * (EyeR * 1.24f), V(-52f * Mathf.Cos(a), 0f, -58f * Mathf.Sin(a))));
            }
            _lidL[k] = MeshKit.Pivot(eye, Vector3.Zero, "PowiekaD");
            Quiet(MeshKit.Add(_lidL[k], dome, MeshKit.Mat(Skin.Darkened(0.08f)), Vector3.Zero, V(180f, 0f, 0f))).Scale = Vector3.One * EyeR * 1.09f;

            _brow[k] = MeshKit.Pivot(_skull, V(s * EyeX, BrowY, _browZ), "Brew");
            Quiet(MeshKit.Add(_brow[k], brow, MeshKit.Mat(new Color("6b4030")), Vector3.Zero));
            _cheek[k] = MeshKit.Pivot(_skull, V(s * 0.095f, -0.052f, FaceZ(0.095f, -0.052f) + 0.012f), "Policzek");
            Quiet(MeshKit.Ball(_cheek[k], V(0.078f, 0.066f, 0.040f), Skin.Lerp(new Color("e0605e"), 0.34f), Vector3.Zero, V(0f, s * -34f, 0f)));
            MeshKit.Ball(_skull, Vector3.One * 0.030f, Palette.Red, V(s * 0.164f, -0.078f, -0.012f));                 // klipsy
        }
        BuildMouth();
    }

    void BuildMouth()
    {
        const float my = -0.100f, mw = 0.050f;
        for (int i = 0; i < _lips.Length; i++) _lips[i] = MeshKit.Pivot(_skull, Vector3.Zero, "Usta" + (Lip)i);
        var red = MeshKit.Mat(Lipstick, 0.45f);
        var dark = MeshKit.Mat(new Color("3a1216"));
        float z = FaceZ(0f, my);

        void Line(Lip kind, float wide, float mid, float corner)
        {
            var pts = new Vector3[11];
            for (int i = 0; i < pts.Length; i++)
            {
                float q = i / 5f - 1f, x = q * mw * wide, y = my + Mathf.Lerp(mid, corner, q * q);
                pts[i] = V(x, y, FaceZ(x, y) - 0.003f);
            }
            Quiet(MeshKit.Add(_lips[(int)kind], ShopItems.Rope(pts, u => 0.0105f - 0.0065f * Mathf.Abs(2f * u - 1f)), red, Vector3.Zero));
        }

        void Hole(Lip kind, float w, float h)
        {
            var n = _lips[(int)kind];
            Quiet(MeshKit.Ball(n, V(w + 0.020f, h + 0.020f, 0.030f), Lipstick, V(0f, my, z + 0.003f)));
            Quiet(MeshKit.Add(n, new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 8 }, dark, V(0f, my, z - 0.001f))).Scale = V(w, h, 0.032f);
        }

        Line(Lip.Flat, 0.80f, 0f, -0.001f);
        Line(Lip.Smile, 1.18f, -0.010f, 0.020f);
        Line(Lip.Sad, 0.92f, 0.008f, -0.014f);
        Hole(Lip.Pout, 0.018f, 0.020f);
        Hole(Lip.Open, 0.052f, 0.040f);
        Quiet(MeshKit.Box(_lips[(int)Lip.Open], V(0.036f, 0.009f, 0.010f), Palette.Paper, V(0f, my + 0.013f, z - 0.012f)));
        for (int i = 0; i < _lips.Length; i++) _lips[i].Visible = i == 0;
    }

    /// Jak nisko schodzą włosy: a = 0 przód, π tył.
    static float HairEdge(float a)
    {
        float c = Mathf.Cos(a), k = Mathf.Abs(c);
        return Rad(Mathf.Lerp(101f, c > 0f ? 40f : 128f, k * k * (3f - 2f * k)));
    }

    /// Trwała: czepek i ponad sto loków, po jednym MultiMeshu na odcień.
    void BuildHair()
    {
        MeshKit.Add(_skull, ShopItems.Surf(36, 14, (a, v) => SkullAt(a, HairEdge(a) * Mathf.Min(1f, v * 14f / 13f), v >= 1f ? -0.012f : 0.024f)), MeshKit.Mat(HairC.Darkened(0.12f)), Vector3.Zero);
        var b = new ClassroomProps.Batch();
        Color[] tone = { HairC, HairC.Lightened(0.14f), HairC.Darkened(0.09f) };
        const int n = 190;
        for (int i = 0; i < n; i++)
        {
            float th = Mathf.Acos(1f - 2f * (i + 0.5f) / n), a = i * 2.39996f % Mathf.Tau;
            if (th > HairEdge(a)) continue;
            float d = 0.066f + 0.018f * Mathf.Abs(Mathf.Sin(i * 12.9f)), wide = Mathf.Sin(th) * Mathf.Abs(Mathf.Sin(a));
            b.Ball(d, tone[i % 3], SkullAt(a, th, 0.030f + 0.014f * wide + 0.008f * Mathf.Sin(i * 7.7f)));
        }
        for (int i = 0; i < 15; i++)                                                         // równy rządek loków nad czołem
        {
            float a = Mathf.Lerp(-1.5f, 1.5f, i / 14f);
            b.Ball(0.060f, tone[(i * 2) % 3], SkullAt(a, HairEdge(a) - 0.03f, 0.032f));
        }
        b.Box(V(0.060f, 0.012f, 0.012f), Palette.Red, SkullAt(0.95f, 0.86f, 0.070f), V(0f, -50f, 24f), false);   // wsuwka
        b.Flush(_skull);
    }

    /// Okulary do czytania na czubku nosa i łańcuszek z koralików.
    void BuildGlasses()
    {
        const float y = -0.030f, r = 0.043f;
        float z = FaceZ(EyeX, y) - 0.046f;
        var frame = MeshKit.Mat(Frame, 0.35f);
        var gold = MeshKit.Mat(Gold, 0.35f, 0.3f);
        var red = MeshKit.Mat(Palette.Red, 0.4f);
        var lens = MeshKit.NewMat(new Color(0.86f, 0.95f, 1f, 0.20f), 0.05f);
        var ring = new TorusMesh { InnerRadius = r - 0.0055f, OuterRadius = r + 0.0045f, Rings = 28, RingSegments = 8 };
        var pane = new CylinderMesh { TopRadius = r - 0.004f, BottomRadius = r - 0.004f, Height = 0.002f, RadialSegments = 24, Rings = 1 };
        var b = new ClassroomProps.Batch();
        foreach (float s in new[] { -1f, 1f })
        {
            var c = V(s * 0.056f, y, z);
            Quiet(MeshKit.Add(_skull, ring, frame, c, V(90f, 0f, 0f))).Scale = V(1.10f, 1f, 0.74f);
            Quiet(MeshKit.Add(_skull, pane, lens, c, V(90f, 0f, 0f))).Scale = V(1.10f, 1f, 0.74f);
            Quiet(MeshKit.Ball(_skull, V(0.034f, 0.013f, 0.010f), Frame, c + V(s * 0.043f, 0.024f, 0f), V(0f, 0f, s * 28f)));    // kocie uszka oprawek
            var hinge = c + V(s * 0.049f, 0.012f, 0.004f);
            Quiet(MeshKit.Add(_skull, ShopItems.Rope(new[] { hinge, V(s * 0.150f, 0f, -0.115f), V(s * 0.172f, 0.004f, -0.030f) }, _ => 0.0036f, 6), frame, Vector3.Zero));

            var chain = ShopItems.Smooth(25, hinge, V(s * 0.150f, -0.085f, -0.196f), V(s * 0.180f, -0.170f, -0.150f), V(s * 0.150f, -0.232f, -0.050f), V(s * 0.070f, -0.225f, 0.070f));
            Quiet(MeshKit.Add(_skull, ShopItems.Rope(chain, _ => 0.0024f, 5), gold, Vector3.Zero));
            for (int i = 1; i < chain.Length; i++)
                b.Put(b.BallM, i % 4 == 0 ? red : gold, ClassroomProps.Xf(chain[i], Vector3.One * (i % 4 == 0 ? 0.0145f : 0.0100f)), false);
        }
        Quiet(MeshKit.Add(_skull, ShopItems.Rope(ShopItems.Smooth(7, V(-0.014f, y + 0.010f, z), V(0f, y + 0.018f, z - 0.004f), V(0.014f, y + 0.010f, z)), _ => 0.0042f, 6), frame, Vector3.Zero));
        b.Flush(_skull);
    }

    /// Gazeta. Strona widoczna dla klienta to -Z, więc początek napisu trafia na połowę +X.
    void BuildPaper()
    {
        _paper = MeshKit.Pivot(this, Vector3.Zero, "Gazeta");
        Color grey = new("8d897f"), sheet = new("e9e3d2");
        foreach (float s in new[] { -1f, 1f })
        {
            var leaf = MeshKit.Pivot(_paper, Vector3.Zero, s < 0f ? "StronaL" : "StronaP");
            leaf.RotationDegrees = V(0f, s * -9f, 0f);
            var b = new ClassroomProps.Batch();
            void Lines(float x, float y, float w, float ragged, int count)
            {
                for (int i = 0; i < count; i++) b.Box(V(w - ragged * (i * 2 % 3), 0.0055f, 0.001f), grey, V(x, y - i * 0.018f, -0.0026f), default, false);
            }
            b.Box(V(0.262f, 0.350f, 0.004f), sheet, V(s * 0.131f, 0f, 0f));
            if (s < 0f)
            {
                Lines(-0.068f, 0.052f, 0.092f, 0.014f, 9);
                Lines(-0.188f, 0.052f, 0.092f, 0.018f, 9);
                b.Box(V(0.214f, 0.034f, 0.001f), Palette.Red, V(-0.130f, -0.142f, -0.0026f), default, false);
            }
            else
            {
                b.Box(V(0.110f, 0.092f, 0.001f), grey.Darkened(0.25f), V(0.072f, 0f, -0.0026f), default, false);           // zdjęcie: drzwi dziekanatu
                b.Box(V(0.034f, 0.070f, 0.001f), sheet, V(0.072f, -0.010f, -0.0032f), default, false);
                Lines(0.192f, 0.038f, 0.088f, 0.012f, 5);
                Lines(0.131f, -0.074f, 0.224f, 0.05f, 5);
            }
            b.Flush(leaf);
            ShopItems.Write(leaf, s > 0f ? "GŁOS" : "KORYTARZA", s > 0f ? 0.052f : 0.040f, Palette.Ink, V(s * 0.131f, 0.138f, -0.0040f), V(0f, 180f, 0f));
            ShopItems.Write(leaf, s > 0f ? "Dziekanat otwarty" : "(żart)", 0.027f, Palette.Ink, V(s * 0.131f, 0.084f, -0.0040f), V(0f, 180f, 0f));
        }
    }

    void BuildBag()
    {
        _bag = MeshKit.Pivot(this, Vector3.Zero, "Torebka");
        Color kraft = new("c79a62");
        MeshKit.Box(_bag, V(0.160f, 0.170f, 0.100f), kraft, V(0f, 0.085f, 0f));
        Quiet(MeshKit.Box(_bag, V(0.060f, 0.046f, 0.002f), kraft.Darkened(0.14f), V(0.036f, 0.045f, -0.0505f), V(0f, 0f, 18f)));   // tłusta plama
        _bagTop = MeshKit.Pivot(_bag, V(0f, 0.170f, 0f), "Gora");
        foreach (float s in new[] { -1f, 1f })
        {
            MeshKit.Box(_bagTop, V(0.160f, 0.060f, 0.003f), kraft, V(0f, 0.030f, s * 0.0485f));
            MeshKit.Box(_bagTop, V(0.003f, 0.060f, 0.097f), kraft.Darkened(0.08f), V(s * 0.0785f, 0.030f, 0f));
        }
        Quiet(MeshKit.Box(_bagTop, V(0.154f, 0.002f, 0.094f), kraft.Darkened(0.45f), V(0f, 0.004f, 0f)));
        var zig = new ClassroomProps.Batch();
        for (int i = 0; i < 10; i++)                                                        // ząbkowany brzeg
            zig.Box(V(0.0113f, 0.0113f, 0.003f), kraft, V(-0.072f + i * 0.016f, 0.060f, -0.0485f), V(0f, 0f, 45f), false);
        zig.Flush(_bagTop);
        _bag.Visible = false;
    }
}
