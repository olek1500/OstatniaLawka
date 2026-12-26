using System;
using Godot;

namespace OstatniaLawka;

/// Przełącznik poziomu trudności w nagłówku planu zajęć: "‹ normalny ›". Lewa połowa i strzałka w lewo cofają, reszta idzie dalej.
/// Sam niczego nie zmienia, tylko zgłasza krok; tryb ustawia i zapisuje MenuScreen.
public partial class ModePick : Control
{
    public const float W = 206f, H = 68f;
    const float Line = 47f;     // linia bazowa nazwy trybu

    static readonly Color[] Pens = { UiKit.GreenPen, UiKit.Ink, UiKit.RedPen };
    static readonly Color[] Markers = { UiKit.GreenMarker, UiKit.Marker, UiKit.RedMarker };

    /// -1 = poprzedni tryb, 1 = następny.
    public Action<int>? Stepped;

    Control? _from;     // komu mysz zabrała fokus
    int _side;          // połowa pod myszą: -1, 1 albo 0

    public ModePick()
    {
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public override void _Ready()
    {
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
        MouseEntered += TakeFocus;
        MouseExited += GiveBack;
    }

    /// Najechanie myszą przejmuje fokus, jak w InkButton, ale po zjechaniu oddaje go tam, gdzie był:
    /// inaczej opis trybu zostałby na stronie zamiast opisu lekcji, a Enter zmieniałby poziom zamiast zaczynać.
    void TakeFocus()
    {
        if (HasFocus() || !IsVisibleInTree()) return;
        _from = GetViewport().GuiGetFocusOwner();
        GrabFocus();
    }

    void GiveBack()
    {
        var back = _from;
        _from = null;
        _side = 0;
        QueueRedraw();
        if (back == null || !HasFocus() || !IsInstanceValid(back)) return;
        if (back.IsVisibleInTree() && back.FocusMode != FocusModeEnum.None) back.GrabFocus();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion move)
        {
            TakeFocus();    // klawiatura mogła zabrać fokus, gdy mysz tu leżała
            int side = move.Position.X < Size.X * 0.5f ? -1 : 1;
            if (side == _side) return;
            _side = side;
            QueueRedraw();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            if (click.Pressed) Stepped?.Invoke(click.Position.X < Size.X * 0.5f ? -1 : 1);
            AcceptEvent();
        }
        else if (e.IsAction("ui_left")) Key(e, -1);
        else if (e.IsAction("ui_right") || e.IsAction("ui_accept")) Key(e, 1);
    }

    /// Powtórzenia trzymanego klawisza też są zjadane, bo inaczej fokus uciekłby na lewą stronę zeszytu.
    void Key(InputEvent e, int dir)
    {
        if (e.IsPressed() && !e.IsEcho()) Stepped?.Invoke(dir);
        AcceptEvent();
    }

    public override void _Draw()
    {
        int m = (int)Mode.Now;
        bool hot = HasFocus();
        var pen = Pens[m];

        const float room = W - 72f;
        int size = UiKit.FitSize(UiKit.Hand, Mode.Name, room, 26);
        float w = UiKit.TextWidth(UiKit.Hand, Mode.Name, size), x = (W - w) * 0.5f;
        DrawColoredPolygon(new[] { new Vector2(x - 8f, Line - 21f), new Vector2(x + w + 6f, Line - 24f),
            new Vector2(x + w + 9f, Line + 7f), new Vector2(x - 6f, Line + 9f) }, Markers[m]);
        UiKit.Write(this, UiKit.Hand, Mode.Name, x, Line, size, pen);

        // podpis i trzy rosnące słupki: poziom widać też bez kolorów
        const string caption = "poziom";
        float cw = UiKit.TextWidth(UiKit.Plain, caption, 20), cx = (W - cw - 32f) * 0.5f;
        UiKit.Write(this, UiKit.Plain, caption, cx, 17f, 20, UiKit.InkSoft);
        for (int i = 0; i < 3; i++)
        {
            float bx = cx + cw + 13f + i * 8f;
            DrawLine(new Vector2(bx, 17f), new Vector2(bx, 11f - i * 4f), i <= m ? pen : UiKit.InkFaint, 4.5f, true);
        }

        Chevron(14f, -1f, hot);
        Chevron(W - 14f, 1f, hot);
        if (hot) UiKit.Pen(this, new Vector2(x - 6f, Line + 14f), new Vector2(x + w + 8f, Line + 12f), UiKit.RedPen, 3f, 12);
    }

    void Chevron(float x, float dir, bool hot)
    {
        bool near = hot && _side == (int)dir;
        float r = near ? 9f : 7.5f, y = Line - 8f;
        DrawPolyline(new[] { new Vector2(x - r * 0.45f * dir, y - r), new Vector2(x + r * 0.55f * dir, y), new Vector2(x - r * 0.45f * dir, y + r) },
            hot ? UiKit.RedPen : UiKit.InkSoft, near ? 4f : 3f, true);
    }
}
