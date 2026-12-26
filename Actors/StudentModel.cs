using System;
using Godot;

namespace OstatniaLawka;

public enum StudentHair { Short, Slick, Bun, Beanie, Curly, HoodUp, Long }
public enum StudentTop { Hoodie, Crew, Pattern, Plaid, Vest, Coat }

public sealed record StudentLook
{
    public Color Skin = Palette.Skin[0], Hair = Palette.Hair[0];
    public Color Top = Palette.Clothes[0], Accent = Palette.Clothes[5], Trousers = Palette.Clothes[6], Bag = Palette.Clothes[1];
    public StudentHair Style = StudentHair.Short;
    public StudentTop Cut = StudentTop.Hoodie;
    public float Wide = 1f, Tall = 1f, Brow = 1f;
    public bool Glasses, Headphones, Beard, Snow;   // Snow = śnieg i pompon na czapce, śnieg na ramionach
    public float BagSide = 1f;               // +1 = plecak po prawej ręce studenta, -1 = po lewej
    public string BackText = "", BackSmall = "";
}

/// Siedzący student (spóźniony umie też chodzić: Stand, Gait). Początek układu: środek krzesła na podłodze, przód -Z.
/// Poza to zestaw kanałów (Ch) dociąganych sprężyną; kąty w stopniach, dłonie w układzie krzesła (IK).
public partial class StudentModel : Node3D
{
    /// Lean + = do przodu, Twist/LookYaw + = w lewo, Side + = przechył w lewo, LookPitch + = w dół.
    /// Look* jest liczony względem krzesła, nie tułowia. Dłoń: palce -Z, grzbiet +Y; Fist 0..1 zgina palce, 1..2 wystawia kciuk.
    public enum Ch
    {
        Lean, Twist, Side, Sink, LookYaw, LookPitch, LookRoll,
        LX, LY, LZ, LPitch, LYaw, LRoll, LFist,
        RX, RY, RZ, RPitch, RYaw, RRoll, RFist,
        Smile, MouthOpen, BrowUp, BrowTilt, Lid, Wink, PupX, PupY,
        Cross, Specs, LIndex, RIndex,        // zez, przekrzywione okulary, wyprostowany palec wskazujący mimo pięści
        N
    }

    public enum Book { Desk, Held, Gone }

    const float HipY = 0.51f, HipZ = 0.05f, ShoulderY = 0.405f, NeckY = 0.5f, SkullY = 0.128f;
    const float UpperLen = 0.265f, ForeLen = 0.245f;
    static readonly Vector3 SkullR = new(0.108f, 0.138f, 0.120f);

    // sterowanie, ustawiane co klatkę po Neutral()
    public float Omega = 8f, Zeta = 0.85f;
    public Vector3 AddL, AddR;                       // szybkie drgania dłoni, z pominięciem sprężyny
    public float AddLean, AddPitch, AddYaw, AddRoll;
    public bool Pen = true, Phone;
    public float PenSpin;                            // stopnie
    public Book Notebook = Book.Desk;
    public float BagLift;                            // 1 = plecak na kolanach
    public float Glint;                              // błysk okularów
    public float BagSide { get; private set; } = 1f;
    public bool Props = true;                        // zeszyt i długopis na ławce
    public float Stand;                              // 0 = siedzi, 1 = stoi na ugiętych kolanach
    public float Gait, Stride;                       // faza kroku w radianach, pół długości kroku w metrach
    public float Lay;                                // 1 = leży na wznak (przy Stand = 1): kostki tam, gdzie AnkleL i AnkleR, czubki butów na boki
    public Vector3 AnkleL, AnkleR;
    public float Glow;                               // poświata ekranu na twarzy
    public float Stars;                              // 1 = gwiazdki krążą nad głową
    public bool Ring;                                // dzwoniący telefon leżący luzem
    public Transform3D RingAt = Transform3D.Identity;
    public float RingGlow;

    readonly float[] _x = new float[(int)Ch.N];
    readonly float[] _v = new float[(int)Ch.N];
    readonly float[] _t = new float[(int)Ch.N];
    float _time, _wide = 1f, _tall = 1f, _shoulderX = 0.178f, _bagK, _bookK, _penFlat, _blinkIn = 2f, _blink;
    float _rise, _glowK, _starK;
    bool _legsUp;
    Random _rng = new(1);
    Transform3D _headRoot = Transform3D.Identity;

    Node3D _trunk = null!, _head = null!, _bag = null!, _book = null!, _penHand = null!, _penDesk = null!, _phone = null!;
    Node3D? _curtain, _specs, _stars, _ring;
    readonly Node3D[] _upper = new Node3D[2], _fore = new Node3D[2], _hand = new Node3D[2], _fingers = new Node3D[2], _index = new Node3D[2], _thumb = new Node3D[2];
    readonly Node3D[] _thigh = new Node3D[2], _shin = new Node3D[2], _foot = new Node3D[2];
    readonly Node3D[] _eye = new Node3D[2], _pupil = new Node3D[2], _brow = new Node3D[2], _lip = new Node3D[2];
    MeshInstance3D _mouthHole = null!;
    StandardMaterial3D? _lens, _ringMat;
    StandardMaterial3D _faceMat = null!;
    float _browY, _browZ;

    static readonly SphereMesh Sphere = new() { Radius = 0.5f, Height = 1f, RadialSegments = 16, Rings = 8 };

    // ---------- sterowanie pozą ----------

    public void Put(Ch c, float v) => _t[(int)c] = v;
    public float Aim(Ch c) => _t[(int)c];
    public float Now(Ch c) => _x[(int)c];

    public void HandL(Vector3 p, Vector3 rot, float fist = 0.15f) => PutHand((int)Ch.LX, p, rot, fist);
    public void HandR(Vector3 p, Vector3 rot, float fist = 0.15f) => PutHand((int)Ch.RX, p, rot, fist);

    void PutHand(int o, Vector3 p, Vector3 rot, float fist)
    {
        _t[o] = p.X; _t[o + 1] = p.Y; _t[o + 2] = p.Z;
        _t[o + 3] = rot.X; _t[o + 4] = rot.Y; _t[o + 5] = rot.Z;
        _t[o + 6] = fist;
    }

    public void Face(float smile, float open = 0f, float browUp = 0f, float browTilt = 0f, float lid = 1f)
    {
        Put(Ch.Smile, smile); Put(Ch.MouthOpen, open); Put(Ch.BrowUp, browUp); Put(Ch.BrowTilt, browTilt); Put(Ch.Lid, lid);
    }

    /// Punkt względem środka czaszki, w układzie krzesła (do dłoni przy twarzy).
    public Vector3 HeadPoint(Vector3 local) => _headRoot * (local + new Vector3(0f, SkullY, 0f));

    /// Środek czaszki i górna część tułowia w układzie krzesła (do trafień).
    public Vector3 HeadCenter => _headRoot * new Vector3(0f, SkullY, 0f);
    public Vector3 ChestCenter => _trunk.Transform * new Vector3(0f, 0.34f * _tall, 0f);

    /// Szarpnięcie kanału: dodaje prędkość sprężynie (stopnie/s albo m/s).
    public void Kick(Ch c, float v) => _v[(int)c] += v;

    /// Plecak od razu w objęciach, bez lotu z podłogi.
    public void HoldBag() => _bagK = 1f;

    /// Poza spoczynkowa: ręce na ławce, długopis w prawej.
    public void Neutral()
    {
        Array.Clear(_t, 0, _t.Length);
        Put(Ch.Lean, 9f);
        Put(Ch.LookPitch, 12f);
        Put(Ch.Lid, 0.95f);
        HandL(new Vector3(-0.16f, 0.786f, -0.42f), new Vector3(-4f, -30f, 0f));
        HandR(new Vector3(0.13f, 0.788f, -0.42f), new Vector3(-6f, 22f, 0f), 0.7f);
        AddL = AddR = Vector3.Zero;
        AddLean = AddPitch = AddYaw = AddRoll = 0f;
        Pen = true; Phone = false; PenSpin = 0f;
        Notebook = Book.Desk; BagLift = 0f; Glint = 0f;
        Props = true; Stand = Stride = Lay = Glow = Stars = RingGlow = 0f; Ring = false;
        Omega = 8f; Zeta = 0.85f;
    }

    /// Natychmiast przyjmuje pozę spoczynkową.
    public void ResetPose(int seed)
    {
        _rng = new Random(seed);
        _time = seed * 1.37f;
        _blinkIn = 1f + (float)_rng.NextDouble() * 3f;
        _blink = _bagK = _bookK = _penFlat = _glowK = _starK = Gait = 0f;
        Neutral();
        Array.Copy(_t, _x, _t.Length);
        Array.Clear(_v, 0, _v.Length);
        Apply(0f);
    }

