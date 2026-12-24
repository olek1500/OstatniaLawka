using Godot;

namespace OstatniaLawka;

/// Krótki komunikat na żółtej karteczce, przyklejanej na chwilę pod oczami prowadzącego.
public partial class ToastNote : Control
{
    public const float H = 46f;
    string _text = "";
    int _size = 25;
    Tween? _anim;

    public bool Busy => Visible;
    public ulong ShownAt { get; private set; }

    public ToastNote()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Pop(string text, float y, float tilt)
    {
        _text = text;
        _size = UiKit.FitSize(UiKit.HandBold, text, 520f, 25);
        float w = UiKit.TextWidth(UiKit.HandBold, text, _size) + 44f;
        Size = new Vector2(w, H);
        Position = new Vector2(-w * 0.5f, y);
        PivotOffset = new Vector2(w * 0.5f, H * 0.5f);
        RotationDegrees = tilt;
        Scale = new Vector2(1.35f, 1.35f);
        Modulate = new Color(1f, 1f, 1f, 0f);
        Visible = true;
        ShownAt = Time.GetTicksMsec();
        QueueRedraw();

        _anim?.Kill();
        _anim = CreateTween();
        _anim.TweenProperty(this, "modulate:a", 1f, 0.08);
        _anim.Parallel().TweenProperty(this, "scale", Vector2.One, 0.22).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        _anim.TweenInterval(1.5);
        _anim.TweenProperty(this, "modulate:a", 0f, 0.3);
        _anim.TweenCallback(Callable.From(() => { Visible = false; }));
    }

    public void Drop()
    {
        _anim?.Kill();
        Visible = false;
    }

    public override void _Draw()
    {
        UiKit.Sheet(this, new Rect2(Vector2.Zero, Size), UiKit.Note, 0f);
        DrawRect(new Rect2(0f, 0f, Size.X, 11f), new Color(0f, 0f, 0f, 0.05f));
        UiKit.Write(this, UiKit.HandBold, _text, 22f, 32f, _size, UiKit.Ink);
    }
}
