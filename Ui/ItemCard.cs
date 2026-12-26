using System;
using Godot;

namespace OstatniaLawka;

/// Prawy dolny róg: spluwka z liczbą kulek albo saszetki z czasem działania. Widać tylko to, co gracz ma.
/// W bibliotece w miejscu spluwki są książki z regalika, pod tym samym klawiszem, a na Wigilii termos.
public partial class ItemCard : Control
{
    public const float W = 300f, H = 78f;
    /// Tube albo Pouches.
    public ItemId Kind = ItemId.Tube;
    int _key;

    /// Czy karteczka w ogóle ma teraz sens.
    public bool Shown { get; private set; }

    bool IsTube => Kind == ItemId.Tube;

    public ItemCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _key = 0;
        RotationDegrees = IsTube ? -0.8f : 0.7f;
        Tick();
    }

    public void Tick()
    {
        var s = G.S;
        Shown = IsTube
            ? G.L.On || G.P.On || Inventory.Has(ItemId.Tube) > 0 && !G.B.On     // na bramce spluwka zostaje w szatni
            : Inventory.Has(ItemId.Pouches) > 0 || s.BoostLeft > 0f || s.Hiccups;
        if (Visible != Shown) Visible = Shown;
        if (!Shown) return;
        int key = IsTube && G.L.On ? HashCode.Combine(G.L.Books, G.L.Raise > 0.5f, G.L.After, 3) : IsTube && G.P.On ? HashCode.Combine(G.P.Raise > 0.5f, G.P.Ready, G.P.Done >= G.P.Want, G.P.After, 4) : IsTube
            ? HashCode.Combine(Inventory.Has(ItemId.Pellets), s.TubeRaise > 0.5f, 1)
            : HashCode.Combine(Inventory.Has(ItemId.Pouches), (int)(s.BoostLeft * 8f), s.Hiccups, 2);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!IsTube && G.S.Hiccups) DrawHiccups();
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(W - 60f, 0f), 76f, 24f, IsTube ? -0.08f : 0.07f);
        if (IsTube && G.L.On) DrawBooks();
        else if (IsTube && G.P.On) DrawThermos();
        else if (IsTube) DrawTube();
        else DrawPouches();
    }

    void DrawTube()
    {
        int n = Inventory.Has(ItemId.Pellets);
        bool aim = G.S.TubeRaise > 0.5f;
        ItemArt.Draw(this, ItemId.Tube, new Vector2(36f, 40f), 0.86f, n == 0);
        UiKit.KeyCap(this, new Rect2(72f, 20f, 38f, 38f), "1");
        if (n == 0)
        {
            UiKit.WriteIn(this, UiKit.Hand, "brak kulek", 122f, 48f, W - 136f, 22, UiKit.InkSoft);
            return;
        }
        UiKit.WriteIn(this, UiKit.Hand, aim ? "puść: strzał" : "spluwka", 122f, 48f, 118f, 22, aim ? UiKit.RedPen : UiKit.Ink);
        Count(n, 48f);
    }

    void DrawBooks()
    {
        int n = G.L.Books;
        bool aim = G.L.Raise > 0.5f;
        ItemArt.Book(this, new Vector2(36f, 40f), 0.86f, n == 0);
        UiKit.KeyCap(this, new Rect2(72f, 20f, 38f, 38f), "1");
        if (n == 0)
        {
            UiKit.WriteIn(this, UiKit.Hand, "pusta półka", 122f, 48f, W - 136f, 22, UiKit.InkSoft);
            return;
        }
        UiKit.WriteIn(this, UiKit.Hand, aim ? "puść: rzut" : "książka", 122f, 48f, 118f, 22, aim || G.L.After ? UiKit.RedPen : UiKit.Ink);
        Count(n, 48f);
    }

    void DrawThermos()
    {
        var p = G.P;
        bool pour = p.Raise > 0.5f, over = p.Done >= p.Want;
        ItemArt.Thermos(this, new Vector2(36f, 40f), 0.86f, over);
        UiKit.KeyCap(this, new Rect2(72f, 20f, 38f, 38f), "1");
        UiKit.WriteIn(this, UiKit.Hand, over ? "termos pusty" : p.After ? "schowaj termos" : pour ? "puść przy kresce" : "termos: trzymaj", 122f, 48f, W - 136f, 22, over ? UiKit.InkSoft : pour || p.After ? UiKit.RedPen : UiKit.Ink);
    }

    void DrawPouches()
    {
        int n = Inventory.Has(ItemId.Pouches);
        float left = G.S.BoostLeft;
        bool on = left > 0f;
        float y = on ? 37f : 48f;
        ItemArt.Draw(this, ItemId.Pouches, new Vector2(36f, 40f), 0.86f, n == 0 && !on);
        UiKit.KeyCap(this, new Rect2(72f, 20f, 38f, 38f), "2");
        UiKit.WriteIn(this, UiKit.Hand, "saszetki", 122f, y, 118f, 22, n > 0 ? UiKit.Ink : UiKit.InkSoft);
        Count(n, y);
        if (!on) return;
        var bar = new Rect2(123f, 51f, 98f, 12f);
        float part = Mathf.Clamp(left / Inventory.BoostTime, 0f, 1f);
        var ink = left < 4f ? UiKit.RedPen : UiKit.GreenPen;
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * part, bar.Size.Y)), new Color(ink, 0.25f));
        UiKit.Hatch(this, new Rect2(bar.Position, new Vector2(bar.Size.X * part, bar.Size.Y)), ink, 6f, 2.2f);
        UiKit.PenRect(this, bar, UiKit.Ink, 2f, 5, 1.5f);
        int gain = Mathf.RoundToInt((Inventory.BoostGain - 1f) * 100f);
        UiKit.WriteIn(this, UiKit.PlainBold, $"+{gain}%", 230f, 65f, W - 244f, 20, ink, HorizontalAlignment.Right);
    }

    void Count(int n, float y) => UiKit.WriteIn(this, UiKit.HandBold, $"x{n}", 236f, y, W - 250f, 25, n > 0 ? UiKit.Ink : UiKit.InkSoft, HorizontalAlignment.Right);

    /// Dopisek na różowym skrawku, który wystaje spod karteczki z lewej.
    void DrawHiccups()
    {
        DrawSetTransform(new Vector2(-52f, 44f), -0.07f, Vector2.One);
        UiKit.Sheet(this, new Rect2(-56f, -19f, 116f, 38f), UiKit.NotePink, 0f);
        UiKit.WriteIn(this, UiKit.Hand, "czkawka", -48f, 8f, 92f, 22, UiKit.RedPen, HorizontalAlignment.Center);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
