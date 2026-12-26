using Godot;
using System;
using System.Collections.Generic;

namespace OstatniaLawka;

// Minigra: uczelniany pecet profesora (pulpit retro). Warstwa CanvasLayer 30.
public partial class OnlineRoom
{
    static readonly Color LpGray = new(0.76f, 0.76f, 0.76f), LpNavy = new(0f, 0f, 0.5f), LpTeal = new(0f, 0.5f, 0.5f);
    readonly Random _lpRng = new();
    CanvasLayer? _lpLayer;
    Control _lpDesk = null!, _lpNotes = null!;
    Control? _lpDrag;
    Label _lpHint = null!, _lpClock = null!, _lpToast = null!;
    LineEdit? _lpPass;
    ClassLink? _lpLink;
    int[] _lpTasks = Array.Empty<int>();
    int _lpStep, _lpNoteN;
    bool _lpOpen, _lpDone, _lpSent, _lpCaps;
    float _lpToastT, _lpDoneT, _lpTime;
    string _lpPrev = "";

    void LaptopBegin()
    {
        LaptopClear();
        _lpTasks = Array.Empty<int>(); _lpDone = false; _lpTime = 0f;
    }

    void LaptopClear()
    {
        if (_lpOpen) Input.MouseMode = Input.MouseModeEnum.Captured;
        _lpOpen = false; _lpDrag = null; _lpPass = null;
        if (_lpLayer != null && IsInstanceValid(_lpLayer)) _lpLayer.QueueFree();
        _lpLayer = null;
    }

    void LaptopView(ClassLink link, bool open, float dt)
    {
        _lpLink = link;
        if (open != _lpOpen)
        {
            _lpOpen = open;
            if (open)
            {
                if (_lpLayer == null) LpBuild();
                if (_lpTasks.Length == 0 || _lpDone) LpNewRound(); // inaczej: postęp zachowany
                _lpLayer!.Visible = true;
            }
            else if (_lpLayer != null)
            {
                _lpLayer.Visible = false; _lpDrag = null;
                _lpPass?.ReleaseFocus();
            }
            Input.MouseMode = open ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        }
        if (!open) return;
        if (Input.MouseMode != Input.MouseModeEnum.Visible) Input.MouseMode = Input.MouseModeEnum.Visible;
        _lpTime += dt;
        int min = 7 + (int)(_lpTime / 5f);
        _lpClock.Text = $"{9 + min / 60 % 3}:{min % 60:00}";
        if (_lpToastT > 0f && (_lpToastT -= dt) <= 0f) _lpToast.Visible = false;
        if (_lpDone && !_lpSent && (_lpDoneT -= dt) <= 0f) { _lpSent = true; link.Act(LessonMatch.ActFixed); }
    }

