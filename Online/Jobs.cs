using Godot;
using System;

namespace OstatniaLawka;

/// Obowiązki prowadzącego: kreda z końca sali, kolega w drzwiach, materiały z biurka, rzutnik i światło.
/// Każdy etap odblokowuje kolejny kawałek tablicy.
partial class LessonMatch
{
    public const byte ActUse = 10, ActFixed = 11, ActQuit = 12;
    public const int JobChalk = 0, JobDoor = 1, JobDesk = 2, JobBeam = 3, JobLight = 4, JobDone = 5;
    public const float JobReach = 1.25f;
    static readonly float[] JobLimit = { 8f, 20f, 32f, 46f, 46f, BoardSeconds };
    static readonly float[] JobTime = { 1.4f, 3.2f, 1.8f, 0f, 0.5f };
    // gdzie trzeba stanąć (x, z)
    public static readonly Vector2[] JobSpot =
    {
        new(-2.6f, 4.6f), new(3.5f, -4.1f), new(1.7f, Layout.TeacherDesk.Z), new(1.7f, Layout.TeacherDesk.Z), new(3.5f, -4.3f),
    };

    public byte Job;
    public float JobT, DarkIn;               // JobT > 0: trwa czynność
    public bool Dark, Mini;                  // zgaszone światło; otwarty laptop z rzutnikiem

    public float BoardLimit => JobLimit[Math.Min((int)Job, JobDone)];
    public bool Busy => JobT > 0f || Mini;
    public bool JobNear => Job < JobDone && Pos.DistanceTo(JobSpot[Job]) < JobReach;

    public void JobsStart()
    {
        Job = 0;
        JobT = DarkIn = 0f;
        Dark = Mini = false;
    }

    void JobNext()
    {
        Job++;
        JobT = 0f;
        Mini = false;
        if (Job == JobLight) DarkIn = 5f;
        if (Job >= JobDone) Dark = false;
    }

    public void JobsStep(float dt)
    {
        if (Stage != Phase.Playing || Over) return;
        if (JobT > 0f && (JobT -= dt) <= 0f) JobNext();
        if (Job == JobLight && !Dark && (DarkIn -= dt) <= 0f) Dark = true;
    }

    public void JobsAct(int seat, byte code, byte value)
    {
        if (seat != Seats || Stage != Phase.Playing || Over) return;
        if (code == ActUse)
        {
            if (Busy || value != Job || Job >= JobDone || (Job == JobLight && !Dark)) return;
            if (Pos.DistanceTo(JobSpot[Job]) > JobReach + 0.6f) return;     // zapas na opóźnienie sieci
            if (Job == JobBeam) Mini = true;
            else JobT = JobTime[Job];
        }
        else if (code == ActFixed) { if (Mini && Job == JobBeam) JobNext(); }
        else if (code == ActQuit) Mini = false;
    }

    public void JobsPack(byte[] b, int at)
    {
        b[at] = Job;
        b[at + 1] = (byte)((Dark ? 1 : 0) | (Mini ? 2 : 0));
        b[at + 2] = (byte)Mathf.Clamp(JobT * 50f, 0f, 255f);
    }

    public void JobsRead(byte[] b, int at)
    {
        Job = Math.Min(b[at], (byte)JobDone);
        Dark = (b[at + 1] & 1) != 0;
        Mini = (b[at + 1] & 2) != 0;
        JobT = b[at + 2] / 50f;
    }
}

