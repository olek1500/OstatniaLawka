using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Cały dźwięk gry. Kroki i szelest mówią graczowi, co robi prowadzący, więc one mają pierwszeństwo w miksie.
/// Pisanie po tablicy jest celowo nieme (drażniło); że prowadzący przerywa, widać po ikonie kredy przy oczach na HUD-zie.
public partial class AudioDirector : Node3D, IModule
{
    /// Jedno machnięcie zeszytem (na WF rękami) w sekundach: pół okresu animacji z PlayerRig (3.3 i 2.7 Hz).
    const float FanPeriod = 0.5f / 3.3f, WavePeriod = 0.5f / 2.7f;
    const float StrideLen = 0.62f;
    const float HandIn = 0.5f;                      // tyle trwa odkładanie długopisu, zanim zabrzmi wynik egzaminu
    const int BurstLimit = 4;                       // więcej kroków gry na klatkę = symulacja bota, nie gramy

    static readonly StringName SfxBus = "Sfx", MusicBus = "Music", AmbientBus = "Ambient", RadioBus = "Radio", MuffBus = "Muffled";
    static readonly float[] VoicePitch = { 0.98f, 1.40f, 1.13f, 0.90f, 0.77f };
    static readonly float[] StepPitch = { 0.95f, 1.24f, 1.02f, 1.08f, 0.84f };
    static readonly Vector3 ClockPos = new(0f, 2.75f, -4.9f);
    static readonly Vector3 BellPos = new(3.8f, 2.6f, -1.5f);
    static readonly Vector3 BuddyPos = new(0f, 1.1f, Layout.DeskZ[Layout.PlayerRow] + Layout.SeatBehindDesk);
    static readonly Vector3 SnitchPos = new(0f, 1.15f, 1.9f + Layout.SeatBehindDesk);
    static readonly Vector3 SnitchDesk = new(0f, 0.85f, 1.95f);
    // Dzwoni i pyta ktoś z obsady w Students: prawa kolumna albo środek drugiego rzędu. Bierzemy punkt pośrodku.
    Vector3 PhonePos => _game?.Students?.PhoneAt ?? new Vector3(2.2f, 0.8f, 0.3f);
    Vector3 AskerPos => _game?.Students?.AskAt ?? new Vector3(2f, 1.2f, 0.3f);
    static readonly Vector3 PigeonHome = new(2.6f, 2.45f, 4.55f);                            // szafa z tyłu sali, stamtąd startuje
    static readonly Vector3 CeilingPos = new(0f, 3f, 0.5f);
    /// Miejsca, na których siadają spóźnieni: pierwszy z tyłu, drugi z przodu.
    static readonly Vector2[] LateSeats =
    {
        new(Layout.DeskX[Layout.LateCol], Layout.DeskZ[Layout.LateRow] + Layout.SeatBehindDesk),
        new(Layout.DeskX[0], Layout.DeskZ[0] + Layout.SeatBehindDesk),
    };
    const float SneakLen = 0.62f;                   // rozstaw śladów z animacji skradania
    const float CoachVoice = 1.06f;                 // trener ma własny głos: na WF Set wskazuje na kogoś innego
    const float GuestStride = 0.74f;                // hospitant stawia dłuższe kroki niż prowadzący
    /// Każdy zawodnik krzyczy swoim głosem.
    static readonly float[] ManPitch = { 1.04f, 0.90f, 1.14f, 0.97f, 1.09f, 0.87f, 1.01f, 1.18f };
    static readonly Vector3 ManMouth = new(0f, 1.6f, 0f);
    static readonly Vector3 SchoolPos = new(-26f, 5f, 24f);                                    // szkoła stoi za bramką, dzwonek słychać z daleka
    /// Ciąg dalszy długiego pytania. Nikt tego nie czyta, liczą się sylaby.
    static readonly string[] Mumble =
    {
        "bo ja rozumiem, że tu jest całka, ale dlaczego potem jej nie ma",
        "i jak podstawię, to mi wychodzi coś zupełnie innego",
        "a na ćwiczeniach mieliśmy to chyba trochę inaczej",
        "to znaczy nie wiem, czy dobrze pytam, ale jakby pan mógł",
    };

    readonly Random _rng = new(5);                  // własna losowość: dźwięk nie może ruszać G.Rng
    readonly List<Loop> _loops = new();
    readonly List<AudioStreamPlayer> _flats = new();
    readonly List<AudioStreamPlayer3D> _spaces = new();

    AudioStreamWav[] _step = null!, _creak = null!, _chair = null!, _rustle = null!;
    AudioStreamWav[] _cough = null!, _flap = null!, _swish = null!, _led = null!, _tick = null!, _alarm = null!, _syl = null!;
    AudioStreamWav _heart = null!, _squeak = null!, _slam = null!, _pulse = null!, _caught = null!, _won = null!;
    AudioStreamWav _bell = null!, _pen = null!, _check = null!, _plink = null!;

    // Dochodzą w tle (RenderLater). Dopóki próbki nie ma, w jej miejscu jest cisza.
    AudioStreamWav[] _mhm = null!, _ow = null!, _door = null!, _sneak = null!, _shoe = null!, _flutter = null!, _coo = null!, _deal = null!, _tock2 = null!, _plask = null!;
    AudioStreamWav _hintGood = null!, _hintBad = null!, _hic = null!, _doorSlam = null!, _gong = null!, _powerDown = null!, _powerUp = null!, _wings = null!, _tear = null!;
    AudioStreamWav _slide = null!, _kettleOff = null!, _beep = null!, _siren = null!, _ding = null!, _bone = null!, _snort = null!, _tubeUp = null!, _pfft = null!, _pac = null!;
    AudioStreamWav _stars = null!, _thud = null!, _busted = null!, _tin = null!, _shopBell = null!, _cash = null!, _knock = null!;
    AudioStreamWav[] _cloth = null!, _type = null!;                                   // egzamin
    AudioStreamWav _buzz = null!, _cross = null!, _paperIn = null!, _focus = null!;
    AudioStreamWav[] _kick = null!, _shout = null!, _whistle = null!, _turf = null!;  // boisko
    AudioStreamWav _gloves = null!, _applause = null!, _net = null!, _groan = null!, _fence = null!, _leap = null!;
    AudioStreamWav[] _flop = null!;                                                   // lądowanie bramkarza: 0 na nogi, 1 na bok
    AudioStreamWav[] _heel = null!, _scrib = null!;                                   // hospitant
    AudioStreamWav _sit = null!, _penDown = null!, _mugs = null!;
    readonly ConcurrentQueue<(byte[] pcm, bool loop, Action<AudioStreamWav> set)> _fresh = new();
    bool _quit;

    AudioStreamPlayer[] _flatPool = null!;
    AudioStreamPlayer3D[] _spacePool = null!;
    AudioStreamPlayer _ui = null!, _krysia = null!;
    Loop _rookIn = null!, _rookOut = null!, _inhale = null!, _exhale = null!, _windIn = null!, _windOut = null!, _room = null!, _hum = null!, _drone = null!, _bass = null!, _brush = null!;
    Loop _phone = null!, _crackle = null!, _gale = null!, _murmur = null!, _fan = null!, _hiss = null!, _boil = null!, _snore = null!, _purr = null!, _cafe = null!;
    Loop _city = null!, _run = null!, _whiz = null!, _pub = null!;
    Loop[] _evLoops = null!;                        // pętle zdarzeń: gasną razem z nimi
    Speaker _teacherVoice = null!, _studentVoice = null!, _buddyVoice = null!, _radioVoice = null!;
    AudioStreamPlayer _ownVoice = null!;            // gracz, tylko w zakończeniach
    Game? _game;

    float _volume = -1f;
    ulong _frame;
    int _burst;


    Vector3 _lastTeacher;
    float _path, _still;
    bool _walking, _leftFoot;

    float _heartT, _fanT, _chairT, _gustT, _gust = 0.6f, _gustGoal = 0.6f, _clockT, _tense, _pulseT, _bellT;
    int _clockN, _clockDiv, _flapIdx, _seatRow;
    bool _tock, _armed5, _armed8, _puffed, _goalDone;

    /// Dźwięk na później. Pos == null: płasko, bez kierunku. OfEvent: przepada razem ze zdarzeniem albo z końcem lekcji.
    readonly record struct Cue(double Due, AudioStreamWav? Snd, Vector3? Pos, float Db, float Pitch, float Unit, bool OfEvent);
    readonly List<Cue> _cues = new();
    double _now, _hurtAt = -1;
    string _ev = "";                                // zapowiedziane albo trwające zdarzenie
    bool _evOn;                                     // już trwa
    float _evT, _evNext, _penT, _beat;
    int _evN;
    Vector3 _studentAt = SnitchPos;
    float _ask, _askLen = 1f, _askT;                // tik-tak do odpowiedzi
    float _lateT, _latePath;                        // spóźniony idzie do ławki
    int _lateSteps;
    Vector3 _lastLate;
    bool _tubeOn;
    float _asleep, _shopT, _hoverT;
    ItemId? _hover;
    float _lap, _lapGap, _loadWas, _typeT;          // egzamin: telefon na kolanach
    bool _lapOut;
    float _rush, _ours, _shoutT;                    // boisko: 0..1 jak bardzo biegną na nas; 0..1 atak naszych; kiedy ktoś znów krzyknie
    float _guestPath, _guestT;                      // hospitant: droga od ostatniego kroku, chwila do notatki
    Vector3 _guestAt;
    bool _guestFoot, _pubOn;

    // ---------- budowa ----------

    public void Build()
    {
        BuildBuses();
        Render();
        RenderLater();
        _game = GetParent() as Game;

        Bus.PhaseChanged += OnPhase;
        Bus.TeacherChanged += OnTeacher;
        Bus.TeacherSaid += OnTeacherSaid;
        Bus.FinaleCue += OnFinaleCue;
        Bus.StudentSaid += OnStudentSaid;
        Bus.BuddySaid += OnBuddySaid;
        Bus.FinaleSaid += OnFinaleSaid;
        Bus.InhaleStarted += OnInhaleStarted;
        Bus.InhaleEnded += OnInhaleEnded;
        Bus.Puffed += OnPuffed;
        Bus.Coughed += OnCoughed;
        Bus.WindowToggled += OnWindow;
        Bus.UiClick += OnUiClick;
        Bus.EventWarned += OnEventWarned;
        Bus.EventStarted += OnEventStarted;
        Bus.EventEnded += OnEventEnded;
        Bus.Announced += OnAnnounced;
        Bus.QuestionAsked += OnQuestionAsked;
        Bus.QuestionAnswered += OnQuestionAnswered;
        Bus.SensorAlarm += OnSensorAlarm;
        Bus.TubeFired += OnTubeFired;
        Bus.PelletHit += OnPelletHit;
        Bus.Hiccup += OnHiccup;
        Bus.PouchTaken += OnPouch;
        Bus.BuyResult += OnBuyResult;
        Bus.UiShopHover += OnShopHover;
        Bus.ShopSaid += OnShopSaid;
        Bus.ExamAnswer += OnExamAnswer;
        Bus.ExamWriting += OnExamWriting;
        Bus.ExamMarked += OnExamMarked;
        Bus.BallKicked += OnBallKicked;
        Bus.Pitch += OnPitch;
        Bus.KeeperJumped += OnKeeperJumped;
        Bus.Inspector += OnInspector;
        HookLibrary();
        HookParty();
        Bus.FinaleCue += OnNightCue;
    }

