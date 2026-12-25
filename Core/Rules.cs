using Godot;

namespace OstatniaLawka;

/// Zasady: podejrzenia, cel, punkty, koniec lekcji. Bez węzłów, więc da się to policzyć w testach.
public sealed class Rules
{
    public int RiskBonus, BestCombo;
    float _emptySeat;      // jak długo ławka jest pusta na oczach prowadzącego
    float _calm;           // sekundy bez wzrostu podejrzeń
    float _peak;           // szczyt podejrzeń od ostatniego buchu
    float _maxSuspicion;
    bool _touched;         // gracz choć raz zaczął wdech
    int _right, _bad;      // odpowiedzi na pytania

    /// Ani jednego bucha i same dobre odpowiedzi: sekretne zakończenie egzaminu.
    public bool Clean => !_touched && _right > 0 && _bad == 0;
    public void OnInhale() => _touched = true;
    public void OnAnswered(AnswerResult r) { if (r == AnswerResult.Right) _right++; else _bad++; }

    public void Reset()
    {
        RiskBonus = BestCombo = 0;
        _emptySeat = _calm = _peak = _maxSuspicion = 0;
        System.Array.Clear(_blame);
        _touched = false;
        _right = _bad = 0;
    }

    public void OnPuffed(float mass, float cloud)
    {
        var s = G.S;
        if (s.Phase != GamePhase.Playing || mass < 0.06f) { s.Combo = 0; return; }
        s.Puffs++;
        s.Combo = _peak > 0.35f ? 1 : s.Combo + 1;
        _peak = s.Suspicion;
        BestCombo = Mathf.Max(BestCombo, s.Combo);

        float combo = 1f + 0.1f * Mathf.Min(s.Combo - 1, 5);
        s.Goal = Mathf.Min(1f, s.Goal + G.Level.GainPerPuff * mass * Mathf.Min(combo, 1.3f) * (s.BoostLeft > 0f ? Inventory.BoostGain : 1f));
        int pts = Mathf.RoundToInt(100f * mass * combo);
        if (s.Watch > 0.25f)
        {
            int risk = Mathf.RoundToInt(80f * mass);
            RiskBonus += risk; pts += risk;
            Bus.RaiseToast($"Pod samym nosem! +{risk}");
        }
        else if (mass > 0.6f && cloud < mass * 0.45f) Bus.RaiseToast("Duch. Prawie bez chmury.");
        else if (s.Combo >= 2) Bus.RaiseToast($"Czysto x{s.Combo}");
        s.Score += pts;
        if (s.Goal >= 1f && !s.GoalReached) { s.GoalReached = true; Bus.RaiseToast("Cel zrobiony. Pozbądź się dymu."); }
    }

    public void OnNoise(float strength, string cause)
    {
        if (G.S.Phase != GamePhase.Playing) return;
        float add = cause switch { "cough" => 0.10f, "window" => 0.04f, "snitch" => 0.16f, "hiccup" => 0.02f, _ => 0f };
        if (cause != "snitch") add *= 1f - G.S.Mod.NoiseMask;
        if (add <= 0f) return;
        add *= G.Level.SuspicionMul;
        G.S.Suspicion = Mathf.Min(0.99f, G.S.Suspicion + add);
        _blame[cause switch { "cough" => Cough, "snitch" => Snitch, _ => Window }] += add * 2f; // zdarzenie zapada w pamięć bardziej niż tło
    }

    static readonly string[] Reasons =
    {
        "Urządzenie przy ustach na oczach prowadzącego.",
        "Zachmurzenie duże w ostatnim rzędzie.",
        "Wydech prosto w twarz nauki.",
        "Wachlowanie zeszytem bez wyraźnego powodu.",
        "Pusta ławka, z której leci para.",
        "Atak kaszlu, i to nie z przeziębienia.",
        "Doniósł kapuś z trzeciego rzędu.",
        "Trzaskanie oknem w środku zimy.",
        "Czujnik dymu nie kłamie.",
        "Odpowiedź ustna z dymem w ustach.",
        "Zero wiedzy, dużo podejrzeń.",
        "Kulka z papieru w potylicy prowadzącego.",
        "Rurka przy ustach. To nie był flet.",
    };
    const int Cough = 5, Snitch = 6, Window = 7, TubeSeen = 12;
    public const int Alarm = 8, Spoke = 9, Silent = 10, Pellet = 11;

    /// Skok podejrzeń z konkretnej przyczyny; ujemny uspokaja.
    public void Blame(float amount, int reason)
    {
        if (G.S.Phase != GamePhase.Playing) return;
        if (amount <= 0f) { G.S.Suspicion = Mathf.Max(0f, G.S.Suspicion + amount); return; }
        amount *= G.Level.SuspicionMul;
        G.S.Suspicion = Mathf.Min(1f, G.S.Suspicion + amount);
        _blame[reason] += amount * 2f;
        _calm = 0f;
    }

