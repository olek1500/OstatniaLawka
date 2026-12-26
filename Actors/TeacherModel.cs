using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Przegubowa sylwetka prowadzącego. Front to lokalne -Z, prawa ręka to +X, stopy na y = 0.
/// Teacher co klatkę: Neutral() -> Goal()/Layer() -> Apply(dt). Goal idzie przez sprężynę (przestrzał), Layer wchodzi wprost.
public partial class TeacherModel : Node3D
{
    public enum Lip { Flat, Smile, Frown, Smirk, Small, Open, Grit }
    /// Typowa postawa przodem do sali.
    public enum Stance { Slouch, Akimbo, Wide, Parade, Loom }
    /// Do czego sięga dłoń, gdy waga IK > 0.
    public enum Hold { World, Hip, Back, Scalp, Specs, Chin }

    /// Kanały pozy: stopnie, a HipX/HipY/Shrug/BrowY w metrach. Wagi i ułamki 0..1.
    public enum Ch
    {
        HipX, HipY, HipRoll, HipYaw, Lean, TorsoRoll, TorsoYaw, Shrug, NeckOut, HeadYaw, HeadPitch, HeadRoll,
        ArmRX, ArmRY, ArmRZ, ElbowR, ArmLX, ArmLY, ArmLZ, ElbowL, IkR, IkL,
        ThighR, KneeR, FootR, ThighL, KneeL, FootL, Crouch, Tip,
        LidU, LidL, BrowY, BrowTilt, BrowAsym, CurlR, CurlL, PointR, Glare, Grow, Count
    }

    /// Proporcje sylwetki (metry, połówki szerokości i głębokości).
    sealed class Figure
    {
        public float H = 1.8f, HeadH = 0.36f, HeadW = 0.15f, HeadD = 0.165f, Neck = 0.08f, NeckR = 0.055f, Torso = 0.54f;
        public float Sx = 0.19f, Cx = 0.165f, Cz = 0.11f, Wx = 0.145f, Wz = 0.105f, Hx = 0.15f, Hz = 0.11f, Belly;
        public float ArmR = 0.048f, LegR = 0.062f, ArmK = 1f, Stoop, Coat = 0.18f, Jaw = 0.4f, Eye = 1f, Ear = 1f;
        public float Step = 24f, Waddle = 1f, Swing = 1f, Lid = 42f, Brow, BrowThick = 0.017f, ArmOut = 7f;
        public Stance Pose = Stance.Slouch;
        public int Tone;
        public Color Iris = new("3a2a1e"), Tie = new("7d5a86"), Shoes = new("2b211b");
    }

    /// Wariant wynika z fryzury, spódnicy i wąsów, nie z nazwiska.
    static Figure FigureFor(TeacherLook k)
    {
        if (k.Skirt) // drobna, wyprostowana, klepsydra
            return new Figure
            {
                H = 1.67f, HeadH = 0.355f, HeadW = 0.15f, HeadD = 0.16f, Neck = 0.095f, NeckR = 0.041f, Torso = 0.47f,
                Sx = 0.168f, Cx = 0.142f, Cz = 0.118f, Wx = 0.104f, Wz = 0.088f, Hx = 0.176f, Hz = 0.142f,
                ArmR = 0.038f, LegR = 0.047f, ArmK = 0.96f, Stoop = -3f, Coat = 0.1f, Jaw = 0.12f, Eye = 1.06f, Ear = 0.8f,
                Step = 17f, Waddle = 1.2f, Swing = 0.7f, Lid = 40f, Brow = 8f, BrowThick = 0.0115f, ArmOut = 9f,
                Pose = Stance.Akimbo, Tone = 0, Iris = new("2f5a4a"), Shoes = new("c8402f"),
            };
        if (k.Style == HairStyle.Wild) // niska beczka na krótkich nogach, rozchełstana marynarka
            return new Figure
            {
                H = 1.68f, HeadH = 0.375f, HeadW = 0.18f, HeadD = 0.18f, Neck = 0.03f, NeckR = 0.078f, Torso = 0.56f,
                Sx = 0.232f, Cx = 0.21f, Cz = 0.17f, Wx = 0.245f, Wz = 0.205f, Hx = 0.215f, Hz = 0.175f, Belly = 0.045f,
                ArmR = 0.058f, LegR = 0.083f, ArmK = 0.9f, Stoop = -2f, Coat = 0.13f, Jaw = 0.95f, Eye = 1.1f, Ear = 1f,
                Step = 21f, Waddle = 2.4f, Swing = 1.1f, Lid = 58f, Brow = -9f, BrowThick = 0.02f, ArmOut = 19f,
                Pose = Stance.Wide, Tone = 1, Iris = new("2c5a78"),
            };
        if (k.Style == HairStyle.Bald) // monolit w długiej marynarce, głowa jak jajo
            return new Figure
            {
                H = 1.99f, HeadH = 0.42f, HeadW = 0.162f, HeadD = 0.18f, Neck = 0.05f, NeckR = 0.078f, Torso = 0.65f,
                Sx = 0.272f, Cx = 0.245f, Cz = 0.165f, Wx = 0.235f, Wz = 0.175f, Hx = 0.225f, Hz = 0.165f, Belly = 0.015f,
                ArmR = 0.063f, LegR = 0.084f, ArmK = 1.04f, Stoop = 8f, Coat = 0.4f, Jaw = 0.55f, Eye = 0.86f, Ear = 1.15f,
                Step = 21f, Waddle = 1.5f, Swing = 0.5f, Lid = 27f, Brow = 13f, BrowThick = 0.024f, ArmOut = 11f,
                Pose = Stance.Loom, Tone = 0, Iris = new("20242c"), Tie = new("b02a22"), Shoes = new("121114"),
            };
        if (k.Moustache) // trójkąt: szerokie bary, wąskie biodra, kwadratowa szczęka
            return new Figure
            {
                H = 1.85f, HeadH = 0.35f, HeadW = 0.158f, HeadD = 0.17f, Neck = 0.06f, NeckR = 0.07f, Torso = 0.56f,
                Sx = 0.262f, Cx = 0.232f, Cz = 0.15f, Wx = 0.152f, Wz = 0.118f, Hx = 0.158f, Hz = 0.122f,
                ArmR = 0.061f, LegR = 0.072f, ArmK = 1f, Stoop = -5f, Coat = 0.16f, Jaw = 1f, Eye = 0.95f, Ear = 0.9f,
                Step = 26f, Waddle = 0.7f, Swing = 1.3f, Lid = 36f, Brow = 9f, BrowThick = 0.022f, ArmOut = 12f,
                Pose = Stance.Parade, Tone = 2, Iris = new("2a1d16"), Tie = new("e0a63a"), Shoes = new("1c1a18"),
            };
        return new Figure // chudy, przygarbiony, długa szyja i ręce
        {
            H = 1.8f, HeadH = 0.36f, HeadW = 0.142f, HeadD = 0.165f, Neck = 0.125f, NeckR = 0.044f, Torso = 0.49f,
            Sx = 0.178f, Cx = 0.158f, Cz = 0.108f, Wx = 0.15f, Wz = 0.108f, Hx = 0.148f, Hz = 0.112f,
            ArmR = 0.043f, LegR = 0.056f, ArmK = 1.12f, Stoop = 15f, Coat = 0.22f, Jaw = 0.15f, Eye = 1.05f, Ear = 1.45f,
            Step = 25f, Waddle = 0.8f, Swing = 0.9f, Lid = 30f, Brow = -7f, BrowThick = 0.017f, ArmOut = 6f,
            Pose = Stance.Slouch, Tone = 0, Shoes = new("4a3022"),
        };
    }

    sealed class Arm
    {
        public float Side;
        public Node3D Clav = null!, Sh = null!, Up = null!, El = null!, Fo = null!, Wr = null!, Thumb = null!;
        public readonly Node3D[] F1 = new Node3D[4], F2 = new Node3D[4];
        public Vector3 ClavPos;
    }

    sealed class Leg
    {
        public float Side;
        public Node3D Th = null!, Kn = null!, An = null!;
        public MeshInstance3D Meat = null!, Flap = null!;    // udo; poła marynarki na udzie (tylko po BuildSeat)
    }

    const float Ankle = 0.075f, WaistUp = 0.05f, ChinDrop = 0.03f, ChalkTipOut = 0.172f, FingerOut = 0.165f;

    // --- wejścia ustawiane przez Teacher ---
    public Vector3 LookAtPoint;                 // świat: tam celują źrenice
    public Vector3 HandR, HandL;                // świat: cele dłoni dla Hold.World
    public Hold HoldR = Hold.World, HoldL = Hold.World;
    public Vector3 PoleR = new(0.8f, -0.55f, 0.35f), PoleL = new(-0.8f, -0.55f, 0.35f); // gdzie wystaje łokieć (układ tułowia)
    public Lip Mouth = Lip.Flat;
    public bool ChalkInHand = true;
    const float DeviceGrip = 0.062f;            // środek garści od nadgarstka
    public bool DeviceInHand;                   // sceny końcowe: urządzenie zamiast kredy
    public bool Papers;                         // plik kartek w lewej ręce

    public bool Calm;                           // błysk szkieł bez żyły na czole i przekrwionych oczu (hospitant)

    // --- strój trenera (WF), domyślnie wyłączony; ustawia go Coach ---
    public bool Tracksuit;                      // przed Construct: dres, czapka, gwizdek i podkładka zamiast marynarki
    public float WhistleUp, Puff;               // 0..1: gwizdek wisi na piersi -> jest w ustach; nadęte policzki
    public float ClipFree;                      // podkładka: 0 = zwisa z lewej dłoni, 1 = ustawiona wg ClipTurn (układ postaci)
    public Quaternion ClipTurn = Quaternion.Identity;
    public Vector3 TwistR, TwistL;              // obrót dłoni w nadgarstku, stopnie
    public Vector3 WhistlePos => _whistle.GlobalPosition;
    /// Świat: środek kartki na podkładce.
    public Vector3 ClipPos => _clip.ToGlobal(new Vector3(0.1f, 0.03f, 0.012f));
    /// Świat: punkt względem oczu (x w prawo, y w górę, z do tyłu).
    public Vector3 AtEyes(float x, float y, float z) => _head.ToGlobal(new Vector3(x, _eyeY + y, _eyeZ + z));

    // --- dane dla Teacher ---
    public Stance Pose => _f.Pose;
    public float StepDeg => _f.Step;
    public float KneeDeg => _k.Skirt ? 30f : 50f;
    public float Waddle => _f.Waddle;
    public float Swing => _f.Swing;
    public float LegLength => _thigh + _shin;
    public float ShoulderY { get; private set; } = 1.4f;
    /// O ile na prawo od osi ciała wygodnie pisać.
    public float ReachX => _f.Sx + 0.14f;
    public Vector3 HeadPos => _head.ToGlobal(new Vector3(0f, _eyeY, -0.03f));
    public float ArmLength => _l1 + _l2;
    /// Gruba sylwetka do trafień: promień tułowia i głowy.
    public float BodyR => Mathf.Max(_f.Sx, _f.Wx) * 0.95f;
    public float HeadR => _f.HeadH * 0.53f;
    /// Czapka opiekuna na Wigilii: węzeł głowy i jej wymiary. Dłonie do noszenia talerzyka i opłatka (świat).
    public Node3D HeadNode => _head;
    public float HeadHigh => _f.HeadH;
    public float HeadWide => _f.HeadW;
    /// Ma na głowie czapkę Mikołaja: włosy pod nią leżą płasko, bez grzywy. Ustawiane przed Construct.
    public bool Hat { get; init; }
    public Vector3 PalmR => _armR.Wr.ToGlobal(new Vector3(0f, -0.075f, 0f));
    public Vector3 PalmL => _armL.Wr.ToGlobal(new Vector3(0f, -0.075f, 0f));
    /// Świat: gdzie na lewym przedramieniu jest zegarek.
    public Vector3 WatchPos => _armL.Fo.ToGlobal(new Vector3(-_f.ArmR, -_l2 + 0.03f, 0f));

    Figure _f = new();
    TeacherLook _k = null!;
    float _thigh, _shin, _l1, _l2, _eyeY, _eyeX, _eyeR, _eyeZ, _browY, _browZ;
    Node3D _hips = null!, _torso = null!, _neck = null!, _head = null!, _chalk = null!, _device = null!, _papers = null!;
    Node3D? _skirt;
    readonly Arm _armR = new() { Side = 1f }, _armL = new() { Side = -1f };
    readonly Leg _legR = new() { Side = 1f }, _legL = new() { Side = -1f };
    Node3D _browR = null!, _browL = null!, _pupR = null!, _pupL = null!;
    Node3D _lidUR = null!, _lidUL = null!, _lidLR = null!, _lidLL = null!;
    readonly Node3D[] _lips = new Node3D[7];
    StandardMaterial3D? _glass;
    readonly List<MeshInstance3D> _panes = new();
    readonly List<Node3D> _capillaries = new();
    Node3D _foreheadVein = null!;
    StandardMaterial3D _blood = null!;
    float _pulse;
    Loft _headLoft = null!;
    Color _skin, _hair;
    readonly Dictionary<Color, StandardMaterial3D> _cloth = new();

    readonly float[] _g = new float[(int)Ch.Count], _a = new float[(int)Ch.Count], _c = new float[(int)Ch.Count];
    readonly float[] _v = new float[(int)Ch.Count], _w = new float[(int)Ch.Count], _z = new float[(int)Ch.Count];
    bool _snap = true;
    readonly Random _vis = new(11);
    float _blinkIn = 1.5f, _blink;

