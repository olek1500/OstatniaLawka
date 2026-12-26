using Godot;
using System;

namespace OstatniaLawka;

/// HUD meczu WF online: karteczki z czasem i wynikiem, komunikat, celownik i pasek siły albo płuc.
public partial class FieldHud : Control
{
    public string Top = "", Note = "", Hint = "", BarName = "", PalName = "";
    public int Need = 1, Mine = -1, Pal = -1;      // buchy moje i kolegi, -1 = nie ma go
    public float NoteT, Bar = -1f, Mark = 1f;      // Bar i Mark w ułamku szerokości paska, Bar < 0 chowa pasek
    public bool Cross;

    public override void _Draw()
    {
        var c = Size / 2f;
        Tag(Top, TeacherEyes.H + 6f, 21, UiKit.Paper);
        if (NoteT > 0f) Tag(Note, TeacherEyes.H + 56f, 21, UiKit.Note);
        Goal(0, "TWOJE BUCHY", Mine);
        Goal(1, PalName, Pal);
        Tag(Hint, Size.Y - 60f, 19, UiKit.Paper);
        if (Cross)
        {
            DrawArc(c, 10f, 0f, Mathf.Tau, 28, new Color(0.05f, 0.07f, 0.12f, 0.8f), 5f, true);
            DrawArc(c, 10f, 0f, Mathf.Tau, 28, Colors.White, 2.2f, true);
            DrawCircle(c, 2.2f, Colors.White);
        }
        if (Bar < 0f) return;
        var r = new Rect2(c.X - 160f, Size.Y - 112f, 320f, 24f);
        DrawRect(r, UiKit.Paper);
        DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * Mathf.Clamp(Bar, 0f, 1f), r.Size.Y)), UiKit.Note);
        float x = r.Position.X + r.Size.X * Mark;
        UiKit.Pen(this, new Vector2(x, r.Position.Y - 5f), new Vector2(x, r.End.Y + 5f), UiKit.RedPen, 3f, 3);
        UiKit.PenRect(this, r, UiKit.Ink, 2.4f, 7);
        UiKit.Write(this, UiKit.PlainBold, BarName, r.Position.X + 8f, r.End.Y - 6f, 16, UiKit.Ink);
    }

    /// Cel buchów: kratka za każdy, jak na karcie obecności.
    void Goal(int row, string name, int done)
    {
        if (done < 0) return;
        const float cell = 15f;
        var r = new Rect2(24f, 24f + row * 78f, MathF.Max(190f, Need * cell + 28f), 68f);
        DrawStyleBox(UiKit.PaperBox(UiKit.Paper, 12, 6), r);
        UiKit.Write(this, UiKit.PlainBold, $"{name}  {Math.Min(done, Need)}/{Need}", r.Position.X + 14f, r.Position.Y + 27f, 18, UiKit.Ink);
        for (int i = 0; i < Need; i++)
        {
            var box = new Rect2(r.Position.X + 14f + i * cell, r.Position.Y + 39f, cell - 3f, 16f);
            if (i < done) DrawRect(box, UiKit.GreenMarker);
            UiKit.PenRect(this, box, UiKit.Ink, 1.4f, 7 + i);
        }
    }

    void Tag(string text, float y, int size, Color paper)
    {
        if (text == "") return;
        float w = UiKit.TextWidth(UiKit.PlainBold, text, size) + 40f;
        var r = new Rect2(Size.X / 2f - w / 2f, y, w, size + 22f);
        DrawStyleBox(UiKit.PaperBox(paper, 16, 6), r);
        UiKit.Write(this, UiKit.PlainBold, text, r.Position.X + 20f, y + size + 8f, size, UiKit.Ink);
    }
}
