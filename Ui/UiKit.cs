using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Zeszytowy język wizualny: kolory, czcionki, style, fabryki kontrolek i kreski "długopisem".
public static class UiKit
{
    // --- kolory ---
    public static readonly Color Paper = new("f8f3e4"), PaperDark = new("dfd4b8"), PaperWhite = new("fffdf6");
    public static readonly Color GridLine = new(0.36f, 0.52f, 0.76f, 0.27f);
    public static readonly Color MarginLine = new(0.80f, 0.22f, 0.18f, 0.55f);
    public static readonly Color Ink = new("1c2b5c"), InkSoft = new("4a5680"), InkFaint = new(0.11f, 0.17f, 0.36f, 0.28f);
    public static readonly Color RedPen = new("c0261b"), RedSoft = new(0.75f, 0.15f, 0.11f, 0.35f);
    public static readonly Color Note = new("f5dd83"), NotePink = new("f3bfad");
    public static readonly Color Marker = new(0.98f, 0.84f, 0.25f, 0.60f);
    public static readonly Color GreenMarker = new(0.52f, 0.86f, 0.42f, 0.60f), RedMarker = new(0.96f, 0.50f, 0.42f, 0.38f), GreenPen = new("2c6e3f");
    public static readonly Color StampInk = new("5a3f96"), Cover = new("2b3d5e"), SmokeInk = new("9aa7bd");
    public const int MinFont = 20;

    // --- czcionki ---
    static readonly string[] HandNames =
        { "Segoe Print", "Ink Free", "Comic Sans MS", "Bradley Hand", "Chalkboard SE", "Noteworthy", "Comic Neue", "Comic Relief" };
    static readonly string[] PlainNames =
        { "Segoe UI", "Arial", "Helvetica Neue", "Noto Sans", "Liberation Sans", "DejaVu Sans", "sans-serif" };

    static Font? _hand, _handBold, _plain, _plainBold;
    public static Font Hand => _hand ??= MakeFont(HandNames, 400);
    public static Font HandBold => _handBold ??= MakeFont(HandNames, 700);
    public static Font Plain => _plain ??= MakeFont(PlainNames, 400);
    public static Font PlainBold => _plainBold ??= MakeFont(PlainNames, 700);

    static SystemFont MakeFont(string[] names, int weight) => new() { FontNames = names, FontWeight = weight };

    // --- motyw i style ---
    static Theme? _theme;
    public static Theme SharedTheme => _theme ??= MakeTheme();

