using System;
using Godot;

namespace OstatniaLawka;

// Smoke = tanh(1.4 * suma mas), kłęby spod ławki liczą się x0.4.
// Szczyt po wydechu (0.9 s na pełne płuca): cloud 1.0 -> 0.85, 0.75 -> 0.73, 0.5 -> 0.55..0.58, 0.25 -> 0.30..0.33; 1.0 pod ławką -> 0.47.
//
// Sekundy od KOŃCA pełnego wydechu (cloud = 1.0) do Smoke < 0.25. Policzone skryptem w Pythonie odwzorowującym
// Spawn/Simulate/UpdateMeters (60 kl./s, średnia z 6 ziaren, okno i zeszyt ruszają zaraz po wydechu):
//
//   SmokeDecayMul  bez niczego  okno  zeszyt  okno+zeszyt  pod ławką  pod ławką+zeszyt
//   1.25 (lekcja 1)    5.9      3.3    2.0       1.2          3.4          1.2
//   1.10 (lekcja 2)    6.7      3.8    2.3       1.4          3.9          1.4
//   1.00 (lekcja 3)    7.4      4.2    2.7       1.5          4.3          1.5
//   0.95 (lekcja 4)    7.9      4.4    2.9       1.6          4.6          1.6
//   0.90 (lekcja 5)    8.3      4.6    3.1       1.7          4.9          1.7
//   1.60 (WF)          4.7        (nie ma okna ani ławki; machanie rękami: 2.5)
//
// Buch cloud = 0.25 na poziomie z mnożnikiem 1.0 schodzi poniżej 0.25 w 1.1..1.6 s bez pomocy.

/// Dym: pula kłębów na CPU i jeden MultiMesh. Właściciel G.S.Smoke i G.S.Smell.
public partial class SmokeSystem : Node3D, IModule
{
    // --- strojenie mechaniki ---
    const int MaxPuffs = 90;
    const float Unit = 0.025f;            // średnia masa kłębu
    const float HalfLife = 3.2f;          // s, nad ławką
    const float HalfLifeLow = 4.2f;       // s, pod blatem powietrze stoi
    const float FanBoost = 3f, WindowBoost = 1.8f;
    const float OpenFan = 2f, OpenFanBoost = 1.9f;   // gołe ręce rozwiewają słabiej niż zeszyt; na boisku wiatr od razu niesie dym, więc machanie rękami sięga tyle razy dalej niż zeszyt nad ławką
    const float LowVisibility = 0.4f;
    const float Gain = 1.4f;              // nasycenie Smoke
    const float SmellPerMass = 0.10f, SmellFade = 0.01f, SmellFadeWindow = 0.05f;
    const float MinMass = 0.0006f;

    // --- strojenie obrazu ---
    const int HazeCount = 3;
    const float Opacity = 0.5f;           // krycie kłębu z gęstości masa / promień^2
    const float QuadScale = 1.3f;         // połowa boku billboardu względem promienia
    const float BoardTau = 0.5f;          // limit gęstości na linii oko -> tablica (krycie ok. 0.4..0.6)
    const int Cell = 128;                 // piksele jednego wariantu w atlasie 2x2

    // --- WF: pod gołym niebem nie ma ścian ani ławek, dym odlatuje z wiatrem i rozchodzi się szerzej ---
    const float OpenCap = 1.2f, OpenGrow = 1.3f, OpenTurbulence = 1.7f;
    static readonly Vector3 OpenTint = new(0.94f, 0.99f, 1.06f);
    const float OpenSun = 0.72f;

    struct Puff
    {
        public Vector3 Pos, Vel;
        public float Mass, Radius, Age, Hold, Phase, Rot, Spin;
        public int Variant;
        public bool Low, Deco;            // Deco = ozdoba, nie wpływa na G.S.Smoke
    }

    readonly Puff[] _puffs = new Puff[MaxPuffs];
    int _count;

    float _acc, _nextUnit = Unit, _sinceEmit;
    Vector3 _emitPos, _emitDir = Vector3.Forward;
    bool _emitLow;

    float _time, _fan, _haze;
    GamePhase _phase;
    readonly Random _vis = new(11);
    float _decoTimer, _decoGap;
    int _decoLeft;
    Vector3 _swirl = new(-2.4f, 1.6f, 2.4f);

    float _gust, _gustT;                  // siła podmuchu i czas od jego startu
    float _dark, _tau = BoardTau;         // 0..1 wygładzona ciemność sali
    bool _open;                           // ta lekcja toczy się na boisku

