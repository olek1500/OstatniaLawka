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

    /// Komplet na egzaminie bez ani jednego bucha: sekretne zakończenie. Game puszcza je dopiero, gdy gracz widział już wybór po egzaminie.
    public static bool Clean => G.X.On && !G.X.Smoked && G.X.Right >= ExamState.Count;

    public void Reset()
    {
        RiskBonus = BestCombo = 0;
        _emptySeat = _calm = _peak = _maxSuspicion = 0;
        System.Array.Clear(_blame);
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
        float gain = G.Level.GainPerPuff * mass * Mathf.Min(combo, 1.3f) * (s.BoostLeft > 0f ? Inventory.BoostGain : 1f);
        if (G.P.On)
        {
            if (G.P.Vape < 1f && G.P.Vape + gain >= 1f && G.P.Done < G.P.Want) Bus.RaiseToast("Buchy zrobione. Zostały kubeczki.");
            G.P.Vape = Mathf.Min(1f, G.P.Vape + gain);
        }
        else if (!G.X.On) s.Goal = Mathf.Min(1f, s.Goal + gain);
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
        if (G.P.On) PartyGoal();
        else if (s.Goal >= 1f) Reach();
    }

    static void Reach()
    {
        if (G.S.GoalReached) return;
        G.S.GoalReached = true;
        Bus.RaiseToast("Cel zrobiony. Pozbądź się dymu.");
    }

    /// Na Wigilii cel ma dwie równe połowy: buchy i nalane kubeczki.
    public void PartyGoal()
    {
        var p = G.P;
        bool all = p.Vape >= 1f && p.Done >= p.Want;
        G.S.Goal = all ? 1f : Mathf.Min(0.99f, 0.5f * p.Vape + 0.5f * p.Merry);
        if (all) Reach();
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
        "Telefon pod ławką. Komisja też takie miała.",
        "Wpuszczony gol. Bramkarz był myślami gdzie indziej.",
        "Gol z urządzeniem w ręku. Rękawice są do czego innego.",
        "Hospitant wszystko zanotował.",
        "Za głośno. To jednak czytelnia.",
        "Rzucanie książką na oczach bibliotekarki.",
        "Książka w bibliotekarkę. Trafiona, zatopiona.",
        "Herbata z termosu nie powinna się palić.",
        "Rozlany kompot pachnie na całą salę. Procentami.",
        "Machanie rękami. W grudniu nie ma much.",
    };
    const int Notebook = 3, Cough = 5, Snitch = 6, Window = 7, TubeSeen = 12, PhoneSeen = 13, Hosp = 16;
    public const int Alarm = 8, Spoke = 9, Silent = 10, Pellet = 11, GoalIn = 14, GoalBusy = 15, Loud = 17, BookSeen = 18, BookBoss = 19, PourSeen = 20, SpillSeen = 21, HandsSeen = 22;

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
            SaveData.KapusHit(G.Level.Index);      // na następnej lekcji przyjdzie z plastrem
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
        _heat[1] = Mathf.Max(0f, Mathf.Min(1.3f, s.Smoke * m.SmokeVisible * G.Level.SmokeSeen) - 0.12f) * 1.05f;
        _heat[2] = s.Exhaling ? 0.9f * (1f - 0.6f * s.Duck) * Mathf.Min(1f, m.SmokeVisible) * G.Level.SmokeSeen : 0f;
        _heat[3] = s.Fanning ? 0.10f + 0.25f * s.Smoke : 0f;
        _heat[4] = _emptySeat > 0.9f ? 0.30f : 0f;
        _tube = s.TubeRaise * 0.7f * (1f - 0.85f * s.Duck);
        _phone = s.PhoneRaise * PhoneHeat * (1f + 0.8f * m.Dark);          // po ciemku ekran świeci na pół sali
        _book = G.L.On ? G.L.Raise * 0.7f : 0f;
        _pour = G.P.On ? G.P.Raise * PourHeat : 0f;
        return _heat[0] + _heat[1] + _heat[2] + _heat[3] + _heat[4] + _tube + _phone + _book + _pour + (s.Coughing ? 0.15f : 0f);
    }
    const float PhoneHeat = 2.2f, PourHeat = 0.85f;
    float _tube, _phone, _book, _pour;

    string Reason()
    {
        int top = 1;
        for (int i = 0; i < _blame.Length; i++) if (_blame[i] > _blame[top]) top = i;
        return Reasons[top == Notebook && G.B.On ? HandsSeen : top];     // na boisku zeszytu nie ma
    }

    /// Zwraca fazę końcową albo Playing.
    public GamePhase Tick(float dt)
    {
        var s = G.S;
        s.TimeLeft = Mathf.Max(0f, s.TimeLeft - dt);

        float teacher = Mathf.Max(s.Gaze * s.Mod.Sight, s.Mod.Crowd), others = Mathf.Max(G.H.Gaze, G.B.On ? G.B.Eyes : 0f);
        s.Watch = Mathf.Clamp(Mathf.Max(teacher, others), 0f, 1f);
        s.SensorHeat = s.Mod.Sensor ? Mathf.Clamp(s.SensorHeat + (s.Smoke > 0.35f ? dt / 0.6f : -1.5f * dt), 0f, 1f) : 0f;

        _emptySeat = s.Duck > 0.6f && s.Watch > 0.1f ? _emptySeat + dt : Mathf.Max(0f, _emptySeat - 2f * dt);
        float sharp = G.H.Gaze > teacher ? 1f : G.R.Sharp;
        float heat = Heat(s) * s.Watch * G.Level.SuspicionMul * sharp;
        if (heat > 0.02f)
        {
            s.Suspicion += heat * dt;
            if (G.H.Gaze > teacher) _blame[Hosp] += heat * dt;
            else for (int i = 0; i < _heat.Length; i++) _blame[i] += _heat[i] * s.Watch * G.Level.SuspicionMul * sharp * dt;
            _blame[TubeSeen] += _tube * s.Watch * G.Level.SuspicionMul * dt;
            _blame[PhoneSeen] += _phone * s.Watch * G.Level.SuspicionMul * dt;
            _blame[BookSeen] += _book * s.Watch * G.Level.SuspicionMul * dt;
            _blame[PourSeen] += _pour * s.Watch * G.Level.SuspicionMul * dt;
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
        if (G.X.On)
        {
            if (!G.X.Done && s.TimeLeft > 0f) return GamePhase.Playing;
            bool passed = G.X.Right >= ExamState.Pass;
            if (!passed) s.CaughtReason = G.X.Done ? $"Dobrych: {G.X.Right} z {ExamState.Count}. Trzeba było {ExamState.Pass}." : $"Dzwonek był szybszy. Dobrych: {G.X.Right}, a trzeba było {ExamState.Pass}.";
            Finish(passed);
            return passed ? GamePhase.Won : GamePhase.TimeUp;
        }
        if (s.GoalReached && s.Lung < 0.02f && !s.Exhaling && !s.Coughing && s.Smoke < 0.25f && G.P.Raise < 0.1f) { Finish(true); return GamePhase.Won; }
        if (s.TimeLeft <= 0f) { s.CaughtReason = "Dzwonek był szybszy."; Finish(false); return GamePhase.TimeUp; }
        return GamePhase.Playing;
    }

    /// Kończy lekcję zaliczeniem od ręki (tryb testowy).
    public void ForceWin() => Finish(true);

    void Finish(bool won)
    {
        var s = G.S;
        int time = won ? Mathf.RoundToInt(s.TimeLeft * 5f) : 0;
        s.Score = Mathf.RoundToInt((s.Score + time) * Mode.Score);
        Results.Score = s.Score;
        Results.TimeBonus = time;
        Results.RiskBonus = RiskBonus;
        Results.Puffs = s.Puffs;
        Results.BestCombo = BestCombo;
        Results.Right = G.X.Right;
        Results.Peeks = G.X.Peeks;
        Results.Stars = !won ? 0 : G.X.On ? (G.X.Right >= 10 ? 3 : G.X.Right >= 8 ? 2 : 1) : _maxSuspicion < 0.35f ? 3 : _maxSuspicion < 0.7f ? 2 : 1;
        Results.Money = won ? 20 + s.Score / 12 + 10 * Results.Stars : 5 + s.Score / 40;
        Inventory.Earn(Results.Money);
        Results.NewBest = won && SaveData.Record(G.Level.Index, s.Score, Results.Stars);
        SaveData.Save();
    }
}
