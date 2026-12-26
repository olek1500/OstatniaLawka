using Godot;

namespace OstatniaLawka;

/// Wszystko, co widać w trakcie lekcji. Elementy stoją przy krawędziach, środek kadru zostaje wolny.
/// Układ zależy od lekcji: w sali cel, okno i płuca, na egzaminie karta odpowiedzi zamiast celu i płuca bliżej rogu (środek zajmuje telefon),
/// na WF podgląd boiska zamiast okna i zeszytu, w bibliotece dochodzi pasek hałasu, a na Wigilii kubeczki.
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
    NoiseCard _noise = null!;
    CupsCard _cups = null!;
    BallCard _ball = null!;
    WaveCard _wave = null!;
    ShotArrow _arrow = null!;
    SnitchMark _snitch = null!;
    InspectorMark _inspector = null!;
    SubtitleStrip _subs = null!;
    ItemCard _tube = null!, _pouches = null!;
    SensorCard _sensor = null!;
    AimMark _aim = null!;
    EventBanner _banner = null!;
    QuestionCard _question = null!;
    ExamCard _paper = null!;
    ExamHint _hint = null!;
    Control _toastPin = null!;  // zjeżdża razem z kartką zdarzenia, więc komunikaty nigdy na nią nie wchodzą
    Tween? _anim;
    int _toastNo;
    float _subsY, _pinX, _pinY, _zoom;
    bool _exam, _pitch, _library, _party;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _vignette = UiKit.Full(new Vignette());
        AddChild(_vignette);

        _live = UiKit.Full(new Control { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_live);
        _goal = UiKit.Place(new GoalCard(), 0f, 0f, 26f, 26f, GoalCard.W, GoalCard.H);
        _bell = UiKit.Place(new BellCard(), 1f, 0f, -BellCard.W - 26f, 26f, BellCard.W, BellCard.H);
        _lung = new LungGauge();
        PlaceLungs();
        _window = UiKit.Place(new WindowCard(), 0f, 1f, 26f, -WindowCard.H - 26f, WindowCard.W, WindowCard.H);
        _noise = UiKit.Place(new NoiseCard(), 0f, 1f, 26f, -WindowCard.H - NoiseCard.H - 40f, NoiseCard.W, NoiseCard.H);
        _cups = UiKit.Place(new CupsCard(), 0f, 1f, 26f, -WindowCard.H - CupsCard.H - 40f, CupsCard.W, CupsCard.H);
        _ball = UiKit.Place(new BallCard(), 0f, 1f, 26f, -BallCard.H - 26f, BallCard.W, BallCard.H);
        _wave = UiKit.Place(new WaveCard(), 0f, 1f, 26f, -BallCard.H - WaveCard.H - 40f, WaveCard.W, WaveCard.H);
        _arrow = new ShotArrow();
        _snitch = UiKit.Place(new SnitchMark(), 1f, 0f, -SnitchMark.W - 18f, 164f, SnitchMark.W, SnitchMark.H);
        _sensor = UiKit.Place(new SensorCard(), 1f, 0f, -SensorCard.W - 18f, 278f, SensorCard.W, SensorCard.H);
        _inspector = UiKit.Place(new InspectorMark(), 1f, 0f, -InspectorMark.W - 18f, 414f, InspectorMark.W, InspectorMark.H);
        _tube = new ItemCard { Kind = ItemId.Tube };
        _pouches = UiKit.Place(new ItemCard { Kind = ItemId.Pouches }, 1f, 1f, -ItemCard.W - 26f, -ItemCard.H - 26f, ItemCard.W, ItemCard.H);
        _aim = UiKit.Place(new AimMark(), 0.5f, 0.5f, -AimMark.Box * 0.5f, -AimMark.Box * 0.5f, AimMark.Box, AimMark.Box);
        _banner = UiKit.Place(new EventBanner(), 0.5f, 0f, -EventBanner.W * 0.5f, EventBanner.Top, EventBanner.W, EventBanner.H);
        _question = new QuestionCard();
        _paper = UiKit.Place(new ExamCard(), 0f, 0f, 26f, 26f, ExamCard.W, ExamCard.H);
        _hint = UiKit.Place(new ExamHint(), 0.5f, 1f, -ExamHint.W * 0.5f, -ExamHint.H - 14f, ExamHint.W, ExamHint.H);
        foreach (var c in new Control[] { _aim, _arrow, _paper, _hint, _goal, _bell, _lung, _window, _noise, _cups, _ball, _wave, _snitch, _sensor, _inspector, _tube, _pouches, _banner, _question }) _live.AddChild(c);
        StackItems();

        _eyes = UiKit.Place(new TeacherEyes(), 0.5f, 0f, -TeacherEyes.W * 0.5f, 0f, TeacherEyes.W, TeacherEyes.H);
        _eyes.PivotOffset = new Vector2(TeacherEyes.W * 0.5f, 0f);      // rosną w dół od krawędzi ekranu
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

    // na egzaminie płuca są niżej, bo podpowiedź ma własne miejsce, a napisy stają tuż nad nimi
    const float SubsY = -LungGauge.H - 22f, ExamSubsY = -180f, EyesZoom = 0.25f;
    const float SideToastX = 308f, SideToastY = 116f, OnlineToastY = 150f;      // komunikaty obok telefonu: środek tyle od prawej krawędzi, tyle w dół

    /// Telefon zajmuje środek kadru i wzrok gracza.
    bool PhoneOut => _exam && G.S.PhoneRaise > 0.5f;

    /// Karteczka spluwki stoi nad saszetkami, a bez nich na samym dole.
    void StackItems()
    {
        float y = -ItemCard.H - 26f - (_pouches.Shown ? ItemCard.H + 12f : 0f);
        if (Mathf.Abs(_tube.OffsetTop - y) > 0.5f) UiKit.Place(_tube, 1f, 1f, -ItemCard.W - 26f, y, ItemCard.W, ItemCard.H);
    }

    /// W sali i na boisku na lewo od środka. Na egzaminie między kartką z oknem a podpowiedzią, poza miejscem telefonu.
    void PlaceLungs()
    {
        _lung.Quiet = _exam;
        if (_exam) UiKit.Place(_lung, 0f, 1f, 450f - LungGauge.W * 0.5f, -166f, LungGauge.W, LungGauge.H);
        else UiKit.Place(_lung, 0.5f, 1f, -LungGauge.W * 0.5f - 215f, -LungGauge.H - 10f, LungGauge.W, LungGauge.H);
    }

    /// Komunikaty schodzą pod kartkę zdarzenia, a przy wyjętym telefonie uciekają na prawo od niego.
    void PushToasts()
    {
        float side = _online ? 1f : Mathf.SmoothStep(0f, 1f, _zoom);      // online środek zajmują karteczki rundy
        float x = side > 0f ? side * (Size.X * 0.5f - SideToastX) : 0f, y = Mathf.Lerp(_banner.Push + _banner.Shift, _online ? OnlineToastY : SideToastY, side);
        if (x == _pinX && y == _pinY) return;
        _pinX = x;
        _pinY = y;
        _toastPin.OffsetLeft = _toastPin.OffsetRight = x;
        _toastPin.OffsetTop = _toastPin.OffsetBottom = y;
    }

    /// Z telefonem w ręce oczy prowadzącego są większe, a wszystko, co pod nimi wisi, schodzi niżej.
    void ZoomEyes(float dt)
    {
        _zoom = Mathf.MoveToward(_zoom, PhoneOut ? 1f : 0f, dt * 6f);
        float grow = EyesZoom * Mathf.SmoothStep(0f, 1f, _zoom);
        _eyes.Scale = Vector2.One * (1f + grow);
        _banner.Shift = TeacherEyes.H * grow;
    }

    /// Na czas pytania napisy idą nad kartę, bo karta zajmuje ich miejsce. Z telefonem w ręce stoją z lewej, pod arkuszem.
    void PlaceSubs()
    {
        bool ask = _question.Shown && _live.Visible, side = PhoneOut && !ask;
        float y = ask ? -_question.Room - 6f : side ? 26f + ExamCard.H + 18f : _exam ? ExamSubsY : SubsY;
        if (y == _subsY) return;
        _subsY = y;
        _subs.Column = side;
        if (side) UiKit.Place(_subs, 0f, 0f, 26f, y, 0f, 0f);
        else UiKit.Place(_subs, 0.5f, 1f, 0f, y, 0f, 0f);
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        _online = false;
        _lung.Visible = true;
        _exam = cfg.Exam;
        _pitch = cfg.Where == Place.Pitch;
        _library = cfg.Where == Place.Library;
        _party = cfg.Where == Place.Party;
        _eyes.Loud = _exam || _pitch;
        _paper.Visible = _exam;
        _goal.Visible = !_exam;
        _ball.Visible = _wave.Visible = _pitch;
        _window.Visible = !_pitch;
        _noise.Visible = _library;
        _cups.Visible = _party;
        PlaceLungs();
        _paper.Reset();
        _ball.Reset();
        _wave.Reset();
        _arrow.Reset();
        _inspector.Reset();
        _hint.Reset(cfg);
        _goal.Reset(cfg);
        _bell.Reset(cfg);
        _eyes.Reset();
        _lung.Reset();
        _window.Reset();
        _noise.Reset();
        _cups.Reset();
        _snitch.Reset();
        _vignette.Reset();
        _sensor.Reset();
        _tube.Reset();
        _pouches.Reset();
        StackItems();
        _aim.Reset();
        _banner.Reset();
        _question.Drop();
        _zoom = 0f;
        ZoomEyes(0f);
        PlaceSubs();
        PushToasts();
        _subs.Clear();
        foreach (var t in _toasts) t.Drop();
    }

    bool _online;
    public void HideWindow()
    {
        _online = true;
        _window.Visible = false;
        if (_exam) _hint.Visible = _lung.Visible = false;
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
        ZoomEyes(dt);
        PushToasts();
        PlaceSubs();
        _subs.Tick(dt);
        if (!playing) return;
        if (_exam)
        {
            _paper.Tick(dt);
            if (!_online) _hint.Tick();
        }
        else _goal.Tick();
        if (_pitch)
        {
            _arrow.Tick(dt);        // pierwsza, bo kartka i płuca czytają z niej, dokąd leci strzał
            _ball.Tick(dt);
            _wave.Tick(dt);
        }
        else
        {
            _window.Tick(dt);
            if (_library) _noise.Tick(dt);
            if (_party) _cups.Tick(dt);
            _sensor.Tick(dt);
            _snitch.Tick();
            _inspector.Tick();
            _aim.Tick(dt);
        }
        _lung.Tick(dt);
        _bell.Tick();
        _tube.Tick();
        _pouches.Tick();
        StackItems();
        _question.Tick(dt);
    }

    public void TeacherLine(string text)
    {
        if (Visible) _subs.Teacher(G.Level.Look.Name, text, Mathf.Max(SubtitleStrip.Hold, Voices.Length(Voices.Teacher(text)) + 0.8f));
    }

    public void StudentLine(string text)
    {
        if (Visible) _subs.Student(text, Mathf.Max(SubtitleStrip.Hold, Voices.Length(Voices.Student(text)) + 0.8f), Voices.IsSnitch(text) ? "Kapuś:" : G.P.On && Party.SaysSawi(text) ? "Sawi:" : null);
    }

    public void BuddyLine(string text)
    {
        if (Visible) _subs.Student(text, Mathf.Max(SubtitleStrip.Hold, Voices.Length(Voices.Buddy(text)) + 0.8f), "Kumpel:");
    }

    public void RadioLine(string text)
    {
        if (Visible) _subs.Radio(text, Mathf.Max(Mathf.Max(SubtitleStrip.Hold, text.Length / 14f), Voices.Length(Voices.Radio(text)) + 2.3f));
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
