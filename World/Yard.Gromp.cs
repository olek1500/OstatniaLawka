using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Zakupy w Grompie: gracz odstawia Kukirina, wchodzi do sklepu, wyjmuje z lodówki energola i z nim wychodzi.
public partial class Yard
{
    /// Po tylu sekundach od początku łyku pstryka zawleczka.
    public const float OpenAt = 0.38f;
    const float Hurry = 1.75f, HurryStride = 0.23f, TakeAt = 0.95f, SipFrom = 0.75f, SipTime = 1.35f;
    static readonly Vector3 Off = YardShop.StopAt + V(-0.40f, 0f, 0.02f);          // tu staje, gdy zejdzie z hulajnogi
    static readonly Vector3[] ShopIn = { Off, V(-3.2f, 0f, 44.14f), V(-5.6f, 0f, 44f), V(-7.6f, 0f, 44f) };
    static readonly Vector3[] ShopOut = { V(-7.4f, 0f, 44f), V(-5.6f, 0f, 44f), V(-3.2f, 0f, 44.22f), Off };
    static readonly Vector3 Cold = V(-10.13f, 0.03f, 43.90f), Grab = V(-10.64f, 1.165f, 43.72f);      // przed lodówką i puszka, po którą sięga
    /// Puszka w prawej dłoni: oś wzdłuż kciuka, dno po stronie małego palca.
    static readonly Transform3D CanHeld = new(new Basis(Vector3.Up, Vector3.Left, Vector3.Back), V(0.082f, -0.041f, -0.044f));

    EnergyCan _can = null!, _canOnRide = null!, _canOnShelf = null!;
    Node3D _shelf = null!, _snowfall = null!;
    OmniLight3D _glow = null!;
    Vector3 _meAt;
    float _meYaw, _pace;

    /// Ujęcia: wejście zza ramienia, wnętrze oczami lodówki, wyjście od strony alei.
    public static Vector3 FridgeEye => World(V(-11.17f, 1.44f, 43.98f));
    public static Vector3 FridgeLook => World(V(-10.1f, 1.375f, 43.90f));
    public static Vector3 OutFrom => World(V(0.55f, 1.42f, 45.75f));
    public static Vector3 OutLook => World(V(-6.2f, 1.95f, 44.55f));
    public static Vector3 SipSide => World(V(-0.42f, 1.46f, 45.28f));
    public static Vector3 SipLook => World(Off + V(0f, 1.36f, 0f));

    /// Postój pod sklepem razem z zakupami.
    public bool Shopping => _staged && _act is >= YardAct.Stop and <= YardAct.Gulp;
    /// Ma już energola: w dłoni albo w uchwycie na kierownicy.
    public bool Stocked { get; private set; }
    /// Gdzie jest gracz, gdy zejdzie z hulajnogi, w układzie świata.
    public Vector3 OnFoot => World(_meAt);

    /// Przewinięty łyk kończy się od razu, żeby nie gadał z puszką przy ustach.
    public void Swallow()
    {
        _t = Mathf.Max(_t, SipFrom + SipTime);
        if (_built) _can.Open = true;
    }

    static bool Errand(YardAct act) => act is >= YardAct.Enter and <= YardAct.Gulp;

