using Godot;

namespace OstatniaLawka;

/// Celownik spluwki: kółko narysowane ołówkiem w środku ekranu. Jasna obwódka trzyma je czytelnym na każdym tle i w ciemności.
public partial class AimMark : Control
{
    public const float Box = 80f;
    float _k;

    public AimMark()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _k = 0f;
        Visible = false;
    }

    public void Tick(float dt)
    {
        bool want = G.S.TubeRaise > 0.5f;
        if (!want && !Visible) return;
        float k = Mathf.MoveToward(_k, want ? 1f : 0f, dt * 7f);
        bool on = k > 0.01f;
        if (Visible != on) Visible = on;
        if (k == _k) return;
        _k = k;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = new Vector2(Box * 0.5f, Box * 0.5f);
        float dark = Mathf.Clamp(G.S.Mod.Dark, 0f, 1f);
        // na jasnym tle ołówek z jasną obwódką, po ciemku odwrotnie
        var line = new Color("2f3340").Lerp(UiKit.PaperWhite, dark);
        var halo = UiKit.PaperWhite.Lerp(new Color("14161d"), dark);
        Marks(c, new Color(halo, 0.45f * _k), 5f);
        Marks(c, new Color(line, 0.85f * _k), 2f);
    }

    void Marks(Vector2 c, Color color, float width)
    {
        UiKit.PenEllipse(this, c, 17f, 17f, color, width, 5, _k);
        foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
            DrawLine(c + d * 13f, c + d * 24f, color, width, true);
        DrawCircle(c, width * 0.6f, color);
    }
}
