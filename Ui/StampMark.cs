using Godot;

namespace OstatniaLawka;

/// Fioletowa pieczątka dziekanatu, odbita trochę krzywo i nierówno.
public partial class StampMark : Control
{
    public const float W = 236f, H = 84f;
    public string Caption = "Nowy rekord";

    public StampMark() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw() => Paint(this, new Rect2(0f, 0f, W, H), Caption, 30, 1f);

    /// Sama pieczątka w prostokącie r; mniejsze (np. na liście zakupów) dostają cieńsze ramki.
    public static void Paint(CanvasItem ci, Rect2 r, string caption, int size, float alpha)
    {
        float k = r.Size.Y / H, x = r.Position.X, y = r.Position.Y, w = r.Size.X, h = r.Size.Y;
        var ink = new Color(UiKit.StampInk, 0.88f * alpha);
        ci.DrawRect(new Rect2(x + 3f * k, y + 3f * k, w - 6f * k, h - 6f * k), ink, false, Mathf.Max(4.5f * k, 2.6f));
        if (k > 0.7f) ci.DrawRect(new Rect2(x + 11f * k, y + 11f * k, w - 22f * k, h - 22f * k), ink, false, 1.8f);
        UiKit.WriteIn(ci, UiKit.PlainBold, caption, x + 18f * k, y + h * 0.5f + size * 0.34f, w - 36f * k, size, ink, HorizontalAlignment.Center);
        // niedobity tusz
        for (int i = 0; i < 26; i++)
            ci.DrawCircle(new Vector2(x + w * (0.5f + 0.48f * UiKit.Hash(i)), y + h * (0.5f + 0.45f * UiKit.Hash(i + 200))), k * (1.2f + Mathf.Abs(UiKit.Hash(i + 400)) * 1.8f), new Color(UiKit.Paper, 0.75f * alpha));
    }
}
