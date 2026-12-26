using Godot;

namespace OstatniaLawka;

/// Stan regulatora na Automatyce. Zapisuje go tylko Regulator.
public sealed class RegulatorState
{
    public const int Points = 90;               // próbek na wykresie
    public bool On;
    public float Level;                         // 0..1 jak dobrze prowadzący zna rytm gracza
    public int Streak;                          // ile pisań z rzędu gracz wykorzystał na wdech
    public readonly float[] Trace = new float[Points];
    public const float Known = 0.5f;            // od tylu zna rytm: próg na wykresie, komunikat i kwestia prowadzącego
    public int At;                              // gdzie w Trace trafi następna próbka
    public int Count;                           // ile próbek już jest

    /// Mnożniki czasu pisania i ostrzeżenia oraz tempa podejrzeń. Poza Automatyką zawsze 1.
    public float Write => On ? Mathf.Lerp(1f, 0.4f, Level) : 1f;
    public float Tell => On ? Mathf.Lerp(1f, 0.46f, Level) : 1f;
    /// O tyle szybciej rosną podejrzenia, gdy patrzy prowadzący, który zna już rytm gracza.
    public float Sharp => On ? 1f + 2.2f * Mathf.Max(0f, Level - Known) : 1f;
    /// Szansa na zasadzkę: wraca do tablicy tylko na chwilę, bo wie, że gracz właśnie sięga po vape'a.
    public float Trap => On ? Mathf.Clamp((Level - 0.42f) * 1.3f, 0f, 0.65f) : 0f;
    public bool Lull;                           // stracił trop: następne pisanie jest długie i bez zasadzki

    /// Ile potrwa pisanie, które się właśnie zaczyna. back: wraca do tablicy po patrzeniu na salę.
    public float WriteTime(LevelConfig c, bool back)
    {
        if (On && Lull) return c.WriteMax * G.Rand(1.05f, 1.3f);
        if (On && back && Trap > 0f && G.Chance(Trap)) return G.Rand(1f, 1.6f);
        return G.Rand(c.WriteMin, c.WriteMax) * Write;
    }
}

/// Prowadzący Automatykę uczy się gracza. Wdech, gdy on pisze, podnosi mu czujność, a każde kolejne pisanie
/// wykorzystane z rzędu podnosi ją mocniej. Czujny pisze krócej, słabiej ostrzega i odwraca się prosto na gracza.
/// Odpuszczone pisanie zbija ją od razu i usypia go na następne, spokój działa powoli.
public sealed class Regulator : IModule
{
    // Do strojenia
    const float Step = 0.3f, StepMore = 0.13f, Forget = 0.35f, Tau = 24f;
    const int StreakTop = 3;
    const float LongEnough = 0.9f;              // krótsze pisanie (hałas) nie liczy się jako odpuszczone; zasadzka już tak
    const float MinGulp = 0.06f;                // mniejszy łyk to jeszcze nie buch
    const float Sample = 0.3f;                  // co ile sekund próbka wykresu

    float _from, _writes, _sampleT;
    bool _used, _told, _gulp;                   // _gulp: trwający wdech trafił w pisanie

    public void Build()
    {
        Bus.InhaleStarted += () => { _from = G.S.Lung; _gulp = false; };
        Bus.InhaleEnded += OnInhaled;
        Bus.TeacherChanged += OnTeacher;
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        var r = G.R;
        r.On = cfg.Adaptive;
        r.Lull = false;
        r.Level = 0f;
        r.Streak = r.At = r.Count = 0;
        _from = _writes = _sampleT = 0f;
        _used = _told = _gulp = false;
    }

    void OnInhaled(float lung)
    {
        var r = G.R;
        bool counts = _gulp;
        _gulp = false;
        if (!r.On || G.S.Phase != GamePhase.Playing || !counts) return;
        // Mały łyk uczy go mniej niż pełne płuca.
        r.Level = Mathf.Min(1f, r.Level + (Step + StepMore * (Mathf.Min(r.Streak, StreakTop) - 1)) * Mathf.Min(1f, (lung - _from) / 0.8f) * Mode.Learn);
        if (_told || r.Level < RegulatorState.Known) return;
        _told = true;
        Bus.RaiseToast("Zna twój rytm. Odpuść jedno pisanie.");
    }

    void OnTeacher(TeacherState from, TeacherState to)
    {
        var r = G.R;
        if (!r.On || G.S.Phase != GamePhase.Playing) return;
        // Nadstawienie ucha w środku pisania (zmyłka) go nie kończy.
        if (to == TeacherState.Writing && from != TeacherState.Pausing) { _used = false; _writes = 0f; }
        if (from is not (TeacherState.Writing or TeacherState.Pausing) || to is TeacherState.Writing or TeacherState.Pausing) return;
        r.Lull = false;
        if (_used || _writes < LongEnough) return;
        if (r.Level > RegulatorState.Known) { r.Lull = true; Bus.RaiseToast("Zgubił twój rytm. Teraz popisze dłużej."); }
        r.Streak = 0;
        r.Level *= Forget;
    }

    public void Tick(float dt)
    {
        var r = G.R;
        if (!r.On || G.S.Phase != GamePhase.Playing) return;
        if (G.S.Teacher == TeacherState.Writing)
        {
            _writes += dt;
            // Liczy się wdech zaczęty, gdy pisze, także puszczony dopiero po ostrzeżeniu.
            if (G.S.Inhaling && !_gulp && G.S.Lung - _from >= MinGulp)
            {
                _gulp = true;
                if (!_used) { _used = true; r.Streak++; }
            }
        }
        r.Level *= Mathf.Exp(-dt / Tau);
        _sampleT -= dt;
        if (_sampleT > 0f) return;
        _sampleT += Sample;
        r.Trace[r.At] = r.Level;
        r.At = (r.At + 1) % RegulatorState.Points;
        r.Count = Mathf.Min(r.Count + 1, RegulatorState.Points);
    }
}