    public void Animate(float dt)
    {
        if (dt <= 0f) return;
        _time += dt;
        // niejawna sprężyna: stabilna dla każdego dt
        float f = 1f + 2f * dt * Zeta * Omega, hoo = dt * Omega * Omega, inv = 1f / (f + dt * hoo);
        for (int i = 0; i < _x.Length; i++)
        {
            float x = (f * _x[i] + dt * _v[i] + dt * hoo * _t[i]) * inv;
            _v[i] = (_v[i] + hoo * (_t[i] - _x[i])) * inv;
            _x[i] = x;
        }
        _blinkIn -= dt;
        if (_blinkIn <= 0f) { _blinkIn = 1.8f + (float)_rng.NextDouble() * 3.5f; _blink = 0.13f; }
        _blink = Mathf.Max(0f, _blink - dt);
        Apply(dt);
    }

    static Basis Rot(Vector3 axis, float deg) => new(axis, Mathf.DegToRad(deg));

    static Basis Euler(float pitch, float yaw, float roll) =>
        Rot(Vector3.Up, yaw) * Rot(Vector3.Right, pitch) * Rot(Vector3.Back, roll);

    static Basis Along(Vector3 y)
    {
        y = y.Normalized();
        var x = (Mathf.Abs(y.Z) < 0.95f ? y.Cross(Vector3.Back) : y.Cross(Vector3.Right)).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    void Apply(float dt)
    {
        float lean = Now(Ch.Lean) + AddLean + 0.6f * Mathf.Sin(_time * 1.7f);
        float stand = Mathf.Clamp(Stand, 0f, 1f);
        _rise = stand * (0.29f + 0.014f * Mathf.Cos(2f * Gait));
        Legs(stand);
        var hip = new Vector3(0f, HipY + _rise - Now(Ch.Sink), HipZ * (1f - stand));
        var spine = Rot(Vector3.Back, Now(Ch.Side)) * Rot(Vector3.Right, -lean) * Rot(Vector3.Up, Now(Ch.Twist));
        _trunk.Transform = new Transform3D(spine, hip);

        // głowa: kierunek patrzenia bezwzględny, szyja ma granice
        var neckLocal = new Vector3(0f, NeckY * _tall, 0.004f);
        float twist = Now(Ch.Twist), pitch = Now(Ch.LookPitch) + AddPitch;
        float yaw = Mathf.Clamp(Now(Ch.LookYaw) + AddYaw, twist - 90f, twist + 90f);
        var look = Euler(-pitch, yaw, Now(Ch.LookRoll) + AddRoll);
        _headRoot = new Transform3D(look, hip + spine * neckLocal);
        _head.Transform = new Transform3D(spine.Inverse() * look, neckLocal);
        if (_curtain != null) _curtain.RotationDegrees = new Vector3(Mathf.Clamp(0.8f * (pitch - lean), -22f, 42f), 0f, 0f);

        for (int k = 0; k < 2; k++) Arm(k, hip, spine);

        _penFlat = MeshKit.Damp(_penFlat, PenSpin != 0f ? 1f : 0f, 12f, dt);
        bool inHand = Pen && Props, onTop = !Pen && Props;
        if (_penHand.Visible != inHand) _penHand.Visible = inHand;
        if (_penDesk.Visible != onTop) _penDesk.Visible = onTop;
        if (Pen) _penHand.Basis = Rot(Vector3.Up, PenSpin) * Rot(Vector3.Right, Mathf.Lerp(48f, 88f, _penFlat));
        if (_phone.Visible != Phone) _phone.Visible = Phone;

        bool book = Notebook != Book.Gone && Props;
        if (_book.Visible != book) _book.Visible = book;
        _bookK = Notebook == Book.Desk ? 0f : MeshKit.Damp(_bookK, 1f, 14f, dt);
        var onDesk = new Transform3D(Rot(Vector3.Up, 4f), new Vector3(0.01f, 0.7405f, -0.560f));
        _book.Transform = _bookK <= 0f ? onDesk : onDesk.InterpolateWith(
            _hand[BagSide < 0f ? 0 : 1].Transform * new Transform3D(Rot(Vector3.Up, 90f), new Vector3(0f, -0.042f, -0.11f)), _bookK);

        _bagK = MeshKit.Damp(_bagK, BagLift, 7f, dt);
        var rest = new Vector3(BagSide * 0.43f, 0f, 0.12f);
        float bagTurn = Mathf.Lerp(BagSide * -14f, 0f, _bagK);
        _bag.Transform = new Transform3D(
            (Rot(Vector3.Up, bagTurn) * Rot(Vector3.Right, Mathf.Lerp(-7f, 0f, _bagK))).Scaled(Vector3.One * Mathf.Lerp(1f, 0.85f, _bagK)),
            rest.Lerp(new Vector3(0f, 0.585f + 0.64f * _rise, -0.195f - 0.2f * _rise), _bagK) + Vector3.Up * (0.22f * Mathf.Sin(_bagK * Mathf.Pi)));

        ApplyFace();
        ApplyExtras(dt);
    }

    /// Nogi ruszają się tylko u spóźnionego: na siedząco zostają takie, jak je zbudowano.
    void Legs(float stand)
    {
        if (stand <= 0f && !_legsUp) return;
        _legsUp = stand > 0f;
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f;
            // pierwsza połowa cyklu: stopa stoi i zostaje z tyłu, druga: przenoszona górą do przodu
            float u = Mathf.PosMod(Gait / Mathf.Tau + 0.5f * k, 1f), f, lift = 0f;
            if (u < 0.5f) f = 1f - 4f * u;
            else
            {
                float w = 2f * u - 1f;
                f = -1f + 2f * w * w * (3f - 2f * w);
                lift = Mathf.Sin(w * Mathf.Pi);
            }
            var ankle = SeatAnkle(s).Lerp(new Vector3(s * 0.075f, 0.14f + 0.13f * lift, -Stride * f), stand);
            if (Lay > 0f) ankle = ankle.Lerp(k == 0 ? AnkleL : AnkleR, Lay);
            var hip = new Vector3(s * 0.085f, 0.505f + _rise, 0.03f * (1f - stand));
            var d = ankle - hip;
            float len = Mathf.Clamp(d.Length(), 0.1f, 2f * LegLen - 0.004f);
            var dir = d.Normalized();
            ankle = hip + dir * len;
            var pole = new Vector3(s * 0.12f, 0.3f, -1f);
            var knee = hip + dir * (len * 0.5f) + (pole - dir * pole.Dot(dir)).Normalized() * Mathf.Sqrt(LegLen * LegLen - 0.25f * len * len);
            _thigh[k].Transform = new Transform3D(Along(knee - hip), (hip + knee) * 0.5f);
            _shin[k].Transform = new Transform3D(Along(ankle - knee), (knee + ankle) * 0.5f);
            var toes = Rot(Vector3.Right, -(25f + 20f * lift) * stand);                                     // na palcach
            if (Lay > 0f) toes = toes.Slerp(Rot(Vector3.Up, -34f * s) * Rot(Vector3.Right, -12f), Lay);
            _foot[k].Transform = new Transform3D(toes, ankle);
        }
    }

    void ApplyExtras(float dt)
    {
        _glowK = MeshKit.Damp(_glowK, Glow, 8f, dt);
        _faceMat.EmissionEnergyMultiplier = _glowK;

        _starK = MeshKit.Damp(_starK, Stars, 7f, dt);
        bool stars = _starK > 0.02f;
        if (stars && _stars == null) BuildStars();
        if (_stars != null)
        {
            if (_stars.Visible != stars) _stars.Visible = stars;
            if (stars)
            {
                _stars.Transform = new Transform3D(Rot(Vector3.Back, 9f * Mathf.Sin(_time * 1.9f)) * Rot(Vector3.Up, _time * 140f), HeadCenter + new Vector3(0f, 0.225f, 0f));
                for (int i = 0; i < _stars.GetChildCount(); i++)
                {
                    float a = i * Mathf.Tau / StarCount, r = 0.165f * _starK;
                    var star = _stars.GetChild<Node3D>(i);
                    star.Position = new Vector3(Mathf.Sin(a) * r, 0.022f * Mathf.Sin(_time * 5f + a * 2f), Mathf.Cos(a) * r);
                    star.RotationDegrees = new Vector3(0f, Mathf.RadToDeg(a) + 30f * Mathf.Sin(_time * 3f + i), _time * 90f + i * 40f);
                    star.Scale = Vector3.One * _starK;
                }
            }
        }

        if (Ring && _ring == null) BuildRing();
        if (_ring == null) return;
        if (_ring.Visible != Ring) _ring.Visible = Ring;
        if (!Ring) return;
        _ring.Transform = RingAt;
        _ringMat!.EmissionEnergyMultiplier = 0.25f + 3.2f * RingGlow;
    }

