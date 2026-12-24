using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Cały dźwięk gry. Kreda, kroki i szelest mówią graczowi, co robi prowadzący, więc one mają pierwszeństwo w miksie.
public partial class AudioDirector : Node3D, IModule
{
    /// Jedno machnięcie zeszytem w sekundach: pół okresu animacji z PlayerRig (3.3 Hz).
    const float FanPeriod = 0.5f / 3.3f;
    const float StrideLen = 0.62f;
    const int BurstLimit = 4;                       // więcej kroków gry na klatkę = symulacja bota, nie gramy

    static readonly StringName SfxBus = "Sfx", MusicBus = "Music", AmbientBus = "Ambient", ChalkBus = "Chalk";
    static readonly float[] VoicePitch = { 0.98f, 1.40f, 1.13f, 0.90f, 0.77f };
    static readonly float[] StepPitch = { 0.95f, 1.24f, 1.02f, 1.08f, 0.84f };
    static readonly Vector3 ClockPos = new(0f, 2.75f, -4.9f);
    static readonly Vector3 BellPos = new(3.8f, 2.6f, -1.5f);
    static readonly Vector3 SnitchPos = new(0f, 1.15f, 1.9f + Layout.SeatBehindDesk);

    readonly Random _rng = new(5);                  // własna losowość: dźwięk nie może ruszać G.Rng
    readonly List<Loop> _loops = new();
    readonly List<AudioStreamPlayer> _flats = new();
    readonly List<AudioStreamPlayer3D> _spaces = new();

    AudioStreamWav[] _tap = null!, _stroke = null!, _step = null!, _creak = null!, _chair = null!, _rustle = null!;
    AudioStreamWav[] _cough = null!, _flap = null!, _led = null!, _tick = null!, _alarm = null!, _syl = null!;
    AudioStreamWav _heart = null!, _squeak = null!, _slam = null!, _pulse = null!, _caught = null!, _won = null!;
    AudioStreamWav _bell = null!, _pen = null!, _check = null!, _plink = null!;

    AudioStreamPlayer[] _flatPool = null!;
    AudioStreamPlayer3D[] _spacePool = null!, _chalk = null!;
    AudioStreamPlayer _ui = null!;
    Loop _bed = null!, _inhale = null!, _exhale = null!, _windIn = null!, _windOut = null!, _room = null!, _hum = null!, _drone = null!, _bass = null!, _brush = null!;
    Speaker _teacherVoice = null!, _studentVoice = null!;

    float _volume = -1f;
    ulong _frame;
    int _burst;

    bool _chalkOn;
    int _chalkIdx, _lastStroke, _strokesLeft;
    float _strokeT;

    Vector3 _lastTeacher;
    float _path, _still;
    bool _walking, _leftFoot;

    float _heartT, _fanT, _chairT, _gustT, _gust = 0.6f, _gustGoal = 0.6f, _clockT, _tense, _pulseT, _bellT;
    int _clockN, _clockDiv, _flapIdx, _seatRow;
    bool _tock, _armed5, _armed8, _puffed, _goalDone;

    // ---------- budowa ----------

    public void Build()
    {
        BuildBuses();
        Render();

        Bus.PhaseChanged += OnPhase;
        Bus.TeacherChanged += OnTeacher;
        Bus.TeacherSaid += OnTeacherSaid;
        Bus.StudentSaid += OnStudentSaid;
        Bus.InhaleStarted += OnInhaleStarted;
        Bus.InhaleEnded += OnInhaleEnded;
        Bus.Puffed += OnPuffed;
        Bus.Coughed += OnCoughed;
        Bus.WindowToggled += OnWindow;
        Bus.UiClick += OnUiClick;
    }

    public override void _ExitTree()
    {
        Bus.PhaseChanged -= OnPhase;
        Bus.TeacherChanged -= OnTeacher;
        Bus.TeacherSaid -= OnTeacherSaid;
        Bus.StudentSaid -= OnStudentSaid;
        Bus.InhaleStarted -= OnInhaleStarted;
        Bus.InhaleEnded -= OnInhaleEnded;
        Bus.Puffed -= OnPuffed;
        Bus.Coughed -= OnCoughed;
        Bus.WindowToggled -= OnWindow;
        Bus.UiClick -= OnUiClick;
    }

