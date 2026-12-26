using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

public enum KitHair { Short, Slick, Curly, Bun, Pony, Beanie, Hood }

/// Co zawodnik robi rękami, tułowiem i miną, niezależnie od biegu.
/// Plane = samolot z rozłożonymi rękami, Bounce = podskoki w grupie w rytmie Beat, Grab = obie dłonie do punktu Reach.
public enum KitAct { None, Cheer, Fist, HeadHold, Blame, Clap, Thumb, Slump, Call, Hips, Plane, Bounce, Grab }

public sealed record KitLook
{
    public Color Skin = Palette.Skin[0], Hair = Palette.Hair[0], Accent = Palette.Clothes[2];
    public Color Shirt = Palette.Red, Trim = Palette.Paper, Digits = Palette.Paper, Shorts = Palette.Ink, Socks = Palette.Red, Boots = Palette.Paper;
    public KitHair Style = KitHair.Short;
    public float Wide = 1f, Tall = 1f, Belly, Brow = 1f;
    public bool Glasses, Beard, Blush, Band;      // Band = opaska na włosach
    public bool Pants, LongSleeves, Gloves;       // Pants = dres zamiast spodenek i getrów
    public string Number = "1";
}

/// Zawodnik na WF: ta sama głowa i tułów co StudentModel, ale stoi, biega i kopie. Początek układu: murawa pod biodrami, przód -Z.
/// Stopy mają własne miejsca na murawie w układzie świata, więc przy żadnej prędkości się nie ślizgają.
/// Każda część ciała to jedna siatka z kolorem w wierzchołkach i jednym wspólnym materiałem.
public partial class FootballerModel : Node3D
{
    // sterowanie, ustawiane co klatkę przed Animate()
    public Vector3 Pos, Vel;             // na murawie, w metrach i m/s
    public Vector3 Spot;               // punkt, na który patrzy
    public float Stare;                  // 0..1 wpatruje się: szeroko otwarte oczy, bez uciekania wzrokiem
    public float EyeGrow;                // o ile większe robią się oczy przy Stare = 1, żeby wzrok było widać z daleka
    public float Kick, Power = 1f;       // Kick jak w struct Man, Power 0..1 siła kopnięcia
    public float Wind;                   // 0..1 zamach nogi przed strzałem
    public float Guard;                  // 0..1 pozycja bramkarza
    public bool Dribble;
    public KitAct Act;
    public Vector3 Reach;                // świat: środek piłki, po którą sięga przy Grab
    public float Beat;                   // sekundy, wspólny zegar podskoków przy Bounce
    public float Square;                 // 0..1 nie obraca się w stronę ruchu, tylko drepcze bokiem
    public float Showy;                  // 0..1 kciuk ma być widać z drugiego końca boiska: ręka wyżej i dalej od ciała
    public float Phase => _phase;        // 0..1 cykl kroku, 0 = lewa stopa dotyka murawy z przodu

    const float Big = 1.12f;             // głowa odrobinę większa niż w sali, bo ogląda się ją z daleka
    const float Ankle = 0.085f, Instep = 0.11f;   // wysokość kostki i odległość od niej do śródstopia: tam stopa stoi i tam się zgina
    const float Bone = 0.425f, UpperLen = 0.275f, ForeLen = 0.250f;
    const float ShoulderY = 0.405f, NeckY = 0.5f, SkullY = 0.128f;
    const float HopRate = 2.1f, HopHigh = 0.28f;  // podskoki przy Bounce: ile na sekundę i jak wysoko
    const float Travel = 0.76f;          // tyle ciało przesuwa się nad stojącą stopą
    static readonly Vector3 SkullR = new(0.108f, 0.138f, 0.120f);

    float _tall = 1f, _wide = 1f, _belly, _shoulderX = 0.178f, _hipX = 0.085f, _legW = 1f;
    float _time, _yaw, _speed, _run, _walk, _phase, _duty = 0.6f, _march, _marchIn = 2f, _spread;
    bool _turning;
    Vector3 _vel, _acc;
    Random _rng = new(1);

    // stopy: 0 lewa, 1 prawa
    readonly Vector3[] _plant = new Vector3[2], _from = new Vector3[2], _toe = new Vector3[2];
    readonly float[] _footYaw = new float[2], _pitch = new float[2], _fromPitch = new float[2], _w = new float[2], _u = new float[2];
    readonly bool[] _air = new bool[2], _armed = new bool[2];

    // kopnięcie
    int _kickLeg = 1;
    float _kickWas, _kw, _kw0, _power = 1f, _thighDeg, _flexDeg, _thigh0, _flex0;

    // ręce i głowa
    KitAct _act;
    float _actK, _actT, _ready, _lean, _hop, _heave, _bob, _bank;
    readonly Vector3[] _gp = new Vector3[2];
    readonly float[] _gk = new float[2];
    float _hy, _hp, _px, _py, _stare, _blinkIn = 2f, _blink, _dartIn = 1f, _dartX, _dartY;
    Transform3D _hipsT = Transform3D.Identity, _trunkT = Transform3D.Identity, _headT = Transform3D.Identity;

    MeshInstance3D _hips = null!, _trunk = null!, _head = null!, _eyes = null!, _pupils = null!, _mouth = null!;
    readonly MeshInstance3D[] _brow = new MeshInstance3D[2], _upper = new MeshInstance3D[2], _fore = new MeshInstance3D[2], _hand = new MeshInstance3D[2];
    readonly MeshInstance3D[] _thigh = new MeshInstance3D[2], _shin = new MeshInstance3D[2], _foot = new MeshInstance3D[2];
    readonly ArrayMesh[,] _hands = new ArrayMesh[2, 3];   // [strona, 0 otwarta, 1 pięść, 2 kciuk w górę]
    readonly int[] _handNow = { -1, -1 };
    int _mouthNow = -1;
    Node3D? _tail;
    float _tailA;

    static ArrayMesh[]? _mouths;         // 0 zwykłe, 1 uśmiech, 2 grymas, 3 otwarte
    static StandardMaterial3D? _paint;

