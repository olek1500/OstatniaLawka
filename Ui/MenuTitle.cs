using Godot;

namespace OstatniaLawka;

/// Tytuł gry i rysunek z marginesu: ktoś za zeszytem w ostatniej ławce i chmura, której niby nie ma.
public partial class MenuTitle : Control
{
    public const float W = 276f, H = 470f;
    float _t;
    int _frame;

    public MenuTitle() => MouseFilter = MouseFilterEnum.Ignore;

    public void Tick(float dt)
    {
        _t += dt;
        if (_t < 0.28f) return;     // kreska drga jak w animacji rysowanej na rogach kartek
        _t = 0f;
        _frame = (_frame + 1) % 12;
        QueueRedraw();
    }

    public override void _Draw()
    {
        UiKit.WriteIn(this, UiKit.HandBold, "Ostatnia", 0f, 74f, W, 58, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.HandBold, "Ławka", 44f, 144f, W - 44f, 58, UiKit.Ink);
        UiKit.Pen(this, new Vector2(42f, 164f), new Vector2(238f, 158f), UiKit.RedPen, 3.6f, 3, 1.8f);
        UiKit.Pen(this, new Vector2(60f, 173f), new Vector2(228f, 168f), UiKit.RedPen, 2.6f, 8, 1.8f);

        DrawSetTransform(new Vector2(0f, 14f), 0f, Vector2.One);
        DrawCloud();
        DrawStudent();
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    void DrawCloud()
    {
        // kłęby wędrują w górę w prawo i rosną
        for (int i = 0; i < 5; i++)
        {
            float t = (i + _frame / 12f) / 5f;
            var c = new Vector2(150f + 84f * t + UiKit.Hash(i + _frame) * 1.2f, 322f - 116f * t);
            float r = 9f + 24f * t, fade = Mathf.Clamp((1f - t) * 2.2f, 0f, 1f) * Mathf.Clamp(t * 5f, 0f, 1f);
            var ink = new Color(UiKit.InkSoft, 0.85f * fade);
            DrawArc(c, r, 2.4f, 6.9f, 18, ink, 2.2f, true);
            DrawArc(c + new Vector2(r * 0.75f, r * 0.35f), r * 0.6f, 4.6f, 8.2f, 14, ink, 2.2f, true);
            DrawArc(c + new Vector2(-r * 0.7f, r * 0.4f), r * 0.55f, 1.6f, 4.6f, 14, ink, 2.2f, true);
        }
    }

    void DrawStudent()
    {
        int s = _frame % 3;
        var ink = UiKit.Ink;
        // głowa wystająca zza zeszytu
        DrawArc(new Vector2(118f, 340f), 34f, Mathf.Pi * 0.98f, Mathf.Tau * 1.01f, 26, ink, 2.6f, true);
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Pi * (1.15f + i * 0.115f);
            var p = new Vector2(118f + Mathf.Cos(a) * 34f, 340f + Mathf.Sin(a) * 34f);
            UiKit.Pen(this, p, p + new Vector2(Mathf.Cos(a) * 11f + 5f, Mathf.Sin(a) * 11f), ink, 2.2f, i + s);
        }
        // oczy uciekające w bok
        DrawArc(new Vector2(105f, 334f), 7f, 0f, Mathf.Tau, 16, ink, 2f, true);
        DrawArc(new Vector2(130f, 334f), 7f, 0f, Mathf.Tau, 16, ink, 2f, true);
        float look = _frame < 8 ? -3f : 3f;
        DrawCircle(new Vector2(105f + look, 335f), 3f, ink);
        DrawCircle(new Vector2(130f + look, 335f), 3f, ink);
        // zeszyt postawiony na blacie
        var page = new[] { new Vector2(66f, 352f), new Vector2(118f, 346f), new Vector2(172f, 352f), new Vector2(178f, 404f), new Vector2(118f, 400f), new Vector2(60f, 404f) };
        DrawColoredPolygon(page, UiKit.PaperWhite);
        UiKit.Outline(this, page, ink, 2.6f);
        UiKit.Pen(this, new Vector2(118f, 346f), new Vector2(118f, 400f), ink, 2f, 4);
        for (int i = 0; i < 3; i++)
        {
            UiKit.Pen(this, new Vector2(74f, 364f + i * 11f), new Vector2(108f, 361f + i * 11f), UiKit.InkSoft, 1.6f, i);
            UiKit.Pen(this, new Vector2(128f, 361f + i * 11f), new Vector2(162f, 364f + i * 11f), UiKit.InkSoft, 1.6f, i + 5);
        }
        // blat i nogi
        UiKit.PenRect(this, new Rect2(8f, 404f, 236f, 11f), ink, 2.6f, 11);
        UiKit.Hatch(this, new Rect2(8f, 404f, 236f, 11f), UiKit.InkFaint, 9f, 1.6f);
        UiKit.Pen(this, new Vector2(28f, 416f), new Vector2(20f, 452f), ink, 2.6f, 12);
        UiKit.Pen(this, new Vector2(224f, 416f), new Vector2(232f, 452f), ink, 2.6f, 13);
    }
}
