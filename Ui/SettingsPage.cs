using System;
using Godot;

namespace OstatniaLawka;

/// Prawa strona zeszytu z ustawieniami. Pola SaveData stosuje Game co klatkę, tu tylko zmiana i zapis. Zapis chwilę po ostatniej zmianie, żeby suwak nie pisał pliku co klatkę.
public partial class SettingsPage : VBoxContainer
{
    public InkButton Back = null!;
    InkSlider _volume = null!, _sens = null!;
    InkCheck _full = null!;
    Label _volumeText = null!, _sensText = null!;
    ResetBox _reset = null!;
    Action _onWiped = null!;
    float _saveIn = -1f;
    bool _loading;
    static readonly StringName Esc = "ui_cancel";

    public void Build(Action onBack, Action onWiped)
    {
        _onWiped = onWiped;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
        AddChild(UiKit.Lbl("Ustawienia", 34, UiKit.Ink, UiKit.HandBold));
        AddChild(Gap(14f));

        (_volume, _volumeText) = AddSlider("Głośność", 0.0, 1.0, 0.05);
        AddChild(Gap(16f));
        (_sens, _sensText) = AddSlider("Czułość myszy", 0.03, 0.3, 0.005);
        AddChild(Gap(16f));

        _full = new InkCheck { Caption = "Pełny ekran" };
        AddChild(_full);
        AddChild(Gap(4f));

        _reset = new ResetBox();
        AddChild(_reset);
        _reset.Build(() => { Bus.RaiseUiClick(); Ask(); }, Wipe, () => { Bus.RaiseUiClick(); Cancel(); });
        AddChild(Gap(4f));

        Back = UiKit.Btn("Gotowe", true, onBack);
        Back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        Back.CustomMinimumSize = new Vector2(190f, 56f);
        AddChild(Back);
        foreach (var b in new[] { _reset.Open, _reset.Yes, _reset.No })
        {
            b.FocusNeighborTop = b.GetPathTo(_full);
            b.FocusNeighborBottom = b.GetPathTo(Back);
        }
        Rest(false);

        _volume.ValueChanged += v => { if (!_loading) { SaveData.Volume = (float)v; Changed(); } };
        _sens.ValueChanged += v => { if (!_loading) { SaveData.Sensitivity = (float)v; Changed(); } };
        _full.Toggled += on =>
        {
            if (_loading) return;
            Bus.RaiseUiClick();
            SaveData.Fullscreen = on;
            Changed();
        };
    }

    public void Load()
    {
        _loading = true;
        _volume.Value = SaveData.Volume;
        _sens.Value = SaveData.Sensitivity;
        _full.ButtonPressed = SaveData.Fullscreen;
        _full.QueueRedraw();
        _loading = false;
        ShowValues();
        Rest(false);
    }

    public void FocusFirst() => _volume.GrabFocus();

    public void Tick(float dt)
    {
        // Esc działa bez względu na to, gdzie jest fokus
        if (_reset.Asking && Input.IsActionJustPressed(Esc)) Cancel();
        if (_saveIn < 0f) return;
        _saveIn -= dt;
        if (_saveIn < 0f) SaveData.Save();
    }

    /// Zamknięcie strony lub menu: dopisuje oczekującą zmianę od razu i porzuca pytanie o reset.
    public void Flush()
    {
        if (_reset.Asking) Rest(false);
        if (_saveIn < 0f) return;
        _saveIn = -1f;
        SaveData.Save();
    }

    // --- reset postępu ---
    public void Ask()
    {
        _reset.Ask();
        Route(_reset.No);
        _reset.No.GrabFocus();
    }

    void Cancel()
    {
        Rest(false);
        (_reset.Open.Disabled ? Back : _reset.Open).GrabFocus();
    }

    void Wipe()
    {
        _saveIn = -1f;      // Wipe sam zapisuje plik, razem z niezapisaną jeszcze zmianą ustawień
        SaveData.Wipe();
        Bus.RaiseUiClick();
        Rest(true);
        Back.GrabFocus();
        _onWiped();
    }

    void Rest(bool done)
    {
        _reset.Rest(Fresh(), done);
        Route(_reset.Open);
    }

    /// Sąsiedzi strony wchodzą strzałkami na podany przycisk. Nieaktywny albo ukryty Godot przeskakuje dalej, do jego sąsiada.
    void Route(InkButton middle)
    {
        _full.FocusNeighborBottom = _full.GetPathTo(middle);
        Back.FocusNeighborTop = Back.GetPathTo(middle);
    }

    /// Świeży zapis, czyli dokładnie to, co zostawia SaveData.Wipe().
    static bool Fresh()
    {
        if (SaveData.Arrived || SaveData.Unlocked > 1 || SaveData.EndingsSeen > 0 || Inventory.Money != SaveData.StartMoney) return false;
        foreach (var it in Inventory.Shop)
            if (Inventory.Has(it.Id) > 0) return false;
        for (int i = 0; i < Levels.All.Length; i++)
            if (SaveData.Best(i) > 0 || SaveData.Stars(i) > 0) return false;
        return true;
    }

    void Changed()
    {
        _saveIn = 0.4f;
        ShowValues();
    }

    void ShowValues()
    {
        _volumeText.Text = $"{Mathf.RoundToInt(SaveData.Volume * 100f)}%";
        _sensText.Text = $"{Mathf.RoundToInt((SaveData.Sensitivity - 0.03f) / 0.27f * 9f) + 1} z 10";
    }

    (InkSlider, Label) AddSlider(string name, double min, double max, double step)
    {
        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        var title = UiKit.Lbl(name, 24, UiKit.Ink, UiKit.Hand);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var value = UiKit.Lbl("", 22, UiKit.InkSoft, UiKit.PlainBold);
        head.AddChild(title);
        head.AddChild(value);
        AddChild(head);
        var s = new InkSlider { MinValue = min, MaxValue = max, Step = step };
        AddChild(s);
        return (s, value);
    }

    static Control Gap(float h) => new() { CustomMinimumSize = new Vector2(0f, h), MouseFilter = MouseFilterEnum.Ignore };
}