    void Arm(int k, Vector3 hip, Basis spine)
    {
        int o = (int)(k == 0 ? Ch.LX : Ch.RX);
        float s = k == 0 ? -1f : 1f;
        var shoulder = hip + spine * new Vector3(s * _shoulderX, ShoulderY * _tall, 0.005f);
        var d = new Vector3(_x[o], _x[o + 1], _x[o + 2]) + (k == 0 ? AddL : AddR) - shoulder;
        float len = Mathf.Clamp(d.Length(), 0.06f, UpperLen + ForeLen - 0.004f);
        var dir = d.LengthSquared() > 1e-6f ? d.Normalized() : Vector3.Down;
        var wrist = shoulder + dir * len;

        float along = (UpperLen * UpperLen - ForeLen * ForeLen + len * len) / (2f * len);
        float h = Mathf.Sqrt(Mathf.Max(0f, UpperLen * UpperLen - along * along));
        // łokieć: przy ławce na zewnątrz (nad blatem), przy twarzy w dół
        float high = wrist.Y - _rise, up = Mathf.SmoothStep(0.82f, 1f, high);
        var pole = new Vector3(s * Mathf.Lerp(0.9f, 0.55f, up), Mathf.Lerp(-0.3f, -0.85f, up), Mathf.Lerp(0.35f, -0.25f, up));
        if (wrist.Z > 0.1f)   // ramię przewieszone przez oparcie: łokieć w bok, przedramię zwisa
            pole = pole.Lerp(new Vector3(s, 0.8f, 0f), Mathf.SmoothStep(0.1f, 0.2f, wrist.Z) * (1f - Mathf.SmoothStep(0.78f, 0.88f, high)));
        var perp = pole - dir * pole.Dot(dir);
        perp = perp.LengthSquared() > 1e-5f ? perp.Normalized() : Vector3.Back;
        var elbow = shoulder + dir * along + perp * h;

        _upper[k].Transform = new Transform3D(Along(elbow - shoulder), shoulder);
        _fore[k].Transform = new Transform3D(Along(wrist - elbow), elbow);
        _hand[k].Transform = new Transform3D(Euler(_x[o + 3], _x[o + 4], _x[o + 5]), wrist);

        float fist = Mathf.Clamp(_x[o + 6], 0f, 2f), curl = Mathf.Min(fist, 1f), thumb = Mathf.Max(0f, fist - 1f);
        float point = Mathf.Clamp(Now(k == 0 ? Ch.LIndex : Ch.RIndex), 0f, 1f);
        _fingers[k].RotationDegrees = new Vector3(-155f * curl, 0f, 0f);
        _index[k].RotationDegrees = new Vector3(-155f * curl * (1f - point), 0f, 0f);
        _thumb[k].RotationDegrees = new Vector3(0f, s * Mathf.Lerp(30f, 88f, thumb), 0f);
    }

