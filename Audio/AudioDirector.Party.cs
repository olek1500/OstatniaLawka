using System;
using Godot;

namespace OstatniaLawka;

/// Dźwięk Wigilii, szatni po niej i przyjazdu na początku gry. Przy stole trwa gwar, a kroki dr. Barszcza są od niego wyraźnie głośniejsze, więc słychać, że idzie.
/// Lanie rośnie w górę razem z poziomem w kubeczku: da się trafić w kreskę na słuch, patrząc na opiekuna.
public partial class AudioDirector
{
    const float HostVoice = 0.85f, GuestStep = 0.92f;
    const float CarolGain = 0.85f, FeastGain = 0.30f;
    static readonly Vector3 TableMid = new(0.5f * (PartyPlan.X0 + PartyPlan.X1), 1.1f, 0.5f * (PartyPlan.Z0 + PartyPlan.Z1));
    static readonly Vector3 Mouth = new(0f, 1.15f, 0f);                                        // usta siedzącego gościa

    AudioStreamWav[] _cupSlide = null!, _cupTap = null!, _crowd = null!, _heave = null!, _pothole = null!;
    AudioStreamWav _slosh = null!, _spill = null!, _wafer = null!, _cupDrop = null!, _battery = null!, _skid = null!, _crash = null!, _caw = null!, _can = null!;
    Loop _pour = null!, _feast = null!, _carol = null!, _motor = null!, _tyres = null!;
    PartyTask _taskWas;
    int _perfectWas;
    bool _thermosOut;
    bool _cloakOn, _lifted, _rideOn;                // szatnia; Sawi już podniesiony; jazda hulajnogą
    bool _otherBoss;                                // w scenie mówi prof. Komisja, choć lekcja jest dr. Barszcza
    Vector3 _otherAt;
    float _otherPath;
    bool _otherFoot;

    /// Lekcja przy stole. Szatnia i sklepik po Wigilii są już gdzie indziej, choć G.P.On jeszcze trzyma.
    static bool Feasting => G.P.On && !Phases.Away(G.S.Phase);
    float? PartyVoice => G.P.On && !_otherBoss ? HostVoice : null;

    void HookParty()
    {
        Bus.CupPassed += OnCupPassed;
        Bus.CupSpilled += OnCupSpilled;
        Bus.EventStarted += OnFeastEvent;
        Bus.EventEnded += OnFeastEventEnd;
        Bus.FinaleSaid += OnSceneSaid;
        Bus.FinaleCue += OnSceneCue;
    }

    void UnhookParty()
    {
        Bus.CupPassed -= OnCupPassed;
        Bus.CupSpilled -= OnCupSpilled;
        Bus.EventStarted -= OnFeastEvent;
        Bus.EventEnded -= OnFeastEventEnd;
        Bus.FinaleSaid -= OnSceneSaid;
        Bus.FinaleCue -= OnSceneCue;
    }

    void PartyLoops()
    {
        _pour = NewLoop(null, NewSpace(SfxBus, 1f), 30f, 22f);
        _pour.Position = PartyPlan.CupAt[0] + new Vector3(0f, PartyPlan.CupH, 0f);
        _feast = NewLoop(null, NewSpace(AmbientBus, 3f), 1.6f, 3.5f);
        _feast.Position = TableMid;
        _carol = NewLoop(null, NewSpace(AmbientBus, 3f), 14f, 3f);
        _carol.Position = TableMid;
        _motor = NewLoop(null, NewFlat(SfxBus), 9f, 9f);
        _tyres = NewLoop(null, NewFlat(SfxBus), 9f, 11f);
    }

    void RenderParty(Action<Func<float[]>, Loop> loop, Action<Func<float[]>, Action<AudioStreamWav>> one, Func<int, Func<int, float[]>, AudioStreamWav[]> bank)
    {
        // przyjazd może zacząć się kilka sekund po włączeniu gry
        loop(SynthParty.Motor, _motor);
        loop(SynthParty.SnowRoll, _tyres);
        one(SynthParty.BatteryDead, w => _battery = w);
        one(SynthParty.Skid, w => _skid = w);
        one(SynthParty.Crash, w => _crash = w);
        one(SynthParty.Caw, w => _caw = w);
        one(SynthParty.Can, w => _can = w);
        _pothole = bank(3, SynthParty.Pothole);
        loop(SynthParty.Pour, _pour);
        loop(SynthParty.Feast, _feast);
        loop(SynthParty.Carol, _carol);
        _cupSlide = bank(3, SynthParty.CupSlide);
        _cupTap = bank(2, SynthParty.CupTap);
        _crowd = bank(2, SynthParty.Crowd);
        _heave = bank(2, SynthParty.Heave);
        one(SynthParty.Slosh, w => _slosh = w);
        one(SynthParty.Spill, w => _spill = w);
        one(SynthParty.Wafer, w => _wafer = w);
        one(SynthParty.CupDrop, w => _cupDrop = w);
    }

