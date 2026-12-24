using Godot;

namespace OstatniaLawka;

/// Otwarty zeszyt: okładka, dwie strony w kratkę, grzbiet ze zszywkami.
public partial class NotebookSpread : Control
{
    public const float W = 860f, H = 800f;
    public const float Spine = 356f;   // x grzbietu
    const float Pad = 10f;

    public NotebookSpread() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        DrawStyleBox(UiKit.CoverBox(), new Rect2(0f, 0f, W, H));
        // brzegi kartek pod spodem
        for (int i = 3; i >= 1; i--)
            DrawRect(new Rect2(Pad - i * 1.5f, Pad + i, W - 2f * Pad + i * 3f, H - 2f * Pad + i * 0.6f), UiKit.PaperDark.Darkened(0.05f * i));

        var left = new Rect2(Pad, Pad, Spine - Pad, H - 2f * Pad);
        var right = new Rect2(Spine, Pad, W - Pad - Spine, H - 2f * Pad);
        UiKit.Sheet(this, left, UiKit.Paper, 24f, 40f, false);
        UiKit.Sheet(this, right, UiKit.Paper, 24f, -1f, false);

        // zagięcie przy grzbiecie
        for (int i = 0; i < 14; i++)
        {
            float a = 0.13f * (1f - i / 14f);
            DrawRect(new Rect2(Spine + i * 2.5f, Pad, 2.5f, right.Size.Y), new Color(0.25f, 0.18f, 0.08f, a));
            DrawRect(new Rect2(Spine - (i + 1) * 2f, Pad, 2f, left.Size.Y), new Color(0.25f, 0.18f, 0.08f, a * 0.8f));
        }
        DrawLine(new Vector2(Spine, Pad), new Vector2(Spine, H - Pad), new Color(0.25f, 0.18f, 0.08f, 0.45f), 1.5f);
        foreach (float y in new[] { H * 0.27f, H * 0.73f })
            DrawLine(new Vector2(Spine, y - 16f), new Vector2(Spine, y + 16f), new Color("8d929b"), 4f, true);
    }
}
