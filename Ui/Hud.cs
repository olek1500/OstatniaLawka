using System;
using Godot;

namespace OstatniaLawka;

/// Cały interfejs. Przełącza ekrany według fazy gry; w pauzie działa bez Tick, na samym Bus.PhaseChanged i tweenach.
public partial class Hud : CanvasLayer, IModule
{
    const float CaughtDelay = 1.6f, VoiceDelay = 3.4f, EndDelay = 0.8f;

    Control _root = null!;
    PlayOverlay _play = null!;
    FinaleOverlay _finale = null!;
    MenuScreen _menu = null!;
    public MenuScreen Menu => _menu;       // dla Dev
    IntroScreen _intro = null!;
    PauseScreen _pause = null!;
    ResultScreen _result = null!;
    ShopScreen _shop = null!;
    GamePhase _phase = GamePhase.Menu;
    float _resultIn = -1f;
    bool _built;

    /// Podpina Game: lekcja po wyjściu ze sklepiku (-1 = menu) oraz kwestia sprzedawczyni i ile sekund jeszcze ma wisieć.
    public Func<int>? PendingLevel;
    public Func<(string Line, float Time)>? ShopLine;
    /// Multiplayer: rundą i wynikiem rządzi OnlineRoom, więc kartka z wynikiem się nie otwiera.
    public bool Online;
    /// Multiplayer: okna nie da się uchylić, więc karta okna znika. Wołać po ResetForLevel.
    public void HideWindow() => _play.HideWindow();

    public void Build()
    {
        if (_built) return;
        _built = true;
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;   // przyciski i tweeny mają żyć także przy GetTree().Paused

        _root = UiKit.Full(new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiKit.SharedTheme });
        AddChild(_root);
        _play = Add(new PlayOverlay());
        _play.Build();
        _finale = Add(new FinaleOverlay());
        _finale.Build();
        _menu = AddScreen(new MenuScreen());
        _intro = AddScreen(new IntroScreen());
        _pause = AddScreen(new PauseScreen());
        _result = AddScreen(new ResultScreen());
        _shop = AddScreen(new ShopScreen());
        _shop.Pending = () => PendingLevel?.Invoke() ?? -1;
        _shop.Talk = () => ShopLine?.Invoke() ?? ("", 0f);

        Bus.PhaseChanged += OnPhase;
        Bus.TeacherSaid += OnTeacherSaid;
        Bus.StudentSaid += OnStudentSaid;
        Bus.BuddySaid += OnBuddySaid;
        Bus.Toast += OnToast;
        Bus.Announced += OnAnnounced;
        Bus.EventWarned += OnEventWarned;
        Bus.EventEnded += OnEventEnded;
        Bus.QuestionAsked += OnQuestion;
        Bus.QuestionAnswered += OnAnswer;
        Bus.MoneyChanged += OnMoney;
        Bus.BuyResult += OnBuyResult;

        ShowPhase(G.S.Phase);
    }

    public override void _ExitTree()
    {
        if (!_built) return;
        Bus.PhaseChanged -= OnPhase;
        Bus.TeacherSaid -= OnTeacherSaid;
        Bus.StudentSaid -= OnStudentSaid;
        Bus.BuddySaid -= OnBuddySaid;
        Bus.Toast -= OnToast;
        Bus.Announced -= OnAnnounced;
        Bus.EventWarned -= OnEventWarned;
        Bus.EventEnded -= OnEventEnded;
        Bus.QuestionAsked -= OnQuestion;
        Bus.QuestionAnswered -= OnAnswer;
        Bus.MoneyChanged -= OnMoney;
        Bus.BuyResult -= OnBuyResult;
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        _play.ResetForLevel(cfg);
        _finale.ResetForLevel(cfg);
        _intro.Fill(cfg);
        _resultIn = -1f;
    }

    public void Tick(float dt)
    {
        // gdyby ktoś zmienił fazę bez zdarzenia
        if (G.S.Phase != _phase) ShowPhase(G.S.Phase);

        if (_menu.Active) _menu.Tick(dt);
        if (_shop.Active) _shop.Tick(dt);
        _play.Tick(dt, _phase == GamePhase.Playing);
        _finale.Tick(dt);

        if (Online || _resultIn < 0f) return;
        _resultIn -= dt;
        if (_resultIn >= 0f) return;
        _play.Leave();
        _result.Prepare(_phase);
        _result.Open();
    }

    T Add<T>(T c) where T : Control
    {
        _root.AddChild(c);
        return UiKit.Full(c);
    }

    T AddScreen<T>(T s) where T : UiScreen
    {
        Add(s);
        s.Build();
        s.Visible = false;
        return s;
    }

    void OnPhase(GamePhase from, GamePhase to) => ShowPhase(to);
    void OnToast(string text) => _play.Toast(text);
    void OnTeacherSaid(string text) => _play.TeacherLine(text);
    void OnBuddySaid(string text) => _play.BuddyLine(text);
    void OnStudentSaid(string text) => _play.StudentLine(text);
    void OnAnnounced(string text) => _play.RadioLine(text);
    void OnEventWarned(GameEvent e) => _play.EventWarned(e);
    void OnEventEnded(GameEvent e) => _play.EventEnded();
    void OnQuestion(Question q, float time) => _play.Ask(q, time);
    void OnAnswer(AnswerResult r) => _play.Judge(r);
    void OnBuyResult(ItemId id, bool ok) => _shop.Bought(id, ok);

    void OnMoney(int zl)
    {
        _menu.Money(zl);
        _shop.Money(zl);
    }

    void ShowPhase(GamePhase p)
    {
        _phase = p;
        _resultIn = -1f;
        if (p != GamePhase.Menu) _menu.Close();
        if (p != GamePhase.Intro) _intro.Close();
        if (p != GamePhase.Paused) _pause.Close();
        if (p != GamePhase.Shop) _shop.Close();
        _result.Close();
        if (p is not (GamePhase.Ending or GamePhase.Paused)) _finale.Leave();

        switch (p)
        {
            case GamePhase.Ending:
                _play.Leave();
                _finale.Enter();
                break;
            case GamePhase.Menu:
                _play.Leave();
                if (!_menu.Active) _menu.Open();
                break;
            case GamePhase.Intro:
                _play.Leave();
                _intro.Open();
                break;
            case GamePhase.Shop:
                _play.Leave();
                if (!_shop.Active) _shop.Open();
                break;
            case GamePhase.Playing:
                _play.Enter();
                break;
            case GamePhase.Paused:
                _pause.Open();
                break;
            case GamePhase.Caught:
                _play.EndLesson();
                _resultIn = Mathf.Max(CaughtDelay, Mathf.Min(1.3f + Voices.Length(Voices.Teacher(G.S.CaughtLine)), VoiceDelay));   // najpierw widać, jak mówi
                break;
            case GamePhase.TimeUp:
            case GamePhase.Won:
                _play.EndLesson();
                _resultIn = EndDelay;
                break;
        }
    }
}