    public override void _ExitTree()
    {
        System.Threading.Volatile.Write(ref _quit, true);
        Voices.Unload();
        Bus.PhaseChanged -= OnPhase;
        Bus.TeacherChanged -= OnTeacher;
        Bus.TeacherSaid -= OnTeacherSaid;
        Bus.FinaleCue -= OnFinaleCue;
        Bus.StudentSaid -= OnStudentSaid;
        Bus.BuddySaid -= OnBuddySaid;
        Bus.FinaleSaid -= OnFinaleSaid;
        Bus.InhaleStarted -= OnInhaleStarted;
        Bus.InhaleEnded -= OnInhaleEnded;
        Bus.Puffed -= OnPuffed;
        Bus.Coughed -= OnCoughed;
        Bus.WindowToggled -= OnWindow;
        Bus.UiClick -= OnUiClick;
        Bus.EventWarned -= OnEventWarned;
        Bus.EventStarted -= OnEventStarted;
        Bus.EventEnded -= OnEventEnded;
        Bus.Announced -= OnAnnounced;
        Bus.QuestionAsked -= OnQuestionAsked;
        Bus.QuestionAnswered -= OnQuestionAnswered;
        Bus.SensorAlarm -= OnSensorAlarm;
        Bus.TubeFired -= OnTubeFired;
        Bus.PelletHit -= OnPelletHit;
        Bus.Hiccup -= OnHiccup;
        Bus.PouchTaken -= OnPouch;
        Bus.BuyResult -= OnBuyResult;
        Bus.UiShopHover -= OnShopHover;
        Bus.ShopSaid -= OnShopSaid;
        Bus.ExamAnswer -= OnExamAnswer;
        Bus.ExamWriting -= OnExamWriting;
        Bus.ExamMarked -= OnExamMarked;
        Bus.BallKicked -= OnBallKicked;
        Bus.Pitch -= OnPitch;
        Bus.KeeperJumped -= OnKeeperJumped;
        Bus.Inspector -= OnInspector;
        UnhookLibrary();
        UnhookParty();
        Bus.FinaleCue -= OnNightCue;
    }

