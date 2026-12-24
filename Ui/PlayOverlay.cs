using Godot;

namespace OstatniaLawka;

/// Wszystko, co widać w trakcie lekcji. Elementy stoją przy krawędziach, środek kadru zostaje wolny.
public partial class PlayOverlay : Control
{
    readonly ToastNote[] _toasts = new ToastNote[2];
    Vignette _vignette = null!;
    TeacherEyes _eyes = null!;
    Control _live = null!;      // to, co znika po zakończeniu lekcji
    GoalCard _goal = null!;
    BellCard _bell = null!;
    LungGauge _lung = null!;
    WindowCard _window = null!;
    SnitchMark _snitch = null!;
    SubtitleStrip _subs = null!;
    Tween? _anim;
    int _toastNo;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _vignette = UiKit.Full(new Vignette());
        AddChild(_vignette);

        _live = UiKit.Full(new Control { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_live);
        _goal = UiKit.Place(new GoalCard(), 0f, 0f, 26f, 26f, GoalCard.W, GoalCard.H);
        _bell = UiKit.Place(new BellCard(), 1f, 0f, -BellCard.W - 26f, 26f, BellCard.W, BellCard.H);
        _lung = UiKit.Place(new LungGauge(), 0.5f, 1f, -LungGauge.W * 0.5f - 215f, -LungGauge.H - 10f, LungGauge.W, LungGauge.H);
        _window = UiKit.Place(new WindowCard(), 0f, 1f, 26f, -WindowCard.H - 26f, WindowCard.W, WindowCard.H);
        _snitch = UiKit.Place(new SnitchMark(), 1f, 0f, -SnitchMark.W - 18f, 164f, SnitchMark.W, SnitchMark.H);
        foreach (var c in new Control[] { _goal, _bell, _lung, _window, _snitch }) _live.AddChild(c);

        _eyes = UiKit.Place(new TeacherEyes(), 0.5f, 0f, -TeacherEyes.W * 0.5f, 0f, TeacherEyes.W, TeacherEyes.H);
        AddChild(_eyes);

        var pin = UiKit.Place(new Control { MouseFilter = MouseFilterEnum.Ignore }, 0.5f, 0f, 0f, 0f, 0f, 0f);
        AddChild(pin);
        for (int i = 0; i < _toasts.Length; i++) pin.AddChild(_toasts[i] = new ToastNote());

        _subs = new SubtitleStrip();
        AddChild(_subs);
        _subs.Build();
        UiKit.Place(_subs, 0.5f, 1f, 0f, -LungGauge.H - 22f, 0f, 0f);
        Visible = false;
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        _goal.Reset(cfg);
        _bell.Reset(cfg);
        _eyes.Reset();
        _lung.Reset();
        _window.Reset();
        _snitch.Reset();
        _vignette.Reset();
        _subs.Clear();
        foreach (var t in _toasts) t.Drop();
    }

    /// Lekcja trwa: pełny zestaw.
    public void Enter()
    {
        if (Visible && _live.Visible && Modulate.A > 0.99f && _live.Modulate.A > 0.99f) return;    // powrót z pauzy
        _anim?.Kill();
        Visible = true;
        _live.Visible = true;
        Modulate = new Color(1f, 1f, 1f, 0f);
        _live.Modulate = Colors.White;
        _anim = CreateTween();
        _anim.TweenProperty(this, "modulate:a", 1f, 0.25);
    }

    /// Koniec lekcji: zostają oczy, winieta i napisy, żeby scena wybrzmiała przed kartką z wynikiem.
    public void EndLesson()
    {
        _anim?.Kill();
        Modulate = Colors.White;
        _anim = CreateTween();
        _anim.TweenProperty(_live, "modulate:a", 0f, 0.25);
        _anim.TweenCallback(Callable.From(() => { _live.Visible = false; }));
    }

    public void Leave()
    {
        _anim?.Kill();
        Visible = false;
        _subs.Clear();
        foreach (var t in _toasts) t.Drop();
    }

    public void Tick(float dt, bool playing)
    {
        if (!Visible) return;
        _eyes.Tick(dt);
        _vignette.Tick(dt);
        _subs.Tick(dt);
        if (!playing) return;
        _goal.Tick();
        _bell.Tick();
        _lung.Tick(dt);
        _window.Tick(dt);
        _snitch.Tick();
    }

    public void TeacherLine(string text)
    {
        if (Visible) _subs.Teacher(G.Level.Look.Name, text);
    }

    public void StudentLine(string text)
    {
        if (Visible) _subs.Student(text);
    }

    public void Toast(string text)
    {
        if (!Visible || text.Length == 0) return;
        // wolne miejsce, a gdy brak, to najstarsza karteczka
        int slot = 0;
        for (int i = 0; i < _toasts.Length; i++)
        {
            if (!_toasts[i].Busy) { slot = i; break; }
            if (_toasts[i].ShownAt < _toasts[slot].ShownAt) slot = i;
        }
        _toastNo++;
        _toasts[slot].Pop(text, TeacherEyes.H + 14f + slot * (ToastNote.H + 10f), _toastNo % 2 == 0 ? 1.8f : -2.2f);
    }
}
