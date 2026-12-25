using System;
using Godot;

namespace OstatniaLawka;

/// Pytanie do gracza: treść, dwie odpowiedzi pod klawiszami A i D, topniejący czas, a na końcu ocena długopisem.
/// Stoi nad wskaźnikiem płuc; na czas pytania napisy przenoszą się nad kartę.
public partial class QuestionCard : Control
{
    public const float W = 780f, Bottom = LungGauge.H + 16f;
    const float Pad = 28f, Line = 34f, BoxH = 58f, Gap = 16f, NoteH = 42f, VerdictTime = 1.2f, TextW = W - 2f * Pad - 52f;

    Question? _q;
    string[] _lines = Array.Empty<string>();
    float _left, _limit = 1f, _after, _k, _h = 180f;
    int _size = 26;
    int _picked, _key;
    bool _judged;
    AnswerResult _result;
    string _warn = "";

    public bool Shown => Visible;
    /// Ile miejsca nad wskaźnikiem płuc zajmuje karta razem z karteczką ostrzeżenia.
    public float Room => Bottom + _h + NoteH;

    public QuestionCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Drop()
    {
        Visible = false;
        _q = null;
    }

    public void Ask(Question q, float time)
    {
        _q = q;
        _left = _limit = Mathf.Max(time, 0.1f);
        _after = _k = 0f;
        _judged = false;
        _picked = 0;
        _warn = "";
        // najpierw jeden wiersz mniejszym pismem, zawijanie dopiero w ostateczności
        _size = Mathf.Max(23, UiKit.FitSize(UiKit.Hand, q.Text, TextW, 26));
        _lines = UiKit.Wrap(UiKit.Hand, q.Text, TextW, _size);
        _h = 22f + _lines.Length * Line + 34f + BoxH + 20f;
        UiKit.Place(this, 0.5f, 1f, -W * 0.5f, -Bottom - _h, W, _h);
        Visible = true;
        QueueRedraw();
    }

