using System;
using Godot;

namespace OstatniaLawka;

/// Lewy dolny róg: okno (stan i czas do ponownego użycia) oraz zeszyt do machania.
public partial class WindowCard : Control
{
    public const float W = 338f, H = 124f;
    const float CooldownMax = 18f;
    int _key, _frame;
    float _frameT;

    public WindowCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = 0.9f;
    }

    public void Reset() => QueueRedraw();

    public void Tick(float dt)
    {
        var s = G.S;
        if (s.Fanning)
        {
            _frameT += dt;
            if (_frameT > 0.09f) { _frameT = 0f; _frame = 1 - _frame; }
        }
        else _frame = 0;
        int key = HashCode.Combine((int)(s.WindowOpen * 20f), (int)(s.WindowCooldown * 4f), s.Fanning, _frame);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var s = G.S;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(W * 0.5f, 0f), 88f, 26f, 0.06f);

        bool open = s.WindowOpen > 0.15f, waiting = !open && s.WindowCooldown > 0.05f;
        DrawWindow(new Rect2(16f, 18f, 44f, 42f), s.WindowOpen, waiting);
        UiKit.KeyCap(this, new Rect2(74f, 20f, 38f, 38f), "Q");
        string text = open ? "okno otwarte" : waiting ? $"okno za {Mathf.CeilToInt(s.WindowCooldown)} s" : "otwórz okno";
        UiKit.WriteIn(this, UiKit.Hand, text, 124f, 48f, W - 136f, 22, waiting ? UiKit.InkSoft : UiKit.Ink);
        if (waiting)
        {
            float part = 1f - Mathf.Clamp(s.WindowCooldown / CooldownMax, 0f, 1f);
            UiKit.Pen(this, new Vector2(124f, 59f), new Vector2(304f, 59f), UiKit.InkFaint, 3f, 3, 0.4f);
            if (part > 0.02f) UiKit.Pen(this, new Vector2(124f, 59f), new Vector2(124f + 180f * part, 59f), UiKit.Ink, 3f, 3, 0.4f);
        }

        DrawNotebook(new Vector2(38f, 92f), s.Fanning);
        UiKit.KeyCap(this, new Rect2(74f, 72f, 38f, 38f), "F");
        UiKit.WriteIn(this, UiKit.Hand, s.Fanning ? "machasz" : G.X.On ? "machaj arkuszem" : "machaj zeszytem", 124f, 100f, W - 136f, 22, s.Fanning ? UiKit.RedPen : UiKit.Ink);
    }

    void DrawWindow(Rect2 r, float open, bool waiting)
    {
        var ink = waiting ? UiKit.InkSoft : UiKit.Ink;
        DrawRect(r, open > 0.15f ? new Color("bcd9ea") : new Color("dfe9ee"));
        float mid = r.Position.X + r.Size.X * 0.5f, swing = Mathf.Clamp(open, 0f, 1f);
        DrawLine(new Vector2(mid, r.Position.Y), new Vector2(mid, r.End.Y), ink, 2f, true);
        // lewe skrzydło odchyla się do środka
        float x = Mathf.Lerp(mid, r.Position.X + 9f, swing), dy = 7f * swing;
        var sash = new[] { r.Position, new Vector2(x, r.Position.Y + dy), new Vector2(x, r.End.Y + dy * 0.6f), new Vector2(r.Position.X, r.End.Y) };
        DrawColoredPolygon(sash, new Color(UiKit.PaperWhite, 0.8f));
        UiKit.Outline(this, sash, ink, 2f);
        DrawLine(new Vector2(mid, r.GetCenter().Y), new Vector2(r.End.X, r.GetCenter().Y), ink, 1.6f, true);
        UiKit.PenRect(this, r, ink, 2.4f, 3, 2f);
        if (waiting) UiKit.Hatch(this, r, new Color(UiKit.InkSoft, 0.45f), 7f, 1.6f);
    }

    void DrawNotebook(Vector2 c, bool fanning)
    {
        float rot = fanning ? (_frame == 0 ? -0.35f : 0.30f) : -0.10f;
        var ink = fanning ? UiKit.RedPen : UiKit.Ink;
        DrawSetTransform(c, rot, Vector2.One);
        var r = new Rect2(-15f, -17f, 30f, 34f);
        DrawRect(r, new Color("7fa3c4"));
        DrawRect(new Rect2(-8f, -11f, 17f, 9f), UiKit.PaperWhite);
        UiKit.PenRect(this, r, ink, 2.2f, 8, 1f);
        DrawLine(new Vector2(-11f, -17f), new Vector2(-11f, 17f), ink, 1.6f, true);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (!fanning) return;
        DrawArc(c, 25f, -0.6f, 0.5f, 8, ink, 2f, true);
        DrawArc(c, 25f, 2.6f, 3.7f, 8, ink, 2f, true);
    }
}