public partial class OnlineRoom
{
    Node3D? _jobs;
    Node3D _jMark = null!, _jGuest = null!, _jChalk = null!, _jPapers = null!;
    StandardMaterial3D _jScreen = null!, _jLed = null!;
    OmniLight3D _jGlow = null!;
    CanvasLayer _jLayer = null!;
    ColorRect _jShade = null!;
    Label _jTask = null!, _jMini = null!;
    PanelContainer _jPanel = null!;
    Godot.Environment? _jEnv;
    bool _jEnvOn;
    float _jEnvBright, _jDark, _jClock, _jWrong;
    static readonly Key[] JKeys = { Key.E, Key.Up, Key.Down, Key.Left, Key.Right, Key.Enter };
    readonly bool[] _jDown = new bool[6], _jHit = new bool[6];
    // rzutnik: 0 logowanie, 1 kombinacja serwisowa
    bool _jOpen;
    int _jPhase, _jCur, _jSeqAt;
    readonly int[] _jPin = new int[4], _jTyped = new int[4], _jSeq = new int[6];
    readonly Random _jRng = new();

    static readonly string[] JTask =
    {
        "Kreda się kończy! Przynieś nową z końca sali.", "Ktoś puka. Podejdź do drzwi.", "Zabierz kartkówki z biurka.",
        "Zaloguj się na laptopie i napraw rzutnik.", "Zgasło światło! Włącznik jest przy drzwiach.", "Obowiązki z głowy. Dokończ tablicę!",
    };
    static readonly string[] JUse = { "weź kredę", "porozmawiaj", "zbierz materiały", "otwórz laptop", "włącz światło" };
    static readonly string[] JDoing = { "Szukasz całego kawałka kredy…", "— Masz dziennik 3B?  — Nie mam!", "Zbierasz kartkówki…", "", "Pstryk!" };
    static readonly string[] JSeen =
    {
        "Prowadzącemu kończy się kreda", "Ktoś puka do drzwi", "Prowadzący szuka kartkówek", "Prowadzący walczy z rzutnikiem",
        "Zgasło światło!", "",
    };
    static readonly string[] JArrow = { "↑", "↓", "←", "→" };

    void JobsBegin(ClassLink link)
    {
        JobsClear();
        var root = _jobs = MeshKit.Pivot(this, Vector3.Zero, "Obowiazki");
        float hw = Layout.HalfW, hl = Layout.HalfL;
        var desk = Layout.TeacherDesk;
        float top = Mathf.Max(desk.Y, 0.74f);
        Color wood = new("8a5a33"), white = new("f3efe2"), dark = new("23262e");

        // taboret z pudełkiem kredy pod tylną ścianą
        var stool = MeshKit.Pivot(root, new Vector3(-2.6f, link.Match.FloorY(4.6f), hl - 0.32f));
        MeshKit.Cyl(stool, 0.19f, 0.19f, 0.04f, wood, new Vector3(0f, 0.6f, 0f));
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3f;
            MeshKit.Cyl(stool, 0.02f, 0.025f, 0.6f, wood, new Vector3(Mathf.Cos(a) * 0.13f, 0.3f, Mathf.Sin(a) * 0.13f));
        }
        _jChalk = MeshKit.Pivot(stool, new Vector3(0f, 0.62f, 0f));
        MeshKit.Box(_jChalk, new Vector3(0.2f, 0.06f, 0.13f), new Color("3f6fb5"), new Vector3(0f, 0.03f, 0f));
        for (int i = 0; i < 4; i++)
            MeshKit.Cyl(_jChalk, 0.012f, 0.012f, 0.11f, white, new Vector3(-0.06f + i * 0.04f, 0.07f, 0f), new Vector3(90f, 0f, 0f), 8);

