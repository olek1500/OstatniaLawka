using Godot;

namespace OstatniaLawka;

/// Strona dzienniczka po lekcji: uwaga (złapany), dzwonek (brak czasu) albo ocena z rozbiciem punktów i zarobkiem.
/// Po wygranej droga na następną lekcję prowadzi przez sklepik.
public partial class ResultScreen : UiScreen
{
    const float W = 800f, H = 664f, X = 70f, Inner = W - X - 44f;
    SheetCard _card = null!;
    Label _title = null!, _lesson = null!, _note = null!, _quote = null!, _foot = null!;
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
        _table = UiKit.Place(new ScoreTable(), 0f, 0f, X, 220f, ScoreTable.W, ScoreTable.RowH * 7f);
        _stamp = UiKit.Place(new StampMark(), 0f, 0f, W - StampMark.W - 30f, 356f, StampMark.W, StampMark.H);
        foreach (var c in new Control[] { _title, _lesson, _grade, _body, _sign, _foot, _table, _stamp }) _card.AddChild(c);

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

        _lesson.Text = $"{cfg.Subject}, {cfg.Look.Name}";
        _table.Visible = won;
        _body.Visible = _sign.Visible = _foot.Visible = !won;
        _stamp.Visible = won && Results.NewBest;
        _last = cfg.Index >= Levels.All.Length - 1;
        _next.Visible = won;
        _next.Text = _last ? "„Pan zostanie”" : "Na przerwę";
        _shop.Visible = !won || _last;
        _again.Primary = !won;
        _again.QueueRedraw();

        if (won) FillWon(t, cfg);
        else FillFailed(t, cfg);
        (won ? _next : _again).GrabFocus();
    }

    void FillWon(Tween t, LevelConfig cfg)
    {
        int stars = Mathf.Clamp(Results.Stars, 1, 3);
        UiKit.SetFit(_title, "Zaliczone", UiKit.HandBold, 42, 480f);
        _grade.Fill(stars == 3 ? "5,0" : stars == 2 ? "4,0" : "3,0", stars);
        _table.Fill(new[]
        {
            ("Buchy", $"{Results.Puffs}", false),
            ("Najlepsza seria", $"{Results.BestCombo}", false),
            ("Premia za ryzyko", $"{Results.RiskBonus}", false),
            ("Premia za czas", $"{Results.TimeBonus}", false),
            ("Razem", $"{Results.Score}", true),
            ("Rekord", $"{Mathf.Max(SaveData.Best(cfg.Index), Results.Score)}", false),
            ("Zarobek", $"+{Results.Money} zł", true),
        });
        t.TweenMethod(Callable.From<float>(_table.SetReveal), 0f, (float)_table.Count, 0.95).SetDelay(0.35);
        t.TweenMethod(Callable.From<float>(_grade.SetProgress), 0f, 1f, 0.7).SetDelay(1.1);
        if (!_stamp.Visible) return;
        _stamp.Scale = new Vector2(1.9f, 1.9f);
        _stamp.RotationDegrees = -9f;
        _stamp.Modulate = new Color(1f, 1f, 1f, 0f);
        t.TweenProperty(_stamp, "modulate:a", 1f, 0.08).SetDelay(1.9);
        t.TweenProperty(_stamp, "scale", Vector2.One, 0.16).SetDelay(1.9).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    }

    void FillFailed(Tween t, LevelConfig cfg)
    {
        bool caught = _kind == GamePhase.Caught;
        string note;
        if (caught)
        {
            UiKit.SetFit(_title, "Uwaga do dzienniczka", UiKit.HandBold, 40, 480f);
            note = G.S.CaughtReason.Length > 0 ? G.S.CaughtReason : cfg.CaughtLine;
        }
        else
        {
            UiKit.SetFit(_title, "Dzwonek. Nie zdążyłeś.", UiKit.HandBold, 40, 480f);
            note = G.S.GoalReached
                ? "Cel był zrobiony, ale dym jeszcze wisiał w powietrzu."
                : $"Cel lekcji wykonany w {(int)(Mathf.Clamp(G.S.Goal, 0f, 1f) * 100f)}%. To za mało na zaliczenie.";
        }
        _note.Text = note;
        // kwestia prowadzącego, bo napis z sali znika razem z kadrem
        _quote.Visible = caught && note != cfg.CaughtLine && cfg.CaughtLine.Length > 0;
        _quote.Text = $"„{cfg.CaughtLine}”";
        _note.VisibleRatio = 0f;
        _sign.Fill(cfg.Look.Name);
        _foot.Text = $"Punkty z lekcji: {Results.Score}\nZarobek: {Results.Money} zł";
        _grade.Fill("2,0", -1);

        double write = Mathf.Clamp(note.Length / 34f, 0.6f, 2.4f);
        t.TweenProperty(_note, "visible_ratio", 1f, write).SetDelay(0.4);
        FadeIn(t, _quote, 0.3 + write);
        FadeIn(t, _sign, 0.4 + write);
        t.TweenMethod(Callable.From<float>(_grade.SetProgress), 0f, 1f, 0.6).SetDelay(0.6 + write);
    }
}
