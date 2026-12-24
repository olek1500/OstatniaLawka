using Godot;

namespace OstatniaLawka;

/// Suwak narysowany jak podziałka linijki; obsługa myszy i klawiatury zostaje z HSlider.
public partial class InkSlider : HSlider
{
    const int Knob = 30;
    static ImageTexture? _blank;

    public InkSlider()
    {
        CustomMinimumSize = new Vector2(380f, 46f);
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _blank ??= ImageTexture.CreateFromImage(Image.CreateEmpty(Knob, Knob, false, Image.Format.Rgba8));
        foreach (string s in new[] { "grabber", "grabber_highlight", "grabber_disabled" }) AddThemeIconOverride(s, _blank);
        var none = new StyleBoxEmpty();
        foreach (string s in new[] { "slider", "grabber_area", "grabber_area_highlight" }) AddThemeStyleboxOverride(s, none);
    }

    public override void _Ready()
    {
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
        MouseEntered += () => { GrabFocus(); };
        ValueChanged += _ => QueueRedraw();
    }

    public override void _Draw()
    {
        float y = Size.Y * 0.5f, x0 = Knob * 0.5f, x1 = Size.X - Knob * 0.5f;
        float x = Mathf.Lerp(x0, x1, (float)Ratio);
        bool hot = HasFocus();
        for (int i = 0; i <= 10; i++)
        {
            float tx = Mathf.Lerp(x0, x1, i / 10f), h = i % 5 == 0 ? 11f : 6f;
            DrawLine(new Vector2(tx, y + 3f), new Vector2(tx, y + 3f + h), UiKit.InkSoft, 1.6f, true);
        }
        UiKit.Hatch(this, new Rect2(x0, y - 10f, x - x0, 10f), hot ? UiKit.RedPen : UiKit.Ink, 7f, 1.8f);
        UiKit.Pen(this, new Vector2(x0 - 4f, y), new Vector2(x1 + 4f, y), UiKit.Ink, 2.4f, 5);
        DrawCircle(new Vector2(x, y), 12f, UiKit.PaperWhite);
        UiKit.PenEllipse(this, new Vector2(x, y), 12.5f, 12.5f, hot ? UiKit.RedPen : UiKit.Ink, 3f, 2);
    }
}
