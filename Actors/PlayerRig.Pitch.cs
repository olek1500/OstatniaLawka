using Godot;

namespace OstatniaLawka;

/// WF: gracz stoi na bramce. Ruch na linii, ręce w rękawicach, nogi i kadr.
/// Cały stan obrazu z tego pliku jest w spoczynku, gdy G.B.On = false.
public partial class PlayerRig
{
    const float KeeperSpeed = 3.6f, KeeperAccel = 16f;
    float _keeperX, _keeperV;

    // ---------- skok: mechanika (obraz tylko ją czyta) ----------
    // W bok: wybicie i lot JumpGo, leżenie JumpLie, wstawanie JumpUp. W górę: HopTime.
    const float JumpGo = 0.50f, JumpLie = 0.40f, JumpUp = 0.46f, HopTime = 0.58f;
    const float JumpDist = 1.0f, JumpArm = 0.62f;      // o tyle przesuwa się ciało; o tyle dalej sięgają wyciągnięte ręce
    const float TopJump = 2.15f, TopLie = 0.75f;       // jak wysoko sięga w locie i na leżąco
    int _jumpSide;                                     // -1 w lewo, 0 w górę, 1 w prawo
    float _jumpT = -1f, _jumpDist = JumpDist;          // sekundy od wybicia, ujemne = stoi; jak daleko przesunie się ciało
    bool Jumping => _jumpT >= 0f;
    float JumpLen => _jumpSide == 0 ? HopTime : JumpGo + JumpLie + JumpUp;
    /// 0 = stoi, 1 = leży na boku. Rośnie w locie, trzyma się na murawie i opada przy wstawaniu.
    float Lie => !Jumping || _jumpSide == 0 ? 0f : _jumpT < JumpGo + JumpLie ? Smooth(_jumpT / 0.42f) : 1f - Smooth((_jumpT - JumpGo - JumpLie) / JumpUp);

    void StartJump()
    {
        var b = G.B;
        float d = b.Target.X - _keeperX;
        _jumpSide = Mathf.Abs(G.In.Move) > 0.1f ? (G.In.Move > 0f ? 1 : -1)
            : b.Phase != PitchPhase.Shot ? (b.Ball.X >= _keeperX ? 1 : -1)
            : Mathf.Abs(d) > 0.35f ? (d > 0f ? 1 : -1) : 0;     // bez klawisza sam rzuca się za piłką, w górę tylko do strzału na wprost
        // Rzuca się tak daleko, jak trzeba: przy piłce blisko ciała nie przelatuje obok niej.
        _jumpDist = b.Phase == PitchPhase.Shot && d * _jumpSide > 0f ? Mathf.Clamp(Mathf.Abs(d) - 0.35f, 0.2f, JumpDist) : JumpDist;
        _jumpT = 0f;
        _keeperV = 0f;
        Bus.RaiseKeeperJumped(_jumpSide, false);
    }

    /// Czas skoku płynie także po złapaniu i po dzwonku, żeby nikt nie zastygł w locie. Zwraca przesunięcie ciała w tej klatce.
    float AdvanceJump(float dt)
    {
        if (!Jumping) return 0f;
        float was = _jumpT, land = _jumpSide == 0 ? HopTime : JumpGo;
        _jumpT += dt;
        static float Path(float t) { float k = 1f - Mathf.Clamp(t / JumpGo, 0f, 1f); return 1f - k * k; }
        float dx = _jumpSide * _jumpDist * (Path(_jumpT) - Path(was));
        if (was < land && _jumpT >= land) Bus.RaiseKeeperJumped(_jumpSide, true);
        if (_jumpT >= JumpLen) _jumpT = -1f;
        return dx;
    }

    /// Zasięg w lewo, w prawo i w górę w chwili t od wybicia; t ujemne = stoi. Na WF online gospodarz liczy z tego obronę każdego gracza.
    internal static (float Left, float Right, float Top) KeeperReach(int jump, float t)
    {
        float down = JumpGo + JumpLie;
        bool up = t >= 0f;
        float arm = up && jump != 0 ? Smooth(t / 0.16f) * (1f - Smooth((t - down) / 0.25f)) : 0f;
        float far = PitchState.Reach + JumpArm * arm, near = Mathf.Lerp(PitchState.Reach, 0.45f, arm);
        float top = !up || t < 0.05f ? PitchState.TopStand
            : jump == 0 ? (t < 0.52f ? TopJump : PitchState.TopStand)
            : t < JumpGo ? TopJump : t < down + 0.25f ? TopLie : PitchState.TopStand;
        return (jump < 0 ? far : near, jump > 0 ? far : near, top);
    }

    /// Skok dla WF online: strona i sekundy od wybicia, ujemne = stoi.
    internal (int Side, float T) KeeperLeap => (_jumpSide, _jumpT);

    /// Jak bardzo leży w skoku w bok (0..1) i jak wysoko jest w wyskoku. Tak samo rusza się model kolegi w drugiej bramce.
    internal static (float Lie, float Lift) KeeperBody(int jump, float t)
    {
        if (t < 0f) return (0f, 0f);
        if (jump != 0) return (LieTip(t), 0f);
        float u = Mathf.Clamp(t / HopTime, 0f, 1f);
        return (0f, HopRise * 4f * u * (1f - u));
    }

    /// Dokąd bramkarz teraz sięga i gdzie ma dłonie ze złapaną piłką. Czyta to Football.
    void PublishReach()
    {
        var s = G.S;
        s.KeeperJump = Jumping;
        (s.KeeperLeft, s.KeeperRight, s.KeeperTop) = KeeperReach(_jumpSide, _jumpT);
        var hold = BallHold + new Vector3(_keeperX, 0f, 0f);
        s.KeeperHold = hold.Lerp(new Vector3(_keeperX + 0.62f * _jumpSide, 0.24f, PitchState.KeeperZ - 0.50f), Lie);
    }