    static StandardMaterial3D Paint => _paint ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.85f };

    // ---------- drobiazgi ----------

    static Basis Rot(Vector3 axis, float deg) => new(axis, Mathf.DegToRad(deg));
    static Basis Spin(float yaw) => new(Vector3.Up, yaw);
    static float YawOf(Vector3 v) => Mathf.Atan2(-v.X, -v.Z);
    static float Turn(float a, float b) => Mathf.Wrap(b - a, -Mathf.Pi, Mathf.Pi);
    static float Side(int k) => k == 0 ? -1f : 1f;
    static float Unit(float x) => Mathf.Clamp(x, 0f, 1f);

    /// Baza kości: Y wzdłuż y, X możliwie blisko right (zgięcie zawsze w tę samą stronę).
    static Basis Limb(Vector3 y, Vector3 right)
    {
        y = y.Normalized();
        var x = right - y * y.Dot(right);
        if (x.LengthSquared() < 1e-4f) x = Vector3.Back - y * y.Z;
        x = x.Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    // ---------- ruch ----------

    /// Natychmiast staje w podanym miejscu, bez śladu po poprzedniej lekcji.
    public void ResetPose(Vector3 pos, float yaw, int seed)
    {
        _rng = new Random(seed);
        Pos = pos;
        Vel = _vel = _acc = Vector3.Zero;
        Spot = pos + Spin(yaw) * new Vector3(0f, 1.2f, -5f);
        _yaw = yaw;
        _time = seed * 1.37f;
        _phase = (float)_rng.NextDouble();
        _speed = _run = _walk = _march = _spread = 0f;
        _duty = 0.6f;
        _marchIn = 1f + 3f * (float)_rng.NextDouble();
        _turning = false;
        Kick = Wind = Guard = Stare = Beat = Square = Showy = 0f;
        Reach = pos;
        Power = 1f;
        Dribble = false;
        Act = _act = KitAct.None;
        _actK = _actT = _ready = _lean = _hop = _heave = _bob = _bank = 0f;
        _kickWas = _kw = _kw0 = _thighDeg = _flexDeg = _thigh0 = _flex0 = 0f;
        _hy = _hp = _px = _py = _stare = _blink = _dartX = _dartY = _tailA = 0f;
        _blinkIn = 1f + 3f * (float)_rng.NextDouble();
        _dartIn = 1f;
        for (int k = 0; k < 2; k++)
        {
            _plant[k] = _from[k] = _toe[k] = Rest(k);
            _footYaw[k] = yaw - Side(k) * 0.12f;
            _pitch[k] = _fromPitch[k] = _w[k] = _u[k] = _gk[k] = 0f;
            _air[k] = _armed[k] = false;
            _gp[k] = Vector3.Zero;
        }
        Animate(0.001f);
    }

    public void Animate(float dt)
    {
        if (dt <= 0f) return;
        _time += dt;
        var was = _vel;
        _vel = MeshKit.Damp(_vel, Vel with { Y = 0f }, 14f, dt);
        _acc = MeshKit.Damp(_acc, (_vel - was) / dt, 7f, dt);
        _speed = _vel.Length();
        _run = Mathf.SmoothStep(1.4f, 4.2f, _speed);
        _walk = Mathf.SmoothStep(0.15f, 1f, _speed);
        _ready = MeshKit.Damp(_ready, Guard, 5f, dt);
        _stare = MeshKit.Damp(_stare, Stare, 9f, dt);
        if (Act != _act)
        {
            // nowy gest zaczyna się dopiero, gdy poprzedni prawie opadł; między gestami rąk przechodzi płynnie
            _act = Act == KitAct.None && _actK > 0.05f ? _act : Act;
            if (_act == Act) _actT = 0f;
        }
        _actK = MeshKit.Damp(_actK, Act == KitAct.None ? 0f : 1f, 9f, dt);
        _actT += dt;

        Face(dt);
        Steps(dt);
        Strike(dt);
        Body(dt);
        Look(dt);
        for (int k = 0; k < 2; k++) { Leg(k); Arm(k, dt); }
        Mimic(dt);
    }

    /// Biegnie przodem w stronę ruchu; stojąc albo drepcząc ustawia się do tego, na co patrzy.
    void Face(float dt)
    {
        var look = Spot - Pos;
        look.Y = 0f;
        float want = look.LengthSquared() > 0.01f ? YawOf(look) : _yaw;
        float move = Mathf.SmoothStep(0.9f, 2.3f, _speed) * (1f - Square);
        if (move > 0f) want += Turn(want, YawOf(_vel)) * move;
        float off = Turn(_yaw, want);
        if (_speed > 0.3f || Mathf.Abs(off) > 0.5f) _turning = true;
        else if (Mathf.Abs(off) < 0.08f) _turning = false;
        if (_turning) _yaw = Mathf.Wrap(_yaw + Mathf.Clamp(off * (1f - Mathf.Exp(-7f * dt)), -7.5f * dt, 7.5f * dt), -Mathf.Pi, Mathf.Pi);
    }

    /// Miejsce śródstopia, gdy ciało stoi.
    Vector3 Rest(int k)
    {
        float half = Mathf.Lerp(0.105f, 0.05f, _run) * _legW + 0.10f * _ready + _spread;
        return Pos with { Y = 0f } + Spin(_yaw) * new Vector3(Side(k) * half, 0f, -0.07f);
    }

    void Steps(float dt)
    {
        float freq = Mathf.Lerp(1f, 1.4f, Unit(_speed / 1.8f)) + 0.2f * _run + 0.17f * Unit((_speed - 4f) / 1.6f);
        if (Dribble) freq *= 1.1f;
        _duty = MeshKit.Damp(_duty, Mathf.Clamp(Travel * _tall * freq / Mathf.Max(_speed, 0.1f), 0.2f, 0.62f), 12f, dt);

        // stojąc, co parę sekund przestępuje z nogi na nogę
        _marchIn -= dt;
        if (_marchIn <= 0f)
        {
            _marchIn = 1.6f + 3.4f * (float)_rng.NextDouble();
            _march = 1f;
            _spread = 0.05f * (float)_rng.NextDouble();
        }
        float need = 0f;
        for (int k = 0; k < 2; k++) need = Mathf.Max(need, _plant[k].DistanceTo(Rest(k)) + 0.2f * Mathf.Abs(Turn(_footYaw[k], _yaw)));
        if (_speed < 0.25f && need < 0.11f && _march <= 0f && !_air[0] && !_air[1]) freq = 0f;
        else if (_speed < 0.6f) freq = Mathf.Max(freq, 1.25f);
        if (_kw > 0.3f) freq *= 0.6f;

        float step = freq * dt;
        _march = Mathf.Max(0f, _march - step);
        _phase = Mathf.PosMod(_phase + step, 1f);
        var body = Pos with { Y = 0f };
        var ahead = _speed > 0.3f ? _vel / _speed : Spin(_yaw) * Vector3.Forward;
        for (int k = 0; k < 2; k++)
        {
            float u = Mathf.PosMod(_phase + 0.5f * k, 1f);
            bool wrapped = u < _u[k] - 0.5f;
            _u[k] = u;
            float back = (body - _plant[k]).Dot(ahead);
            if (!_air[k])
            {
                if (u < _duty) _armed[k] = true;
                bool due = _armed[k] && u >= _duty, late = back > 0.54f * _tall || body.DistanceTo(_plant[k]) > 0.7f * _tall
                    || !_air[1 - k] && Mathf.Abs(Turn(_footYaw[k], _yaw)) > 1f;
                if (freq > 0f && (due || late))
                {
                    _air[k] = true;
                    _w[k] = 0f;
                    _from[k] = _plant[k];
                    _fromPitch[k] = _pitch[k];
                }
            }
            else
            {
                _w[k] = Mathf.Min(1f, _w[k] + step * (1f - _w[k]) / Mathf.Max(1f - u, step));
                if (wrapped || _w[k] > 0.999f)
                {
                    _air[k] = _armed[k] = false;
                    _plant[k] = Landing(k, 0f, freq);
                }
            }

            if (_air[k])
            {
                float w = _w[k], e = w * w * (3f - 2f * w);
                var p = _from[k].Lerp(Landing(k, (1f - u) / freq, freq), e);
                p.Y = Mathf.Lerp(0.05f, 0.27f, _run) * _tall * Mathf.Sin(Mathf.Pi * Mathf.Pow(w, 0.75f));
                _toe[k] = p;
                _pitch[k] = Mathf.Lerp(_fromPitch[k], 0f, Mathf.SmoothStep(0.1f, 0.8f, w))
                    + 34f * _run * Mathf.Sin(Mathf.Pi * Unit(1.8f * w)) - 13f * _walk * Mathf.Sin(Mathf.Pi * Unit(2f * w - 1f));
                _footYaw[k] += Turn(_footYaw[k], _yaw - Side(k) * 0.12f * (1f - _run)) * (1f - Mathf.Exp(-15f * dt));
            }
            else
            {
                _toe[k] = _plant[k];
                _pitch[k] = 56f * Mathf.SmoothStep(0.08f, 0.5f, back / _tall);   // pięta odrywa się, gdy ciało przejdzie nad stopą
            }
        }
    }

    /// Gdzie postawić stopę, która ma jeszcze left sekund lotu.
    Vector3 Landing(int k, float left, float freq) =>
        Rest(k) + _vel * (left + 0.38f * _duty / Mathf.Max(freq, 0.5f));

    /// Zamach i wymach nogi. Kopie ta noga, która akurat jest w powietrzu.
    void Strike(float dt)
    {
        bool hit = Kick > _kickWas + 0.2f;
        _kickWas = Kick;
        if (_kw <= 0.02f && (hit || Wind > 0f)) _kickLeg = _air[0] == _air[1] ? (_u[0] > _u[1] ? 0 : 1) : _air[0] ? 0 : 1;
        if (hit)
        {
            _kw0 = _kw;
            _power = Power;
            _thigh0 = _kw > 0.1f ? _thighDeg : -14f;
            _flex0 = _kw > 0.1f ? _flexDeg : 45f;
        }
        if (Kick > 0f)
        {
            // piłka już odeszła: noga leci za nią i wraca
            float q = 1f - Kick, a = 1f - Unit(q / 0.3f), back = Mathf.SmoothStep(0.45f, 1f, q);
            _kw = Mathf.Lerp(_kw0, 1f, Mathf.SmoothStep(0f, 0.1f, q)) * (1f - Mathf.SmoothStep(0.55f, 1f, q));
            _thighDeg = Mathf.Lerp(Mathf.Lerp(_thigh0, Mathf.Lerp(32f, 68f, _power), 1f - a * a), 8f, back);
            _flexDeg = Mathf.Lerp(Mathf.Lerp(_flex0, 5f, Mathf.SmoothStep(0f, 0.2f, q)), 38f, back);
        }
        else if (Wind > 0f)
        {
            // najpierw noga w tył, a pod koniec już z powrotem w dół, żeby trafić w piłkę w chwili strzału
            float far = Mathf.SmoothStep(0f, 0.55f, Wind), down = Mathf.SmoothStep(0.62f, 1f, Wind);
            _kw = Mathf.SmoothStep(0f, 0.5f, Wind);
            _thighDeg = Mathf.Lerp(-42f * far, 14f, down);
            _flexDeg = Mathf.Lerp(25f + 70f * far, 26f, down);
        }
        else _kw = Mathf.Max(0f, _kw - 6f * dt);
    }

    /// Biodra, tułów i pochylenie: do przodu w biegu, do tyłu przy hamowaniu, w bok na zakręcie.
    void Body(float dt)
    {
        var acc = Spin(-_yaw) * _acc;
        bool puffed = _act == KitAct.Hips;
        float gait = Mathf.Cos(Mathf.Tau * _phase), mid = Mathf.Cos(2f * Mathf.Tau * (_phase - 0.5f * _duty));
        _heave = MeshKit.Damp(_heave, puffed ? 1f : 0f, 3f, dt);
        float breath = Mathf.Sin(_time * Mathf.Lerp(1.8f, 6.5f, _heave));

        float hop = 0f;
        if (_act == KitAct.Cheer) hop = 0.17f * _actK * (1f - _run) * Mathf.Abs(Mathf.Sin(Mathf.Pi * 2.1f * _actT));
        _bob = MeshKit.Damp(_bob, _act == KitAct.Bounce ? _actK : 0f, 9f, dt);
        float leap = Mathf.PosMod(Beat * HopRate, 1f);
        hop += HopHigh * _bob * (1f - _run) * 4f * leap * (1f - leap);
        _hop = hop;
        float crouch = 0.008f + 0.020f * _walk + 0.058f * _run + 0.10f * _ready + 0.02f * _kw;
        float bob = (0.008f * _walk * (1f - _run) - 0.034f * _run) * mid;
        float shift = (1f - _walk) * 0.022f * Mathf.Sin(_time * 0.7f);
        var hip = new Vector3(shift, Ankle + 2f * Bone * _tall * 0.985f - crouch + bob + hop, 0f);

        float want = 2f + 1.3f * _speed + Mathf.Clamp(-acc.Z * 1.1f, -11f, 10f) + 15f * _ready + 9f * _heave + 2f * _heave * breath;
        if (_act is KitAct.HeadHold) want -= 5f * _actK;
        else if (_act is KitAct.Slump) want += 15f * _actK;
        else if (_act is KitAct.Blame) want += 5f * _actK;
        else if (_act is KitAct.Cheer or KitAct.Bounce) want -= 7f * _actK;
        else if (_act is KitAct.Plane) want += 9f * _actK;
        if (Kick > 0f) want += Mathf.Lerp(-4f, 11f, Mathf.SmoothStep(0.05f, 0.5f, 1f - Kick)) * _kw * _power;
        else want -= 7f * _kw;
        _lean = MeshKit.Damp(_lean, want, 13f, dt);
        // samolot kładzie się na skrzydła, bramkarz wychyla się całym ciałem za piłką
        float side = _act == KitAct.Grab ? (Spin(-_yaw) * (Reach - Pos)).X : 0f;
        _bank = MeshKit.Damp(_bank, _act == KitAct.Plane ? 19f * _actK * Mathf.Sin(3.6f * _actT) : -30f * _actK * Mathf.Clamp(side - Mathf.Clamp(side, -0.2f, 0.2f), -0.9f, 0.9f), 10f, dt);
        float roll = _bank + Mathf.Clamp(-acc.X * 0.7f, -9f, 9f) + 2.5f * (1f - _walk) * Mathf.Sin(_time * 0.7f);
        float twist = 11f * _walk * gait * (0.5f + 0.5f * _run) + (1f - _run) * 0.3f * _hy - Side(_kickLeg) * 16f * _kw * (Kick > 0f ? -1f : 1f);

        // lewa stopa z przodu = lewe biodro z przodu, barki odwrotnie
        var hips = Rot(Vector3.Up, -7f * _walk * gait) * Rot(Vector3.Back, 0.4f * roll) * Rot(Vector3.Right, -0.35f * _lean);
        _hips.Transform = _hipsT = new Transform3D(hips, hip);
        var spine = Rot(Vector3.Back, roll) * Rot(Vector3.Right, -_lean) * Rot(Vector3.Up, twist);
        _trunkT = new Transform3D(spine, hip);
        float puff = 1f + 0.008f * breath + 0.018f * _heave * breath;
        _trunk.Transform = new Transform3D(spine * Basis.FromScale(new Vector3(puff, 1f, puff)), hip);

        Position = Pos;
        Rotation = new Vector3(0f, _yaw, 0f);
        for (int k = 0; k < 2; k++) _toe[k].Y += hop * 0.94f;
    }

    /// Głowa idzie za Spot w granicach szyi, resztę robią oczy.
    void Look(float dt)
    {
        var neck = _trunkT * new Vector3(0f, NeckY * _tall, 0.004f);
        var d = Spin(-_yaw) * (Spot - Pos) - neck - new Vector3(0f, 0.16f, 0f);
        float flat = Mathf.Sqrt(d.X * d.X + d.Z * d.Z);
        float yaw = flat > 0.05f ? Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)) : 0f, pitch = Mathf.RadToDeg(Mathf.Atan2(d.Y, Mathf.Max(flat, 0.05f)));
        if (Mathf.Abs(yaw) > 150f && _hy * yaw < 0f) yaw = -yaw;   // za plecami: nie przerzuca głowy z ramienia na ramię
        if (_act == KitAct.Slump) pitch -= 26f * _actK;
        if (Dribble) pitch -= 9f * (1f - _stare);
        float hy = Mathf.Clamp(yaw, -82f, 82f), hp = Mathf.Clamp(pitch, -48f, 38f);
        _hy = MeshKit.Damp(_hy, hy, 10f, dt);
        _hp = MeshKit.Damp(_hp, hp, 10f, dt);

        _dartIn -= dt;
        if (_dartIn <= 0f)
        {
            _dartIn = 0.5f + 1.8f * (float)_rng.NextDouble();
            _dartX = 0.5f * ((float)_rng.NextDouble() - 0.5f);
            _dartY = 0.3f * ((float)_rng.NextDouble() - 0.5f);
        }
        _px = MeshKit.Damp(_px, Mathf.Clamp((yaw - _hy) / 28f, -1f, 1f) + _dartX * (1f - _stare), 22f, dt);
        _py = MeshKit.Damp(_py, Mathf.Clamp((pitch - _hp) / 24f, -1f, 1f) + _dartY * (1f - _stare), 22f, dt);

        float nod = 1.6f * _run * Mathf.Cos(2f * Mathf.Tau * _phase);
        if (_act == KitAct.Blame) nod += 7f * _actK * Mathf.Max(0f, Mathf.Sin(_actT * 9f)) * Mathf.Exp(-1.2f * _actT);
        float shake = _act == KitAct.HeadHold ? 7f * _actK * Mathf.Sin(_actT * 5.5f) : 0f;
        var look = Rot(Vector3.Up, _hy + shake) * Rot(Vector3.Right, _hp - nod) * Rot(Vector3.Back, 3f * (1f - _stare) * Mathf.Sin(_time * 0.9f));
        _headT = new Transform3D(look, neck);
        _head.Transform = new Transform3D(look * Basis.FromScale(Vector3.One * Big), neck);
        if (_tail == null) return;
        _tailA = MeshKit.Damp(_tailA, Mathf.Clamp(6f * _speed, 0f, 40f), 5f, dt);
        _tail.RotationDegrees = new Vector3(-_tailA + 9f * _run * Mathf.Cos(2f * Mathf.Tau * _phase + 1f), 0f, 13f * _walk * Mathf.Sin(Mathf.Tau * _phase));
    }

    void Leg(int k)
    {
        float s = Side(k);
        var hip = _hipsT * new Vector3(s * _hipX, 0f, 0f);
        var foot = Spin(_footYaw[k] - _yaw) * Rot(Vector3.Right, -_pitch[k] - Mathf.Min(260f * _hop, 46f));
        var ankle = Spin(-_yaw) * (_toe[k] - Pos) + foot * new Vector3(0f, Ankle, Instep);
        float len = Bone * _tall;
        if (k == _kickLeg && _kw > 0f)
        {
            // noga kopiąca idzie po łuku z biodra, stopa obciągnięta
            float a = Mathf.DegToRad(_thighDeg), b = Mathf.DegToRad(_thighDeg - _flexDeg);
            var swing = hip + new Vector3(-0.03f * s, -Mathf.Cos(a) - Mathf.Cos(b), -Mathf.Sin(a) - Mathf.Sin(b)) * len;
            swing.Y = Mathf.Max(swing.Y, Ankle + 0.02f);
            ankle = ankle.Lerp(swing, _kw);
            foot = foot.Orthonormalized().Slerp(Rot(Vector3.Right, _thighDeg - _flexDeg - 28f), _kw);
        }

        var d = ankle - hip;
        float reach = Mathf.Clamp(d.Length(), 0.2f, 2f * len - 0.003f);
        var dir = d.Normalized();
        ankle = hip + dir * reach;
        // kolano w przód względem nogi, także gdy jest podwinięta za plecy
        var pole = (Spin(Mathf.Clamp(0.5f * Turn(_yaw, _footYaw[k]), -0.7f, 0.7f)) * Vector3.Right).Cross(dir) + new Vector3(s * (0.10f + 0.5f * _ready), 0f, 0f);
        var knee = hip + dir * (0.5f * reach) + (pole - dir * pole.Dot(dir)).Normalized() * Mathf.Sqrt(Mathf.Max(0f, len * len - 0.25f * reach * reach));
        _thigh[k].Transform = new Transform3D(Limb(hip - knee, Vector3.Right), hip);
        _shin[k].Transform = new Transform3D(Limb(knee - ankle, Vector3.Right), knee);
        _foot[k].Transform = new Transform3D(foot, ankle);
    }

    void Arm(int k, float dt)
    {
        float s = Side(k), upper = UpperLen * _tall, fore = ForeLen * _tall;
        var shoulder = _trunkT * new Vector3(s * _shoulderX, ShoulderY * _tall, 0.005f);

        // bieg: ręka idzie przeciwnie do nogi z tej samej strony, łokieć tym mocniej zgięty, im szybciej
        float swing = s * Mathf.Cos(Mathf.Tau * (_phase + 0.03f)), other = k == _kickLeg ? 0f : _kw;
        float theta = Mathf.Lerp(3f, 0f, _walk) - 7f * _run + swing * (20f * _walk + 24f * _run) + 30f * other;
        float bend = 12f + 10f * _walk + 66f * _run + 16f * _run * swing - 40f * _kw;
        float wide = 8f + 5f * _run + 40f * Mathf.Max(0f, _wide - 1f) + 80f * _belly + 34f * _kw;
        float a = Mathf.DegToRad(theta), b = Mathf.DegToRad(theta + Mathf.Max(8f, bend)), c = Mathf.DegToRad(Mathf.Min(wide, 60f));
        var chest = _trunkT.Basis;
        var up = chest * new Vector3(s * Mathf.Sin(c), -Mathf.Cos(a) * Mathf.Cos(c), -Mathf.Sin(a) * Mathf.Cos(c));
        var low = (chest * new Vector3(s * (Mathf.Sin(c) - 0.30f * _run - 0.12f), -Mathf.Cos(b), -Mathf.Sin(b))).Normalized();
        var elbow = shoulder + up * upper;
        var wrist = elbow + low * fore;
        var pole = elbow - shoulder;
        var finger = low;
        var palm = chest * new Vector3(-s, 0f, 0f);
        int shape = _run > 0.35f ? 1 : 0;

        float want = Gesture(k, out var gp, out var gPole, out var gFinger, out var gPalm, out int gShape) ? _actK : 0f;
        if (want <= 0f && _ready > 0.02f)
        {
            // bramkarz: dłonie przed sobą, gotowe na boki
            want = _ready;
            gp = _trunkT * new Vector3(s * 0.31f, 0.13f * _tall + 0.02f * Mathf.Sin(_time * 3f + k), -0.27f);
            gPole = new Vector3(s * 0.8f, -0.7f, 0.35f);
            gFinger = new Vector3(s * 0.25f, 0.5f, -0.9f);
            gPalm = new Vector3(-s * 0.35f, -0.1f, -0.8f);
            gShape = 0;
        }
        if (want > 0f) _gp[k] = _gk[k] < 0.05f ? gp : MeshKit.Damp(_gp[k], gp, 20f, dt);
        _gk[k] = want > 0f ? MeshKit.Damp(_gk[k], want, 16f, dt) : MeshKit.Damp(_gk[k], 0f, 9f, dt);
        float g = _gk[k];
        if (g > 0.02f)
        {
            if (want <= 0f) { gPole = pole; gFinger = finger; gPalm = palm; gShape = shape; }
            wrist = wrist.Lerp(_gp[k], g);
            pole = pole.Normalized().Lerp(gPole.Normalized(), g);
            finger = finger.Lerp(gFinger.Normalized(), g);
            palm = palm.Lerp(gPalm.Normalized(), g);
            if (g > 0.4f) shape = gShape;
        }

        var d = wrist - shoulder;
        float len = Mathf.Clamp(d.Length(), 0.08f, upper + fore - 0.003f);
        var dir = d.LengthSquared() > 1e-6f ? d.Normalized() : Vector3.Down;
        wrist = shoulder + dir * len;
        float along = (upper * upper - fore * fore + len * len) / (2f * len);
        var perp = pole - dir * pole.Dot(dir);
        perp = perp.LengthSquared() > 1e-5f ? perp.Normalized() : Vector3.Back;
        elbow = shoulder + dir * along + perp * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));

        _upper[k].Transform = new Transform3D(Limb(shoulder - elbow, Vector3.Right), shoulder);
        _fore[k].Transform = new Transform3D(Limb(elbow - wrist, Vector3.Right), elbow);
        finger = finger.LengthSquared() > 1e-4f ? finger.Normalized() : dir;
        palm -= finger * finger.Dot(palm);
        palm = palm.LengthSquared() > 1e-4f ? palm.Normalized() : finger.Cross(Vector3.Right).Normalized();
        _hand[k].Transform = new Transform3D(new Basis(finger.Cross(palm), finger, palm), wrist);
        if (_handNow[k] == shape) return;
        _handNow[k] = shape;
        _hand[k].Mesh = _hands[k, shape];
    }

    /// Dłoń gestu: nadgarstek, kierunek łokcia, palców i wnętrza dłoni w układzie zawodnika. false = ta ręka nie bierze udziału.
    bool Gesture(int k, out Vector3 p, out Vector3 pole, out Vector3 finger, out Vector3 palm, out int shape)
    {
        float s = Side(k), t = _actT;
        p = pole = finger = palm = Vector3.Zero;
        shape = 0;
        switch (_act)
        {
            case KitAct.Cheer:
                p = _trunkT * new Vector3(s * (_shoulderX + 0.13f), (ShoulderY + 0.46f + 0.03f * Mathf.Sin(t * 13f + k)) * _tall, -0.06f);
                pole = new Vector3(s, -0.1f, 0.25f);
                finger = new Vector3(s * 0.25f, 1f, 0f);
                palm = new Vector3(-s * 0.2f, 0f, -1f);
                return true;
            case KitAct.Fist when k == 1:
                p = _trunkT * new Vector3(0.24f, (0.44f + 0.10f * Mathf.Sin(t * 9f)) * _tall, -0.26f);
                pole = new Vector3(0.5f, -1f, 0.1f);
                finger = new Vector3(-0.1f, 1f, -0.15f);
                palm = new Vector3(-0.2f, 0f, 1f);
                shape = 1;
                return true;
            case KitAct.HeadHold:
                p = _headT * new Vector3(s * 0.178f, 0.205f, -0.005f);
                pole = new Vector3(s, 0.15f, -0.45f);
                finger = _headT.Basis * new Vector3(-s * 0.72f, 0.66f, 0.05f);
                palm = _headT.Basis * new Vector3(-s * 0.66f, -0.72f, 0f);
                return true;
            case KitAct.Blame:
                // "no i co to było?": rozłożone ręce
                p = _trunkT * new Vector3(s * (_shoulderX + 0.21f), (0.14f + 0.035f * Mathf.Sin(t * 9f) * Mathf.Exp(-t)) * _tall, -0.25f);
                pole = new Vector3(s * 0.25f, -1f, 0.3f);
                finger = new Vector3(s * 0.7f, 0.05f, -0.8f);
                palm = new Vector3(0f, 1f, -0.1f);
                return true;
            case KitAct.Clap:
                float open = 0.5f + 0.5f * Mathf.Cos(t * 3.3f * Mathf.Tau);
                p = _trunkT * new Vector3(s * (0.030f + 0.105f * open), 0.33f * _tall, -0.31f - 0.6f * _belly);
                pole = new Vector3(s * 0.9f, -0.6f, 0.2f);
                finger = new Vector3(-s * 0.05f, 0.65f, -0.75f);
                palm = new Vector3(-s, 0f, 0f);
                return true;
            case KitAct.Thumb when k == 1:
                p = _trunkT * new Vector3(0.34f + 0.10f * Showy, (0.45f + 0.21f * Showy + 0.012f * Mathf.Sin(t * 7f)) * _tall, -0.36f + 0.12f * Showy);
                pole = new Vector3(0.6f, -1f, 0.1f);
                finger = new Vector3(-0.35f, 0f, -1f);
                palm = new Vector3(-1f, 0f, 0.35f);
                shape = 2;
                return true;
            case KitAct.Call when k == 1:
                p = _trunkT * new Vector3(_shoulderX + 0.10f + 0.07f * Mathf.Sin(t * 10f), (ShoulderY + 0.47f) * _tall, -0.08f);
                pole = new Vector3(1f, -0.1f, 0.2f);
                finger = new Vector3(0.1f + 0.3f * Mathf.Sin(t * 10f), 1f, 0f);
                palm = new Vector3(0f, 0f, -1f);
                return true;
            case KitAct.Plane:
                p = _trunkT * new Vector3(s * (_shoulderX + 0.51f * _tall), (ShoulderY + 0.03f) * _tall, 0.04f);
                pole = new Vector3(0f, -0.4f, 1f);
                finger = _trunkT.Basis * new Vector3(s, 0.08f, 0f);
                palm = Vector3.Down;
                return true;
            case KitAct.Bounce:
                float pump = Mathf.Abs(Mathf.Sin(Mathf.Pi * HopRate * Beat));
                p = _trunkT * new Vector3(s * (_shoulderX + 0.20f), (ShoulderY + 0.36f + 0.11f * pump) * _tall, -0.06f);
                pole = new Vector3(s, -0.1f, 0.25f);
                finger = new Vector3(s * 0.35f, 1f, 0f);
                palm = new Vector3(-s * 0.2f, 0f, -1f);
                shape = 1;
                return true;
            case KitAct.Grab:
                // cel nie dalej niż długość ręki, inaczej dłoń przeskakuje tam w jednej klatce
                var arm = _trunkT * new Vector3(s * _shoulderX, ShoulderY * _tall, 0.005f);
                p = arm + (Spin(-_yaw) * (Reach - Pos) + new Vector3(s * 0.15f, -0.02f, 0.07f) - arm).LimitLength((UpperLen + ForeLen) * _tall);
                pole = new Vector3(s * 0.7f, -1f, 0.2f);
                finger = new Vector3(-s * 0.15f, 0.35f, -1f);
                palm = new Vector3(-s, 0f, 0f);
                return true;
            case KitAct.Hips:
                p = _trunkT * new Vector3(s * (0.215f * _wide), 0.075f, 0.030f);
                pole = new Vector3(s, 0f, 0.55f);
                finger = new Vector3(-s * 0.15f, -0.35f, -1f);
                palm = new Vector3(-s, 0f, 0f);
                return true;
            default:
                return false;
        }
    }

    void Mimic(float dt)
    {
        _blinkIn -= dt;
        if (_blinkIn <= 0f) { _blinkIn = 2f + 3.5f * (float)_rng.NextDouble(); _blink = 1f; }
        _blink = Mathf.Max(0f, _blink - 8f * dt);

        bool glad = _act is KitAct.Cheer or KitAct.Fist or KitAct.Clap or KitAct.Thumb or KitAct.Plane or KitAct.Bounce, cross = _act is KitAct.HeadHold or KitAct.Blame or KitAct.Slump;
        float k = _actK, up = 0.35f * _stare, tilt = -0.25f * _stare;   // brwi: up w górę, tilt + smutne, - złe
        if (glad) { up += 0.7f * k; tilt = Mathf.Lerp(tilt, 0.2f, k); }
        else if (_act == KitAct.HeadHold) { up += 0.8f * k; tilt = Mathf.Lerp(tilt, 0.9f, k); }
        else if (cross) { up -= 0.5f * k; tilt = Mathf.Lerp(tilt, -1f, k); }

        float open = Mathf.Lerp(0.92f, 1.24f, _stare) * (1f - 0.92f * _blink), big = 1f + (0.08f + EyeGrow) * _stare;
        _eyes.Scale = new Vector3(big, open * big, 1f + 0.5f * (big - 1f));
        _pupils.Position = new Vector3(-Mathf.Clamp(_px, -1f, 1f) * 0.0105f, Mathf.Clamp(_py, -1f, 1f) * 0.010f, 0f);
        for (int i = 0; i < 2; i++)
        {
            float s = Side(i);
            _brow[i].Transform = new Transform3D(Rot(Vector3.Back, s * (-22f * tilt - 3f)), new Vector3(s * 0.044f, SkullY + BrowY + 0.016f * up, BrowZ));
        }
        int mouth = glad && k > 0.3f ? (_act == KitAct.Clap || _act == KitAct.Thumb ? 1 : 3) : cross && k > 0.3f ? (_act == KitAct.HeadHold ? 3 : 2) : _heave > 0.4f || _run > 0.9f || Kick > 0.3f ? 3 : 0;
        if (mouth == _mouthNow) return;
        _mouthNow = mouth;
        _mouth.Mesh = _mouths![mouth];
    }

    // ---------- budowa ----------

    public void Build(KitLook l)
    {
        _tall = l.Tall;
        _wide = l.Wide;
        _belly = l.Belly;
        _legW = Mathf.Lerp(1f, l.Wide, 0.6f);
        _shoulderX = 0.178f * l.Wide;
        _hipX = 0.085f * _legW;
        _hips = Part("Biodra", HipsMesh(l));
        _trunk = Part("Tulow", TrunkMesh(l));
        _head = Part("Glowa", HeadMesh(l));
        _eyes = Part("Oczy", EyesMesh(), _head, false);
        _eyes.Position = new Vector3(0f, SkullY + EyeY, FaceZ(0.042f, EyeY) + 0.003f);
        _pupils = Part("Zrenice", PupilsMesh(), _eyes, false);
        _mouths ??= MouthMeshes();
        _mouth = Part("Usta", _mouths[0], _head, false);
        for (int k = 0; k < 2; k++)
        {
            string side = k == 0 ? "L" : "P";
            _brow[k] = Part("Brew" + side, BrowMesh(l, Side(k)), _head, false);
            _upper[k] = Part("Ramie" + side, UpperMesh(l));
            _fore[k] = Part("Przedramie" + side, ForeMesh(l));
            for (int shape = 0; shape < 3; shape++) _hands[k, shape] = HandMesh(l, Side(k), shape);
            _hand[k] = Part("Dlon" + side, _hands[k, 0]);
            _thigh[k] = Part("Udo" + side, ThighMesh(l));
            _shin[k] = Part("Piszczel" + side, ShinMesh(l));
            _foot[k] = Part("But" + side, FootMesh(l));
        }
        if (l.Style == KitHair.Pony) BuildTail(l);
        ResetPose(Vector3.Zero, 0f, 1);
    }

    MeshInstance3D Part(string name, ArrayMesh mesh, Node3D? parent = null, bool shadow = true)
    {
        var m = MeshKit.Add(parent ?? this, mesh, Paint, Vector3.Zero, null, name);
        if (!shadow) m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return m;
    }

    // przekroje tułowia od bioder do szyi, jak w StudentModel, tylko luźniejszy dół koszulki
    static readonly float[] TrunkY = { -0.07f, 0f, 0.10f, 0.22f, 0.33f, 0.40f, 0.445f, 0.48f, 0.505f, 0.53f };
    static readonly float[] TrunkW = { 0.184f, 0.180f, 0.174f, 0.174f, 0.186f, 0.188f, 0.165f, 0.105f, 0.066f, 0.056f };
    static readonly float[] TrunkD = { 0.142f, 0.136f, 0.130f, 0.124f, 0.122f, 0.112f, 0.098f, 0.080f, 0.062f, 0.054f };

    static float SignPow(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);

    static float Profile(float[] xs, float[] ys, float x)
    {
        int n = xs.Length, i = 0;
        while (i < n - 2 && x > xs[i + 1]) i++;
        float t = Unit((x - xs[i]) / (xs[i + 1] - xs[i]));
        return Mathf.CubicInterpolate(ys[i], ys[i + 1], ys[Math.Max(i - 1, 0)], ys[Math.Min(i + 2, n - 1)], t);
    }

    /// Punkt koszulki. phi: 0 = przód, π = plecy. y w proporcjach wzrostu 1.
    Vector3 TrunkAt(float phi, float y, float grow = 0f)
    {
        float w = Profile(TrunkY, TrunkW, y) * _wide + grow, d = Profile(TrunkY, TrunkD, y) * (0.5f + 0.5f * _wide) + grow;
        float q = (y - 0.33f) / 0.13f, r = (y - 0.075f) / 0.125f, front = Mathf.Max(0f, Mathf.Cos(phi));
        return new Vector3(w * SignPow(Mathf.Sin(phi), 0.8f), y * _tall, -d * SignPow(Mathf.Cos(phi), 0.8f) + 0.018f * Mathf.Exp(-q * q) - _belly * Mathf.Exp(-r * r) * front);
    }

    ArrayMesh TrunkMesh(KitLook l)
    {
        var m = new Sculpt();
        const int rows = 24;
        m.Surf(28, rows, (phi, v) =>
        {
            float y = Mathf.Lerp(0.53f, -0.07f, v);
            var p = TrunkAt(phi, y);
            return v <= 0f || v >= 1f ? new Vector3(0f, p.Y, 0f) : p;
        }, (phi, v) =>
        {
            float side = Mathf.Abs(Mathf.Sin(phi));
            return v > 0.93f || side > 0.97f && v is > 0.30f and < 0.94f ? l.Trim : l.Shirt;
        });
        m.Rope(20, true, v =>
        {
            float a = v * Mathf.Tau;
            return new Vector3(Mathf.Sin(a) * 0.066f, (0.494f - 0.008f * Mathf.Cos(a)) * l.Tall, 0.004f - Mathf.Cos(a) * 0.065f);
        }, 0.0125f, l.Trim);
        m.Lathe(14, l.Skin, new(0.590f * l.Tall, 0f), new(0.590f * l.Tall, 0.050f), new(0.50f * l.Tall, 0.052f), new(0.44f * l.Tall, 0.06f), new(0.44f * l.Tall, 0f));
        Number(m, l.Number, true, 0.205f, 0.215f, l.Digits);
        Number(m, l.Number, false, 0.120f, 0.262f, l.Digits);
        return m.Done();
    }

    /// Znak w kratce 0,6 x 1: łamane jak na sportowych koszulkach.
    static float[][] Glyph(char c) => c switch
    {
        '0' => new[] { new[] { 0f, 0.15f, 0.15f, 0f, 0.45f, 0f, 0.6f, 0.15f, 0.6f, 0.85f, 0.45f, 1f, 0.15f, 1f, 0f, 0.85f, 0f, 0.15f } },
        '1' => new[] { new[] { 0.10f, 0.78f, 0.34f, 1f, 0.34f, 0f }, new[] { 0.12f, 0f, 0.56f, 0f } },
        '2' => new[] { new[] { 0f, 0.82f, 0.15f, 1f, 0.45f, 1f, 0.6f, 0.85f, 0.6f, 0.62f, 0f, 0f, 0.6f, 0f } },
        '3' => new[] { new[] { 0f, 1f, 0.6f, 1f, 0.28f, 0.58f, 0.45f, 0.58f, 0.6f, 0.43f, 0.6f, 0.15f, 0.45f, 0f, 0.15f, 0f, 0f, 0.15f } },
        '4' => new[] { new[] { 0.46f, 0f, 0.46f, 1f, 0f, 0.3f, 0.66f, 0.3f } },
        '5' => new[] { new[] { 0.6f, 1f, 0.05f, 1f, 0.05f, 0.57f, 0.45f, 0.57f, 0.6f, 0.42f, 0.6f, 0.15f, 0.45f, 0f, 0.15f, 0f, 0f, 0.15f } },
        '6' => new[] { new[] { 0.6f, 0.85f, 0.45f, 1f, 0.15f, 1f, 0f, 0.85f, 0f, 0.15f, 0.15f, 0f, 0.45f, 0f, 0.6f, 0.15f, 0.6f, 0.4f, 0.45f, 0.55f, 0f, 0.55f } },
        '7' => new[] { new[] { 0f, 1f, 0.6f, 1f, 0.2f, 0f } },
        '8' => new[]
        {
            new[] { 0.15f, 0.54f, 0.45f, 0.54f, 0.6f, 0.69f, 0.6f, 0.87f, 0.47f, 1f, 0.13f, 1f, 0f, 0.87f, 0f, 0.69f, 0.15f, 0.54f },
            new[] { 0.15f, 0.54f, 0f, 0.39f, 0f, 0.15f, 0.15f, 0f, 0.45f, 0f, 0.6f, 0.15f, 0.6f, 0.39f, 0.45f, 0.54f },
        },
        _ => new[] { new[] { 0f, 0.15f, 0.15f, 0f, 0.45f, 0f, 0.6f, 0.15f, 0.6f, 0.85f, 0.45f, 1f, 0.15f, 1f, 0f, 0.85f, 0f, 0.6f, 0.15f, 0.45f, 0.6f, 0.45f } },
    };

    /// Numer naklejony na koszulkę: paski idą po krzywiźnie tułowia. y = dolna krawędź cyfr.
    void Number(Sculpt m, string text, bool back, float high, float y, Color c)
    {
        const float gap = 0.86f, half = 0.095f;          // odstęp cyfr i pół grubości kreski w wysokościach cyfry
        float flip = back ? 1f : -1f, start = -0.5f * (gap * (text.Length - 1) + 0.6f);
        for (int i = 0; i < text.Length; i++)
            foreach (var line in Glyph(text[i]))
                for (int j = 0; j + 3 < line.Length; j += 2)
                {
                    var a = new Vector2(line[j], line[j + 1]);
                    var b = new Vector2(line[j + 2], line[j + 3]);
                    var d = (b - a).Normalized() * half;
                    var side = new Vector2(-d.Y, d.X);
                    a -= d * 0.55f;
                    b += d * 0.55f;
                    int n = Mathf.Max(1, Mathf.CeilToInt((b - a).Length() * 9f));
                    for (int q = 0; q < n; q++)
                    {
                        var p0 = a.Lerp(b, (float)q / n);
                        var p1 = a.Lerp(b, (q + 1f) / n);
                        m.Quad(Cloth(p0 + side), Cloth(p1 + side), Cloth(p1 - side), Cloth(p0 - side), new Vector3(0f, 0f, flip), c);
                    }
                }

        Vector3 Cloth(Vector2 g)
        {
            // y koszulki jest w proporcjach wzrostu 1, dlatego przez _tall skaluje się samo
            float gx = (g.X + start) * high, gy = y + g.Y * high, w = Profile(TrunkY, TrunkW, gy) * _wide;
            float phi = Mathf.Asin(Mathf.Clamp(SignPow(gx * flip / w, 1.25f), -1f, 1f));
            var at = TrunkAt(back ? Mathf.Pi - phi : phi, gy);
            return new Vector3(gx * flip, at.Y, at.Z + 0.0075f * flip);
        }
    }

    ArrayMesh HipsMesh(KitLook l)
    {
        var m = new Sculpt();
        float w = l.Wide, d = 0.5f + 0.5f * l.Wide;
        m.Lathe(24, l.Shorts, new(0.045f, 0f), new(0.045f, 0.140f * w, 0.100f * d), new(0f, 0.160f * w, 0.116f * d), new(-0.06f, 0.168f * w, 0.128f * d), new(-0.105f, 0.120f * w, 0.105f * d), new(-0.120f, 0f));
        return m.Done();
    }

    ArrayMesh UpperMesh(KitLook l)
    {
        var m = new Sculpt();
        float f = Mathf.Lerp(1f, l.Wide, 0.7f), len = UpperLen * l.Tall;
        if (l.LongSleeves)
            m.Lathe(14, l.Shirt, new(0.040f, 0f), new(0.034f, 0.026f * f), new(0.018f, 0.048f * f), new(-0.010f, 0.061f * f), new(-0.06f, 0.063f * f), new(-0.6f * len, 0.056f * f), new(-len, 0.050f * f), new(-len - 0.035f, 0.032f * f), new(-len - 0.047f, 0f));
        else
        {
            m.Lathe(14, l.Skin, new(-0.08f, 0f), new(-0.08f, 0.046f * f), new(-0.6f * len, 0.045f * f), new(-len, 0.041f * f), new(-len - 0.028f, 0.028f * f), new(-len - 0.040f, 0f));
            m.Lathe(14, l.Shirt, new(0.040f, 0f), new(0.034f, 0.026f * f), new(0.018f, 0.048f * f), new(-0.010f, 0.061f * f), new(-0.06f, 0.065f * f), new(-0.145f, 0.068f * f, 0f, l.Trim), new(-0.165f, 0.069f * f), new(-0.160f, 0.050f * f), new(-0.150f, 0f));
        }
        return m.Done();
    }

    ArrayMesh ForeMesh(KitLook l)
    {
        var m = new Sculpt();
        float f = Mathf.Lerp(1f, l.Wide, 0.6f), len = ForeLen * l.Tall;
        if (l.LongSleeves)
            m.Lathe(14, l.Shirt, new(0.040f, 0f), new(0.030f, 0.034f * f), new(0f, 0.048f * f), new(-0.5f * len, 0.046f * f), new(-len + 0.045f, 0.040f, 0f, l.Trim), new(-len + 0.012f, 0.036f), new(-len + 0.012f, 0f));
        else
            m.Lathe(14, l.Skin, new(0.036f, 0f), new(0.028f, 0.028f * f), new(0f, 0.041f * f), new(-0.3f * len, 0.043f * f), new(-0.8f * len, 0.030f), new(-len, 0.026f), new(-len - 0.02f, 0f));
        if (l.LongSleeves) m.Lathe(10, l.Skin, new(-len + 0.03f, 0f), new(-len + 0.03f, 0.026f), new(-len - 0.01f, 0.025f), new(-len - 0.02f, 0f));
        return m.Done();
    }

    /// Dłoń: nadgarstek w zerze, palce +Y, wnętrze +Z, kciuk po stronie s.
    static ArrayMesh HandMesh(KitLook l, float s, int shape)
    {
        var m = new Sculpt();
        var c = l.Gloves ? l.Accent : l.Skin;
        float g = l.Gloves ? 1.28f : 1.08f;
        m.At = new Transform3D(Basis.FromScale(Vector3.One * g), Vector3.Zero);
        m.Ball(new Vector3(0.070f, 0.088f, 0.036f), new Vector3(0f, 0.040f, 0f), c);
        if (shape == 0)
        {
            for (int i = 0; i < 4; i++)
                m.Ball(new Vector3(0.0185f, i is 0 or 3 ? 0.066f : 0.076f, 0.0185f), new Vector3((i - 1.5f) * 0.0172f, i is 0 or 3 ? 0.094f : 0.102f, 0.002f), c, new Vector3(0f, 0f, (1.5f - i) * 4f), 8, 6);
            m.Ball(new Vector3(0.021f, 0.066f, 0.021f), new Vector3(s * 0.044f, 0.050f, 0.004f), c, new Vector3(0f, 0f, s * -42f), 8, 6);
        }
        else
        {
            for (int i = 0; i < 4; i++)
                m.Ball(new Vector3(0.0195f, 0.044f, 0.046f), new Vector3((i - 1.5f) * 0.0172f, 0.074f, 0.016f), c, null, 8, 6);
            if (shape == 1) m.Ball(new Vector3(0.050f, 0.021f, 0.022f), new Vector3(s * 0.014f, 0.058f, 0.040f), c, null, 8, 6);
            else m.Ball(new Vector3(0.074f, 0.024f, 0.024f), new Vector3(s * 0.062f, 0.048f, 0.010f), c, new Vector3(0f, 0f, s * 10f), 10, 6);
        }
        return m.Done();
    }

    ArrayMesh ThighMesh(KitLook l)
    {
        var m = new Sculpt();
        float f = Mathf.Lerp(1f, l.Wide, 0.7f), len = Bone * l.Tall;
        if (l.Pants)
        {
            m.Lathe(16, l.Shorts, new(0.038f, 0f), new(0.030f, 0.045f * f), new(0f, 0.084f * f), new(-0.12f, 0.088f * f), new(-0.7f * len, 0.072f * f), new(-len, 0.064f * f), new(-len - 0.045f, 0.040f * f), new(-len - 0.058f, 0f));
            return m.Done();
        }
        m.Lathe(16, l.Skin, new(-0.15f, 0f), new(-0.15f, 0.074f * f), new(-0.6f * len, 0.069f * f), new(-0.88f * len, 0.056f * f), new(-len, 0.055f * f), new(-len - 0.035f, 0.040f * f), new(-len - 0.050f, 0f));
        // nogawka luźna, z lamówką
        m.Lathe(16, l.Shorts, new(0.038f, 0f), new(0.030f, 0.045f * f), new(0f, 0.084f * f), new(-0.12f, 0.097f * f), new(-0.225f, 0.103f * f, 0f, l.Trim), new(-0.243f, 0.104f * f), new(-0.236f, 0.078f * f), new(-0.215f, 0f));
        return m.Done();
    }

    ArrayMesh ShinMesh(KitLook l)
    {
        var m = new Sculpt();
        float f = Mathf.Lerp(1f, l.Wide, 0.6f), len = Bone * l.Tall;
        if (l.Pants)
        {
            m.Lathe(14, l.Shorts, new(0.045f, 0f), new(0.035f, 0.044f * f), new(0f, 0.064f * f), new(-0.45f * len, 0.062f * f, off: 0.006f), new(-len + 0.075f, 0.052f * f), new(-len + 0.045f, 0.047f), new(-len + 0.020f, 0.047f), new(-len + 0.020f, 0f));
            m.Lathe(12, l.Socks, new(-len + 0.05f, 0f), new(-len + 0.05f, 0.038f), new(-len - 0.02f, 0.038f), new(-len - 0.03f, 0f));
            return m.Done();
        }
        m.Lathe(14, l.Skin, new(0.034f, 0f), new(0.026f, 0.036f * f), new(0f, 0.054f * f), new(-0.10f, 0.052f * f, off: 0.004f), new(-0.14f, 0.052f * f, off: 0.006f), new(-0.14f, 0f));
        // getra podciągnięta pod kolano, z wywinięciem
        m.Lathe(14, l.Socks, new(-0.075f, 0f), new(-0.075f, 0.060f * f, 0f, l.Trim, 0.003f), new(-0.108f, 0.062f * f, off: 0.005f), new(-0.110f, 0.058f * f, off: 0.006f), new(-0.17f, 0.060f * f, off: 0.010f), new(-0.30f, 0.048f, off: 0.004f), new(-len + 0.03f, 0.040f), new(-len - 0.02f, 0.040f), new(-len - 0.03f, 0f));
        return m.Done();
    }

    /// But: kostka w zerze, palce -Z.
    static ArrayMesh FootMesh(KitLook l)
    {
        var m = new Sculpt();
        var sole = l.Boots.Darkened(0.55f);
        m.Pillow(new Vector3(0.046f, 0.040f, 0.128f), new Vector3(0f, -0.040f, -0.062f), l.Boots, 0.75f);
        m.Pillow(new Vector3(0.049f, 0.011f, 0.133f), new Vector3(0f, -0.074f, -0.062f), sole, 0.6f);
        m.Ball(new Vector3(0.090f, 0.085f, 0.100f), new Vector3(0f, -0.022f, 0.010f), l.Boots);
        for (int i = 0; i < 3; i++)       // sznurówki
            m.Ball(new Vector3(0.050f, 0.010f, 0.012f), new Vector3(0f, -0.004f - 0.006f * i, -0.058f - 0.024f * i), l.Trim, new Vector3(-14f, 0f, 0f), 8, 4);
        return m.Done();
    }

    // ---------- głowa ----------

    const float EyeY = 0.016f, BrowY = 0.060f;
    static readonly float BrowZ = FaceZ(0.044f, 0.060f) - 0.007f;

    static Vector3 Dir(float phi, float theta) =>
        new(Mathf.Sin(theta) * Mathf.Sin(phi), Mathf.Cos(theta), -Mathf.Sin(theta) * Mathf.Cos(phi));

    /// Punkt na czaszce w kierunku n (środek czaszki w zerze); grow = odsunięcie na włosy. Kształt jak w StudentModel.
    static Vector3 SkullAt(Vector3 n, float grow)
    {
        float jaw = n.Y < 0f ? 1f - 0.24f * n.Y * n.Y : 1f;
        return new Vector3(n.X * (SkullR.X + grow) * jaw, n.Y * (SkullR.Y + grow), n.Z * (SkullR.Z + grow) * (n.Z > 0f ? jaw : 1f));
    }

    static float FaceZ(float x, float y)
    {
        float ny = y / SkullR.Y, jaw = ny < 0f ? 1f - 0.24f * ny * ny : 1f, nx = x / (SkullR.X * jaw);
        return -SkullR.Z * Mathf.Sqrt(Mathf.Max(0.05f, 1f - nx * nx - ny * ny));
    }

    static ArrayMesh EyesMesh()
    {
        var m = new Sculpt();
        foreach (float s in new[] { -1f, 1f }) m.Ball(new Vector3(0.047f, 0.053f, 0.027f), new Vector3(s * 0.042f, 0f, 0f), new Color("f8f5ec"));
        return m.Done();
    }

    static ArrayMesh PupilsMesh()
    {
        var m = new Sculpt();
        foreach (float s in new[] { -1f, 1f }) m.Ball(new Vector3(0.0225f, 0.0265f, 0.012f), new Vector3(s * 0.042f, 0f, -0.0102f), Palette.Ink, null, 10, 6);
        return m.Done();
    }

    static ArrayMesh BrowMesh(KitLook l, float s)
    {
        var m = new Sculpt();
        m.Ball(new Vector3(0.050f, 0.0135f * l.Brow, 0.015f), Vector3.Zero, l.Hair.Darkened(0.25f), new Vector3(0f, s * -16f, 0f), 10, 6);
        return m.Done();
    }

    static ArrayMesh[] MouthMeshes()
    {
        var all = new ArrayMesh[4];
        var ink = new Color("7a3b34");
        for (int i = 0; i < 4; i++)
        {
            var m = new Sculpt();
            float bend = i == 1 ? 0.016f : i == 2 ? -0.014f : 0.002f;
            if (i < 3)
                m.Rope(8, false, v =>
                {
                    float x = (v - 0.5f) * 0.054f, y = -0.070f + bend * (4f * (v - 0.5f) * (v - 0.5f) - 0.4f);
                    return new Vector3(x, SkullY + y, FaceZ(x, y) - 0.002f);
                }, 0.0042f, ink);
            else
            {
                m.Ball(new Vector3(0.046f, 0.040f, 0.016f), new Vector3(0f, SkullY - 0.070f, FaceZ(0f, -0.070f) + 0.002f), new Color("4a1f1c"));
                m.Ball(new Vector3(0.034f, 0.010f, 0.010f), new Vector3(0f, SkullY - 0.057f, FaceZ(0f, -0.057f) - 0.003f), Palette.Paper, null, 10, 6);
            }
            all[i] = m.Done();
        }
        return all;
    }

    ArrayMesh HeadMesh(KitLook l)
    {
        var m = new Sculpt { At = new Transform3D(Basis.Identity, new Vector3(0f, SkullY, 0f)) };
        m.Surf(24, 16, (phi, v) => SkullAt(Dir(phi, v * Mathf.Pi), 0f), (_, _) => l.Skin);
        foreach (float s in new[] { -1f, 1f })
        {
            m.Ball(new Vector3(0.030f, 0.058f, 0.042f), new Vector3(s * 0.107f, -0.004f, 0.006f), l.Skin.Darkened(0.05f), new Vector3(0f, s * -18f, 0f), 10, 6);
            if (l.Blush) m.Ball(new Vector3(0.044f, 0.030f, 0.014f), new Vector3(s * 0.062f, -0.030f, FaceZ(0.062f, -0.030f) + 0.003f), l.Skin.Lerp(Palette.Red, 0.35f), new Vector3(0f, s * -32f, 0f), 10, 6);
        }
        m.Ball(new Vector3(0.030f, 0.042f, 0.040f), new Vector3(0f, -0.022f, FaceZ(0f, -0.022f) - 0.006f), l.Skin.Darkened(0.07f));
        if (l.Beard)
        {
            var beard = l.Skin.Lerp(l.Hair, 0.6f);
            m.Ball(new Vector3(0.140f, 0.085f, 0.105f), new Vector3(0f, -0.103f, -0.052f), beard, null, 16, 8);
            m.Ball(new Vector3(0.052f, 0.012f, 0.012f), new Vector3(0f, -0.050f, FaceZ(0f, -0.050f) - 0.001f), beard, null, 8, 4);
        }
        HairMesh(l, m);
        if (l.Band)
            m.Rope(32, true, v => SkullAt(Dir(v * Mathf.Tau, HairEdge(v * Mathf.Tau, 58f, 72f, 88f)), 0.014f), 0.012f, l.Accent);
        if (l.Glasses)
        {
            float z = FaceZ(0.042f, 0.014f) - 0.021f;
            foreach (float s in new[] { -1f, 1f })
            {
                m.Rope(18, true, v => new Vector3(s * 0.043f + 0.0325f * Mathf.Cos(v * Mathf.Tau), EyeY + 0.0325f * Mathf.Sin(v * Mathf.Tau), z), 0.0042f, Palette.Ink);
                m.Rope(3, false, v => new Vector3(s * 0.076f, 0.018f, z + 0.002f).Lerp(new Vector3(s * 0.120f, 0.018f, 0.020f), v), 0.0040f, Palette.Ink);
            }
            m.Rope(2, false, v => new Vector3(Mathf.Lerp(-0.012f, 0.012f, v), 0.022f, z), 0.0038f, Palette.Ink);
        }
        return m.Done();
    }

    static float HairEdge(float phi, float front, float side, float back)
    {
        float c = Mathf.Cos(phi), k = Mathf.Abs(c);
        return Mathf.DegToRad(Mathf.Lerp(side, c > 0f ? front : back, k * k * (3f - 2f * k)));
    }

    /// Czepek włosów: jak nisko schodzi (stopnie od czubka) z przodu, z boku i z tyłu.
    static void Shell(Sculpt m, Color c, float grow, float front, float side, float back, Func<float, float, float>? bump = null)
    {
        const int nv = 11;
        m.Surf(36, nv, (phi, v) =>
        {
            float th = HairEdge(phi, front, side, back) * Mathf.Min(1f, v * nv / (nv - 1f));
            float g = v >= 1f ? -0.012f : grow + (bump == null ? 0f : bump(phi, th) * Mathf.Min(1f, 2f * Mathf.Sin(th)));
            return SkullAt(Dir(phi, th), g);
        }, (_, _) => c);
    }

    static void HairMesh(KitLook l, Sculpt m)
    {
        var hair = l.Hair;
        switch (l.Style)
        {
            case KitHair.Short:
                Shell(m, hair.Lerp(l.Skin, 0.35f), 0.005f, 60f, 90f, 124f);
                Shell(m, hair, 0.017f, 56f, 74f, 98f, (p, _) => 0.005f * Mathf.Cos(5f * p + 0.7f) + 0.004f * Mathf.Cos(9f * p));
                for (int i = 0; i < 5; i++)
                {
                    float a = (i - 2) * 0.34f + 0.12f;
                    m.Ball(new Vector3(0.052f, 0.034f, 0.060f), SkullAt(Dir(a, 0.92f), 0.012f), hair, new Vector3(-24f, 20f - Mathf.RadToDeg(a), 12f), 10, 6);
                }
                break;
            case KitHair.Slick:
                Shell(m, hair, 0.011f, 50f, 86f, 122f, (p, t) =>
                {
                    float q = (Mathf.Sin(t) * Mathf.Sin(p) + 0.40f) / 0.07f;
                    return Mathf.Cos(p) > -0.3f ? -0.008f * Mathf.Exp(-q * q) : 0f;
                });
                break;
            case KitHair.Bun:
                Shell(m, hair, 0.012f, 53f, 90f, 114f);
                m.Ball(new Vector3(0.118f, 0.108f, 0.112f), new Vector3(0f, 0.118f, 0.118f), hair.Lightened(0.05f), null, 14, 8);
                m.Rope(16, true, v => new Vector3(0.046f * Mathf.Cos(v * Mathf.Tau), 0.090f + 0.032f * Mathf.Sin(v * Mathf.Tau), 0.086f - 0.033f * Mathf.Sin(v * Mathf.Tau)), 0.009f, l.Accent);
                break;
            case KitHair.Pony:
                Shell(m, hair, 0.013f, 50f, 100f, 122f, (p, _) => 0.002f * Mathf.Cos(13f * p));
                break;
            case KitHair.Curly:
                Shell(m, hair, 0.020f, 54f, 98f, 120f);
                const int n = 60;
                for (int i = 0; i < n; i++)
                {
                    float th = Mathf.Acos(1f - 2f * (i + 0.5f) / n), ph = i * 2.39996f % Mathf.Tau;
                    if (th > HairEdge(ph, 56f, 98f, 122f)) continue;
                    float size = 0.060f + 0.022f * Mathf.Abs(Mathf.Sin(i * 12.9f));
                    m.Ball(new Vector3(size, size * 0.92f, size), SkullAt(Dir(ph, th), 0.026f + 0.010f * Mathf.Sin(i * 7.7f)), i % 3 == 0 ? hair.Lightened(0.07f) : hair, null, 8, 5);
                }
                break;
            case KitHair.Beanie:
                Shell(m, hair, 0.009f, 54f, 98f, 122f);
                Shell(m, l.Accent, 0.021f, 49f, 70f, 90f, (p, t) => 0.0022f * Mathf.Cos(18f * p) + 0.026f * Mathf.Sin(2f * t) * Mathf.Max(0f, -Mathf.Cos(p)));
                m.Rope(36, true, v => SkullAt(Dir(v * Mathf.Tau, HairEdge(v * Mathf.Tau, 46f, 67f, 87f)), 0.021f), 0.017f, l.Accent.Darkened(0.12f));
                break;
            case KitHair.Hood:
                Shell(m, hair, 0.010f, 62f, 92f, 110f, (p, _) => 0.006f * Mathf.Cos(6f * p));
                m.Surf(30, 13, (phi, v) => v >= 1f ? HoodAt(phi, 1f, -0.010f) : HoodAt(phi, Mathf.Min(1f, v * 13f / 12f), 0f), (_, _) => l.Shirt);
                m.Surf(30, 10, (phi, v) => HoodAt(phi, v, -0.006f), (_, _) => l.Shirt.Darkened(0.45f), true);
                m.Rope(30, true, v => HoodAt(v * Mathf.Tau, 0.985f, 0f), 0.012f, l.Shirt.Darkened(0.15f));
                break;
        }
    }

    /// Kaptur: biegun z tyłu głowy, otwór wokół twarzy. t = 0..1 od bieguna do brzegu.
    static Vector3 HoodAt(float phi, float t, float grow)
    {
        float c = Mathf.Cos(phi);
        float th = t * Mathf.DegToRad(c > 0f ? Mathf.Lerp(100f, 112f, c) : Mathf.Lerp(100f, 104f, -c));
        float q = (th - 0.75f) / 0.45f, peak = 0.026f * Mathf.Exp(-q * q) * Mathf.Max(0f, c) * Mathf.Min(1f, 2f * th);
        float g = 0.026f + grow + peak;
        return new Vector3(Mathf.Sin(th) * Mathf.Sin(phi) * (SkullR.X + g), Mathf.Sin(th) * c * (SkullR.Y + g), Mathf.Cos(th) * (SkullR.Z + g + 0.006f));
    }

    /// Kucyk na osobnym przegubie: w biegu odstaje i kołysze się.
    void BuildTail(KitLook l)
    {
        _tail = MeshKit.Pivot(_head, new Vector3(0f, SkullY + 0.062f, 0.122f), "Kucyk");
        var m = new Sculpt();
        m.Rope(10, false, v => new Vector3(0f, 0.012f - 0.30f * v * v - 0.03f * v, 0.075f * Mathf.Sin(1.9f * v)), v => 0.012f + 0.030f * Mathf.Sin(Mathf.Pi * Mathf.Pow(v, 0.7f)), l.Hair);
        m.Ball(new Vector3(0.050f, 0.040f, 0.026f), new Vector3(0f, 0.006f, 0.008f), l.Accent);
        Part("Wlosy", m.Done(), _tail);
    }

    // ---------- rzeźbienie ----------

    /// Przekrój bryły obrotowej: wysokość, promień w bok i w przód (0 = taki sam), przesunięcie w tył, kolor pasa do następnego przekroju.
    readonly struct Ring
    {
        public readonly float Y, X, Z, Off;
        public readonly Color? C;
        public Ring(float y, float x, float z = 0f, Color? c = null, float off = 0f) { Y = y; X = x; Z = z; Off = off; C = c; }
    }

    /// Składa bryły w jedną siatkę. Kolor należy do ścianki, a normalne są gładkie, więc granice kolorów są ostre.
    sealed class Sculpt
    {
        public Transform3D At = Transform3D.Identity;

        readonly List<Vector3> _p = new(), _n = new();
        readonly List<Color> _c = new();
        readonly List<int> _i = new();
        readonly Dictionary<(int, Color), int> _seen = new();

        /// a w [0, 2π) dookoła, v w [0, 1] wzdłuż; color pyta o środek ścianki. Zwrot ścianek ustala sama: na zewnątrz albo (inside) do środka.
        public void Surf(int nu, int nv, Func<float, float, Vector3> f, Func<float, float, Color> color, bool inside = false)
        {
            var p = new Vector3[nu * (nv + 1)];
            var n = new Vector3[p.Length];
            var mid = Vector3.Zero;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    p[j * nu + i] = At * f(i * Mathf.Tau / nu, (float)j / nv);
                    mid += p[j * nu + i];
                }
            mid /= p.Length;

            float volume = 0f;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * nu + i, b = j * nu + (i + 1) % nu;
                    volume += Tri(p, n, mid, b, a, a + nu) + Tri(p, n, mid, b, a + nu, b + nu);
                }
            bool flip = volume < 0f != inside;
            for (int e = 0; e < 2; e++)      // biegun: wspólna normalna
            {
                int row = e * nv * nu;
                if (p[row].DistanceTo(p[row + 1]) > 1e-5f || p[row].DistanceTo(p[row + nu / 2]) > 1e-5f) continue;
                var sum = Vector3.Zero;
                for (int i = 0; i < nu; i++) sum += n[row + i];
                for (int i = 0; i < nu; i++) n[row + i] = sum;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].LengthSquared() > 1e-18f ? n[i].Normalized() * (flip ? -1f : 1f) : Vector3.Up;

            _seen.Clear();
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    var c = color((i + 0.5f) * Mathf.Tau / nu, (j + 0.5f) / nv);
                    int a = Vert(p, n, j * nu + i, c), b = Vert(p, n, j * nu + (i + 1) % nu, c);
                    int d = Vert(p, n, (j + 1) * nu + i, c), e = Vert(p, n, (j + 1) * nu + (i + 1) % nu, c);
                    if (flip) { Face(b, d, a); Face(b, e, d); }
                    else { Face(b, a, d); Face(b, d, e); }
                }
        }

        int Vert(Vector3[] p, Vector3[] n, int k, Color c)
        {
            if (_seen.TryGetValue((k, c), out int at)) return at;
            at = _p.Count;
            _seen[(k, c)] = at;
            _p.Add(p[k]);
            _n.Add(n[k]);
            _c.Add(c);
            return at;
        }

        void Face(int a, int b, int c)
        {
            _i.Add(a);
            _i.Add(b);
            _i.Add(c);
        }

        /// Dodaje normalną trójkąta (przód = zgodnie z ruchem wskazówek zegara) i zwraca jego udział w objętości.
        static float Tri(Vector3[] p, Vector3[] n, Vector3 mid, int x, int y, int z)
        {
            var m = (p[z] - p[x]).Cross(p[y] - p[x]);
            n[x] += m;
            n[y] += m;
            n[z] += m;
            return (p[x] - mid).Dot(m);
        }

        /// Elipsoida o średnicach size.
        public void Ball(Vector3 size, Vector3 pos, Color c, Vector3? rotDeg = null, int nu = 12, int nv = 8)
        {
            var r = rotDeg ?? Vector3.Zero;
            var turn = Basis.FromEuler(new Vector3(Mathf.DegToRad(r.X), Mathf.DegToRad(r.Y), Mathf.DegToRad(r.Z)));
            Surf(nu, nv, (a, v) => pos + turn * (Dir(a, v * Mathf.Pi) * size * 0.5f), (_, _) => c);
        }

        /// Superelipsoida o półosiach r: im mniejsze soft, tym bardziej kanciasta.
        public void Pillow(Vector3 r, Vector3 pos, Color c, float soft)
        {
            Surf(18, 10, (a, v) =>
            {
                float ring = v is <= 0f or >= 1f ? 0f : Mathf.Pow(Mathf.Sin(v * Mathf.Pi), soft);
                return pos + new Vector3(r.X * ring * SignPow(Mathf.Sin(a), soft), r.Y * SignPow(Mathf.Cos(v * Mathf.Pi), soft), -r.Z * ring * SignPow(Mathf.Cos(a), soft));
            }, (_, _) => c);
        }

        /// Bryła obrotowa wokół Y z podanych przekrojów, od góry do dołu.
        public void Lathe(int nu, Color c, params Ring[] rings)
        {
            int last = rings.Length - 1;
            Surf(nu, last, (a, v) =>
            {
                var r = rings[Mathf.RoundToInt(v * last)];
                return new Vector3(Mathf.Sin(a) * r.X, r.Y, r.Off - Mathf.Cos(a) * (r.Z > 0f ? r.Z : r.X));
            }, (_, v) => rings[Mathf.Clamp(Mathf.FloorToInt(v * last), 0, last)].C ?? c);
        }

        public void Rope(int nv, bool loop, Func<float, Vector3> path, float r, Color c) => Rope(nv, loop, path, _ => r, c);

        /// Wałek wzdłuż krzywej; loop = zamknięta pętla, inaczej końce są zaślepione.
        public void Rope(int nv, bool loop, Func<float, Vector3> path, Func<float, float> r, Color c)
        {
            int rows = loop ? nv : nv + 2;
            Surf(8, rows, (a, v) =>
            {
                float q = loop ? v : Mathf.Clamp((v * rows - 1f) / nv, 0f, 1f);
                var at = path(q);
                if (!loop && (v <= 0f || v >= 1f)) return at;
                var along = (path(q + 0.004f) - path(q - 0.004f)).Normalized();
                var x = along.Cross(Mathf.Abs(along.Y) > 0.9f ? Vector3.Back : Vector3.Up).Normalized();
                return at + (x * Mathf.Cos(a) + x.Cross(along) * Mathf.Sin(a)) * r(q);
            }, (_, _) => c);
        }

        /// Płaski czworokąt widoczny od strony normal.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color)
        {
            int at = _p.Count;
            _p.Add(At * a);
            _p.Add(At * b);
            _p.Add(At * c);
            _p.Add(At * d);
            for (int i = 0; i < 4; i++) { _n.Add(normal); _c.Add(color); }
            bool front = (c - a).Cross(b - a).Dot(normal) > 0f;
            if (front) { Face(at, at + 1, at + 2); Face(at, at + 2, at + 3); }
            else { Face(at, at + 2, at + 1); Face(at, at + 3, at + 2); }
        }

        public ArrayMesh Done()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _p.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}
