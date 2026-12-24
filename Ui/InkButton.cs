using Godot;

namespace OstatniaLawka;

/// Przycisk pisany ręcznie. Główny ma ramkę z długopisu, zwykły dostaje podkreślenie, gdy jest wybrany.
public partial class InkButton : Button
{
    public bool Primary;
    public int Seed = 1;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        // jedno podświetlenie naraz: najechanie myszą przejmuje fokus
        MouseEntered += () => { if (!Disabled && IsVisibleInTree()) GrabFocus(); };
    }

    public override void _Draw()
    {
        bool hot = !Disabled && (HasFocus() || IsHovered());
        var color = hot ? UiKit.RedPen : UiKit.Ink;
        if (Primary)
        {
            var r = new Rect2(5f, 5f, Size.X - 10f, Size.Y - 10f);
            UiKit.PenRect(this, r, color, hot ? 3.2f : 2.4f, Seed);
            if (hot) UiKit.PenRect(this, r.Grow(3.5f), UiKit.RedSoft, 2f, Seed + 9);
            return;
        }
        if (!hot) return;
        var font = GetThemeFont("font");
        int size = GetThemeFontSize("font_size");
        float w = UiKit.TextWidth(font, Text, size);
        float x = Alignment == HorizontalAlignment.Left ? 16f : (Size.X - w) * 0.5f;
        float y = Size.Y * 0.5f + size * 0.62f;
        UiKit.Pen(this, new Vector2(x - 4f, y), new Vector2(x + w + 6f, y - 2f), UiKit.RedPen, 3f, Seed);
    }
}
