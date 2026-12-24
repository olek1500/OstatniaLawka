using System;
using Godot;

namespace OstatniaLawka;

/// Wspólna baza ekranów z przyciskami: otwieranie, zamykanie, fokus i blokada przypadkowych kliknięć.
public abstract partial class UiScreen : Control
{
    ulong _openedAt;
    Tween? _anim;

    public bool Active { get; private set; }

    /// Świeżo otwarty ekran przez chwilę nie reaguje, bo gracz mógł właśnie trzymać spację.
    protected bool Accepts => Active && Time.GetTicksMsec() - _openedAt > 250;

    public abstract void Build();
    protected abstract void OnOpen();
    protected virtual void OnClosed() { }

    public void Open()
    {
        Active = true;
        _openedAt = Time.GetTicksMsec();
        _anim?.Kill();
        Position = Vector2.Zero;
        Modulate = Colors.White;
        Visible = true;
        OnOpen();
    }

    public void Close(bool instant = false)
    {
        if (!Active)
        {
            if (instant) Visible = false;
            return;
        }
        Active = false;
        var focused = GetViewport().GuiGetFocusOwner();
        if (focused != null && IsAncestorOf(focused)) focused.ReleaseFocus();
        OnClosed();
        _anim?.Kill();
        if (instant) { Visible = false; return; }
        _anim = CreateTween();
        _anim.TweenProperty(this, "modulate:a", 0f, 0.16);
        _anim.TweenCallback(Callable.From(() => { Visible = false; }));
    }

    /// Nowa animacja wejścia (poprzednia przepada).
    protected Tween Anim()
    {
        _anim?.Kill();
        _anim = CreateTween();
        _anim.SetParallel(true);
        return _anim;
    }

    protected InkButton AddBtn(Container parent, string text, bool primary, Action act, int size = 26)
    {
        var b = UiKit.Btn(text, primary, () =>
        {
            if (!Accepts) return;
            Bus.RaiseUiClick();
            act();
        }, size);
        parent.AddChild(b);
        return b;
    }

    /// Kartka rzucona na ławkę: lekki przeskok skali i obrotu. Wymaga kontrolki ustawionej przez UiKit.Place.
    protected static void DropIn(Tween t, Control c, float fromDeg, float toDeg, double delay = 0.0)
    {
        c.Scale = new Vector2(1.14f, 1.14f);
        c.RotationDegrees = fromDeg;
        c.Modulate = new Color(1f, 1f, 1f, 0f);
        t.TweenProperty(c, "modulate:a", 1f, 0.14).SetDelay(delay);
        t.TweenProperty(c, "scale", Vector2.One, 0.34).SetDelay(delay).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenProperty(c, "rotation_degrees", toDeg, 0.34).SetDelay(delay).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    protected static void FadeIn(Tween t, CanvasItem c, double delay, double time = 0.22)
    {
        c.Modulate = new Color(1f, 1f, 1f, 0f);
        t.TweenProperty(c, "modulate:a", 1f, time).SetDelay(delay);
    }

    /// Przyciemnienie sali pod kartką; łapie mysz, żeby nic pod spodem nie reagowało.
    protected ColorRect AddDim(float alpha)
    {
        var d = UiKit.Full(new ColorRect { Color = new Color(0.07f, 0.08f, 0.13f, alpha), MouseFilter = MouseFilterEnum.Stop });
        AddChild(d);
        return d;
    }
}
