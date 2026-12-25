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
    ItemCard _tube = null!, _pouches = null!;
    SensorCard _sensor = null!;
    AimMark _aim = null!;
    EventBanner _banner = null!;
    QuestionCard _question = null!;
    Control _toastPin = null!;  // zjeżdża razem z kartką zdarzenia, więc komunikaty nigdy na nią nie wchodzą
    Tween? _anim;
    int _toastNo;
    float _subsY, _pinY;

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
        _sensor = UiKit.Place(new SensorCard(), 1f, 0f, -SensorCard.W - 18f, 278f, SensorCard.W, SensorCard.H);
        _tube = new ItemCard { Kind = ItemId.Tube };
        _pouches = UiKit.Place(new ItemCard { Kind = ItemId.Pouches }, 1f, 1f, -ItemCard.W - 26f, -ItemCard.H - 26f, ItemCard.W, ItemCard.H);
        _aim = UiKit.Place(new AimMark(), 0.5f, 0.5f, -AimMark.Box * 0.5f, -AimMark.Box * 0.5f, AimMark.Box, AimMark.Box);
        _banner = UiKit.Place(new EventBanner(), 0.5f, 0f, -EventBanner.W * 0.5f, EventBanner.Top, EventBanner.W, EventBanner.H);
        _question = new QuestionCard();
        foreach (var c in new Control[] { _aim, _goal, _bell, _lung, _window, _snitch, _sensor, _tube, _pouches, _banner, _question }) _live.AddChild(c);
        StackItems();

        _eyes = UiKit.Place(new TeacherEyes(), 0.5f, 0f, -TeacherEyes.W * 0.5f, 0f, TeacherEyes.W, TeacherEyes.H);
        AddChild(_eyes);

        _toastPin = UiKit.Place(new Control { MouseFilter = MouseFilterEnum.Ignore }, 0.5f, 0f, 0f, 0f, 0f, 0f);
        AddChild(_toastPin);
        for (int i = 0; i < _toasts.Length; i++) _toastPin.AddChild(_toasts[i] = new ToastNote());

        _subs = new SubtitleStrip();
        AddChild(_subs);
        _subs.Build();
        UiKit.Place(_subs, 0.5f, 1f, 0f, SubsY, 0f, 0f);
        _subsY = SubsY;
        Visible = false;
    }

    const float SubsY = -LungGauge.H - 22f;

    /// Karteczka spluwki stoi nad saszetkami, a bez nich na samym dole.
    void StackItems()
    {
        float y = -ItemCard.H - 26f - (_pouches.Shown ? ItemCard.H + 12f : 0f);
        if (Mathf.Abs(_tube.OffsetTop - y) > 0.5f) UiKit.Place(_tube, 1f, 1f, -ItemCard.W - 26f, y, ItemCard.W, ItemCard.H);
    }

    void PushToasts()
    {
        if (_banner.Push == _pinY) return;
        _pinY = _banner.Push;
        _toastPin.OffsetTop = _toastPin.OffsetBottom = _pinY;
    }

    /// Na czas pytania napisy idą nad kartę, bo karta zajmuje ich miejsce.
    void PlaceSubs()
    {
        float y = _question.Shown && _live.Visible ? -_question.Room - 6f : SubsY;
        if (y == _subsY) return;
        _subsY = y;
        _subs.OffsetTop = _subs.OffsetBottom = y;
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
        _sensor.Reset();
        _tube.Reset();
        _pouches.Reset();
        StackItems();
        _aim.Reset();
        _banner.Reset();
        _question.Drop();
        PlaceSubs();
        PushToasts();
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
        _banner.Tick(dt, !_question.Shown);
        PushToasts();
        PlaceSubs();
        _subs.Tick(dt);
        if (!playing) return;
        _goal.Tick();
        _bell.Tick();
        _lung.Tick(dt);
        _window.Tick(dt);
        _snitch.Tick();
        _sensor.Tick(dt);
        _tube.Tick();
        _pouches.Tick();
        StackItems();
        _aim.Tick(dt);
        _question.Tick(dt);
    }

    public void TeacherLine(string text)
    {
        if (Visible) _subs.Teacher(G.Level.Look.Name, text);
    }

    public void StudentLine(string text)
    {
        if (Visible) _subs.Student(text);
    }

    public void RadioLine(string text)
    {
        if (Visible) _subs.Radio(text);
    }

    public void EventWarned(GameEvent e)
    {
        if (Visible) _banner.Announce(e);
    }

    public void EventEnded()
    {
        _banner.Finish();
        _question.Drop();
    }

    public void Ask(Question q, float time)
    {
        if (!Visible) return;
        _question.Ask(q, time);
        _subs.DropTeacher(q.Text);
        PlaceSubs();
    }

    public void Judge(AnswerResult r) => _question.Judge(r);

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