    void ApplyFace()
    {
        float lid = Now(Ch.Lid) * (_blink > 0f ? 0.05f : 1f), wink = Now(Ch.Wink);
        var pupil = new Vector3(Mathf.Clamp(Now(Ch.PupX), -1f, 1f) * 0.0085f, Mathf.Clamp(Now(Ch.PupY), -1f, 1f) * 0.009f, -0.0095f);
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f;
            float open = Mathf.Clamp(k == 1 ? lid * (1f - wink) : lid, 0.05f, 1.35f);
            _eye[k].Scale = new Vector3(1f, open, 1f);
            _pupil[k].Position = pupil - new Vector3(s * 0.0095f * Now(Ch.Cross), 0f, 0f);
            _brow[k].Position = new Vector3(s * 0.043f, _browY + 0.015f * Now(Ch.BrowUp), _browZ);
            _brow[k].RotationDegrees = new Vector3(0f, 0f, s * (22f * Now(Ch.BrowTilt) - 3f));
            _lip[k].RotationDegrees = new Vector3(0f, s * -14f, s * 28f * Now(Ch.Smile));
        }
        float hole = Mathf.Clamp(Now(Ch.MouthOpen), 0f, 1f);
        _mouthHole.Visible = hole > 0.06f;
        // przy uśmiechu otwarte usta siedzą nad wargą, w grymasie pod nią
        float mouthY = Mathf.Lerp(-0.076f, -0.060f, Mathf.Clamp(Now(Ch.Smile), 0f, 1f));
        _mouthHole.Position = new Vector3(0f, mouthY, FaceZ(0f, mouthY) + 0.004f);
        _mouthHole.Scale = new Vector3(0.030f + 0.012f * hole, 0.004f + 0.038f * hole, 0.014f);
        if (_lens != null) _lens.EmissionEnergyMultiplier = 2.4f * Glint;
        if (_specs != null)
        {
            float q = Now(Ch.Specs);
            _specs.Transform = new Transform3D(Rot(Vector3.Back, -21f * q) * Rot(Vector3.Right, 6f * q), new Vector3(0.005f * q, -0.012f * q, 0f));
        }
    }

    // ---------- budowa ----------

    public void Build(StudentLook l)
    {
        _wide = l.Wide; _tall = l.Tall; _shoulderX = 0.178f * l.Wide; BagSide = l.BagSide;
        BuildLegs(l);
        BuildTrunk(l);
        BuildHead(l);
        for (int k = 0; k < 2; k++) BuildArm(l, k);
        BuildProps(l);
        ResetPose(1);
    }

    static MeshInstance3D Blob(Node3D p, Vector3 size, Color c, Vector3 pos, Vector3? rot = null)
    {
        var m = MeshKit.Add(p, Sphere, MeshKit.Mat(c), pos, rot);
        m.Scale = size;
        if (size.X < 0.05f && size.Y < 0.05f) m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;   // drobiazgi bez cienia
        return m;
    }

    void BuildLegs(StudentLook l)
    {
        for (int k = 0; k < 2; k++)
        {
            // uda pod ławką, piszczele lekko różnie ustawione
            float s = k == 0 ? -1f : 1f;
            var hip = new Vector3(s * 0.085f, 0.505f, 0.03f);
            var knee = new Vector3(s * 0.115f, 0.505f, -0.39f);
            var ankle = SeatAnkle(s);
            _thigh[k] = Limb(hip, knee, 0.075f * Mathf.Lerp(1f, l.Wide, 0.6f), l.Trousers);
            _shin[k] = Limb(knee, ankle, 0.055f, l.Trousers);
            _foot[k] = MeshKit.Pivot(this, ankle, k == 0 ? "StopaL" : "StopaP");
            Blob(_foot[k], new Vector3(0.095f, 0.08f, 0.24f), Palette.Paper.Lerp(l.Accent, 0.35f), new Vector3(0f, -0.040f, -0.045f));
            MeshKit.Box(_foot[k], new Vector3(0.085f, 0.022f, 0.23f), Palette.Ink, new Vector3(0f, -0.073f, -0.045f));
        }
    }

    const float LegLen = 0.421f;

    Vector3 SeatAnkle(float s) => new(s * 0.12f + 0.02f * BagSide, 0.085f, -0.36f + 0.05f * s * BagSide);

    MeshInstance3D Limb(Vector3 a, Vector3 b, float r, Color c)
    {
        var m = MeshKit.Capsule(this, r, a.DistanceTo(b) + 2f * r, c, (a + b) * 0.5f);
        m.Basis = Along(b - a);
        return m;
    }

    // przekroje tułowia od bioder do szyi
    static readonly float[] TrunkY = { -0.07f, 0f, 0.10f, 0.22f, 0.33f, 0.40f, 0.445f, 0.48f, 0.505f, 0.53f };
    static readonly float[] TrunkW = { 0.150f, 0.178f, 0.172f, 0.172f, 0.186f, 0.188f, 0.165f, 0.105f, 0.066f, 0.056f };
    static readonly float[] TrunkD = { 0.118f, 0.132f, 0.130f, 0.124f, 0.122f, 0.112f, 0.098f, 0.080f, 0.062f, 0.054f };

    Vector3 TrunkAt(float phi, float y, float grow = 0f)
    {
        float w = Profile(TrunkY, TrunkW, y) * _wide + grow, d = Profile(TrunkY, TrunkD, y) * (0.5f + 0.5f * _wide) + grow;
        float q = (y - 0.33f) / 0.13f, back = 0.018f * Mathf.Exp(-q * q);   // lekko okrągłe plecy
        return new Vector3(w * SignPow(Mathf.Sin(phi), 0.8f), y * _tall, -d * SignPow(Mathf.Cos(phi), 0.8f) + back);
    }

    void BuildTrunk(StudentLook l)
    {
        _trunk = MeshKit.Pivot(this, new Vector3(0f, HipY, HipZ), "Tulow");
        var (body, _) = Fabric(l);
        MeshKit.Add(_trunk, Surf(28, 20, (phi, v) =>
        {
            var p = TrunkAt(phi, Mathf.Lerp(0.53f, -0.07f, v));
            return v <= 0f || v >= 1f ? new Vector3(0f, p.Y, 0f) : p;
        }), body, Vector3.Zero);
        MeshKit.Cyl(_trunk, 0.046f, 0.052f, 0.13f, l.Skin, new Vector3(0f, 0.515f * l.Tall, 0.006f));

        float top = l.Tall;
        var dark = l.Top.Darkened(0.18f);
        switch (l.Cut)
        {
            case StudentTop.Hoodie:
                if (l.Style != StudentHair.HoodUp)
                {
                    // kaptur na plecach: wałek wokół szyi, grubszy z tyłu, i zwężający się worek ze szwem
                    MeshKit.Add(_trunk, Tube(28, v => HoodRing(v * Mathf.Tau, top), v => HoodThick(v * Mathf.Tau), Vector3.Up, 1.15f, false), MeshKit.Mat(l.Top), Vector3.Zero);
                    MeshKit.Add(_trunk, Surf(24, 14, (phi, v) => HoodSack(phi, v)), MeshKit.Mat(l.Top), Vector3.Zero);
                    MeshKit.Add(_trunk, Tube(16, v => HoodSack(Mathf.Pi, Mathf.Lerp(0.12f, 0.97f, v)), _ => 0.0035f, Vector3.Right, 1f, true), MeshKit.Mat(dark), Vector3.Zero);
                    Blob(_trunk, new Vector3(0.125f, 0.035f, 0.075f), dark.Darkened(0.35f), new Vector3(0f, 0.482f * top, 0.088f), new Vector3(-14f, 0f, 0f));
                }
                else
                    MeshKit.Add(_trunk, Tube(28, v => HoodRing(v * Mathf.Tau, top), v => 0.9f * HoodThick(v * Mathf.Tau), Vector3.Up, 1.3f, false), MeshKit.Mat(l.Top), Vector3.Zero);
                foreach (float s in new[] { -1f, 1f })
                    MeshKit.Capsule(_trunk, 0.004f, 0.13f, l.Accent, TrunkAt(s * 0.15f, 0.385f, 0.006f), new Vector3(-6f, 0f, s * 4f));
                Blob(_trunk, new Vector3(0.22f, 0.11f, 0.05f), dark, new Vector3(0f, 0.10f * top, -0.115f));
                break;
            case StudentTop.Vest:
                MeshKit.Add(_trunk, Tube(24, v => Collar(v * Mathf.Tau, 0.066f, 0.492f * top), _ => 0.013f, Vector3.Up, 1.7f, false), MeshKit.Mat(l.Accent), Vector3.Zero);
                foreach (float s in new[] { -1f, 1f })
                {
                    MeshKit.Box(_trunk, new Vector3(0.055f, 0.012f, 0.045f), l.Accent, new Vector3(s * 0.034f, 0.478f * top, -0.082f), new Vector3(-38f, s * 22f, 0f));
                    Blob(_trunk, new Vector3(0.040f, 0.028f, 0.018f), Palette.Red, new Vector3(s * 0.020f, 0.462f * top, -0.104f), new Vector3(0f, 0f, s * 14f));
                }
                Blob(_trunk, new Vector3(0.016f, 0.018f, 0.020f), Palette.Red.Darkened(0.25f), new Vector3(0f, 0.462f * top, -0.106f));
                break;
            case StudentTop.Coat:
                BuildCoat(l, top);
                break;
            default:
                MeshKit.Add(_trunk, Tube(24, v => Collar(v * Mathf.Tau, 0.064f, 0.496f * top), _ => 0.014f, Vector3.Up, l.Cut == StudentTop.Pattern ? 2f : 1.2f, false), MeshKit.Mat(dark), Vector3.Zero);
                break;
        }
        // ściągacz u dołu
        MeshKit.Add(_trunk, Tube(28, v => TrunkAt(v * Mathf.Tau, 0.005f), _ => 0.012f, Vector3.Up, 2.2f, false), MeshKit.Mat(l.Cut == StudentTop.Plaid ? l.Accent : dark), Vector3.Zero);

        // nadruk nad oparciem krzesła
        if (l.BackText != "") Print(l.BackText, 0.040f, 0.418f, -16f, l.Accent);
        if (l.BackSmall != "") Print(l.BackSmall, 0.014f, 0.380f, -7f, l.Accent);
    }

    static readonly Color SnowWhite = new("f3f7fa");

    /// Puchówka z pikowanych wałków i szalik, jeden koniec z przodu, drugi przerzucony na plecy.
    void BuildCoat(StudentLook l, float top)
    {
        MeshKit.Add(_trunk, Surf(28, 44, (phi, v) =>
        {
            float y = Mathf.Lerp(0.455f, -0.085f, v), puff = Mathf.Sqrt(Mathf.Abs(Mathf.Sin(Mathf.Pi * (y + 0.085f) / 0.09f)));
            return v <= 0f || v >= 1f ? new Vector3(0f, y * _tall, 0f) : TrunkAt(phi, y, 0.010f + 0.016f * puff);
        }), MeshKit.Mat(l.Top, 0.6f), Vector3.Zero);
        MeshKit.Capsule(_trunk, 0.005f, 0.36f, Palette.MetalLight, new Vector3(0f, 0.20f * top, TrunkAt(0f, 0.20f, 0.027f).Z));

        var wool = MeshKit.Mat(l.Accent, 0.95f);
        MeshKit.Add(_trunk, Tube(24, v => Collar(v * Mathf.Tau, 0.080f, 0.503f * top), _ => 0.026f, Vector3.Up, 1.2f, false), wool, Vector3.Zero);
        MeshKit.Add(_trunk, Tube(24, v => Collar(v * Mathf.Tau, 0.092f, 0.468f * top) + new Vector3(0f, 0.012f * Mathf.Sin(v * Mathf.Tau), 0f), _ => 0.025f, Vector3.Up, 1.1f, false), wool, Vector3.Zero);
        ScarfEnd(l, 0.42f, 0.345f, 8f);
        ScarfEnd(l, Mathf.Pi - 0.45f, 0.335f, -9f);

        if (!l.Snow) return;
        foreach (float s in new[] { -1f, 1f })
        {
            Blob(_trunk, new Vector3(0.085f, 0.024f, 0.070f), SnowWhite, new Vector3(s * 0.125f, 0.462f * top, 0.010f), new Vector3(0f, 0f, s * -14f));
            Blob(_trunk, new Vector3(0.050f, 0.020f, 0.045f), SnowWhite, new Vector3(s * 0.095f, 0.466f * top, 0.055f));
        }
    }

    void ScarfEnd(StudentLook l, float phi, float y, float tilt)
    {
        var p = MeshKit.Pivot(_trunk, TrunkAt(phi, y, 0.036f), "Szalik");
        p.RotationDegrees = new Vector3(0f, 0f, tilt);
        MeshKit.Box(p, new Vector3(0.066f, 0.210f, 0.018f), l.Accent, Vector3.Zero);
        MeshKit.Box(p, new Vector3(0.068f, 0.018f, 0.020f), Palette.Paper, new Vector3(0f, -0.060f, 0f));
        MeshKit.Box(p, new Vector3(0.068f, 0.018f, 0.020f), Palette.Paper, new Vector3(0f, -0.088f, 0f));
        for (int i = 0; i < 5; i++)
            MeshKit.Box(p, new Vector3(0.007f, 0.034f, 0.007f), l.Accent, new Vector3((i - 2) * 0.0145f, -0.120f, 0f), new Vector3(0f, 0f, (i - 2) * 4f));
    }

    void Print(string text, float height, float y, float tilt, Color c)
    {
        float z = TrunkAt(Mathf.Pi, y).Z;
        _trunk.AddChild(new Label3D
        {
            Text = text, FontSize = 64, PixelSize = height / 64f, Modulate = c, OutlineSize = 0, Shaded = true, DoubleSided = false,
            Position = new Vector3(0f, y * _tall, z + 0.008f), RotationDegrees = new Vector3(tilt, 0f, 0f),
        });
    }

    static Vector3 HoodRing(float phi, float tall)
    {
        float k = (1f - Mathf.Cos(phi)) * 0.5f;   // 0 z przodu, 1 z tyłu
        return new Vector3(Mathf.Sin(phi) * (0.074f + 0.016f * k), (0.482f - 0.020f * (1f - k)) * tall, -Mathf.Cos(phi) * (0.072f + 0.030f * k));
    }

    /// Opuszczony kaptur: łza na plecach, v = 0 u szyi, 1 na czubku.
    Vector3 HoodSack(float phi, float v)
    {
        float y = Mathf.Lerp(0.480f, 0.295f, v), k = v <= 0f || v >= 1f ? 0f : Mathf.Pow(1f - Mathf.Pow(v, 2.2f), 0.6f) * Mathf.Min(1f, 0.6f + 4f * v);
        float back = TrunkAt(Mathf.Pi, Mathf.Min(y, 0.43f)).Z;
        return new Vector3(0.112f * k * Mathf.Sin(phi), y * _tall, back - 0.004f - 0.036f * k * Mathf.Cos(phi));
    }

    static float HoodThick(float phi) => Mathf.Lerp(0.017f, 0.038f, Mathf.Pow((1f - Mathf.Cos(phi)) * 0.5f, 1.5f));

    static Vector3 Collar(float phi, float r, float y) =>
        new(Mathf.Sin(phi) * r, y + 0.008f * -Mathf.Cos(phi), -Mathf.Cos(phi) * r * 0.98f + 0.004f);

    /// Materiał tułowia i rękawów.
    static (Material body, Material sleeve) Fabric(StudentLook l)
    {
        if (l.Cut == StudentTop.Vest) return (MeshKit.Mat(l.Top), MeshKit.Mat(l.Accent));
        if (l.Cut is StudentTop.Hoodie or StudentTop.Crew or StudentTop.Coat) return (MeshKit.Mat(l.Top), MeshKit.Mat(l.Top));
        ImageTexture tex;
        Vector3 body, sleeve;
        if (l.Cut == StudentTop.Plaid)
        {
            tex = Tex(32, 32, (x, y) =>
            {
                var c = l.Top;
                if (x is >= 4 and < 14) c = c.Darkened(0.28f);
                if (y is >= 4 and < 14) c = c.Darkened(0.28f);
                if (x is 22 or 23 || y is 22 or 23) c = c.Lerp(l.Accent, 0.65f);
                return c;
            });
            body = new Vector3(12f, 6f, 1f); sleeve = new Vector3(4f, 4f, 1f);
        }
        else
        {
            // sweter: paski i zygzak
            tex = Tex(16, 64, (x, y) =>
            {
                int zig = Math.Abs(x % 16 - 8);
                bool on = y is >= 3 and < 7 or >= 29 and < 33 || Math.Abs(y - (12 + zig)) < 3 || (y is >= 44 and < 48 && x % 8 < 4);
                return on ? l.Accent : l.Top;
            });
            body = new Vector3(16f, 3f, 1f); sleeve = new Vector3(5f, 2f, 1f);
        }
        return (Textured(tex, body), Textured(tex, sleeve));
    }

    static StandardMaterial3D Textured(Texture2D tex, Vector3 scale)
    {
        var m = MeshKit.NewMat(Colors.White, 0.95f);
        m.AlbedoTexture = tex;
        m.Uv1Scale = scale;
        return m;
    }

    static ImageTexture Tex(int w, int h, Func<int, int, Color> f)
    {
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                img.SetPixel(x, y, f(x, y));
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    void BuildArm(StudentLook l, int k)
    {
        float s = k == 0 ? -1f : 1f, fat = Mathf.Lerp(1f, l.Wide, 0.7f) * (l.Cut == StudentTop.Coat ? 1.2f : 1f);
        var (_, sleeve) = Fabric(l);
        var cuff = l.Cut == StudentTop.Vest ? l.Accent.Darkened(0.08f) : l.Top.Darkened(0.2f);
        float ru = 0.057f * fat, rf = 0.044f * fat;

        _upper[k] = MeshKit.Pivot(this, Vector3.Zero, k == 0 ? "RamieL" : "RamieP");
        MeshKit.Add(_upper[k], new CapsuleMesh { Radius = ru, Height = UpperLen + 2f * ru, RadialSegments = 16, Rings = 5 }, sleeve, new Vector3(0f, UpperLen * 0.5f, 0f));

        _fore[k] = MeshKit.Pivot(this, Vector3.Zero, k == 0 ? "PrzedramieL" : "PrzedramieP");
        float end = ForeLen - 0.022f;
        MeshKit.Add(_fore[k], new CapsuleMesh { Radius = rf, Height = end + rf, RadialSegments = 16, Rings = 5 }, sleeve, new Vector3(0f, (end - rf) * 0.5f, 0f));
        MeshKit.Cyl(_fore[k], 0.036f, 0.041f * fat, 0.034f, cuff, new Vector3(0f, end - 0.012f, 0f));
        MeshKit.Cyl(_fore[k], 0.021f, 0.024f, 0.05f, l.Skin, new Vector3(0f, ForeLen - 0.012f, 0f));

        _hand[k] = MeshKit.Pivot(this, Vector3.Zero, k == 0 ? "DlonL" : "DlonP");
        Blob(_hand[k], new Vector3(0.066f, 0.034f, 0.082f), l.Skin, new Vector3(0f, 0f, -0.036f));
        _fingers[k] = MeshKit.Pivot(_hand[k], new Vector3(0f, 0f, -0.068f));
        _index[k] = MeshKit.Pivot(_hand[k], new Vector3(0f, 0f, -0.068f));
        int first = k == 0 ? 3 : 0;      // wskazujący: najbliżej kciuka
        for (int i = 0; i < 4; i++)
            MeshKit.Capsule(i == first ? _index[k] : _fingers[k], 0.0088f, i is 0 or 3 ? 0.062f : 0.070f, l.Skin, new Vector3((i - 1.5f) * 0.0155f, 0f, -0.026f), new Vector3(90f, 0f, 0f));
        _thumb[k] = MeshKit.Pivot(_hand[k], new Vector3(-s * 0.024f, 0f, -0.032f));
        MeshKit.Capsule(_thumb[k], 0.0105f, 0.066f, l.Skin, new Vector3(0f, 0f, -0.024f), new Vector3(90f, 0f, 0f));
    }

    // ---------- głowa ----------

    static Vector3 Dir(float phi, float theta) =>
        new(Mathf.Sin(theta) * Mathf.Sin(phi), Mathf.Cos(theta), -Mathf.Sin(theta) * Mathf.Cos(phi));

    /// Punkt na czaszce w kierunku n, z węższą szczęką; grow = odsunięcie na włosy.
    static Vector3 SkullAt(Vector3 n, float grow)
    {
        float jaw = n.Y < 0f ? 1f - 0.24f * n.Y * n.Y : 1f;
        return new Vector3(n.X * (SkullR.X + grow) * jaw, n.Y * (SkullR.Y + grow), n.Z * (SkullR.Z + grow) * (n.Z > 0f ? jaw : 1f));
    }

    /// Głębokość twarzy w punkcie (x, y) od środka czaszki.
    static float FaceZ(float x, float y)
    {
        float ny = y / SkullR.Y, jaw = ny < 0f ? 1f - 0.24f * ny * ny : 1f, nx = x / (SkullR.X * jaw);
        return -SkullR.Z * Mathf.Sqrt(Mathf.Max(0.05f, 1f - nx * nx - ny * ny));
    }

    static ImageTexture? _screenLight;

    void BuildHead(StudentLook l)
    {
        _head = MeshKit.Pivot(_trunk, new Vector3(0f, NeckY * _tall, 0f), "Glowa");
        var skull = _skull = MeshKit.Pivot(_head, new Vector3(0f, SkullY, 0f), "Czaszka");
        // własny materiał twarzy: emisja świeci tylko od ekranu telefonu
        _faceMat = MeshKit.NewMat(l.Skin);
        _faceMat.EmissionEnabled = true;
        _faceMat.EmissionTexture = _screenLight ??= Tex(64, 32, (x, y) =>
        {
            float front = Mathf.Max(0f, Mathf.Cos(x * Mathf.Tau / 64f)), q = ((y + 0.5f) * Mathf.Pi / 32f - 1.85f) / 0.75f;
            return new Color(0.50f, 0.74f, 1f) * (front * Mathf.Sqrt(front) * Mathf.Exp(-q * q));
        });
        _faceMat.EmissionEnergyMultiplier = 0f;
        MeshKit.Add(skull, Surf(28, 18, (phi, v) => SkullAt(Dir(phi, v * Mathf.Pi), 0f)), _faceMat, Vector3.Zero);

        var browColor = l.Hair.Darkened(0.25f);
        _browY = 0.052f; _browZ = FaceZ(0.043f, 0.052f) - 0.006f;
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f;
            _eye[k] = MeshKit.Pivot(skull, new Vector3(s * 0.042f, 0.014f, FaceZ(0.042f, 0.014f) + 0.003f));
            Blob(_eye[k], new Vector3(0.041f, 0.046f, 0.026f), new Color("f8f5ec"), Vector3.Zero);
            _pupil[k] = Blob(_eye[k], new Vector3(0.019f, 0.022f, 0.012f), Palette.Ink, new Vector3(0f, 0f, -0.0095f));
            _brow[k] = MeshKit.Pivot(skull, new Vector3(s * 0.043f, _browY, _browZ));
            MeshKit.Capsule(_brow[k], 0.0062f * l.Brow, 0.046f, browColor, Vector3.Zero, new Vector3(0f, s * -16f, 90f));
            Blob(skull, new Vector3(0.030f, 0.058f, 0.042f), l.Skin.Darkened(0.05f), new Vector3(s * 0.107f, -0.004f, 0.006f), new Vector3(0f, s * -18f, 0f));
            _lip[k] = MeshKit.Pivot(skull, new Vector3(0f, -0.068f, FaceZ(0f, -0.068f) - 0.003f));
            MeshKit.Box(_lip[k], new Vector3(0.024f, 0.0065f, 0.007f), new Color("7a3b34"), new Vector3(s * 0.0115f, 0f, 0f));
        }
        Blob(skull, new Vector3(0.028f, 0.040f, 0.038f), l.Skin.Darkened(0.07f), new Vector3(0f, -0.022f, FaceZ(0f, -0.022f) - 0.006f));
        _mouthHole = Blob(skull, new Vector3(0.03f, 0.03f, 0.014f), new Color("4a1f1c"), new Vector3(0f, -0.076f, FaceZ(0f, -0.076f)));
        if (l.Beard)
        {
            Blob(skull, new Vector3(0.140f, 0.085f, 0.105f), l.Skin.Lerp(l.Hair, 0.6f), new Vector3(0f, -0.103f, -0.052f));
            Blob(skull, new Vector3(0.050f, 0.011f, 0.012f), l.Skin.Lerp(l.Hair, 0.6f), new Vector3(0f, -0.052f, FaceZ(0f, -0.052f) - 0.001f));
        }

        BuildHair(l, skull);
        if (l.Glasses) BuildGlasses(skull);
        if (l.Headphones) BuildHeadphones(l, skull);
    }

    /// Czepek włosów: jak nisko schodzi (kąt od czubka) z przodu, z boku i z tyłu.
    static ArrayMesh HairShell(float grow, float front, float side, float back, Func<float, float, float>? bump = null)
    {
        const int nv = 14;
        return Surf(44, nv, (phi, v) =>
        {
            float max = HairEdge(phi, front, side, back);
            float th = max * Mathf.Min(1f, v * nv / (nv - 1f));
            float g = v >= 1f ? -0.012f : grow + (bump == null ? 0f : bump(phi, th) * Mathf.Min(1f, 2f * Mathf.Sin(th)));
            return SkullAt(Dir(phi, th), g);
        });
    }

    static float HairEdge(float phi, float front, float side, float back)
    {
        float c = Mathf.Cos(phi), k = Mathf.Abs(c);
        return Mathf.DegToRad(Mathf.Lerp(side, c > 0f ? front : back, k * k * (3f - 2f * k)));
    }

    void BuildHair(StudentLook l, Node3D skull)
    {
        var hair = MeshKit.Mat(l.Hair, 0.7f);
        var under = MeshKit.Mat(l.Hair.Lerp(l.Skin, 0.35f), 0.9f);
        switch (l.Style)
        {
            case StudentHair.Short:
                // podcięty tył, gęstsza góra i krzywa grzywka
                MeshKit.Add(skull, HairShell(0.005f, 60f, 90f, 124f), under, Vector3.Zero);
                MeshKit.Add(skull, HairShell(0.017f, 56f, 74f, 98f, (p, t) => 0.005f * Mathf.Cos(5f * p + 0.7f) + 0.004f * Mathf.Cos(9f * p)), hair, Vector3.Zero);
                for (int i = 0; i < 5; i++)
                {
                    float a = (i - 2) * 0.34f + 0.12f;
                    Blob(skull, new Vector3(0.052f, 0.034f, 0.060f), l.Hair, SkullAt(Dir(a, 0.92f), 0.012f), new Vector3(-24f, -Mathf.RadToDeg(a) + 20f, 12f));
                }
                break;

            case StudentHair.Slick:
                // ulizane: ślady grzebienia, przedziałek, połysk
                MeshKit.Add(skull, HairShell(0.010f, 50f, 86f, 122f, (p, t) =>
                {
                    float x = Mathf.Sin(t) * Mathf.Sin(p), q = (x + 0.40f) / 0.05f;
                    return 0.0028f * Mathf.Cos(52f * x) - (Mathf.Cos(p) > -0.3f ? 0.009f * Mathf.Exp(-q * q) : 0f);
                }), MeshKit.Mat(l.Hair, 0.28f), Vector3.Zero);
                break;

            case StudentHair.Bun:
                MeshKit.Add(skull, HairShell(0.012f, 53f, 90f, 114f, (p, t) => 0.002f * Mathf.Cos(16f * p)), hair, Vector3.Zero);
                Blob(skull, new Vector3(0.118f, 0.108f, 0.112f), l.Hair, new Vector3(0f, 0.118f, 0.118f));
                MeshKit.Add(skull, Tube(30, v =>
                {
                    float a = v * Mathf.Tau * 1.75f, r = Mathf.Lerp(0.050f, 0.016f, v);
                    return new Vector3(Mathf.Cos(a) * r, 0.118f + Mathf.Sin(a) * r, 0.136f + 0.036f * v);
                }, _ => 0.013f, Vector3.Back, 1f, true), MeshKit.Mat(l.Hair.Lightened(0.08f), 0.7f), Vector3.Zero);
                MeshKit.Add(skull, new TorusMesh { InnerRadius = 0.034f, OuterRadius = 0.048f, Rings = 20, RingSegments = 8 }, MeshKit.Mat(Palette.Red), new Vector3(0f, 0.090f, 0.084f), new Vector3(48f, 0f, 0f));
                // ołówek wbity w kok
                var pencil = MeshKit.Pivot(skull, new Vector3(0f, 0.122f, 0.118f));
                pencil.RotationDegrees = new Vector3(18f, 0f, 62f);
                MeshKit.Cyl(pencil, 0.0052f, 0.0052f, 0.20f, Palette.Clothes[2], Vector3.Zero, null, 6);
                MeshKit.Cyl(pencil, 0.0055f, 0.0055f, 0.014f, Palette.Clothes[7], new Vector3(0f, 0.107f, 0f), null, 8);
                MeshKit.Cyl(pencil, 0.0052f, 0.0008f, 0.018f, Palette.Paper, new Vector3(0f, -0.109f, 0f), null, 6);
                foreach (float s in new[] { -1f, 1f })   // niesforne kosmyki
                    MeshKit.Capsule(skull, 0.0045f, 0.055f, l.Hair, new Vector3(s * 0.038f, -0.092f, 0.092f), new Vector3(18f, 0f, s * 10f));
                break;

            case StudentHair.Beanie:
                MeshKit.Add(skull, HairShell(0.009f, 54f, 98f, 122f, (p, t) => 0.003f * Mathf.Cos(11f * p)), hair, Vector3.Zero);
                MeshKit.Add(skull, HairShell(0.021f, 49f, 70f, 90f, (p, t) => 0.0022f * Mathf.Cos(26f * p) + 0.026f * Mathf.Sin(2f * t) * Mathf.Max(0f, -Mathf.Cos(p))), MeshKit.Mat(l.Accent, 0.95f), Vector3.Zero);
                MeshKit.Add(skull, Tube(40, v => SkullAt(Dir(v * Mathf.Tau, HairEdge(v * Mathf.Tau, 46f, 67f, 87f)), 0.021f), _ => 0.013f, Vector3.Up, 2.1f, false), MeshKit.Mat(l.Accent.Darkened(0.12f), 0.95f), Vector3.Zero);
                MeshKit.Box(skull, new Vector3(0.034f, 0.026f, 0.004f), Palette.Paper, SkullAt(Dir(Mathf.Pi * 0.80f, HairEdge(Mathf.Pi * 0.80f, 46f, 67f, 87f)), 0.036f), new Vector3(0f, 36f, 0f));
                if (!l.Snow) break;
                Blob(skull, new Vector3(0.066f, 0.060f, 0.066f), Palette.Paper, new Vector3(0f, 0.190f, 0.020f));
                // czapa śniegu na czubku i grudki niżej
                MeshKit.Add(skull, HairShell(0.030f, 25f, 21f, 30f, (p, t) => 0.004f * Mathf.Cos(5f * p) + 0.003f * Mathf.Cos(8f * p + 1f)), MeshKit.Mat(SnowWhite, 0.9f), Vector3.Zero);
                for (int i = 0; i < 9; i++)
                {
                    float ph = i * 2.39996f % Mathf.Tau, th = 0.52f + 0.11f * (i % 4);
                    float size = 0.034f + 0.006f * (i % 3);
                    Blob(skull, new Vector3(size, size * 0.7f, size), SnowWhite, SkullAt(Dir(ph, th), 0.025f + 0.026f * Mathf.Sin(2f * th) * Mathf.Max(0f, -Mathf.Cos(ph))));
                }
                break;

            case StudentHair.Curly:
                MeshKit.Add(skull, HairShell(0.022f, 54f, 98f, 120f), hair, Vector3.Zero);
                var light = l.Hair.Lightened(0.07f);
                const int n = 74;
                for (int i = 0; i < n; i++)
                {
                    float th = Mathf.Acos(1f - 2f * (i + 0.5f) / n), ph = i * 2.39996f % Mathf.Tau;
                    if (th > HairEdge(ph, 56f, 98f, 122f)) continue;
                    float size = 0.056f + 0.020f * Mathf.Abs(Mathf.Sin(i * 12.9f));
                    Blob(skull, new Vector3(size, size * 0.92f, size), i % 3 == 0 ? light : l.Hair, SkullAt(Dir(ph, th), 0.026f + 0.010f * Mathf.Sin(i * 7.7f)));
                }
                break;

            case StudentHair.HoodUp:
                MeshKit.Add(skull, HairShell(0.010f, 62f, 92f, 110f, (p, t) => 0.006f * Mathf.Cos(6f * p)), hair, Vector3.Zero);
                MeshKit.Add(skull, Surf(36, 16, (phi, v) =>
                    v >= 1f ? HoodAt(phi, 1f, -0.010f) : HoodAt(phi, Mathf.Min(1f, v * 16f / 15f), 0f)), MeshKit.Mat(l.Top), Vector3.Zero);
                MeshKit.Add(skull, Tube(36, v => HoodAt(v * Mathf.Tau, 0.985f, 0f), _ => 0.011f, Vector3.Back, 1.4f, false), MeshKit.Mat(l.Top.Darkened(0.15f)), Vector3.Zero);
                // szew przez środek kaptura
                MeshKit.Add(skull, Tube(20, v => HoodAt(0f, Mathf.Lerp(0.02f, 0.97f, v), 0.001f), _ => 0.004f, Vector3.Right, 1f, true), MeshKit.Mat(l.Top.Darkened(0.25f)), Vector3.Zero);
                break;

            case StudentHair.Long:
                MeshKit.Add(skull, HairShell(0.015f, 50f, 104f, 126f, (p, t) => 0.0025f * Mathf.Cos(13f * p)), hair, Vector3.Zero);
                _curtain = MeshKit.Pivot(skull, new Vector3(0f, -0.01f, 0.045f), "Wlosy");
                MeshKit.Add(_curtain, Surf(32, 16, (phi, v) =>
                {
                    float endK = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(v, 7f))) * Mathf.Sqrt(Mathf.Min(1f, v * 6f));
                    float w = (0.106f - 0.020f * v) * endK, d = Mathf.Lerp(0.060f, 0.024f, v) * endK;
                    float wave = 1f + 0.05f * Mathf.Cos(9f * phi);
                    float y = Mathf.Lerp(0.05f, -0.30f, v) - 0.014f * v * Mathf.Sin(3f * phi);
                    return new Vector3(w * Mathf.Sin(phi) * wave, v >= 1f ? -0.30f : y, Mathf.Lerp(0.005f, 0.098f, v * v * (3f - 2f * v)) - d * Mathf.Cos(phi) * wave);
                }), hair, Vector3.Zero);
                Blob(_curtain, new Vector3(0.060f, 0.018f, 0.018f), l.Accent, new Vector3(0f, -0.035f, 0.080f));   // spinka
                break;
        }
    }

    /// Kaptur: biegun z tyłu głowy, otwór wokół twarzy. t = 0..1 od bieguna do brzegu.
    static Vector3 HoodAt(float phi, float t, float grow)
    {
        float c = Mathf.Cos(phi);                      // 1 = góra, -1 = dół
        float th = t * Mathf.DegToRad(c > 0f ? Mathf.Lerp(100f, 112f, c) : Mathf.Lerp(100f, 104f, -c));
        float q = (th - 0.75f) / 0.45f, peak = 0.026f * Mathf.Exp(-q * q) * Mathf.Max(0f, c) * Mathf.Min(1f, 2f * th);
        float g = 0.026f + grow + peak;
        return new Vector3(Mathf.Sin(th) * Mathf.Sin(phi) * (SkullR.X + g), Mathf.Sin(th) * c * (SkullR.Y + g), Mathf.Cos(th) * (SkullR.Z + g + 0.006f));
    }

    void BuildGlasses(Node3D skull)
    {
        skull = _specs = MeshKit.Pivot(skull, Vector3.Zero, "Okulary");
        var frame = MeshKit.Mat(Palette.Ink, 0.4f);
        _lens = MeshKit.NewMat(new Color(0.85f, 0.95f, 1f, 0.28f), 0.1f, 0f, 0.01f);
        float z = FaceZ(0.042f, 0.014f) - 0.020f;
        foreach (float s in new[] { -1f, 1f })
        {
            MeshKit.Add(skull, new TorusMesh { InnerRadius = 0.027f, OuterRadius = 0.034f, Rings = 24, RingSegments = 8 }, frame, new Vector3(s * 0.043f, 0.012f, z), new Vector3(90f, 0f, 0f));
            var lens = MeshKit.Add(skull, new CylinderMesh { TopRadius = 0.028f, BottomRadius = 0.028f, Height = 0.002f, RadialSegments = 20, Rings = 1 }, _lens, new Vector3(s * 0.043f, 0.012f, z), new Vector3(90f, 0f, 0f));
            lens.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            // zausznik od oprawki do ucha, widać go od tyłu
            var a = new Vector3(s * 0.076f, 0.018f, z + 0.002f);
            var b = new Vector3(s * 0.118f, 0.018f, 0.012f);
            var arm = MeshKit.Add(skull, new CylinderMesh { TopRadius = 0.0035f, BottomRadius = 0.0035f, Height = a.DistanceTo(b), RadialSegments = 6, Rings = 1 }, frame, (a + b) * 0.5f);
            arm.Basis = Along(b - a);
            MeshKit.Capsule(skull, 0.0042f, 0.036f, Palette.Ink, new Vector3(s * 0.117f, 0.004f, 0.026f), new Vector3(-28f, 0f, 0f));
        }
        MeshKit.Box(skull, new Vector3(0.020f, 0.005f, 0.005f), Palette.Ink, new Vector3(0f, 0.020f, z));
    }

    void BuildHeadphones(StudentLook l, Node3D skull)
    {
        MeshKit.Add(skull, Tube(26, v =>
        {
            float a = Mathf.Lerp(-1.62f, 1.62f, v);
            return new Vector3(Mathf.Sin(a) * 0.138f, Mathf.Cos(a) * 0.176f, 0.006f);
        }, _ => 0.0075f, Vector3.Back, 2.1f, true), MeshKit.Mat(Palette.VapeTip, 0.5f), Vector3.Zero);
        foreach (float s in new[] { -1f, 1f })
        {
            MeshKit.Cyl(skull, 0.040f, 0.043f, 0.030f, Palette.VapeTip, new Vector3(s * 0.130f, -0.006f, 0.006f), new Vector3(0f, 0f, 90f), 20);
            MeshKit.Cyl(skull, 0.030f, 0.030f, 0.008f, l.Accent, new Vector3(s * 0.147f, -0.006f, 0.006f), new Vector3(0f, 0f, 90f), 20);
        }
    }

    // ---------- rekwizyty ----------

    void BuildProps(StudentLook l)
    {
        _book = MeshKit.Pivot(this, Vector3.Zero, "Zeszyt");
        // gruby brulion: przykrywa zeszyt, który Classroom mógł położyć w tym samym miejscu
        MeshKit.Box(_book, new Vector3(0.335f, 0.012f, 0.240f), l.Bag.Lerp(l.Accent, 0.5f), new Vector3(0f, 0.006f, 0f));
        MeshKit.Box(_book, new Vector3(0.318f, 0.010f, 0.226f), Palette.Paper, new Vector3(0f, 0.0155f, 0f));
        var rng = new Random(l.BackText.Length + (int)(l.Wide * 100f));
        var ends = new int[12];
        for (int i = 0; i < ends.Length; i++) ends[i] = 30 + rng.Next(28);
        var page = Textured(Tex(128, 96, (x, y) =>
        {
            int row = y / 8, col = x % 64;
            if (x is 63 or 64) return Palette.Paper.Darkened(0.2f);
            bool ink = y % 8 is 3 or 4 && col > 6 && col < ends[row] - (x > 64 ? 6 : 0) && (col * 7 + row * 5) % 11 > 2 && !(x > 64 && row > 7);
            return ink ? Palette.Ink.Lerp(Palette.Clothes[1], 0.4f) : Palette.Paper;
        }), Vector3.One);
        MeshKit.Add(_book, new PlaneMesh { Size = new Vector2(0.316f, 0.224f) }, page, new Vector3(0f, 0.0211f, 0f));

        _penHand = MeshKit.Pivot(_hand[1], new Vector3(-0.014f, 0.006f, -0.070f), "Dlugopis");
        PenMesh(_penHand, l.Accent, 0.030f);
        _penDesk = MeshKit.Pivot(this, new Vector3(0.22f, 0.7475f, -0.50f));
        _penDesk.RotationDegrees = new Vector3(90f, 24f, 0f);
        PenMesh(_penDesk, l.Accent, 0f);
        _penDesk.Visible = false;

        _phone = MeshKit.Pivot(_hand[0], new Vector3(0.012f, -0.026f, -0.075f), "Telefon");
        MeshKit.Box(_phone, new Vector3(0.074f, 0.010f, 0.148f), Palette.VapeTip, Vector3.Zero);
        MeshKit.Add(_phone, new BoxMesh { Size = new Vector3(0.066f, 0.002f, 0.136f) }, MeshKit.Mat(new Color("bfe3ff"), 0.4f, 0f, 1.6f), new Vector3(0f, -0.0055f, 0f));
        _phone.Visible = false;

        BuildBag(l);
    }

    void BuildRing()
    {
        _ring = MeshKit.Pivot(this, Vector3.Zero, "Dzwoni");
        MeshKit.Box(_ring, new Vector3(0.078f, 0.011f, 0.154f), Palette.VapeTip, Vector3.Zero);
        _ringMat = MeshKit.NewMat(new Color("bfe3ff"), 0.4f, 0f, 1f);
        MeshKit.Add(_ring, new BoxMesh { Size = new Vector3(0.070f, 0.002f, 0.142f) }, _ringMat, new Vector3(0f, 0.0060f, 0f));
    }

    const int StarCount = 5;
    static ArrayMesh? _starMesh;

    /// Gwiazdki wycięte z kartki i z żółtego papieru.
    void BuildStars()
    {
        _stars = MeshKit.Pivot(this, Vector3.Zero, "Gwiazdki");
        _starMesh ??= StarMesh(0.044f, 0.020f, 0.009f);
        for (int i = 0; i < StarCount; i++)
        {
            var m = MeshKit.Add(_stars, _starMesh, MeshKit.Mat(i % 2 == 0 ? Palette.Clothes[2] : Palette.Paper), Vector3.Zero);
            m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// Pięcioramienna gwiazda zagięta przez środek, dwustronna, z płaskimi ściankami.
    static ArrayMesh StarMesh(float outer, float inner, float thick)
    {
        var p = new Vector3[60];
        var n = new Vector3[60];
        int w = 0;
        for (int i = 0; i < 10; i++)
        {
            Vector3 Rim(int k)
            {
                float a = k * Mathf.Pi / 5f, r = k % 2 == 0 ? outer : inner;
                return new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f);
            }
            foreach (float side in new[] { 1f, -1f })
            {
                var c = new Vector3(0f, 0f, side * thick);
                var a = Rim(side > 0f ? i : i + 1);
                var b = Rim(side > 0f ? i + 1 : i);
                var normal = (b - c).Cross(a - c).Normalized();
                p[w] = c; p[w + 1] = a; p[w + 2] = b;
                n[w] = n[w + 1] = n[w + 2] = normal;
                w += 3;
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = p;
        arrays[(int)Mesh.ArrayType.Normal] = n;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    static void PenMesh(Node3D p, Color c, float up)
    {
        MeshKit.Cyl(p, 0.0048f, 0.0048f, 0.125f, c, new Vector3(0f, up, 0f), null, 8);
        MeshKit.Cyl(p, 0.0045f, 0.0010f, 0.016f, Palette.Ink, new Vector3(0f, up - 0.070f, 0f), null, 8);
        MeshKit.Cyl(p, 0.0040f, 0.0040f, 0.010f, Palette.Ink, new Vector3(0f, up + 0.067f, 0f), null, 8);
    }

    void BuildBag(StudentLook l)
    {
        _bag = MeshKit.Pivot(this, Vector3.Zero, "Plecak");
        var c = l.Bag;
        var dark = c.Darkened(0.25f);
        MeshKit.Add(_bag, Pillow(new Vector3(0.150f, 0.200f, 0.082f), 0.45f, 0.55f), MeshKit.Mat(c), new Vector3(0f, 0.200f, 0f));
        MeshKit.Add(_bag, Pillow(new Vector3(0.115f, 0.085f, 0.034f), 0.45f, 0.5f), MeshKit.Mat(c.Darkened(0.12f)), new Vector3(0f, 0.125f, 0.082f));
        // zamki, uchwyt, szelki
        MeshKit.Capsule(_bag, 0.0045f, 0.20f, Palette.MetalLight, new Vector3(0f, 0.198f, 0.104f), new Vector3(0f, 0f, 90f));
        MeshKit.Add(_bag, Tube(18, v =>
        {
            float a = Mathf.Lerp(-1.35f, 1.35f, v);
            return new Vector3(Mathf.Sin(a) * 0.132f, 0.245f + Mathf.Cos(a) * 0.135f, 0.066f);
        }, _ => 0.005f, Vector3.Back, 1f, true), MeshKit.Mat(dark), Vector3.Zero);
        MeshKit.Add(_bag, Tube(14, v =>
        {
            float a = Mathf.Lerp(-1.5f, 1.5f, v);
            return new Vector3(Mathf.Sin(a) * 0.036f, 0.392f + Mathf.Cos(a) * 0.036f, -0.010f);
        }, _ => 0.0075f, Vector3.Back, 1.5f, true), MeshKit.Mat(dark), Vector3.Zero);
        foreach (float s in new[] { -1f, 1f })
            MeshKit.Add(_bag, Tube(16, v => new Vector3(s * (0.062f + 0.030f * v), Mathf.Lerp(0.370f, 0.045f, v), -0.076f - 0.046f * Mathf.Sin(v * Mathf.Pi)),
                _ => 0.009f, Vector3.Right, 2f, true), MeshKit.Mat(dark), Vector3.Zero);
        // przypinki
        MeshKit.Cyl(_bag, 0.016f, 0.016f, 0.005f, l.Accent, new Vector3(0.062f, 0.148f, 0.114f), new Vector3(90f, 0f, 0f));
        MeshKit.Cyl(_bag, 0.011f, 0.011f, 0.005f, Palette.Paper, new Vector3(0.036f, 0.120f, 0.116f), new Vector3(90f, 0f, 0f));
    }

    // ---------- siatki ----------

    static float SignPow(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);

    static float Profile(float[] xs, float[] ys, float x)
    {
        int n = xs.Length, i = 0;
        while (i < n - 2 && x > xs[i + 1]) i++;
        float t = Mathf.Clamp((x - xs[i]) / (xs[i + 1] - xs[i]), 0f, 1f);
        return Mathf.CubicInterpolate(ys[i], ys[i + 1], ys[Math.Max(i - 1, 0)], ys[Math.Min(i + 2, n - 1)], t);
    }

    /// Superelipsoida o półosiach r (zaokrąglona bryła).
    static ArrayMesh Pillow(Vector3 r, float ev, float eh) => Surf(28, 16, (phi, v) =>
    {
        float th = v * Mathf.Pi, ring = v is <= 0f or >= 1f ? 0f : Mathf.Pow(Mathf.Sin(th), ev);
        return new Vector3(r.X * ring * SignPow(Mathf.Sin(phi), eh), r.Y * SignPow(Mathf.Cos(th), ev), -r.Z * ring * SignPow(Mathf.Cos(phi), eh));
    });

    /// Rurka wzdłuż krzywej. flat skaluje przekrój w kierunku up; capped zamyka końce (dla krzywych otwartych).
    static ArrayMesh Tube(int nv, Func<float, Vector3> path, Func<float, float> radius, Vector3 up, float flat, bool capped)
    {
        return Surf(10, nv, (a, v) =>
        {
            float q = capped ? Mathf.Clamp((v * nv - 1f) / (nv - 2f), 0f, 1f) : v;
            var c = path(q);
            if (capped && (v <= 0f || v >= 1f)) return c;
            const float e = 0.004f;
            var tangent = (path(q + e) - path(q - e)).Normalized();
            var side = tangent.Cross(up).Normalized();
            var top = side.Cross(tangent);
            float r = radius(q);
            return c + side * (Mathf.Cos(a) * r) + top * (Mathf.Sin(a) * r * flat);
        });
    }

    /// Powierzchnia parametryczna: a w [0, 2π) dookoła, v w [0, 1] wzdłuż. Sama ustala zwrot ścianek na zewnątrz.
    static ArrayMesh Surf(int nu, int nv, Func<float, float, Vector3> f)
    {
        int cols = nu + 1, rows = nv + 1;
        var p = new Vector3[cols * rows];
        var n = new Vector3[p.Length];
        var uv = new Vector2[p.Length];
        var center = Vector3.Zero;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                int at = j * cols + i;
                float v = j == nv ? 1f : (float)j / nv;
                p[at] = f((i % nu) * Mathf.Tau / nu, v);
                uv[at] = new Vector2((float)i / nu, v);
                center += p[at];
            }
        center /= p.Length;

        var idx = new int[nu * nv * 6];
        float volume = 0f;
        int w = 0;
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                int a = j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                volume += Tri(p, n, center, b, a, c) + Tri(p, n, center, b, c, d);
                idx[w++] = b; idx[w++] = a; idx[w++] = c;
                idx[w++] = b; idx[w++] = c; idx[w++] = d;
            }
        if (volume < 0f)
        {
            for (int i = 0; i < idx.Length; i += 3) (idx[i + 1], idx[i + 2]) = (idx[i + 2], idx[i + 1]);
            for (int i = 0; i < n.Length; i++) n[i] = -n[i];
        }

        // zszycie normalnych: szew, bieguny, pętla
        for (int j = 0; j < rows; j++) Merge(n, j * cols, j * cols + nu);
        if (p[0].DistanceTo(p[nv * cols]) < 1e-5f && p[1].DistanceTo(p[nv * cols + 1]) < 1e-5f)
            for (int i = 0; i < cols; i++) Merge(n, i, nv * cols + i);
        foreach (int row in new[] { 0, nv * cols })
        {
            if (p[row].DistanceTo(p[row + 1]) > 1e-5f || p[row].DistanceTo(p[row + nu / 2]) > 1e-5f) continue;
            var sum = Vector3.Zero;
            for (int i = 0; i < nu; i++) sum += n[row + i];
            for (int i = 0; i < cols; i++) n[row + i] = sum;
        }
        for (int i = 0; i < n.Length; i++) n[i] = n[i].LengthSquared() > 1e-16f ? n[i].Normalized() : Vector3.Up;

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = p;
        arrays[(int)Mesh.ArrayType.Normal] = n;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// Dodaje normalną trójkąta (przód = zgodnie z ruchem wskazówek zegara) i zwraca jego udział w objętości.
    static float Tri(Vector3[] p, Vector3[] n, Vector3 center, int x, int y, int z)
    {
        var m = (p[z] - p[x]).Cross(p[y] - p[x]);
        n[x] += m; n[y] += m; n[z] += m;
        return (p[x] - center).Dot(m);
    }

    static void Merge(Vector3[] n, int a, int b)
    {
        var s = n[a] + n[b];
        n[a] = s; n[b] = s;
    }
}
