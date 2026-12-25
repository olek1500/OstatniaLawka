using System;
using Godot;

namespace OstatniaLawka;

/// Składa moduły, pilnuje faz i kolejności aktualizacji. Jedyny węzeł z _Process i _Input.
public partial class Game : Node3D
{
    public PlayerRig Player = null!;
    public SmokeSystem Smoke = null!;
    public Classroom Room = null!;
    public Students Students = null!;
    public Teacher Teacher = null!;
    public Hud Hud = null!;
    public AudioDirector Sound = null!;
    public ShopRoom Shop = null!;
    public EventDirector Events = null!;
    public Finale Finale = null!;
    public readonly Rules Rules = new();

    IModule[] _modules = Array.Empty<IModule>();
    Vector2 _look;
    bool _windowPressed, _pouchPressed;
    int _answer;
    int _pending = -1; // lekcja, na którą idziemy po wyjściu ze sklepiku; -1 = menu
    float _phaseTime;
    Dev? _dev;
    OnlineRoom? _online;

    public void OpenOnline()
    {
        if (_online != null || G.S.Phase != GamePhase.Menu) return;
        Hud.Visible = false;
        _online = new OnlineRoom(this);
        AddChild(_online);
        _online.Open();
    }

    public void CloseOnline()
    {
        if (_online == null) return;
        _online.QueueFree();
        _online = null;
        Hud.Visible = Player.Visible = Students.Visible = Teacher.Visible = true;
        Player.Cam.Current = true;
        ToMenu();
    }

    /// Na pierwszej lekcji dłużej, bo gracz czyta sterowanie. Spacja lub Enter pomija.
    static float IntroTime => G.Level.Index == 0 ? 7f : 4.5f;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _dev = Dev.FromArgs(this);
        SaveData.ReadOnly = _dev != null;
        if (_dev == null) SaveData.Load();
        G.Rng = new Random(_dev?.Seed ?? System.Environment.TickCount);

        Player = new PlayerRig { Name = "Gracz" };
        Smoke = new SmokeSystem { Name = "Dym" };
        Room = new Classroom { Name = "Sala" };
        Students = new Students { Name = "Studenci" };
        Teacher = new Teacher { Name = "Prowadzacy" };
        Hud = new Hud { Name = "Hud" };
        Sound = new AudioDirector { Name = "Dzwiek" };
        Shop = new ShopRoom { Name = "Sklepik" };
        Events = new EventDirector(this);
        Finale = new Finale { Name = "Final", G_ = this };
        _modules = new IModule[] { Events, Player, Smoke, Room, Students, Teacher, Shop, Finale, Hud, Sound };
        foreach (var m in _modules) if (m is Node n) AddChild(n);
        foreach (var m in _modules) m.Build();
        Teacher.ChalkTip = Room.ChalkTip;
        Player.Students = Students;
        Player.Teacher = Teacher;
        Shop.ReturnCam = Player.Cam;
        Hud.PendingLevel = () => _pending;
        Hud.ShopLine = () => (Shop.Line, Shop.LineTime);

        Bus.Puffed += Rules.OnPuffed;
        Bus.Noise += Rules.OnNoise;
        Bus.UiStartLevel += Begin;
        Bus.UiResume += Resume;
        Bus.UiRestart += Restart;
        Bus.UiNext += () => { if (G.Level.Index == Exam) PlayFinale(EndingKind.Zastepstwo); else OpenShop(Mathf.Min(G.Level.Index + 1, Levels.All.Length - 1)); };
        Bus.UiShop += () => OpenShop(G.S.Phase == GamePhase.Menu ? -1 : G.Level.Index);
        Bus.UiLeaveShop += () => { if (G.S.Phase != GamePhase.Shop) return; if (_pending >= 0) Begin(_pending); else ToMenu(); };
        Bus.UiBuy += id => { if (G.S.Phase == GamePhase.Shop) Bus.RaiseBuyResult(id, Inventory.TryBuy(id)); };
        Bus.PelletHit += Rules.OnPelletHit;
        Bus.InhaleStarted += Rules.OnInhale;
        Bus.QuestionAnswered += Rules.OnAnswered;
        Bus.UiMenu += ToMenu;
        Bus.UiQuit += () => { SaveData.Save(); GetTree().Quit(); };