    bool LaptopInput(InputEvent e)
    {
        if (!_lpOpen || _lpLayer == null) return false;
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            bool typing = _lpPass != null && _lpPass.HasFocus();
            if (k.Keycode == Key.Escape || (k.Keycode == Key.E && !typing))
            {
                GetViewport().SetInputAsHandled();
                LpLeave();
            }
        }
        return true; // gra pod spodem nie dostaje wejścia; GUI obsługuje resztę
    }

    void LpLeave() => _lpLink?.Act(LessonMatch.ActQuit);

    // ───────── budowa pulpitu ─────────
    static StyleBoxFlat LpBox(Color bg, Color border, int bw = 2, int pad = 6)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border, BorderBlend = true };
        s.SetBorderWidthAll(bw); s.SetContentMarginAll(pad);
        return s;
    }

    static Label LpLabel(string t, int size = 15, Color? c = null)
    {
        var l = new Label { Text = t };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", c ?? Colors.Black);
        return l;
    }

    Button LpBtn(string t, Action a, int size = 15)
    {
        var b = new Button { Text = t, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        foreach (var n in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
            b.AddThemeColorOverride(n, Colors.Black);
        b.AddThemeStyleboxOverride("normal", LpBox(LpGray, Colors.White));
        b.AddThemeStyleboxOverride("hover", LpBox(LpGray.Lightened(0.25f), Colors.White));
        b.AddThemeStyleboxOverride("pressed", LpBox(LpGray.Darkened(0.2f), new Color(0.25f, 0.25f, 0.25f)));
        b.Pressed += a;
        return b;
    }

    void LpBuild()
    {
        _lpLayer = new CanvasLayer { Layer = 30, Visible = false };
        AddChild(_lpLayer);
        var bg = new ColorRect { Color = LpTeal, MouseFilter = Control.MouseFilterEnum.Stop };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _lpLayer.AddChild(bg);

        var icons = new VBoxContainer { Position = new Vector2(18, 18), MouseFilter = Control.MouseFilterEnum.Ignore };
        icons.AddThemeConstantOverride("separation", 14);
        foreach (var n in new[] { "Mój komputer", "Kosz (pełny)", "Pasjans", "USOS — skrót (2)", "ważne!!!.doc" })
        {
            var row = new HBoxContainer();
            row.AddChild(new ColorRect { Color = new Color(0.95f, 0.9f, 0.6f), CustomMinimumSize = new Vector2(26, 22) });
            row.AddChild(LpLabel(n, 13, Colors.White));
            icons.AddChild(row);
        }
        bg.AddChild(icons);

        _lpNotes = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _lpDesk = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var c in new[] { _lpNotes, _lpDesk }) { c.SetAnchorsPreset(Control.LayoutPreset.FullRect); bg.AddChild(c); }

        var bar = new PanelContainer { GrowVertical = Control.GrowDirection.Begin };
        bar.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        bar.AddThemeStyleboxOverride("panel", LpBox(LpGray, Colors.White, 2, 5));
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 10);
        h.AddChild(LpBtn("▣ Start", () => LpSay("Menu Start się zawiesiło. Jak co semestr."), 16));
        _lpHint = LpLabel("", 16);
        _lpHint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _lpHint.ClipText = true;
        h.AddChild(_lpHint);
        h.AddChild(LpBtn("Odejdź [E / Esc]", LpLeave));
        _lpClock = LpLabel("9:07", 16);
        h.AddChild(_lpClock);
        bar.AddChild(h);
        bg.AddChild(bar);

        _lpToast = LpLabel("", 17);
        _lpToast.AddThemeStyleboxOverride("normal", LpBox(new Color(1f, 1f, 0.82f), Colors.Black, 1, 9));
        _lpToast.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _lpToast.GrowHorizontal = Control.GrowDirection.Both;
        _lpToast.OffsetTop = 14; _lpToast.Visible = false;
        bg.AddChild(_lpToast);
    }

    Vector2 LpScreen => GetViewport().GetVisibleRect().Size;

    void LpSay(string t, float time = 3.2f)
    {
        _lpToast.Text = t; _lpToast.Visible = true; _lpToastT = time;
        _lpToast.ResetSize();
    }

    VBoxContainer LpWin(string title, Vector2 pos, out PanelContainer win, float minW = 420)
    {
        var w = win = new PanelContainer { Position = pos, CustomMinimumSize = new Vector2(minW, 0) };
        w.AddThemeStyleboxOverride("panel", LpBox(LpGray, Colors.White, 3, 3));
        var v = new VBoxContainer();
        var bar = new PanelContainer { MouseDefaultCursorShape = Control.CursorShape.Move };
        bar.AddThemeStyleboxOverride("panel", LpBox(LpNavy, LpNavy, 0, 5));
        bar.AddChild(LpLabel(title, 15, Colors.White));
        bar.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                _lpDrag = mb.Pressed ? w : null;
                if (mb.Pressed) w.MoveToFront();
            }
            else if (e is InputEventMouseMotion mm && _lpDrag == w)
                w.Position = (w.Position + mm.Relative).Clamp(new Vector2(-w.Size.X + 80, 0), LpScreen - new Vector2(80, 80));
        };
        v.AddChild(bar);
        var m = new MarginContainer();
        foreach (var s in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) m.AddThemeConstantOverride(s, 12);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 9);
        m.AddChild(body); v.AddChild(m); w.AddChild(v);
        _lpDesk.AddChild(w);
        return body;
    }

    void LpNote(string text, bool pink = false)
    {
        var p = new PanelContainer
        {
            Position = new Vector2(LpScreen.X - 290 - _lpRng.Next(30), 50 + _lpNoteN++ * 165),
            RotationDegrees = _lpRng.Next(-6, 7), MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var sb = LpBox(pink ? new Color(1f, 0.72f, 0.8f) : new Color(1f, 0.93f, 0.45f), new Color(0, 0, 0, 0.25f), 1, 12);
        sb.ShadowColor = new Color(0, 0, 0, 0.35f); sb.ShadowSize = 5; sb.ShadowOffset = new Vector2(3, 4);
        p.AddThemeStyleboxOverride("panel", sb);
        p.AddChild(LpLabel(text, 17, new Color(0.1f, 0.1f, 0.35f)));
        _lpNotes.AddChild(p);
    }

    // ───────── runda ─────────
    void LpNewRound()
    {
        var all = new List<int> { 0, 1, 2, 3 };
        int n = _lpRng.Next(2, 4);
        _lpTasks = new int[n];
        for (int i = 0; i < n; i++) { int k = _lpRng.Next(all.Count); _lpTasks[i] = all[k]; all.RemoveAt(k); }
        _lpStep = 0; _lpDone = _lpSent = false;
        LpShowStep();
    }

    void LpNext()
    {
        _lpStep++;
        LpSay("✔ Działa! Profesor kiwa głową z uznaniem.", 2f);
        LpShowStep();
    }

    void LpShowStep()
    {
        foreach (var c in _lpDesk.GetChildren()) c.QueueFree();
        foreach (var c in _lpNotes.GetChildren()) c.QueueFree();
        _lpPass = null; _lpDrag = null; _lpNoteN = 0;
        var pos = LpScreen * new Vector2(0.16f, 0.16f) + new Vector2(_lpRng.Next(90), _lpRng.Next(60));
        if (_lpStep >= _lpTasks.Length)
        {
            _lpDone = true; _lpDoneT = 1.1f;
            _lpHint.Text = "Wszystko działa. Do następnej awarii.";
            var b = LpWin("Sukces", LpScreen * 0.3f, out _);
            b.AddChild(LpLabel("Slajdy świecą na ścianie.\nProfesor: „No widzi pan, samo się naprawiło.”", 18));
            b.AddChild(LpBtn("Odejdź od komputera", LpLeave, 17));
            return;
        }
        string pre = $"Zadanie {_lpStep + 1}/{_lpTasks.Length}: ";
        switch (_lpTasks[_lpStep])
        {
            case 0: _lpHint.Text = pre + "zaloguj profesora (hasło jest na karteczce)."; LpLogin(pos); break;
            case 1: _lpHint.Text = pre + "znajdź i otwórz właściwe slajdy z karteczki."; LpFiles(pos); break;
            case 2: _lpHint.Text = pre + "ustaw rzutnik — dobre wejście i obraz na obu ekranach."; LpBeam(pos); break;
            default: _lpHint.Text = pre + "zamknij wyskakujące okienka. Niczego nie kupuj!"; LpPopups(); break;
        }
    }

    // ───────── zadanie: logowanie ─────────
    void LpLogin(Vector2 pos)
    {
        string[] pw = { "Rektor1987", "Dziekan2003", "Indeks44Ects", "Sesja2Termin", "Katedra7B" };
        int k = _lpRng.Next(pw.Length);
        string good = pw[k];
        _lpCaps = true; _lpPrev = "";
        if (_lpRng.Next(2) == 0) LpNote("STARE!!! nie działa:\n" + pw[(k + 2) % pw.Length], true);
        LpNote("hasło do kompa:\n" + good + "\n(wielkość liter WAŻNA)");
        LpNote("PIN do ksero: 0000\nnie mylić!!", true);

        var b = LpWin("Logowanie — Uczelnia 98 SE", pos, out _);
        b.AddChild(LpLabel("Użytkownik:  prof_kowalski\nHasło (jawne — profesor „musi widzieć, co pisze”):"));
        var le = _lpPass = new LineEdit { MaxLength = 20, ContextMenuEnabled = false };
        le.AddThemeFontSizeOverride("font_size", 20);
        le.AddThemeColorOverride("font_color", Colors.Black);
        le.AddThemeColorOverride("caret_color", Colors.Black);
        le.AddThemeStyleboxOverride("normal", LpBox(Colors.White, new Color(0.3f, 0.3f, 0.3f)));
        le.AddThemeStyleboxOverride("focus", LpBox(Colors.White, LpNavy));
        le.TextChanged += t =>
        {
            if (_lpCaps && t.Length > _lpPrev.Length && t.StartsWith(_lpPrev))
            {
                var add = t[_lpPrev.Length..].ToCharArray();
                for (int i = 0; i < add.Length; i++) add[i] = char.IsUpper(add[i]) ? char.ToLower(add[i]) : char.ToUpper(add[i]);
                t = _lpPrev + new string(add);
                le.Text = t; le.CaretColumn = t.Length;
            }
            _lpPrev = t;
        };
        b.AddChild(le);
        Button caps = null!;
        caps = LpBtn("", () => { _lpCaps = !_lpCaps; caps.Text = _lpCaps ? "● Caps Lock: WŁĄCZONY" : "○ Caps Lock: wyłączony"; le.GrabFocus(); });
        caps.Text = "● Caps Lock: WŁĄCZONY";
        void Try()
        {
            if (le.Text == good) { LpNext(); return; }
            LpSay(string.Equals(le.Text, good, StringComparison.OrdinalIgnoreCase)
                ? "Prawie! Litery mają odwróconą wielkość — zerknij na lampkę Caps Lock."
                : le.Text.Length == 0 ? "Kliknij pole i wpisz hasło z żółtej karteczki." : "Błędne hasło. Żółta karteczka nie kłamie.");
            le.GrabFocus();
        }
        le.TextSubmitted += _ => Try();
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(caps);
        row.AddChild(LpBtn("Zaloguj  ⏎", Try));
        row.AddChild(LpBtn("Wyczyść", () => { le.Text = _lpPrev = ""; le.GrabFocus(); }));
        b.AddChild(row);
        le.CallDeferred(Control.MethodName.GrabFocus);
    }

    // ───────── zadanie: bałagan w plikach ─────────
    void LpFiles(Vector2 pos)
    {
        string[] tags = { "FINAL", "FINAL_v2", "OSTATECZNY", "naprawde_ostatni", "poprawiony", "kopia(3)" };
        string[] junk = { "grzyby_2004.jpg", "pasjans.exe", "Nowy dokument (7).txt", "kolokwium_ODPOWIEDZI.doc", "sterownik_rzutnika.zip" };
        string[] oops = { "To zdjęcia z grzybobrania. Sala bije brawo.", "Nie ta wersja — na slajdzie literówka w tytule.", "To zeszłoroczny wykład. Studenci już go mają.", "Otworzył się Pasjans. Profesor: „O, zostaw!”" };
        int n = _lpRng.Next(3, 12), g = _lpRng.Next(tags.Length);
        string good = $"wyklad_{n:00}_{tags[g]}.ppt";
        LpNote($"DZIŚ: wykład {n}\nplik z dopiskiem\n„{tags[g]}”\n(nie ten z 2019!)");
        var files = new List<string> { $"wyklad_{n + 1:00}_{tags[g]}.ppt", $"wyklad_{n - 1:00}_{tags[g]}.ppt", $"wyklad_{n:00}_{tags[g]}_2019.ppt" };
        foreach (var t in tags) files.Add($"wyklad_{n:00}_{t}.ppt");
        files.Add(junk[_lpRng.Next(junk.Length)]); files.Add(junk[_lpRng.Next(junk.Length)] + " — skrót");
        for (int i = files.Count - 1; i > 0; i--) { int j = _lpRng.Next(i + 1); (files[i], files[j]) = (files[j], files[i]); }

        var b = LpWin("C:\\Moje dokumenty\\WYKLADY_nowe_NOWE(2)", pos, out _, 560);
        b.AddChild(LpLabel($"Obiektów: {files.Count}   |   Kliknij plik, aby otworzyć"));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8); grid.AddThemeConstantOverride("v_separation", 6);
        foreach (var f in files)
        {
            var name = f;
            var btn = LpBtn("▤ " + name, () => { if (name == good) LpNext(); else LpSay(oops[_lpRng.Next(oops.Length)]); }, 14);
            btn.Alignment = HorizontalAlignment.Left;
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            grid.AddChild(btn);
        }
        b.AddChild(grid);
    }

    // ───────── zadanie: rzutnik ─────────
    void LpBeam(Vector2 pos)
    {
        string[] src = { "VGA 1", "VGA 2", "HDMI", "S-Video", "Antena TV" };
        string[] modes = { "Tylko laptop", "Tylko rzutnik", "Klonuj ekran" };
        int good = _lpRng.Next(4), sel = -1, mode = _lpRng.Next(2);
        LpNote($"RZUTNIK w tej sali:\nwejście {src[good]}\n— pan Zdzisiek, woźny");
        LpNote($"sala 12: {src[(good + 1 + _lpRng.Next(3)) % 4]}\n(to NIE ta sala)", true);

        var b = LpWin("Właściwości: Ekran (Fn + F5)", pos, out _, 520);
        var view = LpLabel("BRAK SYGNAŁU", 22, new Color(0.4f, 0.75f, 1f));
        view.HorizontalAlignment = HorizontalAlignment.Center;
        view.CustomMinimumSize = new Vector2(0, 76);
        view.VerticalAlignment = VerticalAlignment.Center;
        view.AddThemeStyleboxOverride("normal", LpBox(new Color(0.02f, 0.02f, 0.18f), new Color(0.2f, 0.2f, 0.2f), 3));
        b.AddChild(LpLabel("Podgląd ściany:"));
        b.AddChild(view);
        b.AddChild(LpLabel("Wejście rzutnika:"));
        var row = new HBoxContainer();
        for (int i = 0; i < src.Length; i++)
        {
            int id = i;
            row.AddChild(LpBtn(src[i], () => { sel = id; view.Text = "Wybrano: " + src[id] + "\n(kliknij „Zastosuj”)"; }));
        }
        b.AddChild(row);
        b.AddChild(LpLabel("Profesor chce widzieć slajdy i u siebie, i na ścianie:"));
        Button mb = null!;
        mb = LpBtn("", () => { mode = (mode + 1) % 3; mb.Text = "Tryb: " + modes[mode] + "  ↻"; });
        mb.Text = "Tryb: " + modes[mode] + "  ↻";
        b.AddChild(mb);
        b.AddChild(LpBtn("Zastosuj", () =>
        {
            if (sel == good && mode == 2) { LpNext(); return; }
            if (sel < 0) LpSay("Najpierw wybierz wejście — woźny zostawił karteczkę.");
            else if (sel == 4) { view.Text = "▒▒ TELEEXPRESS ▒▒"; LpSay("Na ścianie leci telewizja. Studenci zachwyceni, profesor mniej."); }
            else if (sel != good) { view.Text = "BRAK SYGNAŁU\n" + src[sel]; LpSay("Niebieski ekran na ścianie. To nie to wejście."); }
            else if (mode == 0) { view.Text = "BRAK SYGNAŁU"; LpSay("Wejście dobre, ale obraz został tylko na laptopie. Zmień tryb."); }
            else { view.Text = "SLAJD 1"; LpSay("Ściana świeci, ale laptop zgasł. Profesor: „Gdzie moje notatki?!”"); }
        }, 17));
    }

    // ───────── zadanie: wyskakujące okienka ─────────
    void LpPopups()
    {
        string[] txt = { "Licencja antywirusa wygasła 1843 dni temu!", "Wykryto 37 zagrożeń (w tym Pasjans).", "Zainstalować pasek narzędzi „SuperSzukaj”?", "Baza wirusów jest starsza niż studenci." };
        int left = 3;
        LpNote("NIC NIE KUPOWAĆ!\nzamykać małym\n„nie, dziękuję”\n— informatyk");
        for (int i = 0; i < 3; i++)
        {
            var b = LpWin("Antywirus BAZYL 2001", LpScreen * new Vector2(0.12f + 0.11f * i, 0.12f + 0.13f * i), out var win, 400);
            var w = win;
            void Jump()
            {
                w.Position = new Vector2(_lpRng.Next(40, (int)(LpScreen.X * 0.55f)), _lpRng.Next(30, (int)(LpScreen.Y * 0.5f)));
                w.MoveToFront();
                LpSay("Okienko uciekło i chce numeru karty. Szukaj małego przycisku.");
            }
            b.AddChild(LpLabel("⚠ " + txt[(i + _lpRng.Next(2)) % txt.Length], 16));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(LpBtn("KUP TERAZ!!!", Jump, 18));
            row.AddChild(LpBtn("Przypomnij za 5 s", Jump, 15));
            b.AddChild(row);
            var no = LpBtn("nie, dziękuję", () => { w.QueueFree(); if (--left <= 0) LpNext(); else LpSay($"Zamknięte. Jeszcze {left}.", 1.5f); }, 11);
            no.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            b.AddChild(no);
        }
    }
}