    void BuildShopping()
    {
        _can = new EnergyCan(_me.GetNode<Node3D>("DlonP"), "Energol");
        _can.Root.Transform = CanHeld;

        // uchwyt na kierownicy, między wyświetlaczem a prawą manetką
        const float x = 0.100f, z = YardProps.Scooter.BarZ - 0.060f, y = YardProps.Scooter.BarY - 0.070f;
        var ring = MeshKit.Mat(new Color("15161a"), 0.6f);
        MeshKit.Add(_ride.Steer, new TorusMesh { InnerRadius = EnergyCan.R, OuterRadius = EnergyCan.R + 0.008f, Rings = 24, RingSegments = 8 }, ring, V(x, y + 0.055f, z));
        MeshKit.Add(_ride.Steer, new CylinderMesh { TopRadius = EnergyCan.R, BottomRadius = EnergyCan.R, Height = 0.006f, RadialSegments = 20, Rings = 1 }, ring, V(x, y - 0.003f, z));
        MeshKit.Box(_ride.Steer, V(0.010f, 0.062f, 0.006f), new Color("15161a"), V(x, y + 0.028f, z + EnergyCan.R + 0.003f));
        _canOnRide = new EnergyCan(_ride.Steer, "EnergolWUchwycie") { Open = true };
        _canOnRide.Root.Position = V(x, y, z);

        // śnieg odbija światło na twarz, gdy gracz stoi plecami do słońca; w środku nic nie pada
        AddChild(_glow = new OmniLight3D { Name = "OdSniegu", Position = V(-0.35f, 1.75f, 45.6f), LightColor = new Color("ffe9cc"), OmniRange = 3.2f, LightEnergy = 0.75f, OmniAttenuation = 0.8f, LightSpecular = 0.1f, ShadowEnabled = false, Visible = false });
        _snowfall = GetNode<Node3D>("Platki");

        // półka lodówki widziana od środka
        _shelf = MeshKit.Pivot(this, V(0f, 0f, 0f), "PolkaLodowki");
        MeshKit.Box(_shelf, V(0.12f, 0.012f, 1.5f), new Color("e9f4fa"), Grab + V(0f, -0.007f, 0.2f));
        for (int i = -2; i <= 4; i++)
        {
            var c = new EnergyCan(_shelf, "Puszka" + i);
            c.Root.Position = Grab + V(i == 0 ? 0f : 0.012f * (i % 2), 0f, i * 0.115f);
            c.Root.RotationDegrees = V(0f, 90f + (i * 37 % 11 - 5) * 3f, 0f);
            if (i == 0) _canOnShelf = c;
        }
    }

    /// Hulajnoga na stopce, a gracz tam, gdzie zaczyna się dany kawałek zakupów.
    void Shopper(YardAct act, bool goesOn)
    {
        _speed = 0f;
        _pos = YardShop.StopAt;
        _yaw = 0f;
        _roll = 0.09f;
        _steer = 0.30f;
        Stocked |= act >= YardAct.Fridge;
        if (_built) _can.Open = false;
        if (goesOn) return;
        _pace = 0f;
        (_meAt, _meYaw) = act switch
        {
            YardAct.Enter => (ShopIn[0], Mathf.DegToRad(38f)),
            YardAct.Fridge => (Cold, 0.5f * Mathf.Pi),
            YardAct.Leave => (ShopOut[0], Heading(ShopOut, 0f)),
            _ => (Off, GulpYaw),
        };
    }

    /// Przodem do kamery, która czeka po drugiej stronie hulajnogi.
    static float GulpYaw => Mathf.Atan2(-(SipSide - World(Off)).X, -(SipSide - World(Off)).Z);

    void Errands(float dt)
    {
        switch (_act)
        {
            case YardAct.Enter or YardAct.Leave:
            {
                var way = _act == YardAct.Enter ? ShopIn : ShopOut;
                float left = Length(way) - _dist;
                _pace = MeshKit.Damp(_pace, _act == YardAct.Leave ? Mathf.Clamp(left * 2.6f, 0.35f, Hurry) : Hurry, 6f, dt);
                _dist += _pace * dt;
                _meAt = Along(way, _dist);
                _meAt.Y = 0.045f * Smooth(-4.8f, -5.4f, _meAt.X) * (1f - 0.4f * Smooth(-6.3f, -6.7f, _meAt.X));      // podest i wycieraczka
                float to = _act == YardAct.Leave && left < 0.7f ? GulpYaw : Heading(way, _dist);
                Turn(to, 6f, dt);
                if (left <= 0.01f) Done = true;
                break;
            }
            case YardAct.Fridge: if (_t >= TakeAt + 0.7f) Done = true; break;
            case YardAct.Gulp:
                _pace = 0f;
                Turn(GulpYaw, 7f, dt);
                if (_t >= SipFrom + SipTime) Done = true;
                break;
        }
    }

