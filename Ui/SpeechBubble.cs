using System;
using Godot;

namespace OstatniaLawka;

/// Dymek z kwestią sprzedawczyni; ogonek pokazuje w lewo w dół, w stronę okienka.
public partial class SpeechBubble : Control
{
    public const float W = 430f;
    const int FontPx = 25;
    const float Line = 34f, Pad = 26f;
    string _text = "";
    string[] _lines = Array.Empty<string>();
    bool _want;
    float _k;

    public SpeechBubble()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Drop()
    {
        _text = "";
        _want = false;
        _k = 0f;
        Visible = false;
    }

    /// Pusty tekst chowa dymek.
    public void Say(string text)
    {
        _want = text.Length > 0;
        if (!_want || (text == _text && Visible)) return;
        _text = text;
        _lines = UiKit.Wrap(UiKit.Hand, text, W - 2f * Pad, FontPx);
        float h = _lines.Length * Line + 40f;
        UiKit.Place(this, 1f, 0f, -W - 44f, 36f, W, h);
        PivotOffset = new Vector2(40f, h + 30f);
        _k = 0f;
        Visible = true;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        if (!Visible) return;
        _k = MeshKit.Damp(_k, _want ? 1f : 0f, 14f, dt);
        if (!_want && _k < 0.03f) { Visible = false; return; }
        Modulate = new Color(1f, 1f, 1f, _k);
        float s = 0.85f + 0.15f * _k;
        Scale = new Vector2(s, s);
    }

    public override void _Draw()
    {
        float h = Size.Y;
        DrawStyleBox(UiKit.BubbleBox(), new Rect2(0f, 0f, W, h));
        Vector2 a = new(58f, h - 3f), tip = new(26f, h + 34f), b = new(104f, h - 3f);
        DrawColoredPolygon(new[] { a + new Vector2(0f, -2f), b + new Vector2(0f, -2f), b, tip, a }, UiKit.PaperWhite);
        DrawPolyline(new[] { a + new Vector2(0f, 1f), tip, b + new Vector2(0f, 1f) }, UiKit.Ink, 3f, true);
        for (int i = 0; i < _lines.Length; i++)
            UiKit.WriteIn(this, UiKit.Hand, _lines[i], Pad, 46f + i * Line, W - 2f * Pad, FontPx, UiKit.Ink);
    }
}