        ApplySettings();
        ToMenu();
        _dev?.Start();
    }

    void ApplySettings()
    {
        Sound.SetVolume(SaveData.Volume);
        Player.MouseSensitivity = SaveData.Sensitivity;
        if (_dev != null) return;
        var want = SaveData.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        var have = DisplayServer.WindowGetMode();
        bool full = have is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (full != SaveData.Fullscreen) DisplayServer.WindowSetMode(want);
    }

    const int Exam = 4;
    GamePhase _resume = GamePhase.Playing;   // dokąd wraca pauza: lekcja albo epilog

    public void PauseNow() => Pause();       // dla Dev

    void Pause()
    {
        _resume = G.S.Phase;
        SetPhase(GamePhase.Paused);
    }

    void Resume()
    {
        if (G.S.Phase == GamePhase.Paused) SetPhase(_resume);
    }

    void Restart()
    {
        if (G.S.Phase == GamePhase.Paused && _resume == GamePhase.Epilogue) Finale.RestartEpilogue();
        else Begin(G.Level.Index);
    }

    /// Start lekcji wybrany przez gracza. Po trzecim oblanym egzaminie zamiast niego jest poprawka.
    void Begin(int i)
    {
        if (i == Exam && SaveData.ExamFails >= 3) PlayFinale(EndingKind.Wrzesien);
        else StartLevel(i);
    }

    public void PlayFinale(EndingKind kind)
    {
        ResetAll(Levels.All[Exam]);
        Finale.Play(kind);
    }

    /// Reset wszystkich modułów pod podaną konfigurację, bez zmiany fazy (dla Finale).
    public void ResetFor(LevelConfig cfg) => ResetAll(cfg);

    void ResetAll(LevelConfig cfg)
    {
        G.Level = cfg;
        var s = G.S;
        s.TimeLeft = cfg.Duration;
        s.Suspicion = s.Goal = 0;
        s.Score = s.Combo = s.Puffs = 0;
        s.CaughtReason = "";
        s.GoalReached = false;
        s.Watch = s.SensorHeat = 0;
        Rules.Reset();
        foreach (var m in _modules) m.ResetForLevel(cfg);
    }

    public void ToMenu()
    {
        // Finale podmienia G.Level na własne konfiguracje spoza Levels.All
        ResetAll(Phases.Away(G.S.Phase) && G.S.Phase != GamePhase.Shop || _resume == GamePhase.Epilogue ? Levels.All[Exam] : G.Level);
        _resume = GamePhase.Playing;
        SetPhase(GamePhase.Menu);
    }

    /// Następna lekcja po wyjściu ze sklepiku albo -1, gdy wraca się do menu.
    public int Pending => _pending;

    public void OpenShop(int nextLevel)
    {
        _pending = nextLevel;
        ResetAll(G.Level);
        SetPhase(GamePhase.Shop);
    }

    public void StartLevel(int i)
    {
        ResetAll(Levels.All[Mathf.Clamp(i, 0, Levels.All.Length - 1)]);
        SetPhase(GamePhase.Intro);
    }

    public void SetPhase(GamePhase p)
    {
        var old = G.S.Phase;
        G.S.Phase = p;
        if (!(old == GamePhase.Paused && p == GamePhase.Playing)) _phaseTime = 0;
        _windowPressed = _pouchPressed = false;
        _answer = 0;
        _look = Vector2.Zero;
        bool capture = p is GamePhase.Playing or GamePhase.Intro or GamePhase.Epilogue or GamePhase.Ending;
        if (!Phases.Away(p) && p != GamePhase.Paused) Player.Cam.Current = true;
        if (_dev == null) Input.MouseMode = capture ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        Bus.RaisePhase(old, p);
    }

    public override void _Input(InputEvent e)
    {
        if (_online != null) { _online.Handle(e); return; }
        if (_dev != null) return;
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured) _look += mm.Relative;
        var phase = G.S.Phase;
        if (phase == GamePhase.Ending && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Finale.Skip();
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode == Key.Q) _windowPressed = true;
        else if (k.PhysicalKeycode == Key.Key2) _pouchPressed = true;
        else if ((phase is GamePhase.Playing or GamePhase.Ending) && (k.PhysicalKeycode is Key.A or Key.Left)) _answer = 1;
        else if ((phase is GamePhase.Playing or GamePhase.Ending) && (k.PhysicalKeycode is Key.D or Key.Right)) _answer = 2;
        else if (phase == GamePhase.Shop && k.PhysicalKeycode == Key.Escape) Bus.RaiseUiLeaveShop();
        else if (phase == GamePhase.Ending && k.PhysicalKeycode is Key.Space or Key.Enter && phase == GamePhase.Ending) Finale.Skip();
        else if (phase == GamePhase.Ending && k.PhysicalKeycode == Key.Escape) ToMenu();
        else if (k.PhysicalKeycode is Key.Escape or Key.P)
        {
            if (phase is GamePhase.Playing or GamePhase.Epilogue) Pause();
            else if (phase == GamePhase.Paused) Resume();
            else return;
            GetViewport().SetInputAsHandled();
        }
        else if (k.PhysicalKeycode == Key.R && phase is GamePhase.Caught or GamePhase.TimeUp && _phaseTime > 1f) Restart();
        else if (phase == GamePhase.Intro && _phaseTime > 0.6f && k.PhysicalKeycode is Key.Space or Key.Enter && phase == GamePhase.Intro) SetPhase(GamePhase.Playing);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && _dev == null && G.S.Phase is GamePhase.Playing or GamePhase.Epilogue) Pause();
    }

    void ReadInput()
    {
        var i = G.In;
        i.Look = _look; _look = Vector2.Zero;
        i.WindowPressed = _windowPressed; _windowPressed = false;
        i.PouchPressed = _pouchPressed; _pouchPressed = false;
        i.Answer = _answer; _answer = 0;
        i.Tube = Input.IsPhysicalKeyPressed(Key.Key1) || Input.IsMouseButtonPressed(MouseButton.Middle);
        i.Inhale = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsPhysicalKeyPressed(Key.Space);
        i.Exhale = Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsPhysicalKeyPressed(Key.E);
        i.Duck = Input.IsPhysicalKeyPressed(Key.Ctrl) || Input.IsPhysicalKeyPressed(Key.S);
        i.Fan = Input.IsPhysicalKeyPressed(Key.F);
    }

    public override void _Process(double delta)
    {
        if (_online != null) { _online.Tick((float)delta); return; }
        if (_dev != null) { _dev.Frame((float)delta); return; }
        ReadInput();
        ApplySettings();
        Step(Mathf.Min((float)delta, 0.05f));
    }

    /// Jeden krok gry. Bot testowy woła go wiele razy na klatkę.
    public void Step(float dt)
    {
        if (G.S.Phase == GamePhase.Paused) return;
        _phaseTime += dt;
        Events.Tick(dt);
        Player.Tick(dt);
        Smoke.Tick(dt);
        Room.Tick(dt);
        Students.Tick(dt);
        Teacher.Tick(dt);
        Shop.Tick(dt);
        Finale.Tick(dt);
        if (G.S.Phase == GamePhase.Intro && _phaseTime >= IntroTime) SetPhase(GamePhase.Playing);
        else if (G.S.Phase == GamePhase.Playing)
        {
            var next = Rules.Tick(dt);
            if (next == GamePhase.TimeUp && G.Level.Index == Exam && Rules.Clean) PlayFinale(EndingKind.Rzucilem);
            else if (next != GamePhase.Playing)
            {
                if (G.Level.Index == Exam && next != GamePhase.Won) { SaveData.ExamFails++; SaveData.Save(); }
                SetPhase(next);
            }
        }
        Hud.Tick(dt);
        Sound.Tick(dt);
    }
}
