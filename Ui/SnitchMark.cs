using Godot;

namespace OstatniaLawka;

/// Karteczka przy prawej krawędzi, gdy kapuś jest odwrócony w stronę gracza.
public partial class SnitchMark : Control
{
    public const float W = 268f, H = 88f;
    bool _on;
    Tween? _anim;

    public SnitchMark()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _on = false;
        _anim?.Kill();
        Visible = false;
    }

    public void Tick()
    {
        bool want = G.S.SnitchWatching;
        if (want == _on) return;
        _on = want;
        _anim?.Kill();
        PivotOffset = new Vector2(W, H * 0.5f);
        _anim = CreateTween();
        if (want)
        {
            Visible = true;
            Scale = new Vector2(0.4f, 0.8f);
            Modulate = new Color(1f, 1f, 1f, 0f);
            RotationDegrees = -7f;
            _anim.SetParallel(true);
            _anim.TweenProperty(this, "scale", Vector2.One, 0.24).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            _anim.TweenProperty(this, "rotation_degrees", -2f, 0.24).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            _anim.TweenProperty(this, "modulate:a", 1f, 0.1);
        }
        else
        {
            _anim.TweenProperty(this, "modulate:a", 0f, 0.18);
            _anim.TweenCallback(Callable.From(() => { Visible = false; }));
        }
    }

    public override void _Draw()
    {
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.NotePink, 0f);
        DrawRect(new Rect2(0f, 0f, W, 16f), new Color(0f, 0f, 0f, 0.05f));
        // twarz w okularach zerkająca w lewo
        var c = new Vector2(48f, 48f);
        DrawCircle(c, 27f, new Color("f7e3d2"));
        UiKit.PenEllipse(this, c, 27f, 27f, UiKit.Ink, 2.4f, 3);
        DrawArc(c + new Vector2(0f, -4f), 27f, -2.7f, -0.45f, 16, UiKit.Ink, 6f, true);
        foreach (float x in new[] { -11f, 11f })
        {
            DrawCircle(c + new Vector2(x, -1f), 9f, UiKit.PaperWhite);
            DrawArc(c + new Vector2(x, -1f), 9f, 0f, Mathf.Tau, 20, UiKit.Ink, 2.2f, true);
            DrawCircle(c + new Vector2(x - 4f, 0f), 3.4f, UiKit.RedPen);
        }
        UiKit.Pen(this, c + new Vector2(-7f, 15f), c + new Vector2(6f, 13f), UiKit.Ink, 2.4f, 1);
        UiKit.WriteIn(this, UiKit.Hand, "Kapuś patrzy", 88f, 57f, W - 102f, 24, UiKit.RedPen);
    }
}
