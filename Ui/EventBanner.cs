using System;
using Godot;

namespace OstatniaLawka;

/// Kartka ze zdarzeniem losowym, wysuwana spod oczu prowadzącego: tytuł, rada i czas do końca.
public partial class EventBanner : Control
{
    public const float W = 540f, H = 88f, Top = TeacherEyes.H + 6f;
    const float Travel = H + 10f;
    GameEvent? _event;
    bool _want, _timer;
    float _k, _shift;
    int _key;

    /// O ile w dół muszą zejść karteczki z komunikatami. Dolny brzeg kartki jest zawsze 18 px nad nimi.
    public float Push => _k * Travel;

    /// O ile niżej wisi kartka, gdy oczy prowadzącego są powiększone (egzamin).
    public float Shift
    {
        get => _shift;
        set
        {
            if (value == _shift) return;
            _shift = value;
            Slide();
        }
    }

    public EventBanner()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset()
    {
        _want = false;
        _k = 0f;
        Visible = false;
    }

    public void Announce(GameEvent e)
    {
        _event = e;
        _want = true;
        Visible = true;
        Slide();
        QueueRedraw();
    }

    public void Finish() => _want = false;

    /// timer = false chowa pasek, gdy czas odmierza karta pytania.
    public void Tick(float dt, bool timer)
    {
        if (!Visible) return;
        _timer = timer;
        float goal = _want ? 1f : 0f, k = MeshKit.Damp(_k, goal, _want ? 11f : 15f, dt);
        if (Mathf.Abs(goal - k) < 0.004f) k = goal;
        if (!_want && k == 0f) { Reset(); return; }
        if (k != _k)
        {
            _k = k;
            Slide();
        }
        int key = HashCode.Combine(Warning, (int)(G.EventLeft * 20f), _timer, _want);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    bool Warning => _want && G.EventWarn > 0f;

    void Slide()
    {
        OffsetTop = Top + _shift + (_k - 1f) * Travel;
        OffsetBottom = OffsetTop + H;
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_k * 1.7f, 0f, 1f));
    }

    public override void _Draw()
    {
        if (_event == null) return;
        bool good = _event.Good, warn = Warning;
        var ink = good ? UiKit.Ink : UiKit.RedPen;
        UiKit.Sheet(this, new Rect2(0f, 0f, W, H), good ? UiKit.Paper : new Color("fbe9df"), 24f);
        UiKit.Tape(this, new Vector2(70f, 0f), 78f, 24f, -0.05f);
        UiKit.Tape(this, new Vector2(W - 70f, 0f), 78f, 24f, 0.06f);

        // znaczek nie polega na samym kolorze: okazja ma ptaszek, zagrożenie wykrzyknik
        var c = new Vector2(38f, 42f);
        if (good)
        {
            UiKit.PenEllipse(this, c, 20f, 20f, UiKit.GreenPen, 2.8f, 3);
            UiKit.Tick(this, c + new Vector2(-1f, 1f), 9f, UiKit.GreenPen, 4f);
        }
        else
        {
            UiKit.Outline(this, new[] { c + new Vector2(0f, -22f), c + new Vector2(23f, 17f), c + new Vector2(-23f, 17f) }, UiKit.RedPen, 3f);
            DrawLine(c + new Vector2(0f, -9f), c + new Vector2(0f, 4f), UiKit.RedPen, 4f, true);
            DrawCircle(c + new Vector2(0f, 11f), 2.6f, UiKit.RedPen);
        }

        const float x = 74f;
        float room = W - x - 24f - (warn ? 116f : 0f);
        int size = UiKit.FitSize(UiKit.HandBold, _event.Title, room, 25);
        UiKit.Highlight(this, x, 35f, UiKit.TextWidth(UiKit.HandBold, _event.Title, size), size, good ? UiKit.GreenMarker : UiKit.RedMarker);
        UiKit.Write(this, UiKit.HandBold, _event.Title, x, 35f, size, ink);
        if (warn) UiKit.WriteIn(this, UiKit.Hand, "za chwilę", W - 130f, 35f, 112f, 22, UiKit.InkSoft, HorizontalAlignment.Right);
        UiKit.WriteIn(this, UiKit.Plain, _event.Hint, x, 64f, W - x - 18f, 21, UiKit.Ink);

        if (warn || !_timer || _event.Length <= 0f) return;
        float part = Mathf.Clamp(G.EventLeft / _event.Length, 0f, 1f), wide = W - x - 24f;
        UiKit.Pen(this, new Vector2(x, 77f), new Vector2(x + wide, 77f), UiKit.InkFaint, 5f, 3, 0.4f);
        if (part > 0.01f) UiKit.Pen(this, new Vector2(x, 77f), new Vector2(x + wide * part, 77f), ink, 5f, 3, 0.4f);
    }
}
