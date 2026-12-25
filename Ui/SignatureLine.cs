using Godot;

namespace OstatniaLawka;

/// Podpis prowadzącego z zawijasem i podpisaną kreską pod spodem.
public partial class SignatureLine : Control
{
    public const float W = 330f, H = 96f;
    string _who = "", _role = "";

    public SignatureLine() => MouseFilter = MouseFilterEnum.Ignore;

    public void Fill(string who, string role = "prowadzącego")
    {
        _who = who;
        _role = role;
        QueueRedraw();
    }

    public override void _Draw()
    {
        int size = UiKit.FitSize(UiKit.Hand, _who, W - 60f, 30);
        float w = UiKit.TextWidth(UiKit.Hand, _who, size), x = (W - w) * 0.5f;
        DrawSetTransform(new Vector2(0f, 6f), -0.03f, Vector2.One);
        UiKit.Write(this, UiKit.Hand, _who, x, 42f, size, UiKit.RedPen);
        var curl = new Vector2[22];
        for (int i = 0; i < curl.Length; i++)
        {
            float t = i / (curl.Length - 1f);
            curl[i] = new Vector2(x + w + 26f - t * (w + 34f), 46f + Mathf.Sin(t * 7f) * 5f * (1f - t));
        }
        DrawPolyline(curl, UiKit.RedPen, 2.4f, true);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        DrawLine(new Vector2(20f, 64f), new Vector2(W - 20f, 64f), UiKit.InkSoft, 1.5f);
        UiKit.WriteIn(this, UiKit.Plain, $"podpis {_role}", 20f, 88f, W - 40f, 20, UiKit.InkSoft, HorizontalAlignment.Center);
    }
}
