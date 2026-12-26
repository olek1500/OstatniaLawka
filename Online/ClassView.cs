using Godot;
using System;
using System.Collections.Generic;
using S = OstatniaLawka.StudentModel.Ch;
using T = OstatniaLawka.TeacherModel.Ch;

namespace OstatniaLawka;

// Runda w sali z gry solo. Lokalny student siedzi w prawdziwym PlayerRig przesuniętym do swojej ławki,
// pozostałych graczy grają te same modele co statystów, a dym wszystkich leci przez jeden SmokeSystem.
public partial class OnlineRoom
{
    const int Seats = LessonMatch.Seats;

    readonly Camera3D _cam = new() { Fov = 68f, Near = 0.05f, Far = 80f };
    TeacherModel _teacher = new();
    readonly StudentModel[] _pupils = new StudentModel[Seats];
    readonly Node3D[] _vapes = new Node3D[Seats];
    readonly byte[] _mark = new byte[Seats];
    readonly float[] _owed = new float[Seats], _coughT = new float[Seats];

    Vector2 _look;                              // ruch myszy od poprzedniej klatki
    // prowadzący sterowany lokalnie
    Vector2 _tPos = LessonMatch.Spawn;
    float _tYaw = Mathf.Pi, _tPitch, _turn, _bob;
    bool _held;
    // prowadzący widziany przez innych: wygładzona migawka
    Vector2 _rPos = LessonMatch.Spawn;
    float _rYaw = Mathf.Pi, _rPitch, _gait, _walkAmt, _point;
    byte _calls, _said;
    bool _over;
    float _time, _roomSmoke;

    void BuildClass()
    {
        AddChild(_cam);
        AddChild(_teacher);
        _teacher.Construct(Levels.All[0].Look);
        _teacher.Settle();
        _teacher.Visible = false;

        var c = Palette.Clothes;
        var h = Palette.Hair;
        var k = Palette.Skin;
        var looks = new StudentLook[]
        {
            new() { Style = StudentHair.Curly, Cut = StudentTop.Hoodie, Skin = k[1], Hair = h[2], Top = c[0], Accent = c[2], Trousers = c[1], Bag = c[4], Brow = 1.2f },
            new() { Style = StudentHair.Short, Cut = StudentTop.Hoodie, Skin = k[0], Hair = h[0], Top = c[1], Accent = c[5], Trousers = c[6], Bag = c[2] },
            new() { Style = StudentHair.Beanie, Cut = StudentTop.Hoodie, Skin = k[2], Hair = h[4], Top = c[3], Accent = c[2], Trousers = c[6], Bag = c[0], BagSide = -1f },
            new() { Style = StudentHair.Long, Cut = StudentTop.Hoodie, Skin = k[0], Hair = h[3], Top = c[4], Accent = c[5], Trousers = c[1], Bag = c[7], BagSide = -1f },
        };
        for (int i = 0; i < Seats; i++)
        {
            var model = _pupils[i] = new StudentModel { Name = $"Gracz_{i + 1}" };
            AddChild(model);
            model.Build(looks[i]);
            model.ResetPose(40 + i);
            model.Visible = false;

            // to samo urządzenie, które trzyma następca gracza w zakończeniu
            var vape = _vapes[i] = MeshKit.Pivot(this, Vector3.Zero, $"Urzadzenie_{i + 1}");
            MeshKit.Box(vape, new Vector3(0.036f, 0.022f, 0.11f), c[(i + 2) % c.Length], Vector3.Zero);
            MeshKit.Box(vape, new Vector3(0.02f, 0.013f, 0.03f), Palette.VapeTip, new Vector3(0f, 0f, 0.066f));
            MeshKit.Add(vape, new BoxMesh { Size = new Vector3(0.02f, 0.004f, 0.05f) }, MeshKit.Mat(Palette.VapeLed, 0.5f, 0f, 2.5f), new Vector3(0f, 0.012f, -0.01f));
            vape.Visible = false;
        }
    }

