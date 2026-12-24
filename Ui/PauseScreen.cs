using Godot;

namespace OstatniaLawka;

/// Pauza jako żółta karteczka. Działa bez Tick, na tweenach i sygnałach przycisków.
public partial class PauseScreen : UiScreen
{
    const float W = 400f, H = 396f;
    SheetCard _card = null!;
    InkButton _resume = null!;

    public override void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddDim(0.45f);
        _card = UiKit.Place(new SheetCard { Tint = UiKit.Note, Grid = 0f }, 0.5f, 0.5f, -W * 0.5f, -H * 0.5f, W, H);
        AddChild(_card);
        var title = UiKit.Place(UiKit.Lbl("Przerwa", 40, UiKit.Ink, UiKit.HandBold), 0f, 0f, 20f, 30f, W - 40f, 74f);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        _card.AddChild(title);

        var list = UiKit.Place(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, 70f, 130f, W - 140f, 220f);
        list.AddThemeConstantOverride("separation", 14);
        _card.AddChild(list);
        _resume = AddBtn(list, "Wznów", true, Bus.RaiseUiResume);
        AddBtn(list, "Od nowa", false, Bus.RaiseUiRestart);
        AddBtn(list, "Menu", false, Bus.RaiseUiMenu);
    }

    protected override void OnOpen()
    {
        DropIn(Anim(), _card, 6f, -1.5f);
        _resume.GrabFocus();
    }
}