        // kolega z sąsiedniej sali zagląda przez drzwi
        _jGuest = MeshKit.Pivot(root, new Vector3(hw + 0.9f, 0f, -4f));
        _jGuest.RotationDegrees = new Vector3(0f, 0f, 13f);
        MeshKit.Capsule(_jGuest, 0.2f, 1.45f, new Color("5b6b4a"), new Vector3(0f, 0.73f, 0f));
        MeshKit.Box(_jGuest, new Vector3(0.03f, 0.3f, 0.07f), new Color("b3312a"), new Vector3(-0.19f, 1.2f, 0f));
        MeshKit.Ball(_jGuest, new Vector3(0.25f, 0.28f, 0.25f), new Color("e6b99a"), new Vector3(0f, 1.6f, 0f));
        MeshKit.Ball(_jGuest, new Vector3(0.26f, 0.2f, 0.27f), new Color("6b4a2a"), new Vector3(0.03f, 1.69f, 0f));
        MeshKit.Box(_jGuest, new Vector3(0.03f, 0.025f, 0.13f), new Color("6b4a2a"), new Vector3(-0.125f, 1.545f, 0f));
        foreach (float z in new[] { -0.055f, 0.055f })
            MeshKit.Cyl(_jGuest, 0.04f, 0.04f, 0.015f, dark, new Vector3(-0.125f, 1.62f, z), new Vector3(0f, 0f, 90f));
        MeshKit.Ball(_jGuest, new Vector3(0.1f, 0.1f, 0.1f), new Color("e6b99a"), new Vector3(-0.1f, 1.25f, 0.33f));
        MeshKit.Box(_jGuest, new Vector3(0.04f, 0.3f, 0.22f), new Color("2f4f43"), new Vector3(-0.2f, 0.95f, -0.2f));    // dziennik pod pachą
        _jGuest.AddChild(new Label3D
        {
            Text = "Psst! Masz dziennik 3B?", Position = new Vector3(-0.3f, 2.02f, 0f), FontSize = 44, PixelSize = 0.004f, OutlineSize = 12,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Modulate = new Color("fff3b0"),
        });

        // biurko: kartkówki i laptop od rzutnika
        _jPapers = MeshKit.Pivot(root, new Vector3(desk.X - 0.35f, top, desk.Z + 0.15f));
        for (int i = 0; i < 5; i++)
            MeshKit.Box(_jPapers, new Vector3(0.21f, 0.012f, 0.3f), i == 4 ? new Color("d94f3a") : white, new Vector3(0f, 0.008f + i * 0.013f, 0f),
                new Vector3(0f, i * 7f - 12f, 0f));
        var lap = MeshKit.Pivot(root, new Vector3(desk.X - 0.3f, top, desk.Z - 0.22f));
        lap.RotationDegrees = new Vector3(0f, 90f, 0f);          // ekran w stronę przejścia
        MeshKit.Box(lap, new Vector3(0.34f, 0.018f, 0.24f), dark, new Vector3(0f, 0.01f, 0f));
        MeshKit.Box(lap, new Vector3(0.34f, 0.23f, 0.014f), dark, new Vector3(0f, 0.13f, -0.125f), new Vector3(-12f, 0f, 0f));
        _jScreen = MeshKit.NewMat(new Color("d23a2e"), 0.4f, 0f, 1.6f);
        MeshKit.Add(lap, new BoxMesh { Size = new Vector3(0.3f, 0.19f, 0.004f) }, _jScreen, new Vector3(0f, 0.132f, -0.115f), new Vector3(-12f, 0f, 0f));

        // włącznik światła obok drzwi
        var sw = MeshKit.Pivot(root, new Vector3(hw - 0.012f, 1.3f, -4.72f));
        MeshKit.Box(sw, new Vector3(0.02f, 0.13f, 0.13f), white, Vector3.Zero);
        MeshKit.Box(sw, new Vector3(0.03f, 0.07f, 0.045f), new Color("d8d2c2"), Vector3.Zero, new Vector3(0f, 0f, 8f));
        _jLed = MeshKit.NewMat(new Color("38e07a"), 0.4f, 0f, 2f);
        MeshKit.Add(sw, new BoxMesh { Size = new Vector3(0.012f, 0.018f, 0.018f) }, _jLed, new Vector3(-0.012f, 0.085f, 0f));
        _jGlow = new OmniLight3D { LightColor = new Color("38e07a"), OmniRange = 2.6f, LightEnergy = 0f, Position = new Vector3(-0.25f, 0.1f, 0f) };
        sw.AddChild(_jGlow);