    void Turn(float to, float rate, float dt) => _meYaw = MeshKit.Damp(_meYaw, _meYaw + Mathf.Wrap(to - _meYaw, -Mathf.Pi, Mathf.Pi), rate, dt);

    void PoseShopper(StudentModel m, float dt, float syl)
    {
        float c = _time, go = Mathf.Clamp(_pace / Hurry, 0f, 1f);
        m.Transform = new Transform3D(new Basis(Vector3.Up, _meYaw), _meAt);
        m.Gait += Mathf.Tau * _pace * dt / (4f * HurryStride);
        m.Stride = Mathf.Lerp(0.03f, HurryStride, go);
        Hang(m, 0.16f * go);
        m.Put(Ch.Lean, 6f * go);
        m.Put(Ch.Side, 2.2f * Mathf.Sin(m.Gait) * go);
        m.Face(0.2f, syl, 0f, -0.1f, 0.92f);
        bool talks = _mouth > 0f;
        var carry = V(0.185f, 0.985f + 0.010f * go * Mathf.Sin(2f * m.Gait), -0.27f);
        switch (_act)
        {
            case YardAct.Enter:
                m.Put(Ch.LookPitch, -16f * (1f - Smooth(1.6f, 3.4f, _dist)));       // zerka na baner
                break;
            case YardAct.Fridge:
            {
                // wzrok po półce, dłoń po puszkę, a potem z nią przed nos
                float reach = Smooth(0.30f, TakeAt - 0.08f, _t), back = Smooth(TakeAt + 0.06f, TakeAt + 0.55f, _t);
                var shelf = m.Transform.AffineInverse() * Grab;
                HoldCan(m, V(0.24f, 0.86f, -0.24f).Lerp(shelf, reach).Lerp(V(0.150f, 1.235f, -0.33f), back), 0f, 24f * back, Mathf.Lerp(0.15f, 0.62f, Smooth(TakeAt - 0.12f, TakeAt, _t)));
                m.Put(Ch.Lean, 5f + 9f * reach * (1f - back));
                m.Put(Ch.LookPitch, Mathf.Lerp(14f, talks ? 2f : 6f, back));
                m.Put(Ch.LookYaw, Mathf.Lerp(-16f + 16f * Mathf.Sin(3.4f * _t), talks ? 2f : -13f, Mathf.Max(back, 0.5f * reach)));
                m.Face(0.2f + 0.6f * back, syl, 0.5f * back, -0.1f, Mathf.Lerp(0.85f, 1.05f, back));
                break;
            }
            case YardAct.Leave:
                HoldCan(m, carry, 0f, 10f, 0.62f);
                m.Face(0.55f, 0f, 0.2f, -0.1f, 0.92f);
                m.Put(Ch.LookPitch, 2f);
                break;
            case YardAct.Gulp:
            {
                // pstryk, łyk i toast
                float open = Smooth(0f, 0.22f, _t) * (1f - Smooth(OpenAt + 0.08f, OpenAt + 0.34f, _t)), k = (_t - SipFrom) / SipTime;
                float mouth = Smooth(0f, 0.24f, k) * (1f - Smooth(0.78f, 1f, k)), tip = Smooth(0.18f, 0.36f, k) * (1f - Smooth(0.70f, 0.86f, k)), toast = Smooth(1.05f, 1.35f, k);
                float tilt = 66f * tip, sn = Mathf.Sin(Mathf.DegToRad(tilt)), cs = Mathf.Cos(Mathf.DegToRad(tilt));
                var foot = carry.Lerp(V(0.10f, 1.02f, -0.30f), open).Lerp(V(0.190f, 1.115f + 0.012f * Mathf.Sin(c * 5f), -0.30f), toast)
                    .Lerp(m.HeadPoint(V(0f, -0.070f, -0.122f) - V(0f, cs, sn) * EnergyCan.H - V(0f, -sn, cs) * EnergyCan.R * 0.8f), mouth);
                HoldCan(m, foot, tilt, 10f, 0.62f);
                if (open > 0f) m.HandL(V(-0.285f, 0.735f, -0.05f).Lerp(V(0.055f, 1.235f, -0.275f), open), V(-78f, 10f, 0f).Lerp(V(-34f, -58f, 0f), open), 0.45f);
                m.Put(Ch.Lean, -3f * mouth);
                m.Put(Ch.LookPitch, Mathf.Lerp(16f * open, -13f, mouth));
                m.Put(Ch.LookYaw, -5f * open);
                bool swallow = tip > 0.5f;
                m.Face(swallow ? 0f : 0.2f + 0.5f * toast, swallow ? 0.12f : syl, 0.35f * toast, -0.1f, swallow ? 0.12f : Mathf.Lerp(0.92f, 1.22f, toast));
                break;
            }
        }
    }

