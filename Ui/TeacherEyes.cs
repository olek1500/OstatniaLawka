using System;
using Godot;

namespace OstatniaLawka;

/// Podejrzenie prowadzącego: para oczu na skrawku kartki. Otwierają się i czerwienieją, a gdy patrzy na gracza, źrenice idą na wprost.
/// Gdy coś odwróci jego uwagę, oczy uciekają w bok, a gdy gapi się cała sala, obok wyskakują małe pary oczu.
/// Obok kreda, która skrobie tylko wtedy, gdy prowadzący naprawdę pisze.
/// Na egzaminie i na WF (Loud) gracz patrzy gdzie indziej, więc stan widać też kątem oka: żółta kartka = przestał pisać, czerwona = patrzy.
/// Na WF zamiast kredy skacze piłka: trener ogląda grę, a nie bramkę. W bibliotece stuka pieczątka albo książki idą na półkę.
public partial class TeacherEyes : Control
{
    public const float W = 356f, H = 140f;
    const float Rx = 45f;
    const int CrowdPairs = 6;
    static readonly Vector2 Away = new(13f, -6f), Aside = new(-25f, 0f);
    public static readonly Color Stare = new("f08f7c");

    readonly Vector2[] _paper = UiKit.TornShape(new Rect2(0f, 0f, W, H), 5, 6f, false, true);
    float _open, _susp, _chalk, _frameT, _blink, _crowd;
    Vector2 _look = Away;
    int _frame, _key;
    float _idle, _stare;    // tylko przy Loud: 0..1 nie pisze, 0..1 patrzy na gracza

    public bool Loud;

    public TeacherEyes() => MouseFilter = MouseFilterEnum.Ignore;

    public void Reset()
    {
        _open = 0.2f;
        _susp = 0f;
        _chalk = 1f;
        _blink = 0f;
        _crowd = 0f;
        _idle = _stare = 0f;
        _look = Away;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        var s = G.S;
        // Watch liczą zasady tylko w trakcie lekcji; przy łapaniu liczy się goły wzrok
        float watch = s.Phase == GamePhase.Playing ? s.Watch : Mathf.Max(s.Watch, s.Gaze);
        bool looking = watch > 0.3f, aside = s.Teacher == TeacherState.Distracted && watch < 0.1f;
        _susp = MeshKit.Damp(_susp, s.Suspicion, 12f, dt);
        float open = Mathf.Clamp(0.20f + s.Suspicion * 0.80f + (looking || aside ? 0.22f : 0f), 0f, 1f);

        _frameT += dt;
        if (_frameT > 0.11f)
        {
            _frameT = 0f;
            _frame = (_frame + 1) % 36;
            if (_frame == 0 && s.Suspicion < 0.5f) _blink = 0.13f;
        }
        if (_blink > 0f) { _blink -= dt; open = 0.05f; }
        _open = MeshKit.Damp(_open, open, _blink > 0f ? 40f : 13f, dt);

        var target = looking ? new Vector2(0f, 1.5f) : aside ? Aside : Away;
        _crowd = MeshKit.Damp(_crowd, s.Mod.Crowd > 0.2f ? 1f : 0f, 7f, dt);
        _look = _look.Lerp(target, 1f - Mathf.Exp(-16f * dt));
        _chalk = MeshKit.Damp(_chalk, s.Teacher == TeacherState.Writing ? 1f : 0f, 22f, dt);

        _idle = MeshKit.Damp(_idle, Loud && (looking || s.Teacher is not (TeacherState.Writing or TeacherState.Distracted)) ? 1f : 0f, 18f, dt);
        _stare = MeshKit.Damp(_stare, Loud && looking ? 1f : 0f, 24f, dt);

        bool lively = _chalk > 0.05f || _susp > 0.65f || _crowd > 0.02f;
        int key = HashCode.Combine((int)(_open * 60f), (int)(_look.X * 4f), (int)(_look.Y * 4f), (int)(_susp * 120f), (int)(_chalk * 12f), (int)(_crowd * 40f), (lively ? _frame : 0) + 64 * (int)(_idle * 20f) + 2048 * (int)(_stare * 20f));
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_crowd > 0.02f) DrawCrowd();
        UiKit.TornPaper(this, _paper, _idle > 0.01f ? UiKit.Paper.Lerp(UiKit.Note, _idle).Lerp(Stare, _stare) : UiKit.Paper);
        UiKit.GridLines(this, new Rect2(0f, 0f, W, H - 7f), 24f);
        if (_stare > 0.05f) UiKit.Outline(this, _paper, new Color(UiKit.RedPen, _stare), 6f);

