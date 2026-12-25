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
    public readonly Rules Rules = new();

    IModule[] _modules = Array.Empty<IModule>();
    Vector2 _look;
    bool _windowPressed, _pouchPressed;
    int _answer;
    int _pending = -1; // lekcja, na którą idziemy po wyjściu ze sklepiku; -1 = menu
    float _phaseTime;
    Dev? _dev;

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
        _modules = new IModule[] { Events, Player, Smoke, Room, Students, Teacher, Shop, Hud, Sound };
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
        Bus.UiStartLevel += StartLevel;
        Bus.UiResume += () => { if (G.S.Phase == GamePhase.Paused) SetPhase(GamePhase.Playing); };
        Bus.UiRestart += () => StartLevel(G.Level.Index);
        Bus.UiNext += () => OpenShop(Mathf.Min(G.Level.Index + 1, Levels.All.Length - 1));
        Bus.UiShop += () => OpenShop(G.S.Phase == GamePhase.Menu ? -1 : G.Level.Index);
        Bus.UiLeaveShop += () => { if (G.S.Phase != GamePhase.Shop) return; if (_pending >= 0) StartLevel(_pending); else ToMenu(); };
        Bus.UiBuy += id => { if (G.S.Phase == GamePhase.Shop) Bus.RaiseBuyResult(id, Inventory.TryBuy(id)); };
        Bus.PelletHit += Rules.OnPelletHit;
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
        ResetAll(G.Level);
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
        bool capture = p is GamePhase.Playing or GamePhase.Intro;
        if (_dev == null) Input.MouseMode = capture ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        Bus.RaisePhase(old, p);
    }

    public override void _Input(InputEvent e)
    {
        if (_dev != null) return;
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured) _look += mm.Relative;
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        var phase = G.S.Phase;
        if (k.PhysicalKeycode == Key.Q) _windowPressed = true;
        else if (k.PhysicalKeycode == Key.Key2) _pouchPressed = true;
        else if (phase == GamePhase.Playing && (k.PhysicalKeycode is Key.A or Key.Left)) _answer = 1;
        else if (phase == GamePhase.Playing && (k.PhysicalKeycode is Key.D or Key.Right)) _answer = 2;
        else if (phase == GamePhase.Shop && k.PhysicalKeycode == Key.Escape) Bus.RaiseUiLeaveShop();
        else if (k.PhysicalKeycode is Key.Escape or Key.P)
        {
            if (phase == GamePhase.Playing) SetPhase(GamePhase.Paused);
            else if (phase == GamePhase.Paused) SetPhase(GamePhase.Playing);
            else return;
            GetViewport().SetInputAsHandled();
        }
        else if (k.PhysicalKeycode == Key.R && phase is GamePhase.Caught or GamePhase.TimeUp && _phaseTime > 1f) StartLevel(G.Level.Index);
        else if (phase == GamePhase.Intro && _phaseTime > 0.6f && k.PhysicalKeycode is Key.Space or Key.Enter && phase == GamePhase.Intro) SetPhase(GamePhase.Playing);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && _dev == null && G.S.Phase == GamePhase.Playing) SetPhase(GamePhase.Paused);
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
        if (G.S.Phase == GamePhase.Intro && _phaseTime >= IntroTime) SetPhase(GamePhase.Playing);
        else if (G.S.Phase == GamePhase.Playing)
        {
            var next = Rules.Tick(dt);
            if (next != GamePhase.Playing) SetPhase(next);
        }
        Hud.Tick(dt);
        Sound.Tick(dt);
    }
}
