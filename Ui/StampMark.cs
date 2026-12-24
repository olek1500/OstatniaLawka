using Godot;

namespace OstatniaLawka;

/// Fioletowa pieczątka dziekanatu, odbita trochę krzywo i nierówno.
public partial class StampMark : Control
{
    public const float W = 236f, H = 84f;
    public string Caption = "Nowy rekord";

    public StampMark() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        var ink = new Color(UiKit.StampInk, 0.88f);
        DrawRect(new Rect2(3f, 3f, W - 6f, H - 6f), ink, false, 4.5f);
        DrawRect(new Rect2(11f, 11f, W - 22f, H - 22f), ink, false, 1.8f);
        UiKit.WriteIn(this, UiKit.PlainBold, Caption, 18f, 52f, W - 36f, 30, ink, HorizontalAlignment.Center);
        // niedobity tusz
        for (int i = 0; i < 26; i++)
            DrawCircle(new Vector2(W * (0.5f + 0.48f * UiKit.Hash(i)), H * (0.5f + 0.45f * UiKit.Hash(i + 200))), 1.2f + Mathf.Abs(UiKit.Hash(i + 400)) * 1.8f, new Color(UiKit.Paper, 0.75f));
    }
}
