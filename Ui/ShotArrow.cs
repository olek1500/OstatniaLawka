using Godot;

namespace OstatniaLawka;

/// WF: strzałka przy krawędzi ekranu w chwili strzału, razem z klawiszem, który tam prowadzi. Znika, gdy bramkarz już sięga piłki.
public partial class ShotArrow : Control
{
    public const float W = 128f, H = 150f;
    int _side;
    float _t;

    /// W którą stronę trzeba się ruszyć, żeby złapać: -1 w lewo, 1 w prawo, 0 gdy piłka i tak leci w ręce.
    public static int Way
    {
        get
        {
            if (G.B.Phase != PitchPhase.Shot) return 0;
            float d = G.B.Target.X - G.S.KeeperX;
            return Mathf.Abs(d) < PitchState.Reach * 0.8f ? 0 : d < 0f ? -1 : 1;
        }
    }

    public ShotArrow()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _side = 0;
        Visible = false;
    }

    public void Tick(float dt)
    {
        int side = Way;
        if (side != _side)
        {
            _side = side;
            _t = 0f;
            Visible = side != 0;
            if (side == 0) return;
            UiKit.Place(this, side < 0 ? 0f : 1f, 0.5f, side < 0 ? 30f : -W - 30f, -H * 0.5f, W, H);
            QueueRedraw();
        }
        if (_side == 0) return;
        _t += dt;
        Scale = Vector2.One * (1.06f + 0.09f * Mathf.Sin(_t * 22f));
    }

    public override void _Draw()
    {
        if (_side == 0) return;
        var r = new Rect2(0f, 0f, W, H);
        UiKit.Sheet(this, r, TeacherEyes.Stare, 0f);
        DrawRect(r, UiKit.RedPen, false, 5f);
        var c = new Vector2(W * 0.5f, 50f);
        float d = _side;
        var arrow = new[]
        {
            c + new Vector2(48f * d, 0f), c + new Vector2(6f * d, -34f), c + new Vector2(6f * d, -14f), c + new Vector2(-46f * d, -14f),
            c + new Vector2(-46f * d, 14f), c + new Vector2(6f * d, 14f), c + new Vector2(6f * d, 34f),
        };
        DrawColoredPolygon(arrow, UiKit.PaperWhite);
        UiKit.Outline(this, arrow, UiKit.RedPen, 5f);
        UiKit.KeyCap(this, new Rect2(W * 0.5f - 23f, 94f, 46f, 46f), _side < 0 ? "A" : "D");
    }
}
