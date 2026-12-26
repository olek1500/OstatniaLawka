using Godot;

namespace OstatniaLawka;

/// Postęp i ustawienia w user://zapis.cfg
/// Gra jest jednym ciągiem: semestr idzie od przyjazdu do zakończenia, zaliczonej lekcji nie da się powtórzyć, a nowy semestr zaczyna się od zera.
public static class SaveData
{
    const string Path = "user://zapis.cfg";
    public const int StartMoney = 40;
    const int Count = 8, Version = 4;   // wersja 2: doszedł WF jako trzecia lekcja; 3: przed WF doszła biblioteka; 4: przed egzaminem doszła Wigilia
    static readonly int[] BestScore = new int[Count];
    static readonly int[] StarCount = new int[Count];

    public static int Unlocked = 1;
    public static bool Arrived;    // scena z przyjazdem na uczelnię już była
    public static bool Finished;   // semestr skończony: było zakończenie, zostaje tylko nowa gra
    public static bool Quit;       // egzamin zdany bez bucha, więc czeka „Rzuciłem”, także gdy gracz wyszedł w połowie sceny
    public static bool KapusSeen;  // kapuś już się przedstawił (scena przed pierwszą lekcją z nim)
    static int _kapusHits;         // bit na każdą lekcję, na której kapuś oberwał kulką
    public const float StayFrom = 4f;                      // od takiej średniej profesor proponuje, żeby zostać
    public static float Volume = 0.8f;
    public static float Sensitivity = 0.12f;
    public static bool Fullscreen;
    public static int Endings;     // bity wg EndingKind
    const int EndingBits = 1 << (int)EndingKind.Zastepstwo | 1 << (int)EndingKind.Rzucilem | 1 << (int)EndingKind.Piwo | 1 << (int)EndingKind.Wytrzezwialka;
    public static int EndingsSeen => System.Numerics.BitOperations.PopCount((uint)Endings);
    public const int EndingsAll = 4;
    public static bool Seen(EndingKind e) => (Endings & (1 << (int)e)) != 0;
    /// Tryb testowy nie dotyka zapisu gracza.
    public static bool ReadOnly;

    public static int Best(int level) => BestScore[level];
    public static int Stars(int level) => StarCount[level];

    /// Ocena za gwiazdki: trzy to 5,0, dwie 4,0, jedna 3,0.
    public static int Grade(int stars) => stars + 2;
    public static string GradeText(float grade) => grade.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    /// Średnia z zaliczonych przedmiotów, 0 przed pierwszą oceną.
    public static float Average
    {
        get
        {
            int n = 0, sum = 0;
            foreach (int s in StarCount) if (s > 0) { n++; sum += Grade(s); }
            return n == 0 ? 0f : (float)sum / n;
        }
    }
    /// Średnia do pokazania: w dół do jednego miejsca, żeby 3,96 nie udawało czwórki.
    public static string Shown(float average) => GradeText(Mathf.Floor(average * 10f + 0.001f) / 10f);
    public static string AverageText => Shown(Average);
    public static bool MayStay => Average >= StayFrom - 0.0001f;

    /// Pierwsza niezaliczona lekcja od podanej w górę albo -1, gdy wszystkie są zaliczone.
    public static int NextFrom(int level)
    {
        for (int i = Mathf.Max(0, level); i < Count; i++) if (StarCount[i] == 0) return i;
        return -1;
    }
    /// Lekcja, na której stoi semestr.
    public static int Current => NextFrom(0);

    /// Kapuś oberwał na tej lekcji. Liczy się każde podejście, także oblane; na dysk trafia z najbliższym zwykłym zapisem.
    public static void KapusHit(int level) => _kapusHits |= 1 << level;
    /// Czy na tej lekcji kapuś ma plaster, czyli czy oberwał dokładnie na poprzedniej.
    /// Osobny bit na lekcję, więc trafienie z plastrem na czole nie zdejmuje go przy powtórce, a po Wigilii plaster nie wraca na egzamin.
    public static bool KapusPlaster(int level) => level > 0 && (_kapusHits & (1 << (level - 1))) != 0;
    /// Pierwsza lekcja z kapusiem zaliczona, więc gracz musiał go już poznać.
    static bool MetKapus => Levels.FirstSnitch >= 0 && StarCount[Levels.FirstSnitch] > 0;

    public static void Load(string path = Path)
    {
        var f = new ConfigFile();
        if (f.Load(path) != Error.Ok) { Inventory.Money = StartMoney; return; }
        Unlocked = Mathf.Clamp(f.GetValue("gra", "odblokowane", 1).AsInt32(), 1, Count);
        Endings = f.GetValue("gra", "zakonczenia", 0).AsInt32() & EndingBits;
        Volume = Mathf.Clamp(f.GetValue("ustawienia", "glosnosc", 0.8f).AsSingle(), 0f, 1f);
        Sensitivity = Mathf.Clamp(f.GetValue("ustawienia", "czulosc", 0.12f).AsSingle(), 0.03f, 0.3f);
        Fullscreen = f.GetValue("ustawienia", "pelny_ekran", false).AsBool();
        Mode.Now = (Difficulty)Mathf.Clamp(f.GetValue("ustawienia", "trudnosc", (int)Difficulty.Normal).AsInt32(), 0, 2);
        Inventory.Money = Mathf.Clamp(f.GetValue("sklepik", "kasa", StartMoney).AsInt32(), 0, 9999);
        foreach (var it in Inventory.Shop)
            Inventory.Set(it.Id, Mathf.Clamp(f.GetValue("sklepik", it.Id.ToString(), 0).AsInt32(), 0, it.Max));
        for (int i = 0; i < Count; i++)
        {
            BestScore[i] = f.GetValue("wyniki", $"rekord{i}", 0).AsInt32();
            StarCount[i] = Mathf.Clamp(f.GetValue("wyniki", $"gwiazdki{i}", 0).AsInt32(), 0, 3);
        }
        int version = f.GetValue("gra", "wersja", 1).AsInt32();
        if (version < 2) InsertLesson(2);
        if (version < 3) InsertLesson(2);
        if (version < 4) InsertLesson(6);
        // starszy zapis nie zna przyjazdu ani końca semestru
        Arrived = f.GetValue("gra", "przyjazd", Unlocked > 1).AsBool();
        Quit = f.GetValue("gra", "rzucil", false).AsBool();
        KapusSeen = f.GetValue("gra", "kapus_poznany", MetKapus).AsBool();
        _kapusHits = f.GetValue("gra", "kapus_trafiony", 0).AsInt32() & ((1 << Count) - 1);
        Finished = f.GetValue("gra", "koniec", version < 4 && Endings != 0 && StarCount[Count - 1] > 0).AsBool();
    }

