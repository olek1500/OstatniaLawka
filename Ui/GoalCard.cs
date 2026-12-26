using System;
using Godot;

namespace OstatniaLawka;

/// Cel lekcji: kratki do odhaczenia (tyle, ile trzeba pełnych buchów), pasek i punkty. Na Wigilii dwa rzędy: buchy i kubeczki.
public partial class GoalCard : Control
{
    public const float W = 344f, H = 172f;
    int _boxes = 5, _key;

    public GoalCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = -1.3f;
    }

    public void Reset(LevelConfig cfg)
    {
        _boxes = Mathf.Clamp(Mathf.CeilToInt(1f / Mathf.Max(cfg.GainPerPuff, 0.05f) - 0.01f), 1, 8);
        QueueRedraw();
    }

    public void Tick()
    {
        var s = G.S;
        int key = HashCode.Combine((int)(s.Goal * 200f), s.GoalReached, s.Score, s.Combo, s.Lung < 0.02f, s.Smoke < 0.25f, G.P.On ? G.P.Done + 20 * (int)(G.P.Vape * 100f) : 0);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var s = G.S;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), s.GoalReached ? UiKit.Note : UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(58f, 0f), 84f, 26f, -0.12f);

        if (s.GoalReached)
        {
            UiKit.WriteIn(this, UiKit.HandBold, "Cel zrobiony.", 20f, 44f, W - 40f, 25, UiKit.RedPen);
            UiKit.WriteIn(this, UiKit.Hand, "Pozbądź się dymu.", 20f, 76f, W - 40f, 24, UiKit.Ink);
            Check(new Vector2(22f, 90f), "płuca puste", s.Lung < 0.02f);
            Check(new Vector2(22f, 126f), "powietrze czyste", s.Smoke < 0.25f);
            return;
        }

        UiKit.WriteIn(this, UiKit.Hand, "Cel lekcji", 20f, 42f, 200f, 25, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.PlainBold, $"{(int)(Mathf.Clamp(s.Goal, 0f, 1f) * 100f)}%", 220f, 42f, W - 240f, 22, UiKit.InkSoft, HorizontalAlignment.Right);

        if (G.P.On)
        {
            Row(54f, "Buchy", _boxes, G.P.Vape * _boxes);
            Row(88f, "Kubeczki", G.P.Want, G.P.Done);
            Foot(s);
            return;
        }

        float done = Mathf.Clamp(s.Goal, 0f, 1f) * _boxes, step = (W - 40f) / Mathf.Max(_boxes, 7);
        for (int i = 0; i < _boxes; i++)
        {
            var box = new Rect2(20f + i * step, 58f, 27f, 27f);
            float part = Mathf.Clamp(done - i + 0.002f, 0f, 1f);
            if (part < 1f && part > 0.01f)
                UiKit.Hatch(this, new Rect2(box.Position.X, box.End.Y - box.Size.Y * part, box.Size.X, box.Size.Y * part), UiKit.SmokeInk, 5f, 1.8f);
            UiKit.PenRect(this, box, UiKit.Ink, 2.2f, i * 4, 1.5f);
            if (part >= 1f) UiKit.Tick(this, box.GetCenter(), 9.5f, UiKit.RedPen, 3.8f);
        }

        var bar = new Rect2(20f, 100f, W - 40f, 13f);
        UiKit.Hatch(this, new Rect2(bar.Position, new Vector2(bar.Size.X * Mathf.Clamp(s.Goal, 0f, 1f), bar.Size.Y)), UiKit.Ink, 6f, 2.2f);
        UiKit.PenRect(this, bar, UiKit.Ink, 2f, 31, 1.5f);
        Foot(s);
    }

    /// Wiersz kratek z podpisem po lewej.
    void Row(float y, string name, int boxes, float done)
    {
        UiKit.WriteIn(this, UiKit.Hand, name, 20f, y + 19f, 92f, 21, done >= boxes ? UiKit.GreenPen : UiKit.Ink);
        float step = Mathf.Min(27f, (W - 144f) / boxes);
        for (int i = 0; i < boxes; i++)
        {
            var box = new Rect2(124f + i * step, y, 21f, 21f);
            float part = Mathf.Clamp(done - i + 0.002f, 0f, 1f);
            if (part < 1f && part > 0.01f)
                UiKit.Hatch(this, new Rect2(box.Position.X, box.End.Y - box.Size.Y * part, box.Size.X, box.Size.Y * part), UiKit.SmokeInk, 5f, 1.8f);
            UiKit.PenRect(this, box, UiKit.Ink, 2f, i * 4, 1.2f);
            if (part >= 1f) UiKit.Tick(this, box.GetCenter(), 7.5f, UiKit.RedPen, 3.4f);
        }
    }

    void Foot(GameState s)
    {
        UiKit.WriteIn(this, UiKit.Plain, $"Punkty: {s.Score}", 20f, 148f, W - 40f, 20, UiKit.Ink);
        if (s.Combo > 1)
            UiKit.WriteIn(this, UiKit.Hand, $"seria x{s.Combo}", 200f, 149f, W - 220f, 22, UiKit.RedPen, HorizontalAlignment.Right);
    }

    void Check(Vector2 p, string text, bool ok)
    {
        var box = new Rect2(p, new Vector2(24f, 24f));
        UiKit.PenRect(this, box, UiKit.Ink, 2.2f, (int)p.Y, 1.5f);
        if (ok) UiKit.Tick(this, box.GetCenter(), 9f, UiKit.RedPen, 3.8f);
        UiKit.WriteIn(this, UiKit.Plain, text, p.X + 36f, p.Y + 20f, 250f, 21, UiKit.Ink);
    }
}