        // znacznik celu: wirujący żółty romb, tylko dla prowadzącego
        _jMark = MeshKit.Pivot(root, Vector3.Zero);
        var gold = MeshKit.NewMat(new Color("ffd23a"), 0.5f, 0f, 2.2f);
        gold.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        gold.NoDepthTest = true;
        MeshKit.Add(_jMark, new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.03f) }, gold, Vector3.Zero, new Vector3(0f, 0f, 45f));
        MeshKit.Add(_jMark, new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.03f) }, gold, new Vector3(0f, -0.17f, 0f), new Vector3(0f, 0f, 45f));

        // ekran: przyciemnienie, zadanie i laptop
        _jLayer = new CanvasLayer { Layer = 14 };
        root.AddChild(_jLayer);
        _jShade = new ColorRect { Color = new Color(0.01f, 0.02f, 0.08f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _jShade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _jLayer.AddChild(_jShade);
        _jTask = UiKit.Lbl("", 24, Colors.White, UiKit.PlainBold);
        _jTask.HorizontalAlignment = HorizontalAlignment.Center;
        _jTask.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.85f));
        _jTask.AddThemeConstantOverride("outline_size", 8);
        _jTask.MouseFilter = Control.MouseFilterEnum.Ignore;
        _jTask.AnchorLeft = 0f; _jTask.AnchorRight = 1f; _jTask.AnchorTop = _jTask.AnchorBottom = 1f;
        _jTask.OffsetTop = link.Teacher ? -215f : -260f; _jTask.OffsetBottom = -175f;
        _jLayer.AddChild(_jTask);
        _jPanel = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _jPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.1f, 0.16f, 0.96f), BorderColor = new Color("7fd4ff"),
            BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3,
            CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10,
            ContentMarginLeft = 30, ContentMarginRight = 30, ContentMarginTop = 22, ContentMarginBottom = 22,
        });
        _jPanel.AnchorLeft = _jPanel.AnchorRight = 0.5f; _jPanel.AnchorTop = _jPanel.AnchorBottom = 0.5f;
        _jPanel.OffsetLeft = -330f; _jPanel.OffsetRight = 330f; _jPanel.OffsetTop = -170f; _jPanel.OffsetBottom = 130f;
        _jLayer.AddChild(_jPanel);
        _jMini = UiKit.Lbl("", 26, new Color("d8f1ff"), UiKit.PlainBold);
        _jMini.HorizontalAlignment = HorizontalAlignment.Center;
        _jMini.VerticalAlignment = VerticalAlignment.Center;
        _jPanel.AddChild(_jMini);

        _jDark = _jClock = _jWrong = 0f;
        _jOpen = false;
        Array.Clear(_jDown);
    }

    void JobsClear()
    {
        if (_jEnv != null && GodotObject.IsInstanceValid(_jEnv))
        {
            _jEnv.AdjustmentBrightness = _jEnvBright;
            _jEnv.AdjustmentEnabled = _jEnvOn;
        }
        _jEnv = null;
        if (_jobs != null && GodotObject.IsInstanceValid(_jobs)) _jobs.QueueFree();
        _jobs = null;
        _jOpen = false;
    }

    void JobsView(ClassLink link, float dt)
    {
        if (_jobs == null) return;
        var m = link.Match;
        bool live = m.Stage == LessonMatch.Phase.Playing && !m.Over, boss = link.Teacher;
        int job = m.Job;
        _jClock += dt;
        _jWrong = Mathf.Max(0f, _jWrong - dt);
        for (int i = 0; i < JKeys.Length; i++)
        {
            bool down = GetWindow().HasFocus() && (Input.IsKeyPressed(JKeys[i]) || (i == 5 && Input.IsKeyPressed(Key.KpEnter)));
            _jHit[i] = down && !_jDown[i];
            _jDown[i] = down;
        }

        // rekwizyty
        _jChalk.Visible = job == LessonMatch.JobChalk;
        _jPapers.Visible = job <= LessonMatch.JobDesk;
        bool guest = live && job == LessonMatch.JobDoor;
        float hw = Layout.HalfW;
        var gp = _jGuest.Position;
        gp.X = MeshKit.Damp(gp.X, guest ? hw - 0.1f : hw + 0.9f, 5f, dt);
        gp.Y = guest ? Mathf.Sin(_jClock * 2.3f) * 0.012f : 0f;
        _jGuest.Position = gp;
        _jGuest.Visible = gp.X < hw + 0.8f;
        _jGuest.RotationDegrees = new Vector3(0f, Mathf.Sin(_jClock * 1.1f) * 6f, 13f + Mathf.Sin(_jClock * 1.7f) * 2f);
        var screen = job > LessonMatch.JobBeam ? new Color("3fd27a") : _jClock % 1f < 0.5f ? new Color("d23a2e") : new Color("7a1f18");
        _jScreen.AlbedoColor = _jScreen.Emission = screen;

        // światło
        _jDark = MeshKit.Damp(_jDark, live && m.Dark ? 1f : 0f, m.Dark ? 9f : 4f, dt);
        var env = _cam.Environment;
        if (env != null && _jEnv != env)
        {
            if (_jEnv != null && GodotObject.IsInstanceValid(_jEnv)) { _jEnv.AdjustmentBrightness = _jEnvBright; _jEnv.AdjustmentEnabled = _jEnvOn; }
            _jEnv = env;
            _jEnvOn = env.AdjustmentEnabled;
            _jEnvBright = env.AdjustmentBrightness;
        }
        if (_jEnv != null)
        {
            float flick = _jDark > 0.02f && _jDark < 0.9f && m.Dark ? Mathf.Abs(Mathf.Sin(_jClock * 40f)) * 0.3f : 0f;
            _jEnv.AdjustmentEnabled = _jEnvOn || _jDark > 0.005f;
            _jEnv.AdjustmentBrightness = Mathf.Lerp(_jEnvOn ? _jEnvBright : 1f, 0.2f, Mathf.Clamp(_jDark - flick, 0f, 1f));
        }
        _jShade.Color = new Color(0.01f, 0.02f, 0.08f, (_jEnv != null ? 0.3f : 0.85f) * _jDark);
        _jGlow.LightEnergy = _jDark * 4f * (0.75f + 0.25f * Mathf.Sin(_jClock * 6f));
        _jLed.Emission = new Color("38e07a") * (1f + _jDark * 2f);

        // znacznik
        bool target = live && boss && job < LessonMatch.JobDone && !m.Busy && (job != LessonMatch.JobLight || m.Dark);
        _jMark.Visible = target;
        if (target)
        {
            var d = Layout.TeacherDesk;
            var at = job switch
            {
                LessonMatch.JobChalk => new Vector3(-2.6f, m.FloorY(4.6f) + 1.05f, Layout.HalfL - 0.32f),
                LessonMatch.JobDoor => new Vector3(hw - 0.3f, 2.3f, -4f),
                LessonMatch.JobDesk => new Vector3(d.X - 0.35f, 1.25f, d.Z + 0.15f),
                LessonMatch.JobBeam => new Vector3(d.X - 0.3f, 1.35f, d.Z - 0.22f),
                _ => new Vector3(hw - 0.2f, 1.62f, -4.72f),
            };
            _jMark.Position = at + Vector3.Up * Mathf.Sin(_jClock * 3.5f) * 0.06f;
            _jMark.Rotation = new Vector3(0f, _jClock * 2.4f, 0f);
        }

        // laptop
        bool open = live && boss && m.Mini;
        if (open && !_jOpen)
        {
            _jPhase = _jCur = _jSeqAt = 0;
            for (int i = 0; i < 4; i++) { _jPin[i] = _jRng.Next(10); _jTyped[i] = 0; }
            if (_jPin[0] + _jPin[1] + _jPin[2] + _jPin[3] == 0) _jPin[2] = 7;
            for (int i = 0; i < _jSeq.Length; i++) _jSeq[i] = _jRng.Next(4);
        }
        _jOpen = open;
        _jPanel.Visible = open;
        if (open) JobsLaptop(link);

        // podpowiedź
        string text = "";
        if (live && !open)
        {
            if (!boss) text = job == LessonMatch.JobLight && !m.Dark ? "" : JSeen[job];
            else if (m.JobT > 0f) text = JDoing[Math.Min(job, 4)];
            else if (job == LessonMatch.JobLight && !m.Dark) text = "Rzutnik działa. Pisz dalej na tablicy.";
            else
            {
                text = JTask[job];
                if (job < LessonMatch.JobDone)
                {
                    if (m.JobNear) text += "\n[E] " + JUse[job];
                    else if (m.Board >= m.BoardLimit - 0.05f) text = "Dalej nie napiszesz! " + text;
                    if (m.JobNear && _jHit[0]) link.Act(LessonMatch.ActUse, (byte)job);
                }
            }
        }
        _jTask.Text = text;
        _jTask.Modulate = boss && live && m.JobNear && m.JobT <= 0f ? new Color("ffe27a") : Colors.White;
    }

    void JobsLaptop(ClassLink link)
    {
        if (_jHit[0]) { link.Act(LessonMatch.ActQuit); return; }
        string body;
        if (_jPhase == 0)
        {
            if (_jHit[3]) _jCur = (_jCur + 3) % 4;
            if (_jHit[4]) _jCur = (_jCur + 1) % 4;
            if (_jHit[1]) _jTyped[_jCur] = (_jTyped[_jCur] + 1) % 10;
            if (_jHit[2]) _jTyped[_jCur] = (_jTyped[_jCur] + 9) % 10;
            if (_jHit[5])
            {
                bool ok = true;
                for (int i = 0; i < 4; i++) ok &= _jTyped[i] == _jPin[i];
                if (ok) { _jPhase = 1; _jWrong = 0f; }
                else _jWrong = 1.6f;
            }
            string pin = "", typed = "";
            for (int i = 0; i < 4; i++)
            {
                pin += _jPin[i];
                typed += i == _jCur ? "[" + _jTyped[i] + "]" : " " + _jTyped[i] + " ";
            }
            body = "eDZIENNIK — LOGOWANIE\nKarteczka na monitorze: „hasło " + pin + "”\n\n" + typed + "\n\n"
                + (_jWrong > 0f ? "Błędne hasło. Karteczka nie kłamie!" : "↑↓ cyfra   ←→ pole   Enter zaloguj") + "\nE odejdź od laptopa";
        }
        else
        {
            bool done = _jSeqAt >= _jSeq.Length;
            if (!done)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (!_jHit[k + 1]) continue;
                    if (_jSeq[_jSeqAt] == k) _jSeqAt++;
                    else { _jSeqAt = 0; _jWrong = 1.2f; }
                    break;
                }
            }
            else if (_jHit[5]) { link.Act(LessonMatch.ActFixed); _jHit[5] = false; }
            string seq = "";
            for (int i = 0; i < _jSeq.Length; i++) seq += (i < _jSeqAt ? "✔" : JArrow[_jSeq[i]]) + "  ";
            body = "RZUTNIK: BRAK SYGNAŁU\nKombinacja serwisowa z naklejki na obudowie:\n\n" + seq.TrimEnd() + "\n\n"
                + (done ? "Sygnał wraca! Enter — restart rzutnika" : _jWrong > 0f ? "Pomyłka! Rzutnik zawiesił się, od nowa." : "Wciskaj strzałki po kolei")
                + "\nE odejdź od laptopa";
        }
        _jMini.Text = body;
        _jMini.Modulate = _jWrong > 0f ? new Color("ff9a8a") : Colors.White;
    }
}
