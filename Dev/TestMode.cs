using System;
using Godot;

namespace OstatniaLawka;

/// Tryb testowy dla człowieka, z testuj.bat albo: godot --path . -- --test
/// Wszystkie lekcje otwarte, pełny plecak, skróty na klawiszach F. Niczego nie zapisuje do zapisu gracza.
public sealed class TestMode
{
    public static bool Wanted => Array.IndexOf(OS.GetCmdlineUserArgs(), "--test") >= 0;

    const int Cash = 999;
    const float Skip = 20f;     // o tyle sekund przeskakuje F12
    readonly Game _g;
    Label _info = null!;
    bool _safe;                 // podejrzenia stoją na zerze

    public TestMode(Game g)
    {
        _g = g;
        SaveData.ReadOnly = true;
        SaveData.Unlocked = Levels.All.Length;
        Stock();
    }

    /// Pełny plecak, także po „Nowa gra”, która zwykle zaczyna od pustego.
    public void Stock()
    {
        Inventory.Money = Cash;
        foreach (var it in Inventory.Shop) Inventory.Set(it.Id, it.Max);
    }

    public void Build()
    {
        var layer = new CanvasLayer { Name = "Test", Layer = 50, ProcessMode = Node.ProcessModeEnum.Always };
        _info = UiKit.Lbl("", 18, Colors.White);
        _info.AddThemeColorOverride("font_outline_color", Colors.Black);
        _info.AddThemeConstantOverride("outline_size", 6);
        _info.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        _info.GrowVertical = Control.GrowDirection.Begin;
        _info.HorizontalAlignment = HorizontalAlignment.Center;
        layer.AddChild(_info);
        _g.AddChild(layer);
        Show();
    }

    void Show() => _info.Text = $"TEST   F1-F{Levels.All.Length}: lekcja   F10: nietykalność {(_safe ? "WŁ." : "wył.")}   F11: zalicz   F12: {Skip:0} s do przodu";

    /// true, gdy to był skrót testowy.
    public bool Key(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return false;
        int lesson = (int)(k.PhysicalKeycode - Godot.Key.F1);
        if (lesson >= 0 && lesson < Levels.All.Length) { _g.StartLevel(lesson); return true; }
        bool playing = G.S.Phase == GamePhase.Playing;
        switch (k.PhysicalKeycode)
        {
            case Godot.Key.F10:
                _safe = !_safe;
                Show();
                return true;
            case Godot.Key.F11:
                if (playing) Win();
                return true;
            case Godot.Key.F12:
                if (playing) G.S.TimeLeft = Mathf.Max(1f, G.S.TimeLeft - Skip);
                return true;
        }
        return false;
    }

    void Win()
    {
        if (G.X.On) G.X.Right = Math.Max(G.X.Right, ExamState.Pass);
        _g.Rules.ForceWin();
        _g.SetPhase(GamePhase.Won);
    }

    public void BeforeRules()
    {
        if (_safe) G.S.Suspicion = 0f;
    }
}
