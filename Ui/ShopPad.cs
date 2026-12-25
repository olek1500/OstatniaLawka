using Godot;

namespace OstatniaLawka;

/// Notes na spirali: tło listy zakupów.
public partial class ShopPad : Control
{
    public const float W = 606f, H = 850f, Top = 18f, Margin = 44f;

    public ShopPad() => MouseFilter = MouseFilterEnum.Stop;

    public override void _Draw()
    {
        // kartki pod spodem
        for (int i = 3; i >= 1; i--)
            DrawRect(new Rect2(i * 1.6f, Top + i * 2.4f, W, H - Top), UiKit.PaperDark.Darkened(0.05f * i));
        UiKit.Sheet(this, new Rect2(0f, Top, W, H - Top), UiKit.Paper, 24f, Margin);
        for (float x = 26f; x < W - 14f; x += 30f)
        {
            DrawCircle(new Vector2(x, Top + 13f), 5f, new Color(0.16f, 0.14f, 0.12f, 0.75f));
            DrawArc(new Vector2(x, Top + 2f), 10f, 1.5f, 5.2f, 14, new Color("6d737c"), 4f, true);
            DrawArc(new Vector2(x - 1f, Top + 2f), 10f, 2.4f, 4.4f, 10, new Color("c9ced6"), 1.6f, true);
        }
    }
}