    static void BuildBuses()
    {
        if (AudioServer.GetBusIndex("Sfx") >= 0) return;
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1f, Release = 0.12f });
        int sfx = AddBus("Sfx", -2f);
        AudioServer.AddBusEffect(sfx, new AudioEffectReverb { RoomSize = 0.38f, Damping = 0.6f, Spread = 0.7f, Hipass = 0.2f, Dry = 0.92f, Wet = 0.13f, PredelayMsec = 18f });
        AddBus("Music", -1f);
        AddBus("Ambient", 0f);
        AddBus("Chalk", -1f);     // bez pogłosu: ogon zamazałby chwilę, w której kreda milknie
    }

    static int AddBus(string name, float db)
    {
        AudioServer.AddBus();
        int i = AudioServer.BusCount - 1;
        AudioServer.SetBusName(i, name);
        AudioServer.SetBusSend(i, "Master");
        AudioServer.SetBusVolumeDb(i, db);
        return i;
    }

    /// Synteza na wątkach (czyste tablice), strumienie i węzły na głównym.
    void Render()
    {
        var jobs = new List<(Func<float[]> make, bool loop, Action<AudioStreamWav> set)>();
        void One(Func<float[]> make, Action<AudioStreamWav> set) => jobs.Add((make, false, set));
        void Long(Func<float[]> make, Action<AudioStreamWav> set) => jobs.Add((make, true, set));
        AudioStreamWav[] Bank(int n, Func<int, float[]> make)
        {
            var a = new AudioStreamWav[n];
            for (int i = 0; i < n; i++) { int k = i; jobs.Add((() => make(k), false, w => a[k] = w)); }
            return a;
        }

        AudioStreamWav bass = null!, brush = null!, drone = null!, wind = null!, room = null!, hum = null!, bed = null!, inhale = null!, exhale = null!;
        // najdłuższe na początek, żeby wątki skończyły razem
        Long(Synth.MusicBass, w => bass = w);
        One(Synth.Caught, w => _caught = w);
        Long(Synth.WindLoop, w => wind = w);
        Long(Synth.Drone, w => drone = w);
        One(Synth.Won, w => _won = w);
        One(Synth.SchoolBell, w => _bell = w);
        Long(Synth.RoomTone, w => room = w);
        Long(Synth.MusicBrushes, w => brush = w);
        Long(Synth.ExhaleLoop, w => exhale = w);
        Long(Synth.InhaleLoop, w => inhale = w);
        Long(Synth.ChalkBed, w => bed = w);
        Long(Synth.LampHum, w => hum = w);
        One(Synth.WindowSqueak, w => _squeak = w);
        One(Synth.WindowSlam, w => _slam = w);
        One(Synth.Heart, w => _heart = w);
        One(Synth.Pulse, w => _pulse = w);
        One(Synth.PenClick, w => _pen = w);
        One(Synth.CheckMark, w => _check = w);
        One(Synth.Plink, w => _plink = w);
        _alarm = Bank(2, i => Synth.Alarm(i == 1));
        _cough = Bank(3, Synth.Cough);
        _syl = Bank(Synth.Onsets * Synth.Vowels, i => Synth.Syllable(i / Synth.Vowels, i % Synth.Vowels));
        _tap = Bank(3, Synth.ChalkTap);
        _stroke = Bank(Synth.Strokes, Synth.ChalkStroke);
        _step = Bank(4, Synth.Step);
        _creak = Bank(3, i => Synth.Creak(0, i));
        _chair = Bank(2, i => Synth.Creak(1, i));
        _rustle = Bank(2, Synth.Rustle);
        _flap = Bank(3, Synth.Flap);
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

        _flatPool = new AudioStreamPlayer[10];
        for (int i = 0; i < _flatPool.Length; i++) _flatPool[i] = NewFlat(SfxBus);
        _spacePool = new AudioStreamPlayer3D[14];
        for (int i = 0; i < _spacePool.Length; i++) _spacePool[i] = NewSpace(SfxBus, 5f);
        _chalk = new AudioStreamPlayer3D[3];
        for (int i = 0; i < _chalk.Length; i++) _chalk[i] = NewSpace(ChalkBus, 9f);
        _ui = new AudioStreamPlayer { Bus = SfxBus, Stream = _pen, VolumeDb = -6f };   // poza listą pauzy: klika też w menu pauzy
        AddChild(_ui);

        _bed = NewLoop(bed, NewSpace(ChalkBus, 9f), 30f, 60f);
        _inhale = NewLoop(inhale, NewFlat(SfxBus), 22f, 28f);
        _exhale = NewLoop(exhale, NewFlat(SfxBus), 18f, 16f);
        _windIn = NewLoop(wind, NewSpace(AmbientBus, 4f), 6f, 9f);
        _windOut = NewLoop(wind, NewFlat(AmbientBus), 1f, 1f);
        _room = NewLoop(room, NewFlat(AmbientBus), 2f, 2f);
        _hum = NewLoop(hum, NewFlat(AmbientBus), 2f, 2f);
        _drone = NewLoop(drone, NewFlat(MusicBus), 2.5f, 4f);
        _bass = NewLoop(bass, NewFlat(MusicBus), 0.9f, 9f, keep: true);
        _brush = NewLoop(brush, NewFlat(MusicBus), 0.9f, 5f, keep: true);

        _teacherVoice = new Speaker(_syl, _rng, NewSpace(SfxBus, 7f), NewSpace(SfxBus, 7f));
        _studentVoice = new Speaker(_syl, _rng, NewSpace(SfxBus, 4f), NewSpace(SfxBus, 4f));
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

    Loop NewLoop(AudioStreamWav s, Node player, float up, float down, bool keep = false)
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

    void Flat(AudioStreamWav s, float db, float pitch = 1f) => FlatOn(SfxBus, s, db, pitch);

    void FlatOn(StringName bus, AudioStreamWav s, float db, float pitch)
    {
        if (_burst > BurstLimit) return;
        var p = _flatPool[0];
        foreach (var c in _flatPool) if (!c.Playing) { p = c; break; }
        p.Bus = bus;
        p.Stream = s;
        p.VolumeDb = db;
        p.PitchScale = pitch;
        p.Play();
    }

    void At(AudioStreamWav s, Vector3 pos, float db, float pitch = 1f, float unit = 5f)
    {
        if (_burst > BurstLimit) return;
        var p = _spacePool[0];
        foreach (var c in _spacePool) if (!c.Playing) { p = c; break; }
        p.Stream = s;
        p.Position = pos;
        p.UnitSize = unit;
        p.VolumeDb = db;
        p.PitchScale = pitch;
        p.Play();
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
        switch (to)
        {
            case GamePhase.Caught:
                StopChalk(); CutPlayerSounds();
                _bass.Cut(); _brush.Cut();
                Flat(_caught, -1f);
                break;
            case GamePhase.TimeUp:
                StopChalk();
                At(_bell, BellPos, -5f, 1f, 9f);
                break;
            case GamePhase.Won:
                StopChalk();
                Flat(_won, -5f);
                _bellT = 1.3f;                                 // najpierw nagroda, potem dzwonek
                break;
        }
    }

    void OnTeacher(TeacherState from, TeacherState to)
    {
        if (to != TeacherState.Writing) StopChalk();           // natychmiast, bez czekania na Tick
        if (to is not (TeacherState.Turning or TeacherState.TurningBack)) return;
        var chest = G.S.TeacherPos + new Vector3(0f, 1.2f, 0f);
        float quick = Mathf.Clamp(0.6f / G.Level.TurnTime, 0.85f, 1.35f);
        bool front = to == TeacherState.Turning;
        At(Pick(_rustle), chest, front ? -1f : -6f, quick * R(0.95f, 1.05f), 7f);
        if (front) At(Pick(_creak), G.S.TeacherPos, -8f, R(0.95f, 1.15f), 5f);
    }

    void OnTeacherSaid(string text)
    {
        if (_burst > BurstLimit) return;
        int i = Mathf.Clamp(G.Level.Index, 0, VoicePitch.Length - 1);
        _teacherVoice.Say(text, VoicePitch[i], -3f, G.S.Phase == GamePhase.Caught ? 0.55f : 0f);
    }

    void OnStudentSaid(string text)
    {
        if (_burst > BurstLimit) return;
        _studentVoice.Say(text, 1.62f, -5f, 0f);
    }

    void OnInhaleStarted() => Flat(_led[0], -12f, R(0.98f, 1.03f));
    void OnInhaleEnded(float lung) => Flat(_led[1], -15f, R(0.97f, 1.02f));
    void OnPuffed(float mass, float cloud) { if (mass > 0.15f) _puffed = true; }

    void OnCoughed(bool player)
    {
        if (player) { _exhale.Cut(); Flat(Pick(_cough), -5f, R(0.95f, 1.05f)); }
        else At(Pick(_cough), RandomSeat(), -8f, R(1.08f, 1.3f), 4f);
    }

    void OnWindow(bool open)
    {
        if (G.S.Phase is not (GamePhase.Playing or GamePhase.Menu or GamePhase.Intro)) return;
        if (open) At(_squeak, Layout.PlayerWindow, -8f, R(0.95f, 1.06f), 3f);
        else At(_slam, Layout.PlayerWindow, 0f, R(0.96f, 1.03f), 4f);
    }

    void OnUiClick()
    {
        _ui.PitchScale = R(0.96f, 1.07f);
        _ui.Play();
    }

    Vector3 RandomSeat()
    {
        int col = _rng.Next(3);
        _seatRow = (_seatRow + 1 + _rng.Next(3)) % 4;
        if (col == Layout.PlayerCol && _seatRow == Layout.PlayerRow) col = 1;
        return new Vector3(Layout.DeskX[col], 1.0f, Layout.DeskZ[_seatRow] + Layout.SeatBehindDesk);
    }

    // ---------- stan ----------

    public void ResetForLevel(LevelConfig cfg)
    {
        StopChalk();
        StopShots();
        CutPlayerSounds();
        _windIn.Target = 0f; _windIn.Cut();
        _drone.Target = 0f; _drone.Cut();
        _teacherVoice.Stop();
        _studentVoice.Stop();
        _lastTeacher = G.S.TeacherPos;
        _path = _still = _tense = _pulseT = _bellT = 0f;
        _walking = false;
        _chairT = R(5f, 14f);
        _clockT = 0.5f; _clockN = -1; _clockDiv = 1;
        _armed5 = _armed8 = true;
        _puffed = _goalDone = false;
        _strokesLeft = 4;
    }

    public void Tick(float dt)
    {
        ulong now = Engine.GetProcessFrames();
        _burst = now == _frame ? _burst + 1 : 0;
        _frame = now;
        if (_burst > BurstLimit) { StopChalk(); _lastTeacher = G.S.TeacherPos; return; }

        var s = G.S;
        TickChalk(s, dt);
        TickSteps(s, dt);
        TickPlayer(s, dt);
        TickRoom(s, dt);
        TickTension(s, dt);
        _teacherVoice.Tick(dt, s.TeacherHead);
        _studentVoice.Tick(dt, SnitchPos);
        foreach (var l in _loops) l.Tick(dt);
    }

    // ---------- 1. kreda ----------

    void StopChalk()
    {
        if (!_chalkOn) return;
        _chalkOn = false;
        foreach (var p in _chalk) p.Stop();
        _bed.Target = 0f;
        _bed.Cut();
    }

    void ChalkHit(AudioStreamWav w, float db, float pitch)
    {
        var p = _chalk[_chalkIdx];
        _chalkIdx = (_chalkIdx + 1) % _chalk.Length;
        p.Stream = w;
        p.VolumeDb = db;
        p.PitchScale = pitch;
        p.Play();
    }

    void TickChalk(GameState s, float dt)
    {
        bool lesson = s.Phase is GamePhase.Menu or GamePhase.Intro or GamePhase.Playing;
        bool write = lesson && s.Teacher == TeacherState.Writing;
        if (!write) { StopChalk(); return; }

        float loud = s.Phase == GamePhase.Playing ? 0f : s.Phase == GamePhase.Intro ? -3f : -8f;
        var hand = new Vector3(s.TeacherPos.X + 0.25f, 1.5f, Layout.BoardCenter.Z + 0.05f);
        foreach (var p in _chalk) p.Position = hand;
        _bed.Position = hand;
        _bed.Target = 0.17f * Mathf.DbToLinear(loud);

        if (!_chalkOn)
        {
            _chalkOn = true;
            ChalkHit(_tap[2], loud + 2f, R(0.97f, 1.04f));     // powrót do pisania: wyraźne puk-puk
            _strokeT = 0.24f;
            _strokesLeft = _rng.Next(3, 7);
            return;
        }
        _strokeT -= dt;
        if (_strokeT > 0f) return;

        float hurry = 1f + 0.05f * G.Level.Index;              // późniejsi prowadzący piszą nerwowiej
        if (_strokesLeft <= 0)
        {
            // koniec słowa: czasem kropka, zawsze krótka przerwa (do ok. 0.2 s, dłuższa cisza należy do Pausing)
            _strokesLeft = _rng.Next(3, 8);
            if (R(0f, 1f) < 0.3f) { ChalkHit(_tap[_rng.Next(2)], loud - 1f, R(0.94f, 1.08f)); _strokeT = R(0.13f, 0.18f); }
            else _strokeT = R(0.07f, 0.12f);
            return;
        }
        _strokesLeft--;
        int v = _rng.Next(Synth.Strokes - 1);
        if (v == _lastStroke) v = (v + 3) % (Synth.Strokes - 1);
        if (R(0f, 1f) < 0.015f) v = Synth.Strokes - 1;         // raz na jakiś czas kreda piśnie
        _lastStroke = v;
        float pitch = R(0.92f, 1.10f);
        ChalkHit(_stroke[v], loud + R(-4f, 0f), pitch);
        _strokeT = Synth.StrokeTime(v) / (pitch * hurry) + R(0.03f, 0.08f) / hurry;
    }

    // ---------- 2. kroki ----------

    void Foot(float db)
    {
        var s = G.S;
        int lv = Mathf.Clamp(G.Level.Index, 0, StepPitch.Length - 1);
        _leftFoot = !_leftFoot;
        var pos = new Vector3(s.TeacherPos.X, 0.05f, s.TeacherPos.Z);
        float haste = s.Teacher == TeacherState.Catching ? 3f : s.Teacher == TeacherState.Investigating ? 1f : 0f;
        At(_step[(_leftFoot ? 0 : 2) + _rng.Next(2)], pos, db + haste + R(-1.5f, 0.5f), StepPitch[lv] * R(0.96f, 1.04f) * (_leftFoot ? 1f : 0.95f), 3.6f);
        if (R(0f, 1f) < 0.38f) At(Pick(_creak), pos, db - R(8f, 14f), R(0.85f, 1.2f), 3.6f);
    }

    void TickSteps(GameState s, float dt)
    {
        var d3 = s.TeacherPos - _lastTeacher;
        _lastTeacher = s.TeacherPos;
        float d = new Vector2(d3.X, d3.Z).Length();
        bool walk = s.Teacher is TeacherState.Walking or TeacherState.Investigating or TeacherState.Catching;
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

        if (play && s.BreathHeld > 3f && !s.Exhaling && !s.Coughing)
        {
            float k = Mathf.Clamp((s.BreathHeld - 3f) / 1.5f, 0f, 1f);
            _heartT -= dt;
            if (_heartT <= 0f) { Flat(_heart, Mathf.Lerp(-7f, 1f, k), Mathf.Lerp(1f, 1.18f, k)); _heartT = Mathf.Lerp(0.56f, 0.33f, k); }
        }
        else _heartT = 0f;

        if (s.Fanning)
        {
            _fanT -= dt;
            if (_fanT <= 0f)
            {
                _flapIdx = (_flapIdx + 1) % 2;
                Flat(_flap[_flapIdx == 0 ? 0 : 1 + _rng.Next(2)], _flapIdx == 0 ? -10f : -12f, (_flapIdx == 0 ? 1.18f : 1.04f) * R(0.96f, 1.04f));
                _fanT += FanPeriod;
            }
        }
        else _fanT = 0f;

        if (_puffed)
        {
            // Rules podbiły już Combo i Goal, więc wysokość nuty rośnie z serią
            _puffed = false;
            int[] scale = { 0, 0, 2, 4, 7, 9, 12 };
            Flat(_check, -13f, R(0.95f, 1.06f));
            Flat(_plink, -13f, Mathf.Pow(2f, scale[Mathf.Clamp(s.Combo, 0, 6)] / 12f));
        }
        if (s.GoalReached && !_goalDone && play) { _goalDone = true; Flat(_plink, -9f, 1.4983f); }
    }

    // ---------- 6. sala ----------

    void TickRoom(GameState s, float dt)
    {
        _gustT -= dt;
        if (_gustT <= 0f) { _gustGoal = R(0.3f, 1f); _gustT = R(2.5f, 6f); }
        _gust = MeshKit.Damp(_gust, _gustGoal, 0.6f, dt);
        _windIn.Position = Layout.PlayerWindow;
        _windIn.Target = s.WindowOpen * (0.22f + 0.30f * _gust);
        _windIn.Pitch = 0.92f + 0.25f * _gust;
        _windOut.Target = 0.07f + 0.09f * _gust;
        _windOut.Pitch = 0.5f + 0.06f * _gust;                 // oktawę niżej: stłumione przez szybę
        _room.Target = 0.20f;
        _hum.Target = 0.035f;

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
        _tense = MeshKit.Damp(_tense, sus, 4f, dt);
        _drone.Target = 0.75f * Mathf.SmoothStep(0.06f, 0.95f, _tense);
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

        // Muzyka: w grze sam cichy kontrabas i tylko gdy nikt nie patrzy; miotełki mogłyby udawać kredę.
        float bass = 0f, brush = 0f;
        if (s.Phase == GamePhase.Menu) { bass = 0.75f; brush = 0.20f; }
        else if (s.Phase == GamePhase.Intro) bass = 0.40f;
        else if (play && s.Gaze <= 0.001f) bass = 0.24f * (1f - 0.8f * Mathf.Clamp(_tense, 0f, 1f));
        _bass.Target = bass;
        _brush.Target = brush;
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
        bool _on;

        public Loop(AudioStreamWav s, Node player, float up, float down, bool keep)
        {
            _flat = player as AudioStreamPlayer;
            _space = player as AudioStreamPlayer3D;
            _up = up; _down = down; _keep = keep;
            if (_flat != null) { _flat.Stream = s; _flat.VolumeDb = -80f; }
            if (_space != null) { _space.Stream = s; _space.VolumeDb = -80f; }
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
        int _i, _flip;
        float _t, _db;

        public Speaker(AudioStreamWav[] bank, Random rng, params AudioStreamPlayer3D[] mouth) { _bank = bank; _rng = rng; _mouth = mouth; }

        public void Stop()
        {
            _line.Clear();
            _i = 0;
            foreach (var p in _mouth) p.Stop();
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

        public void Say(string text, float pitch, float db, float delay)
        {
            Stop();
            _db = db;
            _t = delay;
            int onset = 3, word = 0;
            float gap = 0f;
            for (int k = 0; k <= text.Length && _line.Count < MaxSyllables; k++)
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
