using Godot;
using System;
using System.Collections.Generic;
using S = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

// Obraz i sterowanie Wigilii online. Stan z migawki trafia do G.P i G.S, a rysują go prawdziwe PartyRoom, Tutor, PlayerRig i HUD z gry solo.
public partial class OnlineRoom
{
    // Inni gracze sięgają bliżej niż PlayerRig, więc ich kubeczki i termos stoją o tyle bliżej krzesła.
    static readonly Transform3D ENearer = new(Basis.Identity, new Vector3(0f, 0f, 0.36f));
    // Termos w prawej dłoni modelu: chwyt jak kubeczek w PartyRoom.
    static readonly Basis EGrip = new Basis(Vector3.Up, Vector3.Left, Vector3.Back).Inverse();
    static readonly Vector3 EGripAt = new(0.052f, -0.050f, -0.040f);

    ClassLink? _eLink;
    Node3D? _eRoot, _eThermos;
    MeshInstance3D _eStream = null!;
    readonly PartyProps.RedCup[] _eCups = new PartyProps.RedCup[Seats * PartyState.Slots], _eSent = new PartyProps.RedCup[6];
    readonly MeshInstance3D[] _ePuddle = new MeshInstance3D[Seats];
    Control? _eSigns, _eBar;
    readonly float[] _eRaise = new float[Seats], _eAsked = new float[Seats];
    readonly int[] _eDrank = new int[PartyPlan.Guests], _eQueued = new int[Seats], _eServed = new int[Seats], _eSpilled = new int[Seats];
    CarolEvent? _eCarol;
    float _eFill, _eWait, _eSpeed, _ePointT, _eReplyIn, _eSaidCd;
    bool _ePouring, _eLatch, _eHint, _eOut, _eSpill, _eKnow;
    int _eHolder, _eDone, _eInvite;
    byte _eTalk, _eSay;
    string _eReply = "";

    static Transform3D ENear(int i) => LessonMatch.ERig(i) * ENearer;
    static string EName(int i) => $"ławka {i + 1}";

