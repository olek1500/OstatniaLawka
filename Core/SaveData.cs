using Godot;

namespace OstatniaLawka;

/// Postęp i ustawienia w user://zapis.cfg
public static class SaveData
{
    const string Path = "user://zapis.cfg";
    public const int StartMoney = 40;
    const int Count = 7, Version = 3;   // wersja 2: doszedł WF jako trzecia lekcja; wersja 3: przed WF doszła biblioteka
    static readonly int[] BestScore = new int[Count];
    static readonly int[] StarCount = new int[Count];

    public static int Unlocked = 1;
    public static float Volume = 0.8f;
    public static float Sensitivity = 0.12f;
    public static bool Fullscreen;
    public static int Endings;     // bity wg EndingKind
    const int EndingBits = 1 << (int)EndingKind.Zastepstwo | 1 << (int)EndingKind.Rzucilem | 1 << (int)EndingKind.Piwo;
    public static int EndingsSeen => System.Numerics.BitOperations.PopCount((uint)Endings);
    public const int EndingsAll = 3;
    public static bool Seen(EndingKind e) => (Endings & (1 << (int)e)) != 0;
    /// Tryb testowy nie dotyka zapisu gracza.
    public static bool ReadOnly;

    public static int Best(int level) => BestScore[level];
    public static int Stars(int level) => StarCount[level];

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
    }

    /// Stary zapis sprzed dodania lekcji nr at: wyniki późniejszych przesuwają się o jedną, a nowa jest odblokowana, jeśli gracz był już dalej.
    static void InsertLesson(int at)
    {
        for (int i = Count - 1; i > at; i--) { BestScore[i] = BestScore[i - 1]; StarCount[i] = StarCount[i - 1]; }
        BestScore[at] = StarCount[at] = 0;
        if (Unlocked > at) Unlocked = Mathf.Min(Count, Unlocked + 1);
    }

    public static void Save()
    {
        if (ReadOnly) return;
        var f = new ConfigFile();
        f.SetValue("gra", "wersja", Version);
        f.SetValue("gra", "odblokowane", Unlocked);
        f.SetValue("gra", "zakonczenia", Endings);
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
        var e = f.Save(Path);
        if (e != Error.Ok) GD.PushWarning($"Nie zapisano postępu: {e}");
    }

    /// Zaczyna od zera: zajęcia, rekordy, gwiazdki, zakończenia, kasa i plecak. Ustawienia i tryb trudności zostają.
    /// Poprzedni zapis leży obok jako zapis_przed_resetem.cfg.
    public static void Wipe()
    {
        if (!ReadOnly && FileAccess.FileExists(Path)) DirAccess.CopyAbsolute(ProjectSettings.GlobalizePath(Path), ProjectSettings.GlobalizePath("user://zapis_przed_resetem.cfg"));
        Unlocked = 1;
        Endings = 0;
        System.Array.Clear(BestScore);
        System.Array.Clear(StarCount);
        Inventory.Money = StartMoney;
        foreach (var it in Inventory.Shop) Inventory.Set(it.Id, 0);
        Save();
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
