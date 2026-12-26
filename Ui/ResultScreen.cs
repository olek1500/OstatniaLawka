using Godot;

namespace OstatniaLawka;

/// Strona dzienniczka po lekcji: uwaga (złapany), dzwonek (brak czasu) albo ocena z rozbiciem punktów i zarobkiem.
/// Po wygranej droga na następną lekcję prowadzi przez sklepik.
public partial class ResultScreen : UiScreen
{
    const float W = 800f, H = 664f, X = 70f, Inner = W - X - 44f, TableY = 220f;
    SheetCard _card = null!;
    Label _title = null!, _lesson = null!, _note = null!, _quote = null!, _foot = null!, _word = null!;
    VBoxContainer _body = null!;
    GradeMark _grade = null!;
    SignatureLine _sign = null!;
    ScoreTable _table = null!;
    StampMark _stamp = null!;
    InkButton _next = null!, _again = null!, _shop = null!;
    bool _last;     // egzamin: główny przycisk prowadzi do zakończenia
    GamePhase _kind = GamePhase.Caught;

    public override void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddDim(0.50f);
        _card = UiKit.Place(new SheetCard { MarginX = 48f }, 0.5f, 0.5f, -W * 0.5f, -H * 0.5f, W, H);
        AddChild(_card);

        _title = UiKit.Place(UiKit.Lbl("", 40, UiKit.Ink, UiKit.HandBold), 0f, 0f, X, 30f, 480f, 74f);
        _lesson = UiKit.Place(UiKit.Lbl("", 22, UiKit.InkSoft), 0f, 0f, X + 2f, 108f, 480f, 32f);
        _grade = UiKit.Place(new GradeMark(), 0f, 0f, W - GradeMark.W - 30f, 26f, GradeMark.W, GradeMark.H);
        _body = UiKit.Place(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, X, 212f, Inner, 226f);
        _body.AddThemeConstantOverride("separation", 16);
        _note = UiKit.Lbl("", 36, UiKit.RedPen, UiKit.Hand);
        _note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _note.VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping;   // bez skakania słów między liniami
        _quote = UiKit.Lbl("", 23, UiKit.Ink);
        _quote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.AddChild(_note);
        _body.AddChild(_quote);
        _sign = UiKit.Place(new SignatureLine(), 0f, 0f, W - SignatureLine.W - 40f, 448f, SignatureLine.W, SignatureLine.H);
        _foot = UiKit.Place(UiKit.Lbl("", 22, UiKit.InkSoft), 0f, 0f, X + 2f, 472f, 300f, 66f);
        _table = UiKit.Place(new ScoreTable(), 0f, 0f, X, TableY, ScoreTable.W, ScoreTable.RowH * 8f);
        _stamp = UiKit.Place(new StampMark(), 0f, 0f, W - StampMark.W - 30f, 356f, StampMark.W, StampMark.H);
        _word = UiKit.Place(UiKit.Lbl("", 24, UiKit.RedPen, UiKit.Hand), 0f, 0f, X + ScoreTable.W + 34f, 214f, W - X - ScoreTable.W - 70f, 136f);
        _word.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        foreach (var c in new Control[] { _word, _title, _lesson, _grade, _body, _sign, _foot, _table, _stamp }) _card.AddChild(c);