    /// Początek rundy, zaraz po Game.ResetFor: kto gdzie siedzi i skąd patrzy lokalny gracz.
    void SeatClass(ClassLink link)
    {
        var m = link.Match;
        bool student = !link.Teacher;
        _teacher.QueueFree();
        _teacher = new TeacherModel();
        AddChild(_teacher);
        _teacher.Construct(Levels.All[m.Level].Look);
        var taken = new List<Vector3>();
        for (int i = 0; i < Seats; i++)
        {
            if (m.Class[i].Peer != 0) taken.Add(m.Chair(i));
            _pupils[i].Position = m.Chair(i);
            _pupils[i].ResetPose(40 + i);
            _pupils[i].Visible = _vapes[i].Visible = false;
            _mark[i] = m.Class[i].Mark;
            _owed[i] = _coughT[i] = 0f;
        }
        var eye = student ? m.Eye(link.Seat) : new Vector3(LessonMatch.Spawn.X, LessonMatch.EyeY, LessonMatch.Spawn.Y);
        _game.Students.OnlineCast(taken.ToArray(), eye);
        var smoke = _game.Smoke;
        smoke.Fans.Clear();
        smoke.Desks.Clear();
        for (int i = 0; i < Seats; i++) smoke.Desks.Add(m.Desk(i));
        _game.Player.Position = student ? m.Desk(link.Seat) - Layout.PlayerDesk : Vector3.Zero;

        _tPos = _rPos = LessonMatch.Spawn;
        _tYaw = _rYaw = Mathf.Pi;
        _tPitch = _rPitch = _turn = _bob = _gait = _walkAmt = _point = 0f;
        _held = _over = false;
        _calls = m.Calls;
        _said = m.Said;
        _time = _roomSmoke = 0f;
        _look = Vector2.Zero;
        if (student)
        {
            // PlayerRig zaczyna ze wzrokiem ustawionym dla ławki z gry solo; pierwszy ruch "myszy" obraca głowę na tablicę z tej ławki.
            var from = m.Eye(link.Seat);
            float want = Mathf.Atan2(-from.X, from.Z - Layout.BoardCenter.Z), home = Mathf.Atan2(-Layout.PlayerEye.X, Layout.PlayerEye.Z - Layout.BoardCenter.Z);
            if (m.Aula) _look.Y = 8f / Mathf.Max(0.01f, _game.Player.MouseSensitivity);
            _look.X = Mathf.RadToDeg(want - home) / Mathf.Max(0.01f, _game.Player.MouseSensitivity);
        }
        _teacher.Settle();
        _teacher.Visible = false;
    }

    /// Koniec rundy albo wyjście: sala wraca do stanu z gry solo.
    void ClearClass()
    {
        HallClear();
        JobsClear();
        ChalkClear();
        ExamClear();
        ToolsClear();
        _game.Finale.OnlineChalk(Vector3.Zero, false);
        foreach (var model in _pupils) if (model != null) model.Visible = false;
        foreach (var vape in _vapes) if (vape != null) vape.Visible = false;
        _teacher.Visible = false;
        _game.Player.Position = Vector3.Zero;
        _game.Smoke.Fans.Clear();
        _game.Smoke.Desks.Clear();
        _game.Students.OnlineOff();
        _look = Vector2.Zero;
        _held = false;
    }

    // ---------- klatka rundy ----------

    void Play(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        bool student = !link.Teacher;
        _time += dt;
        s.TimeLeft = m.Left;
        s.BoardProgress = m.Board / LessonMatch.BoardSeconds;

        if (student) ChalkView(m.Board,false);
        if (student) Sit(link, dt);
        else Lead(link, dt);
        React(link);                                // po Sit: własna wpadka ma pierwszeństwo przed końcem rundy
        ShowTeacher(link, dt);
        var at = m.Target >= 0 ? m.Eye(m.Target) : s.CameraPos;
        _game.Students.OnlineSnitch(m.Over ? 0 : m.Snitch, m.StepT, m.Seen, at);
        ShowPupils(link, dt);

        // G.S.Smoke należy do SmokeSystem i mierzy całą salę: na nią reagują statyści. HUD studenta dostaje własną chmurę od gospodarza.
        s.Smoke = _roomSmoke;
        if (student)
        {
            if (m.ExamMode) ExamInput();
            _game.Player.Tick(dt);
            if (m.ExamMode) _game.Exam_.Tick(dt);
        }
        _game.Smoke.Tick(dt);
        _roomSmoke = s.Smoke;
        _game.Room.Tick(dt);
        if (!m.ExamMode) ToolsView(link, dt);
        _game.Students.Tick(dt);
        if (student)
        {
            s.Smoke = m.Class[link.Seat].Cloud;
            _game.Hud.Tick(dt);
        }
        _game.Sound.Tick(dt);
        DrawHud(link, dt);
        HallView(link, dt);
        JobsView(link, dt);
        if (m.ExamMode) ExamView(link, dt);
        if (m.Course!=0) CoursesView(link,dt);
        if (m.Coop) CoopView(link,dt);
        SocialView(link,dt);
        OralView(link);
    }

