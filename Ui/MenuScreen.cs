using Godot;

namespace OstatniaLawka;

/// Menu: zeszyt po lewej, żywa sala widoczna po prawej.
public partial class MenuScreen : UiScreen
{
    readonly LessonRow[] _rows = new LessonRow[Levels.All.Length];
    MenuTitle _title = null!;
    Control _plan = null!;
    SettingsPage _settings = null!;
    Label _tagline = null!;
    InkButton _start = null!, _options = null!;
    WalletTag _wallet = null!;
    ModePick _mode = null!;
    int _chosen = -1;
    const float ListY = 74f;
    bool _freshPick;    // ten klik dopiero wybrał lekcję, więc jej nie zaczyna

    public override void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var book = UiKit.Place(new NotebookSpread(), 0f, 0.5f, 26f, -NotebookSpread.H * 0.5f, NotebookSpread.W, NotebookSpread.H);
        AddChild(book);

        _title = UiKit.Place(new MenuTitle(), 0f, 0f, 64f, 22f, MenuTitle.W, MenuTitle.H);
        book.AddChild(_title);

        var side = UiKit.Place(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, 62f, 484f, 268f, 300f);
        side.AddThemeConstantOverride("separation", 2);
        book.AddChild(side);
        _start = AddBtn(side, "Zacznij", true, StartChosen, 30);
        var online = AddBtn(side, "Multiplayer", false, () => ((Game)GetTree().CurrentScene).OpenOnline());
        online.Alignment = HorizontalAlignment.Left;
        var shop = AddBtn(side, "Sklepik", false, Bus.RaiseUiShop);
        _options = AddBtn(side, "Ustawienia", false, OpenSettings);
        var quit = AddBtn(side, "Wyjdź", false, Bus.RaiseUiQuit);
        shop.Alignment = _options.Alignment = quit.Alignment = HorizontalAlignment.Left;
        // portfel w tym samym wierszu co "Sklepik"
        _wallet = UiKit.Place(new WalletTag(), 0f, 0f, 62f + 268f - WalletTag.W, 484f + 116f + 5f, WalletTag.W, WalletTag.H);
        book.AddChild(_wallet);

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
        for (int i = 0; i < _rows.Length; i++)
        {
            int n = i;
            var row = new LessonRow { Cfg = Levels.All[i] };
            row.FocusEntered += () =>
            {
                _freshPick = _chosen != n && Input.IsMouseButtonPressed(MouseButton.Left);
                Choose(n);
            };
            row.FocusExited += row.QueueRedraw;
            row.Pressed += () => PressRow(n);
            list.AddChild(row);
            _rows[i] = row;
        }
        _rows[0].FocusNeighborTop = _rows[0].GetPathTo(_mode);

        // pod listą: opis lekcji (do 3 wierszy), zakończenia (do 3 wierszy) i klawisze na samym dole strony
        float under = ListY + LessonRow.RowH * _rows.Length;
        _tagline = UiKit.Place(UiKit.Lbl("", 24, UiKit.RedPen, UiKit.Hand), 0f, 0f, 4f, under + 10f, pw - 8f, 108f);
        _tagline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _plan.AddChild(_tagline);
        var hint = UiKit.Place(UiKit.Lbl("Strzałki: wybór lekcji, Enter: start", 20, UiKit.InkSoft), 0f, 0f, 4f, 722f, pw - 8f, 34f);
        _plan.AddChild(hint);
        _endings = UiKit.Place(UiKit.Lbl("", 20, UiKit.InkSoft, UiKit.Hand), 0f, 0f, 4f, under + 126f, pw - 8f, 90f);
        _endings.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _plan.AddChild(_endings);

        _settings = UiKit.Place(new SettingsPage(), 0f, 0f, px, 24f, 420f, 700f);
        book.AddChild(_settings);
        _settings.Build(() =>
        {
            if (!Accepts) return;
            Bus.RaiseUiClick();
            CloseSettings();
        }, () => Refresh(0, true));
        _settings.Visible = false;
    }

    protected override void OnOpen()
    {
        _settings.Visible = false;
        _plan.Visible = true;
        _plan.Modulate = _settings.Modulate = Colors.White;
        // za pierwszym razem najnowsza lekcja, potem ta, z której gracz wraca
        Refresh(_chosen < 0 ? _rows.Length - 1 : G.Level.Index, false);
        _start.GrabFocus();

        Position = new Vector2(-NotebookSpread.W - 60f, 0f);
        Anim().TweenProperty(this, "position:x", 0f, 0.55).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    protected override void OnClosed() => _settings.Flush();

    /// Wszystko, co menu bierze z zapisu: portfel, wiersze, zakończenia, tryb i wybrana lekcja (pick jest przycinany do odblokowanych).
    /// Po resecie postępu pick = 0, bo G.Level może jeszcze być lekcją, która właśnie się zamknęła.
    void Refresh(int pick, bool live)
    {
        _wallet.Fill(Inventory.Money, live);
        int unlocked = Mathf.Clamp(SaveData.Unlocked, 1, _rows.Length);
        for (int i = 0; i < _rows.Length; i++) _rows[i].Fill(SaveData.Best(i), SaveData.Stars(i), i >= unlocked);
        FillEndings();
        _mode.QueueRedraw();
        Choose(Mathf.Clamp(pick, 0, unlocked - 1));
    }

    public void Money(int zl)
    {
        if (Active) _wallet.Fill(zl, true);
    }

    public void Tick(float dt)
    {
        _title.Tick(dt);
        _settings.Tick(dt);
    }

    void Choose(int i)
    {
        _chosen = i;
        for (int k = 0; k < _rows.Length; k++)
        {
            _rows[k].Chosen = k == i;
            _rows[k].QueueRedraw();
        }
        // w dół z przełącznika poziomu wraca się na wybraną lekcję, więc wybór nie przepada
        _mode.FocusNeighborBottom = _mode.GetPathTo(_rows[i]);
        Describe();
    }

    /// Czerwony opis pod listą: wybranej lekcji albo trybu, gdy fokus jest na przełączniku (najechanie myszą też go tam przenosi).
    void Describe() => _tagline.Text = _mode.HasFocus() || _chosen < 0 ? Mode.Note : Levels.All[_chosen].Tagline;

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

    void PressRow(int i)
    {
        if (!Accepts) return;
        if (_freshPick)
        {
            _freshPick = false;
            Bus.RaiseUiClick();
            return;
        }
        Choose(i);
        Bus.RaiseUiClick();
        StartChosen();
    }

    void StartChosen() => Bus.RaiseUiStartLevel(_chosen);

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
        string tip = !SaveData.Seen(EndingKind.Zastepstwo) ? " Po egzaminie można zostać."
            : !SaveData.Seen(EndingKind.Piwo) ? " Po egzaminie można też iść na piwo."
            : !SaveData.Seen(EndingKind.Rzucilem) ? " A gdyby na egzaminie mieć komplet bez ani jednego bucha?" : "";
        _endings.Text = n == 0 ? "" : $"Zakończenia: {n} z {SaveData.EndingsAll}.{tip}";
    }
}