        var row = UiKit.Place(new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, X, H - 92f, Inner, 60f);
        row.AddThemeConstantOverride("separation", 18);
        _card.AddChild(row);
        _next = AddBtn(row, "Na przerwę", true, GoOn, 24);
        _again = AddBtn(row, "Jeszcze raz", true, Bus.RaiseUiRestart, 24);
        _shop = AddBtn(row, "Sklepik", false, Bus.RaiseUiShop, 24);
        AddBtn(row, "Menu", false, Bus.RaiseUiMenu, 24);
    }

    /// Po egzaminie nie ma następnej lekcji, jest zakończenie. Rozdziela to Game.
    void GoOn() => Bus.RaiseUiNext();

    /// Wołane tuż przed Open(): wybiera wariant strony.
    public void Prepare(GamePhase kind) => _kind = kind;

    protected override void OnOpen()
    {
        var cfg = G.Level;
        bool won = _kind == GamePhase.Won;
        var t = Anim();
        DropIn(t, _card, -5f, 0f);

        string mode = Mode.Now == Difficulty.Normal ? "" : $". Poziom {Mode.Name}.";
        UiKit.SetFit(_lesson, $"{cfg.Subject}, {cfg.Look.Name}{mode}", UiKit.Plain, 22, 480f);
        _table.Visible = won;
        _body.Visible = _sign.Visible = _foot.Visible = !won;
        _stamp.Visible = won && Results.NewBest;
        _last = cfg.Index >= Levels.All.Length - 1;
        // po egzaminie średnia decyduje, co powie profesor
        _word.Visible = won && _last;
        _word.Text = SaveData.MayStay ? $"Średnia {SaveData.AverageText}. Profesor ma propozycję." : $"Średnia {SaveData.AverageText}. Na etat za mało, na piwo w sam raz.";
        _next.Visible = won;
        _next.Text = _last ? "Dalej" : "Na przerwę";
        _shop.Visible = _again.Visible = !won;       // zaliczone zostaje zaliczone, powtórki nie ma
        _again.Primary = !won;
        _again.QueueRedraw();

        if (won) FillWon(t, cfg);
        else FillFailed(t, cfg);
        (won ? _next : _again).GrabFocus();
    }

    void FillWon(Tween t, LevelConfig cfg)
    {
        int stars = Mathf.Clamp(Results.Stars, 1, 3);
        UiKit.SetFit(_title, cfg.Exam ? "Egzamin zdany" : "Zaliczone", UiKit.HandBold, 42, 480f);
        _grade.Fill(stars == 3 ? "5,0" : stars == 2 ? "4,0" : "3,0", stars);
        var rows = cfg.Exam ? new[]
        {
            ("Dobre odpowiedzi", $"{Results.Right} z {ExamState.Count}", false),
            ("Zaglądania do telefonu", $"{Results.Peeks}", false),
            ("Buchy", $"{Results.Puffs}", false),
            ("Premia za czas", $"{Results.TimeBonus}", false),
            ("Razem", $"{Results.Score}", true),
            ("Rekord", $"{Mathf.Max(SaveData.Best(cfg.Index), Results.Score)}", false),
            ("Zarobek", $"+{Results.Money} zł", true),
        } : cfg.Where == Place.Pitch ? new[]
        {
            ("Buchy", $"{Results.Puffs}", false),
            ("Obrony", $"{G.B.Saves}", false),
            ("Wynik meczu", $"{G.B.Scored}:{G.B.Conceded}", false),
            ("Premia za czas", $"{Results.TimeBonus}", false),
            ("Razem", $"{Results.Score}", true),
            ("Rekord", $"{Mathf.Max(SaveData.Best(cfg.Index), Results.Score)}", false),
            ("Zarobek", $"+{Results.Money} zł", true),
        } : cfg.Where == Place.Library ? new[]
        {
            ("Buchy", $"{Results.Puffs}", false),
            ("Poszła po książkę", G.L.Tricks == 1 ? "raz" : $"{G.L.Tricks} razy", false),
            ("Premia za ryzyko", $"{Results.RiskBonus}", false),
            ("Premia za czas", $"{Results.TimeBonus}", false),
            ("Razem", $"{Results.Score}", true),
            ("Rekord", $"{Mathf.Max(SaveData.Best(cfg.Index), Results.Score)}", false),
            ("Zarobek", $"+{Results.Money} zł", true),
        } : cfg.Where == Place.Party ? new[]
        {
            ("Buchy", $"{Results.Puffs}", false),
            ("Kubeczki równo do kreski", $"{G.P.Perfect} z {G.P.Want}", false),
            ("Rozlane", $"{G.P.Spilled}", false),
            ("Premia za czas", $"{Results.TimeBonus}", false),
            ("Razem", $"{Results.Score}", true),
            ("Rekord", $"{Mathf.Max(SaveData.Best(cfg.Index), Results.Score)}", false),
            ("Zarobek", $"+{Results.Money} zł", true),
        } : new[]
        {
            ("Buchy", $"{Results.Puffs}", false),
            ("Najlepsza seria", $"{Results.BestCombo}", false),
            ("Premia za ryzyko", $"{Results.RiskBonus}", false),
            ("Premia za czas", $"{Results.TimeBonus}", false),
            ("Razem", $"{Results.Score}", true),
            ("Rekord", $"{Mathf.Max(SaveData.Best(cfg.Index), Results.Score)}", false),
            ("Zarobek", $"+{Results.Money} zł", true),
        };
        var all = new System.Collections.Generic.List<(string, string, bool)>(rows);
        all.Insert(all.Count - 1, ("Średnia ocen", SaveData.AverageText, SaveData.MayStay));
        _table.Fill(all.ToArray());
        t.TweenMethod(Callable.From<float>(_table.SetReveal), 0f, (float)_table.Count, 0.95).SetDelay(0.35);
        t.TweenMethod(Callable.From<float>(_grade.SetProgress), 0f, 1f, 0.7).SetDelay(1.1);
        if (_word.Visible) FadeIn(t, _word, 1.6);
        if (!_stamp.Visible) return;
        _stamp.Scale = new Vector2(1.9f, 1.9f);
        _stamp.RotationDegrees = -9f;
        _stamp.Modulate = new Color(1f, 1f, 1f, 0f);
        t.TweenProperty(_stamp, "modulate:a", 1f, 0.08).SetDelay(1.9);
        t.TweenProperty(_stamp, "scale", Vector2.One, 0.16).SetDelay(1.9).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    }

    /// Jedna rada po oblanym egzaminie, zależnie od tego, czego zabrakło.
    static string ExamTip() => Results.Peeks == 0 ? "Odpowiedzi były na telefonie pod ławką. Wystarczyło przytrzymać spację."
        : G.X.Done ? "Telefon podpowiadał dobrze. Trzeba tylko przepisać tę samą literę."
        : Results.Puffs == 0 ? "Puste kratki liczą się jak złe odpowiedzi. Jeden buch daje skupienie i odpowiedzi lecą szybciej."
        : "Puste kratki liczą się jak złe odpowiedzi. Zaglądaj do telefonu, kiedy prowadzący pisze.";

    /// Powody z sali powiedziane tak, żeby pasowały do boiska.
    static string OnPitch(string reason) =>
        reason.StartsWith("Urządzenie") ? "Urządzenie przy ustach na oczach trenera i obu drużyn."
        : reason.StartsWith("Zachmurzenie") ? "Zachmurzenie duże, miejscami nad bramką."
        : reason.StartsWith("Wydech") ? "Wydech prosto w pole karne."
        : reason.StartsWith("Atak kaszlu") ? "Atak kaszlu, i to nie od biegania."
        : reason;

    /// To samo dla biblioteki.
    static string InLibrary(string reason) =>
        reason.StartsWith("Urządzenie") ? "Urządzenie przy ustach na oczach bibliotekarki."
        : reason.StartsWith("Zachmurzenie") ? "Zachmurzenie duże między regałami."
        : reason.StartsWith("Wydech") ? "Wydech prosto w lekturę obowiązkową."
        : reason.StartsWith("Atak kaszlu") ? "Atak kaszlu w miejscu, gdzie słychać kartki."
        : reason;

    /// I dla Wigilii.
    static string AtParty(string reason) =>
        reason.StartsWith("Urządzenie") ? "Urządzenie przy ustach zamiast opłatka."
        : reason.StartsWith("Zachmurzenie") ? "Zachmurzenie duże nad sałatką jarzynową."
        : reason.StartsWith("Wydech") ? "Wydech prosto w pierniki."
        : reason.StartsWith("Atak kaszlu") ? "Atak kaszlu w środku kolędy."
        : reason;

    void FillFailed(Tween t, LevelConfig cfg)
    {
        bool caught = _kind == GamePhase.Caught, pitch = cfg.Where == Place.Pitch, library = cfg.Where == Place.Library, party = cfg.Where == Place.Party;
        string note;
        if (caught)
        {
            UiKit.SetFit(_title, cfg.Exam ? "Egzamin przerwany" : pitch ? "Czerwona kartka" : library ? "Zakaz wstępu do czytelni" : party ? "Koniec imprezy" : "Uwaga do dzienniczka", UiKit.HandBold, 40, 480f);
            note = G.S.CaughtReason.Length > 0 ? G.S.CaughtReason : G.S.CaughtLine;
            if (pitch) note = OnPitch(note);
            if (library) note = InLibrary(note);
            if (party) note = AtParty(note);
        }
        else if (cfg.Exam)
        {
            UiKit.SetFit(_title, "Egzamin oblany", UiKit.HandBold, 40, 480f);
            note = G.S.CaughtReason.Length > 0 ? G.S.CaughtReason : $"Dobrych: {Results.Right} z {ExamState.Count}. Trzeba było {ExamState.Pass}.";
        }
        else
        {
            UiKit.SetFit(_title, pitch ? "Dzwonek. Koniec meczu." : party ? "Dzwonek. Po Wigilii." : "Dzwonek. Nie zdążyłeś.", UiKit.HandBold, 40, 480f);
            note = G.S.GoalReached
                ? pitch ? "Cel był zrobiony, ale dym jeszcze wisiał nad bramką." : "Cel był zrobiony, ale dym jeszcze wisiał w powietrzu."
                : party && G.P.Done < G.P.Want ? $"Podane kubeczki: {G.P.Done} z {G.P.Want}. Sala rozeszła się trzeźwa."
                : party ? "Wszyscy mają w kubeczkach, tylko vape nieskończony."
                : $"Cel lekcji wykonany w {(int)(Mathf.Clamp(G.S.Goal, 0f, 1f) * 100f)}%. To za mało na zaliczenie.";
        }
        _note.Text = note;
        // kwestia prowadzącego, bo napis z sali znika razem z kadrem
        _quote.Visible = caught && note != G.S.CaughtLine && G.S.CaughtLine.Length > 0;
        _quote.Text = $"„{G.S.CaughtLine}”";
        if (cfg.Exam && !caught)
        {
            _quote.Visible = true;
            _quote.Text = ExamTip();
        }
        else if (pitch && !caught)
        {
            _quote.Visible = true;
            _quote.Text = $"Wynik meczu {G.B.Scored}:{G.B.Conceded}, obrony: {G.B.Saves}. Najwięcej czasu na buch jest, gdy piłka jest daleko albo atakują nasi.";
        }
        else if (library && !caught)
        {
            _quote.Visible = true;
            _quote.Text = G.L.Tricks == 0 ? "Książka rzucona w regały odciąga ją od lady na dobre kilka sekund." : "Najwięcej da się wciągnąć, gdy wyje ksero albo gdy schyla się po książkę.";
        }
        else if (party && !caught)
        {
            _quote.Visible = true;
            _quote.Text = "Kolęda to najlepszy moment na buch. Kubeczki lej, gdy opiekun gada, po jednym na raz.";
        }
        _note.VisibleRatio = 0f;
        _sign.Fill(cfg.Look.Name, pitch ? "trenera" : library ? "bibliotekarki" : party ? "opiekuna roku" : "prowadzącego");
        _foot.Text = $"{(cfg.Exam ? "Punkty z egzaminu" : "Punkty z lekcji")}: {Results.Score}\nZarobek: {Results.Money} zł";
        _grade.Fill("2,0", -1);

        double write = Mathf.Clamp(note.Length / 34f, 0.6f, 2.4f);
        t.TweenProperty(_note, "visible_ratio", 1f, write).SetDelay(0.4);
        FadeIn(t, _quote, 0.3 + write);
        FadeIn(t, _sign, 0.4 + write);
        t.TweenMethod(Callable.From<float>(_grade.SetProgress), 0f, 1f, 0.6).SetDelay(0.6 + write);
    }
}