    // ---------- kubeczki ----------

    void OnCupPassed(bool full)
    {
        if (_burst > BurstLimit || !Feasting) return;
        var p = G.P;
        if (!full)
        {
            int last = 0;
            for (int i = 0; i < p.Queue.Length; i++) if (p.Queue[i].On) last = i;
            At(Pick(_cupSlide), PartyPlan.Place * PartyPlan.CupAt[last], -11f, R(1.12f, 1.24f), 1f);              // pusty sunie lżej
            return;
        }
        At(Pick(_cupSlide), PartyPlan.Place * PartyPlan.CupAt[0], -5f, R(0.92f, 1f), 1f);
        foreach (var c in p.Out) if (c.On && c.T <= 0f) Later(0.78f, _cupTap[_rng.Next(2)], PartyPlan.GuestCup(c.Who), -5f, R(0.94f, 1.08f), 1.6f, false);
        bool line = p.Perfect > _perfectWas;
        _perfectWas = p.Perfect;
        Flat(_plink, line ? -11f : -14f, line ? 1.335f : 1f);
    }

    void OnCupSpilled()
    {
        if (_burst > BurstLimit || !Feasting) return;
        At(_spill, PartyPlan.Place * PartyPlan.CupAt[0], -3f, R(0.96f, 1.05f), 1f);
    }

    /// Kto przy stole właśnie się odzywa: ten, kto wypił, ten, kto podaje kubeczek, albo rozmówca opiekuna.
    static Vector3 GuestMouth()
    {
        var p = G.P;
        int who = PartyPlan.Spots[Mathf.Clamp(p.Spot, 0, PartyPlan.Spots.Length - 1)].Guest;
        foreach (var c in p.Queue) if (c.On && c.T <= 0f) who = c.Who;
        for (int i = 0; i < p.Drank.Length; i++) if (p.Drank[i] <= 0f) who = i;
        return PartyPlan.Seats[who].Pos + Mouth;
    }

    /// Krzesło, które skrzypi samo z siebie.
    Vector3 FeastSeat() => PartyPlan.Seats[_rng.Next(PartyPlan.Seats.Length)].Pos + new Vector3(0f, 1f, 0f);

    // ---------- zdarzenia przy stole ----------

    void OnFeastEvent(GameEvent e)
    {
        if (_burst > BurstLimit || !Feasting) return;
        if (e.Id == "koleda") _carol.Cut();                                                     // zawsze od pierwszej nuty
        else if (e.Id == "prad") Later(0.45f, _crowd[0], TableMid, -4f, R(0.97f, 1.03f), 3f);
    }

    void OnFeastEventEnd(GameEvent e)
    {
        if (_burst > BurstLimit || !Feasting || G.S.Phase != GamePhase.Playing) return;
        if (e.Id == "prad") Later(0.25f, _crowd[1], TableMid, -6f, R(0.97f, 1.03f), 3f, false);
    }

    void TickFeast(GameState s)
    {
        var p = G.P;
        bool on = Feasting, play = on && s.Phase == GamePhase.Playing, song = play && _evOn && _ev == "koleda";
        _carol.Target = song ? CarolGain : 0f;
        // gwar gęstnieje z każdym kubeczkiem, a milknie, gdy opiekun kogoś przyłapie
        float talk = !on || s.Phase == GamePhase.Caught ? 0f : s.Phase == GamePhase.Menu ? 0.5f : 0.8f + 0.35f * p.Merry;
        if (song) talk *= 0.12f;
        else if (_evOn && _ev == "radiowezel") talk *= 0.6f;
        _feast.Target = FeastGain * talk;
        _pour.Target = play && p.Pouring ? 0.55f : 0f;
        if (p.Pouring)
        {
            _pour.Pitch = 0.80f + 0.70f * p.Fill;
            _pour.Position = PartyPlan.Place * (PartyPlan.CupAt[0] + new Vector3(0f, PartyPlan.CupH, 0f));
        }
        if (!play) { _thermosOut = false; _taskWas = p.Task; return; }

        if (!_thermosOut && p.Raise > 0.12f) { _thermosOut = true; At(_slosh, PartyPlan.Place * PartyPlan.Thermos, -9f, R(0.96f, 1.05f), 1f); }
        else if (p.Raise < 0.05f) _thermosOut = false;

        if (p.Task == PartyTask.Share && _taskWas != PartyTask.Share)
        {
            var hand = s.TeacherPos.Lerp(PartyPlan.Place * Layout.PlayerEye, 0.5f) with { Y = 1.15f };
            Later(0.55f, _wafer, hand, -3f, 1f, 1.2f, false);                                  // łamie się z graczem
            Later(1.05f, _wafer, hand, -7f, 1.16f, 1.2f, false);
        }
        _taskWas = p.Task;
    }

