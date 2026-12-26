using System;
using Godot;
using Ch = OstatniaLawka.TeacherModel.Ch;
using Lip = OstatniaLawka.TeacherModel.Lip;
using Hold = OstatniaLawka.TeacherModel.Hold;

namespace OstatniaLawka;

/// mgr Gwizdek, trener na WF. Sam obraz: pozycję, stan i siłę spojrzenia liczy Football (G.S.TeacherPos, Teacher, Gaze), piłka jest w G.B.
/// Obrót jak u prowadzącego: 0 = w głąb boiska (-Z), Pi = przodem do naszej bramki, Pi/2 = do środka boiska.
public partial class Coach : Node3D, IModule
{
    /// Czym się zajmuje, gdy ogląda grę i nikt nie musi się go bać.
    enum Act { Note, Watch, Urge, Shout }

    const float Pi = Mathf.Pi, Tau = Mathf.Tau;
    const float SideOn = 1.15f;                              // bokiem do gracza, przodem do boiska
    const float Jolt = 0.09f, RunEnd = 0.62f, Spit = 0.95f;  // złapany: podskok, dobieg, wypluwa gwizdek i krzyczy

    readonly Random _own = new(29);                          // obraz nie rusza G.Rng, od którego zależy przebieg lekcji
    TeacherModel _m = null!;
    bool _built;                                             // w --headless modelu nie ma wcale

    GamePhase _phase = GamePhase.Menu;
    TeacherState _st = TeacherState.Writing;
    float _clock, _t, _phaseT;

    Vector3 _pos, _from, _look;
    float _yaw, _headYaw, _headAim, _headPitch, _twist, _gait, _walk;

    Act _act;
    float _actT, _actDur;
    bool _shade;                                             // tym razem patrzy spod ręki, a nie z ręką na biodrze

    float _whistle, _whistleTo, _puff, _puffTo, _clip, _clipTo, _talk;
    float _dangle;                                           // o ile gwizdek podskoczył na sznurku, 0..1 drogi do ust
    Quaternion _clipTurn = Reading;

    static readonly Quaternion Reading = Quaternion.FromEuler(new Vector3(-0.85f, 0f, 0f));      // kartka do twarzy
    static readonly Quaternion Roof = Quaternion.FromEuler(new Vector3(-1.45f, 0f, 0.12f));      // płasko nad głową

    public void Build()
    {
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;
        foreach (var l in Levels.All)
        {
            if (l.Where != Place.Pitch) continue;
            _m = new TeacherModel { Name = "Model", Tracksuit = true };
            AddChild(_m);
            _m.Construct(l.Look);
            _built = true;
            break;
        }
        Bus.TeacherSaid += OnSaid;
    }

    public override void _ExitTree() => Bus.TeacherSaid -= OnSaid;

    public void ResetForLevel(LevelConfig cfg)
    {
        Visible = cfg.Where == Place.Pitch;
        if (!_built || !Visible) return;
        _phase = G.S.Phase;
        _st = TeacherState.Writing;
        _clock = _t = _phaseT = _talk = 0f;
        _pos = _from = G.S.TeacherPos;
        _yaw = _headYaw = _headAim = SideOn;
        _headPitch = _twist = _gait = _walk = 0f;
        _look = G.B.Ball;
        _whistle = _whistleTo = _puff = _puffTo = _clip = _clipTo = _dangle = 0f;
        _clipTurn = Reading;
        _shade = true;
        Begin(Act.Watch);
        Stand();
        _m.Settle();
    }

    // ------------------------------------------------------------------ pętla

