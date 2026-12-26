using Godot;

namespace OstatniaLawka;

/// WF: strzałka przy krawędzi ekranu w chwili strzału, razem z klawiszem, który tam prowadzi. Gdy trzeba skoczyć, pod spodem dochodzi Spacja,
/// a do piłki lecącej nad rękami jest strzałka w górę pod środkiem kadru. Znika, gdy bramkarz już sięga piłki albo właśnie skacze.
public partial class ShotArrow : Control
{
    public const float W = 128f, H = 150f;
    const float SpaceH = 54f, UpH = 144f, UpY = 96f;      // piłka nie schodzi w kadrze niżej niż ok. 80 px pod środek, więc UpY jej nie zasłoni
    static int _way;
    static bool _need, _seen;
    int _side;
    bool _space;
    float _t;

    /// W którą stronę trzeba się ruszyć, żeby złapać: -1 w lewo, 1 w prawo, 0 gdy piłka i tak leci w ręce albo prosto nad nie.
    /// W skoku zostaje taka, jaka była przy wybiciu.
    public static int Way => _way;

    /// Piłka leci w bramkarza, ale nad rękami.
    public static bool Up => _need && _way == 0 && G.B.Target.Y > PitchState.TopStand;

    /// Do piłki trzeba skoczyć. Raz podjęta decyzja trzyma się do końca lotu, więc podpowiedź nie miga przy dobieganiu.
    public static bool Jump => Up || _need && _way != 0;

    public ShotArrow()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _way = _side = 0;
        _need = _seen = _space = false;
        Visible = false;
    }

    static void Aim()
    {
        var b = G.B;
        if (b.Phase != PitchPhase.Shot)
        {
            _way = 0;
            _need = _seen = false;
            return;
        }
        if (_seen && G.S.KeeperJump) return;
        _seen = true;
        _need |= b.NeedsJump;
        float d = b.Target.X - G.S.KeeperX;
        _way = Mathf.Abs(d) < PitchState.Reach * 0.8f ? 0 : d < 0f ? -1 : 1;
    }

    public void Tick(float dt)
    {
        Aim();
        bool jump = Jump;
        if (_way == 0 && !jump || G.S.KeeperJump)
        {
            Visible = false;
            return;
        }
        if (!Visible || _way != _side || jump != _space)
        {
            if (!Visible || _way != _side) _t = 0f;
            _side = _way;
            _space = jump;
            Visible = true;
            if (_side == 0) UiKit.Place(this, 0.5f, 0.5f, -W * 0.5f, UpY, W, UpH);
            else UiKit.Place(this, _side < 0 ? 0f : 1f, 0.5f, _side < 0 ? 30f : -W - 30f, -H * 0.5f, W, _space ? H + SpaceH : H);
            QueueRedraw();
        }
        _t += dt;
        Scale = Vector2.One * (1.06f + 0.09f * Mathf.Sin(_t * 22f));
    }

    public override void _Draw()
    {
        bool up = _side == 0;
        float h = up ? UpH : _space ? H + SpaceH : H;
        var r = new Rect2(0f, 0f, W, h);
        UiKit.Sheet(this, r, TeacherEyes.Stare, 0f);
        DrawRect(r, UiKit.RedPen, false, 5f);
        // u = w stronę grotu, v = w poprzek; strzałka w górę jest krótsza, żeby cała kartka została nisko
        var c = new Vector2(W * 0.5f, up ? 47f : 50f);
        Vector2 u = up ? new Vector2(0f, -0.76f) : new Vector2(_side, 0f), v = up ? Vector2.Right : Vector2.Down;
        var arrow = new[]
        {
            c + u * 48f, c + u * 6f - v * 34f, c + u * 6f - v * 14f, c - u * 46f - v * 14f,
            c - u * 46f + v * 14f, c + u * 6f + v * 14f, c + u * 6f + v * 34f,
        };
        DrawColoredPolygon(arrow, UiKit.PaperWhite);
        UiKit.Outline(this, arrow, UiKit.RedPen, 5f);
        if (!up) UiKit.KeyCap(this, new Rect2(W * 0.5f - 23f, 94f, 46f, 46f), _side < 0 ? "A" : "D");
        if (_space) UiKit.KeyCap(this, new Rect2(W * 0.5f - 50f, h - 56f, 100f, 46f), "Spacja");
    }
}