    static float Rad(float deg) => deg * Mathf.Pi / 180f;

    // ------------------------------------------------------------------ poza

    /// Ustawia cel kanału na tę klatkę (wygładzany sprężyną).
    public void Goal(Ch ch, float v) => _g[(int)ch] = v;
    /// Dodaje wartość bez wygładzania, ważną tylko w tej klatce (cykl chodu, drżenie).
    public void Layer(Ch ch, float v) => _a[(int)ch] += v;
    /// Następne Apply przeskoczy od razu do celu (po teleportacji).
    public void Settle() => _snap = true;

    /// Powrót celów do pozycji stojącej. Wołać na początku klatki.
    public void Neutral()
    {
        Array.Clear(_g, 0, _g.Length);
        Array.Clear(_a, 0, _a.Length);
        Goal(Ch.Lean, Mathf.Max(0f, _f.Stoop) * 0.35f + Mathf.Min(0f, _f.Stoop) * 0.6f);
        Goal(Ch.ArmRZ, _f.ArmOut); Goal(Ch.ArmLZ, _f.ArmOut);
        Goal(Ch.ArmRX, 4f); Goal(Ch.ArmLX, 4f);
        Goal(Ch.ElbowR, 16f); Goal(Ch.ElbowL, 16f);
        Goal(Ch.CurlR, 0.42f); Goal(Ch.CurlL, 0.35f);
        Goal(Ch.LidU, _f.Lid); Goal(Ch.LidL, -42f);
        Goal(Ch.BrowTilt, _f.Brow);
        Goal(Ch.Grow, 1f);
        HoldR = Hold.World; HoldL = Hold.World;
        PoleR = new Vector3(0.8f, -0.55f, 0.35f); PoleL = new Vector3(-0.8f, -0.55f, 0.35f);
        Mouth = Lip.Flat;
        ChalkInHand = true;
        DeviceInHand = false;
        Papers = false;
    }

    float V(Ch ch) => _c[(int)ch] + _a[(int)ch];

    public void Apply(float dt)
    {
        Springs(dt);

        float crouch = V(Ch.Crouch), tip = Mathf.Clamp(V(Ch.Tip), 0f, 1f);
        float extR = PoseLeg(_legR, V(Ch.ThighR) + crouch * 48f, V(Ch.KneeR) + crouch * 96f, V(Ch.FootR), tip);
        float extL = PoseLeg(_legL, V(Ch.ThighL) + crouch * 48f, V(Ch.KneeL) + crouch * 96f, V(Ch.FootL), tip);
        // Biodra tak wysoko, żeby niższa stopa stała na podłodze.
        _hips.Position = new Vector3(V(Ch.HipX), Mathf.Max(extR, extL) + Ankle + tip * 0.075f + V(Ch.HipY), 0f);
        _hips.Rotation = new Vector3(0f, Rad(V(Ch.HipYaw)), Rad(V(Ch.HipRoll)));
        if (_skirt != null)
        {
            // dół spódnicy rozszerza się tyle, ile wymaga krok
            float swing = Mathf.Max(Mathf.Abs(V(Ch.ThighR)), Mathf.Abs(V(Ch.ThighL))) + Mathf.Abs(crouch) * 48f;
            float need = _thigh * Mathf.Sin(Rad(Mathf.Min(swing, 80f))) + _f.LegR;
            _skirt.Scale = new Vector3(1f, 1f, Mathf.Clamp(need / (_f.Hz * 0.92f), 1f, 1.7f));
        }

        float lean = V(Ch.Lean), tYaw = V(Ch.TorsoYaw), tRoll = V(Ch.TorsoRoll);
        _torso.Rotation = new Vector3(Rad(-lean), Rad(tYaw), Rad(tRoll));

        float neckF = Mathf.Max(0f, _f.Stoop) * 1.5f + V(Ch.NeckOut);
        float hy = V(Ch.HeadYaw) - tYaw - V(Ch.HipYaw);
        float level = (lean + neckF) * Mathf.Cos(Rad(hy)); // głowa kompensuje pochylenie, żeby patrzeć tam, gdzie trzeba
        _neck.Rotation = new Vector3(Rad(-neckF), Rad(hy * 0.35f), 0f);
        _head.Rotation = new Vector3(Rad(V(Ch.HeadPitch) + level), Rad(hy * 0.65f), Rad(V(Ch.HeadRoll) - tRoll * 0.6f));

        float shrug = V(Ch.Shrug);
        _armR.Clav.Position = _armR.ClavPos + new Vector3(-shrug * 0.25f, shrug, 0f);
        _armL.Clav.Position = _armL.ClavPos + new Vector3(shrug * 0.25f, shrug, 0f);
        float point = Mathf.Clamp(V(Ch.PointR), 0f, 1f);
        PoseArm(_armR, V(Ch.ArmRX), V(Ch.ArmRY), V(Ch.ArmRZ), V(Ch.ElbowR), V(Ch.IkR), Target(HoldR, HandR, 1f), PoleR,
            HoldR == Hold.World ? (DeviceInHand ? DeviceGrip : ChalkInHand ? ChalkTipOut : FingerOut) : HoldR == Hold.Scalp ? 0.13f : 0.07f, V(Ch.CurlR), point);
        PoseArm(_armL, V(Ch.ArmLX), V(Ch.ArmLY), V(Ch.ArmLZ), V(Ch.ElbowL), V(Ch.IkL), Target(HoldL, HandL, -1f), PoleL,
            (HoldL == Hold.Scalp || HoldL == Hold.Specs) ? 0.13f : HoldL == Hold.Chin ? 0.085f : 0.07f, V(Ch.CurlL), 0f);
        _chalk.Visible = ChalkInHand && !DeviceInHand;
        _device.Visible = DeviceInHand;
        if (DeviceInHand)
            _device.GlobalTransform = new Transform3D(GlobalBasis.Orthonormalized(), _armR.Wr.ToGlobal(new Vector3(0f, -DeviceGrip, 0f)));
        _papers.Visible = Papers;
        if (Tracksuit) PoseKit();
        if (Reader) PoseReader();

        PoseFace(dt);
        float grow = Mathf.Max(0.1f, V(Ch.Grow));
        Scale = new Vector3(grow, grow, grow);
    }

