using System;
using Godot;

namespace OstatniaLawka;

/// Karta odpowiedzi: 10 numerów i kratki A B C D, bez treści pytań. Druk jest blady, a krzyżyki stawia ten sam długopis co na ławce.
/// Widać, co już zaznaczone, który wiersz jest teraz i jaka litera czeka. Czy odpowiedź była dobra, karta nie mówi.
/// Spod karty wystaje karteczka ze skupieniem po buchu.
public partial class ExamCard : Control
{
    public const float W = 300f, H = 392f;
    const float Top = 78f, Row = 30f, FirstX = 96f, StepX = 54f, BoxW = 30f, BoxH = 22f;
    const float NoteW = 168f, NoteH = 84f, FocusFull = 20f;     // tyle sekund skupienia mieści pasek
    static readonly Color PenInk = new("1d3fa8"), Print = new("6b7593");

    float _note, _t;
    int _key;

    public ExamCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = -1.1f;
    }

    public void Reset()
    {
        _note = _t = 0f;
        _key = 0;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        var x = G.X;
        _t += dt;
        _note = MeshKit.Damp(_note, x.Focus > 0f ? 1f : 0f, 12f, dt);
        if (_note < 0.01f) _note = 0f;
        int key = HashCode.Combine(x.At, x.Pending, (int)(x.Writing * 40f), (int)(_note * 40f), (int)(x.Focus * 6f), Waiting ? (int)(_t * 12f) : 0);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    /// Litera jest wybrana, ale ręce są jeszcze zajęte.
    static bool Waiting => G.X.Pending != 0 && G.X.Writing <= 0f;

    static Vector2 Cell(int row, int mark) => new(FirstX + StepX * (mark - 1), Top + Row * (row + 0.5f));
    static Rect2 Box(int row, int mark) => new(Cell(row, mark) - new Vector2(BoxW, BoxH) * 0.5f, new Vector2(BoxW, BoxH));

    public override void _Draw()
    {
        var x = G.X;
        if (_note > 0f) DrawFocus();
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.PaperWhite, 0f);
        UiKit.Tape(this, new Vector2(58f, 0f), 84f, 26f, -0.12f);

        UiKit.WriteIn(this, UiKit.PlainBold, "Karta odpowiedzi", 20f, 39f, 184f, 21, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.PlainBold, $"{Mathf.Min(x.At + 1, ExamState.Count)} z {ExamState.Count}", 206f, 39f, W - 226f, 20, UiKit.InkSoft, HorizontalAlignment.Right);
        DrawLine(new Vector2(20f, 48f), new Vector2(W - 20f, 48f), Print, 2f);
        for (int k = 1; k <= 4; k++)
            UiKit.WriteIn(this, UiKit.PlainBold, ExamState.Letter(k), Cell(0, k).X - 15f, 71f, 30f, 21, UiKit.Ink, HorizontalAlignment.Center);

        for (int row = 0; row < ExamState.Count; row++) DrawRow(row, row == x.At);

        // znaczniki dla czytnika kart
        foreach (float cx in new[] { 10f, W - 20f }) DrawRect(new Rect2(cx, 58f, 10f, 10f), UiKit.Ink);
        if (x.Writing > 0f && x.At < ExamState.Count && x.Pending != 0) DrawPen(CrossAt(Cell(x.At, x.Pending), x.Writing));
    }

    void DrawRow(int row, bool now)
    {
        var x = G.X;
        float y = Top + Row * row, mid = y + Row * 0.5f;
        if (now) DrawRect(new Rect2(26f, y + 0.5f, W - 38f, Row - 1f), UiKit.Marker);
        else if (row % 2 == 0) DrawRect(new Rect2(26f, y + 0.5f, W - 38f, Row - 1f), new Color(Print, 0.10f));
        DrawRect(new Rect2(10f, mid - 3f, 10f, 6f), UiKit.Ink);
        UiKit.WriteIn(this, UiKit.PlainBold, $"{row + 1}.", 28f, mid + 7f, 38f, 20, now ? UiKit.RedPen : UiKit.Ink, HorizontalAlignment.Right);
        for (int k = 1; k <= 4; k++)
        {
            var b = Box(row, k);
            bool wait = now && x.Pending == k;
            DrawRect(b, UiKit.PaperWhite);
            if (wait && Waiting) DrawRect(b, new Color(PenInk, 0.34f + 0.20f * Mathf.Sin(_t * 9f)));
            DrawRect(b, now ? UiKit.Ink : Print, false, now ? 2.4f : 1.6f);
            if (now && !(wait && x.Writing > 0f))
                UiKit.WriteIn(this, UiKit.PlainBold, ExamState.Letter(k), b.Position.X, mid + 7.5f, b.Size.X, 20, wait ? PenInk : Print, HorizontalAlignment.Center);
            if (wait && Waiting) UiKit.PenEllipse(this, b.GetCenter(), 24f, 18f, PenInk, 2.8f, row);
            if (x.Marks[row] == k) CrossAt(b.GetCenter(), 1f);
            else if (wait && x.Writing > 0f) CrossAt(b.GetCenter(), x.Writing);
        }
    }

    /// Krzyżyk dorysowany do postępu w = 0..1, w tym samym tempie co na kartce na ławce. Zwraca czubek długopisu.
    Vector2 CrossAt(Vector2 c, float w)
    {
        Vector2 a = c + new Vector2(-12f, -12f), b = c + new Vector2(12f, 11f), d = c + new Vector2(11f, -13f), e = c + new Vector2(-11f, 12f);
        float one = Mathf.Clamp((w - 0.18f) / 0.30f, 0f, 1f), two = Mathf.Clamp((w - 0.58f) / 0.38f, 0f, 1f);
        if (one > 0.02f) DrawLine(a, a.Lerp(b, one), PenInk, 4.6f, true);
        if (two > 0.02f) DrawLine(d, d.Lerp(e, two), PenInk, 4.6f, true);
        return two > 0f ? d.Lerp(e, two) : one < 1f ? a.Lerp(b, one) : b.Lerp(d, Mathf.Clamp((w - 0.48f) / 0.10f, 0f, 1f));
    }

    /// Długopis czubkiem w tip, skuwką w prawo w górę.
    void DrawPen(Vector2 tip)
    {
        var dir = new Vector2(0.62f, -0.78f);
        var side = dir.Orthogonal() * 5f;
        Vector2 neck = tip + dir * 13f, top = tip + dir * 66f, clip = tip + dir * 48f;
        var nib = new[] { tip, neck - side, neck + side };
        var body = new[] { neck - side, top - side, top + side, neck + side };
        DrawColoredPolygon(nib, UiKit.PaperDark);
        UiKit.Outline(this, nib, UiKit.Ink, 2f);
        DrawColoredPolygon(body, new Color("3d6f8e"));
        DrawColoredPolygon(new[] { clip - side, top - side, top + side, clip + side }, UiKit.Ink);
        UiKit.Outline(this, body, UiKit.Ink, 2f);
    }

    /// Wysuwa się spod prawego brzegu karty.
    void DrawFocus()
    {
        float left = G.X.Focus, part = Mathf.Clamp(left / FocusFull, 0f, 1f);
        var ink = left < 3f ? UiKit.RedPen : UiKit.GreenPen;
        DrawSetTransform(new Vector2(W - 14f - NoteW * (1f - _note), 262f), 0.035f, Vector2.One);
        UiKit.Sheet(this, new Rect2(0f, 0f, NoteW, NoteH), UiKit.Note, 0f);
        UiKit.WriteIn(this, UiKit.Hand, "Skupienie", 24f, 29f, NoteW - 36f, 22, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.HandBold, $"{Mathf.CeilToInt(left)} s", 24f, 60f, 74f, 29, ink);
        for (int i = 0; i < 3; i++)     // odpowiedzi lecą szybciej
        {
            var c = new Vector2(108f + i * 15f, 51f);
            DrawPolyline(new[] { c + new Vector2(-5f, -9f), c + new Vector2(5f, 0f), c + new Vector2(-5f, 9f) }, ink, 3.4f, true);
        }
        DrawRect(new Rect2(24f, 69f, NoteW - 40f, 6f), UiKit.InkFaint);
        DrawRect(new Rect2(24f, 69f, (NoteW - 40f) * part, 6f), ink);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
