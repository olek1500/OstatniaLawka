using System;
using Godot;

namespace OstatniaLawka;

/// Wykres czujności prowadzącego na Automatyce, jak odpowiedź układu na kartce z zajęć: im wyżej, tym krócej pisze i słabiej ostrzega.
public partial class RegulatorCard : Control
{
    public const float W = 300f, H = 150f;
    const float Warn = RegulatorState.Known;    // od tej linii robi się niebezpiecznie
    static readonly Rect2 Plot = new(38f, 50f, W - 58f, 58f);
    readonly Vector2[] _line = new Vector2[RegulatorState.Points + 1];
    int _key;

    public RegulatorCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = 1.1f;
        Visible = false;
    }

    public void Reset()
    {
        Visible = G.R.On;
        _key = -1;
        QueueRedraw();
    }

    public void Tick()
    {
        var r = G.R;
        if (!r.On) return;
        int key = HashCode.Combine(r.At, r.Count, (int)(r.Level * 60f));
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    static float Y(float level) => Plot.End.Y - Mathf.Clamp(level, 0f, 1f) * Plot.Size.Y;

    public override void _Draw()
    {
        var r = G.R;
        bool hot = r.Level > Warn;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), hot ? UiKit.NotePink : UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(W - 60f, 0f), 78f, 24f, 0.10f);
        UiKit.WriteIn(this, UiKit.Hand, "Czujność prowadzącego", 20f, 36f, W - 40f, 23, UiKit.Ink);

        // strefa nad progiem i osie
        DrawRect(new Rect2(Plot.Position, new Vector2(Plot.Size.X, Y(Warn) - Plot.Position.Y)), UiKit.RedMarker);
        for (float x = Plot.Position.X; x < Plot.End.X - 4f; x += 14f)
            DrawLine(new Vector2(x, Y(Warn)), new Vector2(x + 8f, Y(Warn)), UiKit.RedPen, 2f, true);
        Arrow(new Vector2(Plot.Position.X, Plot.End.Y + 5f), new Vector2(Plot.Position.X, Plot.Position.Y - 7f));
        Arrow(new Vector2(Plot.Position.X - 5f, Plot.End.Y), new Vector2(Plot.End.X + 8f, Plot.End.Y));
        UiKit.Write(this, UiKit.Hand, "y", 18f, Plot.Position.Y + 9f, 20, UiKit.InkSoft);
        UiKit.Write(this, UiKit.Hand, "t", Plot.End.X + 2f, Plot.End.Y - 6f, 20, UiKit.InkSoft);

        // przebieg: najnowsza próbka z prawej, na końcu pisak w bieżącym miejscu
        int n = r.Count;
        float step = (Plot.Size.X - 16f) / RegulatorState.Points;
        for (int i = 0; i < n; i++)
        {
            int at = (r.At - n + i + RegulatorState.Points) % RegulatorState.Points;
            _line[i] = new Vector2(Plot.Position.X + i * step, Y(r.Trace[at]));
        }
        var pen = new Vector2(Plot.Position.X + n * step, Y(r.Level));
        _line[n] = pen;
        var ink = hot ? UiKit.RedPen : UiKit.Ink;
        if (n > 0) DrawPolyline(_line.AsSpan(0, n + 1), ink, 3f, true);
        DrawCircle(pen, 5f, ink);

        string word = r.Level > 0.72f ? "zna cię na pamięć" : hot ? "zna twój rytm" : r.Level > 0.22f ? "łapie rytm" : "spokojny";
        UiKit.WriteIn(this, UiKit.HandBold, word, 20f, 138f, W - 40f, 24, hot ? UiKit.RedPen : UiKit.InkSoft);
    }

    void Arrow(Vector2 a, Vector2 b)
    {
        var d = (b - a).Normalized();
        var side = new Vector2(-d.Y, d.X);
        DrawLine(a, b, UiKit.Ink, 2.2f, true);
        DrawLine(b, b - d * 8f + side * 4.5f, UiKit.Ink, 2.2f, true);
        DrawLine(b, b - d * 8f - side * 4.5f, UiKit.Ink, 2.2f, true);
    }
}
