using Godot;
using System;
using System.Linq;

namespace OstatniaLawka;

public partial class OnlineRoom : Node3D
{
    readonly Game _game;
    ClassLink? _link;
    readonly CanvasLayer _layer = new() { Layer = 15 };
    readonly Camera3D _cam = new() { Fov = 68, Near = 0.06f };
    readonly StudentModel[] _students = new StudentModel[5];
    readonly Label3D[] _names = new Label3D[5];
    readonly TeacherModel _teacher = new();
    readonly LineEdit _ip = new() { PlaceholderText = "Wklej kod od znajomego", MaxLength = 100 };
    PanelContainer _paper = null!;
    Label _title = null!, _help = null!, _status = null!, _top = null!, _bottom = null!, _notice = null!;
    InkButton _host = null!, _join = null!, _start = null!, _back = null!;
    bool _playing;
    float _time;
    readonly InkButton[] _places = new InkButton[5];
    HBoxContainer _row = null!;
    InkButton _copy = null!;
    float _copied;
    static readonly string[] Tasks = { "", "telefon", "drzemka", "ściąga" };
    static readonly string[] Keys = { "", "F", "S", "E" };

    public OnlineRoom(Game game) { _game = game; }

    public void Open()
    {
        AddChild(_layer);
        var root = UiKit.Full(new Control { Theme = UiKit.SharedTheme });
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
        _help = Text(23, UiKit.InkSoft, UiKit.Plain);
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

        Label Strip(float anchor, float y, float width, int size, Color bg)
        {
            var panel = UiKit.Place(new PanelContainer(), 0.5f, anchor, -width / 2, y, width, 62);
            panel.AddThemeStyleboxOverride("panel", UiKit.PaperBox(bg, 16, 8));
            root.AddChild(panel);
            var label = UiKit.Lbl("", size, UiKit.Ink, UiKit.PlainBold);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            panel.AddChild(label);
            return label;
        }
        _top = Strip(0, 14, 1020, 23, UiKit.Paper);
        _bottom = Strip(1, -84, 1240, 22, UiKit.Paper);
        _notice = Strip(0, 92, 690, 22, UiKit.Note);
        AddChild(_cam);
        BuildClass();
        ResetLobby("");
    }

    void ShowGame(bool play)
    {
        _playing = play;
        _paper.GetParent<Control>().Visible = !play;
        foreach (var label in new[] { _top, _bottom, _notice }) label.GetParent<Control>().Visible = play;
        _game.Students.Visible = _game.Player.Visible = _game.Teacher.Visible = !play;
        foreach (var s in _students) s.Visible = play;
        _teacher.Visible = play;
        if (play)
        {
            _cam.Current = true;
            _game.Room.SetBoard(Levels.All[0]);
            GetViewport().GuiReleaseFocus();
        }
        else _game.Player.Cam.Current = true;
    }

    void ResetLobby(string message)
    {
        _link?.Dispose();
        _link = null;
        ShowGame(false);
        _title.Text = "Ostatnia ławka  /  Multiplayer";
        _help.Text = "2–5 osób   •   90 sekund   •   Kapuś AI\nZałóż pokój i wyślij znajomym kod albo wklej ich zaproszenie.\nGra testowa przez tymczasowy tunel Cloudflare.";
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
        if (_link != null) ResetLobby("");
        else _game.CloseOnline();
    }

