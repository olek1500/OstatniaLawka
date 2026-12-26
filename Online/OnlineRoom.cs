using Godot;
using System;
using System.Linq;

namespace OstatniaLawka;

/// Multiplayer: lobby na kartce i runda w prawdziwej sali z gry solo. Widok sali i sterowanie są w ClassView.cs.
public partial class OnlineRoom : Node3D
{
    readonly Game _game;
    ClassLink? _link;
    readonly CanvasLayer _layer = new() { Layer = 15 };
    readonly LineEdit _ip = new() { PlaceholderText = "Wklej kod od znajomego", MaxLength = 100 };
    PanelContainer _paper = null!;
    Label _title = null!, _help = null!, _status = null!;
    InkButton _host = null!, _join = null!, _start = null!, _back = null!;
    readonly InkButton[] _places = new InkButton[5];
    HBoxContainer _row = null!;
    InkButton _copy = null!;
    float _copied;
    HBoxContainer _maps = null!, _options = null!, _details = null!, _events = null!;
    readonly InkButton[] _mapTabs = new InkButton[LessonMatch.Maps], _event = new InkButton[4];
    InkButton _task = null!, _hallBtn = null!, _whoLeads = null!, _more = null!, _device = null!, _rivalry = null!, _snitchBtn = null!, _rate = null!, _swap = null!;
    Label _rule = null!, _summary = null!;
    bool _open;                 // rozwinięte szczegóły sali
    int _lead;                  // kto ostatnio dostał prowadzenie z „Zamień role”
    float _escT;
    Difficulty _difficulty;
    byte _playingLevel;
    bool _wasCoop;
    static readonly string[] MapName = { "Sala", "Biblioteka", "WF", "Wigilia" };
    static readonly string[] EventName = { "Gość", "Lista", "Awaria", "Światło" }, EventLong = { "gość przy drzwiach", "lista obecności", "awaria rzutnika", "zgaszone światło" };
    static readonly string[] RateName = { "brak", "rzadko", "zwykle", "często" };

    // Runda: celownik, czas i krótkie podpowiedzi. Student ma do tego zwykły HUD z gry solo.
    Control _hud = null!;
    Label _aim = null!, _tag = null!, _note = null!, _hint = null!;
    float _noteT;
    bool _playing;
    byte _round;

    // Plecak z gry solo czeka poza salą: w multiplayerze każdy gra tym samym sprzętem. Nic z tego nie trafia do zapisu.
    readonly int[] _bag = new int[6];
    bool _stashed;

    public OnlineRoom(Game game) { _game = game; }