        var shake = _susp > 0.65f ? new Vector2(UiKit.Hash(_frame), UiKit.Hash(_frame + 50)) * (_susp - 0.65f) * 7f : Vector2.Zero;
        DrawEye(new Vector2(112f, 55f) + shake, -1f);
        DrawEye(new Vector2(220f, 55f) + shake, 1f);
        if (_chalk > 0.05f && G.B.On) DrawBall(new Vector2(311f, 52f));
        else if (_chalk > 0.05f && G.L.On && G.L.Carried > 0) DrawShelf(new Vector2(311f, 52f));
        else if (_chalk > 0.05f && G.L.On) DrawStamp(new Vector2(311f, 52f));
        else if (_chalk > 0.05f && G.P.On) DrawTalk(new Vector2(311f, 52f), G.P.Task == PartyTask.Carol);
        else if (_chalk > 0.05f) DrawChalk(new Vector2(311f, 52f));
        else if (_idle > 0.05f) DrawSign(new Vector2(311f, 52f));

        var bar = new Rect2(48f, 105f, 260f, 15f);
        var fill = UiKit.Ink.Lerp(UiKit.RedPen, Mathf.Clamp(_susp * 2f - 0.3f, 0f, 1f));
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * _susp, bar.Size.Y)), new Color(fill, 0.28f));
        UiKit.Hatch(this, new Rect2(bar.Position, new Vector2(bar.Size.X * _susp, bar.Size.Y)), fill, 7f, 2.4f);
        UiKit.PenRect(this, bar, UiKit.Ink, 2.2f, 2, 2f);
    }

    /// Skrawki z oczami sali, po trzy z każdej strony kartki; wyskakują po kolei.
    void DrawCrowd()
    {
        for (int i = 0; i < CrowdPairs; i++)
        {
            float k = Mathf.Clamp(_crowd * 2.4f - i * 0.28f, 0f, 1f);
            if (k < 0.05f) continue;
            int row = i / 2;
            float side = i % 2 == 0 ? -1f : 1f, off = row == 1 ? 72f : 52f;
            var c = new Vector2(side < 0f ? -off : W + off, 25f + row * 42f);
            DrawSetTransform(c, UiKit.Hash(i + 3) * 0.12f, new Vector2(k, k));
            UiKit.Sheet(this, new Rect2(-41f, -18f, 82f, 36f), UiKit.PaperWhite, 0f);
            bool shut = (_frame + i * 7) % 36 < 2;
            foreach (float x in new[] { -16f, 16f })
            {
                if (shut) { DrawLine(new Vector2(x - 10f, 2f), new Vector2(x + 10f, 2f), UiKit.Ink, 2.6f, true); continue; }
                DrawArc(new Vector2(x, 0f), 11f, 0f, Mathf.Tau, 18, UiKit.Ink, 2.4f, true);
                DrawCircle(new Vector2(x + UiKit.Hash(_frame / 6 + i) * 1.5f, 2f), 5f, UiKit.Ink);
            }
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// Kształt powieki: 1 na środku, 0 w kącikach.
    static float Lid(float x) => Mathf.Max(0f, 1f - x * x / (Rx * Rx));

    void DrawEye(Vector2 c, float side)
    {
        float up = 5f + 24f * _open, low = 5f + 14f * _open;
        const int n = 16;
        var shape = new Vector2[n * 2];
        var lidTop = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float x = Mathf.Lerp(-Rx, Rx, i / (float)n);
            shape[i] = lidTop[i] = c + new Vector2(x, -up * Lid(x));
            if (i > 0 && i < n) shape[2 * n - i] = c + new Vector2(x, low * Lid(x));
        }
        float red = Mathf.Clamp(_susp * 1.25f - 0.15f, 0f, 1f);
        DrawColoredPolygon(shape, UiKit.PaperWhite.Lerp(new Color("ef9d8d"), red));

        if (red > 0.15f)    // żyłki
        {
            var vein = new Color(UiKit.RedPen, red * 0.85f);
            for (int i = 0; i < 3; i++)
                foreach (float dir in new[] { -1f, 1f })
                {
                    float x = dir * (Rx - 4f), y = (i - 1) * 2.2f;
                    DrawPolyline(new[] { c + new Vector2(x, y * 0.4f), c + new Vector2(x - dir * 7f, y + UiKit.Hash(i) * 1.5f), c + new Vector2(x - dir * 13f, y * 1.7f) }, vein, 1.5f, true);
                }
        }

        var iris = UiKit.Ink.Lerp(new Color("7a1712"), red);
        LidClippedDisc(c, 17f, up, low, iris);
        LidClippedDisc(c, 8f - 3f * red, up, low, new Color("0c1020"));
        if (_open > 0.3f) DrawCircle(c + _look + new Vector2(-5.5f, -5.5f), 3.2f, Colors.White);

        UiKit.Outline(this, shape, UiKit.Ink, 2f);
        DrawPolyline(lidTop, UiKit.Ink, 4.2f, true);

        // brew: przy podejrzeniu wewnętrzny koniec schodzi w dół
        float lift = 12f + 5f * _open;
        var inner = c + new Vector2(-side * 32f, -up - lift + 15f * _susp + 3f);
        var outer = c + new Vector2(side * 42f, -up - lift + 7f - 6f * _susp + 3f);
        inner.Y = Mathf.Max(inner.Y, 7f);
        outer.Y = Mathf.Max(outer.Y, 7f);
        UiKit.Pen(this, inner, outer, UiKit.Ink, 5f, side > 0f ? 1 : 2, 1.4f);
    }

    /// Krąg przycięty powiekami (powieki są funkcją x, więc wystarczy ograniczyć y).
    void LidClippedDisc(Vector2 c, float r, float up, float low, Color color)
    {
        const int n = 22;
        var p = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.5f) * Mathf.Tau / n;
            float x = _look.X + Mathf.Cos(a) * r, y = _look.Y + Mathf.Sin(a) * r;
            float k = Lid(x);
            p[i] = c + new Vector2(x, Mathf.Clamp(y, -up * k + 0.4f, low * k - 0.4f));
        }
        DrawColoredPolygon(p, color);
    }

    /// Znak w miejscu kredy, żeby ostrzeżenie nie wisiało na samym kolorze.
    void DrawSign(Vector2 c)
    {
        bool stare = _stare > 0.4f;
        UiKit.WriteIn(this, UiKit.HandBold, stare ? "!" : "?", c.X - 30f, c.Y + 22f, 60f, stare ? 66 : 50, new Color(stare ? UiKit.RedPen : UiKit.Ink, _idle), HorizontalAlignment.Center);
    }

    /// Piłka odbija się od ziemi i kręci.
    void DrawBall(Vector2 c)
    {
        var ink = new Color(UiKit.Ink, _chalk);
        float t = _frame % 6 / 6f, hop = 4f * t * (1f - t);
        DrawLine(c + new Vector2(-9f - 9f * hop, 27f), c + new Vector2(9f + 9f * hop, 27f), new Color(UiKit.InkSoft, 0.6f * _chalk), 3f, true);
        UiKit.Football(this, c + new Vector2(0f, 8f - 24f * hop), 17f, _frame * 0.35f, ink);
    }

    /// Pieczątka podnosi się i uderza w kartę.
    void DrawStamp(Vector2 c)
    {
        var ink = new Color(UiKit.Ink, _chalk);
        float t = Mathf.Clamp(G.L.Stamp / 0.95f, 0f, 1f), up = 20f * Mathf.Sin(Mathf.Pi * t);
        var card = new[] { c + new Vector2(-25f, 26f), c + new Vector2(25f, 26f), c + new Vector2(21f, 15f), c + new Vector2(-21f, 15f) };
        DrawColoredPolygon(card, new Color(UiKit.PaperWhite, _chalk));
        UiKit.Outline(this, card, ink, 2f);
        var o = c + new Vector2(0f, 17f - up);
        DrawLine(c + new Vector2(-9f, 20f), c + new Vector2(9f, 20f), new Color(UiKit.RedPen, _chalk), 3f, true);
        var foot = new[] { o + new Vector2(-14f, 0f), o + new Vector2(14f, 0f), o + new Vector2(14f, -8f), o + new Vector2(-14f, -8f) };
        var neck = new[] { o + new Vector2(-4f, -8f), o + new Vector2(4f, -8f), o + new Vector2(5f, -20f), o + new Vector2(-5f, -20f) };
        foreach (var (p, col) in new[] { (neck, new Color("c98a4b")), (foot, new Color("8c5a36")) })
        {
            DrawColoredPolygon(p, new Color(col, _chalk));
            UiKit.Outline(this, p, ink, 2f);
        }
        DrawCircle(o + new Vector2(0f, -25f), 8f, new Color(new Color("c9584c"), _chalk));
        DrawArc(o + new Vector2(0f, -25f), 8f, 0f, Mathf.Tau, 18, ink, 2.2f, true);
        if (t > 0.16f) return;
        foreach (float s in new[] { -1f, 1f }) DrawLine(c + new Vector2(s * 20f, 8f), c + new Vector2(s * 28f, 2f), ink, 2.2f, true);
    }

    /// Książki stoją na półce, a jedna właśnie się wsuwa.
    void DrawShelf(Vector2 c)
    {
        var ink = new Color(UiKit.Ink, _chalk);
        DrawLine(c + new Vector2(-28f, 24f), c + new Vector2(28f, 24f), ink, 3.4f, true);
        float push = Mathf.Max(0f, 1f - _frame % 12 / 7f);
        Color[] cover = { new("5fa39a"), new("e0a83c"), new("c9584c"), new("6f86b8") };
        for (int i = 0; i < cover.Length; i++)
        {
            float h = 30f + 5f * (i * 3 % 4), x = -26f + i * 13f;
            float lift = i == 2 ? 22f * push : 0f;
            var p = new[] { c + new Vector2(x, 23f - lift), c + new Vector2(x + 11f, 23f - lift), c + new Vector2(x + 11f, 23f - h - lift), c + new Vector2(x, 23f - h - lift) };
            DrawColoredPolygon(p, new Color(cover[i], _chalk));
            UiKit.Outline(this, p, ink, 2f);
            DrawLine(p[3] + new Vector2(2.5f, 7f), p[2] + new Vector2(-2.5f, 7f), ink, 1.8f, true);
        }
    }

    /// Gada: dymek z kropkami. Przy kolędzie w dymku jest nutka.
    void DrawTalk(Vector2 c, bool carol)
    {
        var ink = new Color(UiKit.Ink, _chalk);
        var o = c + new Vector2(0f, -3f);
        var tail = new[] { o + new Vector2(-14f, 13f), o + new Vector2(-20f, 27f), o + new Vector2(-2f, 17f) };
        DrawColoredPolygon(tail, new Color(UiKit.PaperWhite, _chalk));
        UiKit.Outline(this, tail, ink, 2.2f);
        DrawSetTransform(o, 0f, new Vector2(1f, 0.72f));
        DrawCircle(Vector2.Zero, 27f, new Color(UiKit.PaperWhite, _chalk));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        UiKit.PenEllipse(this, o, 27f, 19.5f, ink, 2.4f, 3);
        if (carol)
        {
            float hop = _frame % 6 < 3 ? 0f : -2f;
            foreach (float x in new[] { -8f, 8f }) { DrawCircle(o + new Vector2(x - 3f, 8f + hop), 4.2f, ink); DrawLine(o + new Vector2(x, 7f + hop), o + new Vector2(x, -9f + hop), ink, 2.4f, true); }
            DrawLine(o + new Vector2(-8f, -9f + hop), o + new Vector2(8f, -9f + hop), ink, 4f, true);
            return;
        }
        for (int i = 0; i < 3; i++) DrawCircle(o + new Vector2((i - 1) * 12f, _frame % 9 / 3 == i ? -3f : 1f), 3.6f, ink);
    }

    void DrawChalk(Vector2 c)
    {
        var ink = new Color(UiKit.Ink, _chalk);
        // gryzmoł, który dopisuje się pod kredą
        int len = 3 + _frame % 6;
        var line = new Vector2[len + 1];
        for (int i = 0; i <= len; i++) line[i] = c + new Vector2(-24f + i * 4.6f, 17f + (i % 2 == 0 ? 4f : -4f));
        DrawPolyline(line, ink, 2.4f, true);
        var tip = line[len] + new Vector2(1f, -2f);
        var dir = new Vector2(0.62f, -0.78f);
        var side = dir.Orthogonal() * 4.6f;
        var stick = new[] { tip - side, tip + dir * 27f - side, tip + dir * 27f + side, tip + side };
        DrawColoredPolygon(stick, new Color(UiKit.PaperWhite, _chalk));
        UiKit.Outline(this, stick, ink, 2.2f);
        for (int i = 0; i < 3; i++)
            DrawCircle(tip + new Vector2(UiKit.Hash(_frame * 3 + i) * 9f, 6f + Mathf.Abs(UiKit.Hash(_frame * 5 + i)) * 7f), 1.4f, new Color(UiKit.InkSoft, _chalk));
    }
}
