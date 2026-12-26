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
    public readonly Exam Exam_ = new();
    public Inspection Inspect = null!;
    public Inspector Inspector = null!;
    public readonly Regulator Regulator = new();
    public Football Match = null!;
    public Pitch Pitch = null!;
    public Footballers Players = null!;
    public Coach Coach = null!;
    public Library Desk = null!;
    public ReadingRoom Reading = null!;
    public Librarian Librarian = null!;
    public Party Host = null!;
    public PartyRoom Table = null!;
    public Tutor Tutor = null!;
    public PubRoom Pub = null!;
    public Cloakroom Cloak = null!;
    public Yard Yard = null!;
    public AfterParty After = null!;
    public SoberRoom Sober = null!;
    public RainbowLand Rainbow = null!;
    public readonly Rules Rules = new();

    IModule[] _modules = Array.Empty<IModule>();
    Vector2 _look;
    bool _windowPressed, _pouchPressed, _jumpPressed;
    int _answer, _mark;
    int _pending = -1; // lekcja, na którą idziemy po wyjściu ze sklepiku; -1 = menu
    float _phaseTime;
    Dev? _dev;
    OnlineRoom? _online;
    LevelConfig? _beforeOnline;

    public void OpenOnline()
    {
        if (_online != null || G.S.Phase != GamePhase.Menu) return;
        _beforeOnline = G.Level;
        ResetAll(Levels.All[0]);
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
        G.Level = _beforeOnline!;
        _beforeOnline = null;
        Hud.Visible = Player.Visible = Students.Visible = Teacher.Visible = true;
        Player.Cam.Current = true;
        ToMenu();
    }
    TestMode? _test;    // tylko z testuj.bat

    /// Na pierwszej lekcji dłużej, bo gracz czyta sterowanie. Spacja lub Enter pomija.
    static float IntroTime => G.Level.Index == 0 || G.Level.Where is Place.Library or Place.Party ? 7f : 4.5f;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _dev = Dev.FromArgs(this);
        SaveData.ReadOnly = _dev != null;
        if (_dev == null) SaveData.Load();
        if (_dev == null && TestMode.Wanted) _test = new TestMode(this);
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
        Inspect = new Inspection(this);
        Inspector = new Inspector { Name = "Hospitant" };
        Match = new Football(this);
        Pitch = new Pitch { Name = "Boisko" };
        Players = new Footballers { Name = "Zawodnicy" };
        Coach = new Coach { Name = "Trener" };
        Desk = new Library(this);
        Reading = new ReadingRoom { Name = "Czytelnia" };
        Librarian = new Librarian { Name = "Bibliotekarka" };
        Host = new Party(this);
        Table = new PartyRoom { Name = "Wigilia" };
        Tutor = new Tutor { Name = "Opiekun" };
        Pub = new PubRoom { Name = "Knajpa" };
        Cloak = new Cloakroom { Name = "Szatnia" };
        Yard = new Yard { Name = "Plac" };
        After = new AfterParty { Name = "Impreza" };
        Sober = new SoberRoom { Name = "Wytrzezwialka" };
        Rainbow = new RainbowLand { Name = "TeczowaKraina" };
        _modules = new IModule[] { Events, Exam_, Player, Smoke, Room, Students, Teacher, Regulator, Inspect, Inspector, Match, Pitch, Players, Coach, Desk, Reading, Librarian, Host, Table, Tutor, Shop, Pub, Cloak, Yard, After, Sober, Rainbow, Finale, Hud, Sound };
        foreach (var m in _modules) if (m is Node n) AddChild(n);
        foreach (var m in _modules) m.Build();
        Teacher.ChalkTip = Room.ChalkTip;
        Teacher.Desk = Desk;
        Teacher.Host = Host;
        Player.Students = Students;
        Player.Teacher = Teacher;
        Shop.ReturnCam = Player.Cam;
        Hud.PendingLevel = () => _pending;
        Hud.ShopLine = () => (Shop.Line, Shop.LineTime);

        Bus.Puffed += Rules.OnPuffed;
        Bus.Noise += Rules.OnNoise;
        Bus.UiContinue += Continue;
        Bus.UiNewGame += () => { SaveData.NewRun(); _test?.Stock(); Continue(); };
        Bus.UiResume += Resume;
        Bus.UiRestart += () => { if (G.S.Phase != GamePhase.Won) StartLevel(G.Level.Index); };      // zaliczonej się nie powtarza
        Bus.UiNext += () => { if (G.P.On) PlayCloakroom(); else GoOn(); };
        Bus.UiShop += () => OpenShop(G.S.Phase == GamePhase.Menu ? -1 : G.Level.Index);
        Bus.UiLeaveShop += () => { if (G.S.Phase != GamePhase.Shop) return; if (_pending >= 0) StartLevel(_pending); else ToMenu(); };
        Bus.UiBuy += id => { if (G.S.Phase == GamePhase.Shop) Bus.RaiseBuyResult(id, Inventory.TryBuy(id)); };
        Bus.PelletHit += Rules.OnPelletHit;
        Bus.InhaleStarted += Exam_.OnInhale;
        Bus.Puffed += Exam_.OnPuffed;
        Bus.UiMenu += ToMenu;
        Bus.UiQuit += () => { SaveData.Save(); GetTree().Quit(); };

        _test?.Build();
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

    static int Last => Levels.All.Length - 1;   // egzamin

    /// Z menu: tam, gdzie stoi semestr. Cofnąć się nie da, a po zakończeniu zostaje tylko nowa gra.
    void Continue()
    {
        if (!SaveData.Arrived) { ResetAll(Levels.All[0]); Finale.PlayArrival(); return; }
        int next = SaveData.Current;
        if (next >= 0) BeforeLesson(next, StartLevel); else PlayFinale(SaveData.Quit ? EndingKind.Rzucilem : EndingKind.Zastepstwo);
    }

    /// Po zaliczonej lekcji: sklepik i następna niezaliczona, a po ostatniej zakończenie.
    public void GoOn()
    {
        int next = G.Level.Index >= Last ? -1 : SaveData.NextFrom(G.Level.Index + 1);
        if (next >= 0) BeforeLesson(next, OpenShop); else PlayFinale(EndingKind.Zastepstwo);
    }

    // Także po wyjściu do menu na ekranie wyniku WF-u. Przerwanej sceny nie zaliczamy.
    void BeforeLesson(int next, Action<int> proceed)
    {
        if (SaveData.KapusSeen || next != Levels.FirstSnitch)
        {
            proceed(next);
            return;
        }
        Finale.PlayKapus(() =>
        {
            SaveData.KapusSeen = true;
            SaveData.Save();
            proceed(next);
        });
    }

    public void PauseNow() => Pause();       // dla Dev

    void Pause() => SetPhase(GamePhase.Paused);

    void Resume()
    {
        if (G.S.Phase == GamePhase.Paused) SetPhase(GamePhase.Playing);
    }

    public void PlayFinale(EndingKind kind)
    {
        ResetAll(Levels.All[Last]);
        Finale.Play(kind);
    }

    /// Po Wigilii, zanim gracz wejdzie do sklepiku przed egzaminem: co znaleziono w szatni.
    public void PlayCloakroom() => Finale.PlayCloakroom();

    /// Reset wszystkich modułów pod podaną konfigurację, bez zmiany fazy (dla Finale).
    public void ResetFor(LevelConfig cfg) => ResetAll(cfg);

    void ResetAll(LevelConfig cfg)
    {
        G.Level = cfg = Mode.Apply(cfg);
        var s = G.S;
        s.TimeLeft = cfg.Duration;
        s.Suspicion = s.Goal = 0;
        s.Score = s.Combo = s.Puffs = 0;
        s.CaughtReason = "";
        s.CaughtLine = cfg.CaughtLines.Length > 0 ? cfg.CaughtLines[0] : "";
        s.GoalReached = false;
        s.Watch = s.SensorHeat = 0;
        Rules.Reset();
        foreach (var m in _modules) m.ResetForLevel(cfg);
        // Boisko stoi w tym samym miejscu co sala, więc naraz widać tylko jedno.
        bool pitch = cfg.Where == Place.Pitch;
        Room.Visible = !pitch;
        Students.Visible = cfg.Where is Place.Room or Place.Library;     // na Wigilii przy stole siedzi obsada z PartyRoom
        if (cfg.Where != Place.Room) Teacher.Visible = false;
        Player.Cam.Environment = Pitch.Env;
    }

    public void ToMenu()
    {
        // Finale podmienia G.Level na własne konfiguracje spoza Levels.All
        ResetAll(Phases.Away(G.S.Phase) && G.S.Phase != GamePhase.Shop ? Levels.All[Last] : G.Level);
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

    int _caughtN = (int)(Time.GetTicksUsec() % 3);     // kolejne wpadki dostają kolejne kwestie

    public void SetPhase(GamePhase p)
    {
        var old = G.S.Phase;
        G.S.Phase = p;
        if (p == GamePhase.Caught && G.Level.CaughtLines.Length > 0) G.S.CaughtLine = G.Level.CaughtLines[_caughtN++ % G.Level.CaughtLines.Length];
        if (!(old == GamePhase.Paused && p == GamePhase.Playing)) _phaseTime = 0;
        _windowPressed = _pouchPressed = _jumpPressed = false;
        _answer = _mark = 0;
        _look = Vector2.Zero;
        bool capture = p is GamePhase.Playing or GamePhase.Intro or GamePhase.Ending;
        if (!Phases.Away(p) && p != GamePhase.Paused)
        {
            if (Phases.Away(old)) Player.Tick(0f);      // po scence kamera od razu stoi na miejscu, bez klatki ze starego ujęcia
            Player.Cam.Current = true;
        }
        if (_dev == null) Input.MouseMode = capture ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        Bus.RaisePhase(old, p);
    }

    public override void _Input(InputEvent e)
    {
        if (_online != null) { _online.Handle(e); return; }
        if (_dev != null) return;
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured) _look += mm.Relative;
        if (_test != null && _test.Key(e)) { GetViewport().SetInputAsHandled(); return; }
        var phase = G.S.Phase;
        if (phase == GamePhase.Ending && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Finale.Skip();
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode == Key.Q) _windowPressed = true;
        else if (k.PhysicalKeycode == Key.Key2) _pouchPressed = true;
        else if (phase == GamePhase.Playing && G.B.On && k.PhysicalKeycode == Key.Space) _jumpPressed = true;
        else if (phase == GamePhase.Playing && G.X.On && k.PhysicalKeycode is Key.A or Key.B or Key.C or Key.D) _mark = 1 + (int)(k.PhysicalKeycode - Key.A);
        else if ((phase is GamePhase.Playing or GamePhase.Ending) && (k.PhysicalKeycode is Key.A or Key.Left)) _answer = 1;
        else if ((phase is GamePhase.Playing or GamePhase.Ending) && (k.PhysicalKeycode is Key.D or Key.Right)) _answer = 2;
        else if (phase == GamePhase.Shop && k.PhysicalKeycode == Key.Escape) Bus.RaiseUiLeaveShop();
        else if (phase == GamePhase.Ending && k.PhysicalKeycode is Key.Space or Key.Enter && phase == GamePhase.Ending) Finale.Skip();
        else if (phase == GamePhase.Ending && k.PhysicalKeycode == Key.Escape) ToMenu();
        else if (k.PhysicalKeycode is Key.Escape or Key.P)
        {
            if (phase == GamePhase.Playing) Pause();
            else if (phase == GamePhase.Paused) Resume();
            else return;
            GetViewport().SetInputAsHandled();
        }
        else if (k.PhysicalKeycode == Key.R && phase is GamePhase.Caught or GamePhase.TimeUp && _phaseTime > 1f) StartLevel(G.Level.Index);
        else if (phase == GamePhase.Intro && _phaseTime > 0.6f && k.PhysicalKeycode is Key.Space or Key.Enter && phase == GamePhase.Intro) SetPhase(GamePhase.Playing);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && _dev == null && _online == null && G.S.Phase == GamePhase.Playing) Pause();
    }

    void ReadInput()
    {
        var i = G.In;
        i.Look = _look; _look = Vector2.Zero;
        i.WindowPressed = _windowPressed; _windowPressed = false;
        i.PouchPressed = _pouchPressed; _pouchPressed = false;
        i.JumpPressed = _jumpPressed; _jumpPressed = false;
        i.Answer = _answer; _answer = 0;
        i.Mark = _mark; _mark = 0;
        i.Tube = Input.IsPhysicalKeyPressed(Key.Key1) || Input.IsMouseButtonPressed(MouseButton.Middle);
        bool space = Input.IsPhysicalKeyPressed(Key.Space);
        i.Phone = G.X.On && space;
        i.Inhale = Input.IsMouseButtonPressed(MouseButton.Left) || space && !G.X.On && !G.B.On;
        i.Move = (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1f : 0f);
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
        if (G.B.On)
        {
            // Na bramce nie ma okna, ławki ani spluwki. Zostaje F, tylko macha się samymi rękami.
            var i = G.In;
            i.WindowPressed = i.Duck = i.Tube = false;
        }
        Events.Tick(dt);
        Player.Tick(dt);
        Exam_.Tick(dt);
        Smoke.Tick(dt);
        if (!G.B.On)
        {
            Room.Tick(dt);
            Students.Tick(dt);
            if (!G.L.On && !G.P.On) Teacher.Tick(dt);
            Regulator.Tick(dt);
        }
        Desk.Tick(dt);
        Reading.Tick(dt);
        Librarian.Tick(dt);
        Host.Tick(dt);
        Table.Tick(dt);
        Tutor.Tick(dt);
        Inspect.Tick(dt);
        Inspector.Tick(dt);
        Match.Tick(dt);
        Pitch.Tick(dt);
        Players.Tick(dt);
        Coach.Tick(dt);
        Shop.Tick(dt);
        Pub.Tick(dt);
        Cloak.Tick(dt);
        Yard.Tick(dt);
        After.Tick(dt);
        Sober.Tick(dt);
        Rainbow.Tick(dt);
        Finale.Tick(dt);
        if (G.S.Phase == GamePhase.Intro && _phaseTime >= IntroTime) SetPhase(GamePhase.Playing);
        else if (G.S.Phase == GamePhase.Playing)
        {
            _test?.BeforeRules();
            var next = Rules.Tick(dt);
            if (next == GamePhase.Won && Rules.Clean && (SaveData.Seen(EndingKind.Zastepstwo) || SaveData.Seen(EndingKind.Piwo) || SaveData.Seen(EndingKind.Wytrzezwialka)))
            {
                SaveData.Quit = true;
                SaveData.Save();
                PlayFinale(EndingKind.Rzucilem);
            }
            else if (next != GamePhase.Playing)
            {
                SetPhase(next);
            }
        }
        Hud.Tick(dt);
        Sound.Tick(dt);
    }
}
