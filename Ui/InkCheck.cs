using Godot;

namespace OstatniaLawka;

/// Kratka do odhaczenia z podpisem.
public partial class InkCheck : Button
{
    public string Caption = "";

    public InkCheck()
    {
        ToggleMode = true;
        CustomMinimumSize = new Vector2(380f, 48f);
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public override void _Ready()
    {
        MouseEntered += () => { GrabFocus(); };
    }

    public override void _Draw()
    {
        bool hot = HasFocus() || IsHovered();
        float cy = Size.Y * 0.5f;
        var box = new Rect2(6f, cy - 14f, 28f, 28f);
        UiKit.PenRect(this, box, hot ? UiKit.RedPen : UiKit.Ink, 2.6f, 4);
        if (ButtonPressed) UiKit.Tick(this, box.GetCenter(), 10f, UiKit.RedPen, 4f);
        UiKit.WriteIn(this, UiKit.Hand, Caption, 50f, cy + 9f, Size.X - 54f, 24, hot ? UiKit.RedPen : UiKit.Ink);
    }
}