    public void OnPelletHit(PelletTarget t, int who, Vector3 at)
    {
        if (t == PelletTarget.Teacher) Blame(0.35f, Pellet);
        else if (t == PelletTarget.Snitch && G.S.Phase == GamePhase.Playing)
        {
            // PelletHit przychodzi przed ogłuszeniem, więc śpiący kapuś ma tu jeszcze licznik > 0.
            if (G.S.SnitchStunned > 0f) { Bus.RaiseToast("On już śpi."); return; }
            G.S.Score += 40;
            Bus.RaiseToast("Kapuś śpi. +40");
        }
    }

    readonly float[] _heat = new float[5];               // bieżące tempo wg przyczyny
    readonly float[] _blame = new float[Reasons.Length]; // ile podejrzeń uzbierała każda przyczyna

    /// Tempo wzrostu podejrzeń na sekundę przy pełnym spojrzeniu, rozbite na przyczyny 0..4.
    float Heat(GameState s)
    {
        var m = s.Mod;
        float glow = 1f + (Inventory.Has(ItemId.LedCap) > 0 ? 0f : 0.7f * m.Dark); // dioda w ciemności
        _heat[0] = s.VapeRaise * (1f - 0.85f * s.Duck) * 1.9f * Inventory.VapeVisible * glow;
        _heat[1] = Mathf.Max(0f, Mathf.Min(1.3f, s.Smoke * m.SmokeVisible) - 0.12f) * 1.05f;
        _heat[2] = s.Exhaling ? 0.9f * (1f - 0.6f * s.Duck) * Mathf.Min(1f, m.SmokeVisible) : 0f;
        _heat[3] = s.Fanning ? 0.10f + 0.25f * s.Smoke : 0f;
        _heat[4] = _emptySeat > 0.9f ? 0.30f : 0f;
        _tube = s.TubeRaise * 0.7f * (1f - 0.85f * s.Duck);
        return _heat[0] + _heat[1] + _heat[2] + _heat[3] + _heat[4] + _tube + (s.Coughing ? 0.15f : 0f);
    }
    float _tube;

    string Reason()
    {
        int top = 1;
        for (int i = 0; i < _blame.Length; i++) if (_blame[i] > _blame[top]) top = i;
        return Reasons[top];
    }

    /// Zwraca fazę końcową albo Playing.
    public GamePhase Tick(float dt)
    {
        var s = G.S;
        s.TimeLeft = Mathf.Max(0f, s.TimeLeft - dt);

        s.Watch = Mathf.Clamp(Mathf.Max(s.Gaze * s.Mod.Sight, s.Mod.Crowd), 0f, 1f);
        s.SensorHeat = s.Mod.Sensor ? Mathf.Clamp(s.SensorHeat + (s.Smoke > 0.35f ? dt / 0.6f : -1.5f * dt), 0f, 1f) : 0f;

        _emptySeat = s.Duck > 0.6f && s.Watch > 0.1f ? _emptySeat + dt : Mathf.Max(0f, _emptySeat - 2f * dt);
        float heat = Heat(s) * s.Watch * G.Level.SuspicionMul;
        if (heat > 0.02f)
        {
            s.Suspicion += heat * dt;
            for (int i = 0; i < _heat.Length; i++) _blame[i] += _heat[i] * s.Watch * G.Level.SuspicionMul * dt;
            _blame[TubeSeen] += _tube * s.Watch * G.Level.SuspicionMul * dt;
            _calm = 0;
        }
        else
        {
            _calm += dt;
            float cool = s.Watch > 0.1f ? 0.03f : 0.05f;
            if (_calm > 0.8f)
            {
                s.Suspicion -= cool * dt;
                for (int i = 0; i < _blame.Length; i++) _blame[i] = Mathf.Max(0f, _blame[i] - cool * dt);
            }
        }
        s.Suspicion = Mathf.Clamp(s.Suspicion, 0f, 1f);
        _peak = Mathf.Max(_peak, s.Suspicion);
        _maxSuspicion = Mathf.Max(_maxSuspicion, s.Suspicion);

        if (s.Suspicion >= 1f) { s.CaughtReason = Reason(); Finish(false); return GamePhase.Caught; }
        if (s.GoalReached && s.Lung < 0.02f && !s.Exhaling && !s.Coughing && s.Smoke < 0.25f) { Finish(true); return GamePhase.Won; }
        if (s.TimeLeft <= 0f) { s.CaughtReason = "Dzwonek był szybszy."; Finish(false); return GamePhase.TimeUp; }
        return GamePhase.Playing;
    }

    void Finish(bool won)
    {
        var s = G.S;
        int time = won ? Mathf.RoundToInt(s.TimeLeft * 5f) : 0;
        s.Score += time;
        Results.Score = s.Score;
        Results.TimeBonus = time;
        Results.RiskBonus = RiskBonus;
        Results.Puffs = s.Puffs;
        Results.BestCombo = BestCombo;
        Results.Stars = !won ? 0 : _maxSuspicion < 0.35f ? 3 : _maxSuspicion < 0.7f ? 2 : 1;
        Results.Money = won ? 20 + s.Score / 12 + 10 * Results.Stars : 5 + s.Score / 40;
        Inventory.Earn(Results.Money);
        Results.NewBest = won && SaveData.Record(G.Level.Index, s.Score, Results.Stars);
        SaveData.Save();
    }
}
