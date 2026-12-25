using Godot;

namespace OstatniaLawka;

/// Postęp i ustawienia w user://zapis.cfg
public static class SaveData
{
    const string Path = "user://zapis.cfg";
    static readonly int[] BestScore = new int[5];
    static readonly int[] StarCount = new int[5];

    public static int Unlocked = 1;
    public static float Volume = 0.8f;
    public static float Sensitivity = 0.12f;
    public static bool Fullscreen;
    public static int Endings;     // bity wg EndingKind
    public static int ExamFails;   // oblane egzaminy od ostatniego Września
    public static bool Seen(EndingKind e) => (Endings & (1 << (int)e)) != 0;
    /// Tryb testowy nie dotyka zapisu gracza.
    public static bool ReadOnly;

    public static int Best(int level) => BestScore[level];
    public static int Stars(int level) => StarCount[level];

    public static void Load()
    {
        var f = new ConfigFile();
        if (f.Load(Path) != Error.Ok) { Inventory.Money = 40; return; }
        Unlocked = Mathf.Clamp(f.GetValue("gra", "odblokowane", 1).AsInt32(), 1, 5);
        Endings = f.GetValue("gra", "zakonczenia", 0).AsInt32() & 7;
        ExamFails = Mathf.Clamp(f.GetValue("gra", "oblane", 0).AsInt32(), 0, 3);
        Volume = Mathf.Clamp(f.GetValue("ustawienia", "glosnosc", 0.8f).AsSingle(), 0f, 1f);
        Sensitivity = Mathf.Clamp(f.GetValue("ustawienia", "czulosc", 0.12f).AsSingle(), 0.03f, 0.3f);
        Fullscreen = f.GetValue("ustawienia", "pelny_ekran", false).AsBool();
        Inventory.Money = Mathf.Clamp(f.GetValue("sklepik", "kasa", 40).AsInt32(), 0, 9999);
        foreach (var it in Inventory.Shop)
            Inventory.Set(it.Id, Mathf.Clamp(f.GetValue("sklepik", it.Id.ToString(), 0).AsInt32(), 0, it.Max));
        for (int i = 0; i < 5; i++)
        {
            BestScore[i] = f.GetValue("wyniki", $"rekord{i}", 0).AsInt32();
            StarCount[i] = Mathf.Clamp(f.GetValue("wyniki", $"gwiazdki{i}", 0).AsInt32(), 0, 3);
        }
    }

    public static void Save()
    {
        if (ReadOnly) return;
        var f = new ConfigFile();
        f.SetValue("gra", "odblokowane", Unlocked);
        f.SetValue("gra", "zakonczenia", Endings);
        f.SetValue("gra", "oblane", ExamFails);
        f.SetValue("ustawienia", "glosnosc", Volume);
        f.SetValue("ustawienia", "czulosc", Sensitivity);
        f.SetValue("ustawienia", "pelny_ekran", Fullscreen);
        f.SetValue("sklepik", "kasa", Inventory.Money);
        foreach (var it in Inventory.Shop) f.SetValue("sklepik", it.Id.ToString(), Inventory.Has(it.Id));
        for (int i = 0; i < 5; i++)
        {
            f.SetValue("wyniki", $"rekord{i}", BestScore[i]);
            f.SetValue("wyniki", $"gwiazdki{i}", StarCount[i]);
        }
        var e = f.Save(Path);
        if (e != Error.Ok) GD.PushWarning($"Nie zapisano postępu: {e}");
    }

    /// Zwraca true, gdy to nowy rekord.
    public static bool Record(int level, int score, int stars)
    {
        bool best = score > BestScore[level];
        if (best) BestScore[level] = score;
        StarCount[level] = Mathf.Max(StarCount[level], stars);
        Unlocked = Mathf.Max(Unlocked, Mathf.Min(level + 2, 5));
        Save();
        return best;
    }
}

/// Wynik ostatniej lekcji, wypełniany przed zmianą fazy na Won/Caught/TimeUp.
public static class Results
{
    public static int Score, Stars, Puffs, BestCombo, RiskBonus, TimeBonus, Money;
    public static bool NewBest;
}