    public void Tick(float dt)
    {
        if (!_built || !Visible || dt <= 0f || Phases.Away(G.S.Phase)) return;
        var s = G.S;
        var b = G.B;
        if (s.Phase != _phase)
        {
            _phase = s.Phase;
            _phaseT = 0f;
            _from = _pos;
        }
        if (s.Teacher != _st)
        {
            if (s.Teacher == TeacherState.Scanning) _shade = _own.NextDouble() < 0.6f;
            if (_st == TeacherState.Scanning) Begin(Act.Note);   // co zobaczył, to zapisze
            _st = s.Teacher;
            _t = 0f;
        }
        _clock += dt;
        _t += dt;
        _phaseT += dt;

        _m.Neutral();
        _m.ChalkInHand = false;
        _m.TwistR = _m.TwistL = Vector3.Zero;
        _whistleTo = _puffTo = _clipTo = _dangle = 0f;
        Vector3 before = _pos;
        float yaw = _yaw;
        _pos = s.TeacherPos;

        bool playing = _phase == GamePhase.Playing, sees = _st == TeacherState.Scanning;
        if (_phase == GamePhase.Caught) Catch(dt);
        else if (_phase is GamePhase.Won or GamePhase.TimeUp && _phaseT < 2.4f) LastWhistle(dt);
        else if (playing && b.Phase is PitchPhase.Attack or PitchPhase.Shot) Action(dt);
        else if (playing && b.Phase is PitchPhase.OurRun or PitchPhase.OurShot) Rally(dt);
        else if (playing && b.Phase == PitchPhase.OurGoal && b.Time < 2.5f) Party(dt);
        else if (playing && b.Phase == PitchPhase.OurMiss && b.Time < 1.35f) WaveOff(dt);
        else if (playing && b.Phase == PitchPhase.Goal && (sees || b.Time < 1.5f)) Despair(dt);
        else if (playing && b.Phase == PitchPhase.Saved && (sees || b.Time < 1.5f)) Applaud(dt);
        else if (playing && b.Phase == PitchPhase.Miss && (sees || b.Time < 1f)) Phew(dt);
        else if (sees) Stare(dt);
        else if (_st == TeacherState.Pausing && b.Phase == PitchPhase.Far) Tell(dt);
        else WatchGame(dt);

        Gait(before, Mathf.Abs(Mathf.Wrap(_yaw - yaw, -Pi, Pi)) / dt, dt);
        Talk(dt);
        _m.Layer(Ch.Lean, Mathf.Sin(_clock * 1.7f) * 0.6f); // oddech
        _m.Layer(Ch.Shrug, Mathf.Sin(_clock * 1.7f + 0.6f) * 0.003f);
        _m.Layer(Ch.HeadYaw, Mathf.RadToDeg(_headYaw - _yaw));
        _m.Layer(Ch.HeadPitch, Mathf.RadToDeg(_headPitch));

        _whistle = Mathf.MoveToward(_whistle, _whistleTo, dt / (_phase == GamePhase.Caught ? 0.12f : 0.26f));
        _puff = MeshKit.Damp(_puff, _puffTo, 16f, dt);
        _clip = MeshKit.Damp(_clip, _clipTo, 10f, dt);
        _m.WhistleUp = Mathf.Max(Smooth(0f, 1f, _whistle), _dangle);
        _m.Puff = _puff > 0.3f ? _puff + 0.12f * Mathf.Sin(_clock * 47f) : _puff;
        _m.ClipFree = _clip;
        _m.ClipTurn = _clipTurn;
        _m.LookAtPoint = _look;
        Stand();
        _m.Apply(dt);
    }

    void Stand()
    {
        _m.Position = _pos;
        _m.Rotation = new Vector3(0f, Mathf.Wrap(_yaw, -Pi, Pi), 0f);
    }

    // ------------------------------------------------------------------ nie patrzy

    void Begin(Act a)
    {
        _act = a;
        _actT = 0f;
        _actDur = a switch { Act.Note => Rand(2.2f, 3.4f), Act.Watch => Rand(1.8f, 3f), Act.Urge => 2.2f, _ => 1.7f };
    }

    float Rand(float a, float b) => a + (float)_own.NextDouble() * (b - a);

