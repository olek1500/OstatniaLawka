using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace OstatniaLawka;

/// Tryb testowy, tylko z linii poleceń:
///   godot --path . -- --shots=KATALOG            zrzuty kluczowych scen
///   godot --headless --path . -- --bot=200       bot rozgrywa po 200 lekcji na poziom i drukuje statystyki
public sealed partial class Dev
{
    readonly Game _g;
    readonly string? _shots;
    readonly int _bot;
    public int Seed = 7;
    bool _final;   // --final przechodzi wszystkie zakończenia bez okna
    int _just = -1; // --lekcja=3 sprawdza botem tylko trzecią lekcję
    string? _only; // --only=14,15 robi tylko zrzuty o tych początkach nazw
    int _settle = 45; // --klatki=12 skraca czekanie przed zrzutem (szybki podgląd na słabym komputerze)

    Dev(Game g, string? shots, int bot) { _g = g; _shots = shots; _bot = bot; }

    public static Dev? FromArgs(Game g)
    {
        string? shots = null, only = null; int bot = 0, lv = -1, settle = 45; bool final = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--shots=")) shots = a[8..];
            if (a.StartsWith("--only=")) only = a[7..];
            if (a == "--final") final = true;
            if (a.StartsWith("--dzwieki=")) SoundDump.Write(a[10..]);
            if (a.StartsWith("--klatki=")) settle = int.Parse(a[9..], CultureInfo.InvariantCulture);
            if (a == "--rytm=0") Bot.Mix = false;
            if (a.StartsWith("--poziom=")) Mode.Now = (Difficulty)Mathf.Clamp(int.Parse(a[9..], CultureInfo.InvariantCulture), 0, 2);
            if (a.StartsWith("--lekcja=")) lv = int.Parse(a[9..], CultureInfo.InvariantCulture) - 1;
            if (a.StartsWith("--bot=")) bot = int.Parse(a[6..], CultureInfo.InvariantCulture);
        }
        return shots == null && bot == 0 && !final ? null : new Dev(g, shots, bot) { _only = only, _final = final, _settle = settle, _just = lv, _lv = Math.Max(0, lv) };
    }

    public void Start()
    {
        _g.GetViewport().GuiDisableInput = true; // klawisze człowieka nie mieszają w teście
        if (_shots != null) BuildShots();
    }

    public void Frame(float dt)
    {
        if (_final) { RunSave(); RunExam(); RunParty(); RunTerm(); RunFinales(); RunGufer(); RunArrival(); RunFieldSmoke(); _g.GetTree().Quit(); _final = false; return; }
        if (_shots != null) ShotFrame();
        else if (_bot > 0) BotFrame();
    }

    // ---------- zrzuty ----------
    readonly List<(string name, Action setup, float simulate)> _list = new();
    int _i = -1, _wait;

    void Sim(float seconds) { for (float t = 0; t < seconds; t += 1f / 60f) _g.Step(1f / 60f); }
    static void Keys(bool inhale = false, bool exhale = false, bool duck = false, bool fan = false, bool phone = false, float move = 0f)
    { G.In.Inhale = inhale; G.In.Exhale = exhale; G.In.Duck = duck; G.In.Fan = fan; G.In.Look = Vector2.Zero; G.In.WindowPressed = false; G.In.Tube = false; G.In.PouchPressed = false; G.In.Answer = G.In.Mark = 0; G.In.JumpPressed = false; G.In.Phone = phone; G.In.Move = move; }

    void Play(int level) { Keys(); Mode.Now = Difficulty.Normal; _g.StartLevel(level); Sim(3f); _g.SetPhase(GamePhase.Playing); Sim(0.5f); }

    /// Numery lekcji w testach: 0 Analiza, 1 Mechanika, 2 Biblioteka, 3 WF, 4 Termodynamika, 5 Automatyka, 6 Wigilia, 7 Egzamin.
    const int Lib = 2, Wf = 3, Auto = 5, Xmas = 6, Last = 7;

    // WF online: mierzymy tempo zaniku masy dymu. Widoczność chmury (tanh)
    // nie jest proporcjonalna do masy, więc próg 50% po sekundzie był mylący.
    static void RunFieldSmoke()
    {
        foreach (var seats in new[] { new[] { 0, 1 }, new[] { 1, 3 } })
        foreach (int seat in seats)
        {
            (float mass, float cloud) Smoke(bool fan)
            {
                var match = new LessonMatch();
                foreach (int i in seats) match.Class[i].Peer = i + 2;
                match.SetLesson(Wf, true);
                match.Start();
                var pupil = match.Class[seat];
                pupil.High = 1f;
                match.FieldFeed(seat, new ClassPad { Flags = fan ? LessonMatch.Fanning : (byte)0 });
                for (int frame = 0; frame < 60; frame++) match.Step(1f / 60f);
                return (pupil.High, pupil.Cloud);
            }

            var still = Smoke(false);
            var waved = Smoke(true);
            float ratio = MathF.Log(waved.mass) / MathF.Log(still.mass);
            bool ok = still.mass < 1f && waved.mass > 0f && waved.cloud < still.cloud && MathF.Abs(ratio - 3f) < 0.01f;
            GD.Print($"{(ok ? "OK  " : "BLAD")} WF online: bramka {(seat == seats[0] ? 1 : 2)}, miejsce {seat + 1}, tempo rozwiewania dymu x{ratio:0.00}");
        }
    }

    // ---------- egzamin ----------
    /// Trzyma telefon, aż przyjdzie odpowiedź na bieżące pytanie.
    void Peek()
    {
        Keys(phone: true);
        for (int f = 0; f < 600 && !G.X.Known && G.S.Phase == GamePhase.Playing; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); }
        Keys();
    }

    /// Zaznacza odpowiedź i czeka, aż krzyżyk stanie.
    void Mark(bool good)
    {
        int at = G.X.At, right = G.X.Now;
        G.In.Mark = good ? right : right % 4 + 1;
        for (int f = 0; f < 240 && G.X.At == at && G.S.Phase == GamePhase.Playing; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); G.In.Mark = 0; }
    }

    /// Cały egzamin: right dobrych, reszta źle, z telefonem albo bez, tylko pierwsze count pytań.
    void Exam(int right, bool phone, int count = ExamState.Count, bool smoke = false)
    {
        Play(Last);
        if (smoke) G.X.Smoked = true;
        for (int i = 0; i < count && G.S.Phase == GamePhase.Playing; i++)
        {
            if (phone) Peek();
            Mark(i < right);
        }
    }

    /// Przelatuje n pytań na dobrze i czeka, aż prowadzący wróci do tablicy.
    void Exams(int n)
    {
        for (int i = 0; i < n; i++) { Peek(); Mark(true); }
        for (int f = 0; f < 1200 && (G.S.Teacher != TeacherState.Writing || G.S.SnitchWatching); f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); }
    }

    /// Mecz bez podejrzeń aż do podanej fazy; save = bramkarz naprawdę broni.
    void Until(PitchPhase p, bool save = false)
    {
        for (int f = 0; f < 60 * 120 && G.B.Phase != p; f++)
        {
            G.S.Suspicion = 0f;
            float to = G.B.Phase == PitchPhase.Shot ? G.B.Target.X : 0f;
            Keys(move: save || p != PitchPhase.Goal ? Mathf.Clamp((to - G.S.KeeperX) * 6f, -1f, 1f) : to > 0f ? -1f : 1f);
            G.In.JumpPressed = save && G.B.NeedsJump && G.B.Left < 0.36f;
            _g.Step(1f / 60f);
        }
        Keys();
    }

    /// Automatyka od wejścia hospitacji, aż hospitant dojdzie do podanego kroku.
    void Visit(InspectStep step)
    {
        Play(Auto);
        G.S.TimeLeft = Inspection.Arrive * G.Level.Duration + 0.1f;
        for (int f = 0; f < 60 * 60 && (G.H.Step != step || step == InspectStep.Tell && G.H.Feint); f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); }
    }

    /// Czeka na początek następnego pisania (zmyłka go nie kończy). Bez podejrzeń i końca czasu.
    void Fresh()
    {
        bool left = false;
        for (int f = 0; f < 60 * 60 && !(left && G.S.Teacher == TeacherState.Writing); f++) { left |= G.S.Teacher is not (TeacherState.Writing or TeacherState.Pausing); Calm(); }
    }

    void Calm() { G.S.Suspicion = G.S.Goal = 0f; G.S.GoalReached = false; G.S.TimeLeft = 100f; _g.Step(1f / 60f); }

    /// Zaciąga się na początku tylu pisań z rzędu, a potem spokojnie wypuszcza.
    void Learn(int n)
    {
        for (int i = 0; i < n; i++)
        {
            Fresh();
            Keys(inhale: true); for (int f = 0; f < 110; f++) Calm();
            Keys(exhale: true); for (int f = 0; f < 240 && G.S.Lung > 0.01f; f++) Calm();
            Keys();
        }
    }

    /// Czytelnia: czeka, aż bibliotekarka zajmie się tym, czym trzeba; sama z siebie albo od razu.
    void Busy(LibTask t)
    {
        if (t == LibTask.Look) _g.Desk.DebugForce(t);
        for (int f = 0; f < 60 * 40 && G.L.Task != t; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); }
    }

    /// Bierze książkę z regalika i rzuca tam, gdzie patrzy.
    void Toss()
    {
        G.In.Tube = true; Sim(0.8f);
        Keys(); _g.Step(1f / 60f);
    }

    /// Obraca głowę gracza o tyle stopni w prawo od tablicy.
    void Aim(float yaw)
    {
        G.In.Look = new Vector2(yaw / _g.Player.MouseSensitivity, 0f);
        _g.Step(1f / 60f);
        Keys();
    }

    /// Zasady egzaminu i to, dokąd z niego się trafia.
    void RunExam()
    {
        void Check(string what, bool ok) => GD.Print($"{(ok ? "OK  " : "BLAD")} {what} (faza={G.S.Phase}, dobrych={G.X.Right}, pytanie={G.X.At}, {G.S.CaughtReason}{G.F.Big})");
        SaveData.Endings = 0;

        Play(Last);
        Check("egzamin wlaczony, klucz ma 10 liter A-D", G.X.On && Array.TrueForAll(G.X.Key, k => k is >= 1 and <= 4));
        Keys(phone: true); Sim(0.5f);
        Check("spacja wyjmuje telefon, vape zostaje schowany", G.S.PhoneRaise > 0.99f && G.S.VapeRaise == 0f);
        G.S.Suspicion = 0f; Keys(inhale: true); Sim(1.2f);
        Check("LPM to wdech takze na egzaminie", G.S.VapeRaise > 0.99f && G.S.Lung > 0.2f && G.S.PhoneRaise == 0f && G.X.Smoked);
        G.S.Suspicion = 0f; Keys(exhale: true); Sim(1.2f);
        Check($"po buchu jest skupienie ({G.X.Focus:0} s), cel sie nie zmienia", G.X.Focus > 3f && G.S.Goal == 0f && G.S.Puffs == 1);
        Play(Last); Peek(); Keys(phone: true); G.In.Mark = 2; Sim(0.02f); G.In.Mark = 0; Sim(1.5f);
        Check("z telefonem w rece krzyzyk czeka", G.X.Pending == 2 && G.X.At == 0 && G.X.Writing == 0f);
        Keys(); Sim(1.2f);
        Check("po schowaniu krzyzyk stoi i jest nastepne pytanie", G.X.At == 1 && G.X.Marks[0] == 2 && G.X.Load == 0f);

        Exam(10, true); Sim(0.1f); Check("10 z 10 bez bucha za pierwszym razem -> zwykly wynik i wybor", G.S.Phase == GamePhase.Won); _g.ToMenu();
        SaveData.Endings = 1 << (int)EndingKind.Piwo;
        Exam(10, true); Sim(0.1f); Check("10 z 10 bez bucha po innym zakonczeniu -> Rzucilem", G.S.Phase == GamePhase.Ending && G.F.Big == "Egzamin zdany"); _g.ToMenu();
        SaveData.Endings = 0;
        Exam(10, true, smoke: true); Check($"10 z 10 z buchem -> zdane na {Results.Stars} gwiazdki", G.S.Phase == GamePhase.Won && Results.Stars == 3);
        Bus.RaiseUiNext(); Sim(0.1f); Check("potem scena z wyborem", G.S.Phase == GamePhase.Ending && _g.Finale.Cam.Current); _g.ToMenu();
        Exam(6, true); Check($"6 z 10 -> {Results.Stars} gwiazdka", G.S.Phase == GamePhase.Won && Results.Stars == 1);
        Exam(5, true); Check("5 z 10 -> oblany", G.S.Phase == GamePhase.TimeUp);
        Bus.RaiseUiRestart(); Check("powtorka po oblaniu to zwykly egzamin", G.S.Phase == GamePhase.Intro && G.X.On);
        Exam(6, true, 6); G.S.TimeLeft = 0.05f; Sim(0.2f); Check("dzwonek przy 6 dobrych -> zdane", G.S.Phase == GamePhase.Won);
        Exam(4, true, 4); G.S.TimeLeft = 0.05f; Sim(0.2f); Check("dzwonek przy 4 dobrych -> oblany", G.S.Phase == GamePhase.TimeUp);
        Play(Last); Keys(phone: true); Sim(0.5f); G.S.Suspicion = 0.999f; _g.Teacher.DebugForce(TeacherState.Scanning); Sim(1.2f);
        Check("przylapany z telefonem", G.S.Phase == GamePhase.Caught && G.S.CaughtReason.Contains("elefon")); _g.ToMenu();
        Play(1); Keys(inhale: true); Sim(1f); Check("na zwyklej lekcji spacja nie jest telefonem", !G.X.On && G.S.VapeRaise > 0.9f && G.S.PhoneRaise == 0f); _g.ToMenu();

        // WF
        Play(Wf);
        Check("WF: boisko zamiast sali", G.B.On && !_g.Room.Visible && !_g.Students.Visible && !_g.Teacher.Visible && G.B.Phase == PitchPhase.Far);
        Keys(move: 1f); Sim(2f); float kx = G.S.KeeperX; Keys(move: -1f); Sim(2f);
        Check($"WF: bramkarz chodzi po linii ({kx:0.0} .. {G.S.KeeperX:0.0})", kx > 1.9f && G.S.KeeperX < -1.9f);
        int saves = 0, goals = 0, misses = 0, jumps = 0, ours = 0; bool watched = false; Keys();
        for (int f = 0; f < 60 * 400 && G.S.Phase == GamePhase.Playing; f++)
        {
            G.S.TimeLeft = 50f; G.S.Suspicion = 0f;
            var was = G.B.Phase;
            float to = G.B.Phase == PitchPhase.Shot ? G.B.Target.X : 0f;
            Keys(move: Mathf.Clamp((to - G.S.KeeperX) * 6f, -1f, 1f));
            if (G.B.NeedsJump && G.B.Left < 0.36f) { if (!G.S.KeeperJump) jumps++; G.In.JumpPressed = true; }
            _g.Step(1f / 60f);
            if (was == G.B.Phase) continue;
            if (G.B.Phase == PitchPhase.Saved) saves++; else if (G.B.Phase == PitchPhase.Goal) goals++; else if (G.B.Phase == PitchPhase.Miss) misses++;
            else if (G.B.Phase == PitchPhase.OurRun) ours++;      // na starcie trener może jeszcze kończyć zerknięcie, liczy się reszta akcji
            if (was == PitchPhase.OurRun) watched |= G.S.Watch > 0.05f;
        }
        Check($"WF: w 400 s obrony={saves} (skoki {jumps}) gole={goals} obok={misses}", saves > 12 && goals < 4 && misses > 0 && jumps > 3);
        Check($"WF: nasi atakowali {ours} razy i strzelili {G.B.Scored}, nikt wtedy nie patrzy na bramke", ours >= 4 && G.B.Scored > 0 && G.B.Scored < ours && !watched);
        Play(Wf); Keys(move: 1f); G.In.JumpPressed = true; _g.Step(1f / 60f); Keys(); Sim(0.3f);
        Check($"WF: skok w prawo siega do {G.S.KeeperX + G.S.KeeperRight:0.0} m, wdech zablokowany", G.S.KeeperJump && G.S.KeeperX + G.S.KeeperRight > 2f && G.S.KeeperTop > 2f);
        Keys(inhale: true); Sim(0.3f); bool noVape = G.S.VapeRaise < 0.01f; Sim(1.5f);
        Check("WF: po skoku wstaje i znowu moze wziac vape'a", noVape && !G.S.KeeperJump && G.S.VapeRaise > 0.9f && G.S.KeeperX > 0.9f);
        Play(Wf); Keys(inhale: true); Sim(0.8f); Check("WF: vape dziala", G.S.VapeRaise > 0.99f && G.S.Lung > 0.1f);
        // machanie rękami: dym schodzi szybciej, ale strzału się wtedy nie złapie, a skok przerywa machanie
        var stream = G.Rng; G.Rng = new Random(81);      // własne ziarno, żeby nie przestawiać losów testom niżej
        float Clear(bool wave)
        {
            float sum = 0f;
            for (int n = 0; n < 5; n++)
            {
                Play(Wf); Keys(); Bus.RaiseSmoke(1f, G.S.MouthPos, G.S.CameraForward, false); Sim(0.3f);
                int f = 0;
                while (G.S.Smoke > 0.25f && f++ < 60 * 12) { G.S.Suspicion = 0f; Keys(fan: wave); _g.Step(1f / 60f); }
                sum += f / 60f;
            }
            return sum / 5f;
        }
        float slow = Clear(false), quick = Clear(true);
        Check($"WF: dym schodzi w {slow:0.0} s, z machaniem w {quick:0.0} s", quick < 0.62f * slow && quick > 0.5f);
        Play(Wf); Keys(fan: true); Sim(0.3f); bool waves = G.S.Fanning; G.In.Inhale = true; Sim(0.5f); waves &= G.S.VapeRaise < 0.01f;
        Keys(fan: true); G.In.JumpPressed = true; _g.Step(1f / 60f); Keys(fan: true); Sim(0.2f); Check("WF: machanie zajmuje rece, a skok je przerywa", waves && G.S.KeeperJump && !G.S.Fanning);
        Play(Wf); int shots = 0, let = 0;
        for (int f = 0; f < 60 * 300 && shots < 5; f++)
        {
            G.S.TimeLeft = 50f; G.S.Suspicion = 0f; var was = G.B.Phase;
            Keys(fan: true, move: Mathf.Clamp(((was == PitchPhase.Shot ? G.B.Target.X : 0f) - G.S.KeeperX) * 6f, -1f, 1f)); _g.Step(1f / 60f);
            if (was == PitchPhase.Shot && G.B.Phase != PitchPhase.Shot && G.B.Phase != PitchPhase.Miss) { shots++; if (G.B.Phase == PitchPhase.Goal) let++; }
        }
        Check($"WF: kto macha, ten nie lapie (gole {let} z {shots})", shots == 5 && let == 5);
        G.Rng = stream;
        Play(Wf); Keys(inhale: true); Sim(0.8f);
        G.S.Suspicion = 0f; Keys(); for (int f = 0; f < 60 * 60 && G.B.Phase != PitchPhase.Goal; f++) { G.S.Suspicion = 0f; Keys(move: G.B.Target.X > 0f ? -1f : 1f); _g.Step(1f / 60f); }
        Check($"WF: gol podnosi podejrzenia ({G.S.Suspicion:0.00})", G.B.Phase == PitchPhase.Goal && G.S.Suspicion > 0.15f);
        G.S.Suspicion = 1f; _g.Step(1f / 60f); Sim(1f); Check("WF: zlapany", G.S.Phase == GamePhase.Caught); _g.ToMenu();
        Play(1); Check("po WF wraca sala", !G.B.On && _g.Room.Visible && _g.Students.Visible && _g.Teacher.Visible); _g.ToMenu();

        RunLibrary(Check);

        // hospitacja; własne ziarno, bo na kilkunastu zerknięciach sam los potrafi zejść poniżej połowy
        stream = G.Rng; G.Rng = new Random(500);
        Play(Auto); G.S.TimeLeft = Inspection.Arrive * G.Level.Duration + 1f;
        Check("hospitacja: przed jedna trzecia nikogo nie ma", !G.H.Here);
        int looks = 0, feints = 0, sly = 0; var step = G.H.Step;
        for (int f = 0; f < 60 * 240 && G.S.Phase == GamePhase.Playing; f++)
        {
            G.S.Suspicion = 0f; Keys(); if (G.S.TimeLeft < 5f) G.S.TimeLeft = 5f; _g.Step(1f / 60f);
            if (G.H.Step == step) continue;
            if (step == InspectStep.Tell && G.H.Step == InspectStep.Notes) feints++;
            step = G.H.Step;
            if (step != InspectStep.Watch) continue;
            looks++;
            if (G.S.Teacher == TeacherState.Writing) sly++;
        }
        Check($"hospitacja: przyszedl, siedzi w {G.H.Pos}, zerknal {looks} razy, z tego {sly} w plecy prowadzacego, zmylek {feints}", G.H.Here && looks >= 12 && sly * 2 > looks && feints > 0 && feints < looks && G.H.Pos.DistanceTo(Inspection.Seat) < 0.01f); _g.ToMenu();
        G.Rng = stream;
        Play(1); Check("hospitacja: tylko na Automatyce", !G.H.Here && G.H.Gaze == 0f); _g.ToMenu();

        // prowadzący jak regulator
        Play(Auto); Check("regulator: na starcie spokojny", G.R.On && G.R.Level == 0f && G.R.Write == 1f && G.R.Tell == 1f);
        Learn(4); float hot = G.R.Level, write = G.R.Write;
        Check($"regulator: cztery pisania z wdechem podnosza czujnosc ({hot:0.00}, pisze x{write:0.00})", hot > 0.5f && G.R.Streak >= 2 && write < 0.8f && G.R.Tell < 0.85f);
        Keys(); Fresh(); G.R.Level = 0.9f; Fresh();
        Check($"regulator: odpuszczone pisanie zbija ja ({G.R.Level:0.00}) i usypia go na nastepne", G.R.Level < 0.4f && G.R.Streak == 0 && G.R.Lull);
        Fresh(); Check("regulator: uspiony tylko raz", !G.R.Lull && G.R.Level < 0.2f);
        Play(Auto); Fresh(); Keys(inhale: true); for (int f = 0; f < 60; f++) Calm();
        _g.Teacher.DebugForce(TeacherState.Pausing); for (int f = 0; f < 15; f++) Calm();
        Keys(); for (int f = 0; f < 5; f++) Calm();
        Check($"regulator: wdech puszczony dopiero po ostrzezeniu tez sie liczy ({G.R.Level:0.00})", G.S.Teacher == TeacherState.Pausing && G.R.Level > 0.05f && G.R.Streak == 1);
        Play(Auto); Check("regulator: nowa lekcja zaczyna od zera", G.R.Level == 0f && G.R.Streak == 0 && !G.R.Lull); _g.ToMenu();
        Play(Auto - 1); Learn(2); Check("regulator: tylko na Automatyce", !G.R.On && G.R.Level == 0f && G.R.Write == 1f && G.R.Tell == 1f && G.R.Sharp == 1f); _g.ToMenu();
    }

    /// Biblioteka: hałas, wzrok zza regałów, rzuty i to, czy bibliotekarka nie wchodzi w meble.
    void RunLibrary(Action<string, bool> check)
    {
        var l = G.L;
        void Calm(float seconds) { for (float t = 0f; t < seconds; t += 1f / 60f) { G.S.Suspicion = 0f; _g.Step(1f / 60f); } }
        bool Wait(LibTask t, float limit) { for (float x = 0f; x < limit && l.Task != t; x += 1f / 60f) { G.S.Suspicion = 0f; _g.Step(1f / 60f); } return l.Task == t; }

        Play(Lib);
        check("biblioteka: sala z regalami, prowadzacy z lekcji schowany", l.On && _g.Room.Visible && !_g.Teacher.Visible && l.Books == Mode.Books && G.S.Teacher == TeacherState.Writing);
        Keys(inhale: true); while (G.S.Lung < 0.5f) Calm(1f / 60f); float quiet = l.Noise;
        while (G.S.Lung < 0.95f) Calm(1f / 60f); float loud = l.Noise;
        check($"biblioteka: pol pluc = {quiet:0.00} halasu, pelne = {loud:0.00}", quiet < 0.12f && loud is > 0.22f and < 0.5f);
        Play(Lib); _g.Events.Force("ksero"); while (G.EventWarn > 0f) Calm(1f / 60f); Calm(0.2f); Keys(inhale: true); while (G.S.Lung < 0.95f) Calm(1f / 60f);
        check($"biblioteka: przy ksero bulgotania nie slychac ({l.Noise:0.00})", l.Noise < 0.02f);
        Play(Lib); Bus.RaiseNoise(1f, "cough"); bool up = Wait(LibTask.Look, 3f);
        check($"biblioteka: na kaszel podnosi glowe (halas {l.Noise:0.00})", up && G.S.Teacher == TeacherState.Scanning);
        Play(Lib); Bus.RaiseNoise(1f, "cough"); Bus.RaiseNoise(1f, "cough"); bool hunt = Wait(LibTask.Hunt, 0.2f), stare = Wait(LibTask.Stare, 12f);
        float near = new Vector2(G.S.TeacherPos.X - Layout.PlayerDesk.X, G.S.TeacherPos.Z - Layout.PlayerDesk.Z).Length();
        bool gone = Wait(LibTask.Back, 4f), work = Wait(LibTask.Stamp, 14f);
        check($"biblioteka: dwa kaszle ja przywoluja, staje {near:0.0} m od lawki i wraca do pieczatek", hunt && stare && near < 1.2f && gone && work && G.S.Phase == GamePhase.Playing);

        // rzut w regały
        Play(Lib); Aim(38f); Toss(); int left = l.Books;
        float worst = 0f, lured = 0f; bool fetch = Wait(LibTask.Fetch, 2f);
        for (int f = 0; f < 60 * 20 && l.Lured; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); worst = Mathf.Max(worst, G.S.Watch); lured += 1f / 60f; }
        check($"biblioteka: rzut odciaga ja na {lured:0.0} s, wzrok na graczu najwyzej {worst:0.00}", fetch && left == Mode.Books - 1 && l.Tricks == 1 && lured is > 3f and < 12f && worst < 0.2f);
        Play(Lib); _g.Desk.DebugForce(LibTask.Hunt); Calm(0.6f); Aim(38f); Toss(); check("biblioteka: rzut zawraca ja w polowie drogi", Wait(LibTask.Fetch, 2f));
        Play(Lib); Bus.RaiseBookThrown(new Vector3(0f, 1.5f, 1f), new Vector3(0f, 2.4f, -9f)); Sim(1f);
        check($"biblioteka: trafiona bibliotekarka idzie do gracza (podejrzenia {G.S.Suspicion:0.00})", l.Task == LibTask.Hunt && G.S.Suspicion > 0.3f);
        Play(Lib); while (G.S.CameraForward.Y > -0.35f) { G.In.Look = new Vector2(0f, 20f); _g.Step(1f / 60f); } Keys(); Toss(); Sim(0.6f);
        check($"biblioteka: ksiazka rzucona pod nogi nie wabi, tylko halasuje ({l.Noise:0.00})", l.Task != LibTask.Fetch && l.Noise > 0.3f);
        Play(Lib); for (int i = 0; i < 8; i++) { Aim(0f); Toss(); Calm(0.5f); }
        check($"biblioteka: ksiazki sie koncza ({l.Books})", l.Books == 0 && G.S.Phase == GamePhase.Playing);

        // między regałami nie widzi gracza
        int blind = 0; const int tries = 6;
        for (int i = 0; i < tries; i++) { Play(Lib); _g.Desk.DebugForce(LibTask.Carry); if (Wait(LibTask.Shelve, 20f)) { Calm(0.6f); if (G.S.Gaze < 0.05f) blind++; } }
        check($"biblioteka: ukladajac ksiazki nie widzi gracza ({blind} z {tries})", blind == tries);

        // cała droga, jaką może przejść, omija meble
        Play(Lib); float body = 9f; var way = new List<Vector3>(); var rng = new Random(3);
        for (int i = 0; i < 400; i++)
        {
            Vector3 a = LibraryPlan.Spot(new Vector3((float)rng.NextDouble() * 7f - 3.5f, 0f, (float)rng.NextDouble() * 9f - 4.5f)), b = LibraryPlan.Spot(new Vector3((float)rng.NextDouble() * 7f - 3.5f, 0f, (float)rng.NextDouble() * 9f - 4.5f));
            LibraryPlan.Route(a, b, way);
            foreach (var p in way)
            {
                for (float t = 0f; t <= 1f; t += 0.05f)
                {
                    var q = a.Lerp(p, t);
                    foreach (var k in LibraryPlan.Blocks)
                        body = Mathf.Min(body, new Vector2(Mathf.Max(0f, Mathf.Max(k.Min.X - q.X, q.X - k.Max.X)), Mathf.Max(0f, Mathf.Max(k.Min.Z - q.Z, q.Z - k.Max.Z))).Length());
                }
                a = p;
            }
        }
        check($"biblioteka: sciezki omijaja meble o co najmniej {body:0.00} m", body > 0.2f);
        G.S.Suspicion = 1f; _g.Step(1f / 60f); Sim(1.6f);
        check($"biblioteka: zlapany, bibliotekarka stoi przy lawce ({G.S.TeacherPos.DistanceTo(new Vector3(-2.28f, 0f, 2.98f)):0.00} m)", G.S.Phase == GamePhase.Caught && G.S.TeacherPos.DistanceTo(new Vector3(-2.28f, 0f, 2.98f)) < 0.05f); _g.ToMenu();
        Play(1); check("po bibliotece wraca zwykla sala", !l.On && _g.Teacher.Visible && G.S.Gaze < 0.01f); _g.ToMenu();
    }

    /// Leje do kubeczka, aż będzie w nim level, i puszcza. Bez podejrzeń.
    void Pour(float level)
    {
        for (int f = 0; f < 60 * 12 && !G.P.Ready; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); }
        int spilled = G.P.Spilled;
        G.In.Tube = true;
        for (int f = 0; f < 60 * 4 && G.P.Fill < level && G.P.Spilled == spilled; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); }
        G.In.Tube = false;
        for (int f = 0; f < 30; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); }
    }

    /// Wigilia: termos, kubeczki, opiekun wokół stołu i szatnia po lekcji.
    void RunParty()
    {
        void Check(string what, bool ok) => GD.Print($"{(ok ? "OK  " : "BLAD")} {what} (faza={G.S.Phase}, {G.S.CaughtReason})");
        var p = G.P;
        void Calm(float seconds) { for (float t = 0f; t < seconds; t += 1f / 60f) { G.S.Suspicion = 0f; if (G.S.TimeLeft < 20f) G.S.TimeLeft = 20f; _g.Step(1f / 60f); } }
        bool Wait(PartyTask t, float limit) { for (float x = 0f; x < limit && p.Task != t; x += 1f / 60f) Calm(1f / 60f); return p.Task == t; }

        Play(Xmas);
        // termos od pierwszego wejścia, nie dopiero od powtórki, i ani śladu po nim na innych lekcjach
        bool Thermos() => _g.Player.GetNode<Node3D>("Termos").Visible;
        Play(1); bool before = Thermos(); Play(Xmas); bool first = Thermos(); var eye = G.S.CameraForward;
        Play(Last); bool after = Thermos(); Play(Xmas);
        Check($"wigilia: termos stoi od pierwszego wejscia, a na innych lekcjach go nie ma ({before}, {first}, {after})", first && !before && !after && eye.Dot(G.S.CameraForward) > 0.999f);
        Check("wigilia: stol zamiast lawek, prowadzacy z lekcji i studenci z sali schowani", p.On && _g.Room.Visible && !_g.Teacher.Visible && !_g.Students.Visible && G.S.Teacher == TeacherState.Writing && Levels.All[Xmas].Where == Place.Party && Xmas == Last - 1);
        Pour(0.84f);
        Check($"wigilia: kubeczek do kreski podany ({p.Done} z {p.Want}, rownych {p.Perfect}), cel {G.S.Goal:0.00}", p.Done == 1 && p.Perfect == 1 && G.S.Goal is > 0.05f and < 0.1f);
        Pour(0.3f); int half = p.Done; float fill = p.Fill; Pour(0.84f);
        Check($"wigilia: niedolany czeka ({fill:0.00}) i da sie dolac", half == 1 && fill is > 0.28f and < 0.4f && p.Done == 2);
        Calm(1.5f); Pour(2f);
        Check($"wigilia: przelany sie rozlewa, podejrzenia {G.S.Suspicion:0.00}", p.Spilled == 1 && p.Done == 2 && p.Fill == 0f);
        Keys(inhale: true); Sim(0.6f); G.In.Tube = true; Sim(0.6f);
        Check("wigilia: z vape'em przy ustach lewa reka nie leje", p.Raise == 0f && G.S.VapeRaise > 0.9f);
        Play(Xmas); G.In.Tube = true; Sim(0.6f); G.In.Inhale = true; Sim(0.5f);
        Check("wigilia: lejac nie da sie wciagac", p.Raise > 0.9f && G.S.VapeRaise == 0f);

        // obie połowy celu
        Play(Xmas); _g.Host.DebugCups(99); Sim(0.1f); bool cups = !G.S.GoalReached && G.S.Goal is > 0.45f and < 0.55f;
        for (int i = 0; i < 12 && !G.S.GoalReached; i++) { Keys(inhale: true); Calm(2f); Keys(exhale: true); Calm(3f); Keys(); }
        Check($"wigilia: same kubeczki to polowa celu, z buchami caly ({G.S.Goal:0.00})", cups && G.S.GoalReached); Sim(8f);
        Check("wigilia: zaliczona", G.S.Phase == GamePhase.Won);
        Play(Xmas); for (int i = 0; i < 12 && p.Vape < 1f; i++) { Keys(inhale: true); Calm(2f); Keys(exhale: true); Calm(3f); Keys(); }
        Check($"wigilia: same buchy tez nie wystarcza ({G.S.Goal:0.00})", p.Vape >= 1f && !G.S.GoalReached);

        // opiekun: przystanki, wzrok, opłatek
        float seen = 0f, chat = 0f; int fewest = 99; string rounds = ""; const int nights = 8;
        for (int n0 = 0; n0 < nights; n0++)
        {
            G.Rng = new Random(300 + n0); Play(Xmas); var spots = new HashSet<int>();      // własne ziarno, żeby inne testy nie zmieniały wyniku
            for (int f = 0; f < 60 * 200; f++) { Calm(1f / 60f); if (p.Task != PartyTask.Chat) continue; chat += 1f / 60f / nights; if (p.Time > 0.8f) seen = Mathf.Max(seen, G.S.Gaze); spots.Add(p.Spot); }
            fewest = Math.Min(fewest, spots.Count); rounds += $" {spots.Count}";
        }
        Check($"wigilia: w 200 s rozmawia srednio {chat:0} s, przy tylu miejscach:{rounds}, wtedy patrzy najwyzej {seen:0.00}", chat > 85f && fewest >= 4 && seen < 0.05f);
        Play(Xmas); _g.Events.Force(Party.Id); bool goes = Wait(PartyTask.Visit, 6f), there = Wait(PartyTask.Share, 14f); float near = G.S.TeacherPos.DistanceTo(new Vector3(Layout.PlayerEye.X, 0f, Layout.PlayerEye.Z)); Calm(1.2f); int pts = G.S.Score; bool back = Wait(PartyTask.Chat, 14f);
        Check($"wigilia: z oplatkiem podchodzi na {near:0.0} m, czyste rece +{pts} i wraca", goes && there && near < 1.2f && pts == 30 && back && G.Event == null);
        Play(Xmas); _g.Events.Force(Party.Id); Wait(PartyTask.Share, 16f); G.S.Suspicion = 0f; G.In.Tube = true; for (int f = 0; f < 60 * 3 && G.S.Phase == GamePhase.Playing; f++) _g.Step(1f / 60f);
        Check($"wigilia: lanie przy opiekunie konczy sie zle", G.S.Phase == GamePhase.Caught && G.S.CaughtReason.Contains("erbata")); Sim(1.6f);
        Check($"wigilia: dobiega do lawki ({G.S.TeacherPos})", G.S.TeacherPos.DistanceTo(PartyPlan.Point(PartyPlan.End)) < 0.05f);
        Play(Xmas); _g.Events.Force("koleda"); while (G.EventWarn > 0f) Calm(1f / 60f); float eyes = 0f, sung = 0f; Calm(0.4f); while (p.Task == PartyTask.Carol && sung < 20f) { Calm(1f / 60f); sung += 1f / 60f; eyes = Mathf.Max(eyes, G.S.Gaze); }
        Check($"wigilia: koleda trwa {sung:0} s i nikt nie patrzy ({eyes:0.00})", sung is > 7f and < 10f && eyes < 0.02f);
        foreach (string id in new[] { "prad", "golab", "przeciag", "radiowezel" }) { Play(Xmas); _g.Events.Force(id); Calm(16f); Check($"wigilia: zdarzenie {id} sie konczy", G.Event?.Id != id && G.S.Phase == GamePhase.Playing); }

        // szatnia
        SaveData.DebugGrades(2, 2, 2, 2, 2, 2);
        Play(Xmas); _g.Rules.ForceWin(); _g.SetPhase(GamePhase.Won); Sim(0.5f); int endings = SaveData.Endings;
        var said = new List<string>(); void Heard(string who, string what) { if (what.Length > 0) said.Add($"{who}: {what}"); } Bus.FinaleSaid += Heard;
        Bus.RaiseUiNext(); Sim(0.1f); Check("po Wigilii -> scena w szatni", G.S.Phase == GamePhase.Ending && _g.Finale.Cam.Current);
        int n = 0; while (G.S.Phase == GamePhase.Ending && n++ < 60 * 120) _g.Step(1f / 60f);
        Check($"szatnia trwa {n / 60} s, potem sklepik przed egzaminem", G.S.Phase == GamePhase.Shop && _g.Pending == Last && SaveData.Endings == endings);
        Bus.FinaleSaid -= Heard;
        Check($"szatnia: Sawi mowi {said.FindAll(x => x.StartsWith("Sawi:")).Count} razy, a jego kwestie z Wigilii sa podpisane", said.FindAll(x => x.StartsWith("Sawi:")).Count == 4 && Party.SaysSawi("Kto kręci salą?") && !Party.SaysSawi("Zdrowie roku!"));
        Play(Xmas); _g.SetPhase(GamePhase.Won); Bus.RaiseUiNext(); n = 0; while (G.S.Phase == GamePhase.Ending && n++ < 60 * 60) { if (n % 20 == 0) _g.Finale.Skip(); _g.Step(1f / 60f); }
        Check($"szatnia przewijana trwa {n / 60} s", G.S.Phase == GamePhase.Shop && _g.Pending == Last); _g.ToMenu();
        Play(1); Check("po Wigilii wraca zwykla sala", !p.On && _g.Teacher.Visible && _g.Students.Visible && G.S.Gaze < 0.01f); _g.ToMenu();
    }

    /// Przechodzi wszystkie zakończenia do menu i drukuje, czy każde się domyka.
    void RunFinales()
    {
        void Finish(string name, int expect)
        {
            int f = 0;
            while (G.S.Phase != GamePhase.Menu && f++ < 60 * 240)
            {
                if (f % 60 == 0) _g.Finale.Skip();
                _g.Step(1f / 60f);
            }
            GD.Print($"{name}: faza={G.S.Phase} po {f / 60} s, poziom={G.Level.Index}, zakonczenia={SaveData.Endings}, ok={G.S.Phase == GamePhase.Menu && (SaveData.Endings & expect) != 0}");
        }
        SaveData.Endings = 0;
        SaveData.DebugGrades(2, 2, 2, 2, 2, 2, 2, 2);
        Choose(1); Finish("zostaje", 1 << (int)EndingKind.Zastepstwo);
        Choose(2); Finish("piwo", 1 << (int)EndingKind.Piwo);
        Pub(2); Finish("wodka", 1 << (int)EndingKind.Wytrzezwialka);
        Keys(); _g.PlayFinale(EndingKind.Zastepstwo); Finish("bez wyboru", 1 << (int)EndingKind.Zastepstwo);
        Keys(); _g.PlayFinale(EndingKind.Rzucilem); Finish("rzucilem", 1 << (int)EndingKind.Rzucilem);
        void Check(string what, bool ok) => GD.Print($"{(ok ? "OK  " : "BLAD")} {what} (faza={G.S.Phase}, {G.F.Big})");
        Check($"zakonczenia: {SaveData.EndingsSeen} z {SaveData.EndingsAll}", SaveData.EndingsSeen == SaveData.EndingsAll);
        SaveData.DebugGrades(3, 3); Play(1); Bus.RaiseUiNext(); Check("po zwyklej lekcji -> sklepik", G.S.Phase == GamePhase.Shop); _g.ToMenu();
        Play(0); Check("zwykla lekcja po wszystkim", G.S.Phase == GamePhase.Playing && _g.Player.Cam.Current && _g.Teacher.Visible); _g.ToMenu();
    }

    /// Zapis sprzed WF: 5 lekcji, odblokowana Automatyka. Po wczytaniu wyniki mają trafić pod nowe numery.
    static void RunSave()
    {
        const string path = "user://test_zapisu.cfg";
        var f = new ConfigFile();
        f.SetValue("gra", "odblokowane", 4);
        f.SetValue("gra", "zakonczenia", 5);          // Zastępstwo i dawny Wrzesień
        f.SetValue("sklepik", "kasa", 22);
        int[] best = { 687, 903, 914, 0, 0 }, stars = { 2, 3, 3, 0, 0 };
        for (int i = 0; i < 5; i++) { f.SetValue("wyniki", $"rekord{i}", best[i]); f.SetValue("wyniki", $"gwiazdki{i}", stars[i]); }
        f.Save(path);
        SaveData.Load(path);
        bool ok = SaveData.Unlocked == 6 && SaveData.Best(0) == 687 && SaveData.Best(1) == 903 && SaveData.Best(2) == 0 && SaveData.Best(3) == 0 && SaveData.Best(4) == 914 && SaveData.Stars(4) == 3
            && SaveData.Best(5) == 0 && Inventory.Money == 22 && SaveData.EndingsSeen == 1 && !SaveData.Seen(EndingKind.Piwo);
        GD.Print($"{(ok ? "OK  " : "BLAD")} stary zapis: odblokowane={SaveData.Unlocked} rekordy={SaveData.Best(0)},{SaveData.Best(1)},{SaveData.Best(2)},{SaveData.Best(3)},{SaveData.Best(4)} zakonczenia={SaveData.EndingsSeen}");
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));

        // zapis sprzed biblioteki: 6 lekcji, zaliczony WF
        f = new ConfigFile();
        f.SetValue("gra", "wersja", 2);
        f.SetValue("gra", "odblokowane", 4);
        for (int i = 0; i < 3; i++) { f.SetValue("wyniki", $"rekord{i}", 500 + i); f.SetValue("wyniki", $"gwiazdki{i}", i + 1); }
        f.Save(path);
        SaveData.Load(path);
        ok = SaveData.Unlocked == 5 && SaveData.Best(1) == 501 && SaveData.Best(2) == 0 && SaveData.Stars(2) == 0 && SaveData.Best(3) == 502 && SaveData.Stars(3) == 3 && SaveData.Best(4) == 0;
        GD.Print($"{(ok ? "OK  " : "BLAD")} zapis sprzed biblioteki: odblokowane={SaveData.Unlocked} rekordy={SaveData.Best(0)},{SaveData.Best(1)},{SaveData.Best(2)},{SaveData.Best(3)},{SaveData.Best(4)}");
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));

        // zapis sprzed Wigilii: 7 lekcji, odblokowany egzamin
        f = new ConfigFile();
        f.SetValue("gra", "wersja", 3);
        f.SetValue("gra", "odblokowane", 7);
        for (int i = 0; i < 7; i++) { f.SetValue("wyniki", $"rekord{i}", 600 + i); f.SetValue("wyniki", $"gwiazdki{i}", 1 + i % 3); }
        f.Save(path);
        SaveData.Load(path);
        ok = SaveData.Unlocked == 8 && SaveData.Best(Auto) == 605 && SaveData.Best(Xmas) == 0 && SaveData.Stars(Xmas) == 0 && SaveData.Best(Last) == 606 && SaveData.Stars(Last) == 1;
        GD.Print($"{(ok ? "OK  " : "BLAD")} zapis sprzed Wigilii: odblokowane={SaveData.Unlocked} rekordy={SaveData.Best(Auto)},{SaveData.Best(Xmas)},{SaveData.Best(Last)}");
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));

        // reset postępu (tryb testowy nie dotyka pliku gracza) i tryby trudności
        Mode.Now = Difficulty.Hard;
        SaveData.Wipe();
        bool clean = SaveData.Unlocked == 1 && SaveData.EndingsSeen == 0 && Inventory.Money == 40 && Mode.Now == Difficulty.Hard;
        for (int i = 0; i < Levels.All.Length; i++) clean &= SaveData.Best(i) == 0 && SaveData.Stars(i) == 0;
        foreach (var it in Inventory.Shop) clean &= Inventory.Has(it.Id) == 0;
        GD.Print($"{(clean ? "OK  " : "BLAD")} reset postepu czysci wszystko, tryb trudnosci zostaje");
        var hard = Mode.Apply(Levels.All[1]);
        bool twice = Mode.Apply(hard).SuspicionMul == hard.SuspicionMul && Mode.Apply(Levels.Later) == Levels.Later;
        Mode.Now = Difficulty.Easy;
        var easy = Mode.Apply(hard);
        Mode.Now = Difficulty.Normal;
        bool modes = twice && easy.SuspicionMul < Levels.All[1].SuspicionMul && hard.SuspicionMul > Levels.All[1].SuspicionMul && ReferenceEquals(Mode.Apply(easy), Levels.All[1]);
        GD.Print($"{(modes ? "OK  " : "BLAD")} tryby trudnosci: podejrzenia x{easy.SuspicionMul:0.00} / {Levels.All[1].SuspicionMul:0.00} / {hard.SuspicionMul:0.00}");
    }

    /// Scena po egzaminie aż do wyboru i sam wybór: 1 zostaje, 2 idzie na piwo.
    void Choose(int answer)
    {
        Keys();
        if (!SaveData.MayStay) SaveData.DebugGrades(2, 2, 2, 2, 2, 2, 2, 2);      // bez średniej nie ma wyboru
        _g.PlayFinale(EndingKind.Zastepstwo);
        for (int f = 0; f < 60 * 60 && !_g.Finale.Choosing; f++) _g.Step(1f / 60f);
        Sim(0.5f);
        G.In.Answer = answer;
        _g.Step(1f / 60f);
        Keys();
    }

    /// Puszcza scenę końcową od początku do podanej sekundy; wybór pada w szesnastej.
    void Reel(int pick, float at)
    {
        Keys();
        if (!SaveData.MayStay) SaveData.DebugGrades(2, 2, 2, 2, 2, 2, 2, 2);
        _g.PlayFinale(EndingKind.Zastepstwo);
        for (int f = 0; f < at * 60f; f++)
        {
            G.In.Answer = pick != 0 && f >= 960 && _g.Finale.Choosing ? pick : 0;
            _g.Step(1f / 60f);
        }
        Keys();
    }

    /// Semestr z podanymi gwiazdkami za kolejne lekcje i pełnym plecakiem. Bez gwiazdek: zaraz po przyjeździe.
    static void Semester(params int[] stars)
    {
        SaveData.NewRun();
        SaveData.Arrived = true;
        for (int i = 0; i < stars.Length; i++) SaveData.Record(i, 600 + 40 * i, stars[i]);
        Inventory.Set(ItemId.Tube, 1); Inventory.Set(ItemId.Pellets, 5); Inventory.Set(ItemId.Pouches, 3); Inventory.Money = 180;
    }

    void BuildShots()
    {
        Semester();
        _list.Add(("00_menu_nowa", () => { Keys(); SaveData.NewRun(); _g.ToMenu(); }, 2.5f));
        _list.Add(("01_menu", () => { Keys(); Semester(3, 2, 1, 3); _g.Hud.Menu.DebugRefresh(); _g.ToMenu(); }, 2.5f));
        _list.Add(("01_menu_od_zera", () => { Keys(); Semester(3, 2, 1, 3); _g.Hud.Menu.DebugRefresh(); _g.ToMenu(); Sim(0.5f); _g.Hud.Menu.DebugStartOver(); }, 1.2f));
        _list.Add(("01_tryb_latwy", () => { Keys(); Semester(3, 2, 1, 3); Mode.Now = Difficulty.Easy; _g.Hud.Menu.DebugRefresh(); _g.ToMenu(); _g.Hud.Menu.DebugMode(); }, 1.2f));
        _list.Add(("01_tryb_trudny", () => { Keys(); Mode.Now = Difficulty.Hard; _g.ToMenu(); _g.Hud.Menu.DebugMode(); }, 1.2f));
        _list.Add(("01_ustawienia", () => { Keys(); Mode.Now = Difficulty.Normal; _g.ToMenu(); _g.Hud.Menu.DebugSettings(false); }, 1.2f));
        _list.Add(("01_ustawienia_reset", () => { Keys(); _g.ToMenu(); _g.Hud.Menu.DebugSettings(true); }, 1.2f));
        _list.Add(("02_intro", () => { Keys(); _g.StartLevel(0); }, 1.6f));
        _list.Add(("03_pisze", () => Play(0), 2.5f));
        _list.Add(("04_wdech", () => { Play(0); Keys(inhale: true); }, 1.6f));
        _list.Add(("05_chmura", () => { Play(0); Keys(inhale: true); Sim(2.2f); Keys(exhale: true); }, 0.9f));
        _list.Add(("06_skan_dym", () => { Play(1); Keys(inhale: true); Sim(2.2f); Keys(exhale: true); Sim(0.8f); Keys(); _g.Teacher.DebugForce(TeacherState.Scanning); }, 0.9f));
        _list.Add(("07_schylony", () => { Play(4); Keys(duck: true); }, 1.0f));
        _list.Add(("08_macha", () => { Play(4); Keys(inhale: true); Sim(2.2f); Keys(exhale: true); Sim(0.9f); Keys(fan: true); }, 0.7f));
        _list.Add(("09_spacer", () => { Play(5); _g.Teacher.DebugForce(TeacherState.Walking); }, 2.4f));
        _list.Add(("10_kapus", () => { Play(5); G.In.Look = new Vector2(300, 0); _g.Step(1f / 60f); Keys(); _g.Students.DebugSnitch(); }, 1.2f));
        _list.Add(("11_okno", () => { Play(1); G.In.WindowPressed = true; _g.Step(1f / 60f); Keys(); G.In.Look = new Vector2(-560, 0); _g.Step(1f / 60f); Keys(); }, 1.2f));
        _list.Add(("12_zlapany", () => { Play(Last); G.S.Suspicion = 0.999f; Keys(inhale: true); Sim(0.5f); _g.Teacher.DebugForce(TeacherState.Scanning); }, 1.15f));
        _list.Add(("13_uwaga", () => { }, 2.5f));
        // Stały czas od wykrycia, bez pomijania biegu przez DebugForce(Catching).
        void Chase(int level) { Play(level); _g.SetPhase(GamePhase.Caught); }
        _list.Add(("13a_sprint", () => Chase(Last), 1.15f));
        _list.Add(("13b_blysk", () => Chase(Last), 1.5f));
        _list.Add(("13c_bez_okularow", () => Chase(4), 1.5f));
        _list.Add(("14_wygrana", () => { Play(0); G.S.Goal = 1f; G.S.GoalReached = true; G.S.Score = 640; }, 4f));
        _list.Add(("15_dzwonek", () => { Play(4); G.S.TimeLeft = 0.1f; }, 4f));
        _list.Add(("16_pauza", () => { Play(1); _g.SetPhase(GamePhase.Paused); }, 0f));
        for (int l = 1; l < Levels.All.Length; l++)
        {
            int lv = l;
            _list.Add(($"2{lv}_poziom", () => { Play(lv); if (G.L.On) _g.Desk.DebugForce(LibTask.Look); else if (G.P.On) _g.Host.DebugForce(PartyTask.Look); else _g.Teacher.DebugForce(TeacherState.Scanning); Sim(0.5f); Bus.RaiseTeacherSaid(G.Level.ScanLines[1]); }, 0.4f));
        }
        (string id, int level, float after, float look)[] ev =
        {
            ("telefon", 0, 1.6f, 200), ("pytanie", 0, 2f, 100), ("spozniony", 0, 2.6f, 250), ("radiowezel", 4, 1.5f, 100), ("przeciag", 4, 0.7f, 0), ("prad", 5, 2f, 0),
            ("golab", 1, 2.5f, -560), ("kartkowka", 4, 4f, 100), ("slajdy", 1, 3f, 0), ("czajnik", 4, 3f, -200), ("czujnik", 5, 2f, 0), ("odpowiedz", 5, 2f, 0),
        };
        foreach (var e in ev)
        {
            var x = e;
            _list.Add(($"3_{x.id}", () => { Play(x.level); _g.Events.Force(x.id); while (G.EventWarn > 0f) _g.Step(1f / 60f); G.In.Look = new Vector2(x.look, 0); _g.Step(1f / 60f); Keys(); }, x.after));
        }
        _list.Add(("3_zslajdy_dym", () => { Play(1); _g.Events.Force("slajdy"); Sim(2.5f); Keys(inhale: true); Sim(2.3f); Keys(exhale: true); Sim(0.9f); Keys(); }, 0.6f));
        _list.Add(("4_spluwka", () => { Play(5); G.In.Look = new Vector2(330, 0); _g.Step(1f / 60f); Keys(); G.In.Tube = true; }, 0.8f));
        _list.Add(("4_ogluszony", () => { Play(5); G.In.Look = new Vector2(300, 0); _g.Step(1f / 60f); Keys(); for (int i = 0; i < 12; i++) if (_g.Students.IsSnitch(i)) { _g.Students.HitByPellet(i); break; } }, 1.6f));
        _list.Add(("4_saszetka", () => { Play(5); G.In.PouchPressed = true; _g.Step(1f / 60f); Keys(); }, 0.5f));
        _list.Add(("5_sklepik", () => { Keys(); Inventory.Money = 180; _g.OpenShop(2); }, 2.5f));
        _list.Add(("5_sklepik_wybor", () => { Bus.RaiseUiShopHover(ItemId.Tube); }, 1f));
        // Zakończenia: czas liczony od początku sceny, 1 = zostaje, 2 = idzie na piwo.
        void Film(string name, int pick, float at) => _list.Add((name, () => Reel(pick, at - 0.5f), 0.5f));
        Film("6_a_wolaja", 0, 5.6f); Film("6_b_zostanie", 0, 10.8f); Film("6_c_wybor", 0, 18f);
        Film("6_d_vape", 1, 30f); Film("6_e_kreda", 1, 43f); Film("6_f_tablica", 1, 56f); Film("6_g_nakryty", 1, 64f);
        Film("6_h_najazd", 1, 68f); Film("6_i_lawka", 1, 73.5f);
        Film("6_j_wejscie", 2, 23f); Film("6_k_toast", 2, 31f); Film("6_ka_toast", 2, 33f); Film("6_l_rozmowa", 2, 40f); Film("6_m_lyk", 2, 53f);
        _list.Add(("6_n_lata", () => { Choose(1); while (!G.F.Big.StartsWith("Pi")) _g.Step(1f / 60f); }, 1.5f));
        _list.Add(("6_o_napisy", () => { Choose(1); while (G.F.Music <= 0f) _g.Step(1f / 60f); }, 4.5f));
        _list.Add(("6_kosz", () => { Keys(); _g.PlayFinale(EndingKind.Rzucilem); while (!_g.Shop.Tossing) _g.Step(1f / 60f); }, 0.4f));
        _list.Add(("6_drozdzowka", () => { Keys(); _g.PlayFinale(EndingKind.Rzucilem); while (!_g.Shop.Tossed) _g.Step(1f / 60f); }, 5.4f));
        _list.Add(("6_karta", () => { Keys(); _g.PlayFinale(EndingKind.Rzucilem); while (!G.F.Big.StartsWith("Rzuci")) _g.Step(1f / 60f); }, 1.5f));
        _list.Add(("7_dym", () => { Play(Last); Exams(2); Keys(inhale: true); Sim(2f); Keys(exhale: true); }, 0.8f));
        _list.Add(("7_wdech", () => { Play(Last); Exams(2); Keys(inhale: true); }, 1.2f));
        _list.Add(("7_oba", () => { Play(Last); Exams(2); Keys(inhale: true, phone: true); }, 1.2f));
        _list.Add(("7_wachluje", () => { Play(Last); Exams(2); Keys(fan: true); }, 0.7f));
        _list.Add(("7_zlapany_oba", () => { Play(Last); Exams(2); Keys(inhale: true, phone: true); Sim(0.5f); G.S.Suspicion = 0.999f; _g.Teacher.DebugForce(TeacherState.Scanning); }, 1.15f));
        _list.Add(("8_intro", () => { Keys(); _g.StartLevel(Wf); }, 1.8f));
        _list.Add(("8_daleko", () => { Play(Wf); }, 1.5f));
        _list.Add(("8_wdech", () => { Play(Wf); Keys(inhale: true); }, 1.3f));
        _list.Add(("8_dym", () => { Play(Wf); Keys(inhale: true); Sim(2f); Keys(exhale: true); Sim(0.8f); Keys(); }, 0.3f));
        _list.Add(("8_macha", () => { Play(Wf); Keys(inhale: true); Sim(2f); Keys(exhale: true); Sim(0.8f); Keys(fan: true); }, 0.45f));
        _list.Add(("8_macha_b", () => { Play(Wf); Keys(inhale: true); Sim(2f); Keys(exhale: true); Sim(0.8f); Keys(fan: true); }, 0.62f));
        _list.Add(("8_macha_c", () => { Play(Wf); Keys(fan: true); }, 1.35f));
        _list.Add(("8_akcja", () => { Play(Wf); Until(PitchPhase.Attack); }, 1.9f));
        _list.Add(("8_strzal", () => { Play(Wf); Until(PitchPhase.Shot); }, 0.32f));
        _list.Add(("8_obrona", () => { Play(Wf); Until(PitchPhase.Saved, true); }, 0.4f));
        _list.Add(("8_gol", () => { Play(Wf); Until(PitchPhase.Goal); }, 0.9f));
        _list.Add(("8_trener", () => { Play(Wf); while (G.S.Teacher != TeacherState.Scanning) _g.Step(1f / 60f); G.In.Look = new Vector2(330, 0); _g.Step(1f / 60f); Keys(); }, 0.6f));
        _list.Add(("8_strzal_b", () => { Play(Wf); Until(PitchPhase.Shot); G.B.Target = new Vector3(1.6f, 1.5f, PitchState.LineZ); }, 0.5f));
        _list.Add(("8_zlapany_a", () => { Play(Wf); Keys(inhale: true); Sim(0.6f); G.S.Suspicion = 1f; _g.SetPhase(GamePhase.Caught); }, 0.9f));
        _list.Add(("8_zlapany", () => { Play(Wf); Keys(inhale: true); Sim(0.6f); G.S.Suspicion = 1f; _g.SetPhase(GamePhase.Caught); }, 1.5f));
        _list.Add(("8_zlapany_wynik", () => { }, 3f));
        // skok: chwile liczone od wybicia; side 0 = w górę
        void Leap(string name, int side, float at) => _list.Add((name, () => { Play(Wf); Keys(move: side); G.In.JumpPressed = true; _g.Step(1f / 60f); Keys(); }, at));
        foreach (float at in new[] { 0.1f, 0.25f, 0.4f, 0.55f, 0.95f, 1.2f }) Leap($"8a_rzut_{at * 100f:000}", 1, at);
        Leap("8a_rzut_lewo_030", -1, 0.3f);
        // parada: rzuca się do strzału w róg albo pod poprzeczkę
        void Save(string name, Vector3 target, float at) => _list.Add((name, () => {
            Play(Wf); Until(PitchPhase.Shot); G.B.Target = target; _g.Match.DebugAim(target);
            while (G.B.Left > 0.34f) _g.Step(1f / 60f);
            Keys(move: Mathf.Abs(target.X) < 0.5f ? 0f : Mathf.Sign(target.X)); G.In.JumpPressed = true; _g.Step(1f / 60f); Keys(); }, at));
        foreach (float at in new[] { 0.12f, 0.24f, 0.32f, 0.45f, 0.75f, 1.2f, 1.75f }) Save($"8b_parada_{at * 100f:000}", new Vector3(2.1f, 1.2f, PitchState.LineZ), at);
        Save("8b_dol_030", new Vector3(-2f, 0.3f, PitchState.LineZ), 0.3f);
        Save("8b_gora_020", new Vector3(0.1f, 1.9f, PitchState.LineZ), 0.2f); Save("8b_gora_040", new Vector3(0.1f, 1.9f, PitchState.LineZ), 0.4f);
        _list.Add(("8b_strzalka_bok", () => { Play(Wf); Until(PitchPhase.Shot); G.B.Target = new Vector3(-2.2f, 1f, PitchState.LineZ); _g.Match.DebugAim(G.B.Target); }, 0.25f));
        _list.Add(("8b_strzalka_gora", () => { Play(Wf); Until(PitchPhase.Shot); G.B.Target = new Vector3(0.1f, 1.9f, PitchState.LineZ); _g.Match.DebugAim(G.B.Target); }, 0.3f));
        // nasi atakują
        void Ours(string name, PitchPhase phase, bool goal, float at) => _list.Add((name, () => {
            for (int k = 0; k < 40; k++) { Play(Wf); _g.Match.DebugOurs(goal); Until(phase); if (G.B.Phase == phase) break; } }, at));
        Ours("8c_nasi_biegna", PitchPhase.OurRun, true, 1.8f); Ours("8c_nasi_strzal", PitchPhase.OurShot, true, 0.3f); Ours("8c_nasi_gol_1", PitchPhase.OurGoal, true, 0.9f); Ours("8c_nasi_gol_2", PitchPhase.OurGoal, true, 2.1f); Ours("8c_nasi_pudlo", PitchPhase.OurMiss, false, 0.7f);
        _list.Add(("8c_nasi_zoom", () => { Play(Wf); _g.Match.DebugOurs(true); Until(PitchPhase.OurGoal); }, 1.4f));
        _list.Add(("8_wygrana", () => { Play(Wf); Mode.Now = Difficulty.Hard; G.B.Saves = 5; G.B.Conceded = 1; G.B.Scored = 2; G.S.Goal = 1f; G.S.GoalReached = true; G.S.Score = 720; }, 4f));
        // biblioteka
        _list.Add(("b_intro", () => { Keys(); _g.StartLevel(Lib); }, 1.8f));
        _list.Add(("b_lawka", () => Play(Lib), 1.5f));
        _list.Add(("b_regaly", () => { Play(Lib); Aim(28f); }, 0.5f));
        _list.Add(("b_ksero", () => { Play(Lib); _g.Events.Force("ksero"); Aim(-18f); }, 4f));
        _list.Add(("b_buch", () => { Play(Lib); Keys(inhale: true); Sim(2.2f); Keys(exhale: true); }, 0.8f));
        _list.Add(("b_patrzy", () => { Play(Lib); G.L.Noise = 0.6f; Busy(LibTask.Look); }, 0.6f));
        _list.Add(("b_siega", () => { Play(Lib); G.In.Tube = true; }, 0.24f));
        _list.Add(("b_celuje", () => { Play(Lib); Aim(34f); G.In.Tube = true; }, 1f));
        _list.Add(("b_leci", () => { Play(Lib); Aim(34f); Toss(); }, 0.3f));
        _list.Add(("b_idzie", () => { Play(Lib); Aim(34f); Toss(); }, 2.6f));
        _list.Add(("b_podnosi", () => { Play(Lib); Aim(34f); Toss(); Busy(LibTask.Pick); }, 0.55f));
        _list.Add(("b_niesie", () => { Play(Lib); _g.Desk.DebugForce(LibTask.Carry); Aim(12f); }, 1.8f));
        _list.Add(("b_uklada", () => { Play(Lib); _g.Desk.DebugForce(LibTask.Carry); Busy(LibTask.Shelve); Aim(24f); }, 0.6f));
        _list.Add(("b_halas", () => { Play(Lib); _g.Desk.DebugForce(LibTask.Hunt); }, 1.8f));
        _list.Add(("b_stoi", () => { Play(Lib); _g.Desk.DebugForce(LibTask.Hunt); Busy(LibTask.Stare); }, 0.9f));
        _list.Add(("b_obchod", () => { Play(Lib); _g.Desk.Lap(); }, 3.4f));
        _list.Add(("b_zlapany_a", () => { Play(Lib); Keys(inhale: true); Sim(0.6f); G.S.Suspicion = 1f; _g.SetPhase(GamePhase.Caught); }, 0.9f));
        _list.Add(("b_zlapany", () => { Play(Lib); Keys(inhale: true); Sim(0.6f); G.S.Suspicion = 1f; _g.SetPhase(GamePhase.Caught); }, 1.5f));
        _list.Add(("b_zlapany_wynik", () => { }, 3f));
        _list.Add(("b_wygrana", () => { Play(Lib); G.L.Tricks = 2; G.L.Books = 2; G.S.Goal = 1f; G.S.GoalReached = true; G.S.Score = 690; }, 4f));
        // Wigilia
        _list.Add(("w_intro", () => { Keys(); _g.StartLevel(Xmas); }, 1.8f));
        _list.Add(("w_lawka", () => Play(Xmas), 1.5f));
        _list.Add(("w_lewo", () => { Play(Xmas); Aim(-50f); }, 0.6f));
        _list.Add(("w_prawo", () => { Play(Xmas); Aim(45f); }, 0.6f));
        _list.Add(("w_siega", () => { Play(Xmas); G.In.Tube = true; }, 0.18f));
        _list.Add(("w_leje", () => { Play(Xmas); G.In.Tube = true; }, 1.3f));
        _list.Add(("w_rozlane", () => { Play(Xmas); G.In.Tube = true; Sim(3f); Keys(); }, 0.5f));
        _list.Add(("w_podaje", () => { Play(Xmas); Pour(0.84f); }, 0.05f));
        _list.Add(("w_pija", () => { Play(Xmas); Pour(0.84f); Pour(0.84f); }, 1.1f));
        _list.Add(("w_pozno", () => { Play(Xmas); _g.Host.DebugCups(6); for (int f = 0; f < 60 * 9; f++) { G.S.Suspicion = 0f; _g.Step(1f / 60f); } G.S.TimeLeft = 40f; }, 0.3f));
        _list.Add(("w_patrzy", () => { Play(Xmas); Keys(inhale: true); Sim(1f); G.S.Suspicion = 0.2f; _g.Host.DebugForce(PartyTask.Look, 2); }, 0.7f));
        for (int k = 0; k < PartyPlan.Spots.Length; k++) { int spot = k; _list.Add(($"w_przy_{k}", () => { Play(Xmas); _g.Host.DebugForce(PartyTask.Chat, spot); }, 1.6f)); }
        _list.Add(("w_pauza", () => { Play(Xmas); _g.SetPhase(GamePhase.Paused); }, 0f));
        _list.Add(("w_idzie", () => { Play(Xmas); _g.Events.Force(Party.Id); }, 4.6f));
        _list.Add(("w_oplatek", () => { Play(Xmas); _g.Host.DebugForce(PartyTask.Share); Aim(60f); }, 1.1f));
        _list.Add(("w_koleda", () => { Play(Xmas); _g.Events.Force("koleda"); }, 4f));
        _list.Add(("w_prad", () => { Play(Xmas); _g.Events.Force("prad"); }, 4f));
        _list.Add(("w_zlapany_a", () => { Play(Xmas); G.In.Tube = true; Sim(0.8f); G.S.Suspicion = 1f; _g.SetPhase(GamePhase.Caught); Keys(); }, 0.9f));
        _list.Add(("w_zlapany", () => { Play(Xmas); G.In.Tube = true; Sim(0.8f); G.S.Suspicion = 1f; _g.SetPhase(GamePhase.Caught); Keys(); }, 1.6f));
        _list.Add(("w_zlapany_wynik", () => { }, 3f));
        _list.Add(("w_wygrana", () => { Play(Xmas); _g.Host.DebugCups(99); G.P.Vape = 1f; G.P.Perfect = 4; _g.Rules.PartyGoal(); G.S.Score = 710; }, 4f));
        _list.Add(("x_wigilia_sawi", () => { Play(Xmas); G.P.Cups[PartyPlan.Sawi] = 3; Aim(-42f); Sim(1.8f); Bus.RaiseStudentSaid("Kto kręci salą?"); }, 0.15f));
        foreach (float at in new[] { 5f, 10f, 14f, 18f, 22f, 26f, 30f, 34f, 38f, 42f, 46f, 50f, 51f, 52f, 53f, 55f, 58f, 63f }) _list.Add(($"x_szatnia_{at:00}", () => { Keys(); _g.PlayCloakroom(); Sim(at); }, 0f));
        _list.Add(("9_wchodzi", () => { Visit(InspectStep.Enter); Aim(60f); }, 1.6f));
        _list.Add(("9_notuje", () => { Visit(InspectStep.Notes); Aim(88f); }, 0.8f));
        _list.Add(("9_patrzy", () => { Visit(InspectStep.Watch); Aim(88f); }, 0.6f));
        _list.Add(("9_automatyka", () => { Play(Auto); Learn(4); }, 0.1f));
        _list.Add(("9_przod", () => Visit(InspectStep.Tell), 0.5f));
        _list.Add(("7_intro", () => { Keys(); _g.StartLevel(Last); }, 1.8f));
        _list.Add(("7_lawka", () => Play(Last), 1f));
        _list.Add(("7_czeka", () => { Play(Last); Exams(3); Keys(phone: true); }, 0.8f));
        _list.Add(("7_odpowiedz", () => { Play(Last); Exams(3); Peek(); Exams(0); Keys(phone: true); }, 0.6f));
        _list.Add(("7_pisze", () => { Play(Last); Exams(4); Peek(); Exams(0); G.In.Mark = G.X.Now; _g.Step(1f / 60f); G.In.Mark = 0; }, 0.35f));
        _list.Add(("7_oczy", () => { Play(Last); Exams(2); Keys(phone: true); Sim(0.6f); _g.Teacher.DebugForce(TeacherState.Scanning); }, 0.35f));
        _list.Add(("7_ciemno", () => { Play(Last); _g.Events.Force("prad"); Sim(2.5f); Keys(phone: true); }, 1.2f));
        _list.Add(("7_kapus", () => { Play(Last); G.In.Look = new Vector2(300, 0); _g.Step(1f / 60f); Keys(); _g.Students.DebugSnitch(); }, 1.2f));
        _list.Add(("7_zlapany", () => { Play(Last); Keys(phone: true); Sim(0.5f); G.S.Suspicion = 0.999f; _g.Teacher.DebugForce(TeacherState.Scanning); }, 1.15f));
        _list.Add(("7_zlapany_wynik", () => { }, 3f));
        _list.Add(("7_oblany", () => { Semester(3, 2, 2, 3, 2, 3, 2); Exam(4, true); }, 4f));
        _list.Add(("7_zdany", () => { Semester(3, 2, 2, 3, 2, 3, 2); Exam(8, true); }, 4f));
        _list.Add(("7_zdany_slabo", () => { Semester(2, 1, 1, 3, 1, 2, 1); Exam(8, true); }, 4f));
        _list.Add(("6_xmenu", () => { Keys(); Semester(3, 2, 2, 3, 2, 3, 2, 3); SaveData.Endings = 1; SaveData.Finished = true; _g.ToMenu(); }, 2.5f));
        ArrivalShots();
        GuferShots();
        foreach (int tenth in new[] { 31, 51, 78, 109, 127, 149, 169, 185, 196, 209, 224, 238, 247 })
            _list.Add(($"kapus_kadr_{tenth:000}", () =>
            {
                Keys();
                _g.Finale.PlayKapus(_g.ToMenu);
                Sim(tenth / 10f);
            }, 0f));
        // --only=kapus_film zapisuje ciągły podgląd ruchu co 0,1 s.
        if (_only == "kapus_film")
        {
            for (int i = 0; i < 300; i++)
            {
                int frame = i;
                _list.Add(($"kapus_film_{frame:000}", () =>
                {
                    if (frame == 0) { Keys(); _g.Finale.PlayKapus(_g.ToMenu); }
                    for (int n = 0; n < 6; n++) _g.Step(1f / 60f);
                }, 0f));
            }
        }
        foreach (bool hit in new[] { false, true })
            _list.Add((hit ? "kapus_plaster" : "kapus_przed", () =>
            {
                Semester(2, 2, 2, 2);
                Play(Wf + 1);
                if (hit) Bus.RaisePelletHit(PelletTarget.Snitch, 0, Vector3.Zero);
                Play(Auto);
                _g.Students.DebugSnitch();
                Sim(1.2f);
                var model = _g.Students.DebugSnitchModel;
                var cam = _g.Finale.Cam;
                cam.Environment = _g.Player.Cam.Environment;
                cam.Fov = 31f;
                cam.GlobalPosition = model.ToGlobal(model.HeadPoint(new Vector3(0.13f, 0.04f, -0.75f)));
                cam.LookAt(model.ToGlobal(model.HeadCenter));
                cam.Current = true;
                _g.Hud.Visible = false;
            }, 0f));
        if (_only != null) _list.RemoveAll(x => !Array.Exists(_only.Split(','), o => x.name.StartsWith(o)));
        DirAccess.MakeDirRecursiveAbsolute(_shots!);
    }

    void ShotFrame()
    {
        // Po symulacji czekamy kilka klatek, żeby dogoniły się TAA, mgła i tweeny UI.
        if (_wait > 0)
        {
            _wait--;
            if (_wait > 0) return;
            var img = _g.GetViewport().GetTexture().GetImage();
            img.SaveJpg($"{_shots}/{_list[_i].name}.jpg", 0.88f);
            GD.Print($"zrzut {_list[_i].name} faza={G.S.Phase} podejrzenie={G.S.Suspicion:0.00} dym={G.S.Smoke:0.00} gaze={G.S.Gaze:0.00} nauczyciel={G.S.Teacher}");
        }
        if (_only == "kapus_film" && _i >= 0 && G.S.Phase != GamePhase.Ending) { _g.GetTree().Quit(); return; }
        if (++_i >= _list.Count) { _g.GetTree().Quit(); return; }
        _list[_i].setup();
        Sim(_list[_i].simulate);
        _wait = _list[_i].name.StartsWith("1") && _list[_i].simulate >= 2.5f && _settle >= 45 ? 260 : _settle;
    }

    // ---------- boty ----------
    /// skill 0 = początkujący (wolny refleks), 1 = dobry gracz
    sealed class Bot
    {
        public float Skill;
        public static bool Mix = true;      // --rytm=0 wyłącza odpuszczanie: bot zaciąga się przy każdym pisaniu
        float _react, _hold, _target, _think;
        bool _danger, _rest, _wrote;
        public void Think(float dt)
        {
            var s = G.S;
            Keys();
            // Na Automatyce lepszy gracz odpuszcza całe pisanie, gdy prowadzący zna już jego rytm.
            bool writes = s.Teacher is TeacherState.Writing or TeacherState.Pausing;
            if (writes && !_wrote) _rest = Mix && G.R.On && G.R.Level > Mathf.Lerp(0.8f, 0.52f, Skill) && s.TimeLeft > 12f;
            _wrote = writes;
            bool away = s.Teacher == TeacherState.Distracted && s.Watch < 0.1f;
            bool dangerNow = (s.Teacher != TeacherState.Writing && !away) || s.SnitchWatching || G.H.Step is InspectStep.Tell or InspectStep.Watch || s.Mod.Crowd > 0f || (G.Event is { Good: false } && G.EventWarn < 1.2f);
            if (s.Teacher == TeacherState.Asking && G.Event is AnswerEvent && s.Lung < 0.05f && !s.Exhaling) { _think += dt; if (_think > 2f) { _think = 0; G.In.Answer = G.Rng.Next(1, 3); } }
            if (dangerNow != _danger) { _react += dt; if (_react > Mathf.Lerp(0.42f, 0.2f, Skill)) { _danger = dangerNow; _react = 0; } }
            else _react = 0;

            if (s.Lung <= 0.01f && !s.Inhaling) { _target = Mathf.Lerp(G.Rand(0.4f, 1f), G.Rand(0.75f, 0.97f), Skill); _hold = Skill > 0.5f ? G.Rand(1.6f, 2.8f) : G.Rand(0f, 1.2f); }
            if (_danger)
            {
                if (s.BreathHeld > 3.9f) { G.In.Duck = true; G.In.Exhale = s.Duck > 0.5f; }
                return;
            }
            if (s.Exhaling && s.Lung > 0.01f) { G.In.Exhale = true; return; }
            if (s.Lung > 0.05f && !s.Inhaling && s.VapeRaise < 0.5f) { G.In.Exhale = s.BreathHeld >= _hold; return; }
            if (s.Smoke > Mathf.Lerp(0.5f, 0.28f, Skill)) { G.In.Fan = true; if (Skill > 0.5f && s.WindowCooldown <= 0 && s.WindowOpen < 0.01f && s.Smoke > 0.45f) G.In.WindowPressed = true; return; }
            if (!s.GoalReached && s.Lung < _target && !_rest) G.In.Inhale = true;
        }
    }

    /// Zdający: telefon tylko wtedy, gdy nikt nie patrzy. Na słabszym poziomie wolniej reaguje i czasem myli litery.
    sealed class ExamBot
    {
        public float Skill;
        float _react, _read, _calm, _mood = 1f;   // _mood: raz zauważa od razu, raz się zagapi
        bool _danger;
        public void Think(float dt)
        {
            var s = G.S;
            var x = G.X;
            Keys();
            bool away = s.Teacher == TeacherState.Distracted && s.Watch < 0.1f;
            bool now = (s.Teacher != TeacherState.Writing && !away) || s.SnitchWatching || G.H.Step is InspectStep.Tell or InspectStep.Watch || s.Mod.Crowd > 0f || (G.Event is { Good: false } && G.EventWarn is > 0f and < 1.2f);
            float slow = Mathf.Lerp(0.45f, 0.2f, Skill) + (s.PhoneRaise > 0.5f ? Mathf.Lerp(0.25f, 0.06f, Skill) : 0f);  // z nosem w telefonie reaguje wolniej
            if (now != _danger) { _react += dt; if (_react > slow * _mood) { _danger = now; _react = 0f; _mood = G.Rand(0.7f, 1.8f); } }
            else _react = 0f;
            _calm = _danger ? 0f : _calm + dt;

            if (x.Pending != 0 || x.Writing > 0f) return;
            if (x.Known)
            {
                _read += dt;
                if (_read < Mathf.Lerp(0.8f, 0.35f, Skill)) { G.In.Phone = !_danger; return; }
                _read = 0f;
                int right = x.Now;
                G.In.Mark = G.Chance(Mathf.Lerp(0.12f, 0.01f, Skill)) ? right % 4 + 1 : right;
                return;
            }
            G.In.Phone = !_danger && _calm > Mathf.Lerp(0.1f, 0.25f, Skill);
        }
    }

    /// Bramkarz: vape, gdy piłka daleko i trener nie patrzy; przy akcji chowa i ustawia się do strzału.
    sealed class KeeperBot
    {
        public float Skill;
        float _react, _shot, _hold, _target, _nerve;
        bool _danger;
        public void Think(float dt)
        {
            var s = G.S;
            var b = G.B;
            Keys();
            bool now = !b.Quiet && !(b.Phase is PitchPhase.Saved or PitchPhase.Goal or PitchPhase.Miss && b.Eyes < 0.05f) || s.Teacher != TeacherState.Writing;
            if (now != _danger) { _react += dt; if (_react > Mathf.Lerp(0.5f, 0.2f, Skill)) { _danger = now; _react = 0f; } } else _react = 0f;
            _shot = b.Phase == PitchPhase.Shot ? _shot + dt : 0f;
            float to = _shot > Mathf.Lerp(0.38f, 0.2f, Skill) ? b.Target.X : 0f;
            G.In.Move = Mathf.Clamp((to - s.KeeperX) * 6f, -1f, 1f);
            if (_shot > Mathf.Lerp(0.38f, 0.2f, Skill) && b.NeedsJump && b.Left < 0.4f && _nerve < Mathf.Lerp(0.6f, 0.97f, Skill)) G.In.JumpPressed = true;
            if (b.Phase != PitchPhase.Shot) _nerve = G.Rand(0f, 1f);
            if (s.Lung <= 0.01f && !s.Inhaling) { _target = Mathf.Lerp(G.Rand(0.4f, 1f), G.Rand(0.75f, 0.97f), Skill); _hold = G.Rand(0f, 1f); }
            if (_danger) { if (s.BreathHeld > 3.9f) G.In.Exhale = true; return; }
            if (s.Exhaling && s.Lung > 0.01f) { G.In.Exhale = true; return; }
            if (s.Lung > 0.05f && !s.Inhaling && s.VapeRaise < 0.5f) { G.In.Exhale = s.BreathHeld >= _hold; return; }
            if (s.Smoke > Mathf.Lerp(0.5f, 0.28f, Skill)) { G.In.Fan = true; return; }
            if (!s.GoalReached && s.Lung < _target) G.In.Inhale = true;
        }
    }

    /// Czytelnik: wciąga po cichu, przy ksero do pełna, a gdy bibliotekarka idzie do niego albo długo siedzi za ladą, rzuca książkę w regały.
    /// Na słabszym poziomie bulgocze, rzuca rzadziej i gorzej celuje.
    sealed class ReaderBot
    {
        public float Skill;
        readonly Game _g;
        float _react, _hold, _target, _calm, _still;
        bool _danger, _throwing;
        Vector3 _aim;
        public ReaderBot(Game g) => _g = g;

        public void Think(float dt)
        {
            var s = G.S;
            var l = G.L;
            Keys();
            bool away = s.Teacher == TeacherState.Distracted && s.Watch < 0.1f;
            bool now = (s.Teacher != TeacherState.Writing && !away) || s.Mod.Crowd > 0f || (G.Event is { Good: false } && G.EventWarn is > 0f and < 1.2f);
            if (now != _danger) { _react += dt; if (_react > Mathf.Lerp(0.42f, 0.2f, Skill)) { _danger = now; _react = 0f; } } else _react = 0f;
            _calm = _danger || l.Lured ? 0f : _calm + dt;

            bool masked = s.Mod.NoiseMask > 0.5f;
            if (s.Lung <= 0.01f && !s.Inhaling) { _target = Mathf.Lerp(G.Rand(0.45f, 1f), G.Rand(0.60f, 0.78f), Skill); _hold = Skill > 0.5f ? G.Rand(0.8f, 2.2f) : G.Rand(0f, 1.2f); }
            float full = masked && Skill > 0.3f ? 0.95f : _target;

            if (_throwing || WantsThrow(s, l)) { Throw(dt); return; }
            if (_danger)
            {
                if (s.BreathHeld > 3.9f) { G.In.Duck = true; G.In.Exhale = s.Duck > 0.5f; }
                return;
            }
            if (s.Exhaling && s.Lung > 0.01f) { G.In.Exhale = true; return; }
            if (s.Lung > 0.05f && !s.Inhaling && s.VapeRaise < 0.5f) { G.In.Exhale = s.BreathHeld >= _hold; return; }
            if (s.Smoke > Mathf.Lerp(0.5f, 0.28f, Skill)) { G.In.Fan = true; return; }
            if (!s.GoalReached && s.Lung < full && (l.Noise < Mathf.Lerp(0.95f, 0.42f, Skill) || masked)) G.In.Inhale = true;
        }

        bool WantsThrow(GameState s, LibraryState l)
        {
            if (l.Books == 0 || l.Lured || s.VapeRaise > 0.05f || s.Watch > 0.15f) { _still = 0f; return false; }
            // dym wisi, a pieczątka właśnie zamilkła: ostatnia chwila, żeby ją odciągnąć
            if (Skill > 0.3f && s.Smoke > 0.25f && l.Task == LibTask.Tell && l.Time > Mathf.Lerp(0.45f, 0.2f, Skill) && l.Time < 0.6f * l.Length && Find()) return _throwing = true;
            if (s.Lung > 0.05f || s.GoalReached) { _still = 0f; return false; }
            bool coming = l.Task is LibTask.Hunt or LibTask.Round;
            bool chance = Skill > 0.3f && s.Teacher == TeacherState.Writing && _calm > Mathf.Lerp(3.2f, 1.6f, Skill) && s.TimeLeft < G.Level.Duration - 12f * (l.Lent - l.Books + 1);
            _still = coming || chance ? _still + 1f / 60f : 0f;
            if (_still < Mathf.Lerp(0.9f, 0.35f, Skill) || !Find()) return false;
            _throwing = true;
            return true;
        }

        /// Szuka rzutu, po którym książka spadnie daleko od ławki, i trochę chybia.
        bool Find()
        {
            float best = -1f;
            for (int i = 0; i < 24; i++)
            {
                float yaw = G.Rand(8f, 62f), pitch = G.Rand(-8f, 22f);
                var f = Dir(yaw, pitch);
                var hit = LibraryPlan.Fly(G.S.CameraPos, PlayerRig.BookVelocity(f), G.S.TeacherPos);
                float far = new Vector2(hit.Rest.X - Layout.PlayerDesk.X, hit.Rest.Z - Layout.PlayerDesk.Z).Length();
                if (hit.Kind is BookHit.Boss or BookHit.Student || far < 3f || far + hit.Rest.X < best) continue;
                best = far + hit.Rest.X;
                float miss = Mathf.Lerp(6f, 1.5f, Skill);
                _aim = Dir(yaw + G.Rand(-miss, miss), pitch + G.Rand(-miss, miss) * 0.5f);
            }
            return best > 0f;
        }

        static Vector3 Dir(float yaw, float pitch)
        {
            float y = Mathf.DegToRad(yaw), p = Mathf.DegToRad(pitch);
            return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), -Mathf.Cos(y) * Mathf.Cos(p));
        }

        void Throw(float dt)
        {
            var f = G.S.CameraForward;
            float yaw = Mathf.RadToDeg(Mathf.Wrap(Mathf.Atan2(_aim.X, -_aim.Z) - Mathf.Atan2(f.X, -f.Z), -Mathf.Pi, Mathf.Pi)), pitch = Mathf.RadToDeg(Mathf.Asin(_aim.Y) - Mathf.Asin(f.Y));
            float most = Mathf.Lerp(90f, 220f, Skill) * dt;
            G.In.Look = new Vector2(Mathf.Clamp(yaw, -most, most), -Mathf.Clamp(pitch, -most, most)) / _g.Player.MouseSensitivity;
            _still += dt;
            if (G.S.Watch > 0.15f) { G.In.Duck = true; _throwing = false; _still = 0f; return; }      // za późno, odkłada
            bool set = Mathf.Abs(yaw) + Mathf.Abs(pitch) < 1.5f && G.L.Raise > 0.95f;
            G.In.Tube = !set;
            if (!set && _still < 4f) return;
            _throwing = false;
            _still = 0f;
        }
    }

    /// Gość na Wigilii: leje, gdy opiekun gada, i wciąga w przerwach. Na słabszym poziomie gorzej trafia w kreskę i później puszcza.
    sealed class PartyBot
    {
        public float Skill;
        readonly Bot _vape;
        float _react, _stop, _wait;
        bool _danger, _pour;
        public PartyBot(float skill) { Skill = skill; _vape = new Bot { Skill = skill }; }

        public void Think(float dt)
        {
            var s = G.S;
            var p = G.P;
            bool away = s.Teacher == TeacherState.Distracted && s.Watch < 0.1f;
            bool now = (s.Teacher != TeacherState.Writing && !away) || s.Mod.Crowd > 0f || (G.Event is { Good: false } && G.EventWarn is > 0f and < 1.2f);
            if (now != _danger) { _react += dt; if (_react > Mathf.Lerp(0.42f, 0.2f, Skill)) { _danger = now; _react = 0f; } } else _react = 0f;
            _wait = _danger ? 0f : _wait + dt;
            bool free = s.Lung < 0.01f && !s.Inhaling && !s.Exhaling && s.VapeRaise < 0.05f && !s.Coughing;
            if (_pour)
            {
                Keys();
                if (p.Fill < _stop && !_danger && p.Queue[0].On) { G.In.Tube = true; return; }
                _pour = false;
                return;
            }
            bool turn = p.Vape >= 1f || p.Merry <= p.Vape + 0.05f;
            if (free && p.Ready && p.Done < p.Want && turn && !_danger && _wait > Mathf.Lerp(0.2f, 0.05f, Skill))
            {
                _pour = true;
                _stop = 0.80f + G.Rand(-1f, 1f) * Mathf.Lerp(0.20f, 0.05f, Skill);
            }
            _vape.Think(dt);
            if (p.Vape >= 1f) G.In.Inhale = false;
            if (_pour) { Keys(); G.In.Tube = true; }
        }
    }

    readonly List<string> _log = new();
    readonly float[] _skills = { 0f, 0.5f, 1f };
    int _si, _lv, _n, _won, _caught, _time, _puffs, _nodes0, _tricks, _visits, _cups, _spills;
    float _left, _susp, _stars;

    /// Kilka lekcji na klatkę, żeby kolejka QueueFree miała kiedy się opróżnić.
    void BotFrame()
    {
        if (_nodes0 == 0 && _n == 5) _nodes0 = Nodes();
        for (int k = 0; k < 5 && _si < _skills.Length; k++) OneLesson();
        if (_si < _skills.Length) return;
        foreach (var s in _log) GD.Print(s);
        GD.Print($"wezly: na poczatku {_nodes0}, na koncu {Nodes()}");
        _g.GetTree().Quit();
    }

    static int Nodes() => (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);

    void OneLesson()
    {
        G.Rng = new Random(1000 * _lv + _n);
        Keys();
        _g.StartLevel(_lv);
        var bot = new Bot { Skill = _skills[_si] };
        var student = new ExamBot { Skill = _skills[_si] };
        var keeper = new KeeperBot { Skill = _skills[_si] };
        var reader = new ReaderBot(_g) { Skill = _skills[_si] };
        var guest = new PartyBot(_skills[_si]);
        float peak = 0;
        for (int f = 0; f < 60 * 140 && G.S.Phase is GamePhase.Intro or GamePhase.Playing; f++)
        {
            if (G.S.Phase == GamePhase.Playing) { if (G.X.On) student.Think(1f / 60f); else if (G.B.On) keeper.Think(1f / 60f); else if (G.L.On) reader.Think(1f / 60f); else if (G.P.On) guest.Think(1f / 60f); else bot.Think(1f / 60f); }
            _g.Step(1f / 60f);
            var s = G.S;
            peak = Mathf.Max(peak, s.Suspicion);
            if (G.R.On && s.Phase == GamePhase.Playing) Watch(s);
            if (float.IsNaN(s.Smoke + s.Suspicion + s.Gaze + s.Lung) || s.Lung < -0.001f || s.Lung > 1.001f || s.Gaze is < 0 or > 1.001f || s.Smoke is < 0 or > 1.001f)
                throw new Exception($"Zły stan: poziom {_lv} próba {_n} lung={s.Lung} gaze={s.Gaze} dym={s.Smoke}");
        }
        if (G.L.On) { _tricks += G.L.Tricks; _visits += G.L.Visits; }
        if (G.P.On) { _cups += G.P.Done; _spills += G.P.Spilled; }
        if (G.R.On && G.S.Phase == GamePhase.Caught) _endLevel += G.R.Level;
        _susp += peak; _puffs += G.X.On ? G.X.Right : G.S.Puffs;
        if (G.S.Phase == GamePhase.Won) { _won++; _left += G.S.TimeLeft; _stars += Results.Stars; }
        else if (G.S.Phase == GamePhase.Caught) { _caught++; _why[G.S.CaughtReason] = _why.GetValueOrDefault(G.S.CaughtReason) + 1; }
        else _time++;

        if (++_n < _bot) return;
        string why = "";
        foreach (var (r, c) in _why) why += $" [{c}x {r}]";
        _log.Add($"skill={_skills[_si]:0.0} poziom={_lv + 1}  wygrane={100f * _won / _bot:0}%  zlapany={100f * _caught / _bot:0}%  czas={100f * _time / _bot:0}%  {(G.X.On ? "dobrych" : "buchy")}={(float)_puffs / _bot:0.0}  zapas={(_won > 0 ? _left / _won : 0):0}s  szczyt={_susp / _bot:0.00}  gwiazdki={(_won > 0 ? _stars / _won : 0):0.0}{Tuning()}{(G.L.On ? $"  rzuty={(float)_tricks / _bot:0.0}  wizyty={(float)_visits / _bot:0.0}" : "")}{(G.P.On ? $"  kubeczki={(float)_cups / _bot:0.0} rozlane={(float)_spills / _bot:0.0}" : "")}{why}");
        _n = _won = _caught = _time = _puffs = _tricks = _visits = _cups = _spills = 0; _left = _susp = _stars = 0; _why.Clear();
        if (_just < 0 && ++_lv < Levels.All.Length) return;
        _lv = Math.Max(0, _just); _si++;
    }

    // Automatyka: jak regulator zachowuje się pod botem
    float _lvSum, _lvTime, _hotTime, _hotSusp, _coldSusp, _suspWas, _endLevel;
    int _bouts, _skips;
    bool _wroteWas, _usedNow;

    void Watch(GameState s)
    {
        float d = Mathf.Max(0f, s.Suspicion - _suspWas);
        bool hot = G.R.Level > RegulatorState.Known, writes = s.Teacher is TeacherState.Writing or TeacherState.Pausing;
        _suspWas = s.Suspicion;
        if (d < 0.2f) { if (hot) _hotSusp += d; else _coldSusp += d; }
        _lvSum += G.R.Level; _lvTime++; if (hot) _hotTime++;
        if (writes && !_wroteWas) { _bouts++; _usedNow = false; }
        _usedNow |= writes && s.Inhaling;
        if (!writes && _wroteWas && !_usedNow) _skips++;
        _wroteWas = writes;
    }

    string Tuning()
    {
        if (_lvTime == 0f) return "";
        string t = $"  czujnosc={_lvSum / _lvTime:0.00} powyzej progu={100f * _hotTime / _lvTime:0}% czasu, podejrzenia/min: nad={3600f * _hotSusp / Mathf.Max(1f, _hotTime):0.00} pod={3600f * _coldSusp / Mathf.Max(1f, _lvTime - _hotTime):0.00}, pisan={(float)_bouts / _bot:0.0} bez wdechu={(float)_skips / _bot:0.0}, przy wpadce={_endLevel / Mathf.Max(1, _caught):0.00}";
        _lvSum = _lvTime = _hotTime = _hotSusp = _coldSusp = _endLevel = 0f; _bouts = _skips = 0;
        return t;
    }

    readonly Dictionary<string, int> _why = new();
}
