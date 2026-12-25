using Godot;

namespace OstatniaLawka;

/// Boisko z góry: nasza bramka na dole, piłka, zawodnicy i bramkarz. Odświeża się co klatkę, więc rysuje samymi prostymi kształtami.
public partial class PitchMap : Control
{
    public const float H = 192f, W = H * 2f * PitchState.HalfW / (PitchState.LineZ - PitchState.FarZ);
    const float Px = H / (PitchState.LineZ - PitchState.FarZ);      // piksele na metr
    static readonly Color Grass = new("cbe0ae"), Stripe = new("bfd7a0"), Ours = new("2a62c4"), Keeper = new("f3b32c");

    public PitchMap() => MouseFilter = MouseFilterEnum.Ignore;

    static Vector2 At(Vector3 p) => new(
        Mathf.Clamp((p.X + PitchState.HalfW) * Px, -6f, W + 6f),
        Mathf.Clamp((p.Z - PitchState.FarZ) * Px, -4f, H + 9f));

    public override void _Draw()
    {
        var b = G.B;
        DrawRect(new Rect2(0f, 0f, W, H), Grass);
        for (int i = 0; i < 4; i++) DrawRect(new Rect2(0f, H * (2 * i + 1) / 8f, W, H / 8f), Stripe);

        // linie: brzeg, środek, pola karne i obie bramki
        const float goal = PitchState.HalfGoal * Px, box = 4.6f * Px, deep = 5f * Px, mid = W * 0.5f;
        DrawRect(new Rect2(mid - goal, -5f, 2f * goal, 5f), UiKit.PaperWhite);
        DrawRect(new Rect2(mid - goal, -5f, 2f * goal, 5f), UiKit.InkSoft, false, 1.6f);
        DrawRect(new Rect2(mid - goal, H, 2f * goal, 8f), UiKit.PaperWhite);
        DrawRect(new Rect2(mid - goal, H, 2f * goal, 8f), UiKit.Ink, false, 2.6f);
        DrawLine(new Vector2(0f, H * 0.5f), new Vector2(W, H * 0.5f), UiKit.PaperWhite, 2f);
        DrawArc(new Vector2(mid, H * 0.5f), 3f * Px, 0f, Mathf.Tau, 24, UiKit.PaperWhite, 2f, true);
        DrawRect(new Rect2(mid - box, 0f, 2f * box, deep), UiKit.PaperWhite, false, 2f);
        DrawRect(new Rect2(mid - box, H - deep, 2f * box, deep), UiKit.PaperWhite, false, 2f);
        DrawRect(new Rect2(0f, 0f, W, H), UiKit.Ink, false, 2f);

        for (int i = 0; i < PitchState.Count; i++)
        {
            var p = At(b.Men[i].Pos);
            DrawCircle(p, 5.6f, UiKit.PaperWhite);
            DrawCircle(p, 4.4f, b.Men[i].Team == 0 ? UiKit.RedPen : Ours);
        }

        // bramkarz z zasięgiem rąk
        var me = At(new Vector3(G.S.KeeperX, 0f, PitchState.KeeperZ));
        const float reach = PitchState.Reach * Px;
        DrawLine(me - new Vector2(reach, 0f), me + new Vector2(reach, 0f), UiKit.Ink, 4f, true);
        DrawCircle(me, 6.4f, UiKit.Ink);
        DrawCircle(me, 4.6f, Keeper);

        var ball = At(b.Ball);
        bool hot = b.Phase is PitchPhase.Attack or PitchPhase.Shot;
        if (b.Phase == PitchPhase.Shot) DrawLine(ball, At(b.Target), UiKit.RedPen, 3f, true);
        if (hot) DrawArc(ball, 10f, 0f, Mathf.Tau, 18, UiKit.RedPen, 2.6f, true);
        DrawCircle(ball, 5.8f, UiKit.Ink);
        DrawCircle(ball, 4f, Colors.White);
    }
}
