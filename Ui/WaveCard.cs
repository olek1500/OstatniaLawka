using System;
using Godot;

namespace OstatniaLawka;

/// WF, nad podglądem boiska: klawisz F i rękawice, które machają razem z graczem. Gdy dymu jest za dużo, kartka żółknie.
public partial class WaveCard : Control
{
    public const float W = 338f, H = 66f;
    const float ThickSmoke = 0.4f;
    static readonly Color Glove = new("f4c531");
    int _key, _frame;
    float _frameT, _warn;

    public WaveCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = -0.7f;
    }

    public void Reset()
    {
        _warn = 0f;
        _key = 0;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        var s = G.S;
        if (s.Fanning)
        {
            _frameT += dt;
            if (_frameT > 0.12f) { _frameT = 0f; _frame = 1 - _frame; }
        }
        else _frame = 0;
        _warn = MeshKit.Damp(_warn, s.Smoke > ThickSmoke && G.B.Quiet ? 1f : 0f, 8f, dt);
        int key = HashCode.Combine(s.Fanning, _frame, (int)(_warn * 24f));
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool on = G.S.Fanning;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.Paper.Lerp(UiKit.Note, _warn), 24f);
        DrawGlove(new Vector2(27f, 38f), -1f, on);
        DrawGlove(new Vector2(53f, 38f), 1f, on);
        UiKit.KeyCap(this, new Rect2(82f, 14f, 38f, 38f), "F");
        UiKit.WriteIn(this, UiKit.Hand, on ? "machasz" : "machaj rękami", 132f, 42f, W - 144f, 22, on ? UiKit.RedPen : UiKit.Ink);
    }

    /// Rękawica od strony grzbietu: dłoń, cztery palce i kciuk do środka.
    void DrawGlove(Vector2 c, float side, bool on)
    {
        float rot = side * (on ? _frame == 0 ? 0.55f : -0.30f : 0.12f);
        var ink = on ? UiKit.RedPen : UiKit.Ink;
        DrawSetTransform(c, rot, Vector2.One);
        for (int pass = 0; pass < 2; pass++)                 // najpierw obrys, potem kolor
        {
            float w = pass == 0 ? 7.5f : 4.5f;
            var paint = pass == 0 ? ink : Glove;
            for (int i = 0; i < 4; i++) DrawLine(new Vector2(-6f + 4f * i, 0f), new Vector2(-7.5f + 5f * i, i is 1 or 2 ? -17f : -14f), paint, w, true);
            DrawLine(new Vector2(-side * 5f, 4f), new Vector2(-side * 12f, -3f), paint, w, true);
            DrawCircle(new Vector2(0f, 3f), pass == 0 ? 9.5f : 8f, paint, true, -1f, true);
        }
        DrawRect(new Rect2(-7f, 10f, 14f, 6f), ink);         // ściągacz
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
