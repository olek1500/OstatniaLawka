using Godot;

namespace OstatniaLawka;

/// Wiersz planu zajęć: numer, przedmiot, prowadzący, gwiazdki, rekord albo kłódka.
public partial class LessonRow : Button
{
    /// Lista ma stałą wysokość, więc im więcej lekcji, tym niższe wiersze.
    public static readonly float RowH = Mathf.Min(70f, 420f / Levels.All.Length);

    public LevelConfig Cfg = Levels.All[0];
    public bool Chosen, Locked;
    public int Best, Stars;

    public LessonRow()
    {
        CustomMinimumSize = new Vector2(420f, RowH);
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public void Fill(int best, int stars, bool locked)
    {
        Best = best;
        Stars = stars;
        Locked = locked;
        Disabled = locked;
        FocusMode = locked ? FocusModeEnum.None : FocusModeEnum.All;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X, right = w - 122f, k = RowH / 70f, top = 31f - 24f * (1f - k), low = RowH - 12f * k;     // linie pisma: przedmiot i prowadzący
        bool focus = HasFocus(), hover = !Locked && IsHovered();
        var main = Locked ? new Color(UiKit.InkSoft, 0.62f) : UiKit.Ink;
        var soft = Locked ? new Color(UiKit.InkSoft, 0.62f) : UiKit.InkSoft;

        int size = UiKit.FitSize(UiKit.Hand, Cfg.Subject, right - 52f, 25);
        if (Chosen)     // zakreślacz pod nazwą
        {
            float tw = UiKit.TextWidth(UiKit.Hand, Cfg.Subject, size);
            DrawColoredPolygon(new[] { new Vector2(38f, top - 22f), new Vector2(50f + tw, top - 26f), new Vector2(54f + tw, top + 5f), new Vector2(40f, top + 8f) }, UiKit.Marker);
        }
        UiKit.WriteIn(this, UiKit.Hand, $"{Cfg.Index + 1}.", 0f, top, 36f, 25, focus ? UiKit.RedPen : main);
        UiKit.Write(this, UiKit.Hand, Cfg.Subject, 46f, top, size, hover || focus ? UiKit.RedPen : main);
        UiKit.WriteIn(this, UiKit.Plain, Cfg.Look.Name, 48f, low, right - 54f, 20, soft);

        if (Locked)
        {
            DrawPadlock(new Vector2(w - 30f, RowH * 0.5f), soft);
        }
        else
        {
            for (int i = 0; i < 3; i++)
                UiKit.Star(this, new Vector2(w - 88f + i * 31f, top - 9f), 12.5f, i < Stars, i < Stars ? UiKit.RedPen : UiKit.InkFaint);
            UiKit.WriteIn(this, UiKit.Plain, Best > 0 ? $"rekord {Best}" : "brak wpisu", right, low, 118f, 20, soft, HorizontalAlignment.Right);
        }
        if (focus) UiKit.Pen(this, new Vector2(46f, top + 9f), new Vector2(right - 20f, top + 7f), UiKit.RedPen, 2.6f, Cfg.Index);
        UiKit.Pen(this, new Vector2(0f, RowH - 3f), new Vector2(w, RowH - 3f), UiKit.InkFaint, 1.6f, Cfg.Index + 20, 0.6f);
    }

    void DrawPadlock(Vector2 c, Color ink)
    {
        DrawArc(c + new Vector2(0f, -6f), 9f, Mathf.Pi, Mathf.Tau, 16, ink, 3f, true);
        UiKit.PenRect(this, new Rect2(c.X - 14f, c.Y - 5f, 28f, 22f), ink, 2.6f, 6, 1f);
        DrawCircle(c + new Vector2(0f, 4f), 3f, ink);
        DrawLine(c + new Vector2(0f, 4f), c + new Vector2(0f, 11f), ink, 2.4f, true);
    }
}
