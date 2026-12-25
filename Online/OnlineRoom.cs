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
        _tag = Tag(16, 330, 21, UiKit.Paper);
        _note = Tag(70, 620, 21, UiKit.Note);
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
        _playing = true;
        _round = link.Round;
        // Pierwsza lekcja z gry solo, tylko dłuższa, z kapusiem i bez prowadzącego AI.
        var cfg = Levels.All[0] with { Duration = LessonMatch.Duration, GainPerPuff = LessonMatch.Gain, Snitch = true };
        _game.ResetFor(cfg);
        _game.Teacher.Visible = false;
        SeatClass(link);
        _game.Player.Visible = student;
        _game.Hud.Online = true;
        _game.Hud.Visible = student;
        _game.Hud.HideWindow();
        _game.SetPhase(GamePhase.Playing);
        _cam.Environment = _game.Player.Cam.Environment;
        _cam.Attributes = _game.Player.Cam.Attributes;
        if (!student) _cam.Current = true;

        _paper.GetParent<Control>().Visible = false;
        _hud.Visible = true;
        GetViewport().GuiReleaseFocus();
        var box = _note.GetParent<Control>();
        if (student)
        {
            UiKit.Place(box, 1f, 1f, -646, -70, 620, 44);
            Note("LPM wdech   ·   PPM wydech   ·   Ctrl pod ławkę   ·   F zeszyt", 10f);
        }
        else
        {
            UiKit.Place(box, 0.5f, 0f, -310, 70, 620, 44);
            Note("Zapisz tablicę przed dzwonkiem i nie daj sali zaliczyć.", 7f);
        }
    }

    void EndRound()
    {
        _playing = false;
        ClearClass();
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
        _help.Text = "2–5 osób   •   lekcja analizy, 2 minuty   •   Kapuś AI\nZałóż pokój i wyślij znajomym kod albo wklej ich zaproszenie.\nGra testowa przez tymczasowy tunel Cloudflare.";
        _copy.Visible = _row.Visible = false;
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
        _copy.Text = _copy.Disabled ? "Tworzę zaproszenie…" : _copied > 0 ? "Kod skopiowany!" : "Kopiuj zaproszenie";
        _row.Visible = link.Seat >= 0;
        for (int i = 0; i < _places.Length; i++)
        {
            var b = _places[i];
            b.Disabled = !link.Host && link.Occupied(i);
            b.Primary = link.Seat == i;
            b.Text = (i == 4 ? "Prowadzący" : $"Ł. {i + 1}") + (b.Primary ? " • Ty" : link.Occupied(i) ? " •" : "");
        }
        _title.Text = results ? (m.TeacherWon ? "Wygrywa prowadzący!" : "Wygrywają studenci!")
            : link.Seat < 0 ? "Łączenie…" : $"Lobby   •   {m.Count + (link.Occupied(4) ? 1 : 0)}/5 graczy";
        if (results)
        {
            string why = m.End switch
            {
                LessonMatch.Ending.Bell => m.TeacherWon ? "Dzwonek. Tablica zapisana, a zaliczeń za mało." : "Dzwonek. Prowadzący nie zdążył zapisać tablicy.",
                LessonMatch.Ending.Passed => "Połowa sali zrobiła swoje pod nosem prowadzącego.",
                LessonMatch.Ending.Caught => "Za dużo wpadek, żeby sala mogła jeszcze zaliczyć.",
                _ => "",
            };
            _help.Text = $"{why}\nTablica  {m.Board / LessonMatch.BoardSeconds:P0}\n" + string.Join("\n", m.Class.Select((p, i) =>
                p.Peer == 0 ? "" : $"Ławka {i + 1}   ·   {(p.Done ? "zaliczone" : p.Caught ? "wpadka" : "bez zaliczenia")}   ·   cel {p.Goal:P0}").Where(s => s != ""));
        }
        else
        {
            _help.Text = link.Seat < 0 ? "Sprawdzam zaproszenie…" : link.Teacher
                ? "Prowadzisz analizę. WASD chodzisz po sali, myszą się rozglądasz. Przy tablicy trzymaj LPM, żeby pisać. Widzisz urządzenie albo dym? Wyceluj w winnego i kliknij PPM. Fałszywy alarm kosztuje 4 s. Wygrywasz, gdy wyłapiesz tylu, że połowa sali już nie zaliczy, albo gdy do dzwonka zapiszesz całą tablicę."
                : "Siedzisz w ławce jak na zwykłej lekcji: LPM wdech, PPM wydech, Ctrl pod ławkę, F wachlowanie zeszytem. Zrób cel i pozbądź się dymu, zanim prowadzący Cię przyłapie. Uważaj na kapusia. Sala wygrywa, gdy zaliczy połowa studentów albo gdy tablica nie będzie pełna do dzwonka.";
        }
        _status.Text = link.Host ? (link.CanStart ? "Kliknij zajęte miejsce, by zamienić się rolami. Kropka oznacza gracza."
            : "Potrzeba prowadzącego i studenta. Zaproszenie wyślij tylko znajomym.")
            : link.Seat < 0 ? "" : "Wybierz wolne miejsce. Gospodarz rozpoczyna rundę.";

        // Po rundzie fokus mógł trafić do niewidocznego menu gry; klawiatura ma zostać na kartce.
        var focus = GetViewport().GuiGetFocusOwner();
        if (focus != null && !_paper.IsAncestorOf(focus)) (_start.Visible && !_start.Disabled ? _start : _back).GrabFocus();
    }

    public void Handle(InputEvent e)
    {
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
        else if (leading && key.PhysicalKeycode == Key.E) TryAccuse();
    }

    public void Tick(float dt)
    {
        dt = Mathf.Min(dt, 0.1f);
        float step = Mathf.Min(dt, 0.05f);      // moduły gry liczą na krok najwyżej 0,05 s
        _copied -= dt;
        if (_link != null)
        {
            _link.Tick(dt, _playing ? Pad() : default);
            if (_link.ErrorText != "") ResetLobby(_link.ErrorText);
        }
        var link = _link;
        bool running = link != null && link.Match.Stage == LessonMatch.Phase.Playing;
        if (running && (!_playing || _round != link!.Round)) BeginRound();
        else if (!running && _playing) EndRound();
        if (running) { Play(link!, step); return; }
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

    void DrawHud(ClassLink link, float dt)
    {
        var m = link.Match;
        bool teacher = link.Teacher;
        _noteT -= dt;
        _note.GetParent<Control>().Visible = _noteT > 0f;
        _tag.GetParent<Control>().Visible = teacher;
        _hint.Visible = teacher && !m.Over;
        _aim.Visible = teacher && !m.Over && !_held && _turn <= 0f;
        if (!teacher) return;

        int left = Mathf.CeilToInt(m.Left);
        _tag.Text = $"{left / 60}:{left % 60:00}   ·   Tablica {m.Board / LessonMatch.BoardSeconds:P0}";
        _hint.Text = _held ? "Puść, żeby odwrócić się do sali"
            : m.Cooldown > 0f ? $"Fałszywy alarm. Wskażesz znowu za {m.Cooldown:0.0} s"
            : m.Board >= LessonMatch.BoardSeconds ? "Tablica zapisana. Pilnuj sali do dzwonka      PPM  wskaż winnego"
            : _tPos.Y < LessonMatch.WriteZone ? "LPM  pisz na tablicy      PPM  wskaż winnego"
            : "WASD  chodź      PPM  wskaż winnego      przy tablicy LPM  pisz";
        _aim.Modulate = Aimed(link) >= 0 ? UiKit.Note : Colors.White;
    }
}