    void UpdatePitch(float dt)
    {
        if (G.In.JumpPressed && !Jumping && _coughT <= 0f) StartJump();
        if (Jumping)
        {
            _keeperV = 0f;
            _keeperX = Mathf.Clamp(_keeperX + AdvanceJump(dt), -PitchState.KeeperRange, PitchState.KeeperRange);
            return;
        }
        float want = _coughT > 0f ? 0f : Mathf.Clamp(G.In.Move, -1f, 1f) * KeeperSpeed;
        _keeperV = Mathf.MoveToward(_keeperV, want, KeeperAccel * dt);
        float x = Mathf.Clamp(_keeperX + _keeperV * dt, -PitchState.KeeperRange, PitchState.KeeperRange);
        if (x == _keeperX) _keeperV = 0f;
        _keeperX = x;
    }

    // ---------- pozy bramkarza (policzone i sprawdzone na podglądzie geometrii) ----------
    const float KeeperFov = 60f, CrouchDrop = 0.13f, HoldPitch = -26f;
    const float BusyRaise = 0.35f;                     // tyle samo co w Football: powyżej ręce są zajęte vape'em
    const float ArmSide = 0.46f, ArmFront = 0.55f;     // zasięg rąk od środka klatki: w bok i w górę, do przodu (dalej wypadłyby z kadru)
    const float LowBall = 0.9f, StepRate = 4.6f;       // niżej zagarnia od spodu; kroki na sekundę przy pełnej prędkości
    const float DropGlance = 0.85f;
    const float WaveRate = 2.7f;                       // machnięcia rękami na sekundę
    // Skok w bok: oko na leżąco, głowa przed środkiem ciała, przechył kadru i tułowia w stopniach.
    const float LieEye = 0.42f, LieLead = 0.40f, LieRoll = 57f, LieTilt = 70f, EyeFloor = 0.30f;
    const float HopRise = 0.40f;                       // wyskok w górę
    const float LeapArm = 0.56f, LeapFront = 0.54f, LeapGap = 0.115f, HopArm = 0.40f, HopGap = 0.20f;   // ręce w skoku, od oka
    const float RiseAt = 0.84f, LieGlance = 18f, GlanceMax = 400f;   // kiedy głowa zaczyna wstawać; najmniejszy skręt za rękami; stopnie na sekundę
    /// Murawa pod nogami zawodników: w kadrze jest boisko, gracze i pas nieba.
    static readonly Vector3 KeeperLook = new(0f, 0f, -19f);
    static readonly Vector3 BallHold = new(0f, 1.05f, PitchState.KeeperZ - 0.42f);   // względem x gracza, jak w Football
    // W układzie tułowia (początek w oku, patrzy w -Z).
    static readonly Transform3D KeepRestR = HandModel.Frame(new Vector3(0.235f, -0.262f, -0.43f), new Vector3(-0.22f, 0.42f, -0.88f), new Vector3(-0.90f, 0.20f, 0.30f), 1f);
    static readonly Transform3D KeepRestL = HandModel.Frame(new Vector3(-0.235f, -0.262f, -0.43f), new Vector3(0.22f, 0.42f, -0.88f), new Vector3(0.90f, 0.20f, 0.30f), -1f);
    static readonly Transform3D KeepReadyR = HandModel.Frame(new Vector3(0.250f, -0.165f, -0.46f), new Vector3(0.16f, 0.93f, -0.33f), new Vector3(-0.95f, 0.18f, -0.25f), 1f);
    static readonly Transform3D KeepReadyL = HandModel.Frame(new Vector3(-0.250f, -0.165f, -0.46f), new Vector3(-0.16f, 0.93f, -0.33f), new Vector3(0.95f, 0.18f, -0.25f), -1f);
    static readonly Transform3D KeepOpenR = HandModel.Frame(new Vector3(0.300f, -0.080f, -0.50f), new Vector3(0.38f, 0.80f, -0.46f), new Vector3(-0.80f, 0.45f, 0.10f), 1f);
    static readonly Transform3D KeepOpenL = HandModel.Frame(new Vector3(-0.300f, -0.080f, -0.50f), new Vector3(-0.38f, 0.80f, -0.46f), new Vector3(0.80f, 0.45f, 0.10f), -1f);
    // Strzał nad rękami, a gracz stoi: dłonie w górnych rogach kadru, środek wolny, bo tamtędy leci piłka.
    static readonly Transform3D KeepHighR = HandModel.Frame(new Vector3(0.335f, 0.085f, -0.50f), new Vector3(0.24f, 0.88f, -0.40f), new Vector3(-0.90f, 0.30f, 0.10f), 1f);
    static readonly Transform3D KeepHighL = HandModel.Frame(new Vector3(-0.335f, 0.085f, -0.50f), new Vector3(-0.24f, 0.88f, -0.40f), new Vector3(0.90f, 0.30f, 0.10f), -1f);
    // Względem środka piłki.
    static readonly Transform3D BallHandR = OnBall(1f), BallHandL = OnBall(-1f);

    // ---------- stan obrazu WF ----------
    Spring _ready, _stretch, _ballHand;                // gotowość, wyciągnięcie do strzału, piłka w rękach
    float _dive, _dip, _bow, _toss, _swing, _sulk, _walk, _sway, _stepPh;
    Vector2 _glance;                                   // dodatek do spojrzenia, _yaw i _pitch zostają gracza
    bool _onPitch;
    Spring _knees;                                     // ugięcie po wyskoku
    float _leap, _leapUp, _seenJump = -1f, _footX;     // ile ręce sięgają jak w skoku; 1 = w górę, 0 = w bok; _jumpT z poprzedniej klatki; gdzie stoją stopy
    Vector2 _leapTo;                                   // dokąd sięgają w skoku, w metrach od oka

    HandModel _bareR = null!, _bareL = null!, _gloveR = null!, _gloveL = null!;
    Node3D _stand = null!;
    MeshInstance3D _trunk = null!, _headShade = null!;
    readonly MeshInstance3D[] _thigh = new MeshInstance3D[2], _shin = new MeshInstance3D[2], _knee = new MeshInstance3D[2];
    readonly Node3D[] _boot = new Node3D[2];