    public void Judge(AnswerResult r)
    {
        if (_q == null || _judged) return;
        _judged = true;
        _result = r;
        _after = 0f;
        _warn = "";
        _picked = r == AnswerResult.Right ? _q.Right : r == AnswerResult.Wrong ? 3 - _q.Right : r == AnswerResult.Smoke ? G.In.Answer : 0;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        if (!Visible || _q == null) return;
        _k = MeshKit.Damp(_k, 1f, 16f, dt);
        float fade = 1f;
        if (_judged)
        {
            _after += dt;
            if (_after >= VerdictTime) { Drop(); return; }
            fade = Mathf.Clamp((VerdictTime - _after) / 0.18f, 0f, 1f);
        }
        else
        {
            _left = Mathf.Max(0f, _left - dt);
            var s = G.S;
            _warn = s.Lung > 0.05f ? "Masz dym w płucach!" : s.Duck > 0.5f ? "Wyjdź spod ławki!" : "";
        }
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_k * 1.4f, 0f, 1f) * fade);
        float grow = 0.92f + 0.08f * _k;
        Scale = new Vector2(grow, grow);

        int key = HashCode.Combine((int)(_left * 30f), _warn, _warn.Length > 0 ? Blink : 0, _judged ? (int)(_after * 40f) : -1);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    static int Blink => (int)(Time.GetTicksMsec() / 160) % 2;

    Rect2 Box(int side)
    {
        float w = (W - 2f * Pad - Gap) * 0.5f;
        return new Rect2(Pad + (side == 1 ? 0f : w + Gap), _h - 20f - BoxH, w, BoxH);
    }

    public override void _Draw()
    {
        if (_q == null) return;
        if (_warn.Length > 0) DrawWarning();
        UiKit.Sheet(this, new Rect2(0f, 0f, W, _h), UiKit.Paper, 24f);
        UiKit.Tape(this, new Vector2(70f, 0f), 90f, 26f, -0.08f);

        UiKit.PenEllipse(this, new Vector2(Pad + 18f, 40f), 19f, 19f, UiKit.RedPen, 2.8f, 6);
        UiKit.WriteIn(this, UiKit.HandBold, "?", Pad, 50f, 36f, 28, UiKit.RedPen, HorizontalAlignment.Center);
        for (int i = 0; i < _lines.Length; i++)
            UiKit.WriteIn(this, UiKit.Hand, _lines[i], Pad + 52f, 49f + i * Line, TextW, _size, UiKit.Ink);

        // czas topnieje
        float y = 22f + _lines.Length * Line + 10f, part = Mathf.Clamp(_left / _limit, 0f, 1f);
        bool hurry = _left < 2f;
        var bar = new Rect2(Pad, y, W - 2f * Pad, 13f);
        var ink = hurry ? UiKit.RedPen : UiKit.Ink;
        var fill = new Rect2(bar.Position, new Vector2(bar.Size.X * part, bar.Size.Y));
        DrawRect(fill, new Color(ink, 0.25f));
        UiKit.Hatch(this, fill, ink, 7f, 2.4f);
        UiKit.PenRect(this, bar, UiKit.Ink, 2f, 9, 1.5f);

        Answer(1, _q.Left, "A");
        Answer(2, _q.Right_, "D");
        if (_judged) DrawVerdict();
    }

    void Answer(int side, string text, string key)
    {
        var r = Box(side);
        bool chosen = _judged && _picked == side;
        if (chosen) DrawRect(r, _result == AnswerResult.Right ? UiKit.GreenMarker : UiKit.RedMarker);
        else DrawRect(r, new Color(UiKit.PaperWhite, 0.8f));
        UiKit.PenRect(this, r, UiKit.Ink, 2.4f, side * 5, 2f);
        UiKit.KeyCap(this, new Rect2(r.Position.X + 9f, r.Position.Y + 9f, 40f, 40f), key);
        UiKit.ArrowCap(this, new Rect2(r.Position.X + 54f, r.Position.Y + 9f, 40f, 40f), side == 1 ? -1f : 1f);
        // wzory i indeksy górne są pewniejsze w zwykłym kroju
        float x = r.Position.X + 106f, room = r.Size.X - 114f;
        var lines = UiKit.TextWidth(UiKit.PlainBold, text, UiKit.MinFont) > room ? UiKit.Wrap(UiKit.PlainBold, text, room, UiKit.MinFont) : new[] { text };
        if (lines.Length == 1) UiKit.WriteIn(this, UiKit.PlainBold, text, x, r.Position.Y + 38f, room, 24, UiKit.Ink);
        else
            for (int i = 0; i < 2; i++) UiKit.WriteIn(this, UiKit.PlainBold, lines[i], x, r.Position.Y + 25f + i * 23f, room, UiKit.MinFont, UiKit.Ink);
    }

    void DrawWarning()
    {
        bool lungs = G.S.Lung > 0.05f;
        int size = UiKit.FitSize(UiKit.HandBold, _warn, 420f, 27);
        float w = UiKit.TextWidth(UiKit.HandBold, _warn, size) + 80f;
        DrawSetTransform(new Vector2(W - w * 0.5f - 34f, -14f), 0.02f, Vector2.One);
        UiKit.Sheet(this, new Rect2(-w * 0.5f, -26f, w, 56f), UiKit.NotePink, 0f);
        if (lungs) UiKit.Puff(this, new Vector2(-w * 0.5f + 32f, -4f), 17f, UiKit.SmokeInk, UiKit.Ink, 3);
        else UiKit.WriteIn(this, UiKit.HandBold, "!", -w * 0.5f + 16f, 7f, 30f, 30, UiKit.RedPen, HorizontalAlignment.Center);
        UiKit.Write(this, UiKit.HandBold, _warn, -w * 0.5f + 60f, 6f, size, lungs && Blink == 0 ? UiKit.Ink : UiKit.RedPen);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    void DrawVerdict()
    {
        float k = Mathf.Clamp(_after / 0.16f, 0f, 1f), pop = Mathf.Lerp(1.6f, 1f, k);
        var good = Box(_q!.Right);
        switch (_result)
        {
            case AnswerResult.Right:
                UiKit.Tick(this, new Vector2(good.End.X - 44f, good.GetCenter().Y - 4f), 24f * pop, UiKit.RedPen, 7f);
                break;
            case AnswerResult.Wrong:
                var bad = Box(_picked);
                UiKit.Cross(this, new Vector2(bad.End.X - 40f, bad.GetCenter().Y), 22f * pop, UiKit.RedPen, 7f);
                UiKit.PenEllipse(this, good.GetCenter(), good.Size.X * 0.51f, good.Size.Y * 0.66f, UiKit.RedPen, 3.4f, 4, k);
                break;
            case AnswerResult.Late:
                DrawSetTransform(new Vector2(W * 0.5f, _h - 20f - BoxH * 0.5f), -0.05f, new Vector2(pop, pop));
                DrawRect(new Rect2(-130f, -33f, 260f, 66f), new Color(UiKit.Paper, 0.94f));
                DrawRect(new Rect2(-130f, -33f, 260f, 66f), UiKit.RedPen, false, 4f);
                UiKit.WriteIn(this, UiKit.HandBold, "za późno", -116f, 14f, 232f, 40, UiKit.RedPen, HorizontalAlignment.Center);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                break;
            case AnswerResult.Smoke:
                // kłęby wychodzą z wybranej odpowiedzi i zasłaniają kartę
                var origin = _picked == 0 ? new Vector2(W * 0.5f, _h - 50f) : Box(_picked).GetCenter();
                float t = Mathf.Clamp(_after / 0.7f, 0f, 1f);
                for (int i = 0; i < 4; i++)
                {
                    float g = Mathf.Clamp(t * 1.6f - i * 0.2f, 0f, 1f);
                    var p = origin + new Vector2(UiKit.Hash(i + 5) * 120f * g, -(18f + 26f * i) * g);
                    UiKit.Puff(this, p, (34f + 10f * i) * g, new Color("c3cbd8"), UiKit.InkSoft, i * 11);
                }
                break;
        }
    }
}
