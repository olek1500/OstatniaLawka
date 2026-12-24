using System;
using Godot;

namespace OstatniaLawka;

/// Rozbicie punktów jak rubryki w dzienniku; wiersze pojawiają się po kolei.
public partial class ScoreTable : Control
{
    public const float W = 430f, RowH = 46f;
    (string Label, string Value, bool Strong)[] _rows = Array.Empty<(string, string, bool)>();
    float _reveal;

    public int Count => _rows.Length;

    public ScoreTable() => MouseFilter = MouseFilterEnum.Ignore;

    public void Fill((string Label, string Value, bool Strong)[] rows)
    {
        _rows = rows;
        SetReveal(0f);
    }

    /// Ile wierszy widać; część ułamkowa to przezroczystość następnego.
    public void SetReveal(float n)
    {
        _reveal = n;
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            float a = Mathf.Clamp(_reveal - i, 0f, 1f);
            if (a <= 0f) break;
            var (label, value, strong) = _rows[i];
            float y = i * RowH + 32f;
            var ink = new Color(strong ? UiKit.RedPen : UiKit.Ink, a);
            UiKit.WriteIn(this, strong ? UiKit.HandBold : UiKit.Hand, label, 0f, y, 290f, strong ? 28 : 24, ink);
            UiKit.WriteIn(this, strong ? UiKit.HandBold : UiKit.PlainBold, value, 290f, y, W - 290f, strong ? 30 : 23, ink, HorizontalAlignment.Right);
            UiKit.Pen(this, new Vector2(0f, y + 12f), new Vector2(W, y + 12f), new Color(UiKit.InkFaint, UiKit.InkFaint.A * a), 1.6f, i, 0.5f);
        }
    }
}
