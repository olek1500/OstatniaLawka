using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace OstatniaLawka;

/// Tryb testowy, tylko z linii poleceń:
///   godot --path . -- --shots=KATALOG            zrzuty kluczowych scen
///   godot --headless --path . -- --bot=200       bot rozgrywa po 200 lekcji na poziom i drukuje statystyki
public sealed class Dev
{
    readonly Game _g;
    readonly string? _shots;
    readonly int _bot;
    public int Seed = 7;
    bool _final;   // --final przechodzi wszystkie zakończenia bez okna
    string? _only; // --only=14,15 robi tylko zrzuty o tych początkach nazw

    Dev(Game g, string? shots, int bot) { _g = g; _shots = shots; _bot = bot; }

    public static Dev? FromArgs(Game g)
    {
        string? shots = null, only = null; int bot = 0; bool final = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--shots=")) shots = a[8..];
            if (a.StartsWith("--only=")) only = a[7..];
            if (a == "--final") final = true;
            if (a.StartsWith("--bot=")) bot = int.Parse(a[6..], CultureInfo.InvariantCulture);
        }
        return shots == null && bot == 0 && !final ? null : new Dev(g, shots, bot) { _only = only, _final = final };
    }

    public void Start()
    {
        _g.GetViewport().GuiDisableInput = true; // klawisze człowieka nie mieszają w teście
        if (_shots != null) BuildShots();
    }

    public void Frame(float dt)
    {
        if (_final) { RunFinales(); _g.GetTree().Quit(); _final = false; return; }
        if (_shots != null) ShotFrame();
        else if (_bot > 0) BotFrame();
    }

    // ---------- zrzuty ----------
    readonly List<(string name, Action setup, float simulate)> _list = new();
    int _i = -1, _wait;

    void Sim(float seconds) { for (float t = 0; t < seconds; t += 1f / 60f) _g.Step(1f / 60f); }
    static void Keys(bool inhale = false, bool exhale = false, bool duck = false, bool fan = false)
    { G.In.Inhale = inhale; G.In.Exhale = exhale; G.In.Duck = duck; G.In.Fan = fan; G.In.Look = Vector2.Zero; G.In.WindowPressed = false; G.In.Tube = false; G.In.PouchPressed = false; G.In.Answer = 0; }

    void Play(int level) { Keys(); _g.StartLevel(level); Sim(3f); _g.SetPhase(GamePhase.Playing); Sim(0.5f); }

    /// Przewija od razu do epilogu i czeka, aż zniknie czarny ekran.
    void Teach()
    {
        Keys();
        _g.PlayFinale(EndingKind.Zastepstwo);
        _g.Finale.RestartEpilogue();
        while (G.S.Phase != GamePhase.Epilogue) _g.Step(1f / 60f);
        Sim(1.2f);
    }

    void LookAtKid()
    {
        for (int i = 0; i < 12; i++)
        {
            Vector3 f = G.S.CameraForward, to = _g.Students.RookieHead - G.S.CameraPos;
            G.In.Look = new Vector2((Mathf.Atan2(f.X, f.Z) - Mathf.Atan2(to.X, to.Z)) * 500f, 0f);
            _g.Step(1f / 60f);
        }
        G.In.Look = Vector2.Zero;
    }

    /// Pilnuje klasy: czeka na wdech, odwraca się i celuje w ławkę. delay i hand opisują, jak bardzo jest człowiekiem.
    bool CatchKid(float delay = 0f, float hand = 1f)
    {
        float heard = 0f, look = 0f;
        while (G.S.Phase == GamePhase.Epilogue)
        {
            bool busy = _g.Students.Rookie is RookieAct.Inhale or RookieAct.Hold or RookieAct.Exhale;
            heard = busy ? heard + 1f / 60f : 0f;
            if (heard > delay) look = 0.9f;
            look -= 1f / 60f;
            Keys(inhale: look <= 0f, exhale: look > 0f);
            var f = G.S.CameraForward;
            if (look > 0f && f.Z > 0.7f)
            {
                var to = _g.Students.RookieHead - G.S.CameraPos;
                G.In.Look = new Vector2(Mathf.Clamp((Mathf.Atan2(f.X, f.Z) - Mathf.Atan2(to.X, to.Z)) * 500f * hand, -40f * hand, 40f * hand), 0f);
            }
            _g.Step(1f / 60f);
        }
        Keys();
        return G.S.Suspicion >= 1f;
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
        Teach(); bool a = CatchKid(); Sim(5f); G.In.Answer = 1; Sim(0.1f); Keys(); Finish($"zlapany={a}, uwaga", 1);
        Teach(); a = CatchKid(); Sim(5f); G.In.Answer = 2; Sim(0.1f); Keys(); Finish($"zlapany={a}, nic nie widzialem", 1);
        Teach(); Keys(inhale: true); while (G.S.Phase == GamePhase.Epilogue) _g.Step(1f / 60f); GD.Print($"tablica={G.S.BoardProgress:0.00}"); Finish("niezlapany", 1);
        Keys(); _g.PlayFinale(EndingKind.Zastepstwo); Finish("calosc bez grania", 1);
        Keys(); _g.PlayFinale(EndingKind.Rzucilem); Finish("rzucilem", 2);
        Keys(); _g.PlayFinale(EndingKind.Wrzesien); Finish("wrzesien", 4);
        // czy gra sama trafia we właściwe zakończenie
        void Check(string what, bool ok) => GD.Print($"{(ok ? "OK  " : "BLAD")} {what} (faza={G.S.Phase}, {G.F.Big})");
        void Exam(bool touch, bool right)
        {
            Play(4);
            if (touch) Bus.RaiseInhaleStarted();
            if (right) Bus.RaiseQuestionAnswered(AnswerResult.Right);
            G.S.TimeLeft = 0.05f;
            Sim(0.3f);
        }
        SaveData.ExamFails = 0; SaveData.Endings = 0;
        Exam(false, true); Check("czysty egzamin -> Rzucilem", G.S.Phase == GamePhase.Ending && G.F.Big == "Egzamin zdany"); _g.ToMenu();
        Exam(false, false); Check("bez odpowiedzi -> zwykle oblanie", G.S.Phase == GamePhase.TimeUp && SaveData.ExamFails == 1);
        Exam(true, true); Check("buch na egzaminie -> zwykle oblanie", G.S.Phase == GamePhase.TimeUp && SaveData.ExamFails == 2);
        Bus.RaiseUiRestart(); Check("druga powtorka -> egzamin", G.S.Phase == GamePhase.Intro);
        Exam(true, false); Bus.RaiseUiRestart(); Sim(0.1f); Check("trzecia powtorka -> Wrzesien", G.S.Phase == GamePhase.Ending && G.F.Big == "Wrzesień" && SaveData.ExamFails == 0); _g.ToMenu();
        Play(4); Bus.RaiseUiNext(); Check("po egzaminie -> Zastepstwo", G.S.Phase == GamePhase.Ending && _g.Finale.Cam.Current); _g.ToMenu();
        Play(1); Bus.RaiseUiNext(); Check("po zwyklej lekcji -> sklepik", G.S.Phase == GamePhase.Shop); _g.ToMenu();
        Teach(); Keys(inhale: true); Sim(2f); float b0 = G.S.BoardProgress; _g.PauseNow(); Sim(1f); Check("pauza w epilogu", G.S.Phase == GamePhase.Paused);
        Bus.RaiseUiResume(); Check("powrot do epilogu", G.S.Phase == GamePhase.Epilogue && G.S.BoardProgress == b0 && b0 > 0.01f);
        _g.PauseNow(); Bus.RaiseUiRestart(); Keys(); Sim(0.5f); Check("od nowa w epilogu", G.S.Phase == GamePhase.Epilogue && G.S.BoardProgress < 0.01f); _g.ToMenu();
        Check("menu po epilogu", G.S.Phase == GamePhase.Menu && G.Level == Levels.All[4] && _g.Player.Cam.Current);
        Play(0); Check("zwykla lekcja po wszystkim", G.S.Phase == GamePhase.Playing && _g.Player.Cam.Current && _g.Teacher.Visible); _g.ToMenu();
        // ile zajmuje złapanie przy różnych ziarnach
        foreach (var (who, delay, hand) in new[] { ("idealny", 0f, 1f), ("czlowiek", 0.35f, 0.5f), ("spozniony", 0.8f, 0.4f) })
        {
            int won = 0; float sum = 0f, board = 0f;
            for (int i = 0; i < 40; i++)
            {
                G.Rng = new Random(i);
                Teach();
                float t0 = G.S.TimeLeft;
                bool c = CatchKid(delay, hand);
                board += G.S.BoardProgress;
                if (c) { won++; sum += t0 - G.S.TimeLeft; }
            }
            GD.Print($"epilog, {who}: zlapany {won}/40, srednio po {(won > 0 ? sum / won : 0):0} s, tablica {board / 40:0.00}");
        }
    }

    void BuildShots()
    {
        SaveData.Unlocked = 5;
        Inventory.Set(ItemId.Tube, 1); Inventory.Set(ItemId.Pellets, 5); Inventory.Set(ItemId.Pouches, 3); Inventory.Money = 180;
        _list.Add(("01_menu", () => { Keys(); _g.ToMenu(); }, 2.5f));
        _list.Add(("02_intro", () => { Keys(); _g.StartLevel(0); }, 1.6f));
        _list.Add(("03_pisze", () => Play(0), 2.5f));
        _list.Add(("04_wdech", () => { Play(0); Keys(inhale: true); }, 1.6f));
        _list.Add(("05_chmura", () => { Play(0); Keys(inhale: true); Sim(2.2f); Keys(exhale: true); }, 0.9f));
        _list.Add(("06_skan_dym", () => { Play(1); Keys(inhale: true); Sim(2.2f); Keys(exhale: true); Sim(0.8f); Keys(); _g.Teacher.DebugForce(TeacherState.Scanning); }, 0.9f));
        _list.Add(("07_schylony", () => { Play(2); Keys(duck: true); }, 1.0f));
        _list.Add(("08_macha", () => { Play(2); Keys(inhale: true); Sim(2.2f); Keys(exhale: true); Sim(0.9f); Keys(fan: true); }, 0.7f));
        _list.Add(("09_spacer", () => { Play(3); _g.Teacher.DebugForce(TeacherState.Walking); }, 2.4f));
        _list.Add(("10_kapus", () => { Play(3); G.In.Look = new Vector2(300, 0); _g.Step(1f / 60f); Keys(); _g.Students.DebugSnitch(); }, 1.2f));
        _list.Add(("11_okno", () => { Play(1); G.In.WindowPressed = true; _g.Step(1f / 60f); Keys(); G.In.Look = new Vector2(-560, 0); _g.Step(1f / 60f); Keys(); }, 1.2f));
        _list.Add(("12_zlapany", () => { Play(4); G.S.Suspicion = 0.999f; Keys(inhale: true); Sim(0.5f); _g.Teacher.DebugForce(TeacherState.Scanning); }, 1.15f));
        _list.Add(("13_uwaga", () => { }, 2.5f));
        // Stały czas od wykrycia, bez pomijania biegu przez DebugForce(Catching).
        void Chase(int level) { Play(level); _g.SetPhase(GamePhase.Caught); }
        _list.Add(("13a_sprint", () => Chase(4), 1.15f));
        _list.Add(("13b_blysk", () => Chase(4), 1.5f));
        _list.Add(("13c_bez_okularow", () => Chase(2), 1.5f));
        _list.Add(("14_wygrana", () => { Play(0); G.S.Goal = 1f; G.S.GoalReached = true; G.S.Score = 640; }, 4f));
        _list.Add(("15_dzwonek", () => { Play(2); G.S.TimeLeft = 0.1f; }, 4f));
        _list.Add(("16_pauza", () => { Play(1); _g.SetPhase(GamePhase.Paused); }, 0f));
        for (int l = 1; l < 5; l++)
        {
            int lv = l;
            _list.Add(($"2{lv}_poziom", () => { Play(lv); _g.Teacher.DebugForce(TeacherState.Scanning); Sim(0.5f); Bus.RaiseTeacherSaid(G.Level.ScanLines[1]); }, 0.4f));
        }
        (string id, int level, float after, float look)[] ev =
        {
            ("telefon", 0, 1.6f, 200), ("pytanie", 0, 2f, 100), ("spozniony", 0, 2.6f, 250), ("radiowezel", 2, 1.5f, 100), ("przeciag", 2, 0.7f, 0), ("prad", 3, 2f, 0),
            ("golab", 1, 2.5f, -560), ("kartkowka", 2, 4f, 100), ("slajdy", 1, 3f, 0), ("czajnik", 2, 3f, -200), ("czujnik", 3, 2f, 0), ("odpowiedz", 4, 2f, 0),
        };
        foreach (var e in ev)
        {
            var x = e;
            _list.Add(($"3_{x.id}", () => { Play(x.level); _g.Events.Force(x.id); while (G.EventWarn > 0f) _g.Step(1f / 60f); G.In.Look = new Vector2(x.look, 0); _g.Step(1f / 60f); Keys(); }, x.after));
        }
        _list.Add(("3_zslajdy_dym", () => { Play(1); _g.Events.Force("slajdy"); Sim(2.5f); Keys(inhale: true); Sim(2.3f); Keys(exhale: true); Sim(0.9f); Keys(); }, 0.6f));
        _list.Add(("4_spluwka", () => { Play(3); G.In.Look = new Vector2(330, 0); _g.Step(1f / 60f); Keys(); G.In.Tube = true; }, 0.8f));
        _list.Add(("4_ogluszony", () => { Play(3); G.In.Look = new Vector2(300, 0); _g.Step(1f / 60f); Keys(); for (int i = 0; i < 12; i++) if (_g.Students.IsSnitch(i)) { _g.Students.HitByPellet(i); break; } }, 1.6f));
        _list.Add(("4_saszetka", () => { Play(3); G.In.PouchPressed = true; _g.Step(1f / 60f); Keys(); }, 0.5f));
        _list.Add(("5_sklepik", () => { Keys(); Inventory.Money = 180; _g.OpenShop(2); }, 2.5f));
        _list.Add(("5_sklepik_wybor", () => { Bus.RaiseUiShopHover(ItemId.Tube); }, 1f));
        _list.Add(("6_zostanie", () => { Keys(); _g.PlayFinale(EndingKind.Zastepstwo); }, 4.4f));
        _list.Add(("6_wdech", () => { Keys(); _g.PlayFinale(EndingKind.Zastepstwo); }, 10.4f));
        _list.Add(("6_komisja", () => { Keys(); _g.PlayFinale(EndingKind.Zastepstwo); }, 13.2f));
        _list.Add(("6_lata", () => { Keys(); _g.PlayFinale(EndingKind.Zastepstwo); while (G.F.Big == "") _g.Step(1f / 60f); }, 1.5f));
        _list.Add(("6_tablica", () => { Teach(); Keys(inhale: true); }, 9f));
        _list.Add(("6_sala", () => { Teach(); while (_g.Students.Rookie != RookieAct.Inhale) _g.Step(1f / 60f); Sim(0.5f); Keys(exhale: true); Sim(0.3f); LookAtKid(); }, 0.03f));
        _list.Add(("6_wybor", () => { Teach(); CatchKid(); }, 5.2f));
        _list.Add(("6_napisy", () => { Teach(); CatchKid(); Sim(5f); G.In.Answer = 2; Sim(0.1f); Keys(); while (G.F.Music <= 0f) _g.Step(1f / 60f); }, 4.5f));
        _list.Add(("6_kosz", () => { Keys(); _g.PlayFinale(EndingKind.Rzucilem); while (!_g.Shop.Tossing) _g.Step(1f / 60f); }, 0.4f));
        _list.Add(("6_drozdzowka", () => { Keys(); _g.PlayFinale(EndingKind.Rzucilem); while (!_g.Shop.Tossed) _g.Step(1f / 60f); }, 5.4f));
        _list.Add(("6_dym_z_ust", () => { Teach(); Keys(inhale: true); while (G.S.Phase == GamePhase.Epilogue) _g.Step(1f / 60f); }, 6f));
        _list.Add(("6_karta", () => { Keys(); _g.PlayFinale(EndingKind.Rzucilem); while (!G.F.Big.StartsWith("Rzuci")) _g.Step(1f / 60f); }, 1.5f));
        _list.Add(("6_xpauza", () => { Teach(); Keys(inhale: true); Sim(6f); _g.PauseNow(); }, 0f));
        _list.Add(("6_xwygrana", () => { Play(4); G.S.Goal = 1f; G.S.GoalReached = true; G.S.Score = 640; }, 4f));
        _list.Add(("6_xmenu", () => { Keys(); SaveData.Endings = 1; SaveData.Unlocked = 5; _g.ToMenu(); }, 2.5f));
        _list.Add(("6_wrzesien", () => { Keys(); _g.PlayFinale(EndingKind.Wrzesien); }, 7.5f));
        _list.Add(("6_kapus", () => { Keys(); _g.PlayFinale(EndingKind.Wrzesien); }, 12.4f));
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
        if (++_i >= _list.Count) { _g.GetTree().Quit(); return; }
        _list[_i].setup();
        Sim(_list[_i].simulate);
        _wait = _list[_i].name.StartsWith("1") && _list[_i].simulate >= 2.5f ? 260 : 45;
    }

    // ---------- boty ----------
    /// skill 0 = początkujący (wolny refleks), 1 = dobry gracz
    sealed class Bot
    {
        public float Skill;
        float _react, _hold, _target, _think;
        bool _danger;
        public void Think(float dt)
        {
            var s = G.S;
            Keys();
            bool away = s.Teacher == TeacherState.Distracted && s.Watch < 0.1f;
            bool dangerNow = (s.Teacher != TeacherState.Writing && !away) || s.SnitchWatching || s.Mod.Crowd > 0f || (G.Event is { Good: false } && G.EventWarn < 1.2f);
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
            if (!s.GoalReached && s.Lung < _target) G.In.Inhale = true;
        }
    }

    readonly List<string> _log = new();
    readonly float[] _skills = { 0f, 0.5f, 1f };
    int _si, _lv, _n, _won, _caught, _time, _puffs, _nodes0;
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
        float peak = 0;
        for (int f = 0; f < 60 * 140 && G.S.Phase is GamePhase.Intro or GamePhase.Playing; f++)
        {
            if (G.S.Phase == GamePhase.Playing) bot.Think(1f / 60f);
            _g.Step(1f / 60f);
            var s = G.S;
            peak = Mathf.Max(peak, s.Suspicion);
            if (float.IsNaN(s.Smoke + s.Suspicion + s.Gaze + s.Lung) || s.Lung < -0.001f || s.Lung > 1.001f || s.Gaze is < 0 or > 1.001f || s.Smoke is < 0 or > 1.001f)
                throw new Exception($"Zły stan: poziom {_lv} próba {_n} lung={s.Lung} gaze={s.Gaze} dym={s.Smoke}");
        }
        _susp += peak; _puffs += G.S.Puffs;
        if (G.S.Phase == GamePhase.Won) { _won++; _left += G.S.TimeLeft; _stars += Results.Stars; }
        else if (G.S.Phase == GamePhase.Caught) { _caught++; _why[G.S.CaughtReason] = _why.GetValueOrDefault(G.S.CaughtReason) + 1; }
        else _time++;

        if (++_n < _bot) return;
        string why = "";
        foreach (var (r, c) in _why) why += $" [{c}x {r}]";
        _log.Add($"skill={_skills[_si]:0.0} poziom={_lv + 1}  wygrane={100f * _won / _bot:0}%  zlapany={100f * _caught / _bot:0}%  czas={100f * _time / _bot:0}%  buchy={(float)_puffs / _bot:0.0}  zapas={(_won > 0 ? _left / _won : 0):0}s  szczyt={_susp / _bot:0.00}  gwiazdki={(_won > 0 ? _stars / _won : 0):0.0}{why}");
        _n = _won = _caught = _time = _puffs = 0; _left = _susp = _stars = 0; _why.Clear();
        if (++_lv < Levels.All.Length) return;
        _lv = 0; _si++;
    }

    readonly Dictionary<string, int> _why = new();
}
