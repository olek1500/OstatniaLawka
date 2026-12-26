using System;
using Godot;

namespace OstatniaLawka;

/// Testy gry jednym ciągiem: oceny i średnia, droga od przyjazdu do zakończenia, zapis w połowie i stare zapisy.
public sealed partial class Dev
{
    void RunTerm()
    {
        void Check(string what, bool ok) => GD.Print($"{(ok ? "OK  " : "BLAD")} ciag: {what} (faza={G.S.Phase}, lekcja={G.Level.Index}, srednia={SaveData.Average:0.000}, {G.F.Big})");

        // Zalicza lekcję i patrzy na wynik.
        void Pass(int level) { Play(level); if (G.X.On) G.X.Right = ExamState.Pass; _g.Rules.ForceWin(); _g.SetPhase(GamePhase.Won); Sim(0.2f); }

        // Przewija scenę, aż się skończy albo stanie na wyborze profesora. Zwraca, czy był; answer: 0 zostawia go bez odpowiedzi. Guferowi w knajpie zawsze odmawia.
        bool Watch(int answer = 0)
        {
            bool asked = false;
            for (int f = 0; f < 60 * 240 && G.S.Phase == GamePhase.Ending; f++)
            {
                if (_g.Finale.Choosing && _g.Pub.Visible) G.In.Answer = 1;
                else if (_g.Finale.Choosing) { asked = true; if (answer == 0) return true; G.In.Answer = answer; }
                else if (f % 30 == 0) _g.Finale.Skip();
                _g.Step(1f / 60f);
                G.In.Answer = 0;
            }
            return asked;
        }

        Keys(); Mode.Now = Difficulty.Normal;

        // --- średnia ---
        bool maths = SaveData.Shown(3.96f) == "3,9" && SaveData.Shown(3.875f) == "3,8" && SaveData.Shown(4f) == "4,0" && SaveData.Shown(4.2f) == "4,2" && SaveData.Shown(5f) == "5,0" && SaveData.GradeText(SaveData.StayFrom) == "4,0";
        SaveData.DebugGrades(); maths &= SaveData.Average == 0f && !SaveData.MayStay;
        SaveData.DebugGrades(3, 0, 1); maths &= SaveData.Average == 4f && SaveData.MayStay;
        Check("srednia zaokragla sie w dol, a lekcje bez oceny sie nie licza", maths);
        int wrong = 0;
        for (int three = 0; three <= 8; three++)
            for (int one = 0; three + one <= 8; one++)
                for (int two = three + one == 0 ? 1 : 0; three + one + two <= 8; two++)
                {
                    var st = new int[three + two + one];
                    for (int i = 0; i < st.Length; i++) st[i] = i < three ? 3 : i < three + two ? 2 : 1;
                    SaveData.DebugGrades(st);
                    bool four = three >= one;      // piątek nie mniej niż trójek
                    if (SaveData.MayStay != four || string.CompareOrdinal(SaveData.AverageText, "4,0") >= 0 != four) wrong++;
                }
        Check($"prog 4,0 i pokazywana srednia mowia to samo dla kazdych ocen (bledow {wrong})", wrong == 0);

        // --- droga przez semestr ---
        SaveData.Endings = 0; SaveData.Wipe(); _g.ToMenu();
        Bus.RaiseUiNewGame(); Sim(0.2f);
        Check("nowa gra zaczyna sie scena przyjazdu", G.S.Phase == GamePhase.Ending && !SaveData.Arrived);
        _g.ToMenu(); Bus.RaiseUiContinue(); Sim(0.2f);
        Check("ucieczka z przyjazdu niczego nie zalicza, scena leci od nowa", G.S.Phase == GamePhase.Ending && !SaveData.Arrived);
        Watch(); Check("po przyjezdzie pierwsza lekcja", G.S.Phase == GamePhase.Intro && G.Level.Index == 0 && SaveData.Arrived);
        for (int i = 0; i < Last; i++)
        {
            Pass(i);
            Bus.RaiseUiRestart(); bool stays = G.S.Phase == GamePhase.Won;
            _g.ToMenu(); Bus.RaiseUiContinue();
            if (i == Wf)
            {
                Check("po WF kontynuuj wprowadza kapusia", G.S.Phase == GamePhase.Ending && !SaveData.KapusSeen);
                _g.ToMenu(); Bus.RaiseUiContinue(); Watch();
                Check("po przerwaniu i przewinieciu sceny wracamy do termodynamiki", SaveData.KapusSeen && G.Level.Index == i + 1);
            }
            bool on = G.S.Phase == GamePhase.Intro && G.Level.Index == i + 1 && SaveData.Current == i + 1;
            Play(i); _g.SetPhase(GamePhase.Won); Bus.RaiseUiNext();
            bool scene = G.S.Phase == GamePhase.Ending == (i == Xmas);
            Watch(); bool shop = G.S.Phase == GamePhase.Shop && _g.Pending == i + 1;
            Bus.RaiseUiLeaveShop(); bool next = G.S.Phase == GamePhase.Intro && G.Level.Index == i + 1;
            Check($"po lekcji {i + 1} sklepik i lekcja {i + 2}, powtorzyc sie nie da", stays && on && scene && shop && next);
        }
        Play(3); G.S.TimeLeft = 0.05f; Sim(0.3f); Bus.RaiseUiRestart();
        Check("oblana lekcje mozna powtorzyc", G.S.Phase == GamePhase.Intro && G.Level.Index == 3);

        // --- egzamin i próg ---
        SaveData.DebugGrades(2, 2, 2, 2, 2, 2, 2); SaveData.Endings = 0;
        Pass(Last); bool low = SaveData.Stars(Last) == 1 && !SaveData.MayStay; Bus.RaiseUiNext(); bool offered = Watch(1);
        Check($"same czworki i trojka z egzaminu: bez propozycji, od razu piwo", low && !offered && G.S.Phase == GamePhase.Menu && SaveData.Seen(EndingKind.Piwo) && !SaveData.Seen(EndingKind.Zastepstwo) && SaveData.Finished);
        SaveData.DebugGrades(3, 2, 2, 2, 2, 2, 2); SaveData.Endings = 0;
        Pass(Last); bool even = SaveData.Average == 4f; Bus.RaiseUiNext(); offered = Watch();
        Check("rowno 4,0: profesor proponuje", even && offered && G.S.Phase == GamePhase.Ending);
        _g.ToMenu(); bool open = !SaveData.Finished && SaveData.Arrived && SaveData.Current == -1; Bus.RaiseUiContinue(); offered = Watch(2);
        Check("ucieczka przed wyborem niczego nie konczy, kontynuuj wraca do sceny, wybor piwa", open && offered && SaveData.Finished && SaveData.Seen(EndingKind.Piwo) && !SaveData.Seen(EndingKind.Zastepstwo));
        SaveData.DebugGrades(2, 2, 2, 2, 2, 2, 2, 2); Bus.RaiseUiContinue(); offered = Watch(1);
        Check("zostaje i semestr skonczony", offered && SaveData.Finished && SaveData.Seen(EndingKind.Zastepstwo) && G.S.Phase == GamePhase.Menu);

        // --- rzuciłem, przerwane w połowie ---
        SaveData.DebugGrades(1, 1, 1, 1, 1, 1, 1); SaveData.Endings = 1 << (int)EndingKind.Piwo;
        Exam(10, true); Sim(0.1f); bool quit = G.F.Big == "Egzamin zdany"; _g.ToMenu(); quit &= SaveData.Quit && !SaveData.Finished;
        Bus.RaiseUiContinue(); Sim(0.1f); quit &= G.F.Big == "Egzamin zdany"; offered = Watch();
        Check("przerwane Rzucilem wraca po kontynuuj", quit && !offered && SaveData.Seen(EndingKind.Rzucilem) && SaveData.Finished);

        // --- nowa gra po wszystkim ---
        SaveData.DebugGrades(3, 1, 2, 3, 3, 3, 3); SaveData.Record(Last, 777, 3); SaveData.Finished = SaveData.Quit = true; SaveData.Endings = 1 << (int)EndingKind.Zastepstwo;
        Inventory.Money = 300; Inventory.Set(ItemId.Coil, 2); Inventory.Set(ItemId.Pouches, 4);
        Bus.RaiseUiNewGame();
        bool clean = G.S.Phase == GamePhase.Ending && !SaveData.Arrived && !SaveData.Finished && !SaveData.Quit && SaveData.Current == 0 && SaveData.Average == 0f && SaveData.Unlocked == 1 && Inventory.Money == SaveData.StartMoney;
        foreach (var it in Inventory.Shop) clean &= Inventory.Has(it.Id) == 0;
        Check("nowa gra czysci oceny, kase i plecak, a zakonczenia i rekordy zostaja", clean && SaveData.Seen(EndingKind.Zastepstwo) && SaveData.Best(Last) >= 777);
        _g.ToMenu();

        // --- zapis ---
        const string path = "user://test_ciagu.cfg";
        void Trip() { SaveData.Save(path); SaveData.Endings = 0; SaveData.DebugGrades(); SaveData.Arrived = SaveData.Finished = SaveData.Quit = false; SaveData.Load(path); }
        Semester(2, 2, 2, 2);
        Play(Wf); _g.SetPhase(GamePhase.Won); Bus.RaiseUiNext();
        Check("po WF scena przed sklepikiem", G.S.Phase == GamePhase.Ending && !SaveData.KapusSeen);
        Sim(40);
        Check("po rozmowie sklepik przed termodynamika", G.S.Phase == GamePhase.Shop && _g.Pending == Wf + 1 && SaveData.KapusSeen);
        Bus.RaiseUiLeaveShop();
        Play(Wf + 1);
        Bus.RaisePelletHit(PelletTarget.Teacher, -1, Vector3.Zero);
        Check("chybienie nie daje plastra", !SaveData.KapusPlaster(Auto));
        Bus.RaisePelletHit(PelletTarget.Snitch, 0, Vector3.Zero);
        Trip();
        Play(Wf + 1);
        Check("scena i trafienie w zapisie, na tej samej lekcji jeszcze bez plastra", SaveData.KapusSeen && !_g.Students.DebugSnitchModel.Plaster);
        Play(Auto);
        Check("plaster na automatyce", _g.Students.DebugSnitchModel.Plaster);
        Bus.RaisePelletHit(PelletTarget.Snitch, 0, Vector3.Zero);
        Play(Auto);
        Check("plaster zostaje po ponowieniu", _g.Students.DebugSnitchModel.Plaster);
        Play(Last);
        Check("bez plastra po przerwie na wigilie", !_g.Students.DebugSnitchModel.Plaster);
        SaveData.NewRun();
        Check("nowy semestr czysci znajomosc i trafienie", !SaveData.KapusSeen && !SaveData.KapusPlaster(Auto));
        SaveData.DebugGrades(3, 2, 1); SaveData.Endings = 1; Trip();
        bool half = SaveData.Arrived && !SaveData.Finished && !SaveData.Quit && SaveData.Current == 3 && SaveData.Average == 4f && SaveData.Endings == 1;
        SaveData.DebugGrades(2, 2, 2, 2, 2, 2, 2, 2); SaveData.Quit = true; Trip(); half &= SaveData.Quit && !SaveData.Finished && SaveData.Current == -1;
        SaveData.Finished = true; Trip(); half &= SaveData.Finished;
        SaveData.NewRun(); Trip(); half &= !SaveData.Arrived && !SaveData.Finished && SaveData.Current == 0;
        Check("zapis pamieta miejsce w semestrze, przyjazd i koniec", half);

        // zapisy sprzed gry jednym ciągiem (wersja 3: siedem lekcji, bez Wigilii)
        void Old(int unlocked, int endings, params int[] stars)
        {
            var f = new ConfigFile();
            f.SetValue("gra", "wersja", 3); f.SetValue("gra", "odblokowane", unlocked); f.SetValue("gra", "zakonczenia", endings);
            for (int i = 0; i < stars.Length; i++) f.SetValue("wyniki", $"gwiazdki{i}", stars[i]);
            f.Save(path); SaveData.Load(path);
        }
        Old(1, 0); bool old = !SaveData.Arrived && !SaveData.Finished && SaveData.Current == 0;
        Old(4, 0, 2, 2, 1); old &= SaveData.Arrived && !SaveData.Finished && SaveData.Current == 3;
        Old(7, 0, 2, 2, 2, 2, 2, 2); old &= SaveData.Arrived && !SaveData.Finished && SaveData.Current == Xmas && SaveData.NextFrom(Xmas + 1) == Last;
        Old(7, 1, 2, 2, 2, 2, 2, 2, 3); old &= SaveData.Arrived && SaveData.Finished;
        Check("stary zapis: swiezy od przyjazdu, w toku od swojej lekcji, po zakonczeniu tylko nowa gra", old);

        // egzamin zdany, zanim doszła Wigilia, a zakończenia jeszcze nie było: Wigilia do nadrobienia, potem od razu zakończenie
        Old(7, 0, 2, 2, 2, 2, 2, 2, 3); bool gap = !SaveData.Finished && SaveData.Current == Xmas && SaveData.NextFrom(Xmas + 1) == -1;
        Bus.RaiseUiContinue(); gap &= G.Level.Index == Xmas; Pass(Xmas); Bus.RaiseUiNext();
        offered = Watch(); Check("luka po Wigilii: po niej od razu zakonczenie", gap && offered); _g.ToMenu();
        SaveData.DebugGrades(2, 2, 0, 2, 2); Bus.RaiseUiContinue(); gap = G.Level.Index == Lib; Pass(Lib); Bus.RaiseUiNext();
        Check("luka po bibliotece: po niej pierwsza niezaliczona", gap && G.S.Phase == GamePhase.Shop && _g.Pending == Auto); _g.ToMenu();
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        SaveData.Endings = 0; SaveData.Wipe();
    }
}