    /// Dłoń ustawiona tak, żeby puszka stała dnem w foot, przechylona o tilt ku pijącemu.
    static void HoldCan(StudentModel m, Vector3 foot, float tilt, float turn, float fist)
    {
        var basis = new Basis(Vector3.Right, Mathf.DegToRad(tilt)) * new Basis(Vector3.Up, Mathf.DegToRad(turn)) * CanHeld.Basis.Inverse();
        var e = basis.GetEuler();
        m.HandR(foot - basis * CanHeld.Origin, V(Mathf.RadToDeg(e.X), Mathf.RadToDeg(e.Y), Mathf.RadToDeg(e.Z)), fist);
    }

    /// Gdzie widać puszkę: na półce, w dłoni czy w uchwycie. Woła Settle po każdej pozie.
    void ShowCan()
    {
        bool took = _act != YardAct.Fridge || _t >= TakeAt;
        _shelf.Visible = _act == YardAct.Fridge;
        _snowfall.Visible = !_shelf.Visible;
        _glow.Visible = _act is YardAct.Leave or YardAct.Gulp;
        _canOnShelf.Root.Visible = !took;
        _can.Root.Visible = Stocked && took && Errand(_act) && !_eyes;
        _canOnRide.Root.Visible = Stocked && !Errand(_act);
    }

    /// Pstryk: gaz i parę kropel z puszki. Potem zadowolony wydech.
    void Fizz(float dt)
    {
        if (_act != YardAct.Gulp) return;
        if (_t >= OpenAt && _t - dt < OpenAt)
        {
            _can.Open = true;
            var top = _can.Root.GlobalTransform * V(0f, EnergyCan.H, 0.012f) - Layout.YardOrigin;
            for (int i = 0; i < 9; i++) _steam.Emit(top, V(Dice(-0.35f, 0.35f), Dice(0.5f, 1.3f), Dice(-0.35f, 0.35f)), 0.03f, Dice(0.14f, 0.26f), Dice(0.35f, 0.7f), new Color("f2fbe6"), 0.6f);
            for (int i = 0; i < 16; i++) _crumbs.Emit(top, V(Dice(-0.8f, 0.8f), Dice(0.9f, 2.1f), Dice(-0.8f, 0.8f)), Dice(0.006f, 0.013f), 0f, Dice(0.3f, 0.6f), new Color("d9f25a"));
        }
        float after = _t - SipFrom - SipTime;
        if (after is > -0.05f and < 0.35f)
            _steam.Emit(_me.Transform * _me.HeadPoint(V(0f, -0.075f, -0.16f)), _me.Transform.Basis * V(Dice(-0.12f, 0.12f), 0.02f, -0.8f) + V(0f, 0.1f, 0f), 0.05f, 0.30f, 1.0f, new Color("f6f9ff"), 0.22f);
    }
}
