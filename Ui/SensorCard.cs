using System;
using Godot;

namespace OstatniaLawka;

/// Czujnik dymu: ile dymu widzi, gdzie jest granica i ile brakuje do alarmu.
public partial class SensorCard : Control
{
    public const float W = 268f, H = 118f;
    const float Limit = 0.35f;      // ta sama granica co w Rules
    float _k, _smoke, _beep;
    int _key;

    public SensorCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        RotationDegrees = 1.4f;
        Visible = false;
    }

    public void Reset()
    {
        _k = _smoke = _beep = 0f;
        Visible = false;
    }

    public void Tick(float dt)
    {
        var s = G.S;
        bool want = s.Mod.Sensor;
        if (!want && !Visible) return;
        _k = MeshKit.Damp(_k, want ? 1f : 0f, 14f, dt);
        bool on = want || _k > 0.03f;
        if (Visible != on) Visible = on;
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_k * 1.2f, 0f, 1f));
        _smoke = MeshKit.Damp(_smoke, s.Smoke, 18f, dt);
        _beep += dt * Mathf.Lerp(1.4f, 9f, s.SensorHeat);
        int key = HashCode.Combine((int)(_smoke * 150f), (int)(s.SensorHeat * 60f), Lit);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    bool Lit => _beep - Mathf.Floor(_beep) < 0.5f;

    public override void _Draw()
    {
        float heat = Mathf.Clamp(G.S.SensorHeat, 0f, 1f), smoke = Mathf.Clamp(_smoke, 0f, 1f);
        bool over = smoke > Limit;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), over ? UiKit.NotePink : UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(56f, 0f), 72f, 24f, -0.10f);

        // czujka pod sufitem z mrugającą diodą
        var c = new Vector2(38f, 30f);
        DrawRect(new Rect2(c.X - 20f, c.Y - 8f, 40f, 7f), UiKit.PaperWhite);
        UiKit.PenRect(this, new Rect2(c.X - 20f, c.Y - 8f, 40f, 7f), UiKit.Ink, 2f, 3, 1f);
        DrawArc(c, 13f, 0f, Mathf.Pi, 14, UiKit.Ink, 2.4f, true);
        DrawCircle(c + new Vector2(0f, 6f), 3.6f, Lit ? UiKit.RedPen : UiKit.InkFaint);
        UiKit.WriteIn(this, UiKit.Hand, over ? "Za dużo dymu!" : "Czujnik dymu", 72f, 37f, W - 84f, 23, over ? UiKit.RedPen : UiKit.Ink);

        // dym z zaznaczoną granicą
        UiKit.Write(this, UiKit.Plain, "dym", 16f, 70f, 20, UiKit.InkSoft);
        var bar = new Rect2(80f, 54f, W - 98f, 17f);
        var ink = over ? UiKit.RedPen : UiKit.InkSoft;
        float limit = bar.Position.X + bar.Size.X * Limit;
        DrawRect(new Rect2(limit, bar.Position.Y, bar.End.X - limit, bar.Size.Y), UiKit.RedMarker);
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * smoke, bar.Size.Y)), new Color(ink, 0.30f));
        UiKit.Hatch(this, new Rect2(bar.Position, new Vector2(bar.Size.X * smoke, bar.Size.Y)), ink, 6f, 2.2f);
        UiKit.PenRect(this, bar, UiKit.Ink, 2f, 12, 1.5f);
        DrawLine(new Vector2(limit, bar.Position.Y - 6f), new Vector2(limit, bar.End.Y + 6f), UiKit.RedPen, 3f, true);

        // ile brakuje do wycia
        UiKit.Write(this, UiKit.Plain, "alarm", 16f, 102f, 20, heat > 0.5f ? UiKit.RedPen : UiKit.InkSoft);
        var alarm = new Rect2(80f, 89f, W - 98f, 11f);
        DrawRect(new Rect2(alarm.Position, new Vector2(alarm.Size.X * heat, alarm.Size.Y)), UiKit.RedPen);
        UiKit.PenRect(this, alarm, UiKit.Ink, 2f, 17, 1.5f);
    }
}
