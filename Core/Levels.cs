using Godot;

namespace OstatniaLawka;

public enum HairStyle { Bald, Side, Bun, Wild }

public sealed record TeacherLook(string Name, Color Jacket, Color Shirt, Color Trousers, Color Hair, HairStyle Style, bool Glasses, bool Moustache, bool Tie, bool Skirt);

public sealed record LevelConfig
{
    public int Index;                           // kolejność lekcji, od 0
    public int Set;                             // wystrój sali, głos i pula pytań, 0..4
    public Place Where;                         // sala, boisko, czytelnia albo Wigilia
    public bool Inspector;                      // po jednej trzeciej lekcji przychodzi hospitant
    public bool Online;                         // runda multiplayer: liczby podał OnlineRoom, tryb trudności ich nie rusza
    public bool Adaptive;                       // prowadzący uczy się rytmu gracza (Regulator)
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
    public float SmokeSeen = 1f;                // jak bardzo dym rzuca się w oczy; na mrozie każdemu leci para z ust
    public bool Snitch;                         // kapuś aktywny
    public bool Exam;                           // 10 pytań ABCD i telefon pod ławką zamiast vape'a
    public string Signature = "";               // zdarzenie, które wyróżnia tę lekcję: zawsze pierwsze i co drugie
    public (string Id, float Weight)[] Events = System.Array.Empty<(string, float)>();
    public TeacherLook Look = null!;
    public string[] Board = System.Array.Empty<string>();
    public string[] ScanLines = System.Array.Empty<string>();
    public string Voice = "";                   // czyj głos w nagraniach (Voices)
    public string[] SuspectLines = System.Array.Empty<string>();  // zamiast ScanLines, gdy podejrzenia są już wysokie
    public (string Ask, string Reply)[] Talks = System.Array.Empty<(string, string)>();   // pytanie z sali i odpowiedź
    public (string Id, string Line)[] Says = System.Array.Empty<(string, string)>();       // własne kwestie na zdarzenia
    /// Co ten prowadzący mówi na zdarzenie id, a gdy nie ma nic swojego, to other.
    public string Say(string id, string other)
    {
        foreach (var s in Says) if (s.Id == id) return s.Line;
        return other;
    }
    public string[] CaughtLines = System.Array.Empty<string>();   // po jednej na wpadkę, na zmianę
}

public static class Levels
{
    static Color C(string h) => new(h);

