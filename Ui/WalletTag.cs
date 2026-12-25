using Godot;

namespace OstatniaLawka;

/// Stan portfela: dwie monety i kwota, która przelicza się po zakupie.
public partial class WalletTag : Control
{
    public const float W = 154f, H = 46f;
    float _shown;
    Tween? _anim;

    public WalletTag() => MouseFilter = MouseFilterEnum.Ignore;

    public void Fill(int zl, bool animate)
    {
        _anim?.Kill();
        if (!animate || !IsVisibleInTree()) { SetShown(zl); return; }
        _anim = CreateTween();
        _anim.TweenMethod(Callable.From<float>(SetShown), _shown, (float)zl, 0.4);
    }

    void SetShown(float zl)
    {
        _shown = zl;
        QueueRedraw();
    }

    public override void _Draw()
    {
        string text = $"{Mathf.RoundToInt(_shown)} zł";
        int size = UiKit.FitSize(UiKit.HandBold, text, W - 48f, 27);
        float w = UiKit.TextWidth(UiKit.HandBold, text, size), x = W - w - 2f;
        Coin(new Vector2(x - 30f, 27f), new Color("cfd4da"));
        Coin(new Vector2(x - 20f, 21f), new Color("f0c64a"));
        UiKit.Write(this, UiKit.HandBold, text, x, 33f, size, UiKit.Ink);
    }

    void Coin(Vector2 c, Color fill)
    {
        DrawCircle(c, 11f, fill);
        UiKit.PenEllipse(this, c, 11f, 11f, UiKit.Ink, 2f, (int)c.Y);
        DrawArc(c, 6.5f, 3.4f, 5.4f, 8, new Color(UiKit.Ink, 0.55f), 1.6f, true);
    }
}