    /// Zdarzenia z migawki: wskazanie, donos kapusia, koniec rundy.
    void React(ClassLink link)
    {
        var m = link.Match;
        bool teacher = link.Teacher;
        if (m.Calls != _calls)
        {
            _calls = m.Calls;
            _point = 1.8f;
            if (m.Correct)
            {
                Bus.RaiseTeacherSaid(G.Level.CaughtLines.Length == 0 ? G.S.CaughtLine : G.Level.CaughtLines[(m.Calls-1+256)%G.Level.CaughtLines.Length]);
                if (teacher) Note("Przyłapany na gorącym uczynku!", 3.5f);
                else if (m.LastCall != link.Seat) Note("Ktoś z sali właśnie wpadł.", 3.5f);
            }
            else
            {
                Bus.RaiseTeacherSaid("Hm. Przywidziało mi się.");
                if (teacher) Note("Fałszywy alarm. Nic tam nie było.", 3.5f);
                else if (m.LastCall == link.Seat) Note("Wskazał Ciebie, ale nic nie znalazł. Uff.", 3.5f);
            }
        }
        if (m.Said != _said)
        {
            _said = m.Said;
            Bus.RaiseStudentSaid("Proszę pana, a on...");
            if (teacher) Note("Kapuś: „Proszę pana, a on...”", 3.5f);
            else if (m.Target == link.Seat) Note(m.ExamMode ? "Kapuś Cię wydał. Schowaj telefon!" : "Kapuś Cię wydał. Pozbądź się wszystkiego!", 3.5f);
        }
        if (m.Over && !_over)
        {
            _over = true;
            Note(m.TeacherWon ? "Koniec zajęć. Wygrywa prowadzący!" : "Koniec zajęć. Wygrywają studenci!", 6f);
            if (G.S.Phase != GamePhase.Playing) return;                 // złapany i zaliczony już swoje odegrali
            if (teacher) { if (m.End == LessonMatch.Ending.Bell) Phase(GamePhase.TimeUp); }
            else Phase(m.End == LessonMatch.Ending.Passed ? GamePhase.Won : GamePhase.TimeUp);
        }
    }

    // ---------- student ----------