    static void BuildBuses()
    {
        if (AudioServer.GetBusIndex("Sfx") >= 0) return;
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1f, Release = 0.12f });
        int sfx = AddBus("Sfx", -2f);
        AudioServer.AddBusEffect(sfx, new AudioEffectReverb { RoomSize = 0.38f, Damping = 0.6f, Spread = 0.7f, Hipass = 0.2f, Dry = 0.92f, Wet = 0.13f, PredelayMsec = 18f });
        AddBus("Music", -1f);
        AddBus("Ambient", 0f);
        int radio = AddBus("Radio", 0f, "Sfx");
        AudioServer.AddBusEffect(radio, new AudioEffectHighPassFilter { CutoffHz = 520f, Resonance = 0.6f });
        AudioServer.AddBusEffect(radio, new AudioEffectDistortion { Drive = 0.25f, PostGain = -2f });
        for (int i = 0; i < 2; i++) AudioServer.AddBusEffect(radio, new AudioEffectLowPassFilter { CutoffHz = 2100f, Resonance = 0.6f });   // góra zostaje dla kredy
        int muff = AddBus("Muffled", 0f, "Sfx");
        for (int i = 0; i < 2; i++) AudioServer.AddBusEffect(muff, new AudioEffectLowPassFilter { CutoffHz = 650f, Resonance = 0.5f });
    }

    static int AddBus(string name, float db, string send = "Master")
    {
        AudioServer.AddBus();
        int i = AudioServer.BusCount - 1;
        AudioServer.SetBusName(i, name);
        AudioServer.SetBusSend(i, send);
        AudioServer.SetBusVolumeDb(i, db);
        return i;
    }

    /// Prawdziwe nagranie z Audio/Nagrania (bez .wav). null = nie ma pliku albo Godot go jeszcze nie zaimportował, wtedy gra synteza.
    static AudioStreamWav? Recorded(string? file)
    {
        if (file == null) return null;
        string path = $"res://Audio/Nagrania/{file}.wav";
        return ResourceLoader.Exists(path) ? GD.Load<AudioStreamWav>(path) : null;
    }

    /// Synteza na wątkach (czyste tablice), strumienie i węzły na głównym.
    void Render()
    {
        var jobs = new List<(Func<float[]> make, bool loop, Action<AudioStreamWav> set)>();
        void One(Func<float[]> make, Action<AudioStreamWav> set, string? file = null)
        {
            if (Recorded(file) is { } w) set(w); else jobs.Add((make, false, set));
        }
        void Long(Func<float[]> make, Action<AudioStreamWav> set, string? file = null)
        {
            if (Recorded(file) is { } w) set(w); else jobs.Add((make, true, set));
        }
        AudioStreamWav[] Bank(int n, Func<int, float[]> make, params string?[] files)
        {
            var a = new AudioStreamWav[n];
            for (int i = 0; i < n; i++) { int k = i; One(() => make(k), w => a[k] = w, k < files.Length ? files[k] : null); }
            return a;
        }

        AudioStreamWav bass = null!, brush = null!, drone = null!, wind = null!, room = null!, hum = null!, inhale = null!, exhale = null!;
        // najdłuższe na początek, żeby wątki skończyły razem
        Long(Synth.MusicBass, w => bass = w);
        One(Synth.Caught, w => _caught = w);
        Long(Synth.WindLoop, w => wind = w);
        Long(Synth.Drone, w => drone = w);
        One(Synth.Won, w => _won = w);
        One(Synth.SchoolBell, w => _bell = w, "dzwonek");
        Long(Synth.RoomTone, w => room = w);
        Long(Synth.MusicBrushes, w => brush = w);
        Long(Synth.ExhaleLoop, w => exhale = w, "wydech");
        Long(Synth.InhaleLoop, w => inhale = w, "wdech");
        Long(Synth.LampHum, w => hum = w);
        One(Synth.WindowSqueak, w => _squeak = w);
        One(Synth.WindowSlam, w => _slam = w);
        One(Synth.Heart, w => _heart = w);
        One(Synth.Pulse, w => _pulse = w);
        One(Synth.PenClick, w => _pen = w);
        One(Synth.CheckMark, w => _check = w);
        One(Synth.Plink, w => _plink = w);
        _alarm = Bank(2, i => Synth.Alarm(i == 1));
        _cough = Bank(2, Synth.Cough, "kaszel_1", "kaszel_2");
        _syl = Bank(Synth.Onsets * Synth.Vowels, i => Synth.Syllable(i / Synth.Vowels, i % Synth.Vowels));
        _step = Bank(4, Synth.Step);
        _creak = Bank(3, i => Synth.Creak(0, i));
        _chair = Bank(2, i => Synth.Creak(1, i));
        _rustle = Bank(2, Synth.Rustle);
        _flap = Bank(3, Synth.Flap);
        _swish = Bank(3, SynthPitch.Swish);
        _led = Bank(2, i => Synth.LedClick(i == 0));
        _tick = Bank(2, i => Synth.ClockTick(i == 1));

        var pcm = new byte[jobs.Count][];
        string? error = null;
        int next = -1;
        System.Threading.Tasks.Parallel.For(0, Math.Max(2, System.Environment.ProcessorCount), _ =>
        {
            int i;
            while ((i = System.Threading.Interlocked.Increment(ref next)) < jobs.Count)
            {
                try { pcm[i] = Synth.ToPcm(jobs[i].make()); }
                catch (Exception e) { pcm[i] = new byte[882]; error = e.Message; }
            }
        });
        if (error != null) GD.PushError("Synteza dźwięku: " + error);
        for (int i = 0; i < jobs.Count; i++) jobs[i].set(Synth.ToWav(pcm[i], jobs[i].loop));

        _flatPool = new AudioStreamPlayer[12];
        for (int i = 0; i < _flatPool.Length; i++) _flatPool[i] = NewFlat(SfxBus);
        _spacePool = new AudioStreamPlayer3D[18];
        for (int i = 0; i < _spacePool.Length; i++) _spacePool[i] = NewSpace(SfxBus, 5f);
        _ui = new AudioStreamPlayer { Bus = SfxBus, Stream = _pen, VolumeDb = -6f };   // poza listą pauzy: klika też w menu pauzy
        AddChild(_ui);
        _krysia = NewFlat(SfxBus);

        _inhale = NewLoop(inhale, NewFlat(SfxBus), 22f, 28f);
        _rookIn = NewLoop(inhale, NewSpace(SfxBus, 11f), 16f, 24f);
        _rookOut = NewLoop(exhale, NewSpace(SfxBus, 11f), 14f, 12f);
        _exhale = NewLoop(exhale, NewFlat(SfxBus), 18f, 16f);
        _windIn = NewLoop(wind, NewSpace(AmbientBus, 4f), 6f, 9f);
        _windOut = NewLoop(wind, NewFlat(AmbientBus), 1f, 1f);
        _room = NewLoop(room, NewFlat(AmbientBus), 2f, 2f);
        _hum = NewLoop(hum, NewFlat(AmbientBus), 8f, 8f);
        _drone = NewLoop(drone, NewFlat(MusicBus), 2.5f, 4f);
        _bass = NewLoop(bass, NewFlat(MusicBus), 0.9f, 9f, keep: true);
        _brush = NewLoop(brush, NewFlat(MusicBus), 0.9f, 5f, keep: true);

        _teacherVoice = new Speaker(_syl, _rng, NewSpace(SfxBus, 7f), NewSpace(SfxBus, 7f));
        _studentVoice = new Speaker(_syl, _rng, NewSpace(SfxBus, 4f), NewSpace(SfxBus, 4f));
        _buddyVoice = new Speaker(_syl, _rng, NewSpace(SfxBus, 3f));
        _ownVoice = NewFlat(SfxBus);
        _radioVoice = new Speaker(_syl, _rng, NewSpace(RadioBus, 6f), NewSpace(RadioBus, 6f));

        _gale = NewLoop(wind, NewSpace(AmbientBus, 4f), 3f, 2f);
        _phone = NewLoop(null, NewSpace(SfxBus, 4f), 40f, 40f);
        _crackle = NewLoop(null, NewSpace(RadioBus, 6f), 12f, 14f);
        _murmur = NewLoop(null, NewFlat(AmbientBus), 2.5f, 3f);
        _fan = NewLoop(null, NewSpace(AmbientBus, 3f), 1.6f, 2.5f);
        _hiss = NewLoop(null, NewSpace(AmbientBus, 1.5f), 2.5f, 1.6f);
        _boil = NewLoop(null, NewSpace(AmbientBus, 1.5f), 4f, 1.4f);
        _snore = NewLoop(null, NewSpace(SfxBus, 2f), 4f, 6f);
        _purr = NewLoop(null, NewFlat(AmbientBus), 1.5f, 4f);
        _cafe = NewLoop(null, NewFlat(MusicBus), 3f, 5f);
        _city = NewLoop(null, NewFlat(AmbientBus), 1.5f, 2f);
        _run = NewLoop(null, NewSpace(AmbientBus, 9f), 5f, 2.5f);
        _whiz = NewLoop(null, NewSpace(AmbientBus, 2.5f), 16f, 20f);
        _pub = NewLoop(null, NewFlat(AmbientBus), 1.3f, 1.8f);
        LibraryLoops();
        PartyLoops();
        NightLoops();
        _evLoops = new[] { _phone, _crackle, _gale, _murmur, _fan, _hiss, _boil, _copier };
        _phone.Position = PhonePos;
        _crackle.Position = Layout.SpeakerPos;
        _gale.Position = Layout.PlayerWindow;
        _fan.Position = RoomFx.BeamFrom;
        _hiss.Position = _boil.Position = Layout.KettlePos;
        _snore.Position = SnitchDesk;
    }

    /// Zdarzenia, przedmioty, sklepik, boisko, hospitant i knajpa: liczone po cichu w tle (ok. 1 s CPU), menu na to nie czeka.
    /// Gotowe próbki odbiera Tick na głównym wątku.
    void RenderLater()
    {
        var jobs = new List<(Func<float[]> make, bool loop, Action<AudioStreamWav> set)>();
        void One(Func<float[]> make, Action<AudioStreamWav> set, string? file = null)
        {
            if (Recorded(file) is { } w) set(w); else jobs.Add((make, false, set));
        }
        void Long(Func<float[]> make, Loop l) => jobs.Add((make, true, w => l.Stream = w));
        AudioStreamWav[] Bank(int n, Func<int, float[]> make, params string?[] files)
        {
            var a = new AudioStreamWav[n];
            for (int i = 0; i < n; i++) { int k = i; One(() => make(k), w => a[k] = w, k < files.Length ? files[k] : null); }
            return a;
        }

        RenderParty(Long, (make, set) => One(make, set), (n, make) => Bank(n, make));       // zaczyna się od przyjazdu, a ten jest pierwszy w nowej grze
        // potem sklepik, bo da się do niego wejść prosto z menu
        Long(SynthEvents.Lounge, _cafe);
        One(SynthEvents.ShopBell, w => _shopBell = w);
        Long(SynthEvents.PurrLoop, _purr);
        One(SynthEvents.Cash, w => _cash = w);
        One(SynthEvents.Knock, w => _knock = w);
        _mhm = Bank(2, SynthEvents.Mhm);
        One(SynthEvents.HintGood, w => _hintGood = w);
        One(SynthEvents.HintBad, w => _hintBad = w);
        Long(SynthEvents.PhoneLoop, _phone);
        Long(SynthEvents.SnoreLoop, _snore);
        Long(SynthEvents.Murmur, _murmur);
        Long(SynthEvents.RadioCrackle, _crackle);
        Long(SynthEvents.FanLoop, _fan);
        Long(SynthEvents.KettleHiss, _hiss);
        Long(SynthEvents.KettleBoil, _boil);
        One(SynthEvents.Gong, w => _gong = w);
        One(SynthEvents.DoorSlam, w => _doorSlam = w);
        One(SynthEvents.PowerDown, w => _powerDown = w, "prad_awaria");
        One(SynthEvents.PowerUp, w => _powerUp = w);
        One(SynthEvents.Wings, w => _wings = w);
        One(SynthEvents.PaperTear, w => _tear = w);
        One(SynthEvents.SlideClick, w => _slide = w);
        One(SynthEvents.KettleOff, w => _kettleOff = w);
        One(SynthEvents.Beep, w => _beep = w);
        One(SynthEvents.Siren, w => _siren = w);
        One(SynthEvents.Ding, w => _ding = w);
        One(SynthEvents.SadBone, w => _bone = w);
        One(SynthEvents.Snort, w => _snort = w);
        One(SynthEvents.TubeUp, w => _tubeUp = w);
        One(SynthEvents.Pfft, w => _pfft = w);
        One(SynthEvents.Pac, w => _pac = w);
        One(SynthEvents.Stars, w => _stars = w);
        One(SynthEvents.HeadThud, w => _thud = w);
        One(SynthEvents.Busted, w => _busted = w);
        One(SynthEvents.Tin, w => _tin = w);
        One(SynthEvents.Hic, w => _hic = w, "czkawka");
        _ow = Bank(2, SynthEvents.Ow);
        _door = Bank(2, SynthEvents.DoorCreak, null, "drzwi_zamkniecie");
        _sneak = Bank(2, SynthEvents.Sneak);
        _shoe = Bank(2, SynthEvents.Squeak);
        _flutter = Bank(2, SynthEvents.PaperFlutter, "kartki_1", "kartki_2");
        _coo = Bank(2, SynthEvents.Coo, "golab_1", "golab_2");
        _deal = Bank(2, SynthEvents.PaperDeal);
        _tock2 = Bank(2, SynthEvents.Tock);
        _plask = Bank(3, SynthEvents.PelletWall);
        One(SynthEvents.Buzz, w => _buzz = w);
        One(SynthEvents.PenCross, w => _cross = w);
        One(SynthEvents.PaperIn, w => _paperIn = w);
        _cloth = Bank(4, SynthEvents.PhoneCloth);
        _type = Bank(3, SynthEvents.TypeTick);
        One(SynthPitch.Focus, w => _focus = w);

        Long(SynthPitch.CityLoop, _city);
        Long(SynthPitch.RunLoop, _run);
        Long(SynthPitch.Whiz, _whiz);
        _whistle = Bank(3, SynthPitch.Whistle);
        _shout = Bank(SynthPitch.Shouts, SynthPitch.Shout);
        _kick = Bank(3, SynthPitch.Kick);
        _turf = Bank(2, SynthPitch.TurfStep);
        One(SynthPitch.Gloves, w => _gloves = w);
        One(SynthPitch.Applause, w => _applause = w);
        One(SynthPitch.Net, w => _net = w);
        One(SynthPitch.Groan, w => _groan = w);
        One(SynthPitch.Fence, w => _fence = w);
        One(SynthPitch.Leap, w => _leap = w);
        _flop = Bank(2, SynthPitch.Flop);
        _heel = Bank(2, SynthPitch.Heel);
        _scrib = Bank(2, SynthPitch.Scribble);
        One(SynthPitch.ChairSit, w => _sit = w);
        One(SynthPitch.PenDown, w => _penDown = w);
        Long(SynthPitch.PubLoop, _pub);
        One(SynthPitch.Mugs, w => _mugs = w);
        RenderLibrary(Long, (make, set) => One(make, set), (n, make) => Bank(n, make));
        RenderNight(Long, (make, set) => One(make, set), (n, make) => Bank(n, make));

        int next = -1;
        void Work()
        {
            int i;
            while (!System.Threading.Volatile.Read(ref _quit) && (i = System.Threading.Interlocked.Increment(ref next)) < jobs.Count)
            {
                try { _fresh.Enqueue((Synth.ToPcm(jobs[i].make()), jobs[i].loop, jobs[i].set)); }
                catch (Exception e) { Console.Error.WriteLine("Synteza w tle: " + e.Message); }
            }
        }
        int threads = Math.Clamp(System.Environment.ProcessorCount / 2, 1, 3);
        for (int k = 0; k < threads; k++)
        {
            var t = new System.Threading.Thread(Work) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "synteza" };
            t.Start();
        }
    }

    AudioStreamPlayer NewFlat(StringName bus)
    {
        var p = new AudioStreamPlayer { Bus = bus };
        AddChild(p);
        _flats.Add(p);
        return p;
    }

    /// unit = odległość, z której źródło gra z nominalną głośnością.
    AudioStreamPlayer3D NewSpace(StringName bus, float unit)
    {
        var p = new AudioStreamPlayer3D { Bus = bus, UnitSize = unit, MaxDb = 3f, AttenuationFilterCutoffHz = 20500f, AreaMask = 0 };
        AddChild(p);
        _spaces.Add(p);
        return p;
    }

    Loop NewLoop(AudioStreamWav? s, Node player, float up, float down, bool keep = false)
    {
        var l = new Loop(s, player, up, down, keep);
        _loops.Add(l);
        return l;
    }

    public void SetVolume(float v01)
    {
        v01 = Mathf.Clamp(v01, 0f, 1f);
        if (Mathf.Abs(v01 - _volume) < 0.0005f) return;       // Game woła to co klatkę
        _volume = v01;
        AudioServer.SetBusMute(0, v01 < 0.005f);
        AudioServer.SetBusVolumeDb(0, v01 < 0.005f ? -80f : Mathf.LinearToDb(v01 * v01));
    }

    // ---------- odtwarzanie ----------

    float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
    AudioStreamWav Pick(AudioStreamWav[] bank) => bank[_rng.Next(bank.Length)];

    void Flat(AudioStreamWav? s, float db, float pitch = 1f) => FlatOn(SfxBus, s, db, pitch);

    void FlatOn(StringName bus, AudioStreamWav? s, float db, float pitch)
    {
        if (s == null || _burst > BurstLimit) return;
        var p = _flatPool[0];
        foreach (var c in _flatPool) if (!c.Playing) { p = c; break; }
        p.Bus = bus;
        p.Stream = s;
        p.VolumeDb = db;
        p.PitchScale = pitch;
        p.Play();
    }

    void At(AudioStreamWav? s, Vector3 pos, float db, float pitch = 1f, float unit = 5f, StringName? bus = null)
    {
        if (s == null || _burst > BurstLimit) return;
        var p = _spacePool[0];
        foreach (var c in _spacePool) if (!c.Playing) { p = c; break; }
        p.Bus = bus ?? SfxBus;
        p.Stream = s;
        p.Position = pos;
        p.UnitSize = unit;
        p.VolumeDb = db;
        p.PitchScale = pitch;
        p.Play();
    }

    /// Zagra za t sekund czasu gry (pauza go wstrzymuje).
    void Later(float t, AudioStreamWav? s, Vector3? pos, float db, float pitch = 1f, float unit = 5f, bool ofEvent = true) =>
        _cues.Add(new Cue(_now + t, s, pos, db, pitch, unit, ofEvent));

    void TickCues(float dt)
    {
        _now += dt;
        for (int i = _cues.Count - 1; i >= 0; i--)
        {
            var c = _cues[i];
            if (c.Due > _now) continue;
            _cues.RemoveAt(i);
            if (c.Pos is { } at) At(c.Snd, at, c.Db, c.Pitch, c.Unit);
            else Flat(c.Snd, c.Db, c.Pitch);
        }
    }

    void Hold(bool paused)
    {
        foreach (var p in _flats) p.StreamPaused = paused;
        foreach (var p in _spaces) p.StreamPaused = paused;
    }

    void StopShots()
    {
        foreach (var p in _flatPool) p.Stop();
        foreach (var p in _spacePool) p.Stop();
    }

    void CutPlayerSounds()
    {
        _inhale.Target = _exhale.Target = 0f;
        _inhale.Cut();
        _exhale.Cut();
        _heartT = _fanT = 0f;
    }

    // ---------- zdarzenia ----------

    void OnPhase(GamePhase from, GamePhase to)
    {
        if (to == GamePhase.Paused) { Hold(true); return; }
        if (from == GamePhase.Paused) Hold(false);
        if (from == GamePhase.Shop) _krysia.Stop();
        if (to is GamePhase.Caught or GamePhase.TimeUp or GamePhase.Won) CloseEvent();
        _pubOn = false;
        CloseScenes();
        Outdoors(Field);
        bool handed = G.X.On && G.X.Done;                      // arkusz oddany: najpierw słychać długopis i kartkę
        switch (to)
        {
            case GamePhase.Shop:
                _windIn.Cut(); _windOut.Cut(); _room.Cut(); _hum.Cut(); _drone.Cut();
                Flat(_shopBell, -9f, R(0.97f, 1.04f));
                _hoverT = 1.4f;                                // najpierw dzwonek, potem "mhm"
                break;
            case GamePhase.Caught:
                CutPlayerSounds();
                _bass.Cut(); _brush.Cut();
                Flat(_caught, -1f);
                if (Field) Later(0.12f, _whistle[1], G.S.TeacherHead, -1f, 1f, 9f, false);
                break;
            case GamePhase.TimeUp:
                if (Field) { At(_bell, SchoolPos, 2f, 1f, 9f, MuffBus); FinalWhistle(0.5f); }
                else if (handed) Later(HandIn, _bell, BellPos, -5f, 1f, 9f, false);
                else At(_bell, BellPos, -5f, 1f, 9f);
                break;
            case GamePhase.Won:
                if (handed) Later(HandIn, _won, null, -5f, 1f, 5f, false);
                else Flat(_won, -5f);
                if (Field) { FinalWhistle(1.3f); break; }
                _bellT = handed ? 1.3f + HandIn : 1.3f;        // najpierw nagroda, potem dzwonek
                break;
        }
    }

    void OnTeacher(TeacherState from, TeacherState to)
    {
        if (G.S.Phase == GamePhase.Shop) return;
        if (Field)
        {
            // Trener gwiżdże krótko, gdy zaraz spojrzy: zanim się rozejrzy i na początku akcji. Gdy odwraca wzrok, milczy.
            if (to == TeacherState.Pausing && G.B.Phase is PitchPhase.Far or PitchPhase.Attack)
                At(_whistle[0], G.S.TeacherHead, G.B.Phase == PitchPhase.Far ? -7f : -11f, R(0.98f, 1.02f), 9f);
            return;
        }
        // Distracted i Asking odwracają go od tablicy bez Turning, więc też szeleszczą.
        bool called = to is TeacherState.Distracted or TeacherState.Asking && from is TeacherState.Writing or TeacherState.Pausing or TeacherState.TurningBack;
        if (!called && to is not (TeacherState.Turning or TeacherState.TurningBack)) return;
        var chest = G.S.TeacherPos + new Vector3(0f, 1.2f, 0f);
        float quick = Mathf.Clamp(0.6f / G.Level.TurnTime, 0.85f, 1.35f);
        bool front = to is TeacherState.Turning or TeacherState.Asking;
        At(Pick(_rustle), chest, (front ? -1f : -6f) + Ear, quick * R(0.95f, 1.05f), 7f);
        if (front) At(Pick(_creak), G.S.TeacherPos, -8f, R(0.95f, 1.15f), 5f);
    }

    void OnTeacherSaid(string text)
    {
        if (_burst > BurstLimit || G.S.Phase == GamePhase.Shop) return;
        if (Voices.Teacher(text) is { } spoken) { _teacherVoice.Play(spoken, Field ? 6f : Reading && G.S.Phase != GamePhase.Caught ? 3f : 4f, 0.15f); return; }
        if (Hushed(text)) return;
        _teacherVoice.Say(text, BossPitch, Field ? 1f : Reading && G.S.Phase != GamePhase.Caught ? LibrarianDb : -3f, G.S.Phase == GamePhase.Caught ? 0.55f : 0f);   // trener woła przez pół boiska
    }

    float BossPitch => Field ? CoachVoice : Reading ? LibrarianVoice : PartyVoice ?? VoicePitch[Mathf.Clamp(G.Level.Set, 0, VoicePitch.Length - 1)];

    /// Skąd mówi młodzież w scenach końcowych: następca ze swojej ławki, a znajomi (przy drzwiach, w knajpie) stamtąd, gdzie patrzy kamera.
    static Vector3 StageVoice()
    {
        float d = G.F.RookAt.DistanceTo(G.S.CameraPos);
        return d is > 0.8f and < 12f ? G.F.RookAt : G.S.CameraPos + G.S.CameraForward * 2.2f;
    }

    void OnStudentSaid(string text)
    {
        if (_burst > BurstLimit || G.S.Phase == GamePhase.Shop) return;
        if (_hurtAt == _now) return;                           // "Ała!" zagrało już przy trafieniu
        // Pytanie pada w Begin(), czyli przed EventStarted; wszystko inne mówi kapuś.
        _studentAt = _ev == "pytanie" && !_evOn ? AskerPos : Phases.Away(G.S.Phase) ? StageVoice() : G.P.On ? GuestMouth() : SnitchPos;
        if (Voices.Student(text) is { } spoken) { _studentVoice.Play(spoken, 1f, 0f); return; }
        _studentVoice.Say(text, 1.62f, -5f, 0f);
    }

    /// Szept bez nagrania zostaje samym napisem: bełkot z sylab nie umie szeptać.
    void OnBuddySaid(string text)
    {
        if (_burst > BurstLimit || Voices.Buddy(text) is not { } spoken) return;
        _buddyVoice.Play(spoken, 3f, 0f);
    }

    /// Gracz mówi z własnej głowy, więc bez kierunku. Każda następna kwestia sceny ucina poprzednią.
    void OnFinaleSaid(string who, string what)
    {
        _ownVoice.Stop();
        if (_burst > BurstLimit || who != "Ty" || Voices.You(what) is not { } spoken) return;
        _ownVoice.Stream = spoken;
        _ownVoice.VolumeDb = -4f;
        _ownVoice.Play();
    }

    void OnInhaleStarted() => Flat(_led[0], -12f, R(0.98f, 1.03f));
    void OnInhaleEnded(float lung) => Flat(_led[1], -15f, R(0.97f, 1.02f));
    void OnPuffed(float mass, float cloud) { if (mass > 0.15f || G.X.On && mass >= 0.06f) _puffed = true; }   // na egzaminie skupia już mały buch

    /// Radiowęzeł zagłusza gracza: słychać to po stłumionym kaszlu i oknie.
    static bool Masked => G.S.Mod.NoiseMask > 0.5f;

    void OnCoughed(bool player)
    {
        if (G.S.Phase == GamePhase.Shop) return;
        bool masked = Masked;
        if (player) { _exhale.Cut(); FlatOn(masked ? MuffBus : SfxBus, Pick(_cough), masked ? -4f : -5f, R(0.95f, 1.05f)); }
        else if (!Field) At(Pick(_cough), RandomSeat(), masked ? -9f : -8f, R(1.08f, 1.3f), 4f, masked ? MuffBus : SfxBus);
    }

    void OnWindow(bool open)
    {
        if (Field || G.S.Phase is not (GamePhase.Playing or GamePhase.Menu or GamePhase.Intro)) return;
        if (open) At(_squeak, Layout.PlayerWindow, -8f, R(0.95f, 1.06f), 3f);
        else At(_slam, Layout.PlayerWindow, Masked ? -4f : 0f, R(0.96f, 1.03f), 4f, Masked ? MuffBus : SfxBus);
    }

    void OnUiClick()
    {
        _ui.PitchScale = R(0.96f, 1.07f);
        _ui.Play();
    }

    Vector3 RandomSeat()
    {
        if (Reading) return ReaderSeat();
        if (G.P.On) return FeastSeat();
        int col = _rng.Next(3);
        _seatRow = (_seatRow + 1 + _rng.Next(3)) % 4;
        if (col == Layout.PlayerCol && _seatRow == Layout.PlayerRow) col = 1;
        return new Vector3(Layout.DeskX[col], 1.0f, Layout.DeskZ[_seatRow] + Layout.SeatBehindDesk);
    }

    // ---------- zdarzenia losowe ----------

    void OnEventWarned(GameEvent e)
    {
        CloseEvent();
        if (_burst > BurstLimit) return;
        _ev = e.Id;
        _evT = 0f;
        Flat(e.Good ? _hintGood : _hintBad, e.Good ? -10f : -8f, R(0.98f, 1.03f));
        switch (e.Id)
        {
            case "radiowezel": At(_led[0], Layout.SpeakerPos, -2f, 0.7f, 6f, RadioBus); break;         // ktoś włącza mikrofon
            case "golab": Later(0.6f, _coo[1], PigeonHome, -14f, R(0.98f, 1.06f), 3f); break;          // coś siedzi na szafie
            case "czujnik": Later(0.7f, _beep, Layout.SensorPos, -18f, 0.8f, 3f); break;
        }
    }

    void OnEventStarted(GameEvent e)
    {
        if (_burst > BurstLimit) return;
        _ev = e.Id;
        _evOn = true;
        _evT = _evNext = _beat = 0f;
        _evN = 0;
        var s = G.S;
        switch (e.Id)
        {
            case "telefon": _phone.Position = PhonePos; _phone.Target = 0.55f; break;
            case "pytanie": _evNext = 0.2f; break;
            case "spozniony":
                At(_door[0], Layout.DoorPos, -3f, R(0.95f, 1.05f), 6f);
                Later(1.42f, _door[1], Layout.DoorPos, -3f, R(0.96f, 1.05f), 6f, false);
                _lateT = 14f; _latePath = 0.3f; _lateSteps = 0;
                _lastLate = LatePos;
                break;
            case "radiowezel":
                At(_gong, Layout.SpeakerPos, -4f, 1f, 6f, RadioBus);
                _crackle.Target = 0.8f;
                break;
            case "przeciag":
                Later(0.18f, _doorSlam, Layout.DoorPos, -4f, R(1.1f, 1.2f), 6f);                           // skrzydło odskakuje w ścianę
                for (int i = 0; i < 4; i++)
                    Later(0.1f + 0.42f * i + R(0f, 0.2f), Pick(_flutter), new Vector3(Layout.DeskX[_rng.Next(3)], 0.8f, Layout.DeskZ[_rng.Next(4)]), -6f - 2f * i, R(0.85f, 1.15f), 3.5f);
                break;
            case "prad": At(_powerDown, CeilingPos, -3f, 1f, 6f); break;
            case "golab":
                At(_wings, new Vector3(0.9f, 2.9f, 2f), -11f, R(1f, 1.06f), 3f);                          // łuk nad ławkami, 1.2 s
                Later(0.5f, _wings, Layout.PigeonPos, -9f, R(0.94f, 1f), 2.2f);
                _evNext = 1.6f;
                break;
            case "kartkowka":
                _evNext = 1.5f; _penT = 1.2f;
                At(_tear, s.TeacherPos + new Vector3(0f, 1.1f, 0f), -8f, R(0.95f, 1.05f), 6f);
                Later(0.8f, _tear, RandomSeat(), -11f, R(1.1f, 1.25f), 3.5f);
                break;
            case "slajdy":
                _fan.Target = 0.6f;
                _evNext = 1.14f;                                                                          // lampa zapala się, gdy ekran zjedzie
                At(_slide, RoomFx.BeamFrom, -8f, 0.85f, 4f);                                          // rzutnik startuje
                break;
            case "ksero":
                _copier.Target = 0.75f;
                At(_slide, LibraryPlan.Copier, -3f, 0.7f, 5f);
                break;
        }
    }

    void OnEventEnded(GameEvent e)
    {
        // Pożegnanie tylko przy naturalnym końcu; przerwana lekcja i restart kończą się ciszą.
        bool live = _evOn && _ev == e.Id && G.S.Phase == GamePhase.Playing;
        CloseEvent();
        if (!live) return;
        switch (e.Id)
        {
            case "telefon": At(_led[1], PhonePos, -5f, 0.9f, 4f); break;                                  // odrzucone
            case "radiowezel": At(_led[1], Layout.SpeakerPos, 0f, 0.65f, 6f, RadioBus); break;
            case "przeciag": Later(0.32f, _doorSlam, Layout.DoorPos, 1f, R(0.95f, 1.03f), 6f, false); break; // i zatrzaskuje się
            case "prad": At(_powerUp, CeilingPos, -7f, 1f, 6f); break;
            case "golab": At(_wings, Layout.PigeonPos + new Vector3(-0.6f, 0.4f, 0f), -8f, R(1.05f, 1.15f), 2.2f); break;
            case "slajdy": At(_slide, RoomFx.BeamFrom, -8f, 0.8f, 4f); break;
            case "ksero": At(_slide, LibraryPlan.Copier, -4f, 0.62f, 5f); break;
            case "czajnik": At(_kettleOff, Layout.KettlePos, -5f, R(0.97f, 1.03f), 2f); break;
        }
    }

    /// Pętle gasną własnym tempem, zaległe dźwięki zdarzenia przepadają. Można wołać zawsze i podwójnie.
    void CloseEvent()
    {
        if (_ev == "pytanie") _studentVoice.Stop();
        _ev = "";
        _evOn = false;
        _ask = 0f;
        foreach (var l in _evLoops) l.Target = 0f;
        for (int i = _cues.Count - 1; i >= 0; i--) if (_cues[i].OfEvent) _cues.RemoveAt(i);
        _radioVoice.Stop();
    }

    /// Natychmiastowa cisza po wszystkim, co doszło ze zdarzeniami, przedmiotami i sklepikiem.
    void CutExtras()
    {
        CloseEvent();
        _cues.Clear();
        foreach (var l in _evLoops) l.Cut();
        _snore.Target = _purr.Target = _cafe.Target = 0f;
        _snore.Cut(); _purr.Cut(); _cafe.Cut();
        _studentAt = SnitchPos;
        _lateT = _asleep = _shopT = _hoverT = 0f;
        _tubeOn = false;
        _hover = null;
        _rookIn.Target = _rookOut.Target = 0f;
        _rookIn.Cut(); _rookOut.Cut();
        ResetExam();
        CutParty();
    }

    void TickEvent(GameState s, float dt)
    {
        if (s.Phase != GamePhase.Playing) { _lateT = 0f; return; }
        TickAsk(dt);
        TickLatecomer(dt);
        if (_ev == "") return;
        _evT += dt;
        if (!_evOn)
        {
            if (_ev == "przeciag") _gale.Target = 0.13f;
            if (_ev != "czajnik") return;
            float w = Mathf.Clamp(1f - G.EventWarn / 2.5f, 0f, 1f);                                       // woda szumi już przy zapowiedzi
            _hiss.Target = 0.05f + 0.21f * w;
            _hiss.Pitch = 0.72f + 0.33f * w;
            return;
        }
        _evNext -= dt;
        switch (_ev)
        {
            case "pytanie":
                // student brnie dalej, prowadzący co chwilę potakuje
                if (G.Event is StudentQuestionEvent { Voiced: true }) break;                              // prawdziwe głosy same prowadzą rozmowę
                if (_studentVoice.Busy || _evT > 7f) { _evNext = 0.18f; break; }
                if (_evNext > 0f) break;
                if (_evN++ % 2 == 0)
                {
                    At(Pick(_mhm), s.TeacherHead, -6f, BossPitch * R(0.97f, 1.04f), 7f);
                    _evNext = 0.62f;
                }
                else
                {
                    _studentAt = AskerPos;
                    _studentVoice.Say(Mumble[_rng.Next(Mumble.Length)], 1.55f, -9f, 0f);
                }
                break;
            case "przeciag":
                _gale.Target = 0.52f * Mathf.Exp(-Mathf.Max(0f, _evT - 1.3f) / 1.1f);
                _gale.Pitch = 1.12f + 0.18f * Mathf.Exp(-_evT);
                break;
            case "prad":
                _murmur.Target = _evT < 0.9f ? 0f : 0.42f * Mathf.SmoothStep(0.9f, 2.4f, _evT) * (1f - 0.75f * Mathf.SmoothStep(3.5f, 8f, _evT));
                break;
            case "golab":
                if (_evNext > 0f || _evT > 5.2f) break;
                At(Pick(_coo), Layout.PigeonPos, -12f, R(0.94f, 1.07f), 2.2f);
                _evNext = R(1.5f, 2.2f);
                break;
            case "kartkowka":
                if (_evNext <= 0f && _evT < 9f)
                {
                    At(Pick(_deal), s.TeacherPos + new Vector3(R(-0.6f, 0.6f), 0.78f, 0f), -4f, R(0.92f, 1.1f), 4f);
                    _evNext = R(0.75f, 1.2f);
                }
                _penT -= dt;
                if (_penT <= 0f)
                {
                    // ktoś nerwowo pstryka długopisem
                    _penT = R(0.7f, 1.7f);
                    var seat = RandomSeat();
                    for (int i = 1 + _rng.Next(3); i > 0; i--) Later(0.13f * i, _pen, seat, R(-14f, -10f), R(0.8f, 0.95f), 3f);
                }
                break;
            case "slajdy":
                if (_evNext > 0f) break;
                At(_slide, RoomFx.BeamFrom, -4f, R(0.97f, 1.03f), 4f);
                _evNext += 3.3f;                                                                          // rytm slajdów z Classroom
                break;
            case "czajnik":
                float k = Mathf.SmoothStep(0f, 1.4f, _evT);
                _hiss.Target = 0.26f - 0.10f * k;
                _hiss.Pitch = 1.05f - 0.15f * k;
                _boil.Target = 0.42f * k;
                _boil.Pitch = 0.94f + 0.08f * k;
                break;
            case "czujnik":
                float heat = Mathf.Clamp(s.SensorHeat, 0f, 1f);
                _beat += dt * Mathf.Lerp(1.3f, 8f, heat);                                                 // tempo diody z Classroom
                if (_beat < 1f) break;
                _beat -= 1f;
                At(_beep, Layout.SensorPos, Mathf.Lerp(-19f, -10f, heat), Mathf.Lerp(1f, 1.55f, heat), 3f);
                break;
        }
    }

    void OnAnnounced(string text)
    {
        if (_burst > BurstLimit || G.S.Phase == GamePhase.Shop) return;
        if (Voices.Radio(text) is { } spoken) { _radioVoice.Play(spoken, 7f, 1.5f); return; }
        _radioVoice.Say(text, 0.95f, 0f, 1.5f, 48);                                                        // po gongu
    }

    void OnSensorAlarm() => At(_siren, Layout.SensorPos, -10f, 1f, 3.5f);

    // ---------- odpowiedź ustna ----------

    void OnQuestionAsked(Question q, float time)
    {
        if (_burst > BurstLimit) return;
        _ask = _askLen = Mathf.Max(0.1f, time);
        _askT = 0.4f;
    }

    void TickAsk(float dt)
    {
        if (_ask <= 0f) return;
        _ask -= dt;
        _askT -= dt;
        if (_ask <= 0f || _askT > 0f) return;
        float k = 1f - _ask / _askLen;
        _tock = !_tock;
        Flat(_tock2[_tock ? 1 : 0], Mathf.Lerp(-11f, -4f, k), 1f + 0.12f * k);
        _askT += Mathf.Lerp(0.5f, 0.24f, k * k);
    }

    void OnQuestionAnswered(AnswerResult r)
    {
        _ask = 0f;
        switch (r)
        {
            case AnswerResult.Right: Flat(_ding, -10f); break;
            case AnswerResult.Wrong: Later(0.12f, _bone, null, -7f, 1f, 5f, false); break;
            case AnswerResult.Late: Later(0.12f, _bone, null, -7f, 0.89f, 5f, false); break;
            case AnswerResult.Smoke: Flat(_snort, -4f, R(0.96f, 1.04f)); break;
        }
    }

    // ---------- spóźniony ----------

    Vector3 LatePos => _game?.Students.LatecomerPos ?? Layout.DoorPos;

    /// Kroki na palcach liczone z przebytej drogi; przy ławce skrzypi krzesło.
    void TickLatecomer(float dt)
    {
        if (_lateT <= 0f) return;
        _lateT -= dt;
        var p = LatePos;
        float d = new Vector2(p.X - _lastLate.X, p.Z - _lastLate.Z).Length();
        _lastLate = p;
        if (d < 0.0005f || d > 0.8f) return;                   // stoi albo został przestawiony
        foreach (var seat in LateSeats)
        {
            if (_lateSteps < 3 || new Vector2(p.X, p.Z).DistanceTo(seat) > 0.6f) continue;
            _lateT = 0f;
            At(Pick(_chair), new Vector3(seat.X, 0.45f, seat.Y), -5f, R(0.85f, 0.95f), 4f);
            return;
        }
        _latePath += d;
        if (_latePath < SneakLen) return;
        _latePath -= SneakLen;
        _lateSteps++;
        var foot = new Vector3(p.X, 0.05f, p.Z);
        At(_sneak[_lateSteps % 2], foot, R(-7f, -4f), R(0.92f, 1.08f), 3.6f);
        if (_lateSteps % 4 == 3) At(Pick(_shoe), foot, R(-16f, -12f), R(0.9f, 1.1f), 3.6f);
    }

    // ---------- spluwka i saszetki ----------

    void OnTubeFired(Vector3 from, Vector3 dir) => Flat(_pfft, -7f, R(0.95f, 1.06f));
    void OnPouch() => Flat(_tin, -6f, R(0.97f, 1.04f));
    void OnHiccup() => Flat(_hic, -8f, R(0.94f, 1.1f));

    void OnPelletHit(PelletTarget t, int who, Vector3 at)
    {
        if (_burst > BurstLimit) return;
        switch (t)
        {
            case PelletTarget.Wall:
                At(Pick(_plask), at, 0f, R(0.9f, 1.08f), 4f);
                break;
            case PelletTarget.Student:
                _hurtAt = _now;
                At(_pac, at, -4f, R(0.95f, 1.08f), 4f);
                Later(0.1f, Pick(_ow), at, -6f, who % 2 == 0 ? R(0.76f, 0.86f) : R(1.05f, 1.18f), 4.5f, false);
                break;
            case PelletTarget.Snitch:
                At(_pac, at, -3f, R(0.95f, 1.05f), 4f);
                Later(0.09f, _stars, at + new Vector3(0f, 0.25f, 0f), -13f, 1f, 4f, false);
                if (_asleep < 0.6f) Later(0.6f, _thud, SnitchDesk, 1f, R(0.96f, 1.03f), 4f, false);   // leżącego już nie kładzie
                break;
            case PelletTarget.Teacher:
                At(_pac, at, -1f, R(0.95f, 1.05f), 7f);
                Later(0.07f, _busted, null, -4f, 1f, 5f, false);
                break;
        }
    }

    void TickItems(GameState s, float dt)
    {
        bool play = s.Phase == GamePhase.Playing;
        if (!play || s.TubeRaise < 0.05f) _tubeOn = false;
        else if (!_tubeOn && s.TubeRaise > 0.1f) { _tubeOn = true; Flat(_tubeUp, -12f, R(0.96f, 1.05f)); }

        _asleep = play && s.SnitchStunned > 0f ? _asleep + dt : 0f;
        _snore.Target = _asleep > 1.5f && s.SnitchStunned > 0.35f ? 0.6f : 0f;
    }

    // ---------- boisko ----------

    /// Lekcja na boisku. Sklepik po WF jest już pod dachem, choć G.B.On jeszcze trzyma.
    static bool Field => G.B.On && G.S.Phase != GamePhase.Shop;

    /// Zmiana dachu nad głową: tło poprzedniego miejsca milknie od razu, nowe wchodzi łagodnie. Pogłos ma tylko sala.
    void Outdoors(bool open)
    {
        if (open) { _room.Cut(); _hum.Cut(); _windIn.Cut(); }
        else { _city.Cut(); _run.Cut(); _whiz.Cut(); }
        int bus = AudioServer.GetBusIndex("Sfx");
        if (AudioServer.IsBusEffectEnabled(bus, 0) == open) AudioServer.SetBusEffectEnabled(bus, 0, !open);
    }

    /// Środek drużyny: 0 rywale, 1 nasi.
    static Vector3 Middle(int team)
    {
        var sum = Vector3.Zero;
        for (int i = 0; i < 4; i++) sum += G.B.Men[team * 4 + i].Pos;
        return sum / 4f;
    }

    /// Okrzyk zawodnika. word: numer z SynthPitch.Shout, 0-3 wołają atakujący, 4-5 obrona. Opóźniony przepada, gdy lekcja się skończy.
    void Shout(int man, int word, float db, float delay = 0f)
    {
        var at = G.B.Men[man].Pos + ManMouth;
        float pitch = ManPitch[man] * R(0.97f, 1.04f);
        if (delay > 0f) Later(delay, _shout[word], at, db, pitch, 9f);
        else At(_shout[word], at, db, pitch, 9f);
    }

    /// Koniec zajęć na boisku: dwa krótkie i długi zamiast dzwonka.
    void FinalWhistle(float t)
    {
        var at = G.S.TeacherHead;
        Later(t, _whistle[0], at, -8f, 1f, 9f, false);
        Later(t + 0.3f, _whistle[0], at, -8f, 1f, 9f, false);
        Later(t + 0.6f, _whistle[1], at, -8f, 1f, 9f, false);
    }

    /// Tło boiska. Gracz z vape'em przy ustach ma usłyszeć akcję, zanim ją zobaczy: rośnie tupot, a okrzyki gęstnieją i zbliżają się.
    /// Atak naszych brzmi podobnie, ale zostaje daleko: tupot ledwo głośniejszy niż w spokojnej grze, wołają tylko nasi i ciszej.
    void TickField(GameState s, float dt)
    {
        if (!Field) { _city.Target = _run.Target = _whiz.Target = 0f; return; }
        var b = G.B;
        bool play = s.Phase == GamePhase.Playing, live = s.Phase != GamePhase.Caught;                      // po złapaniu wszyscy stoją i patrzą
        bool attack = play && b.Phase == PitchPhase.Attack, shot = play && b.Phase == PitchPhase.Shot, away = play && b.Phase == PitchPhase.OurRun;
        float k = Mathf.Clamp(b.Time / Mathf.Max(0.1f, b.Length), 0f, 1f);
        float rush = shot ? 1f : attack ? Mathf.Lerp(0.55f, 1f, k) : 0f;
        _rush = MeshKit.Damp(_rush, rush, rush > _rush ? 4f : 1.5f, dt);
        _ours = MeshKit.Damp(_ours, play && b.Phase is PitchPhase.OurRun or PitchPhase.OurShot or PitchPhase.OurGoal ? 1f : 0f, 1.5f, dt);

        _city.Target = 0.15f;
        _run.Position = Middle(0).Lerp(Middle(1), _ours);
        _run.Target = live ? Mathf.Max(Mathf.Lerp(0.28f, 0.95f, _rush), Mathf.Lerp(0.28f, 0.42f, _ours)) : 0f;
        _run.Pitch = 0.92f + 0.22f * _rush + 0.06f * _ours;
        _whiz.Position = b.Ball;                               // świst idzie za piłką, więc słychać, w który róg
        _whiz.Target = shot ? 0.15f + 0.75f * k * k : 0f;
        _whiz.Pitch = 0.85f + 0.5f * k;

        if (!live || shot) return;
        _shoutT -= dt;
        if (_shoutT > 0f) return;
        if (attack)
        {
            bool ours = _rng.Next(4) == 0;
            Shout((ours ? 4 : 0) + _rng.Next(4), ours ? 4 + _rng.Next(2) : _rng.Next(4), Mathf.Lerp(-5f, 0f, _rush));
            _shoutT = Mathf.Lerp(0.62f, 0.34f, _rush) * R(0.8f, 1.2f);
        }
        else if (away)
        {
            Shout(4 + _rng.Next(4), k > 0.6f && _rng.Next(2) == 0 ? 9 : _rng.Next(4), Mathf.Lerp(-7f, -4f, k));
            _shoutT = Mathf.Lerp(0.85f, 0.45f, k) * R(0.85f, 1.15f);
        }
        else
        {
            Shout(_rng.Next(PitchState.Count), _rng.Next(4), R(-13f, -9f));
            _shoutT = R(1.8f, 4.8f);
        }
    }

    void OnBallKicked(Vector3 at, float power)
    {
        if (!Field) return;
        if (power > 0.7f) At(_kick[2], at, Mathf.Lerp(-4f, 1f, (power - 0.7f) / 0.3f), R(0.96f, 1.04f), 12f);
        else At(_kick[_rng.Next(2)], at, Mathf.Lerp(-6f, 2f, power / 0.7f), R(0.9f, 1.1f), at.Z > 0f ? 1.2f : 6f);   // wybicie spod naszej bramki jest tuż przy uchu
    }

    void OnPitch(PitchPhase p)
    {
        if (_burst > BurstLimit || !Field || G.S.Phase != GamePhase.Playing) return;
        var b = G.B;
        switch (p)
        {
            case PitchPhase.Attack:
                // Dwa głosy naraz: w spokojnej grze tego nie ma, więc wiadomo, że biegną na nas.
                int first = _rng.Next(4);
                Shout(first, 2, -3f);
                Shout((first + 2) % 4, _rng.Next(2), -4f, 0.17f);
                _shoutT = 0.55f;
                break;
            case PitchPhase.Saved:
                Flat(_gloves, 1f, R(0.95f, 1.05f));
                Later(0.28f, _applause, Middle(1) + ManMouth, 2f, R(0.97f, 1.04f), 10f);
                Shout(4 + _rng.Next(4), 7, -3f, 0.42f);
                _shoutT = 2.6f;
                break;
            case PitchPhase.Goal:
                At(_net, new Vector3(b.Target.X, b.Target.Y, PitchState.LineZ + 0.9f), 0f, R(0.95f, 1.05f), 2f);
                Later(0.22f, _groan, Middle(1) + ManMouth, 0f, R(0.96f, 1.04f), 10f, false);
                Shout(Mathf.Max(0, b.Shooter), 6, -5f, 0.3f);
                Later(0.62f, _whistle[2], G.S.TeacherHead, -7f, 1f, 9f, false);
                _shoutT = 3.2f;
                break;
            case PitchPhase.Miss:
                Later(0.22f, _fence, new Vector3(1.1f * b.Target.X, Mathf.Max(0.3f, b.Target.Y), PitchState.LineZ + 3f), 0f, R(0.94f, 1.06f), 4f, false);
                _shoutT = 2.2f;
                break;
            case PitchPhase.OurRun:
                // Jeden długi głos i żadnego gwizdka. Atak na nas zaczyna się gwizdkiem i dwoma krótkimi głosami naraz.
                Shout(4 + _rng.Next(4), 8, -5f);
                _shoutT = 0.95f;
                break;
            case PitchPhase.OurShot:
                _shoutT = 1.5f;                                // wszyscy patrzą za piłką
                break;
            case PitchPhase.OurGoal:
                // Radość dolatuje z drugiego końca boiska: przy uchu jest o jakieś 8 dB cichsza niż akcja pod naszą bramką.
                int star = Mathf.Max(4, b.Shooter);
                At(_net, b.Target + new Vector3(0f, 0f, -0.9f), 0f, R(0.92f, 1f), 9f);
                Shout(star, 6, 0f, 0.12f);
                Shout(4 + (star + 1) % 4, 6, -1f, 0.34f);
                Shout(4 + (star + 2) % 4, 6, -2f, 0.55f);
                Shout(4 + (star + 3) % 4, 7, -1f, 1.1f);
                Later(0.45f, _applause, Middle(1) + ManMouth, 2f, R(0.97f, 1.04f), 10f);
                Later(0.7f, _whistle[2], G.S.TeacherHead, -7f, 1f, 9f);
                _shoutT = 3.6f;
                break;
            case PitchPhase.OurMiss:
                if (b.HeldFar) At(_gloves, b.Target, 1f, R(0.78f, 0.84f), 9f);
                Later(b.HeldFar ? 0.3f : 0.12f, _groan, Middle(1) + ManMouth, -1f, R(1.02f, 1.1f), 10f);
                _shoutT = 2.4f;
                break;
        }
    }

    /// Skok bramkarza, czyli gracza. Źródło stoi metr od głowy, przy murawie, po stronie skoku: w położonym kadrze samo przechodzi do dolnego ucha.
    void OnKeeperJumped(int side, bool landed)
    {
        if (!Field) return;
        var at = G.S.CameraPos + new Vector3(0.45f * side, -0.87f, -0.2f);
        if (!landed) At(_leap, at, side == 0 ? -10f : -8f, (side == 0 ? 1.08f : 1f) * R(0.96f, 1.04f), 1f);
        else if (side == 0) At(_flop[0], at, -9f, R(0.94f, 1.06f), 1f);
        else At(_flop[1], at, -1f, R(0.94f, 1.04f), 1f);
    }

    // ---------- hospitacja ----------

    /// Gdzie hospitant trzyma notes.
    static Vector3 GuestDesk => G.H.Pos + new Vector3(0f, 0.78f, -Layout.SeatBehindDesk);

    void OnInspector(InspectStep from, InspectStep to)
    {
        if (_burst > BurstLimit) return;
        var h = G.H;
        switch (to)
        {
            case InspectStep.Enter:
                // Room.SetDoor rusza drzwiami bez dźwięku, więc skrzypią i zatrzaskują się tylko tutaj.
                At(_door[0], Layout.DoorPos, -4f, R(0.86f, 0.92f), 6f);
                Later(1.32f, _door[1], Layout.DoorPos, -3f, R(0.92f, 0.98f), 6f, false);
                _guestAt = h.Pos;
                _guestPath = 0.4f;
                break;
            case InspectStep.Sit:
                At(_sit, h.Pos + new Vector3(0f, 0.45f, 0f), -2f, R(0.96f, 1.04f), 5f);
                break;
            case InspectStep.Notes:
                if (from == InspectStep.Sit) At(_pen, GuestDesk, -13f, 0.85f, 3.5f);
                _guestT = from == InspectStep.Sit ? 0.7f : 0.45f;    // długopis wraca do pracy: już nie patrzy
                break;
            case InspectStep.Tell:
                // Zawsze tak samo, żeby dało się nauczyć: długopis na blat i "yhm". Za sekundę spojrzy.
                At(_penDown, GuestDesk, 0f, R(0.97f, 1.03f), 6f);
                Later(0.15f, _mhm[0], h.Head, -1f, R(0.82f, 0.86f), 6f, false);
                break;
        }
    }

    void TickGuest(GameState s, float dt)
    {
        var h = G.H;
        if (!h.Here || Phases.Away(s.Phase)) return;
        if (h.Step == InspectStep.Enter)
        {
            float d = new Vector2(h.Pos.X - _guestAt.X, h.Pos.Z - _guestAt.Z).Length();
            _guestAt = h.Pos;
            if (d > 0.8f) return;                              // przestawiony
            _guestPath += d;
            if (_guestPath < GuestStride) return;
            _guestPath -= GuestStride;
            _guestFoot = !_guestFoot;
            At(_heel[_guestFoot ? 0 : 1], new Vector3(h.Pos.X, 0.05f, h.Pos.Z), R(0f, 1.5f), R(0.97f, 1.03f), 4.5f);
            return;
        }
        if (h.Step != InspectStep.Notes) return;
        _guestT -= dt;
        if (_guestT > 0f) return;
        _guestT = R(2.2f, 4.2f);
        At(Pick(_scrib), GuestDesk, R(-12f, -9f), R(0.94f, 1.06f), 3.5f);
    }

    // ---------- egzamin ----------

    /// Gracz patrzy w telefon, więc prowadzącego tylko słyszy. Poza egzaminem zawsze fałsz.
    static bool Blind => G.X.On && G.S.Phase == GamePhase.Playing && G.S.PhoneRaise > 0.5f;
    /// O tyle dB głośniej słychać wtedy kroki i marynarkę prowadzącego.
    static float Ear => Blind ? 4f : 0f;
    /// 0..1 telefon na widoku prowadzącego. Poza egzaminem zero.
    static float Risk => G.X.On && G.S.Phase == GamePhase.Playing ? Mathf.Clamp(G.S.PhoneRaise * G.S.Watch, 0f, 1f) : 0f;

    void ResetExam()
    {
        _lap = _lapGap = _loadWas = _typeT = 0f;
        _lapOut = false;
    }

    void TickExam(GameState s, float dt)
    {
        var x = G.X;
        if (!x.On || s.Phase != GamePhase.Playing) { ResetExam(); return; }

        // telefon z kieszeni na kolano i z powrotem
        float lap = s.PhoneRaise;
        bool flip = _lapOut ? lap < _lap && lap < 0.6f : lap > _lap && lap > 0.1f;
        _lap = lap;
        _lapGap = Mathf.Max(0f, _lapGap - dt);
        if (flip)
        {
            _lapOut = !_lapOut;
            if (_lapGap <= 0f)                                 // nerwowe klikanie nie szeleści bez końca
            {
                _lapGap = 0.25f;
                Flat(_cloth[(_lapOut ? 0 : 2) + _rng.Next(2)], _lapOut ? -15f : -18f, R(0.93f, 1.07f));
            }
        }

        // ktoś po drugiej stronie pisze, pod koniec coraz szybciej
        bool coming = x.Load > _loadWas && x.Load < 1f;
        _loadWas = x.Load;
        if (coming)
        {
            float k = x.Load * x.Load;
            _typeT -= dt * Mathf.Lerp(2.2f, 8f, k);            // stuknięć na sekundę
            if (_typeT <= 0f)
            {
                Flat(Pick(_type), Mathf.Lerp(-22f, -17f, k), R(0.94f, 1.08f));
                _typeT += R(0.75f, 1.25f);
            }
        }
        else _typeT = 0.3f;
    }

    void OnExamAnswer(int at) => Flat(_buzz, -9f, R(0.98f, 1.02f));
    void OnExamWriting(int at, int mark) => Flat(_cross, -15f, R(0.92f, 1.1f));
    void OnExamMarked(int at, int mark) { if (at == ExamState.Count - 1) Flat(_paperIn, -7f); }

    // ---------- sklepik ----------

    void TickShop(GameState s, float dt)
    {
        bool shop = s.Phase == GamePhase.Shop;
        _shopT = shop ? _shopT + dt : 0f;
        _hoverT = Mathf.Max(0f, _hoverT - dt);
        _cafe.Target = _shopT > 0.6f ? 0.8f : 0f;                                                          // po dzwonku nad drzwiami
        _purr.Target = shop ? 0.26f + 0.16f * Mathf.Sin(0.45f * _shopT) : 0f;
    }

    void OnBuyResult(ItemId id, bool ok)
    {
        if (G.S.Phase != GamePhase.Shop) return;
        if (ok) Flat(_cash, -9f, R(0.98f, 1.02f));
        else Flat(_knock, -4f, R(0.96f, 1.03f));
    }

    bool _krysiaSpeaks;

    void OnShopSaid(string text)
    {
        _krysiaSpeaks = false;
        if (_burst > BurstLimit || Voices.Shop(text) is not { } spoken) return;
        _krysiaSpeaks = true;
        _krysia.Stream = spoken;
        _krysia.VolumeDb = -3f;
        _krysia.Play();
    }

    void OnShopHover(ItemId? id)
    {
        if (id == _hover) return;
        _hover = id;
        if (id == null || _hoverT > 0f || G.S.Phase != GamePhase.Shop) return;
        _hoverT = 0.8f;
        if (_krysiaSpeaks) return;                         // ma prawdziwy głos, "mhm" z syntezy by gryzło
        Flat(Pick(_mhm), -15f, R(1.62f, 1.82f));
    }

    // ---------- stan ----------

    public void ResetForLevel(LevelConfig cfg)
    {
        StopShots();
        CutPlayerSounds();
        CutExtras();
        _windIn.Target = 0f; _windIn.Cut();
        _drone.Target = 0f; _drone.Cut();
        _teacherVoice.Stop();
        _studentVoice.Stop();
        _buddyVoice.Stop();
        _ownVoice.Stop();
        _lastTeacher = G.S.TeacherPos;
        _path = _still = _tense = _pulseT = _bellT = 0f;
        _walking = false;
        _chairT = R(5f, 14f);
        _clockT = 0.5f; _clockN = -1; _clockDiv = 1;
        _armed5 = _armed8 = true;
        _puffed = _goalDone = false;
        _rush = _ours = _guestPath = 0f;
        _shoutT = R(1f, 2.5f);
        _guestT = 1f;
        _guestAt = G.H.Pos;
    }

    public void Tick(float dt)
    {
        for (int i = 0; i < 3 && _fresh.TryDequeue(out var r); i++) r.set(Synth.ToWav(r.pcm, r.loop));
        ulong now = Engine.GetProcessFrames();
        _burst = now == _frame ? _burst + 1 : 0;
        _frame = now;
        if (_burst > BurstLimit) { _lastTeacher = G.S.TeacherPos; _guestAt = G.H.Pos; return; }

        var s = G.S;
        TickSteps(s, dt);
        TickPlayer(s, dt);
        TickRoom(s, dt);
        TickField(s, dt);
        TickGuest(s, dt);
        TickLibrary(s);
        TickTension(s, dt);
        TickEvent(s, dt);
        TickItems(s, dt);
        TickShop(s, dt);
        TickExam(s, dt);
        TickFinale(s);
        TickParty(s);
        TickNight(dt);
        TickCues(dt);
        _teacherVoice.Tick(dt, s.TeacherHead);
        _studentVoice.Tick(dt, _studentAt);
        _buddyVoice.Tick(dt, BuddyPos);
        _radioVoice.Tick(dt, Layout.SpeakerPos);
        foreach (var l in _loops) l.Tick(dt);
    }

    // ---------- 2. kroki ----------

    void Foot(float db)
    {
        var s = G.S;
        int lv = Mathf.Clamp(G.Level.Set, 0, StepPitch.Length - 1);
        _leftFoot = !_leftFoot;
        var pos = new Vector3(s.TeacherPos.X, 0.05f, s.TeacherPos.Z);
        db += Ear;
        float haste = s.Teacher == TeacherState.Catching ? 3f : s.Teacher == TeacherState.Investigating ? 1f : 0f;
        if (Field) { At(Pick(_turf), pos, db + haste + R(-1.5f, 0.5f), R(0.92f, 1.06f), 5f); return; }   // trener biegnie po trawie
        At(_step[(_leftFoot ? 0 : 2) + _rng.Next(2)], pos, db + haste + R(-1.5f, 0.5f), StepPitch[lv] * R(0.96f, 1.04f) * (_leftFoot ? 1f : 0.95f), 3.6f);
        if (!_cloakOn && R(0f, 1f) < 0.38f) At(Pick(_creak), pos, db - R(8f, 14f), R(0.85f, 1.2f), 3.6f);
    }

    void TickSteps(GameState s, float dt)
    {
        var d3 = s.TeacherPos - _lastTeacher;
        _lastTeacher = s.TeacherPos;
        float d = new Vector2(d3.X, d3.Z).Length();
        bool walk = s.Phase != GamePhase.Shop
            && s.Teacher is TeacherState.Walking or TeacherState.Investigating or TeacherState.Catching or TeacherState.Distracted or TeacherState.Asking;
        if (d > 0.8f) { _path = 0.3f; return; }                // teleport przy resecie
        bool moving = walk && d > 0.0005f;
        if (moving)
        {
            if (!_walking) { _walking = true; _path = 0.36f; }
            _still = 0f;
            _path += d;
            if (_path >= StrideLen) { _path -= StrideLen; Foot(0f); }
        }
        else if (_walking)
        {
            _still += dt;
            if (_still < 0.1f && walk) return;
            if (_path > 0.2f) Foot(-7f);                       // dostawienie nogi
            _walking = false;
        }
    }

    // ---------- 3-4. gracz ----------

    void TickPlayer(GameState s, float dt)
    {
        bool play = s.Phase == GamePhase.Playing;
        _inhale.Target = play && s.Inhaling ? 0.30f : 0f;
        if (s.Inhaling) _inhale.Pitch = 0.80f + 0.62f * s.Lung + (s.Lung > 0.98f ? R(-0.07f, 0.09f) : 0f);
        _exhale.Target = s.Exhaling ? 0.20f + 0.30f * Mathf.Sqrt(Mathf.Clamp(s.Lung, 0f, 1f)) : 0f;
        if (s.Exhaling) _exhale.Pitch = (0.82f + 0.38f * s.Lung) * (1f - 0.22f * s.Duck);

        // Serce ma jedno: na egzaminie bije mocniej z dwóch powodów, wstrzymany oddech albo telefon na oczach prowadzącego.
        float fear = play && s.BreathHeld > 3f && !s.Exhaling && !s.Coughing ? Mathf.Clamp((s.BreathHeld - 3f) / 1.5f, 0f, 1f) : -1f;
        if (Risk > 0.12f) fear = Mathf.Max(fear, Risk);
        _heartT = Mathf.Max(0f, _heartT - dt);
        if (fear >= 0f && _heartT <= 0f)
        {
            Flat(_heart, Mathf.Lerp(-7f, 1f, fear), Mathf.Lerp(1f, 1.18f, fear));
            _heartT = Mathf.Lerp(0.56f, 0.33f, fear);
        }

        if (s.Fanning)
        {
            _fanT -= dt;
            if (_fanT <= 0f)
            {
                _flapIdx = (_flapIdx + 1) % 2;
                if (G.B.On) Flat(_swish[_rng.Next(3)], -9f, (_flapIdx == 0 ? 1.06f : 0.94f) * R(0.95f, 1.05f));
                else Flat(_flap[_flapIdx == 0 ? 0 : 1 + _rng.Next(2)], _flapIdx == 0 ? -10f : -12f, (_flapIdx == 0 ? 1.18f : 1.04f) * R(0.96f, 1.04f));
                _fanT += G.B.On ? WavePeriod : FanPeriod;
            }
        }
        else _fanT = 0f;

        if (_puffed)
        {
            // Rules podbiły już Combo i Goal, więc wysokość nuty rośnie z serią
            _puffed = false;
            if (!G.X.On)
            {
                int[] scale = { 0, 0, 2, 4, 7, 9, 12 };
                Flat(_check, -13f, R(0.95f, 1.06f));
                Flat(_plink, -13f, Mathf.Pow(2f, scale[Mathf.Clamp(s.Combo, 0, 6)] / 12f));
            }
            else if (G.X.Focus > 0f) Flat(_focus, -10f);       // tu buch nie robi celu, tylko rozjaśnia w głowie
        }
        if (s.GoalReached && !_goalDone && play) { _goalDone = true; Flat(_plink, -9f, 1.4983f); }
    }

    // ---------- 6. sala ----------

    void TickRoom(GameState s, float dt)
    {
        _gustT -= dt;
        if (_gustT <= 0f) { _gustGoal = R(0.3f, 1f); _gustT = R(2.5f, 6f); }
        _gust = MeshKit.Damp(_gust, _gustGoal, 0.6f, dt);
        if (s.Phase == GamePhase.Shop || _pubOn || _rideOn || _place != NightPlace.None)
        {
            _windIn.Target = _windOut.Target = _room.Target = _hum.Target = 0f;
            return;
        }
        if (Field)
        {
            // Na boisku z całej sali zostaje tylko wiatr, za to bez szyby. Resztę dokłada TickField.
            _windIn.Target = _room.Target = _hum.Target = 0f;
            _windOut.Target = 0.10f + 0.13f * _gust;
            _windOut.Pitch = 0.60f + 0.10f * _gust;
            return;
        }
        bool dead = _ev == "prad" && _evOn, flicker = _ev == "prad" && !_evOn;
        _windIn.Position = Layout.PlayerWindow;
        _windIn.Target = s.WindowOpen * (0.22f + 0.30f * _gust);
        _windIn.Pitch = 0.92f + 0.25f * _gust;
        _windOut.Target = 0.07f + 0.09f * _gust;
        _windOut.Pitch = 0.5f + 0.06f * _gust;                 // oktawę niżej: stłumione przez szybę
        _room.Target = dead ? 0.09f : 0.20f;
        _hum.Target = 0.035f * Mathf.Clamp(1f - 1.25f * s.Mod.Dark, 0f, 1f) + (flicker ? R(0f, 0.11f) : 0f);

        if (_bellT > 0f) { _bellT -= dt; if (_bellT <= 0f) At(_bell, BellPos, -9f, 1f, 9f); }

        // Zegar: co sekundę, w ostatnich 15 s co pół, w ostatnich 5 s co ćwierć, zgodnie z TimeLeft.
        if (s.Phase == GamePhase.Playing)
        {
            float left = s.TimeLeft;
            int div = left > 15f ? 1 : left > 5f ? 2 : 4;
            int n = Mathf.FloorToInt(left * div);
            if (n != _clockN || div != _clockDiv)
            {
                _clockN = n; _clockDiv = div;
                Clock(left > 15f ? -15f : Mathf.Lerp(0f, -8f, left / 15f));
            }
        }
        else
        {
            _clockT -= dt;
            if (_clockT <= 0f) { _clockT += 1f; Clock(-15f); }
        }

        _chairT -= dt;
        if (_chairT <= 0f && s.Teacher != TeacherState.Pausing)
        {
            _chairT = R(11f, 27f);
            At(Pick(_chair), RandomSeat() + new Vector3(0f, -0.55f, 0f), R(-15f, -9f), R(0.85f, 1.15f), 4f);
        }
    }

    void Clock(float db)
    {
        _tock = !_tock;
        At(_tick[_tock ? 1 : 0], ClockPos, db, 1f, 8f);
    }

    // ---------- 7. napięcie i muzyka ----------

    void TickTension(GameState s, float dt)
    {
        bool play = s.Phase == GamePhase.Playing;
        float sus = play ? s.Suspicion : 0f;
        float risk = Risk;                                     // na egzaminie liczy się większe: podejrzenia albo telefon na widoku
        _tense = MeshKit.Damp(_tense, Mathf.Max(sus, risk), 4f, dt);
        _drone.Target = 0.75f * Mathf.SmoothStep(0.06f, 0.95f, _tense);
        if (Blind) _drone.Target *= Mathf.Lerp(0.55f, 1f, risk);   // nikt nie patrzy: miejsce dla kroków
        _drone.Pitch = 1f + 0.08f * _tense;
        if (play && _tense > 0.12f)
        {
            _pulseT -= dt * Mathf.Lerp(1.0f, 3.0f, _tense);    // uderzeń na sekundę
            if (_pulseT <= 0f) { _pulseT += 1f; FlatOn(MusicBus, _pulse, Mathf.Lerp(-19f, -4f, _tense), 0.95f + 0.2f * _tense); }
        }
        else _pulseT = 0f;

        if (play)
        {
            if (_armed5 && sus >= 0.5f) { _armed5 = false; if (sus < 0.8f) Flat(_alarm[0], -7f); }
            else if (sus < 0.4f) _armed5 = true;
            if (_armed8 && sus >= 0.8f) { _armed8 = false; Flat(_alarm[1], -5f); }
            else if (sus < 0.7f) _armed8 = true;
        }

        // Muzyka: w grze sam cichy kontrabas i tylko gdy nikt nie patrzy.
        float bass = 0f, brush = 0f;
        if (s.Phase == GamePhase.Menu) { bass = 0.75f; brush = 0.20f; }
        else if (s.Phase == GamePhase.Intro) bass = 0.40f;
        else if (play && s.Gaze + G.H.Gaze + G.B.Eyes <= 0.001f) bass = 0.24f * (1f - 0.8f * Mathf.Clamp(_tense, 0f, 1f));
        if (_evOn && _ev is "telefon" or "radiowezel" || _ask > 0f) bass *= 0.35f;   // dwie melodie naraz to hałas
        if (Blind) bass *= 0.3f;
        if (Phases.Away(s.Phase) && s.Phase != GamePhase.Shop) { bass = 0.75f * G.F.Music; brush = 0.20f * G.F.Music; }
        _bass.Target = bass;
        _brush.Target = brush;
    }

    // ---------- sceny końcowe ----------

    void TickFinale(GameState s)
    {
        bool on = s.Phase == GamePhase.Ending;
        _rookIn.Position = _rookOut.Position = G.F.RookAt;
        _rookIn.Target = on ? 0.85f * G.F.RookIn : 0f;
        _rookIn.Pitch = 0.95f + 0.3f * G.F.RookIn;
        _rookOut.Target = on ? 0.9f * G.F.RookOut : 0f;
        _rookOut.Pitch = 1.05f;
        _pub.Target = _pubOn ? 0.5f : 0f;
    }

    void OnFinaleCue(string id)
    {
        switch (id)
        {
            case "kapus_start": Flat(_squeak, -19f, 0.76f); break;
            case "kapus_laptop": Flat(_pen, -14f, 1.24f); Flat(_sit, -19f, 1.3f); break;
            case "kapus_kartka": Flat(Pick(_deal), -7f, 0.8f); break;
            case "kapus_ocena": Flat(_penDown, -13f, 0.84f); break;
            case "kapus_lampa": Flat(_pen, -6f, 0.84f); break;
            case "kosz": Flat(_slam, -9f, 1.7f); Flat(_led[1], -4f, 0.7f); break;
            case "dzwonek": At(_bell, BellPos, -6f, 1f, 9f); break;
            case "akord": Flat(_won, -6f); break;
            case "wpadka": Flat(_alarm[1], -7f); break;
            case "krok": Flat(_plink, -14f, 0.75f); break;
            case "drzwi": At(_door[0], Layout.DoorPos, -5f, 1f, 6f); break;
            case "kufle": Flat(_mugs, -5f, R(0.97f, 1.03f)); break;
            case "knajpa_start": _pubOn = G.S.Phase == GamePhase.Ending; break;
            case "knajpa_stop": _pubOn = false; break;
        }
    }

    // ---------- klocki ----------

    /// Pętla z wygładzaną głośnością; zatrzymuje strumień, gdy ucichnie (chyba że keep).
    sealed class Loop
    {
        public float Target;
        readonly AudioStreamPlayer? _flat;
        readonly AudioStreamPlayer3D? _space;
        readonly float _up, _down;
        readonly bool _keep;
        float _gain, _db = -80f, _pitch = 1f;
        bool _on, _loaded;

        public Loop(AudioStreamWav? s, Node player, float up, float down, bool keep)
        {
            _flat = player as AudioStreamPlayer;
            _space = player as AudioStreamPlayer3D;
            _up = up; _down = down; _keep = keep;
            if (_flat != null) _flat.VolumeDb = -80f;
            if (_space != null) _space.VolumeDb = -80f;
            if (s != null) Stream = s;
        }

        /// Próbka może dojść później. Do tego czasu pętla milczy.
        public AudioStreamWav Stream
        {
            set
            {
                _loaded = true;
                if (_flat != null) _flat.Stream = value;
                if (_space != null) _space.Stream = value;
            }
        }

        public Vector3 Position { set { if (_space != null) _space.Position = value; } }

        public float Pitch
        {
            set
            {
                if (MathF.Abs(value - _pitch) < 0.002f) return;
                _pitch = value;
                if (_flat != null) _flat.PitchScale = value;
                if (_space != null) _space.PitchScale = value;
            }
        }

        void SetDb(float db)
        {
            _db = db;
            if (_flat != null) _flat.VolumeDb = db;
            if (_space != null) _space.VolumeDb = db;
        }

        /// Natychmiastowa cisza.
        public void Cut()
        {
            _gain = 0f;
            SetDb(-80f);
            if (_keep || !_on) return;
            _on = false;
            _flat?.Stop();
            _space?.Stop();
        }

        public void Tick(float dt)
        {
            if (!_loaded) return;
            _gain = MeshKit.Damp(_gain, Target, Target > _gain ? _up : _down, dt);
            if (MathF.Abs(_gain - Target) < 0.0004f) _gain = Target;
            if (_gain <= 0.0004f && !_keep) { if (_on) Cut(); return; }
            float db = Mathf.LinearToDb(MathF.Max(_gain, 0.0001f));
            if (MathF.Abs(db - _db) > 0.05f) SetDb(db);
            if (_on) return;
            _on = true;
            _flat?.Play();
            _space?.Play();
        }
    }

    /// Bełkot: sylaby wyjęte z prawdziwego napisu (samogłoska i rodzaj spółgłoski), z akcentem na przedostatniej.
    sealed class Speaker
    {
        const int MaxSyllables = 26;
        readonly AudioStreamWav[] _bank;
        readonly AudioStreamPlayer3D[] _mouth;
        readonly Random _rng;
        readonly List<(int snd, float gap, float pitch)> _line = new();
        AudioStream? _clip;                                 // nagranie, które czeka na swoją kolej
        int _i, _flip;
        float _t, _db;

        public Speaker(AudioStreamWav[] bank, Random rng, params AudioStreamPlayer3D[] mouth) { _bank = bank; _rng = rng; _mouth = mouth; }

        public bool Busy => _i < _line.Count;

        public void Stop()
        {
            _line.Clear();
            _i = 0;
            _clip = null;
            foreach (var p in _mouth) p.Stop();
        }

        /// Prawdziwe nagranie zamiast sylab.
        public void Play(AudioStream clip, float db, float delay)
        {
            Stop();
            _clip = clip;
            _db = db;
            _t = delay;
        }

        static int Vowel(char c) => c switch
        {
            'a' => 0, 'e' or 'ę' => 1, 'i' => 2, 'o' or 'ą' => 3, 'u' or 'ó' => 4, 'y' => 5, _ => -1
        };

        static int Onset(char c)
        {
            if ("mnń".Contains(c)) return 0;
            if ("bpdtgk".Contains(c)) return 1;
            if ("szścćźżfwhx".Contains(c)) return 2;
            return "lłrj".Contains(c) ? 3 : -1;
        }

        public void Say(string text, float pitch, float db, float delay, int max = MaxSyllables)
        {
            Stop();
            _db = db;
            _t = delay;
            int onset = 3, word = 0;
            float gap = 0f;
            for (int k = 0; k <= text.Length && _line.Count < max; k++)
            {
                char c = k < text.Length ? char.ToLowerInvariant(text[k]) : '.';
                int v = char.IsDigit(c) ? c % Synth.Vowels : Vowel(c);
                if (v >= 0)
                {
                    bool soft = c == 'i' && k + 1 < text.Length && Vowel(char.ToLowerInvariant(text[k + 1])) >= 0;
                    if (soft) continue;                        // "nie" to jedna sylaba
                    float fall = 1.06f - 0.012f * _line.Count; // zdanie opada
                    float wob = 0.96f + 0.08f * (float)_rng.NextDouble();
                    _line.Add((onset * Synth.Vowels + v, gap, pitch * MathF.Max(0.88f, fall) * wob));
                    onset = 3; gap = 0f;
                    continue;
                }
                int o = Onset(c);
                if (o >= 0) { onset = o; continue; }
                if (_line.Count - word >= 2) Bend(_line.Count - 2, 1.10f);
                word = _line.Count;
                if (c == '?') Bend(_line.Count - 1, 1.25f);
                else if (c is '.' or '!') Bend(_line.Count - 1, 0.90f);
                gap = MathF.Max(gap, c is '.' or '?' or '!' ? 0.26f : c is ',' or ':' ? 0.15f : 0.04f);
            }
            if (_line.Count == 0 && text.Length > 0) _line.Add((0, 0f, pitch));
        }

        void Bend(int k, float by)
        {
            if (k < 0 || k >= _line.Count) return;
            var (snd, gap, p) = _line[k];
            _line[k] = (snd, gap, p * by);
        }

        public void Tick(float dt, Vector3 pos)
        {
            foreach (var p in _mouth) p.Position = pos;
            if (_clip != null)
            {
                if ((_t -= dt) > 0f) return;
                var one = _mouth[0];
                one.Stream = _clip;
                one.PitchScale = 1f;
                one.VolumeDb = _db;
                one.Play();
                _clip = null;
                return;
            }
            if (_i >= _line.Count) return;
            _t -= dt;
            if (_t > 0f) return;
            var (snd, _, pitch) = _line[_i++];
            var m = _mouth[_flip];
            _flip = (_flip + 1) % _mouth.Length;
            m.Stream = _bank[snd];
            m.PitchScale = pitch;
            m.VolumeDb = _db - 1.5f * (float)_rng.NextDouble();
            m.Play();
            if (_i < _line.Count) _t += Mathf.Clamp(0.155f / pitch, 0.115f, 0.19f) + _line[_i].gap;
        }
    }
}
