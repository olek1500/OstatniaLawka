using System;
using Godot;

namespace OstatniaLawka;

/// Podejrzenie prowadzącego: para oczu na skrawku kartki. Otwierają się i czerwienieją, a gdy patrzy na gracza, źrenice idą na wprost.
/// Obok kreda, która skrobie tylko wtedy, gdy prowadzący naprawdę pisze.
public partial class TeacherEyes : Control
{
    public const float W = 356f, H = 140f;
    const float Rx = 45f;
    static readonly Vector2 Away = new(13f, -6f);

    readonly Vector2[] _paper = UiKit.TornShape(new Rect2(0f, 0f, W, H), 5, 6f, false, true);
    float _open, _susp, _chalk, _frameT, _blink;
    Vector2 _look = Away;
    int _frame, _key;

    public TeacherEyes() => MouseFilter = MouseFilterEnum.Ignore;

    public void Reset()
    {
        _open = 0.2f;
        _susp = 0f;
        _chalk = 1f;
        _blink = 0f;
        _look = Away;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        var s = G.S;
        bool looking = s.Gaze > 0.3f;
        _susp = MeshKit.Damp(_susp, s.Suspicion, 12f, dt);
        float open = Mathf.Clamp(0.20f + s.Suspicion * 0.80f + (looking ? 0.22f : 0f), 0f, 1f);

        _frameT += dt;
        if (_frameT > 0.11f)
        {
            _frameT = 0f;
            _frame = (_frame + 1) % 36;
            if (_frame == 0 && s.Suspicion < 0.5f) _blink = 0.13f;
        }
        if (_blink > 0f) { _blink -= dt; open = 0.05f; }
        _open = MeshKit.Damp(_open, open, _blink > 0f ? 40f : 13f, dt);

        var target = looking ? new Vector2(0f, 1.5f) : Away;
        _look = _look.Lerp(target, 1f - Mathf.Exp(-16f * dt));
        _chalk = MeshKit.Damp(_chalk, s.Teacher == TeacherState.Writing ? 1f : 0f, 22f, dt);

        bool lively = _chalk > 0.05f || _susp > 0.65f;
        int key = HashCode.Combine((int)(_open * 60f), (int)(_look.X * 4f), (int)(_look.Y * 4f), (int)(_susp * 120f), (int)(_chalk * 12f), lively ? _frame : 0);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        UiKit.TornPaper(this, _paper, UiKit.Paper);
        UiKit.GridLines(this, new Rect2(0f, 0f, W, H - 7f), 24f);

        var shake = _susp > 0.65f ? new Vector2(UiKit.Hash(_frame), UiKit.Hash(_frame + 50)) * (_susp - 0.65f) * 7f : Vector2.Zero;
        DrawEye(new Vector2(112f, 55f) + shake, -1f);
        DrawEye(new Vector2(220f, 55f) + shake, 1f);
        if (_chalk > 0.05f) DrawChalk(new Vector2(311f, 52f));

        var bar = new Rect2(48f, 105f, 260f, 15f);
        var fill = UiKit.Ink.Lerp(UiKit.RedPen, Mathf.Clamp(_susp * 2f - 0.3f, 0f, 1f));
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * _susp, bar.Size.Y)), new Color(fill, 0.28f));
        UiKit.Hatch(this, new Rect2(bar.Position, new Vector2(bar.Size.X * _susp, bar.Size.Y)), fill, 7f, 2.4f);
        UiKit.PenRect(this, bar, UiKit.Ink, 2.2f, 2, 2f);
    }

    /// Kształt powieki: 1 na środku, 0 w kącikach.
    static float Lid(float x) => Mathf.Max(0f, 1f - x * x / (Rx * Rx));

    void DrawEye(Vector2 c, float side)
    {
        float up = 5f + 24f * _open, low = 5f + 14f * _open;
        const int n = 16;
        var shape = new Vector2[n * 2];
        var lidTop = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float x = Mathf.Lerp(-Rx, Rx, i / (float)n);
            shape[i] = lidTop[i] = c + new Vector2(x, -up * Lid(x));
            if (i > 0 && i < n) shape[2 * n - i] = c + new Vector2(x, low * Lid(x));
        }
        float red = Mathf.Clamp(_susp * 1.25f - 0.15f, 0f, 1f);
        DrawColoredPolygon(shape, UiKit.PaperWhite.Lerp(new Color("ef9d8d"), red));

        if (red > 0.15f)    // żyłki
        {
            var vein = new Color(UiKit.RedPen, red * 0.85f);
            for (int i = 0; i < 3; i++)
                foreach (float dir in new[] { -1f, 1f })
                {
                    float x = dir * (Rx - 4f), y = (i - 1) * 2.2f;
                    DrawPolyline(new[] { c + new Vector2(x, y * 0.4f), c + new Vector2(x - dir * 7f, y + UiKit.Hash(i) * 1.5f), c + new Vector2(x - dir * 13f, y * 1.7f) }, vein, 1.5f, true);
                }
        }

        var iris = UiKit.Ink.Lerp(new Color("7a1712"), red);
        LidClippedDisc(c, 17f, up, low, iris);
        LidClippedDisc(c, 8f - 3f * red, up, low, new Color("0c1020"));
        if (_open > 0.3f) DrawCircle(c + _look + new Vector2(-5.5f, -5.5f), 3.2f, Colors.White);

        UiKit.Outline(this, shape, UiKit.Ink, 2f);
        DrawPolyline(lidTop, UiKit.Ink, 4.2f, true);

        // brew: przy podejrzeniu wewnętrzny koniec schodzi w dół
        float lift = 12f + 5f * _open;
        var inner = c + new Vector2(-side * 32f, -up - lift + 15f * _susp + 3f);
        var outer = c + new Vector2(side * 42f, -up - lift + 7f - 6f * _susp + 3f);
        inner.Y = Mathf.Max(inner.Y, 7f);
        outer.Y = Mathf.Max(outer.Y, 7f);
        UiKit.Pen(this, inner, outer, UiKit.Ink, 5f, side > 0f ? 1 : 2, 1.4f);
    }

    /// Krąg przycięty powiekami (powieki są funkcją x, więc wystarczy ograniczyć y).
    void LidClippedDisc(Vector2 c, float r, float up, float low, Color color)
    {
        const int n = 22;
        var p = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.5f) * Mathf.Tau / n;
            float x = _look.X + Mathf.Cos(a) * r, y = _look.Y + Mathf.Sin(a) * r;
            float k = Lid(x);
            p[i] = c + new Vector2(x, Mathf.Clamp(y, -up * k + 0.4f, low * k - 0.4f));
        }
        DrawColoredPolygon(p, color);
    }

    void DrawChalk(Vector2 c)
    {
        var ink = new Color(UiKit.Ink, _chalk);
        // gryzmoł, który dopisuje się pod kredą
        int len = 3 + _frame % 6;
        var line = new Vector2[len + 1];
        for (int i = 0; i <= len; i++) line[i] = c + new Vector2(-24f + i * 4.6f, 17f + (i % 2 == 0 ? 4f : -4f));
        DrawPolyline(line, ink, 2.4f, true);
        var tip = line[len] + new Vector2(1f, -2f);
        var dir = new Vector2(0.62f, -0.78f);
        var side = dir.Orthogonal() * 4.6f;
        var stick = new[] { tip - side, tip + dir * 27f - side, tip + dir * 27f + side, tip + side };
        DrawColoredPolygon(stick, new Color(UiKit.PaperWhite, _chalk));
        UiKit.Outline(this, stick, ink, 2.2f);
        for (int i = 0; i < 3; i++)
            DrawCircle(tip + new Vector2(UiKit.Hash(_frame * 3 + i) * 9f, 6f + Mathf.Abs(UiKit.Hash(_frame * 5 + i)) * 7f), 1.4f, new Color(UiKit.InkSoft, _chalk));
    }
}
