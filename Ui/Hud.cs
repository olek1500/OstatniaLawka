using System;
using Godot;

namespace OstatniaLawka;

/// Cały interfejs. Przełącza ekrany według fazy gry; w pauzie działa bez Tick, na samym Bus.PhaseChanged i tweenach.
public partial class Hud : CanvasLayer, IModule
{
    const float CaughtDelay = 1.6f, EndDelay = 0.8f;

    Control _root = null!;
    PlayOverlay _play = null!;
    MenuScreen _menu = null!;
    IntroScreen _intro = null!;
    PauseScreen _pause = null!;
    ResultScreen _result = null!;
    GamePhase _phase = GamePhase.Menu;
    float _resultIn = -1f;
    bool _built;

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
        _menu = AddScreen(new MenuScreen());
        _intro = AddScreen(new IntroScreen());
        _pause = AddScreen(new PauseScreen());
        _result = AddScreen(new ResultScreen());

        Bus.PhaseChanged += OnPhase;
        Bus.TeacherSaid += OnTeacherSaid;
        Bus.StudentSaid += OnStudentSaid;
        Bus.Toast += OnToast;

        ShowPhase(G.S.Phase);
    }

    public override void _ExitTree()
    {
        if (!_built) return;
        Bus.PhaseChanged -= OnPhase;
        Bus.TeacherSaid -= OnTeacherSaid;
        Bus.StudentSaid -= OnStudentSaid;
        Bus.Toast -= OnToast;
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        _play.ResetForLevel(cfg);
        _intro.Fill(cfg);
        _resultIn = -1f;
    }

    public void Tick(float dt)
    {
        // gdyby ktoś zmienił fazę bez zdarzenia
        if (G.S.Phase != _phase) ShowPhase(G.S.Phase);

        if (_menu.Active) _menu.Tick(dt);
        _play.Tick(dt, _phase == GamePhase.Playing);

        if (_resultIn < 0f) return;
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
    void OnStudentSaid(string text) => _play.StudentLine(text);

    void ShowPhase(GamePhase p)
    {
        _phase = p;
        _resultIn = -1f;
        if (p != GamePhase.Menu) _menu.Close();
        if (p != GamePhase.Intro) _intro.Close();
        if (p != GamePhase.Paused) _pause.Close();
        _result.Close();

        switch (p)
        {
            case GamePhase.Menu:
                _play.Leave();
                if (!_menu.Active) _menu.Open();
                break;
            case GamePhase.Intro:
                _play.Leave();
                _intro.Open();
                break;
            case GamePhase.Playing:
                _play.Enter();
                break;
            case GamePhase.Paused:
                _pause.Open();
                break;
            case GamePhase.Caught:
                _play.EndLesson();
                _resultIn = CaughtDelay;
                break;
            case GamePhase.TimeUp:
            case GamePhase.Won:
                _play.EndLesson();
                _resultIn = EndDelay;
                break;
        }
    }
}