    public override void _ExitTree() => _link?.Dispose();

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
            _help.Text = $"Tablica  {m.Board / LessonMatch.BoardSeconds:P0}\n" + string.Join("\n", m.Class.Select((p, i) =>
                p.Peer == 0 ? "" : $"Ławka {i + 1}   ·   {(p.Done ? "cel wykonany" : p.Caught ? "złapany" : "koniec czasu")}   ·   {(int)(p.Work / LessonMatch.TaskSeconds)}/3").Where(s => s != ""));
        }
        else
        {
            _help.Text = link.Seat < 0 ? "Sprawdzam zaproszenie…" :
                (link.Teacher ? "Zapisz tablicę i powstrzymaj studentów. Trzymaj SPACJĘ, żeby pisać. Puść i wskaż klawiszem 1–4 osobę przyłapaną na gorącym uczynku. Za pomyłkę tracisz 3 s."
                : "Wykonaj trzy tajne zadania. Trzymaj wskazany klawisz i puść, zanim prowadzący Cię zauważy. Uważaj na kapusia! Wygrywacie też, gdy tablica pozostanie niepełna.");
        }
        _status.Text = link.Host ? (link.CanStart ? "Kliknij zajęte miejsce, by zamienić się rolami. Kropka oznacza gracza."
            : "Potrzeba prowadzącego i studenta. Zaproszenie wyślij tylko znajomym.")
            : link.Seat < 0 ? "" : "Wybierz wolne miejsce. Gospodarz rozpoczyna rundę.";
    }

    public void Handle(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            Back();
        }
        else if (_playing && _link is { Teacher: true })
        {
            int seat = (int)key.PhysicalKeycode - (int)Key.Key1;
            _link.Accuse(seat);
        }
    }

    public void Tick(float dt)
    {
        if (_link == null) return;
        _copied -= dt;
        bool Down(Key k) => GetWindow().HasFocus() && Input.IsPhysicalKeyPressed(k);
        int action = Down(Key.F) ? 1 : Down(Key.S) ? 2 : Down(Key.E) ? 3 : 0;
        dt = Mathf.Min(dt, 0.25f);
        _link.Tick(dt, action, Down(Key.Space));
        if (_link.ErrorText != "") { ResetLobby(_link.ErrorText); return; }
        bool running = _link.Match.Stage == LessonMatch.Phase.Playing;
        if (_playing != running) ShowGame(running);
        if (!running) { Lobby(); return; }
        _time += dt;
        DrawClass(_link, dt);
        UpdateText(_link);
    }

    void UpdateText(ClassLink link)
    {
        var m = link.Match;
        string role = link.Teacher ? "Prowadzący" : $"Ławka {link.Seat + 1}";
        string mode = m.Writing ? "Pisanie" : m.Turn > 0 ? "Obrót" : "Obserwacja";
        _top.Text = $"{role}      •      {Math.Ceiling(m.Left):0} s      •      Tablica {m.Board / LessonMatch.BoardSeconds:P0}      •      {mode}      •      Esc  Wyjdź";
        string info = m.Watching >= 0 && m.Class[m.Watching].Active ? $"Kapuś obserwuje ławkę {m.Watching + 1}" : "Dokończ tablicę";
        if (link.Teacher)
        {
            _bottom.Text = m.Cooldown > 0 ? $"Kolejne wskazanie za {m.Cooldown:0.0} s"
                : "SPACJA   Pisz na tablicy     •     Puść i wskaż numer ławki 1–4, gdy ktoś łamie zasady";
        }
        else
        {
            var p = m.Class[link.Seat];
            int n = (int)(p.Work / LessonMatch.TaskSeconds);
            _bottom.Text = p.Caught ? "Przyłapano Cię! Obserwujesz pozostałych graczy." : p.Done ? "Trzy zadania gotowe! Czekaj na dzwonek."
                : $"Zadanie {n + 1}/3    •    Przytrzymaj {Keys[p.Task]} — {Tasks[p.Task]}     •     {p.Work - n * LessonMatch.TaskSeconds:0.0} / 7 s     •     Podejrzenie kapusia {p.Attention / 2:P0}";
            if (p.Active && p.Evidence > 0 && p.Held == 0) info = "Jeszcze przez moment można Cię przyłapać!";
        }
        if (m.ReportTime > 0) info = $"Kapuś wskazuje ławkę {m.Report + 1}!   {m.ReportTime:0.0} s";
        if (m.CallTime > 0) info = $"Ławka {m.LastCall + 1}   •   {(m.Correct ? "Przyłapano!" : "Fałszywy alarm!")}";
        _notice.Text = info;
    }
}
