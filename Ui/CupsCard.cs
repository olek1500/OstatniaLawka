using System;
using Godot;

namespace OstatniaLawka;

/// Tylko na Wigilii, nad kartką z oknem: kubeczek pod termosem z kreską, kolejka za nim i to, ile już poszło.
public partial class CupsCard : Control
{
    public const float W = 338f, H = 112f;
    int _key, _frame;
    float _frameT, _fill, _jolt;
    int _done, _spilled;

    public CupsCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = -0.7f;
    }

    public void Reset()
    {
        _fill = _jolt = 0f;
        _key = _done = _spilled = 0;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        var p = G.P;
        _frameT += dt;
        if (_frameT > 0.1f) { _frameT = 0f; _frame = (_frame + 1) % 60; }
        if (p.Done != _done || p.Spilled != _spilled) { _jolt = 1f; _done = p.Done; _spilled = p.Spilled; }
        _fill = p.Pouring ? p.Fill : MeshKit.Damp(_fill, p.Fill, 16f, dt);
        _jolt = Mathf.Max(0f, _jolt - dt * 3f);
        float scale = 1f + 0.05f * _jolt;
        if (Mathf.Abs(Scale.X - scale) > 0.001f) Scale = new Vector2(scale, scale);
        int key = HashCode.Combine((int)(_fill * 150f), State(out _), p.Done, p.Queue[0].On, p.Queue[1].On, p.Queue[2].On, p.Pouring ? _frame : 0);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    static string State(out Color c)
    {
        var p = G.P;
        c = UiKit.RedPen;
        if (p.SpillAge < 1.6f) return "rozlane!";
        if (p.After) return "nie teraz!";
        if (p.Fill >= PartyState.LineFrom) return "puść teraz!";
        c = UiKit.GreenPen;
        if (p.Done >= p.Want) return "wszyscy mają";
        c = UiKit.InkSoft;
        if (p.Pouring) return "do kreski...";
        if (p.Ready) return p.Fill > 0.05f ? "niedolane, dolej" : "trzymaj 1: lejesz";
        return p.Queue[0].On ? "podają kubeczek" : "nikt nie czeka";
    }

    public override void _Draw()
    {
        var p = G.P;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(W * 0.5f, 0f), 88f, 26f, -0.05f);
        string state = State(out var c);
        ItemArt.Cup(this, new Vector2(48f, 60f), 1.35f, p.Queue[0].On ? _fill : 0f, true, !p.Queue[0].On);
        UiKit.WriteIn(this, UiKit.HandBold, "Kubeczki", 98f, 44f, 130f, 24, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.HandBold, $"{p.Done} z {p.Want}", W - 106f, 44f, 88f, 24, p.Done >= p.Want ? UiKit.GreenPen : UiKit.Ink, HorizontalAlignment.Right);
        float left = 98f;
        for (int i = 1; i < p.Queue.Length; i++)
        {
            if (!p.Queue[i].On) continue;
            ItemArt.Cup(this, new Vector2(left + 12f, 77f), 0.5f, 0f, false, false);
            left += 26f;
        }
        if (left > 98f) left += 8f;
        UiKit.WriteIn(this, UiKit.Hand, state, left, 85f, W - left - 16f, 21, c);
    }
}