    static Theme MakeTheme()
    {
        var t = new Theme { DefaultFont = Plain, DefaultFontSize = 22 };
        var pad = EmptyBox(16f, 2f);
        foreach (string s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            t.SetStylebox(s, "Button", pad);
        t.SetColor("font_color", "Button", Ink);
        t.SetColor("font_focus_color", "Button", RedPen);
        t.SetColor("font_hover_color", "Button", RedPen);
        t.SetColor("font_pressed_color", "Button", RedPen);
        t.SetColor("font_hover_pressed_color", "Button", RedPen);
        t.SetColor("font_disabled_color", "Button", InkFaint);
        t.SetColor("font_color", "Label", Ink);
        return t;
    }

    public static StyleBoxEmpty EmptyBox(float padX, float padY) => new()
    {
        ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY,
    };

    public static StyleBoxFlat PaperBox(Color bg, float padX, float padY)
    {
        var b = new StyleBoxFlat
        {
            BgColor = bg, BorderColor = PaperDark, ShadowColor = new Color(0f, 0f, 0f, 0.22f), ShadowSize = 4, ShadowOffset = new Vector2(2f, 3f),
            ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY,
        };
        b.SetBorderWidthAll(1);
        b.SetCornerRadiusAll(2);
        return b;
    }

    static StyleBoxFlat? _key, _mouse, _cover, _bubble;

    public static StyleBoxFlat BubbleBox()
    {
        if (_bubble != null) return _bubble;
        _bubble = new StyleBoxFlat { BgColor = PaperWhite, BorderColor = Ink, ShadowColor = new Color(0f, 0f, 0f, 0.22f), ShadowSize = 6, ShadowOffset = new Vector2(3f, 5f) };
        _bubble.SetBorderWidthAll(3);
        _bubble.SetCornerRadiusAll(26);
        return _bubble;
    }

    static StyleBoxFlat KeyBox()
    {
        if (_key != null) return _key;
        _key = new StyleBoxFlat { BgColor = PaperWhite, BorderColor = Ink };
        _key.SetBorderWidthAll(2);
        _key.BorderWidthBottom = 6;
        _key.SetCornerRadiusAll(7);
        return _key;
    }

    static StyleBoxFlat MouseBox()
    {
        if (_mouse != null) return _mouse;
        _mouse = new StyleBoxFlat { BgColor = PaperWhite, BorderColor = Ink };
        _mouse.SetBorderWidthAll(2);
        _mouse.SetCornerRadiusAll(18);
        return _mouse;
    }

    public static StyleBoxFlat CoverBox()
    {
        if (_cover != null) return _cover;
        _cover = new StyleBoxFlat { BgColor = Cover, ShadowColor = new Color(0f, 0f, 0f, 0.35f), ShadowSize = 18, ShadowOffset = new Vector2(6f, 10f) };
        _cover.SetCornerRadiusAll(10);
        return _cover;
    }

    // --- układ ---
    /// Na cały rodzic.
    public static T Full<T>(T c) where T : Control
    {
        c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return c;
    }

    /// Prostokąt w x h zaczepiony w punkcie (ax, ay) rodzica (0..1), przesunięty o (x, y).
    public static T Place<T>(T c, float ax, float ay, float x, float y, float w, float h) where T : Control
    {
        c.AnchorLeft = ax; c.AnchorRight = ax; c.AnchorTop = ay; c.AnchorBottom = ay;
        c.OffsetLeft = x; c.OffsetTop = y; c.OffsetRight = x + w; c.OffsetBottom = y + h;
        c.PivotOffset = new Vector2(w * 0.5f, h * 0.5f);
        return c;
    }

    // --- kontrolki ---
    public static Label Lbl(string text, int size, Color color, Font? font = null)
    {
        var f = font ?? Plain;
        size = Mathf.Max(size, MinFont);
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", f);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        // pisma odręczne mają bardzo różną interlinię, więc wyrównujemy ją do 1.4
        l.AddThemeConstantOverride("line_spacing", Mathf.RoundToInt(size * 1.4f - f.GetHeight(size)));
        return l;
    }

    /// Ustawia tekst i zmniejsza czcionkę tak, by zmieścił się w jednej linii o danej szerokości.
    public static void SetFit(Label l, string text, Font font, int size, float width)
    {
        l.Text = text;
        l.AddThemeFontSizeOverride("font_size", FitSize(font, text, width, size));
    }

    public static InkButton Btn(string text, bool primary, Action onPress, int size = 26)
    {
        var b = new InkButton { Text = text, Primary = primary, Seed = text.Length * 7 + 3 };
        b.AddThemeFontOverride("font", Hand);
        b.AddThemeFontSizeOverride("font_size", size);
        b.CustomMinimumSize = new Vector2(110f, 56f);
        b.Pressed += onPress;
        return b;
    }

    // --- tekst rysowany (tylko wewnątrz _Draw) ---
    public static float TextWidth(Font f, string s, int size) => f.GetStringSize(s, HorizontalAlignment.Left, -1f, size).X;

    public static int FitSize(Font f, string s, float width, int size)
    {
        while (size > MinFont && TextWidth(f, s, size) > width) size--;
        return size;
    }

    public static void Write(CanvasItem ci, Font f, string s, float x, float baseline, int size, Color c)
    {
        if (s.Length > 0) ci.DrawString(f, new Vector2(x, baseline), s, HorizontalAlignment.Left, -1f, size, c);
    }

    /// Tekst w kolumnie [x, x + width]: zmniejszany do MinFont, potem wyrównany.
    public static void WriteIn(CanvasItem ci, Font f, string s, float x, float baseline, float width, int size, Color c,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        if (s.Length == 0) return;
        size = FitSize(f, s, width, size);
        float free = width - TextWidth(f, s, size);
        if (align == HorizontalAlignment.Center) x += free * 0.5f;
        else if (align == HorizontalAlignment.Right) x += free;
        Write(ci, f, s, x, baseline, size, c);
    }

    /// Dzieli tekst na wiersze nie szersze niż width.
    public static string[] Wrap(Font f, string s, float width, int size)
    {
        var lines = new List<string>();
        string cur = "";
        foreach (string word in s.Split(' '))
        {
            string next = cur.Length == 0 ? word : cur + " " + word;
            if (cur.Length > 0 && TextWidth(f, next, size) > width) { lines.Add(cur); cur = word; }
            else cur = next;
        }
        lines.Add(cur);
        return lines.ToArray();
    }

    // --- kreski ---
    /// Powtarzalny szum -1..1.
    public static float Hash(int n)
    {
        float v = Mathf.Sin(n * 12.9898f + 4.137f) * 4375.8547f;
        return (v - Mathf.Floor(v)) * 2f - 1f;
    }

    public static void Pen(CanvasItem ci, Vector2 a, Vector2 b, Color c, float width = 2.4f, int seed = 0, float amp = 1.1f)
    {
        float len = a.DistanceTo(b);
        int n = Mathf.Clamp((int)(len / 24f), 1, 40);
        if (n == 1) { ci.DrawLine(a, b, c, width, true); return; }
        var side = (b - a).Orthogonal() / len;
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++) pts[i] = a.Lerp(b, i / (float)n) + side * (Hash(seed * 31 + i) * amp);
        ci.DrawPolyline(pts, c, width, true);
    }