    void Springs(float dt)
    {
        if (_snap)
        {
            Array.Copy(_g, _c, _g.Length);
            Array.Clear(_v, 0, _v.Length);
            _snap = false;
            return;
        }
        int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.009f));
        float h = dt / n;
        for (int i = 0; i < _g.Length; i++)
        {
            float c = _c[i], v = _v[i], k = _w[i] * _w[i], d = 2f * _z[i] * _w[i], g = _g[i];
            for (int j = 0; j < n; j++) { v += ((g - c) * k - v * d) * h; c += v * h; }
            _c[i] = c; _v[i] = v;
        }
    }

    float PoseLeg(Leg l, float thigh, float knee, float foot, float tip)
    {
        l.Th.Rotation = new Vector3(Rad(thigh), 0f, Rad(l.Side * 3f));
        l.Kn.Rotation = new Vector3(Rad(-knee), 0f, 0f);
        l.An.Rotation = new Vector3(Rad(knee - thigh + foot - tip * 34f), Rad(-l.Side * 9f), Rad(-l.Side * 3f));
        return _thigh * Mathf.Cos(Rad(thigh)) + _shin * Mathf.Cos(Rad(thigh - knee));
    }

    Vector3 Target(Hold h, Vector3 world, float side) => h switch
    {
        Hold.Hip => _hips.ToGlobal(new Vector3(side * (_f.Hx + 0.045f), 0.075f, -0.035f)),
        Hold.Back => _torso.ToGlobal(new Vector3(side * 0.045f, 0.02f + side * 0.02f, Mathf.Max(_f.Hz, _f.Wz) + 0.075f)),
        Hold.Scalp => _head.ToGlobal(new Vector3(side * _f.HeadW * 0.55f, _f.HeadH * 0.93f, 0.05f)),
        Hold.Specs => _head.ToGlobal(new Vector3(side * (_eyeX + _eyeR * 1.4f), _eyeY - 0.01f, _eyeZ - 0.04f)),
        Hold.Chin => _head.ToGlobal(new Vector3(side * 0.02f, -ChinDrop - 0.004f, -_f.HeadD * 0.6f)),
        _ => world,
    };

    /// Dwukostne IK ze stawem łokciowym i lekkim, kreskówkowym rozciąganiem ręki, gdy cel jest za daleko.
    void PoseArm(Arm a, float x, float y, float z, float elbow, float ik, Vector3 world, Vector3 pole, float tip, float curl, float point)
    {
        Quaternion q = Quaternion.FromEuler(new Vector3(Rad(x), Rad(y * a.Side), Rad(z * a.Side)));
        float el = Rad(elbow), st = 1f, w = Mathf.Clamp(ik, 0f, 1f);
        if (w > 0.001f)
        {
            Vector3 t = a.Clav.ToLocal(world);
            float dist = Mathf.Max(0.05f, t.Length());
            Vector3 dir = t / dist;
            float s = Mathf.Clamp((dist / 0.985f - tip) / (_l1 + _l2), 1f, 1.5f);
            float l1 = _l1 * s, l2 = _l2 * s + tip;
            float d = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f);
            Vector3 p = pole - dir * pole.Dot(dir);
            p = p.LengthSquared() > 1e-5f ? p.Normalized() : dir.Cross(Mathf.Abs(dir.Y) < 0.9f ? Vector3.Up : Vector3.Back).Normalized();
            float ang = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f));
            Vector3 u = dir * Mathf.Cos(ang) + p * Mathf.Sin(ang);
            Vector3 zAx = p * Mathf.Cos(ang) - dir * Mathf.Sin(ang); // prostopadle do u także przy ręce zgiętej do własnej głowy
            Vector3 yAx = -u;
            Vector3 xAx = yAx.Cross(zAx);
            float inner = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f));
            q = q.Slerp(new Basis(xAx, yAx, zAx).GetRotationQuaternion(), w);
            el = Mathf.Lerp(el, Mathf.Pi - inner, w);
            st = Mathf.Lerp(1f, s, w);
        }
        a.Sh.Quaternion = q;
        a.Up.Scale = new Vector3(1f, st, 1f);
        a.El.Position = new Vector3(0f, -_l1 * st, 0f);
        a.El.Rotation = new Vector3(el, 0f, 0f);
        a.Fo.Scale = new Vector3(1f, st, 1f);
        a.Wr.Position = new Vector3(0f, -_l2 * st, 0f);

        for (int i = 0; i < 4; i++)
        {
            float c = i == 0 ? curl * (1f - point) : Mathf.Lerp(curl, 1f, point);
            a.F1[i].Rotation = new Vector3(0f, 0f, -a.Side * Rad(78f * c));
            a.F2[i].Rotation = new Vector3(0f, 0f, -a.Side * Rad(92f * c));
        }
        a.Thumb.Rotation = new Vector3(Rad(34f - 20f * point), 0f, -a.Side * Rad(12f + 45f * Mathf.Max(curl, point)));
    }

    void PoseFace(float dt)
    {
        _blinkIn -= dt;
        if (_blinkIn <= 0f) { _blinkIn = 1.4f + (float)_vis.NextDouble() * 3.4f; _blink = 1f; }
        _blink = Mathf.Max(0f, _blink - dt / 0.15f);
        float g = Mathf.Clamp(V(Ch.Glare), 0f, 1f);
        float b = Mathf.Sin(_blink * Mathf.Pi) * (1f - g);

        Vector3 look = _head.ToLocal(LookAtPoint);
        AimPupil(_pupR, look, 1f);
        AimPupil(_pupL, look, -1f);

        float up = Mathf.Lerp(V(Ch.LidU), -20f, b), lo = Mathf.Lerp(V(Ch.LidL), -18f, b), asym = V(Ch.BrowAsym);
        _lidUR.Rotation = new Vector3(Rad(Mathf.Clamp(up + asym * 14f, -24f, 75f)), 0f, 0f);
        _lidUL.Rotation = new Vector3(Rad(Mathf.Clamp(up - asym * 8f, -24f, 75f)), 0f, 0f);
        _lidLR.Rotation = new Vector3(Rad(lo), 0f, 0f);
        _lidLL.Rotation = new Vector3(Rad(lo), 0f, 0f);

        float by = V(Ch.BrowY), bt = V(Ch.BrowTilt);
        _browR.Position = new Vector3(_eyeX, _browY + by + Mathf.Max(0f, asym) * 0.034f, _browZ);
        _browL.Position = new Vector3(-_eyeX, _browY + by - Mathf.Max(0f, asym) * 0.008f, _browZ);
        _browR.Rotation = new Vector3(0f, Rad(-14f), Rad(bt - asym * 14f));
        _browL.Rotation = new Vector3(0f, Rad(14f), Rad(-bt));

        for (int i = 0; i < _lips.Length; i++) _lips[i].Visible = i == (int)Mouth;

        if (_glass != null)
        {
            foreach (var p in _panes) p.Visible = g > 0.03f;
            _glass.AlbedoColor = new Color(1f, 1f, 1f, g * 0.95f);
        }
        else
        {
            // Bez okularów tęczówka chowa się w białku oka.
            _pupR.Scale = _pupL.Scale = Vector3.One * (1f - 0.18f * g);
        }

        bool angry = g > 0.03f && !Calm;
        foreach (var veins in _capillaries) veins.Visible = angry;
        _foreheadVein.Visible = angry;
        if (!angry) { _pulse = 0f; return; }
        _pulse += dt * 3f * Mathf.Tau;
        float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(_pulse), 4f);
        // Puls delikatnie unosi grzbiet żyły. Brzegi pozostają pod skórą.
        _foreheadVein.Position = Vector3.Back * (_f.HeadH * (0.012f * (1f - g) - 0.0012f * beat * g));
        _blood.AlbedoColor = new Color(0.82f + 0.13f * beat, 0.045f, 0.095f, g);
    }

    void AimPupil(Node3D pivot, Vector3 look, float side)
    {
        Vector3 d = look - new Vector3(side * _eyeX, _eyeY, _eyeZ);
        float flat = Mathf.Sqrt(d.X * d.X + d.Z * d.Z);
        float yaw = Mathf.Clamp(Mathf.Atan2(-d.X, -d.Z), -0.6f, 0.6f);
        float pitch = Mathf.Clamp(Mathf.Atan2(d.Y, Mathf.Max(0.01f, flat)), -0.42f, 0.42f);
        pivot.Rotation = new Vector3(pitch, yaw, 0f);
    }

    // ------------------------------------------------------------------ budowa

    public void Construct(TeacherLook look)
    {
        _k = look;
        _f = Tracksuit ? CoachFigure() : Reader ? ReaderFigure() : FigureFor(look);
        _skin = Palette.Skin[_f.Tone];
        _hair = look.Hair;

        float hipY = _f.H - (_f.HeadH - ChinDrop) - _f.Neck - _f.Torso - WaistUp;
        _thigh = _shin = (hipY - Ankle) * 0.5f;
        _l1 = _f.H * 0.163f * _f.ArmK;
        _l2 = _f.H * 0.147f * _f.ArmK;

        _hips = MeshKit.Pivot(this, new Vector3(0f, hipY, 0f), "Hips");
        _torso = MeshKit.Pivot(_hips, new Vector3(0f, WaistUp, 0f), "Torso");
        float hump = Mathf.Max(0f, _f.Stoop) * 0.0022f;
        _neck = MeshKit.Pivot(_torso, new Vector3(0f, _f.Torso, hump * 0.6f), "Neck");
        _head = MeshKit.Pivot(_neck, new Vector3(0f, _f.Neck, 0f), "Head");

        BuildLegs();
        BuildTorso(hump);
        BuildArm(_armR, hump);
        BuildArm(_armL, hump);
        BuildHead();
        if (Tracksuit) DressCoach();
        if (Reader) DressReader();
        ShoulderY = hipY + WaistUp + _armR.ClavPos.Y;

        for (int i = 0; i < _w.Length; i++) { _w[i] = 13f; _z[i] = 0.68f; }
        void Tune(float w, float z, params Ch[] list) { foreach (var c in list) { _w[(int)c] = w; _z[(int)c] = z; } }
        Tune(24f, 0.7f, Ch.LidU, Ch.LidL, Ch.BrowY, Ch.BrowTilt, Ch.BrowAsym, Ch.CurlR, Ch.CurlL, Ch.PointR, Ch.Glare);
        Tune(15f, 1f, Ch.IkR, Ch.IkL);
        Tune(17f, 0.55f, Ch.Shrug, Ch.HeadRoll, Ch.Grow, Ch.Crouch, Ch.HipY);
        Tune(11f, 0.72f, Ch.Lean, Ch.NeckOut);
        Neutral();
        _snap = true;
    }

    StandardMaterial3D Cloth(Color c)
    {
        if (_cloth.TryGetValue(c, out var m)) return m;
        m = MeshKit.NewMat(c, 0.9f);
        m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _cloth[c] = m;
        return m;
    }

    static MeshInstance3D Put(Node3D parent, Mesh mesh, Material mat, bool shadow = true)
    {
        var mi = MeshKit.Add(parent, mesh, mat, Vector3.Zero);
        return shadow ? mi : Quiet(mi);
    }

    static MeshInstance3D Quiet(MeshInstance3D mi)
    {
        mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return mi;
    }

    void BuildLegs()
    {
        var f = _f;
        Color cloth = _k.Trousers, leg = _k.Skirt ? _k.Trousers.Lerp(_skin, 0.45f) : cloth;
        Put(_hips, Full(new Loft(
            (-0.17f, 0.012f, 0.012f, 0f),
            (-0.14f, f.Hx * 0.6f, f.Hz * 0.75f, 0f),
            (-0.07f, f.Hx, f.Hz, 0f),
            (0.02f, f.Hx, f.Hz, -f.Belly * 0.3f),
            (WaistUp - 0.004f, f.Wx - 0.012f, f.Wz - 0.012f, -f.Belly * 0.7f))), Cloth(cloth));

        foreach (var l in new[] { _legR, _legL })
        {
            l.Th = MeshKit.Pivot(_hips, new Vector3(l.Side * f.Hx * 0.52f, 0f, 0f), l.Side > 0 ? "ThighR" : "ThighL");
            l.Kn = MeshKit.Pivot(l.Th, new Vector3(0f, -_thigh, 0f), "Knee");
            l.An = MeshKit.Pivot(l.Kn, new Vector3(0f, -_shin, 0f), "Ankle");
            float r = f.LegR, hem = _k.Skirt ? r * 0.62f : r * 1.02f;
            l.Meat = Put(l.Th, Full(new Loft((0.03f, r * 1.1f, r * 1.15f, 0f), (-_thigh * 0.3f, r * 1.14f, r * 1.2f, 0f), (-_thigh, r * 0.92f, r * 0.95f, 0f))), Cloth(leg));
            MeshKit.Ball(l.Kn, new Vector3(r * 1.86f, r * 1.9f, r * 1.95f), leg, Vector3.Zero);
            Put(l.Kn, Full(new Loft((0f, r * 0.92f, r * 0.95f, 0f), (-_shin * 0.35f, r * 0.92f, r * 1.02f, r * 0.12f), (-_shin - 0.02f, hem, hem * 1.08f, 0f))), Cloth(leg));

            if (_k.Skirt)
            {
                MeshKit.Ball(l.An, new Vector3(0.075f, 0.062f, 0.2f), f.Shoes, new Vector3(0f, -0.042f, -0.052f), new Vector3(-9f, 0f, 0f));
                MeshKit.Cyl(l.An, 0.017f, 0.012f, 0.06f, f.Shoes, new Vector3(0f, -0.046f, 0.035f), null, 10);
            }
            else
            {
                float k = f.LegR / 0.07f * 0.4f + 0.62f;
                MeshKit.Ball(l.An, new Vector3(0.098f * k, 0.085f, 0.27f * k), f.Shoes, new Vector3(0f, -0.034f, -0.058f));
                MeshKit.Ball(l.An, new Vector3(0.106f * k, 0.03f, 0.282f * k), f.Shoes.Darkened(0.45f), new Vector3(0f, -0.061f, -0.058f));
            }
        }

        if (_k.Skirt)
        {
            Put(_hips, Full(new Loft( // góra spódnicy, nieruchoma, chowa się pod baskinką
                (-0.12f, f.Hx * 0.99f, f.Hz * 0.99f, 0f),
                (-0.04f, f.Hx + 0.004f, f.Hz + 0.004f, 0f),
                (0.02f, f.Hx * 0.95f, f.Hz * 0.94f, 0f),
                (WaistUp + 0.03f, f.Wx + 0.002f, f.Wz + 0.002f, 0f)), 10, 28), Cloth(cloth));
            _skirt = MeshKit.Pivot(_hips, Vector3.Zero, "Skirt");
            var loft = new Loft(
                (-_thigh - 0.05f, f.Hx * 0.89f, f.Hz * 0.94f, 0f),
                (-_thigh * 0.55f, f.Hx * 0.98f, f.Hz * 0.99f, 0f),
                (-0.035f, f.Hx + 0.006f, f.Hz + 0.006f, 0f));
            Put(_skirt, Full(loft, 12, 28), Cloth(cloth));
            Put(_skirt, Shell(loft, 0f, 0.1f, 2, 28, _ => -Mathf.Pi, _ => Mathf.Pi, (_, _) => 0.004f), Cloth(cloth.Darkened(0.25f)));
        }
    }

    void BuildTorso(float hump)
    {
        if (Tracksuit) { BuildTrackTop(); return; }
        var f = _f;
        float t = f.Torso;
        (float y, float x, float z, float o)[] rings =
        {
            (-f.Coat, f.Hx + 0.03f + f.Coat * 0.07f, f.Hz + 0.03f + f.Coat * 0.12f, 0f),
            (-f.Coat * 0.45f, f.Hx + 0.022f, f.Hz + 0.024f, -f.Belly * 0.35f),
            (0.12f * t, f.Wx + 0.016f, f.Wz + 0.016f, -f.Belly),
            (0.38f * t, Mathf.Lerp(f.Wx, f.Cx, 0.55f) + 0.01f, Mathf.Lerp(f.Wz, f.Cz, 0.5f) + 0.01f, -f.Belly * 0.6f),
            (0.64f * t, f.Cx, f.Cz, hump * 0.5f),
            (0.85f * t, f.Sx * 0.99f, f.Cz * 0.92f, hump),
            (0.955f * t, f.Sx * 0.74f, f.Cz * 0.7f, hump),
            (1.04f * t, f.NeckR + 0.02f, f.NeckR + 0.022f, hump * 0.6f),
        };
        var coat = new Loft(rings);
        var inner = new (float y, float x, float z, float o)[rings.Length];
        for (int i = 0; i < rings.Length; i++) inner[i] = (rings[i].y, rings[i].x - 0.013f, rings[i].z - 0.013f, rings[i].o);
        var shirt = new Loft(inner);

        bool open = _k.Style == HairStyle.Wild; // rozpięta, widać brzuch i szelki
        float button = (_k.Skirt ? 0.26f : 0.16f) * t;
        Func<float, float> gap = open
            ? y => Pw(y, (-f.Coat, 0.75f), (0.12f * t, 0.6f), (0.6f * t, 0.5f), (0.86f * t, 0.52f), (0.965f * t, 0.8f), (1.04f * t, 1.15f))
            : y => Pw(y, (-f.Coat, 0.34f), (-0.03f, 0.03f), (button, 0.015f), (0.55f * t, 0.27f), (0.86f * t, 0.42f), (0.965f * t, 0.78f), (1.04f * t, 1.15f));

        Put(_torso, Shell(shirt, shirt.TAt(-0.03f), shirt.Last, 18, 28, _ => -Mathf.Pi, _ => Mathf.Pi), Cloth(_k.Shirt));
        _coat = Put(_torso, Shell(coat, 0f, coat.Last, 24, 34, gap, y => Mathf.Tau - gap(y)), Cloth(_k.Jacket));
        _coatLoft = coat;
        _coatGap = gap;

        bool dark = _k.Jacket.R + _k.Jacket.G + _k.Jacket.B < 0.6f;
        Color lapel = dark ? _k.Jacket.Lightened(0.13f) : _k.Jacket.Darkened(0.2f);
        Func<float, float> wide = y => Pw(y, (button, 0.01f), (0.45f * t, 0.24f), (0.8f * t, 0.36f), (0.9f * t, 0.3f), (1.04f * t, 0.5f));
        float l0 = coat.TAt(open ? 0.3f * t : button), l1 = coat.Last;
        Put(_torso, Shell(coat, l0, l1, 14, 5, gap, y => gap(y) + wide(y), (_, _) => 0.008f), Cloth(lapel), false);
        Put(_torso, Shell(coat, l0, l1, 14, 5, y => -gap(y) - wide(y), y => -gap(y), (_, _) => 0.008f), Cloth(lapel), false);

        // Kołnierzyk
        float neckTop = 1.02f * t;
        MeshKit.Cyl(_torso, f.NeckR + 0.01f, f.NeckR + 0.02f, 0.045f, _k.Shirt, new Vector3(0f, neckTop + 0.008f, hump * 0.6f), null, 20);
        foreach (float s in new[] { -1f, 1f })
            Quiet(MeshKit.Box(_torso, new Vector3(0.05f, 0.042f, 0.012f), _k.Shirt.Lightened(0.15f),
                new Vector3(s * (f.NeckR * 0.5f + 0.008f), neckTop - 0.012f, hump * 0.6f - f.NeckR - 0.024f), new Vector3(24f, s * -20f, s * 24f)));

        if (_k.Tie)
        {
            Func<float, float> tie = y => Pw(y, (0.17f * t, 0.004f), (0.23f * t, 0.036f), (0.5f * t, 0.029f), (0.9f * t, 0.017f), (0.93f * t, 0.027f), (0.985f * t, 0.031f));
            Func<float, float> half = y => tie(y) / Mathf.Max(0.03f, shirt.At(shirt.TAt(y)).x);
            Put(_torso, Shell(shirt, shirt.TAt(0.17f * t), shirt.TAt(0.985f * t), 20, 4, y => -half(y), half, (y, _) => y > 0.92f * t ? 0.014f : 0.007f), Cloth(f.Tie), false);
        }
        if (_k.Tie && !_k.Moustache) // kamizelka z dzianiny i łaty na łokciach (BuildArm)
            Put(_torso, Shell(shirt, shirt.TAt(-0.02f), shirt.TAt(0.6f * t), 10, 12, _ => -0.6f, _ => 0.6f, (_, _) => 0.0095f), Cloth(new Color("c39a4a")), false);
        if (open)
        {
            foreach (float s in new[] { -1f, 1f })
                Put(_torso, Shell(shirt, shirt.TAt(-0.02f), shirt.TAt(0.94f * t), 14, 2, _ => s * 0.36f - 0.07f, _ => s * 0.36f + 0.07f, (_, _) => 0.007f), Cloth(new Color("e0a63a")), false);
            var pocket = coat.P(coat.TAt(0.68f * t), -0.95f);
            MeshKit.Box(_torso, new Vector3(0.012f, 0.07f, 0.012f), Palette.Red, pocket + new Vector3(-0.012f, 0.02f, -0.006f), new Vector3(0f, 0f, 6f));
            MeshKit.Box(_torso, new Vector3(0.012f, 0.06f, 0.012f), new Color("3d6f8e"), pocket + new Vector3(0.008f, 0.018f, -0.01f), new Vector3(0f, 0f, -5f));
        }
        else
        {
            int rows = _k.Moustache && !_k.Skirt ? 2 : 1; // dwurzędówka dla wąsatych
            for (int i = 0; i < 2; i++)
                foreach (float s in rows == 2 ? new[] { -1f, 1f } : new[] { 0f })
                    Quiet(MeshKit.Ball(_torso, new Vector3(0.022f, 0.022f, 0.012f), lapel.Darkened(0.35f),
                        coat.P(coat.TAt(button - i * 0.1f * t), s * 0.3f + 0.06f) + new Vector3(0f, 0f, -0.004f)));
        }
        if (_k.Skirt)
        {
            Quiet(MeshKit.Ball(_torso, new Vector3(0.036f, 0.036f, 0.018f), Palette.Red, coat.P(coat.TAt(0.74f * t), 0.78f) + new Vector3(0f, 0f, -0.012f)));
            for (int i = 0; i < 9; i++) // perły
            {
                float a = Mathf.Lerp(-0.78f, 0.78f, i / 8f), drop = Mathf.Cos(a) * 0.045f;
                Quiet(MeshKit.Ball(_torso, Vector3.One * 0.017f, Palette.Paper, shirt.P(shirt.TAt(0.985f * t - drop), a) + new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)) * 0.01f));
            }
        }
        else if (_k.Moustache && _k.Style != HairStyle.Bald) // poszetka
            Quiet(MeshKit.Box(_torso, new Vector3(0.055f, 0.03f, 0.01f), f.Tie, coat.P(coat.TAt(0.7f * t), -0.85f) + new Vector3(0f, 0f, -0.006f), new Vector3(0f, 32f, 8f)));

        MeshKit.Cyl(_neck, f.NeckR * 0.97f, f.NeckR * 1.08f, f.Neck + 0.1f, _skin.Darkened(0.05f), new Vector3(0f, f.Neck * 0.5f - 0.01f, 0f), null, 20);
    }

    void BuildArm(Arm a, float hump)
    {
        var f = _f;
        float r = f.ArmR;
        Color sleeve = _k.Jacket;
        a.ClavPos = new Vector3(a.Side * (f.Sx - r * 0.3f), f.Torso * 0.88f - r * 0.75f, hump);
        a.Clav = MeshKit.Pivot(_torso, a.ClavPos, a.Side > 0 ? "ClavR" : "ClavL");
        a.Sh = MeshKit.Pivot(a.Clav, Vector3.Zero, "Shoulder");
        a.Up = MeshKit.Pivot(a.Sh, Vector3.Zero, "Upper");
        a.El = MeshKit.Pivot(a.Sh, new Vector3(0f, -_l1, 0f), "Elbow");
        a.Fo = MeshKit.Pivot(a.El, Vector3.Zero, "Fore");
        a.Wr = MeshKit.Pivot(a.El, new Vector3(0f, -_l2, 0f), "Wrist");

        MeshKit.Ball(a.Clav, new Vector3(r * 2.45f, r * 2.4f, r * 2.45f), sleeve, new Vector3(-a.Side * r * 0.12f, 0f, 0f));
        Put(a.Up, Full(new Loft((0.01f, r * 1.16f, r * 1.16f, 0f), (-_l1 * 0.4f, r * 1.1f, r * 1.12f, 0f), (-_l1, r * 0.97f, r * 0.97f, 0f)), 6, 16), Cloth(sleeve));
        MeshKit.Ball(a.El, Vector3.One * r * 1.98f, sleeve, Vector3.Zero);
        Put(a.Fo, Full(new Loft((0f, r * 0.97f, r * 0.97f, 0f), (-_l2 * 0.45f, r * 0.98f, r * 0.98f, 0f), (-_l2 + 0.018f, r * 0.86f, r * 0.86f, 0f)), 6, 16), Cloth(sleeve));
        MeshKit.Cyl(a.Fo, r * 0.76f, r * 0.76f, 0.036f, _k.Shirt, new Vector3(0f, -_l2 + 0.008f, 0f), null, 16);
        if (_k.Tie && !_k.Moustache)
            MeshKit.Ball(a.El, new Vector3(r * 1.5f, r * 2.1f, r * 1.2f), sleeve.Darkened(0.42f), new Vector3(0f, 0f, r * 0.55f));

        // Dłoń: palce w dół, wnętrze do środka, kciuk do przodu.
        float k = 0.82f + r * 3.4f;
        MeshKit.Ball(a.Wr, new Vector3(0.048f, 0.1f, 0.082f) * k, _skin, new Vector3(0f, -0.042f, 0f));
        for (int i = 0; i < 4; i++)
        {
            float fr = 0.0118f * k, len = (i == 1 ? 0.041f : i == 3 ? 0.03f : 0.037f) * k;
            a.F1[i] = MeshKit.Pivot(a.Wr, new Vector3(0f, -0.078f * k, (-0.029f + i * 0.0195f) * k), "Finger");
            MeshKit.Capsule(a.F1[i], fr, len + fr * 2f, _skin, new Vector3(0f, -len * 0.5f, 0f));
            a.F2[i] = MeshKit.Pivot(a.F1[i], new Vector3(0f, -len, 0f), "Tip");
            MeshKit.Capsule(a.F2[i], fr * 0.93f, len + fr * 1.8f, _skin, new Vector3(0f, -len * 0.5f, 0f));
        }
        a.Thumb = MeshKit.Pivot(a.Wr, new Vector3(-a.Side * 0.006f, -0.028f * k, -0.032f * k), "Thumb");
        MeshKit.Capsule(a.Thumb, 0.0135f * k, 0.064f * k, _skin, new Vector3(0f, -0.028f * k, 0f));

        if (a.Side > 0)
        {
            _chalk = MeshKit.Pivot(a.Wr, new Vector3(-0.01f, 0f, -0.018f * k), "Chalk");
            Quiet(MeshKit.Cyl(_chalk, 0.0085f, 0.0085f, 0.075f, Tracksuit ? new Color("e8b23a") : Palette.Chalk, new Vector3(0f, -ChalkTipOut + 0.0375f, 0f), null, 10));
            _device = MeshKit.Pivot(a.Wr, Vector3.Zero, "Urzadzenie");      // stoi pionowo w garści, patrz PoseDevice
            _device.Visible = false;
            Quiet(MeshKit.Box(_device, new Vector3(0.044f, 0.125f, 0.026f), new Color("d9b45a"), new Vector3(0f, 0.005f, 0f)));
            Quiet(MeshKit.Box(_device, new Vector3(0.024f, 0.034f, 0.015f), Palette.VapeTip, new Vector3(0f, 0.083f, 0f)));
            for (int s = -1; s <= 1; s += 2)
                Quiet(MeshKit.Add(_device, new BoxMesh { Size = new Vector3(0.010f, 0.034f, 0.003f) }, MeshKit.Mat(Palette.VapeLed, 0.5f, 0f, 1.6f), new Vector3(0f, 0.038f, 0.0135f * s)));
        }
        else
        {
            // zegarek na mankiecie i plik kartek, widoczny tylko na kartkówce
            Quiet(MeshKit.Cyl(a.Fo, r * 0.93f, r * 0.93f, 0.017f, new Color("3a2a20"), new Vector3(0f, -_l2 + 0.03f, 0f), null, 18));
            Quiet(MeshKit.Cyl(a.Fo, 0.019f, 0.019f, 0.012f, new Color("d9b45a"), new Vector3(a.Side * r * 0.95f, -_l2 + 0.03f, 0f), new Vector3(0f, 0f, 90f), 18));
            Quiet(MeshKit.Cyl(a.Fo, 0.0155f, 0.0155f, 0.0145f, Palette.Paper, new Vector3(a.Side * r * 0.95f, -_l2 + 0.03f, 0f), new Vector3(0f, 0f, 90f), 18));
            _papers = MeshKit.Pivot(a.Wr, new Vector3(-a.Side * 0.037f * k, -0.105f * k, 0f), "Papers");
            MeshKit.Box(_papers, new Vector3(0.016f, 0.2f, 0.145f), Palette.Paper, Vector3.Zero);
            Quiet(MeshKit.Box(_papers, new Vector3(0.004f, 0.2f, 0.145f), Palette.Paper.Darkened(0.12f), new Vector3(-a.Side * 0.01f, 0.004f, 0.006f), new Vector3(4f, 0f, 0f)));
            _papers.Visible = false;
        }
    }

    // ------------------------------------------------------------------ siedzenie (hospitant)

    MeshInstance3D _coat = null!;
    MeshInstance3D? _coatSit;
    Loft _coatLoft = null!;
    Func<float, float> _coatGap = null!;

    /// Do rekwizytów noszonych przy ciele, np. teczki pod pachą.
    public Node3D Torso => _torso;

    /// Raz, po Construct: druga marynarka do siedzenia (rozchylona nad udami), poły na udach i długopis zamiast kredy.
    public void BuildSeat()
    {
        float Front(float y) => Mathf.Max(_coatGap(y), Pw(y, (-0.135f, 1.45f), (-0.08f, 1.15f), (-0.045f, 0f)));
        _coatSit = Put(_torso, Shell(_coatLoft, _coatLoft.TAt(-0.135f), _coatLoft.Last, 24, 34, Front, y => Mathf.Tau - Front(y)), Cloth(_k.Jacket));
        _coatSit.Visible = false;
        float r = _f.LegR;
        var flap = new Loft((-_thigh * 0.66f, r * 1.2f, r * 0.98f, 0f), (-_thigh * 0.3f, r * 1.3f, r * 1.08f, 0f), (0.03f, r * 1.3f, r * 1.08f, 0f));
        foreach (var l in new[] { _legR, _legL })
        {
            bool right = l.Side > 0f;
            l.Flap = Put(l.Th, Shell(flap, 0f, flap.Last, 8, 16, _ => right ? -0.75f : -2.1f, _ => right ? 2.1f : 0.75f), Cloth(_k.Jacket));
            l.Flap.Visible = false;
        }
        _chalk.GetChild<MeshInstance3D>(0).Visible = false;
        Quiet(MeshKit.Cyl(_chalk, 0.0065f, 0.0065f, 0.125f, new Color("7a1f1a"), new Vector3(0f, -ChalkTipOut + 0.078f, 0f), null, 10));
        Quiet(MeshKit.Cyl(_chalk, 0.0055f, 0.0012f, 0.016f, new Color("d9b45a"), new Vector3(0f, -ChalkTipOut + 0.008f, 0f), null, 10));
    }

    /// Przełącza strój między staniem a siedzeniem. Bez BuildSeat nic nie robi.
    public void Sit(bool on)
    {
        if (_coatSit == null || _coatSit.Visible == on) return;
        _coatSit.Visible = on;
        _coat.Visible = !on;
        foreach (var l in new[] { _legR, _legL })
        {
            l.Flap.Visible = on;
            l.Meat.Scale = on ? new Vector3(1.06f, 1f, 0.8f) : Vector3.One;   // uda spłaszczone na siedzisku
        }
    }

    // ------------------------------------------------------------------ głowa

    float Yv(float v) => v * _f.HeadH - ChinDrop;
    float Vy(float y) => (y + ChinDrop) / _f.HeadH;

    /// z powierzchni twarzy w punkcie (x, y).
    float FaceZ(float x, float y)
    {
        var r = _headLoft.At(_headLoft.TAt(y));
        float s = Mathf.Clamp(x / r.x, -0.98f, 0.98f);
        return r.o - r.z * Mathf.Sqrt(1f - s * s);
    }

    void BuildHead()
    {
        var f = _f;
        float w = f.HeadW, d = f.HeadD, j = f.Jaw, o = -0.018f;
        float taper = _k.Style == HairStyle.Bald ? 0.93f : 1f; // jajowata czaszka
        _headLoft = new Loft(
            (Yv(0f), w * 0.04f, d * 0.04f, o - d * 0.3f),
            (Yv(0.03f), w * (0.32f + 0.3f * j), d * 0.38f, o - d * 0.31f),
            (Yv(0.12f), w * (0.6f + 0.27f * j), d * 0.7f, o - d * 0.17f),
            (Yv(0.28f), w * (0.87f + 0.11f * j), d * 0.9f, o - d * 0.05f),
            (Yv(0.48f), w, d, o),
            (Yv(0.68f), w * 0.99f * taper, d * 1.02f, o + d * 0.04f),
            (Yv(0.85f), w * 0.8f * taper, d * 0.85f, o + d * 0.06f),
            (Yv(0.955f), w * 0.48f, d * 0.52f, o + d * 0.06f),
            (Yv(1f), w * 0.03f, d * 0.03f, o + d * 0.06f));
        var skinMat = MeshKit.Mat(_skin, _k.Style == HairStyle.Bald ? 0.38f : 0.75f);
        Put(_head, Full(_headLoft, 26, 32), skinMat);

        _eyeY = Yv(0.515f);
        _eyeR = 0.0535f * f.Eye;
        _eyeX = Mathf.Max(w * 0.44f, _eyeR + 0.007f);
        _eyeZ = FaceZ(_eyeX, _eyeY) + _eyeR * 0.32f;
        _blood = MeshKit.NewMat(new Color("d10b18ee"));
        _blood.RenderPriority = 1; // po przezroczystym błysku szkieł
        BuildForeheadVein(skinMat);
        _pupR = BuildEye(1f, out _lidUR, out _lidLR);
        _pupL = BuildEye(-1f, out _lidUL, out _lidLL);

        _browY = _eyeY + _eyeR * 1.32f + f.BrowThick * 0.6f;
        _browZ = FaceZ(_eyeX, _browY) - 0.012f;
        _browR = BuildBrow(1f);
        _browL = BuildBrow(-1f);

        BuildNoseEars();
        BuildMouths();
        if (_k.Glasses) BuildGlasses();
        if (_k.Moustache) BuildMoustache();
        if (Tracksuit) { BuildCap(); return; }
        if (Hat) { HairFlat(); return; }
        switch (_k.Style)
        {
            case HairStyle.Bald: HairBald(); break;
            case HairStyle.Bun: HairBun(); break;
            case HairStyle.Wild: HairWild(); break;
            default: if (_k.Moustache) HairThick(); else HairCombOver(); break;
        }
    }

    Node3D BuildEye(float side, out Node3D lidU, out Node3D lidL)
    {
        float r = _eyeR;
        var eye = MeshKit.Pivot(_head, new Vector3(side * _eyeX, _eyeY, _eyeZ), side > 0 ? "EyeR" : "EyeL");
        if (!_k.Glasses) BuildCapillaries(eye, side, r);
        Quiet(MeshKit.Add(eye, new SphereMesh { Radius = r, Height = r * 2f, RadialSegments = 24, Rings = 12 }, MeshKit.Mat(new Color("fbf8f0"), 0.35f), Vector3.Zero));
        var pup = MeshKit.Pivot(eye, Vector3.Zero, "Pupil");
        Quiet(MeshKit.Ball(pup, new Vector3(r * 1.08f, r * 1.08f, r * 0.64f), _f.Iris, new Vector3(0f, 0f, -r * 0.72f)));
        Quiet(MeshKit.Ball(pup, new Vector3(r * 0.74f, r * 0.74f, r * 0.5f), new Color("0c0b0d"), new Vector3(0f, 0f, -r * 0.82f)));
        Quiet(MeshKit.Ball(pup, Vector3.One * r * 0.24f, Colors.White, new Vector3(r * 0.22f, r * 0.24f, -r * 0.96f)));

        // Powieki to półkule: obrót X w stopniach = wysokość krawędzi powieki.
        var dome = Full(new Loft((0f, 1f, 1f, 0f), (0.38f, 0.925f, 0.925f, 0f), (0.71f, 0.704f, 0.704f, 0f), (0.925f, 0.38f, 0.38f, 0f), (1f, 0.02f, 0.02f, 0f)), 10, 24);
        var mat = Cloth(_skin.Darkened(0.09f));
        lidU = MeshKit.Pivot(eye, Vector3.Zero, "LidU");
        Put(lidU, dome, mat, false).Scale = Vector3.One * r * 1.12f;
        lidL = MeshKit.Pivot(eye, Vector3.Zero, "LidL");
        var low = Put(lidL, dome, mat, false);
        low.RotationDegrees = new Vector3(180f, 0f, 0f);
        low.Scale = Vector3.One * r * 1.1f;
        return pup;
    }

    Node3D BuildBrow(float side)
    {
        var p = MeshKit.Pivot(_head, new Vector3(side * _eyeX, _browY, _browZ), side > 0 ? "BrowR" : "BrowL");
        float len = _f.HeadW * 0.4f, th = _f.BrowThick;
        var pts = new Vector3[7];
        for (int i = 0; i < pts.Length; i++)
        {
            float s = Mathf.Lerp(-1f, 1f, i / 6f); // -1 = przy nosie
            pts[i] = new Vector3(side * s * len, th * 0.5f * (1f - s * s) - (s > 0f ? s * s * th * 0.5f : 0f), s * s * 0.01f);
        }
        Color c = _hair.R + _hair.G + _hair.B > 1.6f ? _hair.Darkened(_k.Style == HairStyle.Bald ? 0.3f : 0.52f) : _hair.Darkened(0.2f);
        bool bushy = _k.Moustache;
        Quiet(Put(p, Tube(pts, s => th * (bushy ? 1f : 1.05f - 0.55f * s) * Round(s, 0.16f), 10), MeshKit.Mat(c)));
        return p;
    }

    void BuildNoseEars()
    {
        var f = _f;
        float w = f.HeadW, y = Yv(0.36f), z = FaceZ(0f, y);
        Color tip = _skin.Lerp(new Color("d0604a"), _k.Style == HairStyle.Wild ? 0.42f : 0.16f);
        if (_k.Style == HairStyle.Wild) // kartofel i rumieńce
        {
            MeshKit.Ball(_head, new Vector3(0.082f, 0.072f, 0.082f), tip, new Vector3(0f, y, z - 0.026f));
            foreach (float s in new[] { -1f, 1f })
                Quiet(MeshKit.Ball(_head, new Vector3(0.07f, 0.055f, 0.03f), _skin.Lerp(new Color("d0604a"), 0.3f), new Vector3(s * w * 0.62f, Yv(0.29f), FaceZ(w * 0.62f, Yv(0.29f)) + 0.006f), new Vector3(0f, s * -38f, 0f)));
        }
        else if (_k.Skirt)
        {
            MeshKit.Ball(_head, new Vector3(0.036f, 0.062f, 0.055f), tip, new Vector3(0f, y + 0.004f, z - 0.012f), new Vector3(-14f, 0f, 0f));
        }
        else
        {
            bool hook = _k.Style == HairStyle.Bald;
            float len = hook ? 0.062f : _k.Moustache ? 0.045f : 0.078f, th = hook ? 0.021f : _k.Moustache ? 0.022f : 0.0155f;
            float top = Yv(0.52f), tipY = Yv(_k.Moustache ? 0.335f : 0.325f);
            var pts = new[]
            {
                new Vector3(0f, top, FaceZ(0f, top) + 0.008f),
                new Vector3(0f, Mathf.Lerp(top, tipY, 0.45f), FaceZ(0f, Yv(0.43f)) - len * (hook ? 0.72f : 0.42f)),
                new Vector3(0f, tipY + 0.008f, z - len),
                new Vector3(0f, tipY - 0.004f, z - len * 0.45f),
                new Vector3(0f, tipY, z + 0.012f),
            };
            Put(_head, Tube(pts, s => th * (0.6f + 0.55f * Mathf.Sin(Mathf.Clamp(s, 0f, 1f) * 2.6f)), 12), MeshKit.Mat(_skin.Lerp(tip, 0.6f), 0.7f));
        }

        float ey = Yv(0.455f), ex = _headLoft.At(_headLoft.TAt(ey)).x;
        foreach (float s in new[] { -1f, 1f })
        {
            MeshKit.Ball(_head, new Vector3(0.034f, 0.088f, 0.058f) * f.Ear, _skin.Darkened(0.04f), new Vector3(s * (ex + 0.006f * f.Ear), ey, 0.004f), new Vector3(0f, s * -24f, s * -10f));
            if (_k.Skirt) Quiet(MeshKit.Ball(_head, Vector3.One * 0.021f, Palette.Paper, new Vector3(s * (ex + 0.012f), ey - 0.045f, -0.004f)));
        }
    }

    void BuildMouths()
    {
        float my = Yv(_k.Moustache ? 0.128f : 0.17f), mw = _f.HeadW * (_k.Skirt ? 0.36f : 0.46f);
        Color line = _k.Skirt ? new Color("a8323a") : new Color("5e2c26"), dark = new Color("2a1214");
        float th = _k.Skirt ? 0.0095f : 0.0078f;
        for (int i = 0; i < _lips.Length; i++) _lips[i] = MeshKit.Pivot(_head, Vector3.Zero, ((Lip)i).ToString());

        void Line(Lip kind, Func<float, float> dy, float wide)
        {
            var pts = new Vector3[9];
            for (int i = 0; i < pts.Length; i++)
            {
                float s = Mathf.Lerp(-1f, 1f, i / 8f), x = s * mw * wide, y = my + dy(s);
                pts[i] = new Vector3(x, y, FaceZ(x, y) - 0.003f);
            }
            Put(_lips[(int)kind], Tube(pts, s => th * Round(s, 0.12f), 8), MeshKit.Mat(line), false);
        }

        Line(Lip.Flat, _ => 0f, 0.85f);
        Line(Lip.Smile, s => 0.026f * s * s - 0.01f, 1.08f);
        Line(Lip.Frown, s => 0.014f - 0.03f * s * s, 0.95f);
        Line(Lip.Smirk, s => s > 0f ? 0.027f * s * s : 0.003f * s, 0.95f);

        float z = FaceZ(0f, my);
        var small = _lips[(int)Lip.Small];
        Quiet(MeshKit.Ball(small, new Vector3(0.052f, 0.05f, 0.03f), line, new Vector3(0f, my, z)));
        Quiet(MeshKit.Ball(small, new Vector3(0.036f, 0.034f, 0.032f), dark, new Vector3(0f, my, z - 0.003f)));

        var open = _lips[(int)Lip.Open];
        float oy = my - 0.004f;
        Quiet(MeshKit.Ball(open, new Vector3(mw * 1.62f, 0.088f, 0.046f), line, new Vector3(0f, oy, z + 0.004f)));
        Quiet(MeshKit.Ball(open, new Vector3(mw * 1.44f, 0.073f, 0.05f), dark, new Vector3(0f, oy, z + 0.001f)));
        Quiet(MeshKit.Box(open, new Vector3(mw * 0.86f, 0.015f, 0.012f), Palette.Paper, new Vector3(0f, oy + 0.023f, z - 0.017f)));
        Quiet(MeshKit.Ball(open, new Vector3(mw * 0.8f, 0.026f, 0.024f), new Color("c0504a"), new Vector3(0f, oy - 0.02f, z - 0.013f)));

        var grit = _lips[(int)Lip.Grit];
        Quiet(MeshKit.Ball(grit, new Vector3(mw * 1.95f, 0.062f, 0.05f), line, new Vector3(0f, my, z + 0.008f)));
        Quiet(MeshKit.Box(grit, new Vector3(mw * 1.26f, 0.032f, 0.012f), Palette.Paper, new Vector3(0f, my, z - 0.014f)));
        Quiet(MeshKit.Box(grit, new Vector3(mw * 1.26f, 0.0035f, 0.0135f), dark, new Vector3(0f, my, z - 0.014f)));
        for (int i = -1; i <= 1; i++)
            Quiet(MeshKit.Box(grit, new Vector3(0.0032f, 0.032f, 0.0135f), dark, new Vector3(i * mw * 0.32f, my, z - 0.014f)));
        for (int i = 0; i < _lips.Length; i++) _lips[i].Visible = i == 0;
    }

    // Rozgałęzienia przy krawędzi błysku. Środek pozostaje biały.
    void BuildCapillaries(Node3D parent, float side, float radius)
    {
        var root = MeshKit.Pivot(parent, Vector3.Zero, "Capillaries");
        root.RotationDegrees = new Vector3(0f, 0f, side > 0f ? 8f : 0f);
        root.Visible = false;
        _capillaries.Add(root);
        Vector3 Point(float x, float y)
        {
            float z = _k.Glasses ? -0.003f : -radius * Mathf.Sqrt(1f - x * x - y * y);
            return new Vector3(side * x * radius, y * radius, z);
        }
        void Vessel(float width, params Vector3[] path)
            => Put(root, Tube(path, t => radius * width * (1f - 0.9f * t), 6), _blood, false);

        Vessel(0.063f, Point(0.96f, 0.12f), Point(0.79f, 0.06f), Point(0.66f, 0.17f), Point(0.43f, 0.09f));
        Vessel(0.041f, Point(0.79f, 0.06f), Point(0.72f, -0.13f), Point(0.55f, -0.21f));
        Vessel(0.052f, Point(-0.94f, -0.15f), Point(-0.78f, -0.04f), Point(-0.61f, -0.09f), Point(-0.48f, 0.05f));
        Vessel(0.035f, Point(-0.78f, -0.04f), Point(-0.74f, 0.13f), Point(-0.6f, 0.22f));
        Vessel(0.05f, Point(0.51f, -0.78f), Point(0.42f, -0.59f), Point(0.28f, -0.55f), Point(0.21f, -0.37f));
        Vessel(0.045f, Point(-0.32f, 0.87f), Point(-0.22f, 0.7f), Point(-0.28f, 0.58f), Point(-0.18f, 0.44f));
    }

    void BuildForeheadVein(StandardMaterial3D tissue)
    {
        _foreheadVein = MeshKit.Pivot(_head, Vector3.Zero, "ForeheadVein");
        _foreheadVein.Visible = false;
        float radius = _f.HeadH * 0.013f;

        Vector3 Point(float u, float v)
        {
            float x = u * _f.HeadW, y = Yv(v);
            return new Vector3(x, y, FaceZ(x, y));
        }
        var fork = Point(0.036f, 0.782f);
        var trunk = new[] {
            Point(0.055f, 0.902f), Point(0.032f, 0.876f), Point(0.028f, 0.846f),
            Point(0.042f, 0.808f), fork, Point(0.014f, 0.761f),
            Point(-0.034f, 0.742f), Point(-0.073f, 0.718f), Point(-0.083f, 0.687f),
            Point(-0.074f, 0.655f)
        };
        var branch = new[] {
            fork, Point(-0.012f, 0.792f), Point(-0.061f, 0.793f),
            Point(-0.106f, 0.788f), Point(-0.163f, 0.789f), Point(-0.204f, 0.8f)
        };
        // Płaski, łagodnie zaokrąglony profil wtapia się w czoło po obu stronach.
        void Ridge(Vector3[] path, bool side)
        {
            int steps = (path.Length - 1) * 4;
            var surface = new Vector3[steps + 1, 9];
            var axis = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                int j = Math.Min(i / 4, path.Length - 2);
                var a = path[j];
                var b = path[j + 1];
                var pos = a.CubicInterpolate(b, path[Math.Max(0, j - 1)], path[Math.Min(path.Length - 1, j + 2)], i * 0.25f - j);
                float t = (float)i / steps;
                float taper = side ? 0.68f * (1f - t) : Mathf.Sin(t * Mathf.Pi);
                float width = radius * (0.4f + 0.85f * taper);
                axis[i] = pos + Vector3.Back * radius;
                for (int k = 0; k <= 8; k++)
                {
                    float u = (k - 4) * 0.25f;
                    float x = pos.X + (side ? 0f : u * width);
                    float y = pos.Y + (side ? u * width : 0f);
                    float profile = (1f - u * u) * (1f - u * u);
                    float lift = radius * (0.84f * taper * profile - 0.26f);
                    surface[i, k] = new Vector3(x, y, FaceZ(x, y) - lift);
                }
            }
            Put(_foreheadVein, Grid(surface, axis, null), tissue, false);
        }
        Ridge(trunk, false);
        Ridge(branch, true);
    }

    void BuildGlasses()
    {
        bool square = _k.Moustache && _k.Style != HairStyle.Bald, cat = _k.Skirt;
        Color c = Reader ? new Color("2c5f6e") : cat ? Palette.Red : square ? new Color("15161a") : _k.Style == HairStyle.Bald ? new Color("b8923a") : new Color("4a2c18");
        float bar = _k.Style == HairStyle.Bald ? 0.005f : 0.0075f, r = Mathf.Min(_eyeR * 1.28f, _eyeX - bar * 0.4f), z = _eyeZ - _eyeR * 1.2f;
        _glass = MeshKit.NewMat(new Color(1f, 1f, 1f, 0.5f), 0.1f, 0f, 0.6f);
        foreach (float s in new[] { -1f, 1f })
        {
            var p = MeshKit.Pivot(_head, new Vector3(s * (_eyeX + 0.003f), _eyeY, z), "Lens");
            p.RotationDegrees = new Vector3(0f, s * -7f, 0f);
            BuildCapillaries(p, s, r - bar);
            if (square)
            {
                foreach (float e in new[] { -1f, 1f })
                {
                    Quiet(MeshKit.Box(p, new Vector3(r * 2f + bar, bar * 1.7f, bar * 1.5f), c, new Vector3(0f, e * r * 0.82f, 0f)));
                    Quiet(MeshKit.Box(p, new Vector3(bar * 1.4f, r * 1.7f, bar * 1.5f), c, new Vector3(e * r, 0f, 0f)));
                }
            }
            else
            {
                Quiet(MeshKit.Add(p, new TorusMesh { InnerRadius = r - bar, OuterRadius = r + bar, Rings = 28, RingSegments = 8 }, MeshKit.Mat(c, 0.4f), Vector3.Zero, new Vector3(90f, 0f, 0f)));
                if (cat) Quiet(MeshKit.Box(p, new Vector3(r * 0.95f, 0.02f, 0.012f), c, new Vector3(s * r * 0.86f, r * 0.82f, 0f), new Vector3(0f, 0f, s * 27f)));
            }
            var pane = Quiet(MeshKit.Add(p, new CylinderMesh { TopRadius = r - bar, BottomRadius = r - bar, Height = 0.004f, RadialSegments = 24, Rings = 1 }, _glass, Vector3.Zero, new Vector3(90f, 0f, 0f)));
            pane.Visible = false;
            _panes.Add(pane);

            float side = _headLoft.At(_headLoft.TAt(_eyeY)).x + 0.004f; // zausznik: od oprawki po skroni za ucho
            var arm = new[] { new Vector3(s * (_eyeX + r), _eyeY + 0.006f, z + 0.004f), new Vector3(s * Mathf.Lerp(_eyeX + r, side, 0.8f), _eyeY + 0.008f, z + 0.03f), new Vector3(s * side, _eyeY + 0.008f, z + 0.075f), new Vector3(s * side, _eyeY, 0.02f) };
            Put(_head, Tube(arm, _ => bar * 0.7f, 6), MeshKit.Mat(c, 0.4f), false);
        }
        Quiet(MeshKit.Box(_head, new Vector3(Mathf.Max(0.012f, (_eyeX - r) * 2f + 0.012f), bar * 1.5f, bar * 1.5f), c, new Vector3(0f, _eyeY + 0.012f, z - 0.002f)));
    }

    void BuildMoustache()
    {
        bool walrus = _k.Style == HairStyle.Bald || Tracksuit;
        float y = Yv(walrus ? 0.262f : 0.252f), wide = _f.HeadW * (walrus ? 0.72f : 0.56f), th = walrus ? 0.03f : 0.0235f, drop = walrus ? 0.05f : 0.017f;
        var mat = MeshKit.Mat(walrus ? _hair.Darkened(0.08f) : _hair);
        foreach (float s in new[] { -1f, 1f })
        {
            var pts = new Vector3[7];
            for (int i = 0; i < pts.Length; i++)
            {
                float u = i / 6f, x = s * wide * (u - 0.06f), py = y - drop * u * u + (walrus ? 0f : 0.007f * u);
                pts[i] = new Vector3(x, py, FaceZ(x, py) - 0.012f);
            }
            Put(_head, Tube(pts, u => th * (1.05f - 0.42f * u) * Round(u, 0.14f), 12), mat);
        }
    }

    // ------------------------------------------------------------------ fryzury

    /// Czepek włosów: skorupa czaszki od wysokości v0, z odsłoniętą twarzą (gap to pół kąta okna na twarz).
    void HairCap(float v0, Func<float, float> gap, Func<float, float, float> thick)
        => Put(_head, Shell(_headLoft, _headLoft.TAt(Yv(v0)), _headLoft.Last, 20, 34, y => gap(Vy(y)), y => Mathf.Tau - gap(Vy(y)), (y, a) => thick(Vy(y), a)), Cloth(_hair));

    void HairFlat() // przygniecione czapką: widać tylko boki i tył
        => HairCap(0.3f, v => Pw(v, (0.3f, 1.85f), (0.44f, 1.72f), (0.47f, 1.36f), (0.62f, 1.3f), (1f, 1.3f)),
            (v, _) => 0.009f + 0.012f * Smooth(0.3f, 0.5f, v) * (1f - Smooth(0.66f, 0.80f, v)));

    void HairThick() // gęste, zaczesane na bok, z grzywą
    {
        HairCap(0.3f, v => Pw(v, (0.3f, 1.85f), (0.44f, 1.72f), (0.47f, 1.36f), (0.62f, 1.3f), (0.76f, 0.98f), (0.87f, 0f), (1f, 0f)),
            (v, a) => 0.009f + 0.03f * Smooth(0.55f, 0.95f, v) + Smooth(0.78f, 0.92f, v) * (0.03f * Mathf.Max(0f, Mathf.Cos(a)) + 0.016f * Mathf.Sin(a)));
        for (int i = 0; i < 4; i++) // fale grzywki
        {
            var pts = new Vector3[7];
            for (int n = 0; n < pts.Length; n++)
            {
                float u = n / 6f, x = _f.HeadW * Mathf.Lerp(-0.62f, 0.72f, u), z = -_f.HeadD * (0.72f - i * 0.24f);
                pts[n] = new Vector3(x, ScalpY(x, z) + 0.034f + 0.016f * Mathf.Sin(u * Mathf.Pi), z - 0.012f);
            }
            Put(_head, Tube(pts, s => 0.021f * Round(s, 0.25f), 8), Cloth(_hair.Lightened(0.05f)));
        }
    }

    void HairCombOver() // rzadkie, „pożyczka” przez łysinę
    {
        HairCap(0.32f, v => Pw(v, (0.32f, 1.9f), (0.45f, 1.78f), (0.5f, 1.45f), (0.68f, 1.42f), (0.8f, 1.6f), (0.86f, 2.3f), (0.9f, 3.1f), (1f, 3.14f)),
            (v, a) => 0.008f + 0.016f * Mathf.Sin(Mathf.Clamp((v - 0.32f) / 0.5f, 0f, 1f) * Mathf.Pi));
        for (int i = 0; i < 7; i++)
        {
            var pts = new Vector3[11];
            for (int n = 0; n < pts.Length; n++)
            {
                float u = n / 10f, x = _f.HeadW * Mathf.Lerp(-0.86f, 0.8f, u);
                float z = _f.HeadD * (-0.5f + i * 0.16f) + 0.018f * Mathf.Sin(u * 2.6f + i);
                pts[n] = new Vector3(x, ScalpY(x, z) + 0.004f + 0.01f * Mathf.Sin(u * Mathf.Pi), z);
            }
            Put(_head, Tube(pts, s => 0.0085f * Round(s, 0.2f), 6), Cloth(_hair.Darkened(0.12f)), false);
        }
        // jeden niesforny kosmyk stoi dęba
        float top = ScalpY(0f, 0.03f);
        Put(_head, Tube(new[] { new Vector3(0f, top, 0.03f), new Vector3(0.01f, top + 0.05f, 0.035f), new Vector3(0.04f, top + 0.085f, 0.03f), new Vector3(0.075f, top + 0.08f, 0.02f) },
            s => 0.0075f * (1.1f - s), 6), Cloth(_hair.Darkened(0.12f)), false);
    }

    void HairBun()
    {
        HairCap(0.26f, v => Pw(v, (0.26f, 2.1f), (0.42f, 1.85f), (0.52f, 1.5f), (0.68f, 1.22f), (0.79f, 0.8f), (0.885f, 0f), (1f, 0f)),
            (v, a) => 0.009f + 0.017f * Smooth(0.4f, 0.8f, v) - 0.008f * Mathf.Exp(-a * a * 30f));
        var at = new Vector3(0f, Yv(1f) + 0.045f, _f.HeadD * 0.42f);
        MeshKit.Ball(_head, new Vector3(0.18f, 0.155f, 0.175f), _hair, at);
        MeshKit.Ball(_head, new Vector3(0.135f, 0.12f, 0.13f), _hair.Lightened(0.06f), at + new Vector3(0.008f, 0.042f, -0.012f));
        Quiet(MeshKit.Add(_head, new TorusMesh { InnerRadius = 0.046f, OuterRadius = 0.07f, Rings = 20, RingSegments = 8 }, MeshKit.Mat(Palette.Red), at + new Vector3(0f, -0.045f, 0.022f), new Vector3(16f, 0f, 0f)));
        // ołówek w koku
        var pen = MeshKit.Pivot(_head, at + new Vector3(0f, 0.01f, 0f), "Pencil");
        pen.RotationDegrees = new Vector3(12f, 0f, 62f);
        MeshKit.Cyl(pen, 0.0075f, 0.0075f, 0.27f, new Color("e8b23a"), Vector3.Zero, null, 6);
        MeshKit.Cyl(pen, 0.0085f, 0.0085f, 0.022f, new Color("d98a8a"), new Vector3(0f, 0.145f, 0f), null, 8);
        MeshKit.Cyl(pen, 0.0075f, 0.001f, 0.025f, Palette.Ink, new Vector3(0f, -0.147f, 0f), null, 6);
    }

    void HairWild()
    {
        HairCap(0.24f, v => Pw(v, (0.24f, 1.95f), (0.42f, 1.7f), (0.5f, 1.38f), (0.7f, 1.16f), (0.8f, 0.7f), (0.85f, 0f), (1f, 0f)),
            (v, a) => 0.028f + 0.02f * Mathf.Sin(a * 5f + v * 9f) * Smooth(0.3f, 0.5f, v));
        Forelock(0.03f, 0.07f, 0.034f); Forelock(-0.035f, 0.05f, 0.032f); Forelock(0.075f, 0.04f, 0.03f);
        var rnd = new Random(5);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        for (int i = 0; i < 26; i++)
        {
            float a = 1.25f + (Mathf.Tau - 2.5f) * ((i * 0.618f) % 1f), v = Mathf.Lerp(0.36f, 0.95f, (i + 0.5f) / 26f);
            if (v > 0.86f) a = R(0f, Mathf.Tau);
            Vector3 p = _headLoft.P(_headLoft.TAt(Yv(v)), a);
            Vector3 c = new(0f, Yv(0.55f), 0f);
            Vector3 dir = (p - c).Normalized();
            Vector3 bend = new(R(-0.05f, 0.05f), R(-0.02f, 0.07f), R(-0.04f, 0.05f));
            float len = R(0.1f, 0.17f);
            var pts = new[] { p - dir * 0.015f, p + dir * len * 0.4f, p + dir * len * 0.75f + bend * 0.5f, p + dir * len + bend };
            float th = R(0.028f, 0.042f);
            Put(_head, Tube(pts, s => th * (1f - 0.93f * s), 7), Cloth(i % 3 == 0 ? _hair.Lightened(0.1f) : _hair));
        }
    }

    void Forelock(float x, float drop, float th) // kosmyk z czubka na czoło
    {
        float top = ScalpY(x * 0.3f, -0.03f), y = Yv(0.93f - drop);
        var pts = new[]
        {
            new Vector3(x * 0.3f, top + 0.02f, -0.02f),
            new Vector3(x * 0.6f, Yv(0.95f) + 0.03f, FaceZ(x * 0.6f, Yv(0.95f)) - 0.02f),
            new Vector3(x * 0.9f, y, FaceZ(x * 0.9f, y) - 0.03f),
            new Vector3(x * 1.3f, y - 0.03f, FaceZ(x * 1.3f, y - 0.03f) - 0.03f),
        };
        Put(_head, Tube(pts, s => th * (1.05f - 0.95f * s * s), 8), Cloth(_hair.Lightened(0.05f)));
    }

    void HairBald() // wianuszek nad uszami i trzy ostatnie włosy
    {
        var t0 = _headLoft.TAt(Yv(0.3f));
        var t1 = _headLoft.TAt(Yv(0.6f));
        Put(_head, Shell(_headLoft, t0, t1, 10, 26, y => Pw(Vy(y), (0.3f, 1.95f), (0.42f, 1.75f), (0.5f, 1.45f), (0.6f, 1.75f)),
            y => Mathf.Tau - Pw(Vy(y), (0.3f, 1.95f), (0.42f, 1.75f), (0.5f, 1.45f), (0.6f, 1.75f)),
            (y, _) => 0.002f + 0.026f * Mathf.Sin(Mathf.Clamp((Vy(y) - 0.3f) / 0.3f, 0f, 1f) * Mathf.Pi)), Cloth(_hair));
        for (int i = -1; i <= 1; i++)
        {
            float top = ScalpY(0f, 0.02f);
            Put(_head, Tube(new[] { new Vector3(i * 0.012f, top - 0.004f, 0.02f), new Vector3(i * 0.02f, top + 0.03f, 0.024f), new Vector3(i * 0.04f, top + 0.05f, 0.035f) },
                s => 0.0035f * (1.1f - s * 0.8f), 5), Cloth(_hair), false);
        }
    }

    /// Wysokość czaszki nad punktem (x, z).
    float ScalpY(float x, float z)
    {
        float lo = _headLoft.TAt(Yv(0.5f)), hi = _headLoft.Last;
        for (int i = 0; i < 18; i++)
        {
            float m = (lo + hi) * 0.5f;
            var r = _headLoft.At(m);
            float ax = x / r.x, az = (z - r.o) / r.z;
            if (ax * ax + az * az < 1f) lo = m; else hi = m;
        }
        return _headLoft.At(lo).y;
    }

    // ------------------------------------------------------------------ strój trenera

    /// Zgięcie, w którym podkładka zwisa z lewej dłoni kartką na zewnątrz.
    static readonly Quaternion ClipRest = new Basis(Vector3.Down, Vector3.Back, Vector3.Left).GetRotationQuaternion();
    static readonly Vector3 WhistleRing = new(0f, -0.013f, -0.082f);

    Loft _top = null!;                          // bluza dresu
    Node3D _whistle = null!, _clip = null!;
    Transform3D _hang, _bite;                   // gwizdek na piersi (układ tułowia) i w ustach (układ głowy)
    readonly Node3D[] _cords = new Node3D[2], _cheeks = new Node3D[2];
    readonly Vector3[] _knots = new Vector3[2];

    /// Dawny napastnik: szerokie bary, brzuszek, krótka szyja, chude nogi.
    static Figure CoachFigure() => new()
    {
        H = 1.84f, HeadH = 0.36f, HeadW = 0.16f, HeadD = 0.172f, Neck = 0.055f, NeckR = 0.072f, Torso = 0.57f,
        Sx = 0.25f, Cx = 0.226f, Cz = 0.155f, Wx = 0.212f, Wz = 0.172f, Hx = 0.18f, Hz = 0.14f, Belly = 0.06f,
        ArmR = 0.058f, LegR = 0.068f, ArmK = 1f, Stoop = -3f, Coat = 0.05f, Jaw = 0.85f, Eye = 0.92f, Ear = 1.05f,
        Step = 26f, Waddle = 1.5f, Swing = 1.2f, Lid = 44f, Brow = 6f, BrowThick = 0.023f, ArmOut = 15f,
        Pose = Stance.Wide, Tone = 1, Iris = new("3b4a2a"), Shoes = new("ece7da"),
    };

    /// Bluza zapinana na zamek, rozchylona pod szyją. Z przodu jasny pas, na plecach „WF”: z daleka widać, którą stroną stoi.
    void BuildTrackTop()
    {
        var f = _f;
        float t = f.Torso, zip = 0.72f * t;
        Color red = _k.Jacket, white = _k.Shirt, navy = _k.Trousers;
        _top = new Loft(
            (-f.Coat, f.Hx + 0.016f, f.Hz + 0.016f, -f.Belly * 0.45f),
            (-f.Coat * 0.3f, f.Hx + 0.029f, f.Hz + 0.031f, -f.Belly * 0.65f),
            (0.14f * t, f.Wx + 0.02f, f.Wz + 0.02f, -f.Belly),
            (0.38f * t, Mathf.Lerp(f.Wx, f.Cx, 0.5f) + 0.014f, Mathf.Lerp(f.Wz, f.Cz, 0.5f) + 0.014f, -f.Belly * 0.8f),
            (0.64f * t, f.Cx + 0.006f, f.Cz + 0.004f, -f.Belly * 0.2f),
            (0.85f * t, f.Sx * 0.99f, f.Cz * 0.92f, 0f),
            (0.955f * t, f.Sx * 0.74f, f.Cz * 0.7f, 0f),
            (1.04f * t, f.NeckR + 0.02f, f.NeckR + 0.022f, 0f));
        Func<float, float> gap = y => Pw(y, (zip, 0f), (0.8f * t, 0.13f), (0.955f * t, 0.5f), (1.04f * t, 0.95f));
        Put(_torso, Shell(_top, _top.TAt(0.6f * t), _top.Last, 10, 28, _ => -Mathf.Pi, _ => Mathf.Pi, (_, _) => -0.012f), Cloth(white));
        Put(_torso, Shell(_top, 0f, _top.Last, 26, 36, gap, y => Mathf.Tau - gap(y)), Cloth(red));
        Put(_torso, Shell(_top, 0f, _top.TAt(-f.Coat * 0.35f), 3, 36, _ => -Mathf.Pi, _ => Mathf.Pi, (_, _) => 0.004f), Cloth(navy), false);
        Put(_torso, Shell(_top, _top.TAt(0.47f * t), _top.TAt(0.61f * t), 6, 24, _ => -1.42f, _ => 1.42f, (_, _) => 0.004f), Cloth(white), false);
        Put(_torso, Shell(_top, _top.TAt(0.445f * t), _top.TAt(0.47f * t), 2, 24, _ => -1.42f, _ => 1.42f, (_, _) => 0.005f), Cloth(navy), false);
        Put(_torso, Shell(_top, _top.TAt(-f.Coat * 0.3f), _top.TAt(zip), 18, 2, _ => -0.026f, _ => 0.026f, (_, _) => 0.0075f), Cloth(Palette.MetalLight), false);
        var collar = new Loft((0.94f * t, f.NeckR + 0.062f, f.NeckR + 0.046f, 0f), (1f * t, f.NeckR + 0.037f, f.NeckR + 0.036f, 0f), (1.065f * t, f.NeckR + 0.031f, f.NeckR + 0.031f, 0.004f));
        Put(_torso, Shell(collar, 0f, collar.Last, 6, 24, y => 0.62f + (y - 0.94f * t) * 2f, y => Mathf.Tau - 0.62f - (y - 0.94f * t) * 2f, (_, _) => 0.004f), Cloth(red.Darkened(0.2f)));

        // „WF” z klocków, każda litera osobno ułożona na plecach
        for (int i = 0; i < 2; i++)
        {
            float a = Mathf.Pi + (i == 0 ? 0.42f : -0.42f), tt = _top.TAt(0.62f * t);
            Vector3 p = _top.P(tt, a), up = _top.P(_top.TAt(0.7f * t), a) - _top.P(_top.TAt(0.54f * t), a), side = _top.P(tt, a - 0.1f) - _top.P(tt, a + 0.1f);
            Vector3 y = up.Normalized(), z = side.Cross(y).Normalized();
            var n = MeshKit.Pivot(_torso, p, i == 0 ? "W" : "F");
            n.Basis = new Basis(y.Cross(z), y, z);
            void Bar(float x0, float y0, float x1, float y1)
            {
                var d = new Vector2(x1 - x0, y1 - y0);
                Quiet(MeshKit.Box(n, new Vector3(d.Length() + 0.02f, 0.026f, 0.022f), white, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f), new Vector3(0f, 0f, Mathf.RadToDeg(Mathf.Atan2(d.Y, d.X)))));
            }
            if (i == 0) { Bar(-0.066f, 0.072f, -0.036f, -0.072f); Bar(-0.036f, -0.072f, 0f, 0.03f); Bar(0f, 0.03f, 0.036f, -0.072f); Bar(0.036f, -0.072f, 0.066f, 0.072f); }
            else { Bar(-0.04f, -0.072f, -0.04f, 0.072f); Bar(-0.04f, 0.072f, 0.05f, 0.072f); Bar(-0.04f, 0.002f, 0.03f, 0.002f); }
        }
        MeshKit.Cyl(_neck, f.NeckR * 0.97f, f.NeckR * 1.08f, f.Neck + 0.1f, _skin.Darkened(0.05f), new Vector3(0f, f.Neck * 0.5f - 0.01f, 0f), null, 20);
    }

    /// Lampasy, gwizdek na sznurku, podkładka z listą i policzki do nadymania.
    void DressCoach()
    {
        float r = _f.ArmR, g = _f.LegR, t = _f.Torso;
        Color white = _k.Shirt;
        void Stripe(Node3D on, float side, float half, Color mid, params (float y, float x, float z, float o)[] rings)
        {
            var l = new Loft(rings);
            float at = side * Mathf.Pi * 0.5f;
            Put(on, Shell(l, 0f, l.Last, 8, 4, _ => at - half, _ => at + half, (_, _) => 0.004f), Cloth(white), false);
            Put(on, Shell(l, 0f, l.Last, 8, 2, _ => at - half * 0.34f, _ => at + half * 0.34f, (_, _) => 0.007f), Cloth(mid), false);
        }
        foreach (var a in new[] { _armR, _armL })
        {
            Stripe(a.Up, a.Side, 0.42f, _k.Trousers, (-0.02f, r * 1.16f, r * 1.16f, 0f), (-_l1 * 0.4f, r * 1.1f, r * 1.12f, 0f), (-_l1, r * 0.97f, r * 0.97f, 0f));
            Stripe(a.Fo, a.Side, 0.46f, _k.Trousers, (0f, r * 0.97f, r * 0.97f, 0f), (-_l2 * 0.45f, r * 0.98f, r * 0.98f, 0f), (-_l2 + 0.03f, r * 0.87f, r * 0.87f, 0f));
        }
        foreach (var l in new[] { _legR, _legL })
        {
            Stripe(l.Th, l.Side, 0.36f, _k.Jacket, (-0.05f, g * 1.11f, g * 1.16f, 0f), (-_thigh * 0.3f, g * 1.14f, g * 1.2f, 0f), (-_thigh, g * 0.92f, g * 0.95f, 0f));
            Stripe(l.Kn, l.Side, 0.4f, _k.Jacket, (0f, g * 0.92f, g * 0.95f, 0f), (-_shin * 0.35f, g * 0.92f, g * 1.02f, g * 0.12f), (-_shin - 0.015f, g * 1.02f, g * 1.1f, 0f));
        }

        // Gwizdek: początek układu w ustniku, przód (kółko na sznurek) to -Z.
        _whistle = MeshKit.Pivot(this, Vector3.Zero, "Gwizdek");
        var steel = MeshKit.Mat(new Color("dfe3e4"), 0.35f);
        Quiet(MeshKit.Add(_whistle, new BoxMesh { Size = new Vector3(0.019f, 0.013f, 0.05f) }, steel, new Vector3(0f, 0f, -0.016f)));
        Quiet(MeshKit.Add(_whistle, new CylinderMesh { TopRadius = 0.0225f, BottomRadius = 0.0225f, Height = 0.027f, RadialSegments = 20, Rings = 1 }, steel, new Vector3(0f, -0.0155f, -0.052f), new Vector3(0f, 0f, 90f)));
        Quiet(MeshKit.Box(_whistle, new Vector3(0.0195f, 0.006f, 0.011f), Palette.Ink, new Vector3(0f, 0.005f, -0.032f)));
        Quiet(MeshKit.Add(_whistle, new TorusMesh { InnerRadius = 0.004f, OuterRadius = 0.009f, Rings = 14, RingSegments = 6 }, steel, WhistleRing, new Vector3(0f, 0f, 90f)));

        Vector3 ring = _top.P(_top.TAt(0.46f * t), 0f) + new Vector3(0f, 0f, -0.034f), low = _top.P(_top.TAt(0.32f * t), 0f) + new Vector3(0f, 0f, -0.036f);
        Vector3 zAx = (low - ring).Normalized(), yAx = zAx.Cross(Vector3.Right);
        _hang = new Transform3D(new Basis(yAx.Cross(zAx), yAx, zAx), ring + zAx * -WhistleRing.Z);
        float my = Yv(0.128f);
        _bite = new Transform3D(Basis.FromEuler(new Vector3(Rad(-7f), 0f, 0f)), new Vector3(0f, my, FaceZ(0f, my) - 0.004f));
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1f : -1f;
            _knots[i] = _top.P(_top.TAt(0.96f * t), s * 0.5f) + new Vector3(0f, 0.004f, -0.02f);   // stąd sznurek omija pierś
            _cords[i] = MeshKit.Pivot(this, Vector3.Zero, "Sznurek");
            Quiet(MeshKit.Cyl(_cords[i], 0.0045f, 0.0045f, 1f, Palette.Ink, Vector3.Zero, null, 8));
            float cx = s * _f.HeadW * 0.6f, cy = Yv(0.17f);
            _cheeks[i] = MeshKit.Ball(_head, Vector3.One, _skin.Lerp(new Color("d0604a"), 0.3f), new Vector3(cx, cy, FaceZ(cx, cy) + 0.012f));
        }

        // Podkładka: początek układu w chwycie, kartka patrzy w +Z.
        _clip = MeshKit.Pivot(this, Vector3.Zero, "Podkladka");
        MeshKit.Box(_clip, new Vector3(0.225f, 0.31f, 0.009f), Palette.WoodDark, new Vector3(0.095f, 0.03f, 0f));
        Quiet(MeshKit.Box(_clip, new Vector3(0.195f, 0.262f, 0.004f), Palette.Paper, new Vector3(0.095f, 0.016f, 0.006f)));
        Quiet(MeshKit.Box(_clip, new Vector3(0.085f, 0.03f, 0.016f), Palette.MetalLight, new Vector3(0.095f, 0.17f, 0.005f)));
        for (int i = 0; i < 6; i++)
            Quiet(MeshKit.Box(_clip, new Vector3(i % 3 == 2 ? 0.1f : 0.145f, 0.006f, 0.002f), Palette.Ink.Lightened(0.35f), new Vector3(i % 3 == 2 ? 0.072f : 0.095f, 0.115f - i * 0.036f, 0.0085f)));
    }

    /// Czapka z daszkiem nasunięta na włosy, z tyłu i po bokach wystaje reszta fryzury.
    void BuildCap()
    {
        HairCap(0.27f, v => Pw(v, (0.27f, 1.95f), (0.44f, 1.74f), (0.48f, 1.42f), (0.62f, 1.36f), (1f, 1.36f)),
            (v, _) => 0.004f + 0.012f * Smooth(0.27f, 0.42f, v) * (1f - Smooth(0.55f, 0.75f, v)));
        float x = _f.HeadW * 1.1f, z = _f.HeadD * 1.12f, h = 0.158f;
        var cap = MeshKit.Pivot(_head, new Vector3(0f, Yv(0.695f), -0.008f), "Czapka");
        cap.RotationDegrees = new Vector3(13f, 0f, 0f);   // z przodu wyżej, żeby nie siadła na brwiach
        var dome = new Loft((0f, x, z, 0f), (0.3f * h, x * 0.99f, z, 0f), (0.62f * h, x * 0.88f, z * 0.88f, 0.004f), (0.88f * h, x * 0.58f, z * 0.58f, 0.008f), (h, 0.004f, 0.004f, 0.01f));
        Put(cap, Full(dome, 16, 32), Cloth(_k.Shirt));
        Put(cap, Shell(dome, 0f, dome.TAt(0.022f), 2, 32, _ => -Mathf.Pi, _ => Mathf.Pi, (_, _) => 0.003f), Cloth(_k.Jacket), false);
        Quiet(MeshKit.Ball(cap, new Vector3(0.03f, 0.016f, 0.03f), _k.Jacket, new Vector3(0f, h, 0.01f)));

        // Daszek: spłaszczona rurka wygięta w łuk nad czołem.
        const int across = 16, around = 12;
        var p = new Vector3[across + 1, around + 1];
        var axis = new Vector3[across + 1];
        for (int u = 0; u <= across; u++)
        {
            float s = Mathf.Lerp(-1f, 1f, u / (float)across), a = s * 1.18f, len = 0.052f * Mathf.Sqrt(Mathf.Max(0.002f, 1f - s * s * s * s)) + 0.004f;
            Vector3 at = new(Mathf.Sin(a) * x * 0.97f, 0.012f - 0.02f * s * s, -Mathf.Cos(a) * z * 0.97f), dir = new Vector3(Mathf.Sin(a) * 0.4f, -0.2f, -1f).Normalized();
            axis[u] = at + dir * len;
            for (int v = 0; v <= around; v++)
            {
                float b = Mathf.Tau * v / around;
                p[u, v] = axis[u] + dir * (len * Mathf.Cos(b)) + new Vector3(0f, 0.0055f * Mathf.Sin(b), 0f);
            }
        }
        Put(cap, Grid(p, axis, null), Cloth(_k.Jacket));
    }

    static Quaternion Turned(Node3D n, Quaternion local) => (n.GlobalBasis.Orthonormalized().GetRotationQuaternion() * local).Normalized();

    void PoseKit()
    {
        _armR.Wr.RotationDegrees = TwistR;
        _armL.Wr.RotationDegrees = TwistL;

        float w = Mathf.Clamp(WhistleUp, 0f, 1f), puff = Mathf.Clamp(Puff, 0f, 1f);
        Quaternion hang = Turned(_torso, _hang.Basis.GetRotationQuaternion()), bite = Turned(_head, _bite.Basis.GetRotationQuaternion());
        Vector3 at = _torso.ToGlobal(_hang.Origin).Lerp(_head.ToGlobal(_bite.Origin), w) - GlobalBasis.Z.Normalized() * (0.06f * Mathf.Sin(w * Mathf.Pi)); // łukiem, nie przez brodę
        _whistle.GlobalTransform = new Transform3D(new Basis(hang.Slerp(bite, w)), at);
        Vector3 ring = ToLocal(_whistle.ToGlobal(WhistleRing));
        for (int i = 0; i < 2; i++)
        {
            Vector3 from = ToLocal(_torso.ToGlobal(_knots[i])), dir = ring - from;
            float len = Mathf.Max(0.01f, dir.Length());
            dir /= len;
            Vector3 x = dir.Cross(Vector3.Forward).Normalized();
            _cords[i].Transform = new Transform3D(new Basis(x, dir * len, x.Cross(dir)), (from + ring) * 0.5f);
            _cheeks[i].Visible = puff > 0.04f;
            _cheeks[i].Scale = new Vector3(0.085f, 0.08f, 0.066f) * Mathf.Max(0.05f, puff);
        }

        Quaternion held = Turned(_armL.Wr, ClipRest), free = Turned(this, ClipTurn);
        _clip.GlobalTransform = new Transform3D(new Basis(held.Slerp(free, Mathf.Clamp(ClipFree, 0f, 1f))), _armL.Wr.ToGlobal(new Vector3(0.012f, -0.085f, 0f)));
    }

    // ------------------------------------------------------------------ siatki

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// Zaokrąglenie końcówek rurki: s w 0..1, e = długość końcówki.
    static float Round(float s, float e)
    {
        float t = Mathf.Clamp(Mathf.Min(s, 1f - s) / e, 0f, 1f);
        return Mathf.Max(0.06f, Mathf.Sqrt(t * (2f - t)));
    }

    /// Interpolacja odcinkami liniowa po posortowanych punktach.
    static float Pw(float x, params (float x, float y)[] p)
    {
        if (x <= p[0].x) return p[0].y;
        for (int i = 1; i < p.Length; i++)
            if (x <= p[i].x) return Mathf.Lerp(p[i - 1].y, p[i].y, (x - p[i - 1].x) / (p[i].x - p[i - 1].x));
        return p[p.Length - 1].y;
    }

    /// Bryła z eliptycznych przekrojów: y, pół szerokości, pół głębokości, przesunięcie w z. Kąt 0 = przód (-Z), dodatni w stronę +X.
    sealed class Loft
    {
        readonly (float y, float x, float z, float o)[] _r;
        public Loft(params (float y, float x, float z, float o)[] rings) { _r = rings; }
        public float Last => _r.Length - 1;

        static float Cr(float a, float b, float c, float d, float s)
            => 0.5f * (2f * b + (c - a) * s + (2f * a - 5f * b + 4f * c - d) * s * s + (3f * b - a - 3f * c + d) * s * s * s);

        public (float y, float x, float z, float o) At(float t)
        {
            t = Mathf.Clamp(t, 0f, Last);
            int i = Math.Min((int)t, _r.Length - 2);
            float s = t - i;
            var a = _r[Math.Max(i - 1, 0)];
            var b = _r[i];
            var c = _r[i + 1];
            var d = _r[Math.Min(i + 2, _r.Length - 1)];
            return (Cr(a.y, b.y, c.y, d.y, s), Mathf.Max(0.0005f, Cr(a.x, b.x, c.x, d.x, s)), Mathf.Max(0.0005f, Cr(a.z, b.z, c.z, d.z, s)), Cr(a.o, b.o, c.o, d.o, s));
        }

        public float TAt(float y)
        {
            float lo = 0f, hi = Last;
            for (int i = 0; i < 22; i++)
            {
                float m = (lo + hi) * 0.5f;
                if (At(m).y < y) lo = m; else hi = m;
            }
            return (lo + hi) * 0.5f;
        }

        public Vector3 P(float t, float a)
        {
            var r = At(t);
            return new Vector3(Mathf.Sin(a) * r.x, r.y, r.o - Mathf.Cos(a) * r.z);
        }
    }

    static ArrayMesh Full(Loft l, int nt = 12, int na = 24) => Shell(l, 0f, l.Last, nt, na, _ => -Mathf.Pi, _ => Mathf.Pi);

    /// Wycinek bryły od a0(y) do a1(y), opcjonalnie odsunięty wzdłuż normalnej o off(y, kąt).
    static ArrayMesh Shell(Loft l, float t0, float t1, int nt, int na, Func<float, float> a0, Func<float, float> a1, Func<float, float, float>? off = null)
    {
        var p = new Vector3[nt + 1, na + 1];
        var push = new float[nt + 1, na + 1];
        var axis = new Vector3[nt + 1];
        for (int u = 0; u <= nt; u++)
        {
            var r = l.At(Mathf.Lerp(t0, t1, u / (float)nt));
            axis[u] = new Vector3(0f, r.y, r.o);
            float from = a0(r.y), to = a1(r.y);
            for (int v = 0; v <= na; v++)
            {
                float a = Mathf.Lerp(from, to, v / (float)na);
                p[u, v] = new Vector3(Mathf.Sin(a) * r.x, r.y, r.o - Mathf.Cos(a) * r.z);
                if (off != null) push[u, v] = off(r.y, a);
            }
        }
        return Grid(p, axis, push);
    }

    /// Rurka wzdłuż punktów; r(s) to promień dla s w 0..1.
    static ArrayMesh Tube(Vector3[] c, Func<float, float> r, int sides)
    {
        var p = new Vector3[c.Length, sides + 1];
        for (int i = 0; i < c.Length; i++)
        {
            Vector3 dir = (c[Math.Min(i + 1, c.Length - 1)] - c[Math.Max(i - 1, 0)]).Normalized();
            Vector3 n1 = dir.Cross(Mathf.Abs(dir.Z) < 0.9f ? Vector3.Back : Vector3.Up).Normalized();
            Vector3 n2 = dir.Cross(n1);
            float rad = r(i / (float)(c.Length - 1));
            for (int j = 0; j <= sides; j++)
            {
                float a = Mathf.Tau * j / sides;
                p[i, j] = c[i] + (n1 * Mathf.Cos(a) + n2 * Mathf.Sin(a)) * rad;
            }
        }
        return Grid(p, c, null);
    }

    static ArrayMesh Grid(Vector3[,] p, Vector3[] axis, float[,]? push)
    {
        int nu = p.GetLength(0), nv = p.GetLength(1);
        var verts = new Vector3[nu * nv];
        var norms = new Vector3[nu * nv];
        float sign = 0f;
        for (int u = 0; u < nu; u++)
        {
            bool closed = (p[u, 0] - p[u, nv - 1]).Length() < 1e-4f; // zamknięty pierścień: wspólna normalna na szwie
            for (int v = 0; v < nv; v++)
            {
                int v0 = v > 0 ? v - 1 : closed ? nv - 2 : 0, v1 = v < nv - 1 ? v + 1 : closed ? 1 : nv - 1;
                Vector3 du = p[Math.Min(u + 1, nu - 1), v] - p[Math.Max(u - 1, 0), v];
                Vector3 dv = p[u, v1] - p[u, v0];
                Vector3 n = (du * 100f).Cross(dv * 100f);
                n = n.LengthSquared() > 1e-10f ? n.Normalized() : Vector3.Zero;
                norms[u * nv + v] = n;
                Vector3 o = p[u, v] - axis[u];
                if (o.LengthSquared() > 1e-10f) sign += n.Dot(o.Normalized());
            }
            if (closed) norms[u * nv] = norms[u * nv + nv - 1] = (norms[u * nv] + norms[u * nv + nv - 1]).Normalized();
        }
        bool flip = sign < 0f;
        for (int u = 0; u < nu; u++)
            for (int v = 0; v < nv; v++)
            {
                int i = u * nv + v;
                if (flip) norms[i] = -norms[i];
                if (norms[i] == Vector3.Zero) norms[i] = u < nu / 2 ? Vector3.Down : Vector3.Up;
                verts[i] = push == null ? p[u, v] : p[u, v] + norms[i] * push[u, v];
            }

        // Godot: przód ściany to kolejność zgodna z ruchem wskazówek zegara.
        var idx = new int[(nu - 1) * (nv - 1) * 6];
        int k = 0;
        for (int u = 0; u < nu - 1; u++)
            for (int v = 0; v < nv - 1; v++)
            {
                int a = u * nv + v, b = a + nv, c = b + 1, d = a + 1;
                idx[k++] = a; idx[k++] = flip ? b : c; idx[k++] = flip ? c : b;
                idx[k++] = a; idx[k++] = flip ? c : d; idx[k++] = flip ? d : c;
            }

        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = verts;
        arr[(int)Mesh.ArrayType.Normal] = norms;
        arr[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        return mesh;
    }
}