    public void Open()
    {
        AddChild(_layer);
        var root = UiKit.Full(new Control { Theme = UiKit.SharedTheme, MouseFilter = Control.MouseFilterEnum.Ignore });
        _layer.AddChild(root);
        var shade = UiKit.Full(new ColorRect { Color = new Color(0.06f, 0.09f, 0.17f, 0.6f) });
        root.AddChild(shade);
        _paper = UiKit.Place(new PanelContainer(), 0.5f, 0.5f, -480, -390, 960, 780);
        _paper.GrowVertical = Control.GrowDirection.Both;       // wynik czterech osób jest dłuższy niż opis lekcji
        _paper.AddThemeStyleboxOverride("panel", UiKit.PaperBox(UiKit.Paper, 40, 26));
        shade.AddChild(_paper);
        var box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 8);
        _paper.AddChild(box);
        Label Text(int size, Color ink, Font font)
        {
            var label = UiKit.Lbl("", size, ink, font);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            box.AddChild(label);
            return label;
        }
        _title = Text(38, UiKit.Ink, UiKit.HandBold);
        _help = Text(21, UiKit.InkSoft, UiKit.Plain);
        _host = UiKit.Btn("Utwórz lobby", true, () => ConnectTo(null));
        box.AddChild(_host);
        _ip.CustomMinimumSize = new Vector2(0, 52);
        _ip.Alignment = HorizontalAlignment.Center;
        _ip.TextSubmitted += _ => Join();
        box.AddChild(_ip);
        _join = UiKit.Btn("Dołącz kodem", true, Join);
        box.AddChild(_join);
        _copy = UiKit.Btn("Kopiuj zaproszenie", true, () =>
        {
            if (_link == null || _link.Invite == "") return;
            DisplayServer.ClipboardSet(_link.Invite);
            _copied = 2;
        });
        box.AddChild(_copy);
        HBoxContainer Line()
        {
            var line = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            box.AddChild(line);
            return line;
        }
        InkButton Option(HBoxContainer line, float width, Action<RoomSetup> edit)
        {
            var b = UiKit.Btn("", false, () => { if (!_playing) _link?.Change(edit); }, 20);
            b.CustomMinimumSize = new Vector2(width, 46);
            b.AddThemeColorOverride("font_disabled_color", UiKit.InkSoft);      // klient też ma przeczytać wybór gospodarza
            line.AddChild(b);
            return b;
        }
        _maps = Line();
        for (int i = 0; i < _mapTabs.Length; i++)
        {
            int map = i;
            _mapTabs[i] = Option(_maps, 190, s => s.Map = map);
            _mapTabs[i].AddThemeFontSizeOverride("font_size", 25);
        }
        _options = Line();
        _task = Option(_options, 205, s => s.Exam = !s.Exam);
        _hallBtn = Option(_options, 185, s => s.Aula = !s.Aula);
        _whoLeads = Option(_options, 205, s => s.Ai = !_link!.Match.Coop);
        _more = UiKit.Btn("", false, () => _open = !_open, 20);
        _more.CustomMinimumSize = new Vector2(205, 46);
        _options.AddChild(_more);
        _details = Line();
        _device = Option(_details, 270, s => s.Device = s.Device switch { 0 => LessonMatch.Mechanika, LessonMatch.Mechanika => LessonMatch.Termodynamika, LessonMatch.Termodynamika => LessonMatch.Automatyka, _ => 0 });
        _rivalry = Option(_details, 270, s => s.Rival = !s.Rival);
        _snitchBtn = Option(_details, 200, s => s.Snitch = !s.Snitch);
        _events = Line();
        _rate = Option(_events, 245, s => s.Rate = (byte)((s.Rate + 1) % RateName.Length));
        for (int i = 0; i < _event.Length; i++)
        {
            int bit = 1 << i;
            _event[i] = Option(_events, 145, s => s.Events ^= (byte)bit);
        }
        _summary = Text(20, UiKit.InkSoft, UiKit.Plain);
        _rule = Text(20, UiKit.InkSoft, UiKit.Plain);
        _row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddChild(_row);
        for (int i = 0; i < _places.Length; i++)
        {
            int role = i;
            var button = _places[i] = UiKit.Btn("", false, () => _link?.Choose(role), 20);
            button.CustomMinimumSize = new Vector2(i == 4 ? 205 : 125, 50);
            button.AddThemeColorOverride("font_disabled_color", UiKit.InkSoft);
            _row.AddChild(button);
        }
        _status = Text(22, UiKit.RedPen, UiKit.PlainBold);
        var go = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        go.AddThemeConstantOverride("separation", 14);
        box.AddChild(go);
        _start = UiKit.Btn("Zacznij zajęcia", true, StartRound);
        _swap = UiKit.Btn("", false, SwapRoles, 22);
        foreach (var b in new[] { _start, _swap })
        {
            b.CustomMinimumSize = new Vector2(330, 56);
            go.AddChild(b);
        }
        var foot = Line();
        _copy.Reparent(foot);
        _back = UiKit.Btn("Wróć do menu", false, Back);
        foot.AddChild(_back);
        foreach (var b in new[] { _copy, _back }) b.CustomMinimumSize = new Vector2(330, 46);

