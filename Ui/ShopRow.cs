using Godot;

namespace OstatniaLawka;

/// Pozycja listy zakupów: ikonka, nazwa, ile gracz już ma, cena albo powód, dla którego nie można kupić.
public partial class ShopRow : Button
{
    public const float W = 524f, RowH = 82f;
    public ItemId Id;
    public bool Chosen;
    float _strike, _stamp, _shake, _fade = 1f;
    Tween? _anim;

    public ShopRow()
    {
        CustomMinimumSize = new Vector2(W, RowH);
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public override void _Ready()
    {
        MouseEntered += () => { if (IsVisibleInTree()) GrabFocus(); };
    }

    /// Kupione na dobre: pozycja zostaje skreślona.
    bool Full => !Inventory.Info(Id).Consumable && Inventory.Has(Id) >= Inventory.Info(Id).Max;

    public void Reset()
    {
        _anim?.Kill();
        _strike = _stamp = Full ? 1f : 0f;
        _shake = 0f;
        _fade = 1f;
        QueueRedraw();
    }

    public void Bought()
    {
        Reset();
        _strike = _stamp = 0f;
        _anim = CreateTween();
        _anim.TweenMethod(Callable.From<float>(SetStrike), 0f, 1f, 0.22);
        _anim.TweenMethod(Callable.From<float>(SetStamp), 0f, 1f, 0.15).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        if (Full) return;
        // można kupić jeszcze raz, więc skreślenie po chwili blednie
        _anim.TweenInterval(0.9);
        _anim.TweenMethod(Callable.From<float>(SetFade), 1f, 0f, 0.3);
    }

    public void Denied()
    {
        Reset();
        _anim = CreateTween();
        _anim.TweenMethod(Callable.From<float>(SetShake), 1f, 0f, 0.55);
    }

    void SetStrike(float v) { _strike = v; QueueRedraw(); }
    void SetStamp(float v) { _stamp = v; QueueRedraw(); }
    void SetShake(float v) { _shake = v; QueueRedraw(); }
    void SetFade(float v) { _fade = v; QueueRedraw(); }

    public override void _Draw()
    {
        var item = Inventory.Info(Id);
        int have = Inventory.Has(Id), price = Inventory.Price(Id);
        string why = Inventory.Blocker(Id);
        bool hot = HasFocus() || IsHovered(), full = Full;
        float w = Size.X, right = w - 4f;

        ItemArt.Draw(this, Id, new Vector2(33f, 39f), 1f, price < 0 && have == 0);

        // nazwa; przy stałym zakupie zostawia miejsce na pieczątkę
        const float x = 78f;
        int size = UiKit.FitSize(UiKit.Hand, item.Name, right - x - (full ? 134f : 8f), 25);
        float tw = UiKit.TextWidth(UiKit.Hand, item.Name, size);
        if (Chosen) UiKit.Highlight(this, x, 35f, tw, size, UiKit.Marker);
        UiKit.Write(this, UiKit.Hand, item.Name, x, 35f, size, hot ? UiKit.RedPen : UiKit.Ink);

        // stan posiadania
        if (item.Consumable) UiKit.Write(this, UiKit.Plain, $"masz {have} z {item.Max}", x, 65f, 20, UiKit.InkSoft);
        else
        {
            for (int i = 0; i < item.Max; i++)
            {
                var c = new Vector2(x + 9f + i * 24f, 58f);
                if (i < have) DrawCircle(c, 7f, UiKit.RedPen);
                UiKit.PenEllipse(this, c, 8f, 8f, UiKit.Ink, 2f, i);
            }
            string state = have == 0 ? "nie masz" : item.Max == 1 ? "masz" : $"poziom {have}";
            UiKit.Write(this, UiKit.Plain, state, x + 4f + item.Max * 24f, 65f, 20, UiKit.InkSoft);
        }

        // cena i blokada
        bool angry = _shake > 0.01f;
        float dx = Mathf.Sin(_shake * 40f) * 8f * _shake;
        if (price >= 0)
        {
            string cost = $"{price} zł";
            var ink = angry ? UiKit.RedPen : why.Length > 0 ? UiKit.InkSoft : UiKit.Ink;
            UiKit.WriteIn(this, UiKit.HandBold, cost, right - 96f + dx, 66f, 96f, angry ? 29 : 26, ink, HorizontalAlignment.Right);
            right -= 106f;
        }
        if (why.Length > 0)
            UiKit.WriteIn(this, UiKit.Plain, why, 236f + dx, 65f, right - 236f, 20, angry ? UiKit.RedPen : UiKit.InkSoft, HorizontalAlignment.Right);

        if (_strike > 0.01f && _fade > 0.01f)
            UiKit.Pen(this, new Vector2(x - 6f, 29f), new Vector2(x - 6f + (tw + 14f) * _strike, 25f), new Color(UiKit.RedPen, _fade), 3.2f, (int)Id + 2, 1.6f);
        if (_stamp > 0.01f && _fade > 0.01f)
        {
            float k = Mathf.Lerp(1.7f, 1f, _stamp);
            DrawSetTransform(new Vector2(w - 66f, 24f), -0.10f, new Vector2(k, k));
            StampMark.Paint(this, new Rect2(-60f, -19f, 120f, 38f), "kupione", 21, Mathf.Clamp(_stamp * 3f, 0f, 1f) * _fade);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        if (HasFocus()) UiKit.Pen(this, new Vector2(x - 2f, 43f), new Vector2(x + tw + 6f, 41f), UiKit.RedPen, 2.6f, (int)Id);
        UiKit.Pen(this, new Vector2(0f, RowH - 4f), new Vector2(w, RowH - 4f), UiKit.InkFaint, 1.6f, (int)Id + 20, 0.6f);
    }
}