    static readonly Aabb RoomBox = new(new Vector3(-Layout.HalfW - 1.5f, -0.5f, -Layout.HalfL - 0.5f),
                                       new Vector3(2f * Layout.HalfW + 2f, Layout.Height + 1f, 2f * Layout.HalfL + 1f));
    static readonly Aabb PitchBox = new(new Vector3(-16f, -0.5f, -12f), new Vector3(24f, 10f, 20f));

    MultiMesh _mm = null!;
    MultiMeshInstance3D _node = null!;
    ShaderMaterial _mat = null!;
    Callable _render;
    bool _renderQueued, _needSun = true;
    Vector3 _sun = new Vector3(-0.82f, 0.42f, 0.28f).Normalized();

    readonly float[] _alpha = new float[MaxPuffs], _raw = new float[MaxPuffs], _over = new float[MaxPuffs], _key = new float[MaxPuffs];
    readonly int[] _order = new int[MaxPuffs];
    readonly Vector3[] _rays = new Vector3[10];

    /// Liczba żywych kłębów (razem z ozdobnymi).
    public int ActiveCount => _count;
    /// Kierunek DO słońca. Domyślnie czytany z DirectionalLight3D sali.
    public Vector3 SunDir => _sun;

    static readonly StringName PTint = "room_tint", PSun = "sun_level", PDark = "dark", PBeam = "beam_power", PSteam = "steam", POpen = "outdoors";

    // ================= cykl życia =================