        _hud = UiKit.Full(new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false });
        root.AddChild(_hud);
        Label Tag(float y, float width, int size, Color bg)
        {
            var panel = UiKit.Place(new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 0.5f, 0f, -width / 2, y, width, 44);
            panel.AddThemeStyleboxOverride("panel", UiKit.PaperBox(bg, 16, 6));
            panel.GrowHorizontal = Control.GrowDirection.Both;
            _hud.AddChild(panel);
            var label = UiKit.Lbl("", size, UiKit.Ink, UiKit.PlainBold);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            panel.AddChild(label);
            return label;
        }
        Label Loose(string text, int size, float ay, float y)
        {
            var label = UiKit.Place(UiKit.Lbl(text, size, Colors.White, UiKit.PlainBold), 0.5f, ay, -500, y, 1000, 40);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            label.AddThemeConstantOverride("outline_size", 7);
            label.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.07f, 0.12f, 0.85f));
            _hud.AddChild(label);
            return label;
        }
        _tag = Tag(16, 494, 21, UiKit.Paper);
        _note = Tag(70, 620, 21, UiKit.Note);
        _oral = Loose("", 26, 0.5f, -128);
        _oral.Visible = false;
        _aim = Loose("+", 30, 0.5f, -21);
        _hint = Loose("", 20, 1f, -62);

        foreach (ItemId id in Enum.GetValues<ItemId>())
        {
            _bag[(int)id] = Inventory.Has(id);
            Inventory.Set(id, 0);
        }
        _stashed = true;
        _difficulty = Mode.Now;
        Mode.Now = Difficulty.Normal;       // poziom z gry solo nie daje nikomu fory
        BuildClass();
        ResetLobby("");
    }

    void Restore()
    {
        ClearClass();
        _game.Hud.Online = false;
        if (!_stashed) return;
        _stashed = false;
        Mode.Now = _difficulty;
        foreach (ItemId id in Enum.GetValues<ItemId>()) Inventory.Set(id, _bag[(int)id]);
    }

    void Note(string text, float seconds)
    {
        _note.Text = text;
        _noteT = seconds;
    }

    // ---------- runda ----------

    void BeginRound()
    {
        var link = _link!;
        bool student = !link.Teacher;
        _noteT = 0f;
        _playing = true;
        _escT = 0f;
        _round = link.Round;
        _playingLevel=link.Match.Level;
        _wasCoop=link.Match.Coop;
        _partner=-1;
        if (link.Match.Special)
        {
            var special = Levels.All[_playingLevel] with {Online=true,Duration=LessonMatch.Duration};
            if (_playingLevel==LessonMatch.Eve) special = special with {Duration=LessonMatch.ETime,GainPerPuff=1f/link.Match.EPuffNeed};
            _game.ResetFor(special);
            _game.Hud.Visible=false;
            _game.Hud.Online=true;
            _game.Hud.HideWindow();
            _game.SetPhase(GamePhase.Playing);
            _paper.GetParent<Control>().Visible=false;
            _hud.Visible=true;
            _tag.GetParent<Control>().Visible=_note.GetParent<Control>().Visible=_aim.Visible=_hint.Visible=_oral.Visible=false;
            GetViewport().GuiReleaseFocus();
            if (_playingLevel==2) StacksBegin(link); else if (_playingLevel==LessonMatch.Eve) EveBegin(link); else FieldBegin(link);
            VoiceBegin(link);
            ArrangeHud(link);
            return;
        }
        // Sala z wybranej lekcji, z kapusiem i bez prowadzącego AI.
        var cfg = Levels.All[_playingLevel] with { Online=true, Inspector=false, Adaptive=false, Board = Array.Empty<string>(), Duration = LessonMatch.Duration, GainPerPuff = LessonMatch.Gain, Snitch = link.Match.SnitchOn };
        _game.ResetFor(cfg);
        _game.Teacher.Visible = false;
        SeatClass(link);
        HallBegin(link);
        JobsBegin(link);
        ChalkBegin(link.Match.Formula, link.Match.ExamMode);
        if (link.Match.ExamMode) ExamBegin(link); else ToolsBegin(link);
        _game.Player.Visible = student;
        _game.Hud.Online = true;
        _game.Hud.Visible = student;
        _game.Hud.HideWindow();
        _game.SetPhase(GamePhase.Playing);
        _cam.Environment = _game.Player.Cam.Environment;
        _cam.Attributes = _game.Player.Cam.Attributes;
        if (!student) _cam.Current = true;
        if (link.Match.Course!=0) CoursesBegin(link);
        if (_wasCoop) CoopBegin(link);
        VoiceBegin(link);

        _paper.GetParent<Control>().Visible = false;
        _hud.Visible = true;
        GetViewport().GuiReleaseFocus();
        ArrangeHud(link);
        if (student)
        {
            if (!link.Match.ExamMode) Note("LPM wdech · PPM wydech · Ctrl pod ławkę · F zeszyt", 8f);
        }
        else if (!link.Match.ExamMode)
        {
            Note("Q odpytaj  ·  PPM złap  ·  E działaj  ·  LPM pisz", 6f);
        }
    }

    /// Jedno miejsce na układ napisów rundy, bo każdy moduł dokłada własne. Student ma pod spodem HUD z gry solo:
    /// oczy na górze, cel i zegar w rogach, płuca i spluwkę na dole. Liczby są w układzie 1600 x 900.
    void ArrangeHud(ClassLink link)
    {
        var m = link.Match;
        bool student = !link.Teacher, library = _playingLevel == LessonMatch.Reading || _playingLevel == LessonMatch.Eve;     // na wigilii uczeń ma ten sam HUD co w czytelni
        static void Wrap(Label? label, float ay, float x, float bottom, float width, float height)
        {
            if (label == null) return;
            UiKit.Place(label, 0f, ay, x, bottom - height, width, height);
            label.HorizontalAlignment = HorizontalAlignment.Left;
            label.VerticalAlignment = ay > 0f ? VerticalAlignment.Bottom : VerticalAlignment.Top;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        if (_vPanel != null)
        {
            UiKit.Place(_vPanel, 1f, 0.5f, -252, -30, 236, 36);
            _vPanel.GrowHorizontal = Control.GrowDirection.Begin;       // dłuższy komunikat rośnie do środka, nie za ekran
        }
        Control tag = _tag.GetParent<Control>(), note = _note.GetParent<Control>();
        UiKit.Place(tag, 0.5f, 0f, library && student ? -340 : -247, library && student ? 146 : 16, library && student ? 680 : 494, 44);
        UiKit.Place(note, 0.5f, 0f, -310, library ? student ? 208 : 116 : student ? 176 : 70, 620, 44);
        bool corner = library && student;                              // środek dołu zajmują płuca, prawy róg książki
        UiKit.Place(_hint, 0.5f, 1f, corner ? 30 : -500, corner ? -110 : -62, corner ? 432 : 1000, corner ? 84 : 40);
        _hint.AutowrapMode = corner ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        if (m.Special || !student) return;

        UiKit.Place(_jTask, 1f, 0f, -606, 30, 310, 74);      // między oczami a zegarem
        _jTask.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _jTask.HorizontalAlignment = HorizontalAlignment.Right;
        if (!m.ExamMode) Wrap(_toolTip, 1f, 26, -64, 460, 36);
        if (m.Course != 0) Wrap(_cTip, 1f, 26, -104, 460, 86);
        if (!_wasCoop) return;
        if (m.ExamMode && _xMates != null) UiKit.Place(_xMates, 0.5f, 1f, -450, -134, 1000, 30);      // obok pomocy z lewej
        if (m.ExamMode) Wrap(_cHelp, 1f, 26, -26, 310, 170); else Wrap(_cHelp, 0f, 26, 330, 420, 116);
        void Row(Control c, float top, float bottom) { c.OffsetTop = top; c.OffsetBottom = bottom; }
        Row(_cMood, 146, 174);
        Row(_cWarn, 226, 262);
        Row(_cBar, 266, 276);
        Row(_cNote, 282, 310);
    }

    void EndRound()
    {
        _playing = false;
        VoiceClear();
        if (_playingLevel==2) StacksClear();
        else if (_playingLevel==LessonMatch.Eve) EveClear();
        else if (_playingLevel==3) FieldClear();
        else
        {
            if (_wasCoop) CoopClear();
            if (_playingLevel is 1 or 4 or 5) CoursesClear();
            ClearClass();
        }
        _game.Hud.Online = false;
        _game.Hud.Visible = false;
        _game.Player.Visible = true;
        _game.ResetFor(Levels.All[0]);
        _game.SetPhase(GamePhase.Menu);
        var i = G.In;
        i.Inhale = i.Exhale = i.Duck = i.Fan = i.Tube = i.Phone = false;       // trzymany klawisz nie przechodzi do lobby
        _hud.Visible = false;
        _paper.GetParent<Control>().Visible = true;
    }

    /// Zmiana fazy w trakcie rundy: gra solo oddaje wtedy kursor, a tu mysz dalej rozgląda się po sali.
    void Phase(GamePhase phase)
    {
        _game.SetPhase(phase);
        Input.MouseMode = Input.MouseModeEnum.Captured;
        if (_link is { Teacher: true }) _cam.Current = true;
    }

    // ---------- lobby ----------

    void ResetLobby(string message)
    {
        _link?.Dispose();
        _link = null;
        if (_playing) EndRound();
        _title.Text = "Ostatnia ławka  /  Multiplayer";
        _help.Text = "1–5 osób   •   sala, biblioteka, WF i wigilia   •   prowadzi gracz albo AI\nZałóż pokój i wyślij znajomym kod albo wklej ich zaproszenie.\nGra testowa przez tymczasowy tunel Cloudflare.";
        _maps.Visible = _options.Visible = _details.Visible = _events.Visible = _summary.Visible = _rule.Visible = _copy.Visible = _row.Visible = _swap.Visible = false;
        _copied = _lead = 0;
        _host.Visible = _ip.Visible = _join.Visible = true;
        _start.Visible = false;
        _status.Text = message;
        _back.Text = "Wróć do menu";
        _host.GrabFocus();
    }

    void Join()
    {
        string code = _ip.Text.Trim();
        if (!ClassTunnel.Parse(code, out _, out _))
        {
            _status.Text = "Wklej cały kod zaproszenia razem ze znakiem #.";
            return;
        }
        ConnectTo(code);
    }

    void ConnectTo(string? address)
    {
        if (_link != null) return;
        _link = new ClassLink();
        if (_link.Open(address) != Error.Ok)
        {
            ResetLobby(address == null ? "Sprawdź, czy obok pliku gry jest cloudflared.exe." : "Nie można dołączyć. Sprawdź kod.");
            return;
        }
        _host.Visible = _ip.Visible = _join.Visible = false;
        _back.Text = "Opuść pokój";
        Lobby();
    }

    void Back()
    {
        if (_link != null) { ResetLobby(""); return; }
        Restore();
        _game.CloseOnline();
    }

    /// W trakcie rundy Esc trzeba potwierdzić: wyjście gospodarza kończy grę wszystkim.
    void Leave()
    {
        if (!_playing || _escT > 0f) { Back(); return; }
        _escT = 2.5f;
        string text = _link is { Host: true } ? "Esc jeszcze raz zamknie pokój wszystkim." : "Esc jeszcze raz, żeby wyjść z pokoju.";
        if (_playingLevel == 3) FieldNote(text, _escT); else Note(text, _escT);
    }

    public override void _ExitTree()
    {
        if (_playing) VoiceClear();
        ToolsClear();
        _link?.Dispose();
        if (_fRoot == null) _fCam.Free();           // kamera WF trafia do drzewa dopiero z pierwszym meczem
        if (!_stashed) return;
        _stashed = false;
        Mode.Now = _difficulty;
        foreach (ItemId id in Enum.GetValues<ItemId>()) Inventory.Set(id, _bag[(int)id]);
    }

    /// Dlaczego nie można jeszcze zacząć; pusty tekst = można.
    static string Missing(ClassLink link)
    {
        var m = link.Match;
        if (m.Count > link.Places) return "Na WF są najwyżej 2 osoby. Wybierz inną mapę.";
        if (m.Count == 0) return m.Coop ? "Czekamy na graczy." : "Potrzeba co najmniej jednego studenta. Wyślij znajomym zaproszenie.";
        if (!m.Coop && !link.Occupied(ClassLink.Lecturer)) return $"Ktoś musi zająć miejsce: {LeadName(m).ToLowerInvariant()}.";
        return m.Rival && m.Count < 2 ? "Rywalizacja: potrzeba co najmniej dwóch studentów." : "";
    }

    void StartRound()
    {
        if (_link is { } link && Missing(link) == "") link.Start();
    }

    /// Prowadzenie przechodzi na kolejną osobę, a dotychczasowy prowadzący siada w ławce. Po rundzie od razu startuje rewanż.
    void SwapRoles()
    {
        if (_link is not { Host: true } link || _playing || link.Match.Coop || !link.Occupied(ClassLink.Lecturer)) return;
        var m = link.Match;
        bool rematch = m.Stage == LessonMatch.Phase.Results;
        int last = link.Teacher ? 1 : _lead;
        var next = Enumerable.Range(0, Seats).Where(i => m.Class[i].Peer != 0)
            .OrderBy(i => m.Class[i].Peer > last ? 0 : 1).ThenBy(i => m.Class[i].Peer).ToArray();
        if (next.Length == 0) return;
        int seat = next[0];
        _lead = m.Class[seat].Peer;
        // Gospodarz zamienia się z każdym, więc zamiana dwóch innych osób idzie przez niego.
        if (seat == link.Seat) link.Choose(ClassLink.Lecturer);
        else
        {
            if (!link.Teacher) link.Choose(ClassLink.Lecturer);
            link.Choose(seat);
        }
        if (rematch) StartRound();
    }

    static string LeadName(LessonMatch m) => m.Level == LessonMatch.Reading ? "Bibliotekarz" : m.Level == LessonMatch.Gym ? "Trener AI"
        : (m.Level == LessonMatch.Eve ? "Opiekun" : "Prowadzący") + (m.Coop ? " AI" : "");

    /// Kto wygrał, jednym zdaniem.
    static string Verdict(LessonMatch m) => m.TeacherWon ? $"Wygrywa {char.ToLowerInvariant(LeadName(m)[0])}{LeadName(m)[1..]}!"
        : m.Rival ? m.Winner >= 0 ? $"Wygrywa gracz {m.Winner + 1}!" : "Nikt nie zaliczył, prowadzący też nie zdążył."
        : m.Level == LessonMatch.Reading ? "Wygrywają czytelnicy!" : m.Level == LessonMatch.Gym ? m.Count > 1 ? "Wygrywają bramkarze!" : "Wygrywa bramkarz!"
        : m.Level == LessonMatch.Eve ? "Wygrywa klasa!" : m.Coop ? "Wygrywa cała sala!" : "Wygrywają studenci!";

    /// Cel i sterowanie dla wybranej mapy, ustawień i roli.
    static string Brief(LessonMatch m, bool teacher)
    {
        const string voice = "Mikrofon otwarty: szept słyszą sąsiedzi, głos cała sala. V wycisz siebie   ·   F1–F5 wycisz gracza   ·   Esc wyjdź";
        if (m.Level == LessonMatch.Reading)
            return (teacher ? "Podstempluj wszystkie karty do dzwonka albo rozdaj sali komplet upomnień. Słuchaj, skąd bulgocze.\nWASD ruch · LPM stempluj za ladą · PPM przyłap z bliska · E podnieś książkę"
                : "Zbierzcie wspólny cel z buchów, zanim skończą się upomnienia. Rzucona książka odciąga bibliotekarza od lady.\nLPM wdech · PPM wydech · Ctrl pod ławkę · F wachluj · 1 przytrzymaj i puść, by rzucić książką") + "\n" + voice;
        if (m.Level == LessonMatch.Gym) return LessonMatch.FieldBrief + "\n" + voice;
        if (m.Level == LessonMatch.Eve) return EveBrief(teacher) + "\n" + voice;

        string aim = teacher
            ? m.ExamMode ? "Zapisz tablicę pytaniami przed dzwonkiem, nasłuchuj rozmów i łap ściągających." : "Zapisz całą tablicę przed dzwonkiem i łap palących na gorącym uczynku."
            : m.ExamMode ? $"Uzupełnij {LessonMatch.XCount} odpowiedzi, w tym {LessonMatch.XPass} dobrych, i schowaj telefon."
                + (m.Count > 1 ? " Twój telefon ma tylko część odpowiedzi, o resztę spytaj szeptem." : "")
            : $"Zrób {Mathf.RoundToInt(1f / LessonMatch.Gain)} pełnych buchów, opróżnij płuca i pozbądź się dymu.";
        string team = m.Rival ? teacher ? "Studenci grają każdy na siebie i donoszą, ale liczy się tylko dowód." : "Każdy gra na siebie: wygrywa pierwsze zaliczenie, a celny donos daje premię."
            : m.Coop ? "Zaliczyć muszą wszyscy, jedna wpadka kończy grę."
            : m.Count == 0 ? "Studenci wygrywają, gdy zaliczy co najmniej połowa." : $"Studenci wygrywają, gdy zaliczy {m.Need} z {m.Count}.";
        string device = (m.Course, teacher) switch
        {
            (LessonMatch.Mechanika, true) => "\nR przy biurku kieruje snop rzutnika na rząd ławek: widać w nim każdy dym, ale ekran zasłania tablicę.",
            (LessonMatch.Mechanika, _) => "\nSnop rzutnika odsłania dym. R w snopie: lusterko w oczy prowadzącego, R poza nim: „Nieostre!”.",
            (LessonMatch.Termodynamika, true) => "\nPara z czajnika zasłania ławki. R przy czajniku pod oknem wyciąga wtyczkę.",
            (LessonMatch.Termodynamika, _) => "\nR nastawia czajnik: para zasłania ławki przy oknie, a F pcha ją dalej.",
            (LessonMatch.Automatyka, true) => "\nR przy biurku uzbraja detektor hałasu, R z celownikiem na podejrzanej ławce robi kontrolę.",
            (LessonMatch.Automatyka, _) => "\nDetektor słucha najgłośniejszej ławki. R stuka długopisem i ściąga podejrzenie na Ciebie.",
            _ => "",
        };
        string keys = teacher ? "WASD ruch · LPM + mysz pisz · E kreda i zadania · PPM złap · Q odpytaj" + (m.ExamMode ? "" : " · F każ zamknąć okno")
            : (m.ExamMode ? "PPM telefon · LPM przepisz · 1–4 zaznacz A–D" : "LPM wdech · PPM wydech · Ctrl pod ławkę · F zeszyt · W okno" + (m.SnitchOn ? " · 1 spluwka" : "")) + " · Z / X odpowiedz"
                + (m.Rival ? "\nT wybierz rywala · N donieś" : "\nT wybierz kolegę") + (m.ExamMode ? " · G + 1–4 pokaż odpowiedź na palcach" : m.Rival ? "" : " · G pomóż") + (m.Coop ? " · H zagadaj prowadzącego" + (m.SnitchOn ? " · Y ucisz kapusia" : "") : "");
        return $"{aim}\n{team}{device}\n{keys}\n{voice}";
    }

    static string EveBrief(bool teacher) => teacher
        ? "Do dzwonka rozdaj komplet opłatków gościom i uczniom albo wyczerp zapas upomnień klasy. W trakcie rozmowy nie widzisz stołu, a pomyłka kosztuje opłatek.\nWASD ruch · przytrzymaj LPM: rozmowa, opłatek albo dyrygowanie kolędą · PPM wskaż ucznia, gdy widzisz termos, urządzenie lub dym"
        : "Przed dzwonkiem napełnijcie kubeczki i zróbcie wspólny cel z buchów, a potem pozbądźcie się dymu. Termos jest jeden na cały stół.\n1 przytrzymaj i puść przy kresce · T podaj termos · R poproś o termos · H zagadaj opiekuna\nLPM wdech · PPM wydech · Ctrl pod stół · F wachluj";

    static string Outcome(LessonMatch m)
    {
        if (m.Level == LessonMatch.Reading) return m.StacksResult();
        if (m.Level == LessonMatch.Gym) return m.FieldResult();
        if (m.Level == LessonMatch.Eve) return m.EveResult();
        string why = m.End switch
        {
            LessonMatch.Ending.Bell => m.TeacherWon ? "Dzwonek. Tablica zapisana, a zaliczeń za mało." : "Dzwonek. Prowadzący nie zdążył zapisać tablicy.",
            LessonMatch.Ending.Passed => "Udało się osiągnąć cel przed dzwonkiem.",
            LessonMatch.Ending.Caught => m.Rival ? "Nikt już nie może zaliczyć." : "Za dużo wpadek, żeby sala mogła jeszcze zaliczyć.",
            _ => "",
        };
        return $"{why}\nTablica  {m.Board / LessonMatch.BoardSeconds:P0}\n" + string.Join("\n", m.Class.Select((p, i) =>
            p.Peer == 0 ? "" : (m.ExamMode ? m.ExamLine(i) : $"Ławka {i + 1}   ·   {(p.Done ? "zaliczone" : p.Caught ? "wpadka" : "bez zaliczenia")}   ·   cel {p.Goal:P0}")
                + (m.Rival ? $"   ·   trafne donosy {m.Tips[i]}" : $"   ·   pomoc {m.Assists[i]}")).Where(s => s != ""));
    }

    /// Czego teraz nie da się wybrać i dlaczego.
    static string Limits(ClassLink link)
    {
        var m = link.Match;
        string text = m.Level == LessonMatch.Reading ? "W bibliotece prowadzi zawsze gracz." : m.Level == LessonMatch.Gym ? "1–2 bramkarzy, strzela trener AI." : "";
        if (m.Level != LessonMatch.Gym && link.People > 2) text += " WF jest tylko dla 1–2 osób.";
        if (m.Map is 0 or 3 && !link.AiFits) text += " Prowadzący AI: najwyżej 4 osoby w pokoju.";
        return text.TrimStart();
    }

    static string Summary(LessonMatch m)
    {
        string events = string.Join(", ", EventLong.Where((_, i) => (m.EventMask & 1 << i) != 0));
        return $"Urządzenie: {DeviceName(m)}   ·   Rywalizacja: {YesNo(m.Rival)}   ·   Kapuś: {YesNo(m.SnitchOn)}\nWydarzenia: "
            + (m.EventRate == 0 || events == "" ? "brak" : $"{RateName[m.EventRate]} ({events})");
    }

    static string YesNo(bool on) => on ? "tak" : "nie";
    static string DeviceName(LessonMatch m) => m.Course switch { LessonMatch.Mechanika => "rzutnik", LessonMatch.Termodynamika => "czajnik", LessonMatch.Automatyka => "detektor", _ => "brak" };

    /// Mapa i jej ustawienia. Widać tylko te, które na tej mapie coś zmieniają; klient ma je wyłączone, ale czytelne.
    void ShowSetup(ClassLink link, bool seated)
    {
        var m = link.Match;
        bool host = link.Host, room = m.Map == 0, open = host && _open && room;
        void Set(InkButton b, string text, bool on)
        {
            b.Disabled = !host || !on;
            b.Text = text + (b.Disabled ? "" : "  ↔");
        }
        _maps.Visible = seated;
        for (int i = 0; i < _mapTabs.Length; i++)
        {
            _mapTabs[i].Text = MapName[i];
            _mapTabs[i].Disabled = !host || !link.Fits(i);
            if (_mapTabs[i].Primary != (m.Map == i)) { _mapTabs[i].Primary = m.Map == i; _mapTabs[i].QueueRedraw(); }
        }
        _options.Visible = seated && m.Map is 0 or 3;
        _task.Visible = _hallBtn.Visible = room;
        _more.Visible = room && host;
        _more.Text = open ? "Mniej ustawień" : "Więcej ustawień";
        Set(_task, m.ExamMode ? "Zadanie: test" : "Zadanie: palenie", true);
        Set(_hallBtn, m.Aula ? "Układ: aula" : "Układ: sala", true);
        Set(_whoLeads, (room ? "Prowadzi: " : "Opiekun: ") + (m.Coop ? "AI" : "gracz"), m.Coop || link.AiFits);
        _details.Visible = _events.Visible = seated && open;
        Set(_device, m.ExamMode ? "Urządzenie: brak (test)" : $"Urządzenie: {DeviceName(m)}", !m.ExamMode);
        Set(_rivalry, $"Rywalizacja: {YesNo(m.Rival)}", true);
        Set(_snitchBtn, $"Kapuś: {YesNo(m.SnitchOn)}", true);
        Set(_rate, $"Wydarzenia: {RateName[m.EventRate]}", true);
        for (int i = 0; i < _event.Length; i++)
        {
            _event[i].Disabled = !host || m.EventRate == 0;
            _event[i].Text = $"{EventName[i]}: {YesNo((m.EventMask & 1 << i) != 0)}";
        }
        _summary.Visible = seated && room && !open;
        _summary.Text = Summary(m);
        _rule.Text = seated ? Limits(link) : "";
        _rule.Visible = _rule.Text != "";
    }

    void Lobby()
    {
        var link = _link!;
        var m = link.Match;
        bool results = m.Stage == LessonMatch.Phase.Results, seated = link.Seat >= 0;
        string missing = Missing(link);
        _start.Visible = link.Host;
        _start.Disabled = !link.CanStart || missing != "";
        _start.Text = results ? "Rewanż" : "Zacznij zajęcia";
        _swap.Visible = link.Host && !m.Coop;
        _swap.Disabled = !link.Occupied(ClassLink.Lecturer) || m.Count == 0 || results && missing != "";
        _swap.Text = results ? "Rewanż z zamianą ról" : "Zamień role";
        _copy.Visible = link.Host;
        _copy.Disabled = link.Invite == "";
        _copy.Text = _copy.Disabled ? "Czekam na tunel…" : _copied > 0 ? "Kod skopiowany!" : "Kopiuj zaproszenie";
        _row.Visible = seated;
        ShowSetup(link, seated);
        for (int i = 0; i < _places.Length; i++)
        {
            var b = _places[i];
            b.Visible = i == 4 || i < link.Places || link.Occupied(i);
            b.Disabled = m.Coop && i==4 || !link.Host && link.Occupied(i);
            b.Primary = link.Seat == i;
            b.Text = (i == 4 ? LeadName(m) : $"Gracz {i + 1}") + (b.Primary ? " • Ty" : link.Occupied(i) && !(m.Coop && i == 4) ? " •" : "");
        }
        _title.Text = results ? Verdict(m)
            : !seated ? "Łączenie…" : $"Lobby   •   {m.Count + (!m.Coop && link.Occupied(4) ? 1 : 0)}/{link.Places + (m.Coop ? 0 : 1)} graczy";
        _help.Text = !seated ? link.Joining : results ? Outcome(m) : Brief(m, link.Teacher);
        _status.Text = link.Notice != "" ? link.Notice : !seated ? "" : missing != "" ? missing
            : link.Host ? "Kliknij zajęte miejsce, by zamienić się rolami. Kropka oznacza gracza."
            : "Mapę i ustawienia wybiera gospodarz. Ty wybierz wolne miejsce.";

        // Po rundzie fokus mógł trafić do niewidocznego menu gry; klawiatura ma zostać na kartce.
        var focus = GetViewport().GuiGetFocusOwner();
        if (focus != null && !_paper.IsAncestorOf(focus)) (_start.Visible && !_start.Disabled ? _start : _back).GrabFocus();
    }

    public void Handle(InputEvent e)
    {
        if (_playing && _link is {} live)
        {
            if (live.Match.Special)
            {
                if(e is InputEventKey { Pressed:true, Echo:false, PhysicalKeycode:Key.Escape }) Leave();
                else if (_playingLevel==2) StacksInput(e); else if (_playingLevel==LessonMatch.Eve) EveInput(e); else FieldInput(e);
                return;
            }
            if (LaptopInput(e)) return;
            if (!live.Teacher && e is InputEventKey {Pressed:true,Echo:false} k && k.PhysicalKeycode is Key.T or Key.N or Key.G)
                SocialKey(live,k.PhysicalKeycode);
        }
        if (_playing && e is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured) _look += motion.Relative;
            return;
        }
        bool leading = _playing && _link is { Teacher: true };
        if (leading && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) { TryAccuse(); return; }
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            Leave();
        }
        else if (leading && key.PhysicalKeycode == Key.Q)
        {
            var l = _link!;
            int who = Aimed(l);
            if (l.Match.AskWait > 0) Note($"Kolejne pytanie za {Mathf.CeilToInt(l.Match.AskWait)} s", 2f);
            else if (who < 0) Note("Wyceluj w studenta, żeby go odpytać.", 2f);
            else if (!_held && _turn <= 0) l.Act(1, (byte)who);
        }
        else if (_playing && !leading && key.PhysicalKeycode is Key.Z or Key.X && _link!.Match.Asked == _link.Seat)
            _link.Act(2, (byte)(key.PhysicalKeycode == Key.Z ? 0 : 1));
    }

    public void Tick(float dt)
    {
        dt = Mathf.Min(dt, 0.1f);
        float step = Mathf.Min(dt, 0.05f);      // moduły gry liczą na krok najwyżej 0,05 s
        _copied -= dt;
        _escT -= dt;
        if (_link != null)
        {
            _link.Tick(dt, !_playing ? default : _playingLevel==2 ? StacksPad() : _playingLevel==LessonMatch.Eve ? EvePad() : _playingLevel==3 ? FieldPad() : Pad());
            if (_link.ErrorText != "") ResetLobby(_link.ErrorText);
        }
        var link = _link;
        bool running = link != null && link.Match.Stage == LessonMatch.Phase.Playing;
        if (running && (!_playing || _round != link!.Round))
        {
            if (_playing) EndRound();
            BeginRound();
        }
        else if (!running && _playing) EndRound();
        if (running)
        {
            if(_playingLevel==2) StacksView(link!,step);
            else if(_playingLevel==3) FieldView(link!,step);
            else if(_playingLevel==LessonMatch.Eve) EveView(link!,step);
            else Play(link!,step);
            VoiceView(link!,step);
            return;
        }
        if (link != null) Lobby();
        VoiceLobby(link, step);
        Backdrop(step);
    }

    /// Za kartką lobby sala żyje tak jak w menu gry.
    void Backdrop(float dt)
    {
        _game.Player.Tick(dt);
        _game.Smoke.Tick(dt);
        _game.Room.Tick(dt);
        _game.Students.Tick(dt);
        _game.Teacher.Tick(dt);
        _game.Sound.Tick(dt);
    }

    Vector3 VoicePosition(ClassLink link,int seat) => _playingLevel switch
    {
        2 => StacksVoice(seat),
        3 => FieldVoice(seat),
        _ when _playingLevel==LessonMatch.Eve => EveVoice(seat),
        _ => seat==Seats ? link.Match.Head : link.Match.Eye(seat)
    };

    void DrawHud(ClassLink link, float dt)
    {
        var m = link.Match;
        bool teacher = link.Teacher;
        _noteT -= dt;
        _note.GetParent<Control>().Visible = _noteT > 0f;
        _tag.GetParent<Control>().Visible = teacher;
        _hint.Visible = teacher && !m.Busy && !m.Over;
        _aim.Visible = teacher && !m.Busy && !m.Over && !_held && _turn <= 0f;
        if (!teacher) return;

        int left = Mathf.CeilToInt(m.Left);
        _tag.Text = $"{left / 60}:{left % 60:00}   ·   Tablica {m.Board / LessonMatch.BoardSeconds:P0}   ·   Kreda {m.Chalk:P0}";
        _hint.Text = _held ? "Prowadź mysz po żółtej strzałce   ·   Puść, by spojrzeć na salę"
            : m.Cooldown > 0f ? $"Fałszywy alarm. Wskażesz znowu za {m.Cooldown:0.0} s"
            : m.Board >= LessonMatch.BoardSeconds ? "Tablica zapisana. Pilnuj sali do dzwonka      PPM  wskaż winnego"
            : m.Board + 0.001f >= m.BoardLimit ? "WASD  chodź      E  weź kredę      Q  odpytaj      PPM  złap"
            : _tPos.Y < LessonMatch.WriteZone ? "LPM + mysz  pisz po śladzie      PPM  wskaż winnego"
            : "WASD  chodź      PPM  wskaż winnego      przy tablicy LPM  pisz";
        _aim.Modulate = Aimed(link) >= 0 ? UiKit.Note : Colors.White;
    }
}
