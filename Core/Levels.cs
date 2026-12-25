using Godot;

namespace OstatniaLawka;

public enum HairStyle { Bald, Side, Bun, Wild }

public sealed record TeacherLook(string Name, Color Jacket, Color Shirt, Color Trousers, Color Hair, HairStyle Style, bool Glasses, bool Moustache, bool Tie, bool Skirt);

public sealed record LevelConfig
{
    public int Index;
    public string Subject = "", Tagline = "";
    public float Duration = 90;                 // sekundy lekcji
    public float GainPerPuff = 0.2f;            // przyrost celu za pełny buch
    public float WriteMin = 5, WriteMax = 9;    // jak długo pisze, zanim się odwróci
    public float TellTime = 1f;                 // na tyle przed obrotem prowadzący przestaje pisać (znika ikona kredy na HUD-zie)
    public float TurnTime = 0.55f;
    public float ScanMin = 1.8f, ScanMax = 3f;
    public float FakeChance;                    // zatrzyma się i jednak pisze dalej
    public float WalkChance;                    // po skanie idzie przejściem między ławkami
    public float WalkSpeed = 1.3f;
    public float SuspicionMul = 1f;
    public float SmokeDecayMul = 1f;            // >1 = dym znika szybciej
    public bool Snitch;                         // kapuś aktywny
    public string Signature = "";               // zdarzenie, które wyróżnia tę lekcję: zawsze pierwsze i co drugie
    public (string Id, float Weight)[] Events = System.Array.Empty<(string, float)>();
    public TeacherLook Look = null!;
    public string[] Board = System.Array.Empty<string>();
    public string[] ScanLines = System.Array.Empty<string>();
    public string CaughtLine = "";
}

public static class Levels
{
    static Color C(string h) => new(h);

