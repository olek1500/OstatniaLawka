using System;
using Godot;

namespace OstatniaLawka;

/// Reset postępu na stronie ustawień: przycisk, a po kliknięciu pytanie dokładnie w jego miejscu.
/// Rozmiar jest stały, więc strona nie skacze. Kasuje SettingsPage, tu są tylko trzy wyglądy: przycisk, pytanie i potwierdzenie.
public partial class ResetBox : Control
{
    public const float W = 420f, H = 208f;

    public InkButton Open = null!, Yes = null!, No = null!;
    public bool Asking { get; private set; }

    Control _question = null!;
    Label _done = null!;

    public void Build(Action onOpen, Action onYes, Action onNo)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(W, H);

        Open = UiKit.Place(UiKit.Btn("Wyczyść postęp", false, onOpen), 0f, 0f, 0f, 0f, 340f, 56f);
        Open.Alignment = HorizontalAlignment.Left;
        Open.AddThemeColorOverride("font_disabled_color", new Color(UiKit.InkSoft, 0.62f));
        AddChild(Open);
        _done = Text("", 22, UiKit.GreenPen, UiKit.Hand, 60f, 70f);
        AddChild(_done);

        _question = UiKit.Full(new Control { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_question);
        _question.AddChild(Text("Wyczyścić cały postęp?", 26, UiKit.RedPen, UiKit.HandBold, 2f, 46f));
        _question.AddChild(Text("Znikną oceny, rekordy, zakończenia, kasa i plecak. Ustawienia zostają.", 20, UiKit.Ink, UiKit.Hand, 50f, 92f));
        // "Nie" jest w ramce i dostaje fokus, a oba leżą niżej niż "Wyczyść postęp", więc podwójny klik niczego nie skasuje
        Yes = UiKit.Place(UiKit.Btn("Tak, od nowa", false, onYes), 0f, 0f, 2f, 148f, 224f, 56f);
        No = UiKit.Place(UiKit.Btn("Nie", true, onNo), 0f, 0f, 240f, 148f, 130f, 56f);
        _question.AddChild(Yes);
        _question.AddChild(No);
        _question.Visible = false;
    }

    /// Stan spoczynkowy. nothing = świeży zapis, nie ma czego kasować; done = tuż po resecie.
    public void Rest(bool nothing, bool done)
    {
        Asking = false;
        Open.Text = nothing ? "Nie ma czego czyścić" : "Wyczyść postęp";
        Open.Disabled = nothing;
        Open.FocusMode = nothing ? FocusModeEnum.None : FocusModeEnum.All;
        Open.MouseDefaultCursorShape = nothing ? CursorShape.Arrow : CursorShape.PointingHand;
        _done.Text = done ? "Postęp wyczyszczony. Zaczynasz od przyjazdu na uczelnię." : "";
        Swap();
    }

    public void Ask()
    {
        Asking = true;
        Swap();
    }

    void Swap()
    {
        _question.Visible = Asking;
        Open.Visible = _done.Visible = !Asking;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // kreska na marginesie, jak przy uwadze prowadzącego
        if (Asking) UiKit.Pen(this, new Vector2(5f, 8f), new Vector2(4f, H - 8f), UiKit.RedPen, 3f, 17, 1.6f);
    }

    static Label Text(string text, int size, Color color, Font font, float y, float h)
    {
        var l = UiKit.Place(UiKit.Lbl(text, size, color, font), 0f, 0f, 18f, y, W - 22f, h);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }
}