    /// Prostokąt z czterech kresek, które lekko wychodzą poza rogi.
    public static void PenRect(CanvasItem ci, Rect2 r, Color c, float width = 2.4f, int seed = 0, float over = 3f)
    {
        float x0 = r.Position.X, y0 = r.Position.Y, x1 = r.End.X, y1 = r.End.Y;
        Pen(ci, new Vector2(x0 - over, y0), new Vector2(x1 + over * 0.5f, y0), c, width, seed);
        Pen(ci, new Vector2(x1, y0 - over), new Vector2(x1, y1 + over * 0.5f), c, width, seed + 1);
        Pen(ci, new Vector2(x1 + over, y1), new Vector2(x0 - over * 0.5f, y1), c, width, seed + 2);
        Pen(ci, new Vector2(x0, y1 + over), new Vector2(x0, y0 - over * 0.5f), c, width, seed + 3);
    }

    /// Niedomknięte kółko długopisem, progress 0..1 pozwala je dorysować w animacji.
    public static void PenEllipse(CanvasItem ci, Vector2 center, float rx, float ry, Color c, float width = 3f, int seed = 0, float progress = 1f)
    {
        const int n = 52;
        int last = (int)(n * Mathf.Clamp(progress, 0f, 1f));
        if (last < 2) return;
        var pts = new Vector2[last + 1];
        for (int i = 0; i <= last; i++)
        {
            float t = i / (float)n;
            float a = -2.2f + t * Mathf.Tau * 1.13f;
            float k = 0.95f + 0.10f * t + 0.015f * Mathf.Sin(a * 3f + seed);
            pts[i] = center + new Vector2(Mathf.Cos(a) * rx * k, Mathf.Sin(a) * ry * k);
        }
        ci.DrawPolyline(pts, c, width, true);
    }

    public static void Tick(CanvasItem ci, Vector2 c, float r, Color color, float width = 3.4f)
        => ci.DrawPolyline(new[] { c + new Vector2(-r, -r * 0.1f), c + new Vector2(-r * 0.25f, r * 0.75f), c + new Vector2(r * 1.25f, -r * 1.15f) }, color, width, true);

    public static void Cross(CanvasItem ci, Vector2 c, float r, Color color, float width = 4f)
    {
        Pen(ci, c + new Vector2(-r, -r), c + new Vector2(r, r * 0.9f), color, width, 3);
        Pen(ci, c + new Vector2(r * 0.9f, -r * 1.1f), c + new Vector2(-r * 0.9f, r), color, width, 8);
    }