    public static readonly LevelConfig[] All =
    {
        new() { Index = 0, Subject = "Analiza matematyczna", Tagline = "Rozgrzewka. Pisze długo, odwraca się rzadko.",
            Duration = 80, GainPerPuff = 0.18f, WriteMin = 6, WriteMax = 9.5f, TellTime = 1.15f, TurnTime = 0.7f, ScanMin = 1.6f, ScanMax = 2.4f,
            SuspicionMul = 0.8f, SmokeDecayMul = 1.25f,
            Signature = "", Events = new[] { ("telefon", 1f), ("pytanie", 1f), ("spozniony", 1f), ("przeciag", 0.7f) },
            Look = new("dr Całka", C("6b5a45"), C("e9e2cf"), C("4a4038"), C("b9b3a6"), HairStyle.Side, true, false, true, false),
            Board = new[] { "∫ x·eˣ dx = ?", "u = x      dv = eˣ dx", "= x·eˣ − ∫ eˣ dx", "= eˣ(x − 1) + C" },
            ScanLines = new[] { "Pytania? Nie? To jedziemy dalej.", "To jest trywialne.", "Kto to policzy? Cisza..." },
            CaughtLine = "Pan w ostatniej ławce. Granica cierpliwości właśnie zbiegła do zera." },
        new() { Index = 1, Subject = "Mechanika", Tagline = "Slajdy po ciemku: dym świeci w snopie rzutnika.",
            Duration = 90, GainPerPuff = 0.165f, WriteMin = 5, WriteMax = 8, TellTime = 0.95f, TurnTime = 0.6f, ScanMin = 1.8f, ScanMax = 2.8f,
            FakeChance = 0.3f, SuspicionMul = 0.8f, SmokeDecayMul = 1.1f,
            Signature = "slajdy", Events = new[] { ("telefon", 1f), ("golab", 0.8f), ("odpowiedz", 0.8f), ("spozniony", 0.7f), ("pytanie", 0.7f) },
            Look = new("prof. Tensor", C("33475b"), C("d8dde2"), C("2a3440"), C("4a3527"), HairStyle.Bun, true, false, false, true),
            Board = new[] { "ΣF = m·a", "ΣM_O = J·ε", "m·ẍ + c·ẋ + k·x = F(t)", "ω₀ = √(k/m)" },
            ScanLines = new[] { "Siły wewnętrzne się znoszą. Rozmowy też.", "Proszę to zanotować.", "Widzę, że wszystko jasne." },
            CaughtLine = "Bilans masy się nie zgadza. Skąd ta chmura?" },
        new() { Index = 2, Subject = "Termodynamika", Tagline = "Na parapecie gotuje się czajnik. Na sali jest kapuś.",
            Duration = 105, GainPerPuff = 0.16f, WriteMin = 5f, WriteMax = 8f, TellTime = 0.95f, TurnTime = 0.55f, ScanMin = 1.8f, ScanMax = 3f,
            FakeChance = 0.2f, WalkChance = 0.3f, WalkSpeed = 1.25f, SuspicionMul = 0.85f, Snitch = true,
            Signature = "czajnik", Events = new[] { ("przeciag", 1f), ("kartkowka", 0.8f), ("radiowezel", 1f), ("odpowiedz", 0.8f), ("spozniony", 0.6f) },
            Look = new("dr inż. Entropia", C("7a3b34"), C("efe6d6"), C("3b3230"), C("8d2f1f"), HairStyle.Wild, false, false, false, false),
            Board = new[] { "dU = δQ − δW", "p·V = n·R·T", "η = 1 − T₂/T₁", "ΔS ≥ 0" },
            ScanLines = new[] { "Entropia rośnie. W ostatnim rzędzie szczególnie.", "Coś tu paruje.", "Układ izolowany, proszę państwa." },
            CaughtLine = "To nie jest para wodna. Znam się na parze." },
        new() { Index = 3, Subject = "Automatyka", Tagline = "Na suficie czujnik dymu. Regulator nie śpi.",
            Duration = 105, GainPerPuff = 0.15f, WriteMin = 4.3f, WriteMax = 7.2f, TellTime = 0.8f, TurnTime = 0.45f, ScanMin = 1.8f, ScanMax = 3.2f,
            FakeChance = 0.35f, WalkChance = 0.35f, WalkSpeed = 1.45f, SuspicionMul = 0.95f, SmokeDecayMul = 1f, Snitch = true,
            Signature = "czujnik", Events = new[] { ("prad", 1f), ("telefon", 0.8f), ("radiowezel", 0.8f), ("odpowiedz", 0.8f), ("golab", 0.6f) },
            Look = new("dr hab. Sprzężenie", C("2f5d50"), C("dfe7df"), C("26332e"), C("1f1a17"), HairStyle.Side, true, true, true, false),
            Board = new[] { "G(s) = k / (T·s + 1)", "u = Kp·e + Ki·∫e dt + Kd·ė", "1 + G(s)·H(s) = 0", "Re(s) < 0  ⇒  stabilny" },
            ScanLines = new[] { "Mam tu dodatnie sprzężenie z tyłu sali.", "Uchyb ustalony: państwa uwaga.", "Regulator widzi wszystko." },
            CaughtLine = "Wykryto zakłócenie. Wyłączam obiekt." },
        new() { Index = 4, Subject = "Egzamin komisyjny", Tagline = "Odpytuje. Nie odpowiadaj z dymem w płucach.",
            Duration = 110, GainPerPuff = 0.14f, WriteMin = 3.6f, WriteMax = 6.2f, TellTime = 0.65f, TurnTime = 0.4f, ScanMin = 2f, ScanMax = 3.6f,
            FakeChance = 0.4f, WalkChance = 0.45f, WalkSpeed = 1.6f, SuspicionMul = 1.05f, SmokeDecayMul = 0.95f, Snitch = true,
            Signature = "odpowiedz", Events = new[] { ("kartkowka", 1f), ("prad", 1f), ("czujnik", 0.8f), ("golab", 0.8f), ("pytanie", 0.8f) },
            Look = new("prof. Komisja", C("1d1c22"), C("f4f1ea"), C("17161b"), C("d9d6cf"), HairStyle.Bald, true, true, true, false),
            Board = new[] { "Egzamin: 3 pytania", "1. Wszystko", "2. Wszystko, ale dokładniej", "3. Uzasadnij odpowiedź" },
            ScanLines = new[] { "Ręce na ławki.", "Słyszę, jak pan oddycha.", "Czas płynie. Ja mam go dużo." },
            CaughtLine = "Widzimy się we wrześniu." },
    };

    /// Pięć lat później: przy tablicy stoi gracz.
    public static readonly LevelConfig Epilogue = new()
    {
        Index = 0, Subject = "Podstawy robotyki", Tagline = "Teraz Ty stoisz przy tablicy.", Duration = 80, GainPerPuff = 0.25f,
        Look = All[4].Look with { Name = "Ty" },
        Board = new[] { "robot = czujniki + napęd + głowa", "e(t) = r(t) − y(t)", "u = Kp·e + Ki·∫e dt + Kd·ė", "Zadanie domowe: nie dymić" },
    };

    static LevelConfig Page(string title, params string[] lines) => new() { Index = 0, Subject = title, Look = All[4].Look, Board = lines };
    public static readonly LevelConfig[] Credits =
    {
        Page("Ostatnia Ławka", "pomysł: Olek", "kod: Claude i rój agentów", "dźwięk: sam wzór, zero plików", "kreda: na życzenie bez dźwięku"),
        Page("Wystąpili", "dr Całka i prof. Tensor", "dr inż. Entropia, dr hab. Sprzężenie", "prof. Komisja, pani Krysia z kotem", "oraz gołąb jako on sam"),
        Page("Podziękowania", "śpiochowi, że się nie obudził", "kapusiowi, że w końcu zdał", "czujnikowi dymu za cierpliwość", "Tobie, że dosiedziałeś do dzwonka"),
    };
}
