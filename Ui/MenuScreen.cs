using Godot;

namespace OstatniaLawka;

/// Menu: zeszyt po lewej, żywa sala widoczna po prawej. Gra idzie jednym ciągiem, więc lekcji się nie wybiera: plan tylko pokazuje, co już za graczem.
public partial class MenuScreen : UiScreen
{
    readonly LessonRow[] _rows = new LessonRow[Levels.All.Length];
    MenuTitle _title = null!;
    Control _plan = null!;
    SettingsPage _settings = null!;
    Label _tagline = null!;
    VBoxContainer _side = null!;
    InkButton _start = null!, _fresh = null!, _shop = null!, _options = null!;
    Label _marks = null!, _hint = null!;
    WalletTag _wallet = null!;
    ModePick _mode = null!;
    const float ListY = 74f, SideX = 62f, SideY = 502f, SideW = 268f, MainH = 56f, BtnH = 42f, Gap = 2f;
    float _askLeft;     // tyle jeszcze czeka pytanie „Na pewno?” na przycisku nowej gry

    public override void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var book = UiKit.Place(new NotebookSpread(), 0f, 0.5f, 26f, -NotebookSpread.H * 0.5f, NotebookSpread.W, NotebookSpread.H);
        AddChild(book);

        _title = UiKit.Place(new MenuTitle(), 0f, 0f, 64f, 22f, MenuTitle.W, MenuTitle.H);
        book.AddChild(_title);

        _side = UiKit.Place(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, SideX, SideY, SideW, MainH + 5f * (BtnH + Gap));
        _side.AddThemeConstantOverride("separation", (int)Gap);
        book.AddChild(_side);
        _start = AddBtn(_side, "Nowa gra", true, Begin, 30);
        _start.CustomMinimumSize = new Vector2(110f, MainH);
        _fresh = Small("Nowa gra", StartOver);
        Small("Multiplayer", () => ((Game)GetTree().CurrentScene).OpenOnline());
        _shop = Small("Sklepik", Bus.RaiseUiShop);
        _options = Small("Ustawienia", OpenSettings);
        Small("Wyjdź", Bus.RaiseUiQuit);
        _fresh.FocusExited += Forget;
        // portfel siedzi w przycisku "Sklepik", więc jest z nim w jednym wierszu niezależnie od czcionki
        _wallet = UiKit.Place(new WalletTag(), 1f, 0.5f, -WalletTag.W, -WalletTag.H * 0.5f, WalletTag.W, WalletTag.H);
        _shop.AddChild(_wallet);

        const float px = NotebookSpread.Spine + 34f, pw = 440f;
        _plan = UiKit.Place(new Control { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, px, 20f, pw, 760f);
        book.AddChild(_plan);
        _plan.AddChild(UiKit.Place(UiKit.Lbl("Plan zajęć", 34, UiKit.Ink, UiKit.HandBold), 0f, 0f, 0f, 4f, pw - ModePick.W, 60f));
        _mode = UiKit.Place(new ModePick { Stepped = StepMode }, 0f, 0f, pw - ModePick.W, 4f, ModePick.W, ModePick.H);
        _mode.FocusEntered += Describe;
        _mode.FocusExited += Describe;
        _plan.AddChild(_mode);

        var list = UiKit.Place(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, 0f, ListY, pw, LessonRow.RowH * _rows.Length);
        list.AddThemeConstantOverride("separation", 0);
        _plan.AddChild(list);
        for (int i = 0; i < _rows.Length; i++) list.AddChild(_rows[i] = new LessonRow { Cfg = Levels.All[i] });
        // przełącznik poziomu jest nad główną akcją
        _start.FocusNeighborTop = _start.GetPathTo(_mode);
        _mode.FocusNeighborBottom = _mode.GetPathTo(_start);

        // pod planem: opis bieżącej lekcji (do 2 wierszy), średnia, zakończenia (do 2 wierszy) i zasada na samym dole strony
        float under = ListY + LessonRow.RowH * _rows.Length;
        _tagline = UiKit.Place(UiKit.Lbl("", 24, UiKit.RedPen, UiKit.Hand), 0f, 0f, 4f, under + 8f, pw - 8f, 74f);
        _tagline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _plan.AddChild(_tagline);
        _marks = UiKit.Place(UiKit.Lbl("", 24, UiKit.Ink, UiKit.HandBold), 0f, 0f, 4f, under + 84f, pw - 8f, 38f);
        _plan.AddChild(_marks);
        _hint = UiKit.Place(UiKit.Lbl("", 20, UiKit.InkSoft), 0f, 0f, 4f, 722f, pw - 8f, 34f);
        _plan.AddChild(_hint);
        _endings = UiKit.Place(UiKit.Lbl("", 20, UiKit.InkSoft, UiKit.Hand), 0f, 0f, 4f, under + 128f, pw - 8f, 62f);
        _endings.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _plan.AddChild(_endings);

        _settings = UiKit.Place(new SettingsPage(), 0f, 0f, px, 24f, 420f, 700f);
        book.AddChild(_settings);
        _settings.Build(() =>
        {
            if (!Accepts) return;
            Bus.RaiseUiClick();
            CloseSettings();
        }, () => Refresh(true));
        _settings.Visible = false;
    }

