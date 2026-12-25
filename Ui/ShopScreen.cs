using System;
using Godot;

namespace OstatniaLawka;

/// Sklepik na przerwie: notes "Lista zakupów" przy lewej krawędzi (do 40% szerokości), po prawej widać okienko 3D.
public partial class ShopScreen : UiScreen
{
    const float Left = 20f, X = 60f;
    readonly ShopRow[] _rows = new ShopRow[Inventory.Shop.Length];
    Control _slide = null!;     // wsuwa się sam notes, dymek stoi w miejscu
    WalletTag _wallet = null!;
    Label _blurb = null!;
    InkButton _leave = null!;
    SpeechBubble _bubble = null!;

    /// Lekcja, na którą idzie gracz; -1 = powrót do menu.
    public Func<int>? Pending;
    /// Kwestia sprzedawczyni i ile sekund jeszcze ma wisieć.
    public Func<(string Line, float Time)>? Talk;

    public override void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _slide = UiKit.Full(new Control { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_slide);
        var pad = UiKit.Place(new ShopPad(), 0f, 0.5f, Left, -ShopPad.H * 0.5f, ShopPad.W, ShopPad.H);
        _slide.AddChild(pad);

        pad.AddChild(UiKit.Place(UiKit.Lbl("Lista zakupów", 34, UiKit.Ink, UiKit.HandBold), 0f, 0f, X, 44f, 340f, 60f));
        _wallet = UiKit.Place(new WalletTag(), 0f, 0f, X + ShopRow.W - WalletTag.W, 52f, WalletTag.W, WalletTag.H);
        pad.AddChild(_wallet);

        var list = UiKit.Place(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, X, 110f, ShopRow.W, ShopRow.RowH * 6f);
        list.AddThemeConstantOverride("separation", 0);
        pad.AddChild(list);
        for (int i = 0; i < _rows.Length; i++)
        {
            int n = i;
            var row = new ShopRow { Id = Inventory.Shop[i].Id };
            row.FocusEntered += () => { if (Active) Choose(n); };
            row.FocusExited += row.QueueRedraw;
            row.Pressed += () => { if (Accepts) Bus.RaiseUiBuy(row.Id); };
            list.AddChild(row);
            _rows[i] = row;
        }

        _blurb = UiKit.Place(UiKit.Lbl("", 22, UiKit.RedPen, UiKit.Hand), 0f, 0f, X + 2f, 608f, ShopRow.W - 4f, 100f);
        _blurb.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        pad.AddChild(_blurb);

        var foot = UiKit.Place(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }, 0f, 0f, X, 728f, ShopRow.W, 62f);
        pad.AddChild(foot);
        _leave = AddBtn(foot, "", true, Bus.RaiseUiLeaveShop);
        _leave.CustomMinimumSize = new Vector2(ShopRow.W, 60f);
        pad.AddChild(UiKit.Place(UiKit.Lbl("Strzałki: wybór, Enter: kup, Esc: wyjdź", 20, UiKit.InkSoft), 0f, 0f, X + 2f, 798f, ShopRow.W, 32f));

        _bubble = new SpeechBubble();
        AddChild(_bubble);
    }

    protected override void OnOpen()
    {
        _wallet.Fill(Inventory.Money, false);
        foreach (var row in _rows) row.Reset();
        _bubble.Drop();

        int next = Pending?.Invoke() ?? -1;
        string text = next >= 0 && next < Levels.All.Length ? $"Na zajęcia: {Levels.All[next].Subject}" : "Wróć do menu";
        _leave.Text = text;
        _leave.AddThemeFontSizeOverride("font_size", UiKit.FitSize(UiKit.Hand, text, ShopRow.W - 60f, 26));

        // zaczynamy od pierwszej rzeczy, na którą gracza stać
        int first = 0;
        for (int i = _rows.Length - 1; i >= 0; i--)
            if (Inventory.Blocker(_rows[i].Id).Length == 0) first = i;
        _rows[first].GrabFocus();

        _slide.Position = new Vector2(-ShopPad.W - 60f, 0f);
        Anim().TweenProperty(_slide, "position:x", 0f, 0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    protected override void OnClosed()
    {
        _bubble.Drop();
        Bus.RaiseUiShopHover(null);
    }

    public void Tick(float dt)
    {
        var (line, time) = Talk?.Invoke() ?? ("", 0f);
        _bubble.Say(time > 0f ? line : "");
        _bubble.Tick(dt);
    }

    public void Money(int zl)
    {
        if (Active) _wallet.Fill(zl, true);
    }

    /// Wynik zakupu: skreślenie z pieczątką albo drżąca cena. Reszta listy odświeża ceny i blokady.
    public void Bought(ItemId id, bool ok)
    {
        if (!Active) return;
        foreach (var row in _rows)
        {
            if (row.Id != id) row.QueueRedraw();
            else if (ok) row.Bought();
            else row.Denied();
        }
    }

    void Choose(int i)
    {
        for (int k = 0; k < _rows.Length; k++)
        {
            _rows[k].Chosen = k == i;
            _rows[k].QueueRedraw();
        }
        _blurb.Text = Inventory.Shop[i].Blurb;
        Bus.RaiseUiShopHover(_rows[i].Id);
    }
}
