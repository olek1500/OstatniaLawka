using Godot;

namespace OstatniaLawka;

public enum Difficulty { Easy, Normal, Hard }

/// Tryb trudności. Wybiera się go w menu, zapisuje SaveData, działa od następnej lekcji.
/// Normalny to dokładnie liczby z Levels, dwa pozostałe tylko je przeskalowują.
public static class Mode
{
    public static Difficulty Now = Difficulty.Normal;

    public static readonly string[] Names = { "łatwy", "normalny", "trudny" };
    public static readonly string[] Notes =
    {
        "Prowadzący pisze dłużej, podejrzenia rosną wolniej. Punkty\u00a0x0,8.",
        "Tak, jak to było pomyślane.",
        "Odwraca się częściej i szybciej, podejrzenia rosną mocniej. Punkty\u00a0x1,5.",
    };
    public static string Name => Names[(int)Now];
    public static string Note => Notes[(int)Now];

    static float Pick(float easy, float normal, float hard) => Now switch { Difficulty.Easy => easy, Difficulty.Hard => hard, _ => normal };

    public static float Score => Pick(0.8f, 1f, 1.5f);          // mnożnik punktów na koniec lekcji (a przez nie i kasy)
    public static float Load => Pick(0.8f, 1f, 1.25f);          // egzamin: jak długo przychodzi odpowiedź
    public static float Flight => Pick(1.2f, 1f, 0.88f);        // WF: jak długo leci strzał
    public static float High => Pick(0.12f, 0.28f, 0.42f);      // WF: część strzałów pod poprzeczkę, do których trzeba skoczyć

    public static int Books => Now switch { Difficulty.Easy => 5, Difficulty.Hard => 3, _ => 4 };   // biblioteka: ile książek do rzucania
    public static float Loud => Pick(0.8f, 1f, 1.15f);          // biblioteka: jak głośno słychać gracza
    public static int Cups => Now switch { Difficulty.Easy => 6, Difficulty.Hard => 8, _ => 7 };    // Wigilia: ile kubeczków trzeba nalać
    public static float Learn => Pick(0.65f, 1f, 1.2f);         // Automatyka: jak szybko prowadzący łapie rytm gracza
    public static float Sly => Pick(0.35f, 0.6f, 0.7f);         // hospitacja: jak często zerka akurat, gdy prowadzący wraca do tablicy
    public static float Nod => Pick(1.2f, 1f, 0.88f);           // hospitacja: jak długo ostrzega przed spojrzeniem

    /// Lekcja przeliczona na wybrany tryb. Zawsze od oryginału z Levels.All, więc podanie już przeliczonej niczego nie psuje.
    /// Sceny spoza planu zajęć (napisy, "pięć lat później") wracają bez zmian.
    public static LevelConfig Apply(LevelConfig c)
    {
        if (c.Online || c.Index < 0 || c.Index >= Levels.All.Length || Levels.All[c.Index].Subject != c.Subject) return c;
        var b = Levels.All[c.Index];
        if (Now == Difficulty.Normal) return b;
        float write = Pick(1.2f, 1f, 0.86f), scan = Pick(0.9f, 1f, 1.12f);
        return b with
        {
            GainPerPuff = b.GainPerPuff * Pick(1.1f, 1f, 1f),
            WriteMin = b.WriteMin * write, WriteMax = b.WriteMax * write,
            TellTime = b.TellTime * Pick(1.25f, 1f, 0.84f), TurnTime = b.TurnTime * Pick(1.1f, 1f, 0.92f),
            ScanMin = b.ScanMin * scan, ScanMax = b.ScanMax * scan,
            FakeChance = b.FakeChance * Pick(0.6f, 1f, 1.2f), WalkChance = b.WalkChance * Pick(0.7f, 1f, 1.2f),
            SuspicionMul = b.SuspicionMul * Pick(0.7f, 1f, 1.25f),
            SmokeDecayMul = b.SmokeDecayMul * Pick(1.2f, 1f, 0.92f),
        };
    }
}