    public static readonly LevelConfig[] All =
    {
        new() { Index = 0, Set = 0, Subject = "Analiza matematyczna", Tagline = "Rozgrzewka. Pisze długo, odwraca się rzadko.",
            Duration = 80, GainPerPuff = 0.18f, WriteMin = 6, WriteMax = 9.5f, TellTime = 1.15f, TurnTime = 0.7f, ScanMin = 1.6f, ScanMax = 2.4f,
            SuspicionMul = 0.8f, SmokeDecayMul = 1.25f,
            Signature = "", Events = new[] { ("telefon", 1f), ("pytanie", 1f), ("spozniony", 1f), ("przeciag", 0.7f) },
            Look = new("dr Całka", C("6b5a45"), C("e9e2cf"), C("4a4038"), C("b9b3a6"), HairStyle.Side, true, false, true, false),
            Board = new[] { "∫ x·eˣ dx = ?", "u = x      dv = eˣ dx", "= x·eˣ − ∫ eˣ dx", "= eˣ(x − 1) + C" },
            ScanLines = new[] { "Pytania? Nie? To jedziemy dalej.", "To jest trywialne.", "Kto to policzy? Cisza...",
                "Dowód pomijam. Państwo i tak by pominęli.", "Ktoś nadąża? Tak myślałem.", "To było w liceum. Podobno.",
                "Zostawiam jako ćwiczenie. Nikt nie zrobi.", "Stała C. Jedyna stała rzecz na tych studiach.", "Widzę las rąk. Wyciętych." },
            SuspectLines = new[] { "Czemu pan się uśmiecha do zeszytu?", "W ostatniej ławce coś dąży do nieskończoności.", "Kaszle pan. Oby nie na mój temat." },
            Talks = new[] { ("A czy to będzie na kolokwium?", "Teraz już tak."), ("Przepraszam, a skąd się wziął ten minus?", "Z życia, proszę pana."), ("Czy można to policzyć prościej?", "Można. Ale nie u mnie.") },
            Says = new[] { ("telefon", "Proszę odebrać. Może to rozum."), ("spozniony", "Zaczęliśmy kwadrans temu. Skończyliśmy też.") },
            Voice = "calka", CaughtLines = new[] { "Pan w ostatniej ławce. Granica cierpliwości właśnie zbiegła do zera.", "Całkuję fakty i wychodzi mi pan.", "Dowód zakończony. Pan też." } },
        new() { Index = 1, Set = 1, Subject = "Mechanika", Tagline = "Slajdy po ciemku: dym świeci w snopie rzutnika.",
            Duration = 90, GainPerPuff = 0.165f, WriteMin = 5, WriteMax = 8, TellTime = 0.95f, TurnTime = 0.6f, ScanMin = 1.8f, ScanMax = 2.8f,
            FakeChance = 0.3f, SuspicionMul = 0.8f, SmokeDecayMul = 1.1f,
            Signature = "slajdy", Events = new[] { ("telefon", 1f), ("golab", 0.8f), ("odpowiedz", 0.8f), ("spozniony", 0.7f), ("pytanie", 0.7f) },
            Look = new("prof. Tensor", C("33475b"), C("d8dde2"), C("2a3440"), C("4a3527"), HairStyle.Bun, true, false, false, true),
            Board = new[] { "ΣF = m·a", "ΣM_O = J·ε", "m·ẍ + c·ẋ + k·x = F(t)", "ω₀ = √(k/m)" },
            ScanLines = new[] { "Siły wewnętrzne się znoszą. Rozmowy też.", "Proszę to zanotować.", "Widzę, że wszystko jasne.",
                "Ciało w spoczynku. Trzeci rząd, o panu mówię.", "Tarcie pomijamy. Lenistwa nie.", "Proszę o strzałki przy wektorach. To nie ozdoba.",
                "Kto nie ma kalkulatora, ten ma problem.", "Mosty się walą od takich notatek.", "Moment. Siły razy ramię, nie przerwy." },
            SuspectLines = new[] { "Każda akcja ma reakcję. Moja będzie szybka.", "Tu jest jakaś siła, której nie narysowałam.", "Pan w ostatniej ławce jest podejrzanie statyczny." },
            Talks = new[] { ("A po co nam to w życiu?", "Żeby zdać u mnie."), ("Czy mogłaby pani powtórzyć?", "Mogłabym."), ("Ile osób zwykle nie zdaje?", "A ilu was jest?") },
            Says = new[] { ("telefon", "Czyj? Liczę do jednego."), ("spozniony", "Drzwi zamykają się o pełnej."), ("golab", "Lata, bo umie mechanikę.") },
            Voice = "tensor", CaughtLines = new[] { "Bilans masy się nie zgadza. Skąd ta chmura?", "Układ stracił równowagę. Indeks poproszę.", "Pan wychodzi. Ruchem jednostajnym." } },
        new() { Index = 2, Set = 1, Where = Place.Library, Subject = "Biblioteka", Tagline = "Tu słychać wszystko. Rzuć książką, to pójdzie sprawdzić.",
            Duration = 95, GainPerPuff = 0.15f, WriteMin = 4.8f, WriteMax = 7.8f, TellTime = 0.95f, TurnTime = 0.55f, ScanMin = 1.8f, ScanMax = 2.8f,
            FakeChance = 0.25f, WalkChance = 0.4f, WalkSpeed = 1.4f, SuspicionMul = 0.83f, SmokeDecayMul = 1.1f,
            Signature = "ksero", Events = new[] { ("obchod", 1f), ("telefon", 0.8f), ("przeciag", 0.7f), ("golab", 0.6f) },
            Look = new("mgr Szelest", C("b8862f"), C("efe6d2"), C("4c3a55"), C("b9b4ae"), HairStyle.Bun, true, false, false, true),
            ScanLines = new[] { "Kto szeleści?", "Kartki przewracamy bezgłośnie.", "Zaginął tom drugi. Wiem, że to ktoś z państwa.",
                "Tu się nie je. Widzę okruszki.", "Regulamin wisi. Nikt go nie czyta.", "Książki oddajemy w terminie. Był w marcu.",
                "Proszę nie zaginać rogów. To boli.", "Ołówek. W książce. Kto?", "Szeptem też proszę ciszej." },
            SuspectLines = new[] { "Ostatni stolik. Pan czyta do góry nogami.", "Książki nie parują. Sprawdzałam.", "Pan oddycha jak odkurzacz." },
            Says = new[] { ("telefon", "Telefon! W czytelni!"), ("golab", "Karty bibliotecznej to on nie ma."), ("przeciag", "Drzwi! Kartki mi fruwają!") },
            Voice = "szelest", CaughtLines = new[] { "Karta biblioteczna. Na stół. Już.", "Dożywotni zakaz wypożyczeń. I drzwi.", "Dym szkodzi książkom. Panu też zaraz." } },
        new() { Index = 3, Set = 1, Where = Place.Pitch, Subject = "Wychowanie fizyczne", Tagline = "Stoisz na bramce. Zaciągaj się, gdy piłka jest daleko.",
            Duration = 100, GainPerPuff = 0.125f, SuspicionMul = 0.945f, SmokeDecayMul = 1.6f, SmokeSeen = 0.68f,
            Look = new("mgr Gwizdek", C("c23b2e"), C("f2efe6"), C("1f2a44"), C("4a3527"), HairStyle.Side, false, true, false, false),
            ScanLines = new[] { "Bramkarz! Nie śpimy!", "Kolana wyżej!", "Co tam tak paruje?", "Gramy, nie dymimy!",
                "Biegamy! To nie wykład!", "Zwolnienie od mamy? Masz dwadzieścia dwa lata!", "Bramkarz, ręce z kieszeni!", "Za moich czasów graliśmy na żużlu!", "Podaj! Do swoich podaj!" },
            Voice = "gwizdek", CaughtLines = new[] { "Bramkarz do mnie! Karne kółka! Dziesięć!", "Płuca to ty masz do biegania!", "Dziesięć kółek! I to bez dymka!" } },
        new() { Index = 4, Set = 2, Subject = "Termodynamika", Tagline = "Na parapecie gotuje się czajnik. Na sali jest kapuś.",
            Duration = 105, GainPerPuff = 0.16f, WriteMin = 5f, WriteMax = 8f, TellTime = 0.95f, TurnTime = 0.55f, ScanMin = 1.8f, ScanMax = 3f,
            FakeChance = 0.2f, WalkChance = 0.3f, WalkSpeed = 1.25f, SuspicionMul = 0.85f, Snitch = true,
            Signature = "czajnik", Events = new[] { ("przeciag", 1f), ("kartkowka", 0.8f), ("radiowezel", 1f), ("odpowiedz", 0.8f), ("spozniony", 0.6f), ("pytanie", 0.6f) },
            Look = new("dr inż. Entropia", C("7a3b34"), C("efe6d6"), C("3b3230"), C("8d2f1f"), HairStyle.Wild, false, false, false, false),
            Board = new[] { "dU = δQ − δW", "p·V = n·R·T", "η = 1 − T₂/T₁", "ΔS ≥ 0" },
            ScanLines = new[] { "Entropia rośnie. W ostatnim rzędzie szczególnie.", "Coś tu paruje.", "Układ izolowany, proszę państwa.",
                "Gdzie ja miałem kredę? A, w ręce.", "O czym to ja... a, o cieple.", "Bałagan rośnie sam. Proszę zobaczyć moje biurko.",
                "To kolokwium było dziś? Czy w zeszłym roku?", "Herbata mi stygnie. To też jest materiał.", "Nie ma silnika idealnego. Ani studenta." },
            SuspectLines = new[] { "Czy to czajnik? Czajnik jest wyłączony.", "Mango? Kto tu ma mango?", "Dziwne. W tamtym rogu jest cieplej." },
            Talks = new[] { ("Panie doktorze, a gdzie jest slajd ósmy?", "A był siódmy?"), ("Czy to się zawsze zgadza?", "Na papierze tak."), ("Pan ma dwa różne buty.", "Układ niejednorodny. Dalej.") },
            Says = new[] { ("spozniony", "O, dzień dobry. To ja się spóźniłem?"), ("kartkowka", "Karteczki! Mam pytania... gdzieś.") },
            Voice = "entropia", CaughtLines = new[] { "To nie jest para wodna. Znam się na parze.", "Aha! Czyli to nie ja przypaliłem.", "Proces nieodwracalny, proszę pana." } },
        new() { Index = 5, Set = 3, Subject = "Automatyka", Tagline = "Na suficie czujnik dymu, a z tyłu siada hospitacja.", Inspector = true, Adaptive = true,
            Duration = 110, GainPerPuff = 0.165f, WriteMin = 5.4f, WriteMax = 8.4f, TellTime = 1f, TurnTime = 0.45f, ScanMin = 1.5f, ScanMax = 2.7f,
            FakeChance = 0.3f, WalkChance = 0.22f, WalkSpeed = 1.45f, Snitch = true,
            Signature = "czujnik", Events = new[] { ("prad", 1f), ("telefon", 0.8f), ("radiowezel", 0.8f), ("odpowiedz", 0.8f), ("golab", 0.6f), ("pytanie", 0.6f) },
            Look = new("dr hab. Sprzężenie", C("2f5d50"), C("dfe7df"), C("26332e"), C("1f1a17"), HairStyle.Side, true, true, true, false),
            Board = new[] { "G(s) = k / (T·s + 1)", "u = Kp·e + Ki·∫e dt + Kd·ė", "1 + G(s)·H(s) = 0", "Re(s) < 0  ⇒  stabilny" },
            ScanLines = new[] { "Mam tu dodatnie sprzężenie z tyłu sali.", "Uchyb ustalony: państwa uwaga.", "Regulator widzi wszystko.",
                "Sygnał wejściowy: wykład. Wyjściowy: brak.", "Wykryto ziewanie. Próg przekroczony.", "Opóźnienie sali: około czterech minut.",
                "Proszę o uwagę. Powtarzam: proszę o uwagę.", "Układ stabilny. Student nie.", "Resetuję cierpliwość. Zostały dwa resety." },
            SuspectLines = new[] { "Anomalia. Sektor: ostatnia ławka.", "Zwiększam częstotliwość próbkowania pana.", "Czujnik milczy. Ja nie." },
            Talks = new[] { ("Będzie przerwa?", "Przerwa nie jest zdefiniowana."), ("Mógłby pan mówić wolniej?", "Mógłbym. Dalej.") },
            Says = new[] { ("telefon", "Obcy sygnał. Proszę wyłączyć nadajnik."), ("prad", "Obiekt stracił zasilanie. Czekamy."), ("golab", "Obiekt latający. Zidentyfikowany.") },
            Voice = "sprzezenie", CaughtLines = new[] { "Wykryto zakłócenie. Wyłączam obiekt.", "Alarm potwierdzony. Proszę opuścić obiekt.", "Pętla zamknięta. Drzwi też zaraz będą." } },
        new() { Index = 6, Set = 4, Where = Place.Party, Subject = "Wigilia klasowa", Tagline = "Ławki złączone w jeden stół. Dolewaj z termosu i dymaj.",
            Duration = 115, GainPerPuff = 0.21f, WriteMin = 5.5f, WriteMax = 8.6f, TellTime = 0.95f, TurnTime = 0.5f, ScanMin = 1.6f, ScanMax = 2.7f,
            FakeChance = 0.25f, WalkChance = 0.6f, WalkSpeed = 1.3f, SuspicionMul = 1.05f, SmokeDecayMul = 1.1f,
            Signature = OstatniaLawka.Party.Id, Events = new[] { ("koleda", 1.3f), ("prad", 0.8f), ("golab", 0.7f), ("przeciag", 0.7f), ("radiowezel", 0.5f) },
            Look = new("dr Barszcz", C("7d2130"), C("f1ede2"), C("37322f"), C("6d665d"), HairStyle.Side, false, true, false, false),
            Board = new[] { "Wesołych Świąt!", "barszcz   uszka   pierniki", "sesja: 7 stycznia", "o sesji dziś nie mówimy" },
            ScanLines = new[] { "Jak miło. Wszyscy siedzą i nikt nie pisze.", "Kto przyniósł sałatkę? Proszę się nie przyznawać.", "Widzę kompot. Dużo kompotu.",
                "Proszę częstować się piernikiem. Jest z zeszłego roku.", "Karp przeprasza. Nie dojechał.", "Prezentów nie ma. Są zaliczenia. Też nie dla wszystkich.",
                "Rodzinna atmosfera. Ktoś już się obraził.", "Kolędy po dwudziestej. Teraz jest piętnasta." },
            SuspectLines = new[] { "Czemu ta herbata nie paruje, a pan tak?", "Bardzo wesoły ten kompot.", "Termos już trzeci raz pusty? Herbata wciąga." },
            Talks = new[] { ("Panie doktorze, a prezent dla roku?", "Kolokwium przełożone. Na wcześniej."), ("Pan też był kiedyś studentem?", "Podobno. Świadkowie nie żyją."),
                ("A co pan robi w święta?", "Sprawdzam państwa prace. Płaczę przy karpiu."), ("Dostaniemy dzień rektorski?", "Dostaną państwo opłatek."),
                ("Mogę mieć życzenie?", "Można. Trójka to też spełnienie marzeń."), ("Smakuje panu barszcz?", "Nazwisko zobowiązuje.") },
            Says = new[] { ("prad", "Nastrój. Mamy świeczki? Nie wolno nam mieć świeczek."), ("golab", "O, niespodziewany gość. Jest wolne krzesło."), (OstatniaLawka.Party.Id, "Jeszcze ostatnia ławka. Idę z opłatkiem.") },
            Voice = "barszcz", CaughtLines = new[] { "Herbatka z prądem? No to pan nas oświecił.", "Zwierzęta dziś mówią. Pan niech lepiej milczy.", "Miało być sianko pod obrusem. Nie dym." } },
        new() { Index = 7, Set = 4, Subject = "Egzamin komisyjny", Tagline = "Pusty test ABCD. Odpowiedzi są tylko w telefonie.", Exam = true,
            Duration = 110, GainPerPuff = 0.1f, WriteMin = 3f, WriteMax = 5.6f, TellTime = 0.5f, TurnTime = 0.36f, ScanMin = 1.8f, ScanMax = 3.2f,
            FakeChance = 0.35f, WalkChance = 0.4f, WalkSpeed = 1.5f, Snitch = true,
            Events = new[] { ("telefon", 1f), ("pytanie", 1f), ("kartkowka", 0.9f), ("prad", 0.8f), ("golab", 0.6f) },
            Look = new("prof. Komisja", C("1d1c22"), C("f4f1ea"), C("17161b"), C("d9d6cf"), HairStyle.Bald, true, true, true, false),
            Board = new[] { "Egzamin: 10 pytań", "A, B, C albo D", "zdaje się od 6", "telefony wyłączone" },
            ScanLines = new[] { "Ręce na ławki.", "Telefony też na ławki.", "Czas płynie. Ja mam go dużo.",
                "Proszę się nie śpieszyć. Wrzesień jest długi.", "Długopis panu drży. Słusznie.", "Widzę państwa. Wszystkich.",
                "Ściągał tu kiedyś jeden. Jeden.", "Odpowiedź E nie istnieje. Ktoś ją zaznaczył." },
            SuspectLines = new[] { "Pan patrzy pod ławkę. Tam nie ma odpowiedzi.", "Proszę oddychać normalnie.", "Znam ten zapach. Rocznik 1998." },
            Talks = new[] { ("A jeśli dwie odpowiedzi są dobre?", "To jedna jest dobra, a druga pana."), ("Mogę wyjść do toalety?", "Może pan. Bez arkusza i bez powrotu.") },
            Says = new[] { ("telefon", "Miały być wyłączone. Czekam."), ("prad", "Piszemy dalej. Czas też nie zgasł."), ("golab", "On przynajmniej nie ściąga."), ("kartkowka", "Przejdę się. Proszę sobie nie przeszkadzać.") },
            Voice = "komisja", CaughtLines = new[] { "Arkusz poproszę. I to spod ławki też.", "Pan już skończył. Tylko jeszcze o tym nie wie.", "Zobaczymy się. Niestety dla pana." } },
    };

