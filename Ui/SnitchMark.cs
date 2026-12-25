using Godot;

namespace OstatniaLawka;

/// Karteczka przy prawej krawędzi, gdy kapuś jest odwrócony w stronę gracza albo leży ogłuszony.
public partial class SnitchMark : Control
{
    public const float W = 268f, H = 88f;
    bool _on;
    int _sleep;     // pełne sekundy do przebudzenia, 0 = nie śpi
    Tween? _anim;

    public SnitchMark()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _on = false;
        _sleep = 0;
        _anim?.Kill();
        Visible = false;
    }

    public void Tick()
    {
        int sleep = G.S.SnitchStunned > 0f ? Mathf.CeilToInt(G.S.SnitchStunned) : 0;
        bool want = G.S.SnitchWatching || sleep > 0;
        if (sleep != _sleep && want)    // przy znikaniu zostaje ostatni rysunek
        {
            _sleep = sleep;
            QueueRedraw();
        }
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
        bool sleeping = _sleep > 0;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), sleeping ? UiKit.Paper : UiKit.NotePink, 0f);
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
            if (sleeping) DrawArc(c + new Vector2(x, -3f), 5.5f, 0.35f, Mathf.Pi - 0.35f, 8, UiKit.Ink, 2.4f, true);
            else DrawCircle(c + new Vector2(x - 4f, 0f), 3.4f, UiKit.RedPen);
        }
        if (sleeping)
        {
            DrawArc(c + new Vector2(0f, 15f), 4f, 0f, Mathf.Tau, 12, UiKit.Ink, 2.2f, true);
            Zed(new Vector2(74f, 24f), 5f);
            Zed(new Vector2(86f, 13f), 3.6f);
            UiKit.WriteIn(this, UiKit.Hand, "Kapuś śpi", 92f, 42f, W - 106f, 24, UiKit.Ink);
            UiKit.WriteIn(this, UiKit.PlainBold, $"jeszcze {_sleep} s", 92f, 71f, W - 106f, 20, _sleep <= 3 ? UiKit.RedPen : UiKit.InkSoft);
            return;
        }
        UiKit.Pen(this, c + new Vector2(-7f, 15f), c + new Vector2(6f, 13f), UiKit.Ink, 2.4f, 1);
        UiKit.WriteIn(this, UiKit.Hand, "Kapuś patrzy", 88f, 57f, W - 102f, 24, UiKit.RedPen);
    }

    void Zed(Vector2 c, float r)
        => DrawPolyline(new[] { c + new Vector2(-r, -r), c + new Vector2(r, -r), c + new Vector2(-r, r), c + new Vector2(r, r) }, UiKit.Ink, 2.2f, true);
}