    /// Stary zapis sprzed dodania lekcji nr at: wyniki późniejszych przesuwają się o jedną, a nowa jest odblokowana, jeśli gracz był już dalej.
    static void InsertLesson(int at)
    {
        for (int i = Count - 1; i > at; i--) { BestScore[i] = BestScore[i - 1]; StarCount[i] = StarCount[i - 1]; }
        BestScore[at] = StarCount[at] = 0;
        if (Unlocked > at) Unlocked = Mathf.Min(Count, Unlocked + 1);
    }

    public static void Save(string path = Path)
    {
        if (ReadOnly && path == Path) return;
        var f = new ConfigFile();
        f.SetValue("gra", "wersja", Version);
        f.SetValue("gra", "odblokowane", Unlocked);
        f.SetValue("gra", "zakonczenia", Endings);
        f.SetValue("gra", "przyjazd", Arrived);
        f.SetValue("gra", "koniec", Finished);
        f.SetValue("gra", "rzucil", Quit);
        f.SetValue("gra", "kapus_poznany", KapusSeen);
        f.SetValue("gra", "kapus_trafiony", _kapusHits);
        f.SetValue("ustawienia", "glosnosc", Volume);
        f.SetValue("ustawienia", "czulosc", Sensitivity);
        f.SetValue("ustawienia", "pelny_ekran", Fullscreen);
        f.SetValue("ustawienia", "trudnosc", (int)Mode.Now);
        f.SetValue("sklepik", "kasa", Inventory.Money);
        foreach (var it in Inventory.Shop) f.SetValue("sklepik", it.Id.ToString(), Inventory.Has(it.Id));
        for (int i = 0; i < Count; i++)
        {
            f.SetValue("wyniki", $"rekord{i}", BestScore[i]);
            f.SetValue("wyniki", $"gwiazdki{i}", StarCount[i]);
        }
        var e = f.Save(path);
        if (e != Error.Ok) GD.PushWarning($"Nie zapisano postępu: {e}");
    }

    /// Zaczyna od zera: zajęcia, rekordy, gwiazdki, zakończenia, kasa i plecak. Ustawienia i tryb trudności zostają.
    /// Poprzedni zapis leży obok jako zapis_przed_resetem.cfg.
    public static void Wipe()
    {
        if (!ReadOnly && FileAccess.FileExists(Path)) DirAccess.CopyAbsolute(ProjectSettings.GlobalizePath(Path), ProjectSettings.GlobalizePath("user://zapis_przed_resetem.cfg"));
        Endings = 0;
        System.Array.Clear(BestScore);
        NewRun();
    }

    /// Nowy semestr: oceny, kasa i plecak od zera. Rekordy i widziane zakończenia zostają.
    public static void NewRun()
    {
        Unlocked = 1;
        Arrived = Finished = Quit = KapusSeen = false;
        _kapusHits = 0;
        System.Array.Clear(StarCount);
        Inventory.Money = StartMoney;
        foreach (var it in Inventory.Shop) Inventory.Set(it.Id, 0);
        Save();
    }

    /// Dla testów i zrzutów: semestr w toku z takimi ocenami w gwiazdkach, bez ruszania kasy, plecaka i zakończeń.
    public static void DebugGrades(params int[] stars)
    {
        System.Array.Clear(StarCount);
        for (int i = 0; i < stars.Length; i++) StarCount[i] = stars[i];
        Unlocked = Mathf.Clamp(System.Array.FindLastIndex(StarCount, s => s > 0) + 2, 1, Count);
        Arrived = true;
        Finished = Quit = false;
        KapusSeen = MetKapus;
        _kapusHits = 0;
    }

    /// Zwraca true, gdy to nowy rekord.
    public static bool Record(int level, int score, int stars)
    {
        bool best = score > BestScore[level];
        if (best) BestScore[level] = score;
        StarCount[level] = Mathf.Max(StarCount[level], stars);
        Unlocked = Mathf.Max(Unlocked, Mathf.Min(level + 2, Count));
        Save();
        return best;
    }
}

/// Wynik ostatniej lekcji, wypełniany przed zmianą fazy na Won/Caught/TimeUp.
public static class Results
{
    public static int Score, Stars, Puffs, BestCombo, RiskBonus, TimeBonus, Money;
    public static int Right, Peeks;   // egzamin: dobre odpowiedzi i zaglądania do telefonu
    public static bool NewBest;
}