    protected override void OnOpen()
    {
        _settings.Visible = false;
        _plan.Visible = true;
        _plan.Modulate = _settings.Modulate = Colors.White;
        Refresh(false);
        _start.GrabFocus();

        Position = new Vector2(-NotebookSpread.W - 60f, 0f);
        Anim().TweenProperty(this, "position:x", 0f, 0.55).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    protected override void OnClosed() => _settings.Flush();

    InkButton Small(string text, System.Action act)
    {
        var b = AddBtn(_side, text, false, act, 22);
        b.CustomMinimumSize = new Vector2(110f, BtnH);
        b.Alignment = HorizontalAlignment.Left;
        return b;
    }

    /// Semestr w toku: jest do czego wracać i w co się zaopatrzyć. Przed przyjazdem i po zakończeniu zostaje tylko nowa gra.
    static bool Running => SaveData.Arrived && !SaveData.Finished;

    /// Wszystko, co menu bierze z zapisu: przyciski, portfel, plan z ocenami, średnia, zakończenia i tryb.
    void Refresh(bool live)
    {
        Forget();
        bool running = Running;
        _start.Text = running ? "Kontynuuj" : "Nowa gra";
        _fresh.Visible = _shop.Visible = _wallet.Visible = running;
        _wallet.Fill(Inventory.Money, live);
        int now = SaveData.Finished ? -1 : SaveData.Current;
        for (int i = 0; i < _rows.Length; i++) _rows[i].Fill(SaveData.Stars(i), i == now);
        _marks.Text = SaveData.Average > 0f ? $"Średnia ocen: {SaveData.AverageText}" : "";
        _marks.AddThemeColorOverride("font_color", SaveData.MayStay ? UiKit.GreenPen : UiKit.Ink);
        _hint.Text = SaveData.Finished ? "Semestr skończony. Można tylko od nowa." : "Zajęcia idą po kolei, powtórek nie ma.";
        FillEndings();
        _mode.QueueRedraw();
        Describe();
    }

    public void Money(int zl)
    {
        if (Active) _wallet.Fill(zl, true);
    }

    public void Tick(float dt)
    {
        _title.Tick(dt);
        _settings.Tick(dt);
        if (_askLeft > 0f && (_askLeft -= dt) <= 0f) Forget();
    }

    /// Czerwony opis pod planem: bieżącej lekcji albo trybu, gdy fokus jest na przełączniku (najechanie myszą też go tam przenosi).
    void Describe()
    {
        int now = SaveData.Finished ? -1 : SaveData.Current;
        _marks.Visible = !_mode.HasFocus();        // opis trybu ma trzy wiersze i zajmuje jej miejsce
        _tagline.Text = _mode.HasFocus() ? Mode.Note : now >= 0 ? Levels.All[now].Tagline : SaveData.Finished ? "Wszystko zaliczone. Do zobaczenia w październiku." : "Egzamin zdany. Ktoś jeszcze czeka przy drzwiach.";
    }

    void StepMode(int dir)
    {
        if (!Accepts) return;
        int n = Mode.Names.Length;
        Mode.Now = (Difficulty)(((int)Mode.Now + dir + n) % n);
        Bus.RaiseUiClick();
        SaveData.Save();
        _mode.QueueRedraw();
        Describe();
    }

    void Begin()
    {
        if (Running) Bus.RaiseUiContinue(); else Bus.RaiseUiNewGame();
    }

    /// Nowa gra w trakcie semestru kasuje oceny i plecak, więc przycisk najpierw pyta, a drugi klik potwierdza.
    void StartOver()
    {
        if (_askLeft > 0f) { Bus.RaiseUiNewGame(); return; }
        _askLeft = 5f;
        _fresh.Text = "Na pewno?";
        _tagline.Text = "Przepadną oceny, kasa i plecak. Zakończenia zostają.";
    }

    void Forget()
    {
        if (_askLeft <= 0f && _fresh.Text == "Nowa gra") return;
        _askLeft = 0f;
        _fresh.Text = "Nowa gra";
        Describe();
    }

    void OpenSettings()
    {
        _settings.Load();
        _plan.Visible = false;
        _settings.Visible = true;
        _settings.FocusFirst();
        Position = Vector2.Zero;
        FadeIn(Anim(), _settings, 0.0, 0.18);
    }

    void CloseSettings()
    {
        _settings.Flush();
        _settings.Visible = false;
        _plan.Visible = true;
        _options.GrabFocus();
        Position = Vector2.Zero;
        FadeIn(Anim(), _plan, 0.0, 0.18);
    }

    /// Do zrzutów (Dev), przy otwartym menu: strona ustawień, a z ask = true od razu z pytaniem o reset.
    public void DebugSettings(bool ask)
    {
        OpenSettings();
        if (ask) _settings.Ask();
    }

    /// Do zrzutów (Dev): zapis zmienił się przy otwartym menu.
    public void DebugRefresh() => Refresh(false);

    /// Do zrzutów (Dev): pytanie na przycisku nowej gry.
    public void DebugStartOver() => StartOver();

    /// Do zrzutów (Dev): fokus na przełączniku poziomu, więc pod listą widać opis trybu.
    public void DebugMode()
    {
        _mode.GrabFocus();
        _mode.QueueRedraw();
        Describe();
    }

    Label _endings = null!;

    /// Ile zakończeń gracz już widział i jedna podpowiedź do pierwszego brakującego.
    /// "Rzuciłem" da się zrobić dopiero po którymś z dwóch zwykłych zakończeń, więc jego podpowiedź jest ostatnia.
    void FillEndings()
    {
        int n = SaveData.EndingsSeen;
        string tip = !SaveData.Seen(EndingKind.Zastepstwo) ? $" Od średniej {SaveData.GradeText(SaveData.StayFrom)} można zostać."
            : !SaveData.Seen(EndingKind.Piwo) && !SaveData.Seen(EndingKind.Wytrzezwialka) ? " Po egzaminie można też iść na piwo."
            : !SaveData.Seen(EndingKind.Piwo) || !SaveData.Seen(EndingKind.Wytrzezwialka) ? " Gufer przyjmie też inną odpowiedź."
            : !SaveData.Seen(EndingKind.Rzucilem) ? " A gdyby na egzaminie mieć komplet bez ani jednego bucha?" : "";
        _endings.Text = n == 0 ? $"Od średniej {SaveData.GradeText(SaveData.StayFrom)} profesor proponuje zostać." : $"Zakończenia: {n} z {SaveData.EndingsAll}.{tip}";
    }
}
