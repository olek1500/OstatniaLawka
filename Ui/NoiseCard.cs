using System;
using Godot;

namespace OstatniaLawka;

/// Tylko w bibliotece, nad kartką z oknem: ile hałasu już uzbierał gracz. Do kreski jest cicho, za kreską bibliotekarka podnosi głowę, pełny pasek ją przywołuje.
public partial class NoiseCard : Control
{
    public const float W = 338f, H = 90f;
    static readonly Rect2 Bar = new(74f, 54f, 246f, 17f);
    int _key, _frame;
    float _frameT, _fill, _jolt;

    public NoiseCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = -0.7f;
    }

    public void Reset()
    {
        _fill = _jolt = 0f;
        _key = 0;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        var l = G.L;
        _frameT += dt;
        if (_frameT > 0.1f) { _frameT = 0f; _frame = (_frame + 1) % 60; }
        if (l.Noise > _fill + 0.12f) _jolt = 1f;             // nagły hałas podrywa kartkę
        _fill = MeshKit.Damp(_fill, l.Noise, 14f, dt);
        _jolt = Mathf.Max(0f, _jolt - dt * 3f);
        float scale = 1f + 0.05f * _jolt;
        if (Mathf.Abs(Scale.X - scale) > 0.001f) Scale = new Vector2(scale, scale);
        bool lively = l.Loud > 0.05f || l.Noise > LibraryState.HearAt || l.After;
        int key = HashCode.Combine((int)(_fill * 120f), (int)(l.Loud * 12f), State(out _), lively ? _frame : 0);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    static string State(out Color c)
    {
        var l = G.L;
        c = UiKit.RedPen;
        if (l.Task == LibTask.Stare) return "stoi nad Tobą!";
        if (l.After) return "idzie do Ciebie!";
        c = UiKit.GreenPen;
        if (G.S.Mod.NoiseMask > 0.5f) return "nic nie słychać";
        if (l.Lured) return "poszła po książkę";
        c = UiKit.RedPen;
        if (l.Noise >= LibraryState.HearAt) return "słyszy Cię";
        c = UiKit.InkSoft;
        return l.Noise > 0.2f ? "robi się głośno" : "cisza";
    }

    public override void _Draw()
    {
        var l = G.L;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(W * 0.5f, 0f), 88f, 26f, -0.05f);
        string state = State(out var c);
        DrawEar(new Vector2(36f, 48f), l.Loud, l.Noise >= LibraryState.HearAt ? UiKit.RedPen : UiKit.Ink);
        UiKit.WriteIn(this, UiKit.HandBold, "Hałas", 74f, 40f, 80f, 23, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.Hand, state, 150f, 40f, W - 168f, 21, c, HorizontalAlignment.Right);

        var ink = UiKit.Ink.Lerp(UiKit.RedPen, Mathf.Clamp(_fill * 2.2f - 0.6f, 0f, 1f));
        var fill = new Rect2(Bar.Position, new Vector2(Bar.Size.X * _fill, Bar.Size.Y));
        DrawRect(fill, new Color(ink, 0.26f));
        UiKit.Hatch(this, fill, ink, 7f, 2.3f);
        UiKit.PenRect(this, Bar, UiKit.Ink, 2.2f, 8, 2f);
        float mark = Bar.Position.X + Bar.Size.X * LibraryState.HearAt;
        UiKit.Pen(this, new Vector2(mark, Bar.Position.Y - 6f), new Vector2(mark - 1f, Bar.End.Y + 7f), UiKit.RedPen, 3f, 4, 0.6f);
    }

    /// Ucho i fale, których jest tym więcej, im głośniej.
    void DrawEar(Vector2 c, float loud, Color ink)
    {
        var ear = new Vector2[] { new(-4f, 20f), new(-9f, 13f), new(-8f, 5f), new(-13f, -4f), new(-12f, -14f), new(-4f, -21f), new(6f, -20f), new(12f, -12f), new(11f, -3f), new(5f, 4f), new(4f, 13f), new(1f, 19f) };
        for (int i = 0; i < ear.Length; i++) ear[i] += c;
        DrawColoredPolygon(ear, new Color("f3cfc6"));
        UiKit.Outline(this, ear, ink, 2.6f);
        DrawPolyline(new[] { c + new Vector2(-6f, -7f), c + new Vector2(-3f, -13f), c + new Vector2(4f, -13f), c + new Vector2(6f, -7f), c + new Vector2(0f, -1f), c + new Vector2(-2f, 6f) }, ink, 2f, true);
        for (int i = 0; i < 3; i++)
        {
            if (loud < 0.08f + 0.28f * i) break;
            float r = 17f + 6f * i + (_frame % 2 == i % 2 ? 1.2f : 0f);
            DrawArc(c + new Vector2(2f, -4f), r, Mathf.Pi * 0.82f, Mathf.Pi * 1.18f, 8, UiKit.RedPen, 2.4f, true);
        }
    }
}