    /// Wejście dla PlayerRig i stan HUD-u z gry solo. Mechanikę oddechu liczy sam PlayerRig, gospodarz ją tylko sprawdza.
    void Sit(ClassLink link, float dt)
    {
        var m = link.Match;
        var p = m.Class[link.Seat];
        var s = G.S;
        var i = G.In;
        bool on = GetWindow().HasFocus() && s.Phase == GamePhase.Playing && !m.Over;
        i.Look = _look;
        _look = Vector2.Zero;
        i.Inhale = on && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsPhysicalKeyPressed(Key.Space));
        i.Exhale = on && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsPhysicalKeyPressed(Key.E));
        i.Duck = on && (Input.IsPhysicalKeyPressed(Key.Ctrl) || Input.IsPhysicalKeyPressed(Key.S));
        i.Fan = on && Input.IsPhysicalKeyPressed(Key.F);
        i.WindowPressed = i.PouchPressed = i.Tube = i.Phone = false;
        if (!m.ExamMode) ToolsInput(on);
        i.Answer = i.Mark = 0;
        i.Move = 0f;

        s.Goal = p.Goal;
        s.GoalReached = p.Goal >= LessonMatch.GoalDone - 0.01f;
        s.Combo = 0;                                // bez serii: cel rośnie tak samo u gracza i u gospodarza

        // Oczy na HUD-zie: czy prowadzący patrzy właśnie w moją stronę.
        bool facing = m.State is LessonMatch.Pose.Stand or LessonMatch.Pose.Walk;
        float dot = LessonMatch.LookDir(_rYaw, _rPitch).Dot((s.CameraPos - s.TeacherHead).Normalized());
        float gaze = facing ? Mathf.Clamp((dot - 0.82f) / 0.15f, 0f, 1f) : 0f;
        s.Gaze = s.Watch = gaze;
        bool dirty = s.VapeRaise > 0.4f && s.Duck < 0.5f || s.Exhaling || p.Cloud > LessonMatch.CloudSeen;
        s.Suspicion = MeshKit.Damp(s.Suspicion, gaze > 0.5f && dirty ? 0.9f : 0.5f * gaze * p.Cloud, 4f, dt);
        s.SnitchWatching = !m.Over && m.Snitch == 2 && m.Target == link.Seat;

        if (s.Phase != GamePhase.Playing) return;
        if (p.Caught)
        {
            s.CaughtReason = "Prowadzący przyłapał Cię na gorącym uczynku.";
            Phase(GamePhase.Caught);
            Note("Wpadka. Reszta sali gra dalej.", 6f);
        }
        else if (p.Done)
        {
            Phase(GamePhase.Won);
            Note("Zaliczone! Trzymaj kciuki za resztę.", 6f);
        }
    }

    /// To, co idzie do gospodarza: gesty z PlayerRig albo pozycja i wzrok prowadzącego.
    ClassPad Pad()
    {
        var s = G.S;
        if (_link!.Teacher)
        {
            return new ClassPad
            {
                Trace = _written, Flags = _held ? LessonMatch.Write : (byte)0,
                Yaw = Mathf.RadToDeg(Mathf.Wrap(_tYaw, -Mathf.Pi, Mathf.Pi)), Pitch = Mathf.RadToDeg(_tPitch), Pos = _tPos,
            };
        }
        var f = s.CameraForward;
        var pad = new ClassPad { Yaw = Mathf.RadToDeg(Mathf.Atan2(f.X, -f.Z)), Pitch = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(f.Y, -1f, 1f))) };
        if (s.Phase != GamePhase.Playing) return pad;
        if (s.VapeRaise > 0.4f) pad.Flags |= LessonMatch.Raised;
        if (s.Inhaling) pad.Flags |= LessonMatch.Inhaling;
        if (s.Exhaling) pad.Flags |= LessonMatch.Exhaling;
        if (s.Duck > 0.5f) pad.Flags |= LessonMatch.Ducked;
        if (s.Fanning) pad.Flags |= LessonMatch.Fanning;
        if (s.Coughing) pad.Flags |= LessonMatch.Coughing;
        pad.Lung = (byte)Mathf.RoundToInt(Mathf.Clamp(s.Lung, 0f, 1f) * 255f);
        return pad;
    }

    // ---------- prowadzący ----------

    static float Turned(float from, float to, float step) => from + Mathf.Clamp(Mathf.Wrap(to - from, -Mathf.Pi, Mathf.Pi), -step, step);

    /// Chodzenie po sali, pisanie i kamera z oczu prowadzącego.
    void Lead(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        bool on = GetWindow().HasFocus() && !m.Over && !m.Busy;
        var look = on ? _look : Vector2.Zero;
        _look = Vector2.Zero;
        var before = _tPos;

        bool want = on && m.Board + 0.001f < m.BoardLimit && _tPos.Y < LessonMatch.WriteZone && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsPhysicalKeyPressed(Key.Space));
        if (_held && !want) _turn = LessonMatch.TurnTime;
        _held = want;
        _written = Mathf.Max(_written,m.Board);
        TraceMouse(m,look,dt);
        ChalkView(_written, _held);
        if (_held)
        {
            // Podchodzi do miejsca, w którym kończy się tekst, i staje tyłem do sali. Dopóki pisze, sali nie widzi.
            var tip = _chalkPoint;
            var spot = new Vector2(Mathf.Clamp(tip.X - _teacher.ReachX, -2.75f, 2.1f), Layout.TeacherWriteZ);
            _tPos = _tPos.MoveToward(spot, LessonMatch.Speed * dt);
            _tYaw = Turned(_tYaw, 0f, 5.5f * dt);
            _tPitch = MeshKit.Damp(_tPitch, Mathf.Clamp(Mathf.Atan2(tip.Y - LessonMatch.EyeY, 0.6f), -0.45f, 0.45f), 6f, dt);
            _turn = 0f;
        }
        else if (_turn > 0f)
        {
            // Odwrót od tablicy trwa tyle co w grze solo: to jest chwila ostrzeżenia dla sali.
            _turn -= dt;
            _tYaw = Turned(_tYaw, Mathf.Pi, Mathf.Pi / LessonMatch.TurnTime * dt);
            _tPitch = MeshKit.Damp(_tPitch, 0f, 8f, dt);
        }
        else
        {
            float sens = Mathf.DegToRad(_game.Player.MouseSensitivity);
            _tYaw = Mathf.Wrap(_tYaw - look.X * sens, -Mathf.Pi, Mathf.Pi);
            _tPitch = Mathf.Clamp(_tPitch - look.Y * sens, -1.2f, 1.2f);
            float ahead = 0f, aside = 0f;
            if (on)
            {
                ahead = (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down) ? 1f : 0f);
                aside = (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1f : 0f);
            }
            var move = new Vector2(-Mathf.Sin(_tYaw), -Mathf.Cos(_tYaw)) * ahead + new Vector2(Mathf.Cos(_tYaw), -Mathf.Sin(_tYaw)) * aside;
            if (move.LengthSquared() > 1f) move = move.Normalized();
            _tPos = LessonMatch.Walk(_tPos + move * (LessonMatch.Speed * dt));
        }

        float pace = _tPos.DistanceTo(before) / Mathf.Max(dt, 1e-4f) / LessonMatch.Speed;
        _bob = (_bob + pace * dt * 9.5f) % Mathf.Tau;
        _cam.Position = new Vector3(_tPos.X, LessonMatch.EyeY + m.FloorY(_tPos.Y) + 0.018f * Mathf.Min(1f, pace) * Mathf.Sin(_bob * 2f), _tPos.Y);
        _cam.Rotation = new Vector3(_tPitch, _tYaw, 0f);
        _game.Finale.OnlineChalk(_cam.Position, _held && Mathf.Abs(_tYaw) < 0.55f
            && _cam.Position.DistanceTo(_chalkPoint) < 1.15f, _chalkPoint);
        s.CameraPos = _cam.Position;
        s.CameraForward = LessonMatch.LookDir(_tYaw, _tPitch);
        s.MouthPos = _cam.Position + new Vector3(0f, -0.12f, 0f);
    }

    /// W którego studenta celuje środek ekranu prowadzącego; -1 = w nikogo. Bez wiedzy o tym, czy ten coś ma na sumieniu.
    int Aimed(ClassLink link)
    {
        var m = link.Match;
        var dir = LessonMatch.LookDir(_tYaw, _tPitch);
        int best = -1;
        float min = 0.38f;
        for (int i = 0; i < Seats; i++)
        {
            if (!m.Class[i].Active) continue;
            float miss = m.Miss(i, _cam.Position, dir);
            if (miss < min) { min = miss; best = i; }
        }
        return best;
    }

    void TryAccuse()
    {
        var link = _link!;
        var m = link.Match;
        if (m.Over || m.Busy || _held || _turn > 0f || m.Cooldown > 0f) return;
        int seat = Aimed(link);
        if (seat < 0) { Note("Wyceluj w studenta, zanim go wskażesz.", 2.5f); return; }
        link.Accuse(seat);
    }

    /// Stan prowadzącego dla reszty gry (HUD, dźwięk, statyści) i jego model u pozostałych graczy.
    void ShowTeacher(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        bool mine = link.Teacher;
        var before = _rPos;
        if (mine) { _rPos = _tPos; _rYaw = _tYaw; _rPitch = _tPitch; }
        else
        {
            float k = 1f - Mathf.Exp(-14f * dt);
            _rPos = _rPos.DistanceTo(m.Pos) > 2.5f ? m.Pos : _rPos.Lerp(m.Pos, k);
            _rYaw = Mathf.LerpAngle(_rYaw, m.Yaw, k);
            _rPitch = Mathf.Lerp(_rPitch, m.Pitch, k);
        }

        var state = m.State switch
        {
            LessonMatch.Pose.Write => TeacherState.Writing,
            LessonMatch.Pose.Back => TeacherState.TurningBack,
            LessonMatch.Pose.Turn => TeacherState.Turning,
            LessonMatch.Pose.Walk => TeacherState.Walking,
            _ => TeacherState.Scanning,
        };
        if (state != s.Teacher)
        {
            var old = s.Teacher;
            s.Teacher = state;
            Bus.RaiseTeacher(old, state);
        }
        var pos = new Vector3(_rPos.X, m.FloorY(_rPos.Y), _rPos.Y);
        s.TeacherPos = pos;
        _point = Mathf.Max(0f, _point - dt);
        _teacher.Visible = !mine;
        if (mine) { s.TeacherHead = _cam.Position; return; }

        var t = _teacher;
        t.Neutral();
        t.HoldR = t.HoldL = TeacherModel.Hold.World;
        t.ChalkInHand = !m.Empty;
        t.Mouth = TeacherModel.Lip.Frown;
        var tip = _chalkPoint;
        if (m.State == LessonMatch.Pose.Write)
        {
            // ręka na tablicy jak u prowadzącego AI
            t.LookAtPoint = tip;
            t.HandR = tip;
            t.PoleR = new Vector3(0.9f, -0.7f, 0.25f);
            float up = tip.Y - t.ShoulderY;
            t.Goal(T.IkR, 1f);
            t.Goal(T.ElbowR, 70f);
            t.Goal(T.ArmRX, 25f);
            t.Goal(T.CurlR, 0.5f);
            t.Goal(T.Tip, Mathf.Clamp((up - 0.5f) * 3f, 0f, 0.95f));
            t.Goal(T.Lean, 5f + 14f * Mathf.Clamp(-up, 0f, 0.6f));
            t.Goal(T.TorsoYaw, 8f);
        }
        else
        {
            var eye = pos + new Vector3(0f, LessonMatch.EyeY, 0f);
            t.LookAtPoint = eye + LessonMatch.LookDir(_rYaw, _rPitch) * 4f;
            t.Layer(T.HeadPitch, Mathf.RadToDeg(_rPitch) * 0.8f);
            t.Goal(T.ElbowR, 24f);
            t.Goal(T.ElbowL, 24f);
            if (_point > 0f && m.LastCall >= 0)
            {
                // wyciągnięty palec: kogo właśnie wskazał
                var shoulder = pos + new Vector3(0f, t.ShoulderY, 0f) + new Vector3(Mathf.Cos(_rYaw), 0f, -Mathf.Sin(_rYaw)) * (t.ReachX - 0.14f);
                var to = (m.Eye(m.LastCall) - shoulder).Normalized();
                t.ChalkInHand = false;
                t.HandR = shoulder + to * (t.ArmLength + 0.24f + 0.03f * Mathf.Sin(_time * 9f));
                t.PoleR = new Vector3(0.75f, -0.8f, 0.4f);
                t.Goal(T.IkR, 1f);
                t.Goal(T.PointR, 1f);
                t.Goal(T.CurlR, 0.7f);
                t.Goal(T.Glare, m.Correct ? 1f : 0f);
                t.Goal(T.BrowTilt, 16f);
            }
        }

        // chód z realnie przebytej drogi, jak Teacher.Gait
        float speed = _rPos.DistanceTo(before) / Mathf.Max(dt, 1e-4f);
        bool moving = speed > 0.06f;
        _walkAmt = MeshKit.Damp(_walkAmt, moving ? Mathf.Clamp(speed / 1.1f, 0.4f, 1f) : 0f, moving ? 11f : 8f, dt);
        if (_walkAmt > 0.004f)
        {
            float a = t.StepDeg, amt = _walkAmt;
            float cycle = 4f * t.LegLength * Mathf.Sin(Mathf.DegToRad(a)) * Mathf.Lerp(0.55f, 1f, amt);
            _gait = (_gait + Mathf.Tau * dt * (moving ? Mathf.Min(speed / cycle, 3.4f) : 1.9f)) % Mathf.Tau;
            float sn = Mathf.Sin(_gait), cs = Mathf.Cos(_gait), waddle = t.Waddle * amt, knee = t.KneeDeg;
            void Leg(float sin, float cos, T thigh, T shin, T foot)
            {
                t.Layer(thigh, (a * sin + knee * 0.22f * Mathf.Max(0f, cos)) * amt);
                t.Layer(shin, (4f + knee * Mathf.Max(0f, cos)) * amt);
                t.Layer(foot, (sin > 0f ? 11f : 20f) * sin * amt);
            }
            Leg(sn, cs, T.ThighR, T.KneeR, T.FootR);
            Leg(-sn, -cs, T.ThighL, T.KneeL, T.FootL);
            t.Layer(T.HipX, -0.02f * cs * waddle);
            t.Layer(T.HipRoll, 1.6f * cs * waddle);
            t.Layer(T.TorsoRoll, 2.2f * cs * waddle);
            t.Layer(T.HipYaw, 5f * sn * amt);
            t.Layer(T.TorsoYaw, -10f * sn * amt);
            t.Layer(T.HeadRoll, -1.2f * cs * waddle);
            float swing = t.Swing * amt * 21f;
            t.Layer(T.ArmRX, -swing * sn);
            t.Layer(T.ArmLX, swing * sn);
            t.Layer(T.ElbowR, 8f * amt * (1f - sn));
            t.Layer(T.ElbowL, 8f * amt * (1f + sn));
        }

        t.Position = pos;
        t.Rotation = new Vector3(0f, _rYaw, 0f);
        t.Apply(dt);
        s.TeacherHead = t.HeadPos;
    }

    // ---------- pozostali studenci ----------

    void ShowPupils(ClassLink link, float dt)
    {
        var m = link.Match;
        var smoke = _game.Smoke;
        smoke.Fans.Clear();
        for (int i = 0; i < Seats; i++)
        {
            var p = m.Class[i];
            var model = _pupils[i];
            var vape = _vapes[i];
            byte fresh = (byte)(p.Mark - _mark[i]);
            _mark[i] = p.Mark;
            bool shown = p.Peer != 0 && i != link.Seat;      // własny dym i ręce rysuje PlayerRig
            model.Visible = shown;
            if (!shown)
            {
                vape.Visible = false;
                _owed[i] = 0f;
                continue;
            }

            bool raised = p.Has(LessonMatch.Raised), duck = p.Has(LessonMatch.Ducked), fan = p.Has(LessonMatch.Fanning);
            bool cough = p.Has(LessonMatch.Coughing), exhale = p.Has(LessonMatch.Exhaling);
            bool playing = !p.Caught && !p.Done;
            _coughT[i] = cough ? _coughT[i] + dt : 0f;
            var chair = m.Chair(i);

            // model: yaw + w lewo, pitch + w dół; gracz wysyła yaw + w prawo, pitch + w górę
            model.Neutral();
            model.Omega = 13f;
            model.Zeta = 0.8f;
            Face(model, -p.Yaw, Mathf.Clamp(-p.Pitch, -30f, 45f));
            if (p.Caught)
            {
                // ręce w górze, urządzenie w prawej, wzrok na prowadzącym
                var d = G.S.TeacherHead - (chair + new Vector3(0f, 1.15f, 0f));
                Face(model, Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), -6f);
                model.Put(S.Lean, -7f);
                model.HandL(new Vector3(-0.44f, 1.10f, -0.10f), new Vector3(82f, 0f, 0f), 0f);
                model.HandR(new Vector3(0.44f, 1.10f, -0.10f), new Vector3(82f, 0f, 0f), 0.45f);
                model.Pen = false;
                model.Face(-0.7f, 0.35f, 1f, 0.8f, 1.25f);
            }
            else if (p.Done)
            {
                model.Put(S.Lean, -5f);
                model.Face(0.8f, 0.1f, 0.6f);
            }
            else if (cough)
            {
                float t = _coughT[i];
                float hit = t < 0.12f ? 0f : Mathf.Exp(-7f * Mathf.PosMod(t - 0.12f, 0.34f));
                model.Omega = 15f;
                model.Zeta = 0.6f;
                model.Pen = false;
                model.Put(S.Lean, t < 0.12f ? -3f : 13f);
                model.Put(S.LookPitch, t < 0.12f ? -10f : 22f);
                model.AddLean = 7f * hit;
                model.AddPitch = 10f * hit;
                model.HandR(model.HeadPoint(new Vector3(0.045f, -0.125f, -0.165f)), new Vector3(52f, model.Now(S.LookYaw) + 58f, 0f), 1f);
                model.Face(-0.4f, 0.25f + 0.6f * hit, -0.2f, 0.4f, 0.05f);
            }
            else
            {
                if (duck)
                {
                    // schylony pod blat: widać tylko plecy
                    model.Put(S.Lean, 58f);
                    model.Put(S.Sink, 0.12f);
                    model.Put(S.LookPitch, 30f);
                }
                if (raised)
                {
                    if (!duck) model.Put(S.Lean, 24f);
                    model.HandR(model.HeadPoint(new Vector3(0.03f, -0.075f, -0.215f)), new Vector3(58f, 10f, 0f), 0.85f);
                    model.Pen = false;
                    model.Face(-0.1f, 0f, 0.5f, 0.1f, 0.55f);
                }
                else if (exhale) model.Face(0f, 0.45f, 0.3f, 0f, 0.8f);
                if (fan)
                {
                    float wave = Mathf.Sin(_time * 20f);
                    model.Notebook = StudentModel.Book.Held;
                    model.HandL(new Vector3(-0.12f + 0.10f * wave, duck ? 0.66f : 1.08f, -0.34f), new Vector3(-55f, 12f * wave, 0f), 0.6f);
                    model.AddL = new Vector3(0.05f * wave, 0f, 0f);
                }
            }
            if (m.ExamMode && p.Active) ExamPose(i, model);
            if (playing && Array.IndexOf(m.Helpers,(byte)(i+1))>=0)
            {
                model.HandR(new Vector3(0.31f,1.56f,-0.16f),new Vector3(-85f,0f,0f),0.15f);
                model.Put(S.LookYaw,0);
            }
            model.Animate(dt);

            // usta idą za obrotem głowy, żeby dym leciał z nich, a nie z ucha
            var hand = chair + new Vector3(model.Now(S.RX), model.Now(S.RY), model.Now(S.RZ));
            var mouth = chair + model.HeadCenter + new Vector3(0f, -0.055f, -0.13f).Rotated(Vector3.Up, Mathf.DegToRad(model.Now(S.LookYaw)));
            bool device = p.Caught || playing && raised && !cough;
            vape.Visible = device && !m.ExamMode;
            if (p.Caught) vape.Transform = new Transform3D(new Basis(Vector3.Up, Vector3.Forward, Vector3.Left), hand + new Vector3(0f, 0.068f, -0.030f));
            else if (device)
            {
                var to = (mouth - hand).Normalized();
                vape.Position = hand.Lerp(mouth, 0.35f);
                if (to.LengthSquared() > 0.5f && Mathf.Abs(to.Y) < 0.98f) vape.LookAt(vape.GlobalPosition - to, Vector3.Up);
            }

            // Dym policzony przez gospodarza wychodzi z ust modelu jako zwykłe kłęby.
            _owed[i] += fresh / 200f;
            if (_owed[i] > 0f)
            {
                float part = _owed[i] < 0.004f ? _owed[i] : Mathf.Min(_owed[i], 1.5f * dt);
                _owed[i] -= part;
                float yaw = Mathf.DegToRad(p.Yaw), pitch = Mathf.DegToRad(p.Pitch);
                var dir = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), -Mathf.Cos(yaw) * Mathf.Cos(pitch));
                Bus.RaiseSmoke(part, mouth + dir * 0.08f, dir, duck);
            }
            if (fan && playing) smoke.Fans.Add(mouth);
        }
    }

    /// Głowa i tułów w stronę podanego kąta, jak Students.Turn.
    static void Face(StudentModel model, float yaw, float pitch)
    {
        float twist = Mathf.Clamp(yaw * 0.3f, -62f, 62f);
        model.Put(S.Twist, twist);
        model.Put(S.LookYaw, Mathf.Clamp(yaw, twist - 84f, twist + 84f));
        model.Put(S.LookPitch, pitch);
    }
}
