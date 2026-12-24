using System;
using Godot;

namespace OstatniaLawka;

/// Czas do dzwonka: zegarek z kurczącym się wycinkiem i cyfry.
public partial class BellCard : Control
{
    public const float W = 250f, H = 104f;
    float _total = 90f;
    int _key;

    public BellCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = 1.2f;
    }

    public void Reset(LevelConfig cfg)
    {
        _total = Mathf.Max(cfg.Duration, 1f);
        QueueRedraw();
    }

    public void Tick()
    {
        float t = G.S.TimeLeft;
        // zwykle 2 razy na sekundę, w końcówce częściej, bo zegarek się trzęsie
        int key = t < 15f ? HashCode.Combine(1, (int)(t * 12f)) : (int)(t * 2f);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = Mathf.Max(G.S.TimeLeft, 0f);
        bool late = t < 15f;
        var ink = late ? UiKit.RedPen : UiKit.Ink;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(W - 52f, 0f), 76f, 26f, 0.14f);

        var c = new Vector2(54f, 53f);
        if (late) c += new Vector2(UiKit.Hash((int)(t * 12f)), UiKit.Hash((int)(t * 12f) + 9)) * 2.2f;
        const float r = 30f;
        DrawCircle(c, r, UiKit.PaperWhite);
        float part = Mathf.Clamp(t / _total, 0f, 1f);
        if (part > 0.98f)
        {
            DrawCircle(c, r - 3f, new Color(ink, 0.24f));
        }
        else if (part > 0.01f)
        {
            int n = Mathf.Max(2, (int)(40f * part));
            var pie = new Vector2[n + 2];
            pie[0] = c;
            for (int i = 0; i <= n; i++)
            {
                float a = -Mathf.Pi * 0.5f - Mathf.Tau * part * i / n;
                pie[i + 1] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r - 3f);
            }
            DrawColoredPolygon(pie, new Color(ink, 0.24f));
            DrawLine(c, pie[n + 1], ink, 3f, true);
        }
        DrawLine(c, c + new Vector2(0f, -r + 8f), ink, 2.2f, true);
        UiKit.PenEllipse(this, c, r, r, ink, 3f, 4);
        DrawArc(c + new Vector2(-20f, -29f), 9f, 2.4f, 5.7f, 12, ink, 3f, true);
        DrawArc(c + new Vector2(20f, -29f), 9f, 3.7f, 7.0f, 12, ink, 3f, true);

        int sec = Mathf.CeilToInt(t);
        UiKit.WriteIn(this, UiKit.HandBold, $"{sec / 60}:{sec % 60:00}", 102f, 52f, W - 116f, 34, ink);
        UiKit.WriteIn(this, UiKit.Plain, "do dzwonka", 104f, 84f, W - 116f, 20, late ? UiKit.RedPen : UiKit.InkSoft);
    }
}