    /// Bokiem albo tyłem do bramki, głowa chodzi za piłką. Notuje, stoi, macha na zawodników, krzyczy w stronę pola.
    void WatchGame(float dt)
    {
        Vector3 ball = G.B.Ball;
        ball.Z = Mathf.Min(ball.Z, _pos.Z - 2f);             // wzrok zostaje na boisku, nigdy przy naszej bramce
        _look = ball;
        Body(Mathf.Lerp(SideOn, YawTo(_pos, ball), 0.35f), 3.2f, dt);
        _actT += dt;
        if (_actT >= _actDur) Begin((Act)(((int)_act + 1 + _own.Next(3)) % 4)); // każde inne niż poprzednie
        float left = _actDur - _actT, c = _clock;
        Face(Lip.Flat, 0f, 0f, 0f);
        switch (_act)
        {
            case Act.Note:
                HoldClip();
                _m.ChalkInHand = true;
                _m.HandR = _m.ClipPos + Right * (0.035f * Mathf.Sin(c * 5f)) + new Vector3(0f, 0.012f * Mathf.Sin(c * 17f) + (left < 0.4f ? 0.05f : 0f), 0f);
                _m.PoleR = new Vector3(0.9f, -0.7f, 0.2f);
                _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.6f); _m.Goal(Ch.ElbowR, 80f); _m.Goal(Ch.ArmRX, 30f);
                _m.Goal(Ch.Lean, 4f); _m.Goal(Ch.NeckOut, 8f);
                if (_actT % 1.5f < 1.05f) _look = _m.ClipPos;  // to na kartkę, to na piłkę
                break;
            case Act.Watch:
                Hip();
                _m.Goal(Ch.HipRoll, -3f); _m.Goal(Ch.TorsoRoll, 4f);
                _m.Goal(Ch.Tip, 0.35f * Mathf.Max(0f, Mathf.Sin(c * 2.6f)));
                break;
            case Act.Urge:
                Spur(_actT < 1.2f, ball);
                break;
            default:
                Shout(Mathf.Max(0f, Mathf.Sin((_actT - 0.25f) * 4.6f)) * (left > 0.2f ? 1f : 0f));
                break;
        }
        Head(YawTo(_pos, _look), 8f, dt);
    }

    /// Zagrzewa: młynek nad głową („szybciej, szybciej”) albo palec w stronę at.
    void Spur(bool mill, Vector3 at)
    {
        float c = _clock;
        if (mill)
        {
            _m.HandR = At(0.3f + 0.17f * Mathf.Cos(c * 9f), _m.ShoulderY + 0.56f + 0.1f * Mathf.Sin(c * 9f), 0.12f + 0.12f * Mathf.Sin(c * 9f));
            _m.PoleR = new Vector3(1f, -0.2f, 0.2f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.15f);
            _m.Goal(Ch.Lean, -4f);
        }
        else { PointAt(at); _m.Goal(Ch.Lean, 10f); }
        _m.Goal(Ch.ArmRX, 130f); _m.Goal(Ch.ElbowR, 40f);
        Face(Mathf.Sin(c * 15f) > -0.2f ? Lip.Open : Lip.Small, 0.004f, -4f, 0f);
    }

    /// Krzyczy przez zwiniętą dłoń i macha podkładką.
    void Shout(float yell)
    {
        _m.HandR = _m.AtEyes(0.085f, -0.125f, -0.075f);
        _m.PoleR = new Vector3(1f, -0.35f, -0.1f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.3f); _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ElbowR, 100f);
        _m.HandL = At(-0.42f + 0.1f * Mathf.Sin(_clock * 11f), _m.ShoulderY + 0.38f, 0.14f);
        _m.PoleL = new Vector3(-1f, -0.3f, 0.1f);
        _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.ArmLX, 110f);
        _m.Goal(Ch.Lean, -5f + 15f * yell); _m.Goal(Ch.NeckOut, 12f * yell); _m.Goal(Ch.Tip, 0.5f * yell);
        Face(yell > 0.15f ? Lip.Open : Lip.Small, 0.004f, 8f, 0f);
    }

    // ------------------------------------------------------------------ nasi pod bramką rywali

    /// Akcja naszych: przodem do bramki rywali, plecami do gracza. Młynek ręką, krzyk przez dłoń, palec na bramkę. Przy strzale zastyga na palcach.
    void Rally(float dt)
    {
        var b = G.B;
        float t = b.Time;
        Vector3 goal = new(0f, 1f, PitchState.FarZ);
        _look = Ahead(b.Ball);
        Body(YawTo(_pos, goal), 5f, dt);
        Head(YawTo(_pos, _look), 10f, dt);
        Resume(Act.Watch, 2.4f);
        if (b.Phase == PitchPhase.OurShot) { Gasp(); return; }
        if (t < 1.1f) Spur(true, goal);
        else if (t < 2f) Shout(Mathf.Max(0f, Mathf.Sin((t - 1.15f) * 7.2f)));
        else Spur(false, goal + new Vector3(0f, 9f, 0f));    // palec wysoko, żeby zza pleców było go widać
        _m.Layer(Ch.HipY, 0.05f * Mathf.Abs(Mathf.Sin(_clock * 8f)));   // nie ustoi w miejscu
    }

    /// Gol naszych: podskakuje z rękami i podkładką w górze, gwizdek lata na sznurku. Cały czas przodem w głąb boiska.
    void Party(float dt)
    {
        var b = G.B;
        float t = b.Time, on = Smooth(0.05f, 0.25f, t) * (1f - Smooth(2.05f, 2.4f, t));
        float u = t * 2.2f % 1f, up = 0.24f * 4f * u * (1f - u) * on, land = on * (1f - Smooth(0f, 0.22f, Mathf.Min(u, 1f - u)));
        _look = Ahead(b.Shooter >= 0 ? b.Men[b.Shooter].Pos + new Vector3(0f, 1.6f, 0f) : b.Ball);
        Body(0.3f, 5f, dt);
        Head(YawTo(_pos, _look), 9f, dt);
        Resume(Act.Note, 2.8f);                              // a potem ten gol trafia do notatek
        _dangle = 0.26f * on * Mathf.Max(0f, Mathf.Sin(Tau * (u - 0.35f)));   // spóźniony za skokiem: wzlatuje, gdy trener już spada
        _m.Layer(Ch.HipY, up);
        _m.Layer(Ch.Crouch, 0.2f * land);
        _m.Layer(Ch.FootR, -110f * up); _m.Layer(Ch.FootL, -110f * up);       // w powietrzu palce w dół
        _m.HandR = At(0.36f, _m.ShoulderY + 0.50f + up + 0.05f * Mathf.Sin(_clock * 14f), 0.06f);
        _m.HandL = At(-0.36f, _m.ShoulderY + 0.52f + up + 0.05f * Mathf.Cos(_clock * 14f), 0.06f);
        _m.PoleR = new Vector3(1f, 0f, 0.2f); _m.PoleL = new Vector3(-1f, 0f, 0.2f);
        _m.TwistL = new Vector3(0f, 0f, 18f * Mathf.Sin(_clock * 13f) * on);
        _m.Goal(Ch.IkR, on); _m.Goal(Ch.IkL, on); _m.Goal(Ch.CurlR, 1f); _m.Goal(Ch.CurlL, 0.6f);
        _m.Goal(Ch.ArmRX, 60f * on); _m.Goal(Ch.ArmLX, 60f * on);
        _m.Goal(Ch.Lean, -6f * on);
        Face(t < 1.7f ? Lip.Open : Lip.Smile, 0.012f, -9f, 0f);
    }

    /// Nasi nie trafili: „eee tam”, dwa razy macha ręką i kręci głową, patrząc w murawę przed sobą.
    void WaveOff(float dt)
    {
        float t = G.B.Time, sour = Smooth(0.15f, 0.45f, t);
        float wave = Smooth(0.22f, 0.46f, t) - 0.6f * Smooth(0.55f, 0.72f, t) + 0.6f * Smooth(0.78f, 0.96f, t);
        Body(Mathf.LerpAngle(YawTo(_pos, new Vector3(0f, 1f, PitchState.FarZ)), SideOn, 0.7f * sour), 5f, dt);
        _look = Ahead(G.B.Ball).Lerp(At(0f, 0.2f, 2.4f), sour);
        Head(YawTo(_pos, _look), 9f, dt);
        Resume(Act.Watch, 2.2f);
        _m.Layer(Ch.HeadYaw, 9f * Mathf.Sin(t * 10f) * sour * (1f - Smooth(1.1f, 1.35f, t)));
        _m.HandR = At(0.34f + 0.2f * wave, _m.ShoulderY + Mathf.Lerp(0.34f, -0.34f, wave), 0.36f - 0.1f * wave);
        _m.PoleR = new Vector3(1f, -0.5f, 0.2f);
        _m.Goal(Ch.IkR, 1f - Smooth(1.1f, 1.35f, t)); _m.Goal(Ch.CurlR, 0.1f); _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ElbowR, 60f);
        _m.Goal(Ch.Shrug, -0.015f); _m.Goal(Ch.Lean, 9f * sour); _m.Goal(Ch.Crouch, 0.08f * sour);
        Face(t < 0.25f ? Lip.Open : Lip.Frown, -0.004f, 9f, 0.15f);
    }

    /// Punkt przesunięty tak, żeby wzrok został na boisku przed trenerem, nigdy przy naszej bramce.
    Vector3 Ahead(Vector3 at) => at with { Z = Mathf.Min(at.Z, _pos.Z - 2f) };

    /// Tym zajmie się WatchGame, gdy gra wróci do normy.
    void Resume(Act a, float length)
    {
        _act = a;
        _actT = 0f;
        _actDur = length;
    }

    /// Ostrzeżenie (0,85 s): zamiera, wspina się na palce, gwizdek wędruje w usta, głowa zaczyna się obracać.
    void Tell(float dt)
    {
        float k = Smooth(0f, 0.16f, _t), turn = Smooth(0.28f, 0.85f, _t), me = YawTo(_pos, G.S.CameraPos), game = Mathf.Lerp(SideOn, YawTo(_pos, GameSpot()), 0.5f);
        Vector3 cam = G.S.CameraPos;
        _look = GameSpot().Lerp(cam, turn);
        Body(Mathf.LerpAngle(SideOn, me, 0.22f * turn), 7f, dt);
        Head(Mathf.LerpAngle(game, me, 0.62f * turn), 13f, dt);
        _whistleTo = 1f;
        WhistleHand();
        _m.Goal(Ch.Lean, -8f * k); _m.Goal(Ch.Tip, 0.75f * k); _m.Goal(Ch.Shrug, 0.045f * k);
        _m.Goal(Ch.ArmLZ, 34f); _m.Goal(Ch.ElbowL, 26f);
        Face(Lip.Small, 0.01f, -2f, 0.3f);
        _m.Goal(Ch.LidU, 62f);
    }

    // ------------------------------------------------------------------ patrzy

    /// Najpierw głowa, chwilę po niej tułów. Ręka nad oczami albo na biodrze, oczy zmrużone.
    void Stare(float dt)
    {
        var s = G.S;
        Vector3 cam = s.CameraPos;
        bool lured = s.Smoke > 0.25f || s.VapeRaise > 0.4f;
        float me = YawTo(_pos, cam);
        _look = cam;
        Head(me, 15f, dt);
        Body(me - 0.12f, _t < 0.1f ? 3f : 8f, dt);
        _whistleTo = _talk > 0f ? 0f : 1f;                   // z gwizdkiem w zębach nie pogada
        if (_shade || lured) ShadeEyes();
        else
        {
            Hip();
            _m.Goal(Ch.HeadRoll, 9f);
            _m.Layer(Ch.FootL, 11f * Mathf.Max(0f, Mathf.Sin(_clock * 12f))); // przytupuje
        }
        _m.Goal(Ch.ArmLZ, 30f); _m.Goal(Ch.ElbowL, 34f);
        _m.Goal(Ch.Lean, lured ? 15f : 9f); _m.Goal(Ch.NeckOut, lured ? 17f : 12f);
        _m.Goal(Ch.Tip, lured ? 0.6f : 0f);
        Squint(lured ? 20f : 14f);
    }

    /// Akcja pod naszą bramką: biegnie wzrokiem za piłką i kończy na bramkarzu. Przy strzale zastyga z rozłożonymi rękami.
    void Action(float dt)
    {
        var b = G.B;
        Vector3 cam = G.S.CameraPos;
        bool shot = b.Phase == PitchPhase.Shot;
        float c = _clock;
        _look = b.Ball.Lerp(cam, b.Eyes);                    // gol i obrona liczą się na bramkarzu, więc tam kończy wzrok
        float me = YawTo(_pos, _look);
        Head(me, 11f, dt);
        Body(me - 0.1f, 6f, dt);
        if (shot)
        {
            Gasp();
            return;
        }
        // „Wracać! Bronić!”: na ugiętych nogach zagarnia powietrze w stronę bramki.
        float w = Mathf.Sin(c * 10f);
        _m.HandR = At(0.4f + 0.05f * w, _m.ShoulderY + 0.24f + 0.2f * w, 0.42f - 0.12f * w);
        _m.PoleR = new Vector3(1f, -0.5f, 0.2f);
        _m.Goal(Ch.IkR, Smooth(0.1f, 0.4f, b.Time)); _m.Goal(Ch.CurlR, 0.1f); _m.Goal(Ch.ArmRX, 80f);
        _m.Goal(Ch.ArmLX, 34f); _m.Goal(Ch.ArmLZ, 48f + 6f * w); _m.Goal(Ch.ElbowL, 60f);
        _m.Goal(Ch.Crouch, 0.2f + 0.05f * w); _m.Goal(Ch.Lean, 15f); _m.Goal(Ch.NeckOut, 8f);
        Face(Mathf.Sin(c * 14f) > -0.1f ? Lip.Open : Lip.Grit, 0f, 13f, 0f);
        _m.Goal(Ch.LidU, 56f);
    }

    /// Piłka w locie: na palcach, z rozłożonymi rękami.
    void Gasp()
    {
        _m.Goal(Ch.ArmRX, 55f); _m.Goal(Ch.ArmLX, 55f); _m.Goal(Ch.ArmRZ, 62f); _m.Goal(Ch.ArmLZ, 62f);
        _m.Goal(Ch.ElbowR, 48f); _m.Goal(Ch.ElbowL, 48f); _m.Goal(Ch.CurlR, 0.05f);
        _m.Goal(Ch.Tip, 1f); _m.Goal(Ch.Lean, 12f); _m.Goal(Ch.Shrug, 0.05f);
        Face(Lip.Open, 0.012f, -8f, 0f);
        _m.Goal(Ch.LidU, 72f);
    }

    /// Gol: łapie się za głowę (podkładką też), potem rozkłada ręce w stronę bramkarza.
    void Despair(float dt)
    {
        float t = G.B.Time, down = Smooth(0.2f, 0.5f, t), over = Smooth(1.45f, 1.7f, t);
        Vector3 cam = G.S.CameraPos;
        float me = YawTo(_pos, cam);
        _look = cam;
        Head(me, 11f, dt);
        Body(me - 0.08f, 7f, dt);
        _m.Layer(Ch.HeadYaw, 9f * Mathf.Sin(t * 10f) * down * (1f - over)); // nie, nie, nie
        if (t < 1.5f)
        {
            _clipTo = 1f;
            _clipTurn = Roof;
            _m.HandR = _m.AtEyes(0.045f, 0.185f, 0.09f); _m.HandL = _m.AtEyes(-0.105f, 0.235f, 0.1f);
            _m.PoleR = new Vector3(1f, 0.1f, 0.15f); _m.PoleL = new Vector3(-1f, 0.1f, 0.15f);
            _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlR, 0.3f); _m.Goal(Ch.CurlL, 0.3f);
            _m.Goal(Ch.ArmRX, 120f); _m.Goal(Ch.ArmLX, 120f);
            _m.Goal(Ch.Crouch, 0.34f * down); _m.Goal(Ch.Lean, -9f + 20f * down);
            Face(t < 0.6f ? Lip.Open : Lip.Grit, 0.006f, -12f, 0f);
            _m.Goal(Ch.LidU, 70f);
            return;
        }
        _m.HandR = At(0.42f, _m.ShoulderY - 0.16f + 0.03f * Mathf.Sin(_clock * 8f), 0.4f);
        _m.PoleR = new Vector3(0.5f, -1f, 0.2f);
        _m.TwistR = new Vector3(0f, 85f, 0f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.05f); _m.Goal(Ch.PointR, 0f);
        _m.Goal(Ch.ArmLX, 24f); _m.Goal(Ch.ArmLZ, 40f); _m.Goal(Ch.ElbowL, 50f);
        _m.Goal(Ch.Shrug, 0.05f); _m.Goal(Ch.Lean, 8f); _m.Goal(Ch.HeadRoll, 10f);
        Face(Lip.Frown, 0f, 16f, 0f);
    }

    /// Obrona: bije brawo, podskakując na palcach.
    void Applaud(float dt)
    {
        Vector3 cam = G.S.CameraPos;
        float me = YawTo(_pos, cam), open = Mathf.Abs(Mathf.Sin(_clock * 10.5f));
        _look = cam;
        Head(me, 11f, dt);
        Body(me - 0.08f, 7f, dt);
        _m.HandR = At(0.02f + 0.24f * open, _m.ShoulderY - 0.13f + 0.05f * open, 0.42f);
        _m.HandL = At(-0.02f - 0.24f * open, _m.ShoulderY - 0.19f + 0.05f * open, 0.35f);
        _m.PoleR = new Vector3(1f, -0.8f, 0.1f); _m.PoleL = new Vector3(-1f, -0.8f, 0.1f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlR, 0.08f); _m.Goal(Ch.CurlL, 0.12f);
        _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ArmLX, 60f);
        _m.Goal(Ch.Tip, 0.5f + 0.5f * Mathf.Sin(_clock * 10.5f)); _m.Goal(Ch.Lean, -3f);
        Face(G.B.Time < 0.9f ? Lip.Open : Lip.Smile, 0.01f, -9f, 0f);
    }

    /// Obok: ociera czoło i wypuszcza powietrze.
    void Phew(float dt)
    {
        float t = G.B.Time;
        Vector3 cam = G.S.CameraPos;
        float me = YawTo(_pos, cam);
        _look = cam;
        Head(me, 9f, dt);
        Body(me - 0.1f, 5f, dt);
        _m.HandR = _m.AtEyes(0.03f + 0.09f * Mathf.Sin(t * 5f), 0.08f, -0.09f);
        _m.PoleR = new Vector3(1f, 0f, -0.1f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.15f); _m.Goal(Ch.ArmRX, 90f); _m.Goal(Ch.ElbowR, 90f);
        _m.Goal(Ch.Shrug, t < 0.5f ? 0.05f : -0.015f); _m.Goal(Ch.Lean, -6f);
        _puffTo = t > 0.4f ? 0.5f : 0f;
        Face(Lip.Small, 0.01f, -10f, 0f);
    }

    /// Koniec lekcji: długi gwizdek z podkładką w górze, dalej już tylko patrzy na boisko.
    void LastWhistle(float dt)
    {
        _look = GameSpot();
        Body(SideOn, 4f, dt);
        Head(YawTo(_pos, _look), 7f, dt);
        _whistleTo = _phaseT < 2f ? 1f : 0f;
        _puffTo = _phaseT is > 0.35f and < 1.8f ? 1f : 0f;
        if (_phaseT < 1.9f) WhistleHand();
        _m.HandL = At(-0.3f, _m.ShoulderY + 0.6f, 0.05f);
        _m.PoleL = new Vector3(-1f, 0f, 0.2f);
        _m.Goal(Ch.IkL, _phaseT < 2f ? 1f : 0f); _m.Goal(Ch.ArmLX, 60f);
        _m.Goal(Ch.Lean, -7f);
        Face(Lip.Small, 0f, 6f, 0f);
    }

    // ------------------------------------------------------------------ złapany

    /// Dobiega z gwizdkiem w zębach, gwiżdże w twarz, potem krzyczy: palec na gracza, palec w stronę boiska („karne kółka”).
    /// Dalej na zmianę: gwizdek i otwarta dłoń po urządzenie.
    void Catch(float dt)
    {
        float t = _phaseT, c = _clock;
        Vector3 cam = G.S.CameraPos;
        _pos = _from.Lerp(G.S.TeacherPos, Smooth(Jolt * 0.7f, RunEnd, t));
        _look = cam;
        float me = YawTo(_pos, cam);
        Head(me, 22f, dt);
        Body(me, 16f, dt);
        Face(Lip.Grit, 0f, 21f, 0f);
        _m.Goal(Ch.LidU, t < 0.5f ? 66f : 40f); _m.Goal(Ch.LidL, -28f);

        if (t < Jolt)
        {
            _m.Layer(Ch.HipY, 0.12f * Mathf.Sin(t / Jolt * Pi));
            _m.Goal(Ch.Shrug, 0.07f);
            _m.Goal(Ch.ArmRZ, 60f); _m.Goal(Ch.ArmLZ, 60f); _m.Goal(Ch.ElbowR, 70f); _m.Goal(Ch.ElbowL, 70f);
            _whistleTo = 1f;
            return;
        }
        if (t < RunEnd)
        {
            _whistleTo = _puffTo = 1f;
            Face(Lip.Small, 0f, 21f, 0f);
            _m.Goal(Ch.Lean, 18f); _m.Goal(Ch.NeckOut, 8f);
            _m.Goal(Ch.ElbowR, 95f); _m.Goal(Ch.ElbowL, 95f); _m.Goal(Ch.CurlR, 1f); _m.Goal(Ch.CurlL, 1f);
            return;
        }

        float cycle = t < Spit ? 0f : t < 3.6f || _talk > 0f ? -1f : (t - 3.6f) % 5.4f; // -1 = krzyczy, 0..1,3 = gwiżdże, dalej dłoń
        bool blow = cycle is >= 0f and < 1.3f;
        _m.Goal(Ch.Grow, 1.03f);
        _m.Goal(Ch.Lean, blow ? 11f : 7f); _m.Goal(Ch.NeckOut, blow ? 12f : 6f); _m.Goal(Ch.Shrug, 0.025f);
        _m.HandL = At(-0.4f, _m.ShoulderY - 0.36f, 0.16f);   // podkładka przy boku, w kadrze
        _m.PoleL = new Vector3(-1f, -0.5f, 0.6f);
        _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.6f);

        Vector3 toCam = (cam - _m.HeadPos).Normalized(), across = toCam.Cross(Vector3.Up).Normalized();
        if (blow)
        {
            _whistleTo = 1f;
            _puffTo = t < Spit || cycle > 0.3f ? 1f : 0f;
            _m.Layer(Ch.HeadPitch, 1.6f * Mathf.Sin(c * 43f) * _puff);
            if (t > Spit) WhistleHand();
            else { _m.Goal(Ch.ArmRX, 30f); _m.Goal(Ch.ArmRZ, 40f); _m.Goal(Ch.ElbowR, 100f); _m.Goal(Ch.CurlR, 1f); }
            Face(Lip.Small, 0f, 21f, 0f);
            return;
        }
        if (cycle < 0f && t < 1.6f) // „Bramkarz do mnie!”
        {
            _m.HandR = cam - toCam * 0.46f + across * 0.17f + new Vector3(0f, -0.13f + 0.03f * Mathf.Sin(c * 13f), 0f);
            _m.PoleR = new Vector3(0.8f, -0.8f, 0.4f);
            _m.Goal(Ch.PointR, 1f);
        }
        else if (cycle < 0f) // „Karne kółka.”: palec za siebie, na boisko, i kręci w powietrzu kółka
        {
            _m.HandR = At(0.72f + 0.02f * Mathf.Sin(c * 8f), _m.ShoulderY + 0.1f + 0.1f * Mathf.Sin(c * 8f), -0.12f + 0.12f * Mathf.Cos(c * 8f));
            _m.PoleR = new Vector3(0.3f, -1f, 0.1f);
            _m.Goal(Ch.PointR, 1f);
            _m.Goal(Ch.HeadRoll, -6f);
        }
        else // „Dawaj to.”
        {
            _m.HandR = cam - toCam * 0.52f + across * 0.27f + new Vector3(0f, -0.1f, 0f);   // obok kartki z wynikiem
            _m.PoleR = new Vector3(0.35f, -1f, 0.15f);
            _m.TwistR = new Vector3(0f, 85f, 0f);
            _m.Goal(Ch.CurlR, 0.08f + 0.45f * Mathf.Max(0f, Mathf.Sin(c * 8f)));
            _m.Layer(Ch.FootR, 9f * Mathf.Max(0f, Mathf.Sin(c * 13f)));
            Face(Lip.Frown, 0f, 18f, 0.25f);
        }
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.ArmRX, 80f); _m.Goal(Ch.ElbowR, 60f);
    }

    // ------------------------------------------------------------------ pozy

    Vector3 Right => new(Mathf.Cos(_yaw), 0f, -Mathf.Sin(_yaw));

    /// Punkt względem stóp: w prawo, w górę, do przodu.
    Vector3 At(float right, float up, float fwd) => _pos + Right * right + new Vector3(0f, up, 0f) + Forward(_yaw) * fwd;

    /// Środek pola, nieco dalej od naszej bramki niż trener.
    Vector3 GameSpot() => new(0f, 1f, Mathf.Min(G.B.Ball.Z, _pos.Z - 3f));

    void HoldClip()
    {
        _clipTo = 1f;
        _clipTurn = Reading;
        _m.HandL = At(-0.1f, _m.ShoulderY - 0.3f, 0.37f);
        _m.PoleL = new Vector3(-0.8f, -0.9f, 0.1f);
        _m.Goal(Ch.IkL, 1f); _m.Goal(Ch.CurlL, 0.6f); _m.Goal(Ch.ElbowL, 85f);
    }

    void Hip()
    {
        _m.HoldR = Hold.Hip;
        _m.PoleR = new Vector3(1f, 0.05f, 0.45f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.7f);
    }

    /// Prawa dłoń przy gwizdku, łokieć wysoko w bok: widać ją z drugiego końca boiska.
    void WhistleHand()
    {
        _m.HandR = _m.WhistlePos + Right * 0.02f - Forward(_yaw) * 0.01f;
        _m.PoleR = new Vector3(1f, 0.35f, 0f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.55f); _m.Goal(Ch.ArmRX, 60f); _m.Goal(Ch.ElbowR, 110f);
    }

    void ShadeEyes()
    {
        _m.HandR = _m.AtEyes(-0.01f, 0.105f, -0.13f);
        _m.PoleR = new Vector3(1f, 0.05f, 0f);
        _m.TwistR = new Vector3(0f, -70f, 0f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.CurlR, 0.04f); _m.Goal(Ch.ArmRX, 95f); _m.Goal(Ch.ElbowR, 100f);
    }

    void PointAt(Vector3 at)
    {
        Vector3 sh = At(_m.ReachX - 0.14f, _m.ShoulderY, 0f);
        _m.HandR = sh + (at + new Vector3(0f, 0.8f, 0f) - sh).Normalized() * (_m.ArmLength + 0.2f + 0.03f * Mathf.Sin(_clock * 9f));
        _m.PoleR = new Vector3(0.75f, -0.8f, 0.4f);
        _m.Goal(Ch.IkR, 1f); _m.Goal(Ch.PointR, 1f); _m.Goal(Ch.CurlR, 0.7f);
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
        Face(_whistle > 0.5f ? Lip.Small : Lip.Frown, -0.01f, tilt, 0.2f);
        _m.Goal(Ch.LidU, 9f);
        _m.Goal(Ch.LidL, -15f);
    }

    void OnSaid(string line) => _talk = Mathf.Max(Voices.Length(Voices.Teacher(line)), Mathf.Clamp(0.35f + line.Length * 0.045f, 0.4f, 3.4f));

    /// Usta ruszają się przy każdej kwestii. Z gwizdkiem w ustach czeka, aż go wypluje.
    void Talk(float dt)
    {
        if (_talk <= 0f || _whistle > 0.4f) return;
        _talk -= dt;
        float beat = Mathf.Sin(_clock * 21f) + 0.7f * Mathf.Sin(_clock * 13.3f);
        _m.Mouth = beat > 0.3f ? Lip.Open : beat > -0.6f ? Lip.Small : _phase == GamePhase.Caught ? Lip.Grit : Lip.Flat;
        _m.Layer(Ch.HeadPitch, 1.8f * Mathf.Sin(_clock * 9f));
    }

    // ------------------------------------------------------------------ ruch

    static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z));
    static Vector3 Forward(float yaw) => new(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    void Body(float yaw, float rate, float dt) => _yaw = MeshKit.Damp(_yaw, _yaw + Mathf.Wrap(yaw - _yaw, -Pi, Pi), rate, dt);

    /// Głowa dogania kąt z rozpędem i nie odkręca się od tułowia dalej niż o ok. 75 stopni. Pochylenie bierze z _look.
    void Head(float yaw, float rate, float dt)
    {
        float rel = Mathf.Clamp(Mathf.Wrap(yaw - _yaw, -Pi, Pi), -1.3f, 1.3f);
        _headAim = MeshKit.Damp(Mathf.Clamp(_headAim, _yaw - 1.4f, _yaw + 1.4f), _yaw + rel, rate, dt);
        _headYaw = MeshKit.Damp(Mathf.Clamp(_headYaw, _yaw - 1.4f, _yaw + 1.4f), _headAim, rate * 2f, dt);
        Vector3 d = _look - _m.HeadPos;
        float flat = Mathf.Max(0.25f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z));
        _headPitch = MeshKit.Damp(_headPitch, Mathf.Clamp(Mathf.Atan2(d.Y, flat), -0.75f, 0.4f), rate, dt);
    }

    /// Cykl chodu z przebytej drogi. Biodra skręcają się w stronę marszu, tułów zostaje przy tym, co ogląda.
    void Gait(Vector3 before, float spin, float dt)
    {
        Vector3 v = (_pos - before) / dt;
        float speed = v.Length();
        bool moving = speed > 0.06f, turning = spin > 0.7f;
        float want = moving ? Mathf.Clamp(Mathf.Wrap(YawTo(Vector3.Zero, v) - _yaw, -Pi, Pi), -0.85f, 0.85f) * Mathf.Min(1f, speed / 0.8f) : 0f;
        _twist = MeshKit.Damp(_twist, want, 6f, dt);
        _m.Layer(Ch.HipYaw, Mathf.RadToDeg(_twist));
        _m.Layer(Ch.TorsoYaw, Mathf.RadToDeg(-0.9f * _twist));

        float run = Smooth(2.6f, 5.5f, speed);
        float along = moving ? Mathf.Abs((v / speed).Dot(Forward(_yaw + _twist))) : 0.4f;
        float amount = moving ? Mathf.Clamp(speed / 1.1f, 0.4f, 1f) * Mathf.Lerp(0.45f, 1f, along) : turning ? 0.45f : 0f;
        _walk = MeshKit.Damp(_walk, amount, moving || turning ? 11f : 8f, dt);
        if (_walk < 0.004f) { _walk = 0f; return; }

        float a = Mathf.Lerp(_m.StepDeg, 42f, run);
        float cycle = 4f * _m.LegLength * Mathf.Sin(a * Pi / 180f) * Mathf.Lerp(0.55f, 1f, _walk) * Mathf.Lerp(1f, 1.35f, run);
        _gait = (_gait + Tau * dt * (moving ? Mathf.Min(speed / cycle, 3.6f) : 1.9f)) % Tau;
        float k = _walk, sn = Mathf.Sin(_gait), cs = Mathf.Cos(_gait), waddle = _m.Waddle * k;
        float knee = Mathf.Lerp(_m.KneeDeg, 96f, run), swing = _m.Swing * k * Mathf.Lerp(18f, 55f, run);
        LegCycle(sn, cs, a * k, knee * k, Ch.ThighR, Ch.KneeR, Ch.FootR);
        LegCycle(-sn, -cs, a * k, knee * k, Ch.ThighL, Ch.KneeL, Ch.FootL);
        _m.Layer(Ch.HipX, -0.02f * cs * waddle);
        _m.Layer(Ch.HipRoll, 1.6f * cs * waddle);
        _m.Layer(Ch.TorsoRoll, 2.2f * cs * waddle);
        _m.Layer(Ch.HeadRoll, -1.2f * cs * waddle);
        _m.Layer(Ch.ArmRX, -swing * sn);
        _m.Layer(Ch.ArmLX, swing * sn);
        if (run > 0f) _m.Layer(Ch.HipY, 0.05f * run * Mathf.Abs(sn));
    }

    void LegCycle(float sn, float cs, float thigh, float knee, Ch t, Ch n, Ch f)
    {
        _m.Layer(t, thigh * sn + knee * 0.22f * Mathf.Max(0f, cs));
        _m.Layer(n, 4f * _walk + knee * Mathf.Max(0f, cs));
        _m.Layer(f, sn > 0f ? 11f * sn * _walk : 20f * sn * _walk);
    }
}
