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
    float _saveIn = -1f;
    bool _loading;

    public void Build(Action onBack)
    {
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
        AddChild(Gap(30f));

        Back = UiKit.Btn("Gotowe", true, onBack);
        Back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        Back.CustomMinimumSize = new Vector2(190f, 56f);
        AddChild(Back);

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
    }

    public void FocusFirst() => _volume.GrabFocus();

    public void Tick(float dt)
    {
        if (_saveIn < 0f) return;
        _saveIn -= dt;
        if (_saveIn < 0f) SaveData.Save();
    }

    /// Dopisuje oczekującą zmianę od razu (zamknięcie strony lub menu).
    public void Flush()
    {
        if (_saveIn < 0f) return;
        _saveIn = -1f;
        SaveData.Save();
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