    void EveBegin(ClassLink link)
    {
        var m = link.Match;
        bool student = !link.Teacher;
        _eLink = link;
        EveBuild();
        _eRoot!.Visible = true;
        var smoke = _game.Smoke;
        smoke.Fans.Clear();
        smoke.Desks.Clear();
        for (int i = 0; i < Seats; i++)
        {
            var (at, yaw) = LessonMatch.EChair(i);
            _pupils[i].Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), at);
            _pupils[i].ResetPose(40 + i);
            _pupils[i].Visible = _vapes[i].Visible = false;
            _mark[i] = m.Class[i].Mark;
            _owed[i] = _coughT[i] = _eRaise[i] = _eAsked[i] = 0f;
            _eServed[i] = m.EServed[i];
            _eSpilled[i] = m.ESpilled[i];
            _eQueued[i] = 0;
            smoke.Desks.Add(LessonMatch.ERig(i) * Layout.PlayerDesk);
        }
        Array.Copy(m.EGuest, _eDrank, _eDrank.Length);
        _game.Player.Transform = student ? LessonMatch.ERig(link.Seat) : Transform3D.Identity;
        _game.Player.Visible = _game.Hud.Visible = student;
        _game.Teacher.Visible = _teacher.Visible = false;
        if (!student) _game.Tutor.Visible = false;              // własnego modelu nie widać z jego oczu
        _tPos = _rPos = student ? m.Pos : LessonMatch.EPost;
        _tYaw = _rYaw = student ? m.Yaw : LessonMatch.EPostYaw;
        _tPitch = -0.2f;
        _rPitch = _bob = _time = _roomSmoke = 0f;
        _cam.Environment = _game.Player.Cam.Environment;
        _cam.Attributes = _game.Player.Cam.Attributes;
        _cam.Position = new Vector3(_tPos.X, LessonMatch.EyeY, _tPos.Y);
        if (!student) _cam.Current = true;
        _look = Vector2.Zero;
        _held = _over = false;
        _calls = m.Calls;
        _eFill = _eWait = _eSpeed = _ePointT = _eReplyIn = _eSaidCd = 0f;
        _ePouring = _eLatch = _eHint = _eOut = _eSpill = _eKnow = false;
        _eHolder = m.EHolder;
        _eDone = m.EDone;
        _eInvite = 0;
        _eTalk = m.ETalkN;
        _eSay = m.ESayN;
        _eCarol = null;
        Array.Fill(G.P.Drank, 99f);
        Array.Clear(G.P.Out);
        G.P.On = true;
        _oral.Visible = false;
        _tag.GetParent<Control>().Visible = true;
        _eSigns!.Visible = true;
        _eBar!.Visible = !student;
        Note(student ? "Trzymaj 1: lejesz  ·  T podaj termos  ·  R poproś  ·  H zagadaj opiekuna  ·  LPM i PPM buch"
            : "WASD chodź  ·  trzymaj LPM: rozmowa albo opłatek  ·  PPM wskaż, gdy widzisz dowód", 9f);
    }

    void EveBuild()
    {
        if (_eRoot != null) return;
        _eRoot = new Node3D { Name = "WigiliaOnline" };
        AddChild(_eRoot);
        for (int i = 0; i < _eCups.Length; i++) _eCups[i] = new PartyProps.RedCup(_eRoot, $"Pusty_{i}");
        for (int i = 0; i < _eSent.Length; i++) _eSent[i] = new PartyProps.RedCup(_eRoot, $"Pelny_{i}");
        var wet = MeshKit.NewMat(new Color(0.75f, 0.85f, 0.92f, 0.38f), 0.03f);
        wet.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        for (int i = 0; i < Seats; i++)
            _ePuddle[i] = MeshKit.Add(_eRoot, new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 0.0016f, RadialSegments = 28 }, wet, Vector3.Zero, null, $"Kaluza_{i}");
        _eThermos = PlayerRig.MakeThermos(_eRoot);
        _eStream = MeshKit.Add(_eRoot, new CylinderMesh { TopRadius = 0.0062f, BottomRadius = 0.0034f, Height = 1f, RadialSegments = 10 }, wet, Vector3.Zero, null, "Struga");
        _eSigns = new Control { Name = "WigiliaZnaki", MouseFilter = Control.MouseFilterEnum.Ignore };
        _eSigns.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hud.AddChild(_eSigns);
        _hud.MoveChild(_eSigns, 0);                              // znaki pod napisami
        _eSigns.Draw += DrawEveSigns;
        _eBar = UiKit.Place(new Control { Name = "WigiliaOplatki", MouseFilter = Control.MouseFilterEnum.Ignore }, 0.5f, 0f, -270, 68, 540, 40);
        _hud.AddChild(_eBar);
        _eBar.Draw += DrawEveBar;
    }

    void EveClear()
    {
        EveCarolOff();
        _eLink = null;
        if (_eRoot != null) _eRoot.Visible = _eSigns!.Visible = _eBar!.Visible = false;
        UiKit.Place(_tag.GetParent<Control>(), 0.5f, 0f, -247, 16, 494, 44);
        UiKit.Place(_hint, 0.5f, 1f, -500, -62, 1000, 40);
        _hint.AutowrapMode = TextServer.AutowrapMode.Off;
        _aim.Modulate = Colors.White;
        for (int i = 0; i < Seats; i++)
        {
            _pupils[i].Visible = _vapes[i].Visible = false;
            _pupils[i].Transform = Transform3D.Identity;         // sala i czytelnia ustawiają już tylko pozycję
            _pupils[i].Pen = _pupils[i].Props = true;
        }
        _game.Player.Transform = Transform3D.Identity;
        _game.Player.Visible = true;
        _game.Smoke.Fans.Clear();
        _game.Smoke.Desks.Clear();
        _game.Table.OnlineOff();
        PartyPlan.Place = Transform3D.Identity;
        G.P.Pouring = false;
        _look = Vector2.Zero;
        _held = false;
    }

    ClassPad EvePad()
    {
        if (_eLink == null) return default;
        if (!_eLink.Teacher)
        {
            var pad = Pad();
            if (G.S.Phase != GamePhase.Playing) return pad;
            if (G.P.Raise > 0.12f) pad.Flags |= LessonMatch.Lifting;
            if (_ePouring) pad.Flags |= LessonMatch.Pouring;
            pad.Trace = _eFill * LessonMatch.BoardSeconds;
            return pad;
        }
        return new ClassPad
        {
            Flags = _held ? LessonMatch.Write : (byte)0, Pos = _tPos,
            Yaw = Mathf.RadToDeg(Mathf.Wrap(_tYaw, -Mathf.Pi, Mathf.Pi)), Pitch = Mathf.RadToDeg(_tPitch),
        };
    }

    Vector3 EveVoice(int seat) => seat >= Seats ? G.S.TeacherHead : LessonMatch.EEye(Mathf.Max(0, seat));

    // ---------- wejście ----------

    bool EveInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured) _look += motion.Relative;
            return true;
        }
        if (e is InputEventKey { PhysicalKeycode: Key.Escape or Key.V or Key.F1 or Key.F2 or Key.F3 or Key.F4 or Key.F5 }) return false;
        if (_eLink is not { } link || link.Match.Over) return true;
        var m = link.Match;
        if (link.Teacher)
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) return true;
            int seat = EveAim(m);
            if (m.ETalkTo >= 0 || m.ETurn > 0f || _held) Note("Najpierw skończ rozmowę: puść LPM.", 2f);
            else if (m.Cooldown > 0f) Note(m.Correct ? "Jeszcze wpisujesz uwagę." : $"Pomyłka. Wskażesz za {m.Cooldown:0.0} s.", 2f);
            else if (seat < 0) Note("Wyceluj w ucznia.", 2f);
            else link.Act(LessonMatch.ActPoint, (byte)seat);
            return true;
        }
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return true;
        int me = link.Seat;
        if (key.PhysicalKeycode is not (Key.T or Key.R or Key.H) || m.EOut[me] > 0f) return true;
        if (key.PhysicalKeycode == Key.T)
        {
            int to = EveMate(m, me);
            if (!m.EHas(me)) Note("Nie masz termosu. R: poproś.", 2f);
            else if (m.Count < 2) Note("Jesteś przy stole sam, termos zostaje u Ciebie.", 2f);
            else if (G.P.Raise > 0.05f) Note("Najpierw odstaw termos.", 2f);
            else if (to < 0) Note("Nikt nie może teraz wziąć termosu.", 2f);
            else link.Act(LessonMatch.ActPass, (byte)to);
        }
        else if (key.PhysicalKeycode == Key.R)
        {
            if (m.EHolder == me) Note("Termos już jest u Ciebie. T: podaj dalej.", 2f);
            else { link.Act(LessonMatch.ActAsk); Note("Prosisz o termos.", 2f); }
        }
        else if (m.ECallCd[me] > 0f) Note($"Zagadasz go znowu za {m.ECallCd[me]:0} s.", 2f);
        else
        {
            link.Act(LessonMatch.ActCall);
            Note(m.Coop ? "Wołasz opiekuna. Schowaj wszystko, reszta ma spokój." : "Prosisz opiekuna o opłatek. Za Ciebie dostanie dwa.", 3.5f);
        }
        return true;
    }

    /// Komu podać: na kogo patrzę, potem kto prosi, a na końcu komu stoi najwięcej kubeczków.
    static int EveMate(LessonMatch m, int me)
    {
        int best = -1;
        float top = float.MinValue;
        for (int i = 0; i < Seats; i++)
        {
            if (i == me || m.Class[i].Peer == 0 || m.EOut[i] > 0f) continue;
            float dot = G.S.CameraForward.Dot((LessonMatch.EEye(i) - G.S.CameraPos).Normalized());
            float v = (dot > 0.94f ? 10f + dot : 0f) + (m.EAsk[i] > 0f ? 5f : 0f);
            foreach (var c in m.ECups[i]) if (c.On) v += 1f;
            if (v > top) { top = v; best = i; }
        }
        return best;
    }

    int EveAim(LessonMatch m)
    {
        var dir = LessonMatch.LookDir(_tYaw, _tPitch);
        int best = -1;
        float min = 0.5f;
        for (int i = 0; i < Seats; i++)
        {
            if (m.Class[i].Peer == 0 || m.EOut[i] > 0f) continue;
            float miss = LessonMatch.EMiss(i, m.Class[i].Has(LessonMatch.Ducked), _cam.Position, dir);
            if (miss < min) { min = miss; best = i; }
        }
        return best;
    }

    // ---------- klatka ----------

    void EveView(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        bool student = !link.Teacher;
        _time += dt;
        _noteT -= dt;
        s.TimeLeft = m.Left;
        if (student) EveSit(link, dt); else EveLead(m, dt);
        EveHost(link, dt);
        EveTable(link, dt);
        EveReact(link, dt);
        EvePupils(link, dt);

        s.Smoke = _roomSmoke;
        if (student) _game.Player.Tick(dt);
        _game.Smoke.Tick(dt);
        _roomSmoke = s.Smoke;
        if (student) EvePour(link, dt);
        _game.Room.Tick(dt);
        _game.Table.OnlineTable(m.ETaken, m.ELent, LessonMatch.EEye(m.EHolder));
        _game.Table.Tick(dt);
        if (student)
        {
            s.Smoke = m.Class[link.Seat].Cloud;
            _game.Hud.Tick(dt);
        }
        EveSound(m, dt);
        EveHud(link);
    }

    /// Stan stołu do G.P: karty Cel i Kubeczki, goście i opiekun czytają go tak samo jak w grze solo.
    void EveSit(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        var i = G.In;
        var g = G.P;
        int me = link.Seat;
        bool busted = m.EOut[me] > 0f;
        bool on = GetWindow().HasFocus() && s.Phase == GamePhase.Playing && !m.Over && !busted;
        i.Look = _look;
        _look = Vector2.Zero;
        i.Inhale = on && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsPhysicalKeyPressed(Key.Space));
        i.Exhale = on && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsPhysicalKeyPressed(Key.E));
        i.Duck = on && (Input.IsPhysicalKeyPressed(Key.Ctrl) || Input.IsPhysicalKeyPressed(Key.S));
        i.Fan = on && Input.IsPhysicalKeyPressed(Key.F);
        bool tube = on && (Input.IsPhysicalKeyPressed(Key.Key1) || Input.IsMouseButtonPressed(MouseButton.Middle));
        i.Tube = tube && m.EHas(me);
        if (tube && !i.Tube && _noteT <= 0f) Note(m.EHolder == me ? "Termos dopiero jedzie do Ciebie." : $"Termos ma {EName(m.EHolder)}. R: poproś.", 1.5f);
        i.WindowPressed = i.PouchPressed = i.Phone = i.JumpPressed = false;
        i.Answer = i.Mark = 0;
        i.Move = 0f;

        g.Want = m.EWant;
        g.Done = m.EDone;
        g.Vape = m.EVape;
        g.SpillAge = m.ESpill[me];
        for (int k = 0; k < g.Queue.Length; k++) g.Queue[k] = m.ECups[me][k];
        g.Queue[0].Fill = _eSpill ? 0f : _eFill;
        s.Goal = 0.5f * m.EVape + 0.5f * Mathf.Min(1f, (float)m.EDone / Mathf.Max(1, m.EWant));
        s.GoalReached = m.EGoal;
        s.Combo = 0;
        var p = m.Class[me];
        if (m.Coop) { s.Gaze = m.EGaze[me]; s.Suspicion = m.ESus[me]; }
        else
        {
            var to = s.CameraPos - s.TeacherHead;
            float dot = LessonMatch.LookDir(m.Yaw, m.Pitch).Dot(to.Normalized());
            s.Gaze = m.ETalkTo >= 0 && m.ETalkTo != LessonMatch.EStudentAt + me ? 0f : Mathf.Clamp((dot - 0.75f) / 0.17f, 0f, 1f);
            bool dirty = s.VapeRaise > 0.4f && s.Duck < 0.5f || s.Exhaling || g.Raise > 0.12f || p.Cloud > LessonMatch.CloudSeen;
            s.Suspicion = MeshKit.Damp(s.Suspicion, s.Gaze > 0.5f && dirty ? 0.9f : 0.5f * s.Gaze * p.Cloud, 4f, dt);
        }
        s.Watch = s.Gaze;
        if (busted && !_eOut) Note($"Wpadka! Ręce na stole przez {LessonMatch.EOutTime:0} s. Termos przejmuje sąsiad.", 5f);
        if (!busted && _eOut && !m.Over) Note("Wracasz do gry.", 2.5f);
        _eOut = busted;
    }

    /// Lanie jak w Party.TickCups. Poziom liczy klient, bo kreski pilnuje się okiem, a gospodarz go sprawdza i zalicza.
    void EvePour(ClassLink link, float dt)
    {
        var m = link.Match;
        var g = G.P;
        int me = link.Seat;
        var cup = m.ECups[me][0];
        if (m.EServed[me] != _eServed[me]) { _eServed[me] = m.EServed[me]; _eFill = _eWait = 0f; _eLatch = true; }
        if (m.ESpilled[me] != _eSpilled[me]) { _eSpilled[me] = m.ESpilled[me]; _eFill = _eWait = 0f; _eSpill = false; _eLatch = true; }
        if (!G.In.Tube && !_eSpill) _eLatch = false;
        _ePouring = g.Raise > 0.92f && G.In.Tube && !_eLatch && !_eSpill && cup.On && cup.T >= 0.99f && !m.Over;
        if (!m.EHas(me) || !cup.On || m.EOut[me] > 0f)
        {
            _eFill = cup.On ? cup.Fill : 0f;
            _eWait = 0f;
            _ePouring = _eSpill = false;
        }
        else if (_ePouring)
        {
            _eFill = Mathf.Min(1f, _eFill + LessonMatch.EFlow * dt);
            _eWait = 0f;
            if (_eFill >= 1f)
            {
                // Pełny kubeczek zostaje w padzie, aż gospodarz potwierdzi rozlanie.
                _eSpill = _eLatch = true;
            }
        }
        else if (_eSpill || _eFill >= PartyState.Low)
        {
            if ((_eWait += dt) > 1.5f) { _eFill = cup.Fill; _eWait = 0f; _eSpill = false; }      // zgubiony pakiet: prawdę zna gospodarz
        }
        else if (_eFill > 0f && g.Raise < 0.92f && !_eHint) { _eHint = true; Bus.RaiseToast("Niedolane. Dolej do kreski."); }
        g.Pouring = _ePouring;
        g.Queue[0].Fill = _eSpill ? 0f : _eFill;
        _game.Player.ThermosHere = m.EHas(me);
    }

    void EveLead(LessonMatch m, float dt)
    {
        var s = G.S;
        bool on = GetWindow().HasFocus() && !m.Over;
        var look = on ? _look : Vector2.Zero;
        _look = Vector2.Zero;
        var before = _tPos;
        _held = on && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsPhysicalKeyPressed(Key.E));
        if (m.ETalkTo >= 0)
        {
            // Rozmówca zasługuje na wzrok: reszty stołu wtedy nie widać.
            if (m.ETalkTo == LessonMatch.ECarolAt) _tPitch = MeshKit.Damp(_tPitch, 0.35f, 5f, dt);
            else
            {
                var to = (m.ETalkTo >= LessonMatch.EStudentAt ? LessonMatch.EEye(m.ETalkTo - LessonMatch.EStudentAt) : PartyPlan.Seats[m.ETalkTo].Pos + new Vector3(0f, 1.2f, 0f)) - _cam.Position;
                _tYaw = Turned(_tYaw, Mathf.Atan2(-to.X, -to.Z), 5f * dt);
                _tPitch = MeshKit.Damp(_tPitch, Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()), 7f, dt);
            }
        }
        else
        {
            float sens = Mathf.DegToRad(_game.Player.MouseSensitivity);
            _tYaw = Mathf.Wrap(_tYaw - look.X * sens, -Mathf.Pi, Mathf.Pi);
            _tPitch = Mathf.Clamp(_tPitch - look.Y * sens, -1.2f, 1.2f);
            if (on)
            {
                float ahead = (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down) ? 1f : 0f);
                float aside = (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1f : 0f);
                var move = new Vector2(-Mathf.Sin(_tYaw), -Mathf.Cos(_tYaw)) * ahead + new Vector2(Mathf.Cos(_tYaw), -Mathf.Sin(_tYaw)) * aside;
                if (move.LengthSquared() > 1f) move = move.Normalized();
                _tPos = LessonMatch.EWalk(_tPos + move * LessonMatch.Speed * dt);
            }
        }
        float pace = _tPos.DistanceTo(before) / Mathf.Max(dt, 1e-4f) / LessonMatch.Speed;
        _bob = (_bob + pace * dt * 9.5f) % Mathf.Tau;
        _cam.Position = new Vector3(_tPos.X, MeshKit.Damp(_cam.Position.Y, LessonMatch.EyeY + 0.018f * Mathf.Min(1f, pace) * Mathf.Sin(_bob * 2f), 14f, dt), _tPos.Y);
        _cam.Rotation = new Vector3(_tPitch, _tYaw, 0f);
        s.CameraPos = _cam.Position;
        s.CameraForward = LessonMatch.LookDir(_tYaw, _tPitch);
        s.MouthPos = _cam.Position + new Vector3(0f, -0.12f, 0f);
        s.Gaze = s.Watch = s.Suspicion = 0f;
        var g = G.P;
        g.Want = m.EWant;
        g.Done = m.EDone;
        g.Vape = g.Raise = 0f;
        g.Pouring = false;
    }

    /// Opiekun: prawdziwy model z gry solo, sterowany stanem z migawki, tak samo dla gracza i dla AI.
    void EveHost(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        var g = G.P;
        var before = _rPos;
        if (link.Teacher) { _rPos = _tPos; _rYaw = _tYaw; }
        else
        {
            float k = 1f - Mathf.Exp(-14f * dt);
            _rPos = _rPos.DistanceTo(m.Pos) > 2.5f ? m.Pos : _rPos.Lerp(m.Pos, k);
            _rYaw = Mathf.LerpAngle(_rYaw, m.Yaw, k);
        }
        _eSpeed = MeshKit.Damp(_eSpeed, _rPos.DistanceTo(before) / Mathf.Max(dt, 1e-4f), 8f, dt);
        _ePointT = Mathf.Max(0f, _ePointT - dt);
        var task = m.Over ? PartyTask.Rest : _ePointT > 0f ? PartyTask.Mind : m.ETask;
        if (task != g.Task) g.Time = 0f;
        g.Task = task;
        g.Time += dt;
        g.Length = task == PartyTask.Tell ? G.Level.TellTime : G.Level.TurnTime;
        g.Yaw = _rYaw;
        g.Sight = m.Coop ? Mathf.LerpAngle(g.Sight, m.ESight, 1f - Mathf.Exp(-14f * dt)) : _rYaw;
        g.Spot = m.ESpot;
        if (m.LastCall >= 0) g.Target = LessonMatch.EEye(m.LastCall);
        var state = task switch
        {
            PartyTask.Tell => TeacherState.Pausing, PartyTask.Turn => TeacherState.Turning, PartyTask.Look => TeacherState.Scanning, PartyTask.Stroll => TeacherState.Walking,
            PartyTask.Visit or PartyTask.Share => TeacherState.Investigating, PartyTask.Mind or PartyTask.Carol => TeacherState.Distracted, PartyTask.Rest => TeacherState.TurningBack,
            _ => TeacherState.Writing,
        };
        if (state != s.Teacher) { var old = s.Teacher; s.Teacher = state; Bus.RaiseTeacher(old, state); }
        s.TeacherPos = new Vector3(_rPos.X, 0f, _rPos.Y);
        s.TeacherHead = s.TeacherPos + new Vector3(0f, 1.68f, 0f);
        if (link.Teacher) return;

        // Tutor patrzy w G.S.CameraPos i mruży oczy na gesty gracza z gry solo. Tu patrzy na tego, na kogo naprawdę patrzy.
        var cam = s.CameraPos;
        float vape = s.VapeRaise, smoke = s.Smoke, raise = g.Raise;
        int at = m.EFocus;
        bool human = !m.Coop && task != PartyTask.Share;
        if (at != link.Seat || human)
        {
            var p = m.Class[at];
            s.CameraPos = human ? s.TeacherHead + LessonMatch.LookDir(_rYaw, m.Pitch) * 2.4f : LessonMatch.EEye(at);
            s.VapeRaise = !human && p.Has(LessonMatch.Raised) ? 1f : 0f;
            g.Raise = !human && m.ELifted(at) ? 1f : 0f;
            s.Smoke = 0f;
        }
        else s.Smoke = m.Class[at].Cloud;
        _game.Tutor.Tick(dt);
        s.CameraPos = cam; s.VapeRaise = vape; s.Smoke = smoke; g.Raise = raise;
    }

    /// Kubeczki, kałuże i jedyny termos.
    void EveTable(ClassLink link, float dt)
    {
        var m = link.Match;
        var g = G.P;
        int me = link.Teacher ? -1 : link.Seat;
        Transform3D Rig(int i) => i == me ? LessonMatch.ERig(i) : ENear(i);
        for (int i = 0; i < Seats; i++)
        {
            for (int j = 0; j < PartyState.Slots; j++)
            {
                var c = m.ECups[i][j];
                var cup = _eCups[i * PartyState.Slots + j];
                cup.Root.Visible = c.On;
                if (!c.On) continue;
                cup.Root.Position = PartyPlan.Slide(PartyPlan.GuestCup(c.Who), Rig(i) * PartyPlan.CupAt[j], c.T);
                cup.Level = i == me && j == 0 ? _eSpill ? 0f : _eFill : c.Fill;
            }
            float age = m.ESpill[i], wet = Mathf.Clamp(age / 0.35f, 0f, 1f) * (1f - Mathf.Clamp((age - 7f) / 5f, 0f, 1f));
            _ePuddle[i].Visible = m.Class[i].Peer != 0 && age < 12f;
            _ePuddle[i].Position = Rig(i) * (PartyPlan.CupAt[0] + new Vector3(0.03f, 0.0014f, 0.03f));
            _ePuddle[i].Scale = new Vector3(0.02f + 0.125f * wet, 1f, 0.02f + 0.085f * wet);
            float to = m.ELifted(i) ? m.EPours(i) ? 1f : 0.80f : 0f;
            _eRaise[i] = Mathf.MoveToward(_eRaise[i], to, dt / (to > _eRaise[i] ? 0.42f : 0.30f));
        }
        for (int k = 0; k < _eSent.Length; k++)
        {
            var c = m.ESent[k];
            _eSent[k].Root.Visible = c.On;
            if (!c.On) continue;
            _eSent[k].Root.Position = PartyPlan.Slide(Rig(c.Seat) * PartyPlan.CupAt[0], PartyPlan.GuestCup(c.Who), c.T);
            _eSent[k].Level = 0.82f;
        }
        int h = m.EHolder;
        var thermos = _eThermos!;
        thermos.Visible = !(h == me && m.EHas(h));
        _eStream.Visible = false;
        if (!thermos.Visible) return;
        if (m.EPassT < 1f)
        {
            Transform3D a = Rig(m.EFrom) * PlayerRig.ThermosAt(0f), b = Rig(h) * PlayerRig.ThermosAt(0f);
            thermos.Transform = new Transform3D(b.Basis, PartyPlan.Slide(a.Origin, b.Origin, m.EPassT));
            return;
        }
        thermos.Transform = Rig(h) * PlayerRig.ThermosAt(_eRaise[h]);
        if (!m.EPours(h) || _eRaise[h] < 0.92f) return;
        var spout = thermos.Transform * new Vector3(0f, 0.252f, 0f);
        float level = PartyPlan.TopY + 0.010f + (PartyPlan.CupH - 0.016f) * m.ECups[h][0].Fill, high = Mathf.Max(0.01f, spout.Y - level);
        _eStream.Visible = true;
        _eStream.Position = spout + Vector3.Down * 0.5f * high;
        _eStream.Scale = new Vector3(1f, high, 1f);
    }

    /// Dźwięk ma jeden termos i jedno miejsce kubeczka, więc na czas Sound.Tick G.P dostaje stan tego, kto właśnie leje.
    void EveSound(LessonMatch m, float dt)
    {
        var g = G.P;
        var cup = g.Queue[0];
        bool pouring = g.Pouring;
        float raise = g.Raise;
        int h = m.EHolder, me = _eLink!.Teacher ? -1 : _eLink.Seat;
        PartyPlan.Place = LessonMatch.ERig(g.Task == PartyTask.Share && !m.EPours(h) ? m.EFocus : h);
        if (h != me)
        {
            g.Queue[0] = m.ECups[h][0];
            g.Pouring = m.EPours(h);
            g.Raise = _eRaise[h];
        }
        _game.Sound.Tick(dt);
        g.Queue[0] = cup;
        g.Pouring = pouring;
        g.Raise = raise;
    }

    // ---------- reakcje ----------

    void EveReact(ClassLink link, float dt)
    {
        var m = link.Match;
        var g = G.P;
        bool teacher = link.Teacher;
        int me = teacher ? -1 : link.Seat;
        _eSaidCd -= dt;
        for (int i = 0; i < g.Drank.Length; i++)
        {
            g.Drank[i] += dt;
            g.Cups[i] = m.EGuest[i];
            if (m.EGuest[i] == _eDrank[i]) continue;
            _eDrank[i] = m.EGuest[i];
            g.Drank[i] = 0f;
            bool blond = i == PartyPlan.Blond && m.EGuest[i] >= 2;
            if (_eSaidCd > 0f || !blond && !G.Chance(0.5f)) continue;
            _eSaidCd = 5f;
            Bus.RaiseStudentSaid(blond ? Party.BlondLines[(m.EGuest[i] - 2) % Party.BlondLines.Length] : Party.ThanksLines[m.EDone % Party.ThanksLines.Length]);
        }
        for (int i = 0; i < Seats; i++)
        {
            int n = 0;
            foreach (var c in m.ECups[i]) if (c.On) n++;
            if (n > _eQueued[i] && _eKnow)
            {
                PartyPlan.Place = LessonMatch.ERig(i);
                var mine = (Cup[])g.Queue.Clone();
                if (i != me) for (int j = 0; j < g.Queue.Length; j++) g.Queue[j] = m.ECups[i][j];
                Bus.RaiseCupPassed(false);
                Array.Copy(mine, g.Queue, mine.Length);
                if (_eSaidCd <= 0f && G.Chance(0.45f)) { _eSaidCd = 7f; Bus.RaiseStudentSaid(Party.OrderLines[G.Rng.Next(Party.OrderLines.Length)]); }
            }
            _eQueued[i] = n;
            if (i != me && m.EServed[i] != _eServed[i]) _eServed[i] = m.EServed[i];
            if (m.ESpilled[i] != _eSpilled[i])
            {
                PartyPlan.Place = LessonMatch.ERig(i);
                Bus.RaiseCupSpilled();
                if (i == me) Bus.RaiseToast("Rozlane! Puszczaj przy kresce.");
                else _eSpilled[i] = m.ESpilled[i];            // własne rozlanie odhacza EvePour
            }
            // prośby o termos widać i słychać tylko wśród uczniów
            bool asks = !teacher && m.EAsk[i] > 0f;
            if (asks && _eAsked[i] <= 0f && i != me) Note(m.EHolder == me ? $"{Up(EName(i))} prosi o termos. T: podaj." : $"{Up(EName(i))} prosi o termos.", 3f);
            _eAsked[i] = asks ? 1f : 0f;
        }
        int line = 0;
        foreach (var n in m.ELine) line += n;
        if (m.EDone != _eDone)
        {
            int seat = m.EHolder, who = -1;
            float min = 2f;
            foreach (var c in m.ESent) if (c.On && c.T < min) { min = c.T; who = c.Who; seat = c.Seat; }
            _eDone = m.EDone;
            PartyPlan.Place = LessonMatch.ERig(seat);
            Array.Clear(g.Out);
            if (who >= 0) g.Out[0] = new Cup { On = true, Who = who };
            bool exact = line > g.Perfect;
            g.Perfect = line;
            Bus.RaiseCupPassed(true);
            Array.Clear(g.Out);
            if (seat == me) Bus.RaiseToast(m.EDone == m.EWant && m.EVape < 1f ? "Wszyscy mają. Został jeszcze vape." : exact ? "Równo do kreski!" : "Podane.");
        }
        _eKnow = true;
        if (m.EHolder != _eHolder)
        {
            _eHolder = m.EHolder;
            if (_eHolder == me) Note("Termos u Ciebie. Trzymaj 1 i puść przy kresce.", 3f);
        }
        if (teacher)
        {
            int inv = 0;
            for (int i = 0; i < Seats; i++) if (m.EInvite[i] > 0f) inv |= 1 << i;
            for (int i = 0; i < Seats; i++) if (((inv & ~_eInvite) >> i & 1) != 0) Note($"{Up(EName(i))} prosi o opłatek: za tę wizytę liczą się dwa.", 4f);
            _eInvite = inv;
        }
        EveLines(m, teacher, dt);
        EveCarolView(m);

        if (m.Calls != _calls)
        {
            _calls = m.Calls;
            _ePointT = 1.6f;
            bool mine = m.LastCall == me;
            var lines = G.Level.CaughtLines;
            Bus.RaiseTeacherSaid(m.Correct ? lines[_calls % lines.Length] : "Przepraszam. Wyglądało podejrzanie.");
            string who = Up(EName(Mathf.Max(0, m.LastCall)));
            if (m.Correct) { if (!mine) Note(teacher ? $"{who} wpada! Zapas upomnień klasy: {m.ELives}." : $"{who} wpada. Zapas upomnień: {m.ELives}.", 3.5f); }
            else Note(teacher ? "Pomyłka. Tracisz opłatek i chwilę." : mine ? "Wskazał Ciebie, ale nic nie miał. Uff." : "Pomylił się. Macie chwilę spokoju.", 3.5f);
        }
        if (!m.Over || _over) return;
        _over = true;
        Note(m.End == LessonMatch.Ending.Passed ? "Wszyscy mają w kubeczkach. Wygrywają uczniowie!" : m.TeacherWon ? "Koniec. Wygrywa opiekun roku!" : "Koniec. Wygrywają uczniowie!", 6f);
        if (!teacher && G.S.Phase == GamePhase.Playing) Phase(m.TeacherWon ? GamePhase.TimeUp : GamePhase.Won);
    }

    static string Up(string s) => char.ToUpper(s[0]) + s[1..];

    /// Rozmowy opiekuna z gośćmi i jego kwestie. Człowiek odpowiada własnym głosem, więc dostaje tylko pytanie gościa.
    void EveLines(LessonMatch m, bool teacher, float dt)
    {
        if (_eReplyIn > 0f && (_eReplyIn -= dt) <= 0f && m.ETask == PartyTask.Chat) Bus.RaiseTeacherSaid(_eReply);
        var cfg = G.Level;
        if (m.ETalkN != _eTalk)
        {
            _eTalk = m.ETalkN;
            var (ask, reply) = cfg.Talks[m.ETalkId % cfg.Talks.Length];
            _eSaidCd = Mathf.Max(_eSaidCd, 5f);
            Bus.RaiseStudentSaid(ask);
            if (m.Coop) { _eReply = reply; _eReplyIn = Mathf.Max(2.1f, Voices.Length(Voices.Student(ask)) + 0.35f); }
        }
        if (m.ESayN == _eSay) return;
        _eSay = m.ESayN;
        int id = m.ESayId & 31;
        var kind = (LessonMatch.ELines)(m.ESayId >> 5);
        if (kind == LessonMatch.ELines.Visit)
        {
            Bus.RaiseTeacherSaid("Jeszcze opłatek. Już idę.");
            if (!teacher) Note(m.EFocus == _eLink!.Seat ? "Opiekun idzie do Ciebie z opłatkiem. Schowaj wszystko!" : $"Opiekun idzie z opłatkiem: {EName(m.EFocus)}.", 3.5f);
            return;
        }
        var set = kind switch { LessonMatch.ELines.Share => Party.ShareLines, LessonMatch.ELines.Suspect when cfg.SuspectLines.Length > 0 => cfg.SuspectLines, _ => cfg.ScanLines };
        if (set.Length > 0) Bus.RaiseTeacherSaid(set[id % set.Length]);
    }

    /// Kolęda używa zdarzenia z gry solo: ta sama zapowiedź, melodia i kartka na górze ekranu.
    void EveCarolView(LessonMatch m)
    {
        bool soon = m.ECarolIn > 0f, on = m.ECarol > 0f;
        if (!soon && !on || m.Over) { EveCarolOff(); return; }
        if (_eCarol == null)
        {
            _eCarol = new CarolEvent();
            G.Event = _eCarol;
            G.EventWarn = Mathf.Max(0.01f, m.ECarolIn);
            Bus.RaiseEventWarned(_eCarol);
        }
        bool was = G.EventWarn > 0f;
        G.EventWarn = on ? 0f : m.ECarolIn;
        G.EventLeft = m.ECarol;
        if (on && was) Bus.RaiseEventStarted(_eCarol);
    }

    void EveCarolOff()
    {
        if (_eCarol == null) return;
        var e = _eCarol;
        _eCarol = null;
        G.Event = null;
        G.EventWarn = G.EventLeft = 0f;
        Bus.RaiseEventEnded(e);
    }

    // ---------- inni uczniowie ----------

    void EvePupils(ClassLink link, float dt)
    {
        var m = link.Match;
        var smoke = _game.Smoke;
        smoke.Fans.Clear();
        for (int i = 0; i < Seats; i++)
        {
            var p = m.Class[i];
            var model = _pupils[i];
            byte fresh = (byte)(p.Mark - _mark[i]);
            _mark[i] = p.Mark;
            bool shown = p.Peer != 0 && i != link.Seat;
            model.Visible = shown;
            if (!shown) { _vapes[i].Visible = false; _owed[i] = 0f; continue; }

            bool raised = p.Has(LessonMatch.Raised), duck = p.Has(LessonMatch.Ducked), fan = p.Has(LessonMatch.Fanning);
            bool cough = p.Has(LessonMatch.Coughing), busted = m.EOut[i] > 0f, pours = m.EHas(i) && _eRaise[i] > 0.02f;
            _coughT[i] = cough ? _coughT[i] + dt : 0f;
            var seat = model.Transform;
            model.Neutral();
            model.Pen = model.Props = false;
            model.Omega = 13f;
            model.Zeta = 0.8f;
            Face(model, Mathf.RadToDeg(Mathf.Wrap(Mathf.DegToRad(-p.Yaw - LessonMatch.EChair(i).Yaw), -Mathf.Pi, Mathf.Pi)), Mathf.Clamp(-p.Pitch, -30f, 45f));
            if (busted)
            {
                Face(model, 0f, 30f);                              // siedzi skruszony z rękami na stole
                model.Put(S.Lean, 14f);
                model.Face(-0.6f, 0.1f, 0.2f);
            }
            else if (cough)
            {
                float hit = Mathf.Exp(-7f * Mathf.PosMod(_coughT[i], 0.34f));
                model.Put(S.Lean, 13f);
                model.Put(S.LookPitch, 22f);
                model.AddLean = 7f * hit;
                model.HandR(model.HeadPoint(new Vector3(0.045f, -0.125f, -0.165f)), new Vector3(52f, model.Now(S.LookYaw) + 58f, 0f), 1f);
            }
            else if (pours)
            {
                var t = seat.AffineInverse() * _eThermos!.Transform;
                var b = t.Basis.Orthonormalized() * EGrip;
                var e = b.GetEuler();
                model.Put(S.Lean, 20f);
                model.HandR(t * new Vector3(0f, 0.07f, 0f) - b * EGripAt, new Vector3(Mathf.RadToDeg(e.X), Mathf.RadToDeg(e.Y), Mathf.RadToDeg(e.Z)), 0.6f);
            }
            else
            {
                if (duck) { model.Put(S.Lean, 58f); model.Put(S.Sink, 0.12f); model.Put(S.LookPitch, 30f); }
                if (raised)
                {
                    if (!duck) model.Put(S.Lean, 14f);
                    model.HandR(model.HeadPoint(new Vector3(0.03f, -0.075f, -0.215f)), new Vector3(58f, 10f, 0f), 0.85f);
                }
                else if (p.Has(LessonMatch.Exhaling)) model.Face(0f, 0.45f, 0.3f, 0f, 0.8f);
                if (fan)
                {
                    float wave = Mathf.Sin(_time * 20f);
                    model.Notebook = StudentModel.Book.Held;
                    model.HandL(new Vector3(-0.12f + 0.10f * wave, duck ? 0.66f : 1.08f, -0.34f), new Vector3(-55f, 12f * wave, 0f), 0.6f);
                }
                else if (!link.Teacher && m.EAsk[i] > 0f || m.EInvite[i] > 0f)      // ręka w górze: woła
                    model.HandL(new Vector3(-0.24f, 1.42f + 0.03f * Mathf.Sin(_time * 9f), -0.22f), new Vector3(75f, 0f, 0f), 0.1f);
            }
            model.Animate(dt);

            var hand = seat * new Vector3(model.Now(S.RX), model.Now(S.RY), model.Now(S.RZ));
            var mouth = seat * (model.HeadCenter + new Vector3(0f, -0.055f, -0.13f).Rotated(Vector3.Up, Mathf.DegToRad(model.Now(S.LookYaw))));
            var vape = _vapes[i];
            vape.Visible = raised && !cough && !busted && !pours;
            if (vape.Visible)
            {
                var to = (mouth - hand).Normalized();
                vape.Position = hand.Lerp(mouth, 0.35f);
                if (to.LengthSquared() > 0.5f && Mathf.Abs(to.Y) < 0.98f) vape.LookAt(vape.GlobalPosition - to, Vector3.Up);
            }
            _owed[i] += fresh / 200f;
            if (_owed[i] > 0f)
            {
                float part = _owed[i] < 0.004f ? _owed[i] : Mathf.Min(_owed[i], 1.5f * dt);
                _owed[i] -= part;
                var dir = LessonMatch.PupilDir(p.Yaw, p.Pitch);
                Bus.RaiseSmoke(part, mouth + dir * 0.08f, dir, duck);
            }
            if (fan && !busted) smoke.Fans.Add(mouth);
        }
    }

    // ---------- HUD ----------

    void EveHud(ClassLink link)
    {
        var m = link.Match;
        bool teacher = link.Teacher;
        int left = Mathf.CeilToInt(m.Left);
        string time = $"{left / 60}:{left % 60:00}";
        _note.GetParent<Control>().Visible = _noteT > 0f;
        _hint.Visible = !m.Over;
        _aim.Visible = teacher && !m.Over && m.ETalkTo < 0;
        _eSigns!.QueueRedraw();
        _eBar!.QueueRedraw();
        if (!teacher)
        {
            int me = link.Seat;
            string holder = m.EHolder == me ? "u Ciebie" : EName(m.EHolder);
            _tag.Text = $"Termos: {holder}   ·   Kubeczki {m.EDone}/{m.EWant}   ·   Buchy {Mathf.RoundToInt(m.EVape * 100f)}%   ·   Upomnienia {m.ELives}";
            bool cups = m.ECups[me][0].On;
            _hint.Text = m.EOut[me] > 0f ? $"Ręce na stole jeszcze {Mathf.CeilToInt(m.EOut[me])} s"
                : m.ECarol > 0f ? m.Coop || m.ETalkTo == LessonMatch.ECarolAt ? "Dyryguje z zamkniętymi oczami. Teraz!" : "Kolęda! Opiekun może dyrygować albo pilnować."
                : m.EGoal ? "Cel zrobiony. Pozbądź się dymu i odstaw termos."
                : m.EDone >= m.EWant ? "Kubeczki gotowe. Zostały buchy: LPM wdech, PPM wydech."
                : m.EHolder == me ? cups ? "1  trzymaj i puść przy kresce" + (m.Count > 1 ? "\nT  podaj termos" : "") : m.Count > 1 ? "Nikt Ci nie podaje. T: podaj termos temu, komu stoją kubeczki." : "Zaraz ktoś poda kubeczek. Pora na bucha."
                : cups ? "Masz kubeczek, ale nie termos. R: poproś." : m.EVape >= 0.999f ? "H  zagadaj opiekuna, gdy inni leją" : "LPM wdech, PPM wydech\nH  zagadaj opiekuna";
            return;
        }
        _tag.Text = $"{time}   ·   Opłatki {m.EWafers}/{m.EQuota}   ·   Upomnienia {m.ELives}   ·   Kubeczki {m.EDone}/{m.EWant}";
        int who = m.EPartner(_tPos, _tYaw);
        _hint.Text = m.ETalkTo == LessonMatch.ECarolAt ? "Dyrygujesz. Puść LPM, żeby otworzyć oczy"
            : m.ETalkTo >= 0 ? "Rozmawiasz. Puść LPM, żeby się odwrócić"
            : m.Cooldown > 0f ? $"{(m.Correct ? "Wpisujesz uwagę" : "Pomyłka")}. Jeszcze {m.Cooldown:0.0} s"
            : who == LessonMatch.ECarolAt ? "Trzymaj LPM: dyryguj kolędą za dwa opłatki      PPM  wskaż"
            : who >= LessonMatch.EStudentAt ? $"Trzymaj LPM: opłatek, {EName(who - LessonMatch.EStudentAt)}      PPM  wskaż"
            : who >= 0 ? "Trzymaj LPM: porozmawiaj i podziel się opłatkiem      PPM  wskaż"
            : m.EWafers >= m.EQuota ? "Opłatki rozdane. Pilnuj stołu do dzwonka      PPM  wskaż"
            : "WASD  chodź do gości z opłatkiem nad głową      PPM  wskaż, gdy widzisz dowód";
        _aim.Modulate = EveAim(m) >= 0 ? UiKit.Note : Colors.White;
    }

    /// Znaki nad głowami: u uczniów termos i prośby, u opiekuna goście, z którymi może porozmawiać.
    void DrawEveSigns()
    {
        if (_eLink is not { } link || link.Match.Over) return;
        var m = link.Match;
        var c = _eSigns!;
        var cam = link.Teacher ? _cam : _game.Player.Cam;
        void Sign(Vector3 at, string text, Color ink)
        {
            if (!cam.IsInsideTree() || cam.IsPositionBehind(at)) return;
            var p = cam.UnprojectPosition(at);
            float w = UiKit.PlainBold.GetStringSize(text, HorizontalAlignment.Left, -1f, 16).X + 16f;
            var box = new Rect2(p.X - w * 0.5f, p.Y - 14f, w, 24f);
            if (_vPanel != null && _vPanel.GetRect().Grow(4f).Intersects(box)) p.Y = _vPanel.GetRect().Position.Y - 16f;       // panel głosu ma pierwszeństwo
            c.DrawRect(new Rect2(p.X - w * 0.5f, p.Y - 14f, w, 24f), new Color(UiKit.Paper, 0.85f));
            c.DrawString(UiKit.PlainBold, new Vector2(p.X - w * 0.5f + 8f, p.Y + 4f), text, HorizontalAlignment.Left, -1f, 16, ink);
        }
        for (int i = 0; i < Seats; i++)
        {
            if (m.Class[i].Peer == 0 || i == link.Seat) continue;
            var at = LessonMatch.EEye(i) + new Vector3(0f, 0.34f, 0f);
            if (link.Teacher)
            {
                if (m.EInvite[i] > 0f) Sign(at, "opłatek ×2", UiKit.GreenPen);
                else if (m.EOut[i] <= 0f && m.EShareWait[i] <= 0f) Sign(at, "opłatek", UiKit.InkSoft);
                continue;
            }
            int n = 0;
            foreach (var cup in m.ECups[i]) if (cup.On) n++;
            string text = $"{i + 1}" + (m.EOut[i] > 0f ? "  wpadka" : m.EAsk[i] > 0f ? "  prosi o termos" : m.EHolder == i ? "  termos" : "") + (n > 0 ? $"  kubeczki: {n}" : "");
            Sign(at, text, m.EAsk[i] > 0f || m.EOut[i] > 0f ? UiKit.RedPen : UiKit.Ink);
        }
        if (!link.Teacher) return;
        int taken = m.ETaken;
        foreach (var (_, guest) in PartyPlan.Spots)
            if ((taken >> guest & 1) == 0 && m.EGuestWait[guest] <= 0f) Sign(PartyPlan.Seats[guest].Pos + new Vector3(0f, 1.62f, 0f), "opłatek", UiKit.InkSoft);
        // dyryguje z zamkniętymi oczami
        if (m.ETalkTo == LessonMatch.ECarolAt) c.DrawRect(new Rect2(Vector2.Zero, c.Size), new Color(0.05f, 0.03f, 0.02f, 0.93f));
    }

    void DrawEveBar()
    {
        if (_eLink is not { } link) return;
        var m = link.Match;
        var bar = _eBar!;
        var size = bar.Size;
        bar.DrawRect(new Rect2(0f, 10f, size.X, 20f), new Color(UiKit.Paper, 0.88f));
        bar.DrawRect(new Rect2(0f, 10f, size.X * Mathf.Clamp((float)m.EWafers / Mathf.Max(1, m.EQuota), 0f, 1f), 20f), new Color(UiKit.GreenPen, 0.45f));
        if (m.ETalkTo >= 0) bar.DrawRect(new Rect2(0f, 32f, size.X * m.ETalk, 5f), UiKit.RedPen);
        bar.DrawRect(new Rect2(0f, 10f, size.X, 20f), UiKit.Ink, false, 2f);
        bar.DrawString(UiKit.PlainBold, new Vector2(8f, 26f), "OPŁATKI", HorizontalAlignment.Left, -1f, 14, UiKit.Ink);
    }
}