    public void Build()
    {
        _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Fx/smoke.gdshader") };
        _mat.SetShaderParameter("puff_tex", BakeAtlas());
        _mat.SetShaderParameter("col_glow", Palette.VapeLed);
        _mat.SetShaderParameter("window_x", -Layout.HalfW);
        _mat.SetShaderParameter("window_z", new Vector4(Layout.WindowZ[0], Layout.WindowZ[1], Layout.WindowZ[2], Layout.WindowZ[3]));
        _mat.SetShaderParameter("window_y", new Vector2(Layout.WindowSillY, Layout.WindowTopY));
        _mat.SetShaderParameter("sun_dir", _sun);
        _mat.SetShaderParameter("beam_from", RoomFx.BeamFrom);
        _mat.SetShaderParameter("beam_dir", (RoomFx.ScreenAt - RoomFx.BeamFrom).Normalized());
        _mat.SetShaderParameter("beam_cos", new Vector2(MathF.Cos(Mathf.DegToRad(RoomFx.BeamAngle)), MathF.Cos(Mathf.DegToRad(RoomFx.BeamAngle * 0.72f))));
        _mat.SetShaderParameter("screen_at", RoomFx.ScreenAt);
        _mat.SetShaderParameter("steam_at", Layout.KettlePos + new Vector3(0.25f, 0.5f, 0f));

        // Format i dane własne muszą być ustawione przed InstanceCount.
        _mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f) },
        };
        _mm.InstanceCount = MaxPuffs + HazeCount;
        _mm.VisibleInstanceCount = 0;

        _node = new MultiMeshInstance3D
        {
            Name = "Kleby",
            Multimesh = _mm,
            MaterialOverride = _mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = RoomBox,
        };
        AddChild(_node);

        _render = Callable.From(Render);
        Bus.SmokeEmitted += OnSmoke;
    }

    public override void _ExitTree() => Bus.SmokeEmitted -= OnSmoke;

    public void ResetForLevel(LevelConfig cfg)
    {
        _open = cfg.Where == Place.Pitch;
        _node.CustomAabb = _open ? PitchBox : RoomBox;
        _mat.SetShaderParameter(POpen, _open ? 1f : 0f);
        _count = 0;
        _acc = 0f; _nextUnit = Unit; _sinceEmit = 0f;
        _time = _fan = _haze = 0f;
        _gust = _gustT = _dark = 0f;
        _decoLeft = 0; _decoGap = 0f; _decoTimer = 0.6f;
        _phase = G.S.Phase;
        G.S.Smoke = 0f;
        G.S.Smell = 0f;
        _needSun = true;
        QueueRender();
    }

    public void Tick(float dt)
    {
        var s = G.S;
        if (s.Phase != _phase) EnterPhase(s.Phase);
        _time += dt;
        _fan = MeshKit.Damp(_fan, s.Fanning ? 1f : 0f, 14f, dt);
        _haze = MeshKit.Damp(_haze, s.Inhaling ? 1f : 0f, 9f, dt);
        _dark = MeshKit.Damp(_dark, s.Mod.Dark, 3.2f, dt);
        if (_gust > 0f && (_gustT += dt) > 5f) _gust = 0f;

        FlushLeftover(dt);
        Decorate(dt);
        Simulate(dt);
        UpdateMeters(dt);
        QueueRender();
    }

    void EnterPhase(GamePhase p)
    {
        _phase = p;
        _decoLeft = 0; _decoGap = 0f; _decoTimer = 0.6f;
        if (p == GamePhase.Shop) { _count = 0; _acc = _gust = _haze = 0f; }
        if (p != GamePhase.Won) return;
        if (_open)
        {
            _swirl = new Vector3(G.S.KeeperX - 0.5f, PitchState.Eye + 0.1f, PitchState.KeeperZ - 1.6f); // przed bramkarzem
            _decoLeft = 26;
            return;
        }
        // Środek wiru leży w smudze słońca z trzeciego okna, przed graczem.
        const float x = -2.4f;
        float k = (-Layout.HalfW - x) / MathF.Min(_sun.X, -0.2f);
        _swirl = new Vector3(x, Mathf.Clamp(2.1f - _sun.Y * k, 1.25f, 1.9f), Mathf.Clamp(Layout.WindowZ[2] - _sun.Z * k, 1.8f, 2.7f));
        _decoLeft = 26;
    }

    /// Podmuch od drzwi do okien: kłęby odlatują w stronę x = -4 i szybko gasną.
    public void Gust(float strength)
    {
        _gust = Mathf.Clamp(strength, 0f, 2f);
        _gustT = 0f;
    }

    // ================= emisja =================

    void OnSmoke(float mass, Vector3 pos, Vector3 dir, bool low)
    {
        if (mass <= 0f || G.S.Phase == GamePhase.Shop) return;
        if (G.S.Phase == GamePhase.Playing) G.S.Smell = MathF.Min(1f, G.S.Smell + mass * SmellPerMass);
        _emitPos = pos;
        _emitDir = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        _emitLow = low;
        _sinceEmit = 0f;
        _acc += mass;
        while (_acc >= _nextUnit)
        {
            _acc -= _nextUnit;
            Spawn(_nextUnit, pos, _emitDir, low, false, low ? 0.7f : 1.7f);
            _nextUnit = Unit * G.Rand(0.8f, 1.2f);
        }
    }

    /// Resztka mniejsza niż kłąb wychodzi, gdy emisja ucichnie, żeby masa się zgadzała.
    void FlushLeftover(float dt)
    {
        _sinceEmit += dt;
        if (_acc <= 0f || _sinceEmit < 0.08f) return;
        if (_acc > MinMass) Spawn(_acc, _emitPos, _emitDir, _emitLow, false, _emitLow ? 0.5f : 1.1f);
        _acc = 0f;
    }

    float Rnd(bool deco, float a, float b) => deco ? a + (float)_vis.NextDouble() * (b - a) : G.Rand(a, b);

    void Spawn(float mass, Vector3 pos, Vector3 dir, bool low, bool deco, float speed)
    {
        var j = new Vector3(Rnd(deco, -1f, 1f), Rnd(deco, -1f, 1f), Rnd(deco, -1f, 1f));
        var vel = (dir + j * 0.24f) * (speed * Rnd(deco, 0.55f, 1.2f));
        int i = _count < MaxPuffs ? _count++ : Evict(deco, ref mass);
        _puffs[i] = new Puff
        {
            Pos = pos + j * 0.02f + vel * Rnd(deco, 0f, 0.016f), // rozrzut w obrębie klatki
            Vel = vel,
            Mass = mass,
            Radius = Rnd(deco, 0.05f, 0.08f),
            Hold = Rnd(deco, 2.2f, 3.6f),
            Phase = Rnd(deco, -0.5f, 0.5f),
            Rot = (float)_vis.NextDouble() * Mathf.Tau,
            Spin = ((float)_vis.NextDouble() - 0.5f) * 0.7f,
            Variant = _vis.Next(4),
            Low = low,
            Deco = deco,
        };
    }

    /// Pełna pula: najsłabszy kłąb oddaje miejsce i masę (najpierw ozdoby).
    int Evict(bool deco, ref float mass)
    {
        int best = 0;
        float min = float.MaxValue;
        for (int i = 0; i < _count; i++)
        {
            float w = _puffs[i].Mass * (_puffs[i].Deco && !deco ? 0.01f : 1f);
            if (w < min) { min = w; best = i; }
        }
        if (_puffs[best].Deco == deco) mass += _puffs[best].Mass;
        return best;
    }

    /// Ozdoby: leniwy kłąb w menu, wir w smudze słońca po wygranej.
    void Decorate(float dt)
    {
        if (_phase == GamePhase.Menu)
        {
            _decoTimer -= dt;
            if (_decoTimer <= 0f) { _decoTimer = Rnd(true, 11f, 17f); _decoLeft = 7; _decoGap = 0f; }
            if (_decoLeft <= 0) return;
            _decoGap -= dt;
            if (_decoGap > 0f) return;
            _decoGap = 0.09f; _decoLeft--;
            var dir = new Vector3(Rnd(true, -0.15f, 0.15f), 0.22f, -1f).Normalized();
            var eye = _open ? new Vector3(G.S.KeeperX, PitchState.Eye, PitchState.KeeperZ) : Layout.PlayerEye;
            Spawn(0.018f, eye + new Vector3(0f, -0.12f, -0.12f), dir, false, true, 1.1f);
        }
        else if (_phase == GamePhase.Won)
        {
            _decoGap -= dt;
            if (_decoGap > 0f) return;
            _decoGap = _decoLeft > 0 ? 0.05f : 0.45f; // najpierw obłok, potem dosypywanie
            _decoLeft = Math.Max(0, _decoLeft - 1);
            float a = Rnd(true, 0f, Mathf.Tau), r = Rnd(true, 0.25f, 0.7f);
            var pos = _swirl + new Vector3(MathF.Cos(a) * r, Rnd(true, -0.35f, 0.35f), MathF.Sin(a) * r);
            Spawn(0.022f, pos, new Vector3(-MathF.Sin(a), 0.1f, MathF.Cos(a)), false, true, 0.4f);
        }
    }

    // ================= ruch i zanik =================

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// Pole bezźródłowe: każda składowa zależy tylko od dwóch pozostałych osi.
    static Vector3 Turbulence(Vector3 p, float t, float ph) => new(
        MathF.Sin(1.9f * p.Y + 0.70f * t + ph) + 0.5f * MathF.Sin(4.3f * p.Z - 1.1f * t + 2.1f),
        0.6f * (MathF.Sin(2.1f * p.Z + 0.5f * t + 1.7f) + 0.5f * MathF.Sin(3.7f * p.X + 0.9f * t + ph)),
        MathF.Sin(1.7f * p.X - 0.6f * t + 4f + ph) + 0.5f * MathF.Sin(4.9f * p.Y + 1.3f * t));

    /// Multiplayer: usta graczy machających zeszytem i blaty ich ławek. W grze solo obie listy są puste.
    public readonly System.Collections.Generic.List<Vector3> Fans = new(), Desks = new();

    static bool Over(Vector3 p, Vector3 desk) =>
        MathF.Abs(p.X - desk.X) < Layout.DeskSize.X * 0.5f + 0.03f &&
        MathF.Abs(p.Z - desk.Z) < Layout.DeskSize.Z * 0.5f + 0.03f;

    bool OverDesk(Vector3 p, out Vector3 desk)
    {
        desk = Layout.PlayerDesk;
        if (Desks.Count == 0) return Over(p, desk);
        foreach (var d in Desks)
            if (Over(p, d)) { desk = d; return true; }
        return false;
    }

    void Simulate(float dt)
    {
        if (_count == 0) return;
        var s = G.S;
        bool caught = _phase == GamePhase.Caught, won = _phase == GamePhase.Won;
        float wo = Mathf.Clamp(s.WindowOpen, 0f, 1f);
        float roomDecay = G.Level.SmokeDecayMul * s.Mod.SmokeDecay * (1f + (WindowBoost - 1f) * wo);
        float ln2 = MathF.Log(2f);
        float drag = 1f - MathF.Exp(-2.3f * dt);
        var mouth = s.MouthPos;
        var right = s.CameraForward.Cross(Vector3.Up);
        right = right.LengthSquared() > 1e-4f ? right.Normalized() : Vector3.Right;
        var fanSwing = right * (0.45f * MathF.Sin(_time * 20f));
        var windowOut = new Vector3(-Layout.HalfW - 0.3f, Layout.PlayerWindow.Y, Layout.PlayerWindow.Z);
        float reach = _open ? OpenFan : 1f;
        // Wiatr na boisku oddycha: raz ledwo ciągnie, raz mocniej zawieje.
        var wind = _open ? Pitch.Wind * (1f + 0.35f * MathF.Sin(0.9f * _time) + 0.2f * MathF.Sin(2.3f * _time + 1f)) : Vector3.Zero;

        for (int i = _count - 1; i >= 0; i--)
        {
            ref var p = ref _puffs[i];
            p.Age += dt;
            p.Rot += p.Spin * dt;
            bool held = p.Low && p.Age < p.Hold && !caught && !won;
            Vector3 desk = Layout.PlayerDesk;
            bool under = !_open && OverDesk(p.Pos, out desk) && p.Pos.Y <= desk.Y;

            var fromMouth = p.Pos - mouth;
            float dist = fromMouth.Length();
            float inFan = _fan * (1f - Smooth(1.35f, 1.65f, dist / reach));
            float push = _fan * (1f - Smooth(0.7f, 1.4f, dist / reach)); // zanika przed 1.5 m, żeby nie wypchnąć dymu poza zasięg
            var others = Vector3.Zero;                           // zeszyty pozostałych graczy
            foreach (var f in Fans)
            {
                var away = p.Pos - f;
                float d = away.Length(), k = 1f - Smooth(0.7f, 1.4f, d);
                inFan = MathF.Max(inFan, 1f - Smooth(1.35f, 1.65f, d));
                if (k > 0.001f) others += away * (0.5f * k / MathF.Max(d, 0.05f)) + new Vector3(0.45f * MathF.Sin(_time * 20f), 0f, 0f) * k;
            }

            // Prędkość powietrza w miejscu kłębu.
            var flow = Turbulence(p.Pos, _time, p.Phase) * (0.035f + 0.075f * MathF.Min(1f, p.Age));
            if (_open && !won)
            {
                // Świeży kłąb leci jeszcze z rozpędu, dopiero potem porywa go wiatr. Wyżej wieje mocniej.
                flow = flow * OpenTurbulence + wind * (Smooth(0.1f, 1.1f, p.Age) * (0.75f + 0.2f * MathF.Min(p.Pos.Y, 4f)));
            }
            if (held) flow *= 0.35f;
            if (caught) flow.Y -= 1.05f;
            else if (won) flow += Swirl(p.Pos, p.Phase);
            else if (held) flow.Y -= (p.Pos.Y - 0.5f) * 0.9f;
            else if (p.Low && under)
            {
                // Wypływa spod blatu bliższym bokiem i w stronę gracza.
                flow += new Vector3(p.Pos.X >= desk.X ? 0.26f : -0.26f, 0.02f, 0.14f);
            }
            else flow.Y += p.Low ? 0.12f : 0.06f + 0.13f * MathF.Exp(-0.45f * p.Age);

            if (wo > 0f && !held && !under)
            {
                var to = windowOut - p.Pos;
                float d = MathF.Max(to.Length(), 0.01f);
                flow += to * (wo * (0.22f + 0.5f * MathF.Exp(-0.9f * d)) / d);
            }
            float blow = 0f;
            if (_gust > 0f)
            {
                // Czoło podmuchu idzie od drzwi, pod ławką wieje słabiej.
                float t = _gustT - (p.Pos - Layout.DoorPos).Length() / 18f;
                if (t > 0f) blow = _gust * Smooth(0f, 0.12f, t) * MathF.Exp(-0.8f * t) * (held || under ? 0.35f : 1f);
                flow += new Vector3(-4.4f, 0.25f, 0.7f) * blow;
            }
            if (push > 0.001f) flow += fromMouth * (0.5f * reach * push / MathF.Max(dist, 0.05f)) + fanSwing * push;
            flow += others;

            p.Vel += (flow - p.Vel) * (blow > 0.01f ? 1f - MathF.Exp(-(2.3f + 5f * blow) * dt) : drag);
            var pos = p.Pos + p.Vel * dt;

            // Blat gracza: kto był pod spodem, zostaje pod spodem.
            if (!_open && OverDesk(pos, out desk))
                pos.Y = held || p.Pos.Y <= desk.Y ? MathF.Min(pos.Y, desk.Y - 0.06f) : MathF.Max(pos.Y, desk.Y + 0.04f);

            // Ściany, sufit, podłoga. Przez uchylone okno dym może wylecieć.
            float m = MathF.Min(0.3f * p.Radius, 0.15f);
            bool outside = !_open && pos.X < -Layout.HalfW - 0.02f;
            if (_open) pos.Y = MathF.Max(pos.Y, 0.05f + m);       // na dworze jest tylko ziemia
            else
            {
                bool gap = wo > 0.15f && MathF.Abs(pos.Z - Layout.PlayerWindow.Z) < 0.6f
                           && pos.Y > Layout.WindowSillY + 0.05f && pos.Y < Layout.WindowTopY - 0.05f;
                if (!outside && !gap) pos.X = MathF.Max(pos.X, -Layout.HalfW + m);
                pos.X = MathF.Min(pos.X, Layout.HalfW - m);
                pos.Y = Mathf.Clamp(pos.Y, 0.05f + m, Layout.Height - m);
                pos.Z = Mathf.Clamp(pos.Z, -Layout.HalfL + m, Layout.HalfL - m);
            }
            p.Pos = pos;

            float grow = 0.072f / MathF.Sqrt(p.Age + 0.05f) * (1f + 0.8f * inFan) * (held ? 0.7f : 1f);
            if (_open && !won) grow *= 1f + (OpenGrow - 1f) * Smooth(0.2f, 1.2f, p.Age) + 0.25f * p.Radius;
            float cap = won ? 0.38f : _open ? OpenCap : 0.6f; // w wirze mniejsze, wyraźniejsze kłęby
            if (p.Radius < cap) p.Radius = MathF.Min(cap, p.Radius + grow * dt);

            float rate;
            if (p.Deco) rate = ln2 / (won ? 6f : 4f);
            else
            {
                rate = ln2 / (p.Low && (held || under) ? HalfLifeLow : HalfLife) * roomDecay * (1f + ((_open ? OpenFanBoost : FanBoost) - 1f) * inFan);
                if (caught) rate += ln2 / 1.1f;
            }
            if (outside) rate += 2.5f;
            rate += 1.4f * blow;
            p.Mass *= MathF.Exp(-rate * dt);
            if (p.Mass < MinMass) _puffs[i] = _puffs[--_count];
        }
    }

    Vector3 Swirl(Vector3 pos, float phase)
    {
        float dx = pos.X - _swirl.X, dz = pos.Z - _swirl.Z;
        float r = MathF.Max(MathF.Sqrt(dx * dx + dz * dz), 0.05f);
        float spin = 0.6f * MathF.Min(1f, r / 0.35f) / (0.6f + r);
        float pull = -0.6f * (r - 0.45f);
        float y = _swirl.Y + 0.45f * MathF.Sin(phase * 7f + _time * 0.5f);
        return new Vector3((-dz * spin + dx * pull) / r, (y - pos.Y) * 0.45f, (dx * spin + dz * pull) / r);
    }

    void UpdateMeters(float dt)
    {
        var s = G.S;
        float sum = 0f;
        for (int i = 0; i < _count; i++)
            if (!_puffs[i].Deco) sum += _puffs[i].Low ? _puffs[i].Mass * LowVisibility : _puffs[i].Mass;

        float target = MathF.Tanh(Gain * sum);
        s.Smoke = MeshKit.Damp(s.Smoke, target, target > s.Smoke ? 18f : 30f, dt); // narastanie: 93% po 0.15 s
        if (s.Smoke < 0.0005f) s.Smoke = 0f;
        if (_phase == GamePhase.Playing)
            s.Smell = MathF.Max(0f, s.Smell - Mathf.Lerp(SmellFade, SmellFadeWindow, Mathf.Clamp(s.WindowOpen, 0f, 1f)) * dt);
    }

    // ================= obraz =================

    /// Najwyżej raz na klatkę, po wszystkich krokach gry (bot testowy robi ich tysiące na klatkę).
    void QueueRender()
    {
        if (_renderQueued) return;
        _renderQueued = true;
        _render.CallDeferred();
    }

    void Render()
    {
        _renderQueued = false;
        if (!IsInsideTree()) return;
        if (_needSun) SyncSun();
        SyncRoom();
        var cam = G.S.CameraPos;
        int n = _count;

        for (int i = 0; i < n; i++)
        {
            ref var p = ref _puffs[i];
            float dist = (p.Pos - cam).Length();
            float a = MathF.Min(0.5f, 1f - MathF.Exp(-Opacity * p.Mass / (p.Radius * p.Radius + 0.004f)));
            // Świeży kłąb pojawia się płynnie, a tuż przed okiem gaśnie.
            a *= MathF.Min(1f, p.Age / 0.08f) * Smooth(0.22f, 0.95f, dist - 0.35f * p.Radius);
            _raw[i] = a;
            _key[i] = -dist;
            _order[i] = i;
        }
        LimitOverBoard(cam, n);

        Array.Sort(_key, _order, 0, n); // najdalsze pierwsze
        for (int k = 0; k < n; k++)
        {
            int i = _order[k];
            ref var p = ref _puffs[i];
            Put(k, p.Pos, p.Radius * QuadScale, new Color(p.Rot, p.Variant, _alpha[i], SunThrough(i, n)));
        }

        int total = n;
        if (_haze > 0.02f)
        {
            var at = G.S.MouthPos + G.S.CameraForward * 0.17f;
            for (int h = 0; h < HazeCount; h++)
            {
                float t = _time * (2.1f + 0.6f * h) + 2.1f * h;
                var off = new Vector3(MathF.Sin(t), 0.7f * MathF.Sin(1.3f * t + 1f) + 0.5f, MathF.Cos(0.9f * t)) * 0.014f;
                float pulse = 0.8f + 0.2f * MathF.Sin(9f * _time + h);
                Put(total++, at + off, 0.035f + 0.012f * h, new Color(0.8f * t % Mathf.Tau, h, 0.30f * _haze * pulse, 2f + 0.7f * _haze * pulse));
            }
        }
        _mm.VisibleInstanceCount = total;
    }

    void Put(int slot, Vector3 pos, float half, Color data)
    {
        _mm.SetInstanceTransform(slot, new Transform3D(new Basis(new Vector3(half, 0f, 0f), new Vector3(0f, half, 0f), new Vector3(0f, 0f, half)), pos));
        _mm.SetInstanceCustomData(slot, data);
    }

    /// Tablica i głowa prowadzącego muszą być czytelne: jeśli na którejś linii wzroku jest za gęsto,
    /// przygasają kłęby leżące na tych liniach. Reszta chmury zostaje.
    void LimitOverBoard(Vector3 cam, int n)
    {
        // Na boisku zamiast tablicy czytelna ma być gra: pas murawy, po którym biegają zawodnicy.
        var c = _open ? new Vector3(0f, 1f, -13f) : Layout.BoardCenter;
        float w = _open ? 6f : Layout.BoardSize.X * 0.5f, h = _open ? 1f : Layout.BoardSize.Y * 0.5f;
        for (int k = 0; k < 9; k++) _rays[k] = c + new Vector3((k % 3 - 1) * w, (k / 3 - 1) * h, 0f);
        _rays[9] = G.S.TeacherHead;

        Array.Clear(_over, 0, n);
        float worst = 0f;
        foreach (var target in _rays)
        {
            var dir = (target - cam).Normalized();
            float tau = 0f;
            for (int i = 0; i < n; i++)
            {
                var q = _puffs[i].Pos - cam;
                float along = q.Dot(dir);
                if (along < 0.05f) continue;
                float sigma = 0.36f * QuadScale * _puffs[i].Radius;
                float cover = MathF.Exp(-MathF.Max(0f, q.LengthSquared() - along * along) / (2f * sigma * sigma));
                tau += 0.75f * cover * _raw[i] * (1f + 0.5f * _raw[i]);
                if (cover > _over[i]) _over[i] = cover;
            }
            worst = MathF.Max(worst, tau);
        }
        float scale = worst > _tau ? _tau / worst : 1f;
        for (int i = 0; i < n; i++) _alpha[i] = _raw[i] * (1f + (scale - 1f) * MathF.Sqrt(_over[i]));
    }

    /// Ile słońca dociera do kłębu przez resztę chmury (n <= 90, więc prosta podwójna pętla wystarcza).
    float SunThrough(int i, int n)
    {
        var at = _puffs[i].Pos;
        float occ = 0f;
        for (int j = 0; j < n; j++)
        {
            var e = _puffs[j].Pos - at;
            float along = e.Dot(_sun);
            if (along <= 0f) continue;
            float r = _puffs[j].Radius * QuadScale, r2 = r * r;
            float side = e.LengthSquared() - along * along;
            if (side < r2) occ += _raw[j] * (1f - side / r2) * MathF.Min(1f, along / (0.5f * r));
        }
        return MathF.Exp(-0.9f * occ);
    }

    /// Dym nie korzysta ze świateł silnika, więc sam musi zgasnąć, zaświecić w snopie i zbieleć w parze.
    void SyncRoom()
    {
        float beam = RoomFx.Beam;
        var tint = new Vector3(1f, 1f, 1f).Lerp(new Vector3(0.10f, 0.125f, 0.185f), _dark);
        tint = tint.Lerp(new Vector3(1.05f, 0.16f, 0.10f), 0.8f * RoomFx.Alarm);
        _mat.SetShaderParameter(PTint, _open ? OpenTint : tint);
        _mat.SetShaderParameter(PSun, _open ? OpenSun : RoomFx.Sun);
        _mat.SetShaderParameter(PDark, _dark);
        _mat.SetShaderParameter(PBeam, beam);
        _mat.SetShaderParameter(PSteam, RoomFx.Steam);
        _tau = BoardTau * (1f - 0.35f * beam); // świecący dym mocniej zasłania ekran, więc wolno mu mniej
    }

    /// Kierunek słońca bierzemy z najjaśniejszego światła kierunkowego wpadającego od strony okien.
    void SyncSun()
    {
        _needSun = false;
        if (_open)
        {
            _sun = Pitch.ToSun;
            _mat.SetShaderParameter("sun_dir", _sun);
            return;
        }
        float best = 0f;
        foreach (var node in GetTree().Root.FindChildren("*", "DirectionalLight3D", true, false))
        {
            if (node is not DirectionalLight3D light || light.LightEnergy <= best || !light.IsVisibleInTree()) continue; // ukryte jest słońce boiska
            var to = light.GlobalTransform.Basis.Z.Normalized(); // światło świeci w -Z
            if (to.X > -0.1f) continue;
            best = light.LightEnergy;
            _sun = to;
        }
        _mat.SetShaderParameter("sun_dir", _sun);
    }

    // ================= tekstura =================

    static float Hash(int x, int y, int seed)
    {
        uint h = unchecked((uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 1274126177u);
        h = unchecked((h ^ (h >> 13)) * 1274126177u);
        return ((h ^ (h >> 16)) & 0xffffu) / 65535f;
    }

    static float Noise(float x, float y, int seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float top = Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx);
        float bottom = Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx);
        return Mathf.Lerp(top, bottom, fy);
    }

    static float Fbm(float x, float y, int seed) =>
        0.50f * Noise(x, y, seed) + 0.27f * Noise(2.03f * x, 2.03f * y, seed + 1) +
        0.15f * Noise(4.1f * x, 4.1f * y, seed + 2) + 0.08f * Noise(8.3f * x, 8.3f * y, seed + 3);

    /// Atlas 2x2: suma gaussów z zaburzoną dziedziną razy szum. RG = normalna, A = gęstość.
    static ImageTexture BakeAtlas()
    {
        const int n = Cell, side = 2 * n, blobs = 9;
        var data = new byte[side * side * 4];
        var dens = new float[n * n];
        var bx = new float[blobs]; var by = new float[blobs]; var bs = new float[blobs]; var bw = new float[blobs];

        for (int v = 0; v < 4; v++)
        {
            var rng = new Random(100 + v);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int b = 0; b < blobs; b++)
            {
                float ang = (b + R(-0.35f, 0.35f)) * Mathf.Tau / blobs, rad = R(0.30f, 0.62f);
                bx[b] = rad * MathF.Cos(ang); by[b] = rad * MathF.Sin(ang);
                bs[b] = R(0.10f, 0.19f); bw[b] = R(0.45f, 1.0f);
            }

            int seed = v * 17;
            for (int py = 0; py < n; py++)
            for (int px = 0; px < n; px++)
            {
                float x = (px + 0.5f) / n * 2f - 1f, y = 1f - (py + 0.5f) / n * 2f;
                float wx = x + 0.42f * (Fbm(2.2f * x + 9f, 2.2f * y + 9f, seed + 3) - 0.5f);
                float wy = y + 0.42f * (Fbm(2.2f * x + 9f, 2.2f * y + 9f, seed + 8) - 0.5f);
                float d = 0.55f * MathF.Exp(-(wx * wx + wy * wy) / (2f * 0.32f * 0.32f));
                for (int b = 0; b < blobs; b++)
                {
                    float ex = wx - bx[b], ey = wy - by[b];
                    d += bw[b] * MathF.Exp(-(ex * ex + ey * ey) / (2f * bs[b] * bs[b]));
                }
                float grain = Mathf.Clamp((Fbm(3f * x + 20f, 3f * y + 20f, seed + 12) - 0.27f) * 2.6f, 0.06f, 1.1f);
                float edge = 1f - Smooth(0.70f, 0.99f, MathF.Sqrt(x * x + y * y));
                dens[py * n + px] = Mathf.Clamp((1f - MathF.Exp(-1.5f * d)) * grain * edge, 0f, 1f);
            }

            int ox = v % 2 * n, oy = v / 2 * n;
            for (int py = 0; py < n; py++)
            for (int px = 0; px < n; px++)
            {
                float x = (px + 0.5f) / n * 2f - 1f, y = 1f - (py + 0.5f) / n * 2f;
                float gx = dens[py * n + Math.Min(px + 2, n - 1)] - dens[py * n + Math.Max(px - 2, 0)];
                float gy = dens[Math.Max(py - 2, 0) * n + px] - dens[Math.Min(py + 2, n - 1) * n + px];
                int o = ((oy + py) * side + ox + px) * 4;
                data[o] = ToByte(Mathf.Clamp(0.7f * x - 2.2f * gx, -0.95f, 0.95f) * 0.5f + 0.5f);
                data[o + 1] = ToByte(Mathf.Clamp(0.7f * y - 2.2f * gy, -0.95f, 0.95f) * 0.5f + 0.5f);
                data[o + 2] = 255;
                data[o + 3] = ToByte(dens[py * n + px]);
            }
        }

        var img = Image.CreateFromData(side, side, false, Image.Format.Rgba8, data);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    static byte ToByte(float v) => (byte)Mathf.Clamp((int)(v * 255f + 0.5f), 0, 255);
}