    /// Kłębek dymu: kółka z jednym wspólnym konturem.
    public static void Puff(CanvasItem ci, Vector2 c, float r, Color fill, Color ink, int seed = 0)
    {
        if (r < 3f) return;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.Tau / 7f + Hash(seed + i) * 0.3f;
                var p = i == 7 ? c : c + new Vector2(Mathf.Cos(a) * r * 0.62f, Mathf.Sin(a) * r * 0.40f);
                float rr = r * (i == 7 ? 0.55f : 0.40f + 0.07f * Hash(seed + i + 20));
                ci.DrawCircle(p, pass == 0 ? rr + 2f : rr, pass == 0 ? ink : fill);
            }
    }

    /// Pociągnięcie zakreślacza pod tekstem o danej linii bazowej.
    public static void Highlight(CanvasItem ci, float x, float baseline, float width, int size, Color c)
        => ci.DrawColoredPolygon(new[] { new Vector2(x - 8f, baseline - size * 0.88f), new Vector2(x + width + 6f, baseline - size * 1.02f),
            new Vector2(x + width + 10f, baseline + size * 0.24f), new Vector2(x - 6f, baseline + size * 0.34f) }, c);

    /// Ukośne kreskowanie przycięte do prostokąta.
    public static void Hatch(CanvasItem ci, Rect2 r, Color c, float step = 7f, float width = 2f)
    {
        float x0 = r.Position.X, y1 = r.End.Y, h = r.Size.Y, x1 = r.End.X;
        if (r.Size.X < 1f || h < 1f) return;
        for (float t = x0 - h + step * 0.5f; t < x1; t += step)
        {
            float a = Mathf.Max(t, x0), b = Mathf.Min(t + h, x1);
            if (b - a > 0.5f) ci.DrawLine(new Vector2(a, y1 - (a - t)), new Vector2(b, y1 - (b - t)), c, width, true);
        }
    }

    public static void Star(CanvasItem ci, Vector2 c, float r, bool filled, Color color, float lineWidth = 2f)
    {
        var p = new Vector2[11];
        for (int i = 0; i < 11; i++)
        {
            float a = -Mathf.Pi * 0.5f + i * Mathf.Pi / 5f, rr = i % 2 == 0 ? r : r * 0.45f;
            p[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
        }
        if (filled) ci.DrawColoredPolygon(p[..10], color);
        ci.DrawPolyline(p, color, lineWidth, true);
    }

    /// Piłka nożna: biała, z łatą na środku i szwami do brzegu.
    public static void Football(CanvasItem ci, Vector2 c, float r, float spin, Color ink)
    {
        ci.DrawCircle(c, r, new Color(PaperWhite, ink.A));
        var patch = new Vector2[5];
        for (int i = 0; i < 5; i++)
        {
            float a = spin + i * Mathf.Tau / 5f;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            patch[i] = c + d * (r * 0.42f);
            ci.DrawLine(patch[i], c + d * r, ink, 2f, true);
            ci.DrawArc(c, r * 0.9f, a - 0.24f, a + 0.24f, 4, ink, r * 0.24f, true);
        }
        ci.DrawColoredPolygon(patch, ink);
        ci.DrawArc(c, r, 0f, Mathf.Tau, 28, ink, 2.4f, true);
    }

    // --- papier ---
    /// Prosta kartka z cieniem, kratką i opcjonalnym czerwonym marginesem (marginX od lewej krawędzi kartki, < 0 = brak).
    public static void Sheet(CanvasItem ci, Rect2 r, Color paper, float grid = 24f, float marginX = -1f, bool shadow = true)
    {
        if (shadow)
            for (int i = 3; i >= 1; i--)
                ci.DrawRect(new Rect2(r.Position + new Vector2(1.6f * i, 2.6f * i), r.Size), new Color(0f, 0f, 0f, 0.09f));
        ci.DrawRect(r, paper);
        if (grid > 0f) GridLines(ci, r, grid);
        if (marginX >= 0f)
            ci.DrawLine(r.Position + new Vector2(marginX, 0f), new Vector2(r.Position.X + marginX, r.End.Y), MarginLine, 2f);
        Outline(ci, new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) }, paper.Darkened(0.14f));
    }

    public static void GridLines(CanvasItem ci, Rect2 r, float step)
    {
        var pts = new List<Vector2>();
        for (float x = r.Position.X + step; x < r.End.X - 1f; x += step) { pts.Add(new Vector2(x, r.Position.Y)); pts.Add(new Vector2(x, r.End.Y)); }
        for (float y = r.Position.Y + step; y < r.End.Y - 1f; y += step) { pts.Add(new Vector2(r.Position.X, y)); pts.Add(new Vector2(r.End.X, y)); }
        if (pts.Count >= 2) ci.DrawMultiline(pts.ToArray(), GridLine, 1f);
    }

    /// Domknięty, wygładzony kontur (chowa ząbki na lekko obróconych kartkach).
    public static void Outline(CanvasItem ci, Vector2[] poly, Color c, float width = 1.6f)
    {
        var p = new Vector2[poly.Length + 1];
        Array.Copy(poly, p, poly.Length);
        p[^1] = poly[0];
        ci.DrawPolyline(p, c, width, true);
    }

    /// Obrys paska papieru wyrwanego z zeszytu: postrzępiona góra i/lub dół.
    public static Vector2[] TornShape(Rect2 r, int seed, float amp, bool top, bool bottom)
    {
        var p = new List<Vector2>();
        int n = Mathf.Max(2, (int)(r.Size.X / 13f));
        for (int i = 0; i <= n; i++)
            if (top || i == 0 || i == n)
                p.Add(new Vector2(r.Position.X + r.Size.X * i / n, r.Position.Y + (top ? Mathf.Abs(Hash(seed + i)) * amp : 0f)));
        for (int i = n; i >= 0; i--)
            if (bottom || i == 0 || i == n)
                p.Add(new Vector2(r.Position.X + r.Size.X * i / n, r.End.Y - (bottom ? Mathf.Abs(Hash(seed + 97 + i)) * amp : 0f)));
        return p.ToArray();
    }

    public static void TornPaper(CanvasItem ci, Vector2[] shape, Color paper)
    {
        ci.DrawSetTransform(new Vector2(3f, 5f), 0f, Vector2.One);
        ci.DrawColoredPolygon(shape, new Color(0f, 0f, 0f, 0.20f));
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        ci.DrawColoredPolygon(shape, paper);
        Outline(ci, shape, paper.Darkened(0.16f));
    }

    /// Kawałek przezroczystej taśmy klejącej.
    public static void Tape(CanvasItem ci, Vector2 center, float w, float h, float rot)
    {
        ci.DrawSetTransform(center, rot, Vector2.One);
        ci.DrawRect(new Rect2(-w * 0.5f, -h * 0.5f, w, h), new Color(0.96f, 0.93f, 0.78f, 0.72f));
        ci.DrawLine(new Vector2(-w * 0.5f, -h * 0.5f), new Vector2(-w * 0.5f, h * 0.5f), new Color(1f, 1f, 1f, 0.6f), 2f, true);
        ci.DrawLine(new Vector2(w * 0.5f, -h * 0.5f), new Vector2(w * 0.5f, h * 0.5f), new Color(1f, 1f, 1f, 0.6f), 2f, true);
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// Część wielokąta wypukłego leżąca poniżej linii y (do napełniania kształtów). Pusta tablica, gdy nic nie zostaje.
    public static Vector2[] ClipBelow(Vector2[] poly, float y)
    {
        var o = new List<Vector2>();
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
            bool ina = a.Y > y, inb = b.Y > y;
            if (ina) o.Add(a);
            if (ina != inb) o.Add(a.Lerp(b, (y - a.Y) / (b.Y - a.Y)));
        }
        return o.Count >= 3 ? o.ToArray() : Array.Empty<Vector2>();
    }

    // --- rysunki sterowania ---
    public static void KeyCap(CanvasItem ci, Rect2 r, string label)
    {
        ci.DrawStyleBox(KeyBox(), r);
        WriteIn(ci, PlainBold, label, r.Position.X + 3f, r.Position.Y + (r.Size.Y - 4f) * 0.5f + 7f, r.Size.X - 6f, 20, Ink, HorizontalAlignment.Center);
    }

    /// Klawisz strzałki; dir -1 = w lewo, 1 = w prawo.
    public static void ArrowCap(CanvasItem ci, Rect2 r, float dir)
    {
        ci.DrawStyleBox(KeyBox(), r);
        var c = r.GetCenter() + new Vector2(0f, -2f);
        ci.DrawLine(c + new Vector2(-9f * dir, 0f), c + new Vector2(9f * dir, 0f), Ink, 3f, true);
        ci.DrawPolyline(new[] { c + new Vector2(2f * dir, -7f), c + new Vector2(9f * dir, 0f), c + new Vector2(2f * dir, 7f) }, Ink, 3f, true);
    }

    /// Myszka z zaznaczonym przyciskiem: 0 = lewy, 1 = prawy.
    public static void MouseCap(CanvasItem ci, Rect2 r, int button)
    {
        ci.DrawStyleBox(MouseBox(), r);
        float mx = r.Position.X + r.Size.X * 0.5f, my = r.Position.Y + r.Size.Y * 0.46f;
        var half = new Rect2(button == 0 ? r.Position.X + 5f : mx + 2f, r.Position.Y + 8f, r.Size.X * 0.5f - 7f, my - r.Position.Y - 10f);
        ci.DrawRect(half, RedPen);
        ci.DrawLine(new Vector2(r.Position.X + 1f, my), new Vector2(r.End.X - 1f, my), Ink, 2f, true);
        ci.DrawLine(new Vector2(mx, r.Position.Y + 1f), new Vector2(mx, my), Ink, 2f, true);
    }
}