    // ---------- scenki ----------

    void OnSceneSaid(string who, string what) => _otherBoss = who == Levels.All[^1].Look.Name;

    void OnSceneCue(string id)
    {
        if (_burst > BurstLimit || G.S.Phase != GamePhase.Ending) return;
        var cloak = _game?.Cloak;
        switch (id)
        {
            case "szatnia_start":
                _cloakOn = true;
                _lifted = false;
                _otherPath = 0f;
                if (cloak != null) _otherAt = cloak.FeetOf(Cloakroom.Prof);
                break;
            case "podnosza":
            {
                _lifted = true;
                var at = Cloakroom.SpotAt + new Vector3(0f, 0.9f, 0f);
                At(_rustle[0], at, -3f, 0.92f, 3.5f);
                Later(0.18f, _heave[0], at, -3f, R(0.97f, 1.03f), 3.5f, false);
                Later(0.42f, _heave[1], at, -4f, R(0.97f, 1.03f), 3.5f, false);
                Later(0.62f, _rustle[1], at, -3f, 1.05f, 3.5f, false);
                Later(0.78f, _cupDrop, Cloakroom.SpotAt, -4f, 1f, 3.5f, false);
                break;
            }
            case "szatnia_stop": _cloakOn = false; break;
            case "przyjazd_start": _rideOn = true; Outdoors(true); break;
            case "dziura": Flat(Pick(_pothole), -3f, R(0.94f, 1.06f)); break;
            case "drzwi_sklepu": Flat(_shopBell, -14f); break;
            case "kasa": Flat(_cash, -13f); break;
            case "puszka": Flat(_can, -5f); break;
            case "rozladowana": Flat(_battery, -9f); break;
            case "hamowanie": Flat(_skid, -6f); break;
            case "bach": Flat(_crash, 0f); break;
            case "wrona": Flat(_caw, -8f); break;
            case "przyjazd_stop": _rideOn = false; Outdoors(Field); break;
        }
    }

    /// Koniec scenki, także przerwanej. Pętle milkną same, bo TickScenes przestaje je podtrzymywać.
    void CloseScenes()
    {
        _cloakOn = _rideOn = _otherBoss = false;
        _place = NightPlace.None;
    }

    void CutParty()
    {
        CloseScenes();
        CutNight();
        foreach (var l in new[] { _pour, _feast, _carol, _motor, _tyres }) { l.Target = 0f; l.Cut(); }
        _perfectWas = 0;
        _thermosOut = false;
        _taskWas = PartyTask.Chat;
        _snore.Position = SnitchDesk;
    }

    void TickParty(GameState s)
    {
        TickFeast(s);
        TickCloakroom();
        TickRide();
    }

    /// Szatnia: jarzeniówki buczą głośniej niż w sali, Sawi chrapie na podłodze, a obaj wykładowcy mają własne kroki (dr. Barszcza prowadzi TickSteps).
    void TickCloakroom()
    {
        if (!_cloakOn || _game == null) return;
        var cloak = _game.Cloak;
        _hum.Target = 0.07f;
        _room.Target = 0.16f;
        _snore.Position = cloak.Face;
        _snore.Target = _lifted || _studentVoice.Busy || _teacherVoice.Busy ? 0f : 0.95f;
        var p = cloak.FeetOf(Cloakroom.Prof);
        float d = new Vector2(p.X - _otherAt.X, p.Z - _otherAt.Z).Length();
        _otherAt = p;
        if (d > 0.8f || !cloak.Walking) return;
        _otherPath += d;
        if (_otherPath < StrideLen) return;
        _otherPath -= StrideLen;
        _otherFoot = !_otherFoot;
        At(_step[(_otherFoot ? 0 : 2) + _rng.Next(2)], p with { Y = 0.05f }, R(-4f, -2f), GuestStep * R(0.96f, 1.04f), 3.6f);
    }

    /// Kukirin: wycie silnika, wiatr w uszach i śnieg pod oponami idą za prędkością z G.F.Ride.
    void TickRide()
    {
        float v = _rideOn ? Mathf.Clamp(G.F.Ride, 0f, 1f) : 0f, on = Mathf.SmoothStep(0.01f, 0.10f, v);
        _motor.Target = on * (0.20f + 0.32f * v);
        _tyres.Target = on * (0.14f + 0.36f * v);
        if (!_rideOn) return;
        _motor.Pitch = 0.28f + 0.82f * v;
        _tyres.Pitch = 0.72f + 0.42f * v;
        _city.Target = 0.13f;
        _windOut.Target = 0.08f + 0.05f * _gust + 0.30f * v * v;
        _windOut.Pitch = 0.60f + 0.10f * _gust + 0.40f * v;
    }
}
