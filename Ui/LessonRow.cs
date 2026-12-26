using Godot;

namespace OstatniaLawka;

/// Wiersz planu zajęć: numer, przedmiot, prowadzący, a z prawej gwiazdki z oceną, strzałka „teraz” albo kłódka. Nie da się go kliknąć, bo gra idzie po kolei.
public partial class LessonRow : Control
{
    /// Lista ma stałą wysokość, więc im więcej lekcji, tym niższe wiersze.
    public static readonly float RowH = Mathf.Min(70f, 456f / Levels.All.Length);

    public LevelConfig Cfg = Levels.All[0];
    public bool Now, Locked;
    public int Stars;

    public LessonRow()
    {
        CustomMinimumSize = new Vector2(420f, RowH);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// now = na tej lekcji stoi semestr; bez ocen i dalej niż ona jest zamknięta.
    public void Fill(int stars, bool now)
    {
        Stars = stars;
        Now = now;
        Locked = !now && stars == 0;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X, right = w - 122f, k = RowH / 70f, top = 31f - 24f * (1f - k), low = RowH - 11f * k;     // linie pisma: przedmiot i prowadzący
        var main = Locked ? new Color(UiKit.InkSoft, 0.62f) : UiKit.Ink;
        var soft = Locked ? new Color(UiKit.InkSoft, 0.62f) : UiKit.InkSoft;

        int size = UiKit.FitSize(UiKit.Hand, Cfg.Subject, right - 52f, 25);
        if (Now)        // zakreślacz pod nazwą
        {
            float tw = UiKit.TextWidth(UiKit.Hand, Cfg.Subject, size);
            DrawColoredPolygon(new[] { new Vector2(38f, top - 22f), new Vector2(50f + tw, top - 26f), new Vector2(54f + tw, top + 5f), new Vector2(40f, top + 8f) }, UiKit.Marker);
        }
        UiKit.WriteIn(this, UiKit.Hand, $"{Cfg.Index + 1}.", 0f, top, 36f, 25, Now ? UiKit.RedPen : main);
        UiKit.Write(this, UiKit.Hand, Cfg.Subject, 46f, top, size, Now ? UiKit.RedPen : main);
        UiKit.WriteIn(this, UiKit.Plain, Cfg.Look.Name, 48f, low, right - 54f, 20, soft);

        if (Locked)
        {
            DrawPadlock(new Vector2(w - 30f, RowH * 0.5f), soft);
        }
        else if (Stars == 0) UiKit.WriteIn(this, UiKit.HandBold, "teraz", right, RowH * 0.5f + 7f, 112f, 23, UiKit.RedPen, HorizontalAlignment.Right);
        else
        {
            for (int i = 0; i < 3; i++)
                UiKit.Star(this, new Vector2(w - 88f + i * 31f, top - 9f), 12.5f, i < Stars, i < Stars ? UiKit.RedPen : UiKit.InkFaint);
            UiKit.WriteIn(this, UiKit.Plain, $"ocena {SaveData.GradeText(SaveData.Grade(Stars))}", right, low, 118f, 20, soft, HorizontalAlignment.Right);
        }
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
