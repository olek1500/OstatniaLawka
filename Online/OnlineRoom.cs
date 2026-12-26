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
    HBoxContainer _options = null!;
    InkButton _mode = null!, _map = null!, _teams = null!;
    byte _playingLevel;
    bool _wasCoop;
    static readonly string[] Subjects = {"Analiza","Mechanika","Biblioteka","WF","Termodynamika","Automatyka","Egzamin"};
    static readonly string[] Brief = {
        "Wykorzystaj moment, gdy prowadzący pisze.",
        "Uważaj na snop światła rzutnika.",
        "Bibliotekarz nasłuchuje. Studenci muszą działać po cichu.",
        "Trener kontra bramkarze. Czytaj kierunek strzału i broń.",
        "Obserwuj czajnik i kłęby pary.",
        "Pilnuj czujnika i kontroli w sali.",
        "PPM telefon, LPM przepisz, 1–4 odpowiedź. Zdaj 6 z 10."
    };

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
        _paper = UiKit.Place(new PanelContainer(), 0.5f, 0.5f, -425, -355, 850, 710);
        _paper.AddThemeStyleboxOverride("panel", UiKit.PaperBox(UiKit.Paper, 40, 26));
        shade.AddChild(_paper);
        var box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 12);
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
        _options = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddChild(_options);
        _mode = UiKit.Btn("", false, () => {
            if (_link is { Host: true } l && !_playing)
            {
                int next=(l.Match.Level+1)%Subjects.Length;
                if(l.Match.Coop && next==2) next=4;
                l.SelectLesson(next,l.Match.Coop);
            }
        }, 21);
        _map = UiKit.Btn("", false, () => {
            if (_link is { Host: true } l && !_playing) l.Match.Aula = !l.Match.Aula;
        }, 21);
        _teams = UiKit.Btn("", false, () => {
            if (_link is not { Host:true } l || _playing || l.Match.Special) return;
            var m=l.Match;
            bool nextRival = m.Coop || (!m.Rival && m.Count==4 && l.Occupied(4));
            l.SelectLesson(m.Level,!m.Rival && !nextRival);
            m.Rival=nextRival;
        },20);
        foreach (var b in new[] { _mode, _teams, _map })
        {
            b.CustomMinimumSize = new Vector2(240, 52);
            _options.AddChild(b);
        }
        _row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddChild(_row);
        for (int i = 0; i < _places.Length; i++)
        {
            int role = i;
            var button = _places[i] = UiKit.Btn("", false, () => _link?.Choose(role), 20);
            button.CustomMinimumSize = new Vector2(i == 4 ? 205 : 125, 56);
            _row.AddChild(button);
        }
        _status = Text(22, UiKit.RedPen, UiKit.PlainBold);
        _start = UiKit.Btn("Zacznij zajęcia", true, () => _link?.Start());
        box.AddChild(_start);
        _back = UiKit.Btn("Wróć do menu", false, Back);
        box.AddChild(_back);

        _hud = UiKit.Full(new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false });
        root.AddChild(_hud);
        Label Tag(float y, float width, int size, Color bg)
        {
            var panel = UiKit.Place(new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 0.5f, 0f, -width / 2, y, width, 44);
            panel.AddThemeStyleboxOverride("panel", UiKit.PaperBox(bg, 16, 6));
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
        _oral = Loose("", 26, 0.5f, -154);
        _oral.Visible = false;
        _aim = Loose("+", 30, 0.5f, -21);
        _hint = Loose("", 20, 1f, -62);

        foreach (ItemId id in Enum.GetValues<ItemId>())
        {
            _bag[(int)id] = Inventory.Has(id);
            Inventory.Set(id, 0);
        }
        _stashed = true;
        BuildClass();
        ResetLobby("");
    }

    void Restore()
    {
        ClearClass();
        _game.Hud.Online = false;
        if (!_stashed) return;
        _stashed = false;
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
        _round = link.Round;
        _playingLevel=link.Match.Level;
        _wasCoop=link.Match.Coop;
        _partner=-1;
        if (link.Match.Special)
        {
            _game.ResetFor(Levels.All[_playingLevel] with {Duration=LessonMatch.Duration});
            _game.Hud.Visible=false;
            _game.Hud.Online=true;
            _game.SetPhase(GamePhase.Playing);
            _paper.GetParent<Control>().Visible=false;
            _hud.Visible=true;
            _tag.GetParent<Control>().Visible=_note.GetParent<Control>().Visible=_aim.Visible=_hint.Visible=_oral.Visible=false;
            GetViewport().GuiReleaseFocus();
            if (_playingLevel==2) StacksBegin(link); else FieldBegin(link);
            VoiceBegin(link);
            return;
        }
        // Sala z wybranej lekcji, z kapusiem i bez prowadzącego AI.
        var cfg = Levels.All[_playingLevel] with { Inspector=false, Adaptive=false, Board = Array.Empty<string>(), Duration = LessonMatch.Duration, GainPerPuff = LessonMatch.Gain, Snitch = true };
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
        var box = _note.GetParent<Control>();
        if (student)
        {
            UiKit.Place(box, 0.5f, 0f, -335, 176, 670, 44);
            if (!link.Match.ExamMode) Note("LPM wdech · PPM wydech · Ctrl pod ławkę · F zeszyt", 8f);
        }
        else
        {
            UiKit.Place(box, 0.5f, 0f, -310, 70, 620, 44);
            Note("Q odpytaj  ·  PPM złap  ·  E działaj  ·  LPM pisz", 6f);
        }
    }

    void EndRound()
    {
        _playing = false;
        VoiceClear();
        if (_playingLevel==2) StacksClear();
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
        _help.Text = "2–5 osób   •   7 lekcji   •   drużyny, rywalizacja i kooperacja   •   Kapuś AI\nZałóż pokój i wyślij znajomym kod albo wklej ich zaproszenie.\nGra testowa przez tymczasowy tunel Cloudflare.";
        _options.Visible = _copy.Visible = _row.Visible = false;
        _copied = 0;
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

    public override void _ExitTree()
    {
        if (_playing) VoiceClear();
        ToolsClear();
        _link?.Dispose();
        if (!_stashed) return;
        _stashed = false;
        foreach (ItemId id in Enum.GetValues<ItemId>()) Inventory.Set(id, _bag[(int)id]);
    }

    void Lobby()
    {
        var link = _link!;
        var m = link.Match;
        bool results = m.Stage == LessonMatch.Phase.Results;
        _start.Visible = link.Host;
        _start.Disabled = !link.CanStart;
        _start.Text = results ? "Rewanż" : "Zacznij zajęcia";
        _copy.Visible = link.Host;
        _copy.Disabled = link.Invite == "";
        _copy.Text = _copy.Disabled ? "Czekam na tunel…" : _copied > 0 ? "Kod skopiowany!" : "Kopiuj zaproszenie";
        _options.Visible = _row.Visible = link.Seat >= 0;
        _map.Disabled = _teams.Disabled = !link.Host || m.Special;
        _mode.Disabled = !link.Host;
        _teams.Text = m.Special ? "Drużyny" : m.Coop ? "Wspólnie kontra AI" : m.Rival ? "Każdy na siebie" : "Drużyny";
        _mode.Text = Subjects[m.Level] + (link.Host ? "   ↔" : "");
        _map.Text = m.Special ? (m.Level==2 ? "Czytelnia" : "Boisko") : (m.Aula ? "Mapa  ·  Aula" : "Mapa  ·  Sala") + (link.Host ? "   ↔" : "");
        for (int i = 0; i < _places.Length; i++)
        {
            var b = _places[i];
            b.Disabled = m.Coop && i==4 || !link.Host && link.Occupied(i);
            b.Primary = link.Seat == i;
            b.Text = (i == 4 ? (m.Coop ? "AI" : m.Level==2 ? "Bibliotekarz" : m.Level==3 ? "Trener" : "Prowadzący") : $"Gracz {i + 1}") + (b.Primary ? " • Ty" : link.Occupied(i) ? " •" : "");
        }
        _title.Text = results ? (m.TeacherWon ? "Wygrywa prowadzący!" : "Wygrywają studenci!")
            : link.Seat < 0 ? "Łączenie…" : $"Lobby   •   {m.Count + (!m.Coop && link.Occupied(4) ? 1 : 0)}/{(m.Coop ? 4 : 5)} graczy";
        if (results)
        {
            string why = m.End switch
            {
                LessonMatch.Ending.Bell => m.TeacherWon ? "Dzwonek. Tablica zapisana, a zaliczeń za mało." : "Dzwonek. Prowadzący nie zdążył zapisać tablicy.",
                LessonMatch.Ending.Passed => "Udało się osiągnąć cel przed dzwonkiem.",
                LessonMatch.Ending.Caught => "Za dużo wpadek, żeby sala mogła jeszcze zaliczyć.",
                _ => "",
            };
            _help.Text = $"{why}\nTablica  {m.Board / LessonMatch.BoardSeconds:P0}\n" + string.Join("\n", m.Class.Select((p, i) =>
                p.Peer == 0 ? "" : (m.ExamMode ? m.ExamLine(i) : $"Ławka {i + 1}   ·   {(p.Done ? "zaliczone" : p.Caught ? "wpadka" : "bez zaliczenia")}   ·   cel {p.Goal:P0}") + (m.Rival ? $" · trafne donosy {m.Tips[i]}" : $" · pomoc {m.Assists[i]}")).Where(s => s != ""));
        }
        else _help.Text = link.Joining;
        if (results)
        {
            if (m.Level==2) _help.Text=m.StacksResult();
            if (m.Level==3) _help.Text=m.FieldResult();
            if (m.Rival && m.Winner>=0) _title.Text=$"Wygrywa gracz {m.Winner+1}!";
        }
        else if (link.Seat>=0)
        {
            string team = m.Special ? "" : m.Coop ? "Wszyscy zdają. H zagadaj · Y ucisz · G pomóż." :
                m.Rival ? "Pierwsze zaliczenie wygrywa. T wybór, N donos." : "Cel grupy: połowa zalicza. T wybór, G pomoc.";
            string controls = m.Level==2 ? (link.Teacher ? "LPM stempluj · PPM przyłap · E podnieś książkę" : "1 przytrzymaj i puść, by rzucić książką · Ctrl schowaj się") : m.Special ? "" : link.Teacher ? "WASD ruch · LPM + mysz pisz · E zadanie · PPM złap · Q odpytaj" :
                m.ExamMode ? "Z / X odpowiedz na pytanie." : "LPM wdech · PPM wydech · Ctrl schowaj · F zeszyt · W okno · 1 spluwka";
            _help.Text=Brief[m.Level]+(m.Course!=0 ? " R akcja. " : " ")+team+"\n"+controls+"\nV mów w pobliżu   ·   F1–F5 wycisz gracza   ·   Esc wyjdź";
        }
        _status.Text = link.Notice != "" ? link.Notice : link.Host ? (link.CanStart ? "Kliknij zajęte miejsce, by zamienić się rolami. Kropka oznacza gracza."
            : "Potrzeba prowadzącego i studenta. Zaproszenie wyślij tylko znajomym.")
            : link.Seat < 0 ? "" : "Wybierz wolne miejsce. Gospodarz rozpoczyna rundę.";

        // Po rundzie fokus mógł trafić do niewidocznego menu gry; klawiatura ma zostać na kartce.
        var focus = GetViewport().GuiGetFocusOwner();
        if (focus != null && !_paper.IsAncestorOf(focus)) (_start.Visible && !_start.Disabled ? _start : _back).GrabFocus();
    }

    public void Handle(InputEvent e)
    {
        if (_playing && _link is {} live)
        {
            if (_playingLevel is 2 or 3)
            {
                if(e is InputEventKey { Pressed:true, Echo:false, PhysicalKeycode:Key.Escape }) Back();
                else if (_playingLevel==2) StacksInput(e); else FieldInput(e);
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
            Back();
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
        if (_link != null)
        {
            _link.Tick(dt, !_playing ? default : _playingLevel==2 ? StacksPad() : _playingLevel==3 ? FieldPad() : Pad());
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
            else Play(link!,step);
            VoiceView(link!,step);
            return;
        }
        if (link != null) Lobby();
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
