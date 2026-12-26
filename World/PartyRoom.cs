using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Wigilia klasowa: stół ze złączonych ławek, choinka, jedzenie, dziewięć osób dookoła i kubeczki w drodze.
/// Sam obraz. Kto komu podaje i ile kto wypił, liczy Party (G.P). Stoi w sali zamiast zwykłych ławek.
public partial class PartyRoom : Node3D, IModule
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    const float SipTime = 1.7f, SipDelay = 0.25f;
    // Kubeczek w prawej dłoni: oś wzdłuż kciuka, dno po stronie małego palca.
    static readonly Transform3D CupHeld = new(new Basis(Vector3.Up, Vector3.Left, Vector3.Back), V(0.052f, -0.050f, -0.040f));
    Vector3 PlayerFace => _net ? _netFace : Layout.PlayerEye;

    sealed class Guest
    {
        public StudentModel M = null!;
        public PartyProps.RedCup Cup = null!;
        public Transform3D At, Inv;
        public int Eyes = Player;
        public float EyesIn, Clock, Laugh, LaughT, Has, Drunk;
        public Vector3 Rest;                     // gdzie stoi jego kubeczek, względem krzesła
    }
    const int Player = -1, Host = -2;

    readonly Guest[] _guests = new Guest[PartyPlan.Guests];
    readonly PartyProps.RedCup[] _queue = new PartyProps.RedCup[PartyState.Slots], _out = new PartyProps.RedCup[4];
    readonly StandardMaterial3D[] _bulbs = new StandardMaterial3D[4];
    MeshInstance3D _puddle = null!;
    OmniLight3D _treeLight = null!, _tableLight = null!;
    Random _vis = new(23);
    bool _built;
    float _time, _dim;

    public void Build()
    {
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;
        _built = true;
        for (int i = 0; i < _bulbs.Length; i++) _bulbs[i] = MeshKit.NewMat(PartyProps.Bulbs[i], 0.4f, 0f, 1.6f);
        var r = new Random(8);
        var b = new ClassroomProps.Batch();
        PartyProps.Table(b, r);
        PartyProps.Food(b, r);
        foreach (var (p, yaw) in PartyPlan.Seats) ClassroomProps.Chair(b, p, yaw);
        ClassroomProps.Chair(b, V(Layout.PlayerEye.X, 0f, Layout.PlayerDesk.Z + Layout.SeatBehindDesk), 0f);
        PartyProps.Tree(b, V(2.55f, 0f, -3.25f), _bulbs, r);
        PartyProps.Sideboard(b);
        // lampki: wzdłuż okien, nad tablicą i w poprzek nad stołem
        PartyProps.Lights(b, V(-3.93f, 2.98f, -4.8f), V(-3.93f, 2.98f, -0.2f), 0.16f, 22, _bulbs);
        PartyProps.Lights(b, V(-3.93f, 2.98f, -0.2f), V(-3.93f, 2.98f, 4.8f), 0.16f, 24, _bulbs);
        PartyProps.Lights(b, V(-2.35f, 2.42f, -4.9f), V(0f, 2.36f, -4.9f), 0.10f, 14, _bulbs);
        PartyProps.Lights(b, V(0f, 2.36f, -4.9f), V(2.35f, 2.42f, -4.9f), 0.10f, 14, _bulbs);
        PartyProps.Lights(b, V(-3.9f, 3.05f, -1.6f), V(3.9f, 3.05f, 0.2f), 0.34f, 34, _bulbs);
        PartyProps.Lights(b, V(3.95f, 2.9f, -3.2f), V(3.95f, 2.9f, 4.8f), 0.22f, 34, _bulbs);
        Color[] paper = { new("f6f1e6"), new("c8372f"), new("e0a63a") };
        Vector3[] stars = { V(-3.0f, 2.35f, -2.2f), V(-1.5f, 2.50f, -2.9f), V(0.7f, 2.30f, -2.4f), V(-0.6f, 2.55f, -0.9f), V(1.7f, 2.45f, -0.7f), V(-2.9f, 2.6f, 0.7f), V(1.2f, 2.5f, 1.6f) };
        for (int i = 0; i < stars.Length; i++) PartyProps.PaperStar(b, stars[i], 0.26f + 0.05f * (i % 3), i * 31f - 20f, paper[i % 3]);
        for (int i = 0; i < Layout.WindowZ.Length; i++)
            for (int k = 0; k < 3; k++) PartyProps.Snowflake(b, V(-4.02f, 1.55f + 0.36f * ((i + k) % 3), Layout.WindowZ[i] - 0.50f + 0.48f * k), 0.20f - 0.03f * k);
        b.Flush(this);

        BuildGuests();
        for (int i = 0; i < _queue.Length; i++) _queue[i] = new PartyProps.RedCup(this, $"Pusty_{i}");
        for (int i = 0; i < _out.Length; i++) _out[i] = new PartyProps.RedCup(this, $"Pelny_{i}");
        var wet = MeshKit.NewMat(new Color(0.75f, 0.85f, 0.92f, 0.38f), 0.03f);
        _puddle = MeshKit.Add(this, new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 0.0016f, RadialSegments = 28 }, wet, PartyPlan.CupAt[0] + V(0.03f, 0.0014f, 0.03f), null, "Kaluza");
        _puddle.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        _treeLight = Omni("Choinka", V(1.75f, 1.35f, -2.35f), 3.4f, "ffcf8a");
        _tableLight = Omni("Stol", V(-1.7f, 1.95f, 1.2f), 3.6f, "ffd6a0");
    }

    OmniLight3D Omni(string name, Vector3 at, float range, string color)
    {
        var l = new OmniLight3D { Name = name, Position = at, OmniRange = range, OmniAttenuation = 1f, LightColor = new Color(color), LightSpecular = 0.2f, LightVolumetricFogEnergy = 0f, ShadowEnabled = false };
        AddChild(l);
        return l;
    }

    /// Ci sami ludzie co w sali (Students.Build), tylko w odświętnych czapkach. Numery jak w PartyPlan.Seats.
    public static StudentLook[] Looks()
    {
        var c = Palette.Clothes;
        var h = Palette.Hair;
        var k = Palette.Skin;
        return new StudentLook[]
        {
            Sawi(),
            new() { Style = StudentHair.Bun, Cut = StudentTop.Pattern, Skin = k[0], Hair = h[5], Top = c[7], Accent = c[5], Trousers = c[1], Bag = c[0], Wide = 0.92f, Tall = 0.97f },
            new() { Style = StudentHair.Beanie, Skin = k[1], Hair = h[1], Top = c[0], Accent = c[2], Trousers = c[6], Bag = c[1], Beard = true, Brow = 1.55f, Wide = 1.05f, Tall = 0.98f },
            new() { Style = StudentHair.Short, Cut = StudentTop.Crew, Skin = k[2], Hair = h[0], Top = c[1], Accent = c[5], Trousers = c[6], Bag = c[3], Tall = 1.03f },
            new() { Style = StudentHair.Curly, Cut = StudentTop.Crew, Skin = k[1], Hair = h[1], Top = c[5], Accent = c[0], Trousers = c[3], Bag = c[1], Tall = 1.02f, Wide = 0.96f },
            new() { Style = StudentHair.Short, Cut = StudentTop.Plaid, Skin = k[0], Hair = h[2], Top = c[3], Accent = c[5], Trousers = c[1], Bag = c[6], Wide = 1.2f, Tall = 1.04f, Beard = true },
            new() { Style = StudentHair.Long, Cut = StudentTop.Crew, Skin = k[0], Hair = h[3], Top = c[3], Accent = c[2], Trousers = c[1], Bag = c[7], Wide = 0.93f, Tall = 0.98f },
            new() { Style = StudentHair.Short, Skin = k[3], Hair = h[4], Top = c[6], Accent = c[2], Trousers = c[1], Bag = c[0], Headphones = true },
            new() { Style = StudentHair.HoodUp, Skin = k[1], Hair = h[4], Top = c[4], Accent = c[5], Trousers = c[6], Bag = c[2], Wide = 0.95f, Tall = 0.97f },
        };
    }

    /// Sawi, mały blondyn i bohater wieczoru: trzeci rok, metr sześćdziesiąt w kapeluszu. Ten sam leży potem w szatni.
    public static StudentLook Sawi() => new()
    {
        Style = StudentHair.Short, Cut = StudentTop.Crew, Skin = Palette.Skin[0], Hair = new Color("e3c26c"), Top = new Color("2f7a5a"), Accent = new Color("f1ede2"),
        Trousers = Palette.Clothes[6], Bag = Palette.Clothes[2], Wide = 0.90f, Tall = 0.86f,
    };

    void BuildGuests()
    {
        var looks = Looks();
        for (int i = 0; i < _guests.Length; i++)
        {
            var (p, yaw) = PartyPlan.Seats[i];
            var at = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), p);
            var m = new StudentModel { Name = $"Gosc_{i}", Transform = at };
            AddChild(m);
            m.Build(looks[i]);
            var skull = m.GetNode<Node3D>("Tulow/Glowa/Czaszka");
            if (looks[i].Style == StudentHair.HoodUp)     // kaptur jest skorupą bez środka: od przodu trzeba mu dać podszewkę
                MeshKit.Ball(skull, V(0.262f, 0.322f, 0.100f), looks[i].Top.Darkened(0.45f), V(0f, 0.004f, 0.034f), null, "Podszewka");
            if (i is 0 or 5) PartyProps.SantaHat(skull, V(0f, 0.078f, 0.006f), 0.112f, i == 0 ? 1f : -1f, "Czapka");
            else if (i is 6 or 3) PartyProps.Antlers(skull, V(0f, 0.045f, 0.004f), 0.128f);
            var cup = new PartyProps.RedCup(m.GetNode<Node3D>("DlonP"), "Kubeczek");
            cup.Root.Transform = CupHeld;
            _guests[i] = new Guest { M = m, Cup = cup, At = at, Inv = at.AffineInverse(), Rest = at.AffineInverse() * PartyPlan.GuestCup(i) };
        }
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        Visible = _built && cfg.Where == Place.Party;
        if (!Visible) return;
        _vis = new Random(23);
        _time = _dim = 0f;
        for (int i = 0; i < _guests.Length; i++)
        {
            var g = _guests[i];
            g.M.ResetPose(60 + i * 7);
            g.Clock = i * 3.1f;
            g.Eyes = Player;
            g.EyesIn = Rand(0.3f, 2f);
            g.Laugh = g.LaughT = g.Drunk = 0f;
            g.Has = HasCup(i) ? 1f : 0f;
        }
        for (int n = 0; n < 24; n++)
            for (int i = 0; i < _guests.Length; i++) { Pose(i, 0.05f, false); _guests[i].M.Animate(0.05f); }
        PoseCups();
    }

    public void Tick(float dt)
    {
        if (!Visible || dt <= 0f || Phases.Away(G.S.Phase)) return;
        _time += dt;
        for (int i = 0; i < _guests.Length; i++)
        {
            Live(i, dt);
            Pose(i, dt, G.S.Phase == GamePhase.Caught);
            _guests[i].M.Animate(dt);
        }
        PoseCups();

        // lampki mrugają kolorami na zmianę, w awarii gasną razem z salą
        _dim = MeshKit.Damp(_dim, G.S.Mod.Dark, 6f, dt);
        for (int i = 0; i < _bulbs.Length; i++) _bulbs[i].EmissionEnergyMultiplier = (1f - 0.97f * _dim) * (1.5f + 0.9f * Mathf.Sin(_time * 1.6f + i * Mathf.Tau / 4f));
        _treeLight.LightEnergy = 0.85f * (1f - _dim) * (1f + 0.08f * Mathf.Sin(_time * 1.6f));
        _tableLight.LightEnergy = 0.55f * (1f - _dim);
    }

    float Rand(float a, float b) => a + (float)_vis.NextDouble() * (b - a);
    static float Ease(float k) { k = Mathf.Clamp(k, 0f, 1f); return k * k * (3f - 2f * k); }
    static Basis Rot(Vector3 axis, float deg) => new(axis, Mathf.DegToRad(deg));

    // ================= kubeczki =================

    bool HasCup(int who)
    {
        if (_net) return (_netLent >> who & 1) == 0;
        foreach (var c in G.P.Queue) if (c.On && c.Who == who) return false;
        foreach (var c in G.P.Out) if (c.On && c.Who == who) return false;
        return true;
    }

    void PoseCups()
    {
        if (_net) { NetCups(); return; }
        var p = G.P;
        for (int i = 0; i < _queue.Length; i++)
        {
            var c = p.Queue[i];
            _queue[i].Root.Visible = c.On;
            if (!c.On) continue;
            _queue[i].Root.Position = PartyPlan.Slide(PartyPlan.GuestCup(c.Who), PartyPlan.CupAt[i], c.T);
            _queue[i].Level = c.Fill;
        }
        for (int i = 0; i < _out.Length; i++)
        {
            var c = p.Out[i];
            _out[i].Root.Visible = c.On;
            if (!c.On) continue;
            _out[i].Root.Position = PartyPlan.Slide(PartyPlan.CupAt[0], PartyPlan.GuestCup(c.Who), c.T);
            _out[i].Level = c.Fill;
        }
        float wet = Mathf.Clamp(p.SpillAge / 0.35f, 0f, 1f) * (1f - Mathf.Clamp((p.SpillAge - 7f) / 5f, 0f, 1f));
        _puddle.Visible = p.SpillAge < 12f;
        if (_puddle.Visible) _puddle.Scale = V(0.02f + 0.125f * wet, 1f, 0.02f + 0.085f * wet);
    }

    // ================= goście =================

    Vector3 PointOf(int who) => who switch { Player => PlayerFace, Host => G.S.TeacherHead, _ => _guests[who].At * _guests[who].M.HeadCenter };

    static bool Carol => G.P.Task == PartyTask.Carol;
    static bool Chatting(int i) => G.P.Task is PartyTask.Chat or PartyTask.Tell && PartyPlan.Spots[G.P.Spot].Guest == i;

    void Live(int i, float dt)
    {
        var g = _guests[i];
        g.LaughT = Mathf.Max(0f, g.LaughT - dt);
        g.Laugh = MeshKit.Damp(g.Laugh, g.LaughT > 0f ? 1f : 0f, 8f, dt);
        g.Has = Mathf.MoveToward(g.Has, HasCup(i) ? 1f : 0f, dt / 0.3f);
        float drunk = Mathf.Clamp(G.P.Cups[i] * (i == PartyPlan.Sawi ? 0.34f : 0.16f), 0f, i == PartyPlan.Sawi ? 1f : 0.5f);
        g.Drunk = Mathf.MoveToward(g.Drunk, drunk, 0.12f * dt);
        if ((g.EyesIn -= dt) > 0f) return;
        g.EyesIn = Rand(1.4f, 3.8f);
        int across = (i + 3 + _vis.Next(PartyPlan.Guests - 4)) % PartyPlan.Guests;
        g.Eyes = Chatting(i) ? Host : !HasCup(i) ? (_vis.NextDouble() < 0.7 ? Player : across) : _vis.NextDouble() < 0.16 ? Player : _vis.NextDouble() < 0.2 ? Host : across;
        if (_vis.NextDouble() < 0.16 + 0.2 * g.Drunk) g.LaughT = Rand(0.8f, 1.8f);
    }

    /// caught: wpadka, wszyscy patrzą na gracza. Przy resecie faza jest jeszcze z poprzedniej próby, więc podaje ją wołający.
    void Pose(int i, float dt, bool caught)
    {
        var g = _guests[i];
        var m = g.M;
        g.Clock += dt;
        float c = g.Clock, drunk = g.Drunk;
        var s = G.S;
        bool carol = Carol, talks = Chatting(i) && s.Phase == GamePhase.Playing;
        bool asleep = i == PartyPlan.Sawi && drunk > 0.93f && !caught && !carol;
        m.Neutral();
        m.Pen = m.Props = false;

        // łyk, gdy kubeczek dojedzie
        float t = G.P.Drank[i] - SipDelay, k = t / SipTime;
        bool sips = t is > 0f and < SipTime;
        float mouth = sips ? Ease(k / 0.30f) * (1f - Ease((k - 0.72f) / 0.28f)) : 0f, tip = sips ? Ease((k - 0.28f) / 0.16f) * (1f - Ease((k - 0.62f) / 0.14f)) : 0f;
        g.Cup.Root.Visible = g.Has > 0.5f;
        g.Cup.Level = t < 0f ? 0.8f : Mathf.Lerp(0.8f, 0.04f, Mathf.Clamp((k - 0.3f) / 0.35f, 0f, 1f));

        float sway = (1.6f + 9f * drunk) * Mathf.Sin(c * (0.5f + 0.35f * drunk) + i * 2f);
        if (carol) sway = 7f * Mathf.Sin(_time * 2.6f);                           // bujają się razem, w takt
        float lean = 7f + 2f * Mathf.Sin(c * 0.55f + i) + 5f * drunk - 8f * g.Laugh + (talks ? 3f : 0f);
        m.Put(Ch.Lean, asleep ? 46f : Mathf.Lerp(lean, 1f, mouth));
        m.Put(Ch.Side, asleep ? 6f : sway * (1f - mouth));
        m.Put(Ch.LookRoll, asleep ? 24f : 4f * Mathf.Sin(c * 0.7f + i * 1.3f) + 9f * drunk * Mathf.Sin(c * 0.8f));

        Vector3 at = caught ? PlayerFace : G.Event is { Id: "golab" } && G.EventWarn <= 0f ? Layout.PigeonPos : carol ? G.S.TeacherHead : PointOf(g.Eyes);
        Gaze(g, at, talks ? 0.5f : 0.25f, mouth);
        if (asleep) { m.Put(Ch.LookPitch, 58f + 1.5f * Mathf.Sin(c * 1.1f)); m.Put(Ch.LookYaw, 14f); m.Put(Ch.Twist, 0f); }
        if (carol) m.AddPitch = 2.5f * Mathf.Sin(_time * 5.2f + i);

        // prawa ręka: kubeczek albo dłoń na stole
        var rest = g.Rest;
        float tilt = 62f * tip;
        var foot = rest;
        if (mouth > 0f)
        {
            float sn = Mathf.Sin(Mathf.DegToRad(tilt)), cs = Mathf.Cos(Mathf.DegToRad(tilt));
            foot = rest.Lerp(m.HeadPoint(V(0f, -0.070f, -0.122f) - V(0f, cs, sn) * PartyPlan.CupH - V(0f, -sn, cs) * PartyPlan.CupR), mouth);
        }
        if (talks && !sips) foot += V(0.02f * Mathf.Sin(c * 2.3f), 0.035f + 0.02f * Mathf.Sin(c * 4.4f), 0.03f) * g.Has;
        if (carol) foot += V(0f, 0.09f + 0.035f * Mathf.Sin(_time * 5.2f), 0.05f) * g.Has;      // wznosi kubeczek w takt
        if (g.Has > 0.5f) Hold(g, foot, tilt, m.Now(Ch.LookYaw) * mouth, 14f);
        else m.HandR(rest + V(-0.02f, 0.045f, 0.03f), V(-4f, 20f, 0f), 0.15f);

        // lewa: gada, trzyma się stołu albo podpiera
        if (asleep) m.HandL(V(-0.15f, 0.785f, -0.52f), V(-4f, -62f, 0f), 0.2f);
        else if (talks)
            m.HandL(V(-0.27f + 0.06f * Mathf.Sin(c * 3.1f), 0.96f + 0.05f * Mathf.Sin(c * 4.3f + 1f), -0.33f + 0.04f * Mathf.Cos(c * 2.6f)), V(26f + 14f * Mathf.Sin(c * 4.3f), -14f + 12f * Mathf.Sin(c * 3.1f), 80f + 28f * Mathf.Sin(c * 2.2f)), 0.2f);
        else if (i % 4 == 1) m.HandL(m.HeadPoint(V(-0.090f, -0.150f, -0.045f)), V(82f, m.Now(Ch.LookYaw) - 78f, 0f), 0.35f);      // policzek na dłoni
        else m.HandL(V(-0.15f, 0.787f, -0.40f), V(-4f, -40f, 0f), i % 2 == 0 ? 0.45f : 0.12f);

        Mood(g, i, c, talks, carol, asleep, caught, mouth);
        m.Omega = sips ? 11f : g.Laugh > 0.2f || carol ? 10f : 7f;
        m.Zeta = sips ? 0.95f : 0.85f;
        m.Stars = i == PartyPlan.Sawi && drunk > 0.62f && !caught ? Mathf.Clamp((drunk - 0.62f) * 4f, 0f, 1f) : 0f;
    }

    void Mood(Guest g, int i, float c, bool talks, bool carol, bool asleep, bool caught, float mouth)
    {
        var m = g.M;
        float drunk = g.Drunk, lid = 1f - 0.45f * drunk;
        if (asleep) m.Face(0.25f, 0.16f + 0.10f * Mathf.Sin(c * 1.1f), 0f, 0f, 0.05f);
        else if (mouth > 0.3f) m.Face(0.1f, 0.25f, 0.2f, 0f, 0.45f);
        else if (caught) m.Face(-0.1f, 0.55f, 0.9f, -0.2f, 1.2f);
        else if (carol) m.Face(0.4f, 0.25f + 0.45f * Mathf.Abs(Mathf.Sin(_time * 2.6f + i * 0.4f)), 0.7f, -0.3f, 0.6f);
        else if (talks)
        {
            float syl = 0.5f + 0.5f * Mathf.Sin(c * 14.5f), word = 0.5f + 0.5f * Mathf.Sin(c * 4.7f + 0.8f * Mathf.Sin(c * 2.3f));
            m.Face(0.5f, 0.08f + 0.5f * syl * word, 0.35f + 0.35f * word, -0.1f, 0.95f);
        }
        else m.Face(Mathf.Lerp(0.45f, 1f, Mathf.Max(g.Laugh, 0.6f * drunk)), 0.65f * g.Laugh * (0.6f + 0.4f * Mathf.Sin(c * 11f)), 0.2f + 0.4f * g.Laugh, -0.1f, Mathf.Lerp(lid, 0.35f, 0.7f * g.Laugh));
        m.Put(Ch.Cross, i == PartyPlan.Sawi && !asleep ? 0.8f * Mathf.Clamp((drunk - 0.5f) * 3f, 0f, 1f) : 0f);
    }

    /// Głowa i trochę tułowia w stronę punktu; czego szyja nie dociągnie, dociągają źrenice.
    static void Gaze(Guest g, Vector3 world, float share, float drink)
    {
        var d = g.Inv * world - g.M.HeadCenter;
        float yaw = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), pitch = -Mathf.RadToDeg(Mathf.Atan2(d.Y, Mathf.Sqrt(d.X * d.X + d.Z * d.Z)));
        yaw = Mathf.Clamp(yaw, -115f, 115f) * (1f - 0.75f * drink);
        float twist = Mathf.Clamp(yaw * share, -38f, 38f) * (1f - drink), look = Mathf.Clamp(yaw, twist - 70f, twist + 70f);
        g.M.Put(Ch.Twist, twist);
        g.M.Put(Ch.LookYaw, look);
        g.M.Put(Ch.LookPitch, Mathf.Lerp(Mathf.Clamp(pitch, -25f, 40f), -10f, drink));
        g.M.Put(Ch.PupX, Mathf.Clamp((look - yaw) / 20f, -1f, 1f));
    }

    /// Dłoń ustawiona tak, żeby kubeczek stał dnem w foot, przechylony o tilt ku pijącemu.
    static void Hold(Guest g, Vector3 foot, float tilt, float face, float turn)
    {
        var basis = Rot(Vector3.Up, face) * Rot(Vector3.Right, tilt) * Rot(Vector3.Up, turn) * CupHeld.Basis.Inverse();
        var e = basis.GetEuler();
        g.M.HandR(foot - basis * CupHeld.Origin, V(Mathf.RadToDeg(e.X), Mathf.RadToDeg(e.Y), Mathf.RadToDeg(e.Z)), 0.60f);
    }
}