    public static readonly int FirstSnitch = System.Array.FindIndex(All, lesson => lesson.Snitch);
    public static LevelConfig Party => System.Array.Find(All, l => l.Where == Place.Party)!;

    /// Pięć lat później: przy tablicy stoi gracz (scena końcowa).
    public static readonly LevelConfig Later = new()
    {
        Subject = "Podstawy robotyki", Look = All[^1].Look with { Name = "Ty" },
        Board = new[] { "robot = czujniki + napęd + głowa", "e(t) = r(t) − y(t)", "u = Kp·e + Ki·∫e dt + Kd·ė", "Zadanie domowe: nie dymić" },
    };

    static LevelConfig Page(string title, params string[] lines) => new() { Index = 0, Subject = title, Look = All[^1].Look, Board = lines };
    public static readonly LevelConfig[] Credits =
    {
        Page("Ostatnia Ławka", "pomysł: Olek", "kod: Claude i rój agentów", "dźwięk: Antoni, freesound i wzory", "kreda: na życzenie bez dźwięku"),
        Page("Wystąpili", "dr Całka i prof. Tensor", "dr inż. Entropia, dr hab. Sprzężenie", "dr Barszcz, prof. Komisja, pani Krysia z kotem", "oraz gołąb jako on sam"),
        Page("Nagrania z freesound.org", "kaszel: joedeshon (CC BY 4.0)", "awaria prądu: TheBuilder15 (CC BY 4.0)", "drzwi: PNMCarrieRailfan (CC BY-NC 4.0)", "przycięte i wyrównane, reszta to CC0"),
        Page("Podziękowania", "śpiochowi, że się nie obudził", "kapusiowi, że w końcu zdał", "czujnikowi dymu za cierpliwość", "Tobie, że dosiedziałeś do dzwonka"),
    };
}
