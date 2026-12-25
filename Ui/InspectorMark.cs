using Godot;

namespace OstatniaLawka;

/// Karteczka przy prawej krawędzi od chwili, gdy na salę wejdzie hospitant: co robi teraz i czy patrzy na gracza.
/// Żółta = podnosi głowę, czerwona = patrzy.
public partial class InspectorMark : Control
{
    public const float W = 268f, H = 96f;
    bool _on;
    InspectStep _step;
    Tween? _anim;

    public InspectorMark()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _on = false;
        _step = InspectStep.Away;
        _anim?.Kill();
        Visible = false;
    }

    public void Tick()
    {
        var h = G.H;
        bool want = h.Here;
        bool fresh = want && h.Step != _step;
        if (fresh)
        {
            _step = h.Step;
            QueueRedraw();
        }
        if (want != _on)
        {
            _on = want;
            if (want) Pop(0.4f, -7f);
            else Fade();
        }
        else if (fresh && _step is InspectStep.Tell or InspectStep.Watch) Pop(1.16f, -5f);    // ostrzeżenie ma drgnąć
    }

    void Pop(float from, float deg)
    {
        _anim?.Kill();
        PivotOffset = new Vector2(W, H * 0.5f);
        Visible = true;
        Modulate = Colors.White;
        Scale = new Vector2(from, from);
        RotationDegrees = deg;
        _anim = CreateTween();
        _anim.SetParallel(true);
        _anim.TweenProperty(this, "scale", Vector2.One, 0.24).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        _anim.TweenProperty(this, "rotation_degrees", 1.6f, 0.24).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    void Fade()
    {
        _anim?.Kill();
        _anim = CreateTween();
        _anim.TweenProperty(this, "modulate:a", 0f, 0.18);
        _anim.TweenCallback(Callable.From(() => { Visible = false; }));
    }

    public override void _Draw()
    {
        bool tell = _step == InspectStep.Tell, watch = _step == InspectStep.Watch;
        var sheet = new Rect2(0f, 0f, W, H);
        UiKit.Sheet(this, sheet, watch ? TeacherEyes.Stare : tell ? UiKit.Note : UiKit.Paper, 0f);
        DrawRect(new Rect2(0f, 0f, W, 16f), new Color(0f, 0f, 0f, 0.05f));
        if (watch) DrawRect(sheet, UiKit.RedPen, false, 5f);
        DrawFace(new Vector2(52f, 52f), tell, watch);

        string top = _step is InspectStep.Enter or InspectStep.Sit ? "Hospitacja:" : tell ? "Podnosi" : "Hospitant";
        string low = _step is InspectStep.Enter or InspectStep.Sit ? "idzie" : tell ? "głowę..." : watch ? "patrzy!" : "notuje";
        UiKit.WriteIn(this, UiKit.Hand, top, 100f, 44f, W - 114f, 24, watch || tell ? UiKit.Ink : UiKit.InkSoft);
        UiKit.WriteIn(this, UiKit.HandBold, low, 100f, 78f, W - 114f, 29, UiKit.Ink);
    }

    /// Łysina, okulary i wąs. Głowa pochylona nad notatkami albo podniesiona.
    void DrawFace(Vector2 c, bool tell, bool watch)
    {
        bool notes = _step == InspectStep.Notes;
        float look = watch ? 0f : tell ? 2f : notes ? 6f : 0f;       // jak nisko patrzy
        DrawCircle(c, 28f, new Color("f1dcc8"));
        UiKit.PenEllipse(this, c, 28f, 28f, UiKit.Ink, 2.4f, 5);
        foreach (float side in new[] { -1f, 1f })                    // siwe boki zamiast fryzury
            DrawArc(c, 28f, side < 0f ? 2.75f : -0.35f, side < 0f ? 3.55f : 0.40f, 8, new Color("a9a59c"), 6f, true);
        DrawArc(c + new Vector2(-9f, -17f), 8f, 3.5f, 4.6f, 6, new Color(1f, 1f, 1f, 0.8f), 3f, true);
        foreach (float x in new[] { -11f, 11f })
        {
            var eye = c + new Vector2(x, look - 2f);
            DrawCircle(eye, 9f, UiKit.PaperWhite);
            DrawArc(eye, 9f, 0f, Mathf.Tau, 20, UiKit.Ink, 2.4f, true);
            if (notes) DrawArc(eye + new Vector2(0f, -3f), 6f, 0.45f, Mathf.Pi - 0.45f, 8, UiKit.Ink, 2.4f, true);
            else DrawCircle(eye + new Vector2(watch ? -2.5f : tell ? -1f : -4f, tell ? 4f : 0.5f), watch ? 4.4f : 3.4f, watch ? UiKit.RedPen : UiKit.Ink);
            if (watch) DrawLine(eye + new Vector2(x < 0f ? -9f : 9f, -15f), eye + new Vector2(x < 0f ? 7f : -7f, -10f), UiKit.Ink, 3.6f, true);
        }
        DrawLine(c + new Vector2(-3f, look - 2f), c + new Vector2(3f, look - 2f), UiKit.Ink, 2.2f, true);
        DrawLine(c + new Vector2(-9f, look + 13f), c + new Vector2(0f, look + 10.5f), new Color("8e8a82"), 5f, true);
        DrawLine(c + new Vector2(0f, look + 10.5f), c + new Vector2(9f, look + 13f), new Color("8e8a82"), 5f, true);
        if (!notes) return;
        // notes z piórem na dole karteczki
        var pad = new Rect2(c.X - 24f, c.Y + 21f, 40f, 17f);
        DrawRect(pad, UiKit.PaperWhite);
        UiKit.PenRect(this, pad, UiKit.Ink, 2f, 4, 1f);
        DrawLine(pad.Position + new Vector2(6f, 6f), pad.Position + new Vector2(26f, 6f), UiKit.InkSoft, 1.8f, true);
        DrawLine(pad.Position + new Vector2(6f, 11f), pad.Position + new Vector2(19f, 11f), UiKit.InkSoft, 1.8f, true);
        DrawLine(pad.Position + new Vector2(21f, 11f), pad.Position + new Vector2(38f, -7f), UiKit.Ink, 4f, true);
    }
}
