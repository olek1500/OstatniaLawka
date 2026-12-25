using Godot;

namespace OstatniaLawka;

/// WF: gracz stoi na bramce. Ruch na linii, ręce w rękawicach, nogi i kadr.
/// Cały stan obrazu z tego pliku jest w spoczynku, gdy G.B.On = false.
public partial class PlayerRig
{
    const float KeeperSpeed = 3.6f, KeeperAccel = 16f;
    float _keeperX, _keeperV;

    void UpdatePitch(float dt)
    {
        float want = _coughT > 0f ? 0f : Mathf.Clamp(G.In.Move, -1f, 1f) * KeeperSpeed;
        _keeperV = Mathf.MoveToward(_keeperV, want, KeeperAccel * dt);
        float x = Mathf.Clamp(_keeperX + _keeperV * dt, -PitchState.KeeperRange, PitchState.KeeperRange);
        if (x == _keeperX) _keeperV = 0f;
        _keeperX = x;
    }

    // ---------- pozy bramkarza (policzone i sprawdzone na podglądzie geometrii) ----------
    const float KeeperFov = 60f, CrouchDrop = 0.13f, HoldPitch = -26f;
    const float BusyRaise = 0.35f;                     // tyle samo co w Football: powyżej ręce są zajęte vape'em
    const float HoldTime = 0.9f;                       // tak długo Football trzyma piłkę w rękach
    const float ArmSide = 0.46f, ArmFront = 0.55f;     // zasięg rąk od środka klatki: w bok i w górę, do przodu (dalej wypadłyby z kadru)
    const float LowBall = 0.9f, StepRate = 4.6f;       // niżej zagarnia od spodu; kroki na sekundę przy pełnej prędkości
    const float DropGlance = 0.85f;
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
    // Względem środka piłki.
    static readonly Transform3D BallHandR = OnBall(1f), BallHandL = OnBall(-1f);

    // ---------- stan obrazu WF ----------
    Spring _ready, _stretch, _ballHand;                // gotowość, wyciągnięcie do strzału, piłka w rękach
    float _dive, _dip, _bow, _toss, _swing, _sulk, _walk, _sway, _stepPh;
    Vector2 _glance;                                   // dodatek do spojrzenia, _yaw i _pitch zostają gracza
    bool _onPitch;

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
        _ready.Set(0f); _stretch.Set(0f); _ballHand.Set(0f);
        _dive = _dip = _bow = _toss = _swing = _sulk = _walk = _sway = _stepPh = 0f;
        _glance = Vector2.Zero;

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

        // Ręce sięgają tylko wtedy, gdy logika pozwala łapać.
        bool reach = shot && t > 0.10f && _raise <= BusyRaise && _coughT <= 0f;
        _stretch.Step(reach ? 1f : 0f, reach ? 17f : 12f, reach ? 0.72f : 0.95f, dt);
        _dive = MeshKit.Damp(_dive, reach ? Mathf.Clamp((b.Target.X - _keeperX) / PitchState.Reach, -1f, 1f) : 0f, reach ? 9f : 6f, dt);
        _dip = MeshKit.Damp(_dip, reach ? Mathf.Clamp((LowBall - b.Target.Y) / 0.6f, 0f, 1f) : 0f, reach ? 9f : 5f, dt);

        // Obrona: piłka przy piersi, potem wykop z ręki.
        _ballHand.Step(saved && t < HoldTime ? 1f : 0f, saved && t < HoldTime ? 30f : 22f, 0.9f, dt);
        float after = t - HoldTime;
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
        _glance = _glance.Lerp(look, 1f - Mathf.Exp(-9f * dt));

        float go = playing ? _keeperV / KeeperSpeed : 0f;
        _walk = MeshKit.Damp(_walk, Mathf.Abs(go), 10f, dt);
        _sway = MeshKit.Damp(_sway, go, 8f, dt);
        _stepPh = (_stepPh + dt * Mathf.Pi * StepRate * Mathf.Abs(go)) % Mathf.Tau;   // krok co pół obrotu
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
        float ready = _ready.X, hop = Mathf.Abs(Mathf.Sin(_stepPh));
        pose.Pos += KeeperEye(_keeperX) - Layout.PlayerEye;

        // Akcja pod bramką: ugięte kolana i węższy kadr.
        pose.Pos += new Vector3(0f, -CrouchDrop, -0.05f) * ready;
        pose.Fov += KeeperFov - BaseFov - 7f * ready;