    void BuildPitch()
    {
        _bareR = _right;
        _bareL = _left;
        _gloveR = Glove(1f, "PrawaRekawica");
        _gloveL = Glove(-1f, "LewaRekawica");

        // Stoi: tułów, nogi w dresie i korki. Głowa rzuca tylko cień, bo kamera siedzi w środku.
        _stand = MeshKit.Pivot(_body, Vector3.Zero, "Bramkarz");
        var trousers = Palette.Clothes[6];
        _trunk = MeshKit.Capsule(_stand, 0.150f, 0.56f, Palette.Clothes[1], Vector3.Zero, null, "Tulow");
        _headShade = MeshKit.Ball(_stand, new Vector3(0.20f, 0.25f, 0.22f), Palette.Skin[0], Vector3.Zero, null, "CienGlowy");
        _headShade.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? 1f : -1f;
            _thigh[k] = MeshKit.Cyl(_stand, 0.082f, 0.062f, 1f, trousers, Vector3.Zero, null, 20, $"Udo{k}");
            _shin[k] = MeshKit.Cyl(_stand, 0.062f, 0.048f, 1f, trousers, Vector3.Zero, null, 20, $"Lydka{k}");
            _knee[k] = MeshKit.Ball(_stand, new Vector3(0.126f, 0.126f, 0.126f), trousers, Vector3.Zero, null, $"Kolano{k}");
            MeshKit.Box(_thigh[k], new Vector3(0.010f, 0.98f, 0.026f), Palette.Paper, new Vector3(0.068f * side, 0f, 0f));   // lampas
            MeshKit.Box(_shin[k], new Vector3(0.010f, 0.98f, 0.026f), Palette.Paper, new Vector3(0.051f * side, 0f, 0f));

            var b = _boot[k] = MeshKit.Pivot(_stand, Vector3.Zero, $"Korek{k}");
            MeshKit.Ball(b, new Vector3(0.098f, 0.090f, 0.270f), Palette.Clothes[0], new Vector3(0f, -0.034f, -0.058f));
            MeshKit.Ball(b, new Vector3(0.088f, 0.080f, 0.110f), Palette.Clothes[0], new Vector3(0f, -0.010f, 0.004f));
            MeshKit.Ball(b, new Vector3(0.094f, 0.026f, 0.262f), Palette.Ink, new Vector3(0f, -0.064f, -0.058f));
            for (int j = 0; j < 3; j++)
                MeshKit.Ball(b, new Vector3(0.050f, 0.012f, 0.012f), Palette.Paper, new Vector3(0f, 0.010f - 0.009f * j, -0.070f - 0.024f * j), new Vector3(-20f, 0f, 0f));   // sznurówki
            for (int j = 0; j < 4; j++)
                MeshKit.Cyl(b, 0.008f, 0.006f, 0.016f, Palette.Ink, new Vector3(j % 2 == 0 ? 0.026f : -0.026f, -0.078f, j < 2 ? -0.130f : 0.020f), null, 10);
        }
        _stand.Visible = false;
    }

    /// Rękawica to ta sama dłoń, tylko w innym kolorze, pogrubiona i z nakładkami. Szkielet zostaje, więc wszystkie chwyty działają.
    HandModel Glove(float side, string name)
    {
        var main = new Color("f4c531");
        var latex = MeshKit.Mat(Palette.Paper, 0.95f);
        var hand = new HandModel(_body, side, main, Palette.Clothes[1], Palette.Ink, name);
        foreach (var child in hand.Root.GetChildren())
        {
            if (child is MeshInstance3D || child is not Node3D finger) continue;
            finger.Position = new Vector3(finger.Position.X * 1.24f, finger.Position.Y, finger.Position.Z);   // grube palce potrzebują miejsca
            Fatten(finger, latex);
        }
        var root = hand.Root;
        MeshKit.Ball(root, new Vector3(0.108f, 0.046f, 0.108f), main, new Vector3(0f, 0.002f, -0.002f));
        MeshKit.Ball(root, new Vector3(0.106f, 0.042f, 0.056f), main, new Vector3(0f, 0.002f, -0.032f));
        MeshKit.Add(root, new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 24, Rings = 12 }, latex, new Vector3(0f, -0.011f, -0.006f)).Scale = new Vector3(0.092f, 0.032f, 0.098f);
        MeshKit.Ball(root, new Vector3(0.066f, 0.016f, 0.056f), Palette.Clothes[0], new Vector3(0f, 0.0195f, 0.000f));                       // łata na grzbiecie
        MeshKit.Cyl(root, 0.043f, 0.040f, 0.046f, Palette.Ink, new Vector3(0f, -0.001f, 0.070f), new Vector3(90f, 0f, 0f), 24);              // ściągacz
        MeshKit.Box(root, new Vector3(0.036f, 0.008f, 0.030f), Palette.Clothes[0], new Vector3(0.006f * side, 0.040f, 0.070f));              // rzep
        root.Visible = false;
        return hand;
    }

    static void Fatten(Node3D joint, Material latex)
    {
        foreach (var child in joint.GetChildren())
        {
            if (child is MeshInstance3D m)
            {
                if (m.Mesh is not CapsuleMesh) { m.Visible = false; continue; }   // paznokieć
                m.Scale = new Vector3(1.42f, 1.06f, 1.42f);
                MeshKit.Add(joint, m.Mesh, latex, m.Position + new Vector3(0f, -0.0042f, 0f), m.RotationDegrees).Scale = new Vector3(1.24f, 1.03f, 1.24f);
            }
            else if (child is Node3D next) Fatten(next, latex);
        }
    }

    /// Wołane po ResetExam, gdy G.B.On ma jeszcze wartość z poprzedniej lekcji.
    void ResetPitch(bool on)
    {
        _keeperX = _keeperV = 0f;
        _jumpT = -1f;
        _jumpSide = 0;
        PublishReach();
        _ready.Set(0f); _stretch.Set(0f); _ballHand.Set(0f);
        _dive = _dip = _bow = _toss = _swing = _sulk = _walk = _sway = _stepPh = 0f;
        _glance = _leapTo = Vector2.Zero;
        _knees.Set(0f);
        _leap = _leapUp = _footX = 0f;
        _seenJump = -1f;

        _right = on ? _gloveR : _bareR;
        _left = on ? _gloveL : _bareL;
        _gloveR.Root.Visible = _gloveL.Root.Visible = _stand.Visible = on;
        _bareR.Root.Visible = _bareL.Root.Visible = !on;
        _right.Snap(0.25f, 0.25f, 0.30f, 0.2f, 0.3f);
        if (on != _onPitch) _pose = on ? PitchIntro() : IntroStart();   // menu pokazywało inne miejsce, wstęp nie ma z czego płynąć
        _onPitch = on;
        if (!on) return;

        _note.Visible = _pen.Visible = false;
        var look = KeeperHome();
        _yaw.Set(look.X); _pitch.Set(look.Y);
        _introFrom = PitchIntro();
    }

    void PublishPitchEye()
    {
        var s = G.S;
        s.CameraPos = KeeperEye(_keeperX);
        s.MouthPos = s.CameraPos + MouthLocal;
        s.CameraForward = (KeeperLook - s.CameraPos).Normalized();
    }

    // ===================== kamera =====================

    static Vector3 KeeperEye(float x) => new(x, PitchState.Eye, PitchState.KeeperZ);

    Vector2 KeeperHome() => AimAt(KeeperEye(_keeperX), KeeperLook);

    /// Sprężyny obrazu. Tylko czytają mecz, niczego w nim nie zmieniają.
    void StepPitch(float dt)
    {
        var b = G.B;
        bool playing = _phase == GamePhase.Playing, caught = _phase == GamePhase.Caught;
        bool shot = playing && b.Phase == PitchPhase.Shot, saved = !caught && b.Phase == PitchPhase.Saved;
        float t = b.Time;

        bool alert = shot || playing && b.Phase == PitchPhase.Attack;
        _ready.Step(alert ? 1f : 0f, alert ? 8f : 6f, 0.85f, dt);

        // Ręce sięgają tylko wtedy, gdy logika pozwala łapać. W skoku od razu i aż do wstawania.
        bool free = _raise <= BusyRaise && _coughT <= 0f && !_fanning, held = saved && t < b.Hold;
        bool leaping = !caught && Jumping && _jumpT < (_jumpSide == 0 ? 0.50f : JumpGo + JumpLie);
        bool reach = (shot && t > 0.10f || leaping) && free;
        StepLeap(shot, dt);
        _stretch.Step(reach ? 1f : 0f, reach ? 17f : 12f, reach ? 0.72f : 0.95f, dt);
        bool bend = reach && !Jumping;                 // w skoku ciało niesie lot, nie wychylenie
        _dive = MeshKit.Damp(_dive, bend ? Mathf.Clamp((b.Target.X - _keeperX) / PitchState.Reach, -1f, 1f) : 0f, bend ? 9f : 6f, dt);
        _dip = MeshKit.Damp(_dip, bend ? Mathf.Clamp((LowBall - b.Target.Y) / 0.6f, 0f, 1f) : 0f, bend ? 9f : 5f, dt);

        // Obrona: piłka przy piersi, potem wykop z ręki.
        _ballHand.Step(held ? 1f : 0f, held ? 30f : 22f, 0.9f, dt);
        float after = t - b.Hold;
        _bow = MeshKit.Damp(_bow, saved && after < 0.15f ? 1f : 0f, after < 0f ? 13f : 8f, dt);   // wzrok zostaje na nodze, aż kopnie
        float toss = saved ? Smooth(after / 0.10f) * (1f - Smooth((after - 0.18f) / 0.45f)) : 0f;
        if (_phase == GamePhase.Won) toss = Smooth((_phaseT - 0.15f) / 0.35f) * (1f - Smooth((_phaseT - 1.9f) / 0.6f));   // ręce w górę z radości
        _toss = MeshKit.Damp(_toss, toss, 28f, dt);
        _swing = MeshKit.Damp(_swing, saved ? KickAngle(after) : 0f, 35f, dt);

        _sulk = MeshKit.Damp(_sulk, playing && b.Phase == PitchPhase.Goal ? Smooth(t / 0.25f) * (1f - Smooth((t - 0.75f) / 0.7f)) : 0f, 10f, dt);

        // Głowa sama zerka za piłką, ale mysz cały czas należy do gracza.
        var look = Vector2.Zero;
        if (shot)
        {
            var a = AimAt(_camT.Origin, b.Ball) - new Vector2(_yaw.X, _pitch.X);
            look = new Vector2(Mathf.Clamp(0.45f * a.X, -13f, 13f), Mathf.Clamp(0.45f * a.Y, -16f, 9f));
        }
        if (Jumping) StepLeapGlance(shot, held, dt);
        else _glance = _glance.Lerp(look, 1f - Mathf.Exp(-9f * dt));

        float go = playing ? _keeperV / KeeperSpeed : 0f;
        _walk = MeshKit.Damp(_walk, Mathf.Abs(go), 10f, dt);
        _sway = MeshKit.Damp(_sway, go, 8f, dt);
        _stepPh = (_stepPh + dt * Mathf.Pi * StepRate * Mathf.Abs(go)) % Mathf.Tau;   // krok co pół obrotu
    }

    /// Skok: dokąd sięgają ręce i ugięcie kolan po wyskoku.
    void StepLeap(bool shot, float dt)
    {
        var goal = LeapGoal(shot);
        if (Jumping && _seenJump < 0f)
        {
            // Pierwsza klatka: dopóki ręce jeszcze nie sięgają, cel można przestawić bez śladu.
            bool idle = _stretch.X < 0.02f;
            if (idle || _leap < 0.01f) _leapTo = goal;
            if (idle) { _leap = 1f; _leapUp = _jumpSide == 0 ? 1f : 0f; }
        }
        if (Jumping) _leapUp = MeshKit.Damp(_leapUp, _jumpSide == 0 ? 1f : 0f, 14f, dt);   // skok zaraz po skoku nie przestawia dłoni
        if (_seenJump >= 0f && !Jumping && _jumpSide == 0) _knees.V = -4f * HopRise / HopTime;   // kolana przejmują prędkość spadania
        else _knees.Step(0f, 14f, 0.75f, dt);
        _seenJump = _jumpT;
        _leap = MeshKit.Damp(_leap, Jumping ? 1f : 0f, Jumping ? 14f : 10f, dt);
        _leapTo = _leapTo.Lerp(goal, 1f - Mathf.Exp(-18f * dt));
    }

    /// Punkt, do którego idą ręce w skoku, w metrach od oka: strzał albo sam kierunek skoku.
    Vector2 LeapGoal(bool shot)
    {
        var eye = _camT.Origin;
        var d = shot ? new Vector2(G.B.Target.X - eye.X, G.B.Target.Y - eye.Y)
            : _jumpSide == 0 ? new Vector2(0f, 0.14f) : new Vector2(0.52f * _jumpSide, -0.08f);
        if (_jumpSide == 0) return new Vector2(Mathf.Clamp(d.X, -0.42f, 0.42f), Mathf.Clamp(d.Y, -0.15f, 0.15f)).LimitLength(HopArm);
        return new Vector2(_jumpSide * Mathf.Max(_jumpSide * d.X, 0.30f), Mathf.Min(d.Y, 0.15f)).LimitLength(LeapArm);
    }

    /// W skoku wzrok mocniej idzie za piłką, a potem za dłońmi, żeby było widać, że się sięga.
    void StepLeapGlance(bool shot, bool held, float dt)
    {
        var look = Vector2.Zero;
        float side = _jumpSide, lie = Lie;
        if (_phase == GamePhase.Playing && (shot || held))
        {
            var eye = _camT.Origin;
            var at = shot ? G.B.Ball : G.S.KeeperHold;
            at.Z = Mathf.Min(at.Z, eye.Z - 0.5f);
            var a = (AimAt(eye, at) - new Vector2(_yaw.X, _pitch.X)) * 0.85f;
            look = new Vector2(Mathf.Clamp(a.X, -36f, 36f), Mathf.Clamp(a.Y, -38f, 26f));
            if (side != 0f) look.X = side * Mathf.Max(side * look.X, Mathf.Min(LieGlance, LieGlance - side * _yaw.X));
            if (held) look *= lie;                     // na nogach nad piłką pochyla go _bow
        }
        else if (_phase == GamePhase.Playing)
            look = side == 0f ? new Vector2(0f, 5f) : new Vector2(20f * side, -6f) * (_jumpT < JumpGo + JumpLie ? 1f : lie);
        var step = (look - _glance) * (1f - Mathf.Exp(-(4f + 11f * Smooth(_jumpT / 0.12f)) * dt));
        _glance += step.LimitLength(GlanceMax * dt);
    }

    // Przebieg skoku w bok, wszystko 0..1 i znowu 0 przed jego końcem: opadanie głowy, przechył, głowa przed ciałem.
    static float LieFall(float t)
    {
        float u = Mathf.Clamp(t / JumpGo, 0f, 1f);
        return t < RiseAt ? u * u * (2.4f - 1.4f * u) : 1f - Smooth((t - RiseAt) / 0.50f);
    }

    static float LieTip(float t) => t < RiseAt ? Smooth(t / 0.44f) : 1f - Smooth((t - RiseAt) / 0.46f);

    static float LieAhead(float t) => t < 0.88f ? Smooth(t / 0.36f) : 1f - Smooth((t - 0.88f) / 0.44f);

    float Tip => Jumping && _jumpSide != 0 ? LieTip(_jumpT) : 0f;

    /// Przechył ciała w stronę skoku, deg = ile stopni na leżąco.
    Basis Tilt(float deg) => Jumping && _jumpSide != 0 ? new Basis(Vector3.Back, -_jumpSide * Mathf.DegToRad(deg) * LieTip(_jumpT)) : Basis.Identity;

    /// Jak wysoko nad murawą jest teraz w wyskoku w górę.
    float HopLift
    {
        get
        {
            if (!Jumping || _jumpSide != 0) return 0f;
            float u = Mathf.Clamp(_jumpT / HopTime, 0f, 1f);
            return HopRise * 4f * u * (1f - u);
        }
    }

    /// Kadr w skoku w bok: wybicie, głowa prowadzi, ciało się kładzie, uderza o murawę i wstaje.
    CamPose LeapPose(CamPose pose)
    {
        float t = _jumpT, side = _jumpSide, fall = LieFall(t), hop = Mathf.Sin(Mathf.Pi * Mathf.Clamp(t / 0.34f, 0f, 1f)), a = t - JumpGo;
        float thump = a > 0f ? Mathf.Exp(-10f * a) * Mathf.Sin(24f * a) * fall : 0f;
        pose.Pos.X = Mathf.Lerp(pose.Pos.X, _keeperX + LieLead * side, LieAhead(t));
        pose.Pos.Y = Mathf.Max(EyeFloor, Mathf.Lerp(pose.Pos.Y, LieEye, fall) + 0.08f * hop * hop - 0.06f * thump);
        pose.Pos.Z = Mathf.Lerp(pose.Pos.Z, PitchState.KeeperZ, fall);
        pose.Roll = Mathf.Lerp(pose.Roll, -LieRoll * side, LieTip(t)) - 4f * side * thump;
        pose.Pitch -= 3f * thump;
        return pose;
    }

    /// Zamach nogą w stopniach, after = sekundy od wypuszczenia piłki.
    static float KickAngle(float after)
    {
        if (after < -0.30f || after > 0.60f) return 0f;
        if (after < -0.08f) return -30f * Smooth((after + 0.30f) / 0.20f);
        if (after < 0.12f) return Mathf.Lerp(-30f, 98f, Smooth((after + 0.08f) / 0.17f));
        return 98f * (1f - Smooth((after - 0.12f) / 0.42f));
    }

    /// Nakłada na zwykłą pozę stanie na bramce. _yaw i _pitch zostają nietknięte.
    CamPose PitchPose(CamPose pose)
    {
        float up = 1f - Lie, ready = _ready.X * up, hop = Mathf.Abs(Mathf.Sin(_stepPh));   // na leżąco gasną wszystkie dodatki
        float walk = _walk * up, dive = _dive * up, dip = _dip * up, bow = _bow * up, sulk = _sulk * up;
        pose.Pos += KeeperEye(_keeperX) - Layout.PlayerEye;

        // Akcja pod bramką: ugięte kolana i węższy kadr.
        pose.Pos += new Vector3(0f, -CrouchDrop, -0.05f) * ready;
        pose.Fov += KeeperFov - BaseFov - 7f * ready;

        // Krok dostawny
        pose.Pos.Y += (0.030f * hop - 0.012f) * walk;
        pose.Pitch -= 0.5f * hop * walk;
        pose.Roll -= 1.7f * _sway * up;

        // Strzał: tułów idzie za rękami, wzrok odrobinę za piłką.
        pose.Pos += new Vector3(0.24f * dive, -0.05f * Mathf.Abs(dive) - 0.34f * dip, 0f);
        pose.Roll -= 5f * dive;
        pose.Yaw += _glance.X;
        pose.Pitch += _glance.Y - 6f * dip;

        // Złapana: pochyla się nad piłką.
        if (bow > 0.001f)
        {
            pose.Pitch = Mathf.Lerp(pose.Pitch, Mathf.Min(pose.Pitch, HoldPitch), 0.9f * bow);
            pose.Yaw = Mathf.Lerp(pose.Yaw, Mathf.Clamp(pose.Yaw, -15f, 15f), 0.8f * bow);
            pose.Pos += new Vector3(0f, -0.15f, 0.10f) * bow;
        }

        // Wykop i spuszczona głowa po golu
        pose.Pos += new Vector3(0f, 0.02f, -0.06f) * _toss;
        pose.Pitch += 4f * _toss - 15f * sulk;
        pose.Pos.Y -= 0.05f * sulk;

        // Wyskok w górę i ugięte kolana po nim
        pose.Pos.Y += HopLift + _knees.X;
        pose.Pitch += 18f * _knees.X;
        return Jumping && _jumpSide != 0 ? LeapPose(pose) : pose;
    }

    /// Menu: powolny dryf przed bramką, twarzą do gry.
    CamPose PitchMenu()
    {
        float t = _time;
        var pos = new Vector3(-2.1f + 0.50f * Mathf.Sin(t * 0.13f), 1.95f + 0.09f * Mathf.Sin(t * 0.19f + 0.7f), 2.7f + 0.18f * Mathf.Sin(t * 0.09f + 1f));
        var a = AimAt(pos, new Vector3(0.6f + 0.6f * Mathf.Sin(t * 0.10f + 2f), 0.7f, -15f));
        return new CamPose { Pos = pos, Yaw = a.X, Pitch = a.Y, Roll = 0.6f * Mathf.Sin(t * 0.23f), Fov = 56f };
    }

    /// Wstęp zaczyna się nad boiskiem, przed słupkiem, i zjeżdża do oczu bramkarza.
    static CamPose PitchIntro()
    {
        var pos = new Vector3(-2.7f, 2.75f, 2.6f);
        var a = AimAt(pos, new Vector3(1.4f, 0.5f, -16f));
        return new CamPose { Pos = pos, Yaw = a.X, Pitch = a.Y, Roll = -1.5f, Fov = 50f };
    }

    /// Po złapaniu wzrok najpierw odprowadza urządzenie na murawę, potem trafia na trenera.
    Vector2 PitchCaught(Vector2 coach)
    {
        if (_drop == 0 || _phaseT > DropGlance) return coach;
        var a = AimAt(_camT.Origin, _dropPos);
        return new Vector2(Mathf.Lerp(coach.X, a.X, 0.7f), Mathf.Max(a.Y, -36f));
    }

    // ===================== ręce =====================

    /// Tułów idzie za głową, ale mniej się pochyla: spojrzenie w dół odsłania dłonie, w górę je chowa.
    Transform3D KeeperBody()
        => new(Basis.FromEuler(new Vector3(Mathf.DegToRad(0.5f * _pose.Pitch), Mathf.DegToRad(-0.85f * _pose.Yaw), Mathf.DegToRad(0.6f * _pose.Roll))), _camT.Origin);

    /// Dłoń bez vape'a, side: 1 prawa, -1 lewa. Od niej zaczynają się wdech, saszetka i ręce w górze.
    Transform3D PitchHand(float side)
    {
        bool right = side > 0f;
        var body = KeeperBody();
        var hand = Mix(right ? KeepRestR : KeepRestL, right ? KeepReadyR : KeepReadyL, _ready.X);
        float idle = 1f - Mathf.Clamp(_ready.X, 0f, 1f);
        hand.Origin += new Vector3(
            -0.020f * _sway,
            0.004f * Mathf.Sin(_breathPh - 0.9f) * _breathAmp * idle + 0.005f * Mathf.Sin(_time * 8.5f + side) * _ready.X
                - 0.014f * Mathf.Abs(Mathf.Sin(_stepPh - 0.5f)) * _walk - 0.090f * _sulk,
            0f);
        hand = body * hand;
        if (_stretch.X > 0.001f)
        {
            var far = G.B.Target.Y > PitchState.TopStand ? body * HighHand(right) : StretchHand(side);
            if (_leap > 0.001f) far = Mix(far, LeapHand(side), _leap);
            hand = Mix(hand, far, _stretch.X);
        }
        if (_ballHand.X > 0.001f)
        {
            var ball = new Transform3D(Tilt(40f), G.S.KeeperHold);
            hand = Mix(hand, ball * (right ? BallHandR : BallHandL), Mathf.Min(_ballHand.X, 1f));
        }
        if (_toss > 0.001f) hand = Mix(hand, body * (right ? KeepOpenR : KeepOpenL), _toss);
        if (_fan.X > 0.001f) hand = Mix(hand, body * WaveHand(side), _fan.X);
        return hand;
    }

    /// Machanie na dym: obie rękawice przed twarzą, raz do środka, raz na boki, jak wycieraczki. Wnętrze dłoni prowadzi ruch.
    Transform3D WaveHand(float side)
    {
        float s = Mathf.Sin(_fanPh), c = Mathf.Cos(_fanPh);
        var fingers = new Vector3(side * (0.10f + 0.62f * s), 0.86f, -0.30f - 0.16f * c);
        var thumb = new Basis(Vector3.Up, side * 0.75f * c) * new Vector3(-side, 0f, 0f);
        return HandModel.Frame(new Vector3(side * (0.205f + 0.125f * s), -0.085f + 0.030f * Mathf.Cos(2f * _fanPh), -0.47f - 0.045f * c), fingers, thumb, side);
    }

    /// Dłoń wyciągnięta tam, gdzie strzał przetnie linię. Obie idą razem, wnętrzem do piłki.
    Transform3D StretchHand(float side)
    {
        var at = G.B.Target;
        var eye = _camT.Origin;
        bool low = at.Y < LowBall;   // cel się w locie nie zmienia, więc chwyt nie przeskoczy
        var chest = new Vector3(eye.X, eye.Y - (low ? 0.34f : 0.25f), eye.Z);
        var to = new Vector3(at.X - chest.X, at.Y - chest.Y, 0f);
        if (low) to.Y = Mathf.Max(to.Y, -0.12f);
        float far = to.Length();
        if (far > ArmSide) to *= ArmSide / far;
        to.Z = -ArmFront;

        // Górne piłki palcami w górę i wnętrzem do przodu, dolne palcami do przodu i wnętrzem od spodu.
        var fingers = (low ? new Vector3(0.8f * to.X, -0.36f, -0.80f) : new Vector3(to.X, to.Y + 0.45f, -0.22f)).Normalized();
        var across = fingers.Cross(low ? Vector3.Forward : Vector3.Back).Normalized();
        return HandModel.Frame(chest + to + across * (0.090f * side), fingers, across * (low ? side : -side), side);
    }

    /// Do strzału nad rękami bez skoku nie dosięgnie: ręce idą w górę i na boki, piłka zostaje widoczna.
    Transform3D HighHand(bool right)
    {
        var hand = right ? KeepHighR : KeepHighL;
        hand.Origin += new Vector3(Mathf.Clamp(0.3f * (G.B.Target.X - _keeperX), -0.08f, 0.08f), 0f, 0f);
        return hand;
    }

    /// Dłoń wyciągnięta w skoku. Zawsze ten sam chwyt, wnętrzem do gry: w bok ręce idą razem za głowę, w górę szerzej, z piłką pomiędzy.
    Transform3D LeapHand(float side)
    {
        var eye = _camT.Origin;
        var to = new Vector3(_leapTo.X, Mathf.Max(_leapTo.Y, 0.23f - eye.Y), -LeapFront);
        var hop = HandModel.Frame(eye + to + new Vector3(HopGap * side, 0f, 0f), new Vector3(0.5f * to.X - 0.14f * side, 0.80f, -0.30f), new Vector3(-side, 0f, 0f), side);
        if (_leapUp > 0.999f) return hop;
        var up = Tilt(LieTilt).Y;                      // gdzie jest teraz góra ciała
        var fingers = new Vector3(to.X + 0.45f * up.X, to.Y + 0.45f * up.Y, -0.22f).Normalized();
        var across = fingers.Cross(Vector3.Back).Normalized();
        var hand = HandModel.Frame(eye + to + across * (LeapGap * side), fingers, across * -side, side);
        return _leapUp > 0.001f ? Mix(hand, hop, _leapUp) : hand;
    }

    /// W skoku dłoń, palce i łokieć nie wchodzą pod murawę.
    Transform3D AboveTurf(Transform3D hand)
    {
        if (!Jumping) return hand;
        float low = Mathf.Min(hand.Origin.Y, Mathf.Min((hand * new Vector3(0f, 0f, HandModel.ElbowZ)).Y, (hand * new Vector3(0f, 0f, -0.11f)).Y));
        hand.Origin.Y += Mathf.Max(0f, 0.06f - low);
        return hand;
    }

    /// Bark od karku. W skoku kładzie się razem z kadrem i schodzi niżej, żeby ramię nie przecinało oczu.
    Vector3 Shoulder(float side, Vector3 neck)
    {
        float tip = Tip;
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(-_pose.Yaw * (0.35f + 0.5f * tip)));
        var at = neck + Tilt(LieRoll) * (turn * new Vector3((0.19f + 0.02f * tip) * side, -0.30f - 0.12f * tip, 0.10f + 0.05f * tip));
        if (tip > 0f) at.Y = Mathf.Max(at.Y, 0.07f);
        return at;
    }

    /// W wyskoku piłka leci w górę razem z dłońmi.
    void LiftHold() => G.S.KeeperHold.Y += HopLift;

    /// Dłoń na boku piłki, lekko od spodu i od strony gracza.
    static Transform3D OnBall(float side)
    {
        var d = new Vector3(0.84f * side, -0.28f, 0.46f).Normalized();
        var hint = new Vector3(0.10f * side, 0.30f, -0.95f);
        var fingers = (hint - d * hint.Dot(d)).Normalized();
        return HandModel.Frame(d * (PitchState.BallR + 0.024f), fingers, d.Cross(fingers) * side, side);
    }

    void PitchGrip(HandModel hand, float dt)
    {
        if (_fan.X > 0.3f) hand.Grip(0.05f, 0.03f, 0.05f, 0.12f, 0.35f, 24f, dt);
        else if (_ballHand.X > 0.3f) hand.Grip(0.26f, 0.26f, 0.30f, 0.20f, 0.9f, 24f, dt);
        else if (_stretch.X > 0.3f || _toss > 0.3f) hand.Grip(0.04f, 0.02f, 0.05f, 0.05f, 1f, 24f, dt);
        else
        {
            float r = Mathf.Clamp(_ready.X, 0f, 1f), w = 0.05f * r * Mathf.Sin(_time * 7f);   // palce przebierają w oczekiwaniu
            hand.Grip(Mathf.Lerp(0.36f, 0.14f, r) + w, Mathf.Lerp(0.40f, 0.12f, r) - w, Mathf.Lerp(0.44f, 0.16f, r) + w, Mathf.Lerp(0.30f, 0.10f, r), Mathf.Lerp(0.4f, 1f, r), 14f, dt);
        }
    }

    // ===================== nogi i upuszczone urządzenie =====================

    /// Stopy stoją na murawie, biodra idą za głową, kolana zginają się same.
    void UpdateStand()
    {
        const float thigh = 0.45f, shin = 0.42f, ankle = 0.084f;
        var eye = _camT.Origin;
        // W skoku w bok tułów i biodra układają się wzdłuż jednej osi za głową.
        float tip = Tip, lie = Lie, lag = (_keeperX - eye.X) * (1f - tip), lift = HopLift;
        var tilt = Tilt(LieTilt);
        var hips = eye + tilt * new Vector3(0f, -0.72f, 0.07f) + new Vector3(0.5f * lag, 0f, 0f);
        var trunk = eye + tilt * new Vector3(0f, -0.55f, 0.145f) + new Vector3(0.2f * lag, 0f, 0f);
        trunk.Y = Mathf.Max(trunk.Y, 0.20f);
        _trunk.Transform = new Transform3D(tilt, trunk);
        _headShade.Position = eye + tilt * new Vector3(0f, 0.03f, 0.09f);
        if (!Jumping || _jumpT > JumpGo) _footX = _keeperX;   // w locie stopy zostają tam, skąd się wybił

        float kick = Smooth(Mathf.Abs(_swing) / 18f) * (1f - lie), rad = Mathf.DegToRad(_swing);
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? 1f : -1f, ph = _stepPh + (k == 0 ? 0f : Mathf.Pi);
            var hip = hips + tilt * new Vector3(0.095f * side, 0f, 0f);
            hip.Y = Mathf.Max(hip.Y, 0.09f);
            var foot = new Vector3(
                _footX + 0.17f * side - 0.10f * Mathf.Cos(ph) * _sway,
                ankle + 0.07f * Mathf.Max(0f, Mathf.Sin(ph)) * _walk + 0.85f * lift,
                PitchState.KeeperZ - 0.03f);
            if (lie > 0f)
            {
                // Leży na boku: dolna noga prosto po murawie, górna lekko ugięta. W locie obie są w powietrzu.
                bool under = side == _jumpSide;
                var laid = new Vector3(hips.X - _jumpSide * (under ? 0.80f : 0.72f), under ? 0.09f : 0.26f, PitchState.KeeperZ + (under ? -0.10f : 0.04f));
                foot = foot.Lerp(laid, lie);
                foot.Y += 0.12f * Mathf.Sin(Mathf.Pi * Mathf.Clamp((_jumpT - 0.06f) / 0.36f, 0f, 1f)) + 0.02f * Mathf.Sin(Mathf.Pi * tip);
            }
            float bend = 0f;
            if (k == 0 && kick > 0.001f)   // kopie prawą
            {
                foot = foot.Lerp(hip + new Vector3(-0.03f, -0.84f * Mathf.Cos(rad), -0.84f * Mathf.Sin(rad)), kick);
                bend = rad * kick;
            }

            var leg = foot - hip;
            float len = Mathf.Clamp(leg.Length(), 0.10f, thigh + shin - 0.001f);
            var dir = leg.Normalized();
            foot = hip + dir * len;
            var pole = new Vector3(0f, Mathf.Sin(bend), -Mathf.Cos(bend));   // kolano zawsze przed nogą
            var front = (pole - dir * dir.Dot(pole)).Normalized();
            float c = Mathf.Clamp((thigh * thigh + len * len - shin * shin) / (2f * thigh * len), -1f, 1f);
            var knee = hip + (dir * c + front * Mathf.Sqrt(1f - c * c)) * thigh;
            knee.Y = Mathf.Max(knee.Y, 0.075f);

            Bone(_thigh[k], knee, hip, tilt.X);
            Bone(_shin[k], foot, knee, tilt.X);
            _knee[k].Position = knee;
            _boot[k].Transform = new Transform3D(Tilt(80f) * new Basis(Vector3.Right, 0.75f * bend - 0.6f * lift / HopRise) * new Basis(Vector3.Up, -0.22f * side), foot);
        }
    }

    /// Jak Stretch, ale lampas zostaje po zewnętrznej stronie także w zamachu i na leżąco. right = prawa strona ciała.
    static void Bone(MeshInstance3D cyl, Vector3 a, Vector3 b, Vector3 right)
    {
        var d = b - a;
        float len = Mathf.Max(0.01f, d.Length());
        var y = d / len;
        var x = (right - y * y.Dot(right)).Normalized();
        cyl.Transform = new Transform3D(new Basis(x, y * len, x.Cross(y)), (a + b) * 0.5f);
    }

    /// Wysokość, na której ląduje upuszczone urządzenie: blat ławki albo murawa.
    static float DropFloor => (G.B.On ? 0f : DeskY) + 0.0105f;

    /// Na WF urządzenie ląduje obok butów trenera, na widoku.
    Vector3 PitchDrop() => new(_keeperX - 0.36f, 0f, PitchState.KeeperZ - 0.98f);
}
