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
    public readonly Rules Rules = new();

    IModule[] _modules = Array.Empty<IModule>();
    Vector2 _look;
    bool _windowPressed;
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
        _modules = new IModule[] { Player, Smoke, Room, Students, Teacher, Hud, Sound };
        foreach (var m in _modules) AddChild((Node)m);
        foreach (var m in _modules) m.Build();
        Teacher.ChalkTip = Room.ChalkTip;

        Bus.Puffed += Rules.OnPuffed;
        Bus.Noise += Rules.OnNoise;
        Bus.UiStartLevel += StartLevel;
        Bus.UiResume += () => { if (G.S.Phase == GamePhase.Paused) SetPhase(GamePhase.Playing); };
        Bus.UiRestart += () => StartLevel(G.Level.Index);
        Bus.UiNext += () => StartLevel(Mathf.Min(G.Level.Index + 1, Levels.All.Length - 1));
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
        Rules.Reset();
        foreach (var m in _modules) m.ResetForLevel(cfg);
    }

    public void ToMenu()
    {
        ResetAll(G.Level);
        SetPhase(GamePhase.Menu);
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
        _windowPressed = false;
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
        Player.Tick(dt);
        Smoke.Tick(dt);
        Room.Tick(dt);
        Students.Tick(dt);
        Teacher.Tick(dt);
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