        // Krok dostawny
        pose.Pos.Y += (0.030f * hop - 0.012f) * _walk;
        pose.Pitch -= 0.5f * hop * _walk;
        pose.Roll -= 1.7f * _sway;

        // Strzał: tułów idzie za rękami, wzrok odrobinę za piłką.
        pose.Pos += new Vector3(0.24f * _dive, -0.05f * Mathf.Abs(_dive) - 0.34f * _dip, 0f);
        pose.Roll -= 5f * _dive;
        pose.Yaw += _glance.X;
        pose.Pitch += _glance.Y - 6f * _dip;

        // Złapana: pochyla się nad piłką.
        if (_bow > 0.001f)
        {
            pose.Pitch = Mathf.Lerp(pose.Pitch, Mathf.Min(pose.Pitch, HoldPitch), 0.9f * _bow);
            pose.Yaw = Mathf.Lerp(pose.Yaw, Mathf.Clamp(pose.Yaw, -15f, 15f), 0.8f * _bow);
            pose.Pos += new Vector3(0f, -0.15f, 0.10f) * _bow;
        }

        // Wykop i spuszczona głowa po golu
        pose.Pos += new Vector3(0f, 0.02f, -0.06f) * _toss;
        pose.Pitch += 4f * _toss - 15f * _sulk;
        pose.Pos.Y -= 0.05f * _sulk;
        return pose;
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
        if (_stretch.X > 0.001f) hand = Mix(hand, StretchHand(side), _stretch.X);
        if (_ballHand.X > 0.001f)
        {
            var ball = new Transform3D(Basis.Identity, BallHold + new Vector3(_keeperX, 0f, 0f));
            hand = Mix(hand, ball * (right ? BallHandR : BallHandL), Mathf.Min(_ballHand.X, 1f));
        }
        if (_toss > 0.001f) hand = Mix(hand, body * (right ? KeepOpenR : KeepOpenL), _toss);
        return hand;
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
        if (_ballHand.X > 0.3f) hand.Grip(0.26f, 0.26f, 0.30f, 0.20f, 0.9f, 24f, dt);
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
        var hips = new Vector3(Mathf.Lerp(_keeperX, eye.X, 0.5f), eye.Y - 0.72f, eye.Z + 0.07f);
        _trunk.Position = new Vector3(Mathf.Lerp(_keeperX, eye.X, 0.8f), eye.Y - 0.55f, eye.Z + 0.145f);
        _headShade.Position = eye + new Vector3(0f, 0.03f, 0.09f);

        float kick = Smooth(Mathf.Abs(_swing) / 18f), rad = Mathf.DegToRad(_swing);
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? 1f : -1f, ph = _stepPh + (k == 0 ? 0f : Mathf.Pi);
            var hip = hips + new Vector3(0.095f * side, 0f, 0f);
            var foot = new Vector3(
                _keeperX + 0.17f * side - 0.10f * Mathf.Cos(ph) * _sway,
                ankle + 0.07f * Mathf.Max(0f, Mathf.Sin(ph)) * _walk,
                PitchState.KeeperZ - 0.03f);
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

            Bone(_thigh[k], knee, hip);
            Bone(_shin[k], foot, knee);
            _knee[k].Position = knee;
            _boot[k].Transform = new Transform3D(new Basis(Vector3.Right, 0.75f * bend) * new Basis(Vector3.Up, -0.22f * side), foot);
        }
    }

    /// Jak Stretch, ale lampas zostaje po zewnętrznej stronie także w zamachu.
    static void Bone(MeshInstance3D cyl, Vector3 a, Vector3 b)
    {
        var d = b - a;
        float len = Mathf.Max(0.01f, d.Length());
        var y = d / len;
        var x = (Vector3.Right - y * y.X).Normalized();
        cyl.Transform = new Transform3D(new Basis(x, y * len, x.Cross(y)), (a + b) * 0.5f);
    }

    /// Wysokość, na której ląduje upuszczone urządzenie: blat ławki albo murawa.
    static float DropFloor => (G.B.On ? 0f : DeskY) + 0.0105f;

    /// Na WF urządzenie ląduje obok butów trenera, na widoku.
    Vector3 PitchDrop() => new(_keeperX - 0.36f, 0f, PitchState.KeeperZ - 0.98f);
}
