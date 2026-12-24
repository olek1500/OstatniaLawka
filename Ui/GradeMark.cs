using Godot;

namespace OstatniaLawka;

/// Ocena czerwonym długopisem, zakreślona kółkiem, które dorysowuje się w animacji (Progress 0..1).
public partial class GradeMark : Control
{
    public const float W = 210f, H = 170f;
    string _value = "";
    int _stars = -1;
    float _progress = 1f;

    public GradeMark() => MouseFilter = MouseFilterEnum.Ignore;

    /// stars < 0 chowa gwiazdki.
    public void Fill(string value, int stars)
    {
        _value = value;
        _stars = stars;
        SetProgress(0f);
    }

    public void SetProgress(float p)
    {
        _progress = p;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_progress <= 0f) return;
        var c = new Vector2(W * 0.5f, 68f);
        DrawSetTransform(c, -0.09f, Vector2.One);
        var ink = new Color(UiKit.RedPen, Mathf.Clamp(_progress * 4f, 0f, 1f));
        UiKit.WriteIn(this, UiKit.HandBold, _value, -80f, 24f, 160f, 66, ink, HorizontalAlignment.Center);
        UiKit.PenEllipse(this, Vector2.Zero, 90f, 54f, UiKit.RedPen, 4f, 2, _progress * 1.4f - 0.4f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (_stars < 0) return;
        for (int i = 0; i < 3; i++)
        {
            bool on = i < _stars && _progress > 0.5f + i * 0.2f;
            UiKit.Star(this, new Vector2(c.X - 36f + i * 36f, 150f), 14f, on, on ? UiKit.RedPen : UiKit.InkFaint, 2.2f);
        }
    }
}
