using Godot;

namespace OstatniaLawka;

/// Zakończenia: czarny ekran, kinowe pasy, napisy, a w epilogu oczy (tym razem gracza), tablica i dzwonek.
/// Obraz bierze z G.F, nic sama nie decyduje.
public partial class FinaleOverlay : Control
{
    const float BarH = 92f;
    Control _live = null!;
    TeacherEyes _eyes = null!;
    GoalCard _goal = null!;
    BellCard _bell = null!;
    ColorRect _top = null!, _bottom = null!, _fade = null!;
    Label _big = null!, _small = null!, _hint = null!;
    SubtitleStrip _subs = null!;
    QuestionCard _question = null!;
    readonly StyleBoxFlat _hintBack = new() { ContentMarginLeft = 18f, ContentMarginRight = 18f, ContentMarginTop = 3f, ContentMarginBottom = 5f, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8, CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8 };
    float _subsY;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _live = UiKit.Full(new Control { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_live);
        _goal = UiKit.Place(new GoalCard(), 0f, 0f, 26f, 26f, GoalCard.W, GoalCard.H);
        _bell = UiKit.Place(new BellCard(), 1f, 0f, -BellCard.W - 26f, 26f, BellCard.W, BellCard.H);
        _eyes = UiKit.Place(new TeacherEyes(), 0.5f, 0f, -TeacherEyes.W * 0.5f, 0f, TeacherEyes.W, TeacherEyes.H);
        foreach (var c in new Control[] { _goal, _bell, _eyes }) _live.AddChild(c);

        _top = Bar(0f);
        _bottom = Bar(1f);
        _fade = UiKit.Full(new ColorRect { Color = new Color(0.03f, 0.03f, 0.05f), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_fade);

        _big = Text(76, UiKit.Paper, UiKit.HandBold, -110f, 120f);
        _small = Text(28, new Color(UiKit.Paper, 0.82f), UiKit.Hand, 26f, 140f);
        _question = new QuestionCard();
        AddChild(_question);
        _subs = new SubtitleStrip();
        AddChild(_subs);
        _subs.Build();
        PlaceSubs(-BarH - 26f);
        _hint = UiKit.Place(UiKit.Lbl("", 22, new Color(UiKit.Paper, 0.85f)), 0.5f, 1f, 0f, -64f, 0f, 40f);
        _hint.GrowHorizontal = GrowDirection.Both;
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _hint.AddThemeStyleboxOverride("normal", _hintBack);
        AddChild(_hint);

        Bus.FinaleSaid += OnSaid;
        Bus.FinaleChoice += OnChoice;
        Visible = false;
    }

    public override void _ExitTree()
    {
        Bus.FinaleSaid -= OnSaid;
        Bus.FinaleChoice -= OnChoice;
    }

    ColorRect Bar(float anchor)
    {
        var r = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1f, AnchorTop = anchor, AnchorBottom = anchor };
        AddChild(r);
        return r;
    }

    Label Text(int size, Color c, Font f, float y, float h)
    {
        var l = UiKit.Lbl("", size, c, f);
        l.AnchorLeft = 0f; l.AnchorRight = 1f; l.AnchorTop = l.AnchorBottom = 0.5f;
        l.OffsetLeft = 80f; l.OffsetRight = -80f; l.OffsetTop = y; l.OffsetBottom = y + h;
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(l);
        return l;
    }

    void PlaceSubs(float y)
    {
        if (y == _subsY) return;
        _subsY = y;
        UiKit.Place(_subs, 0.5f, 1f, 0f, y, 0f, 0f);
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        _goal.Reset(cfg);
        _bell.Reset(cfg);
        _eyes.Reset();
        _subs.Clear();
        _question.Drop();
    }

    public void Enter() => Visible = true;

    public void Leave()
    {
        if (!Visible) return;
        Visible = false;
        _subs.Clear();
        _question.Drop();
    }

    void OnSaid(string who, string what)
    {
        if (!Visible) return;
        _subs.Clear();
        _subs.Teacher(who, what, 1.7f + what.Length * 0.055f);
    }

    void OnChoice(Question? q, float time)
    {
        if (q == null) _question.Drop();
        else if (Visible) _question.Ask(q, time);
    }

    public void Tick(float dt)
    {
        if (!Visible) return;
        var f = G.F;
        bool play = G.S.Phase == GamePhase.Epilogue;
        _live.Visible = play;
        if (play)
        {
            _eyes.Tick(dt);
            _goal.Tick();
            _bell.Tick();
        }
        _top.OffsetTop = 0f; _top.OffsetBottom = BarH * f.Bars;
        _bottom.OffsetTop = -BarH * f.Bars; _bottom.OffsetBottom = 0f;
        _fade.Visible = f.Fade > 0.003f;
        _fade.Modulate = new Color(1f, 1f, 1f, f.Fade);
        if (_big.Text != f.Big) _big.Text = f.Big;
        if (_small.Text != f.Small) _small.Text = f.Small;
        if (_hint.Text != f.Hint) { _hint.Text = f.Hint; _hint.Visible = f.Hint != ""; }
        _hintBack.BgColor = new Color(0f, 0f, 0f, 0.62f * (1f - f.Bars));       // na pasie tło jest zbędne
        _big.Visible = _small.Visible = f.BigA > 0.003f;
        _big.Modulate = new Color(1f, 1f, 1f, f.BigA);
        _small.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(f.BigA * 1.6f - 0.6f, 0f, 1f));
        _question.Tick(dt);
        PlaceSubs(_question.Shown ? -_question.Room - 6f : -BarH - 26f);
        _subs.Tick(dt);
    }
}
