using Godot;

namespace OstatniaLawka;

/// Rysunki towarów ze sklepiku: długopis i kredki, bez tekstur. Mieszczą się w kwadracie 60 x 60 wokół środka.
public static class ItemArt
{
    static readonly Color Barrel = new("f0a63a"), Tin = new("5fa39a"), TinDark = new("2f5f5a"), Copper = new("d9702f"), Glass = new("cfe3ea"), Led = new("7fe0ff"), Cap = new("2a2d38");

    /// Wołać tylko z _Draw. Na końcu przywraca zwykły układ współrzędnych.
    public static void Draw(CanvasItem ci, ItemId id, Vector2 c, float scale = 1f, bool faded = false)
    {
        var ink = faded ? new Color(UiKit.InkSoft, 0.7f) : UiKit.Ink;
        ci.DrawSetTransform(c, 0f, new Vector2(scale, scale));
        switch (id)
        {
            case ItemId.Tube: Tube(ci, ink); break;
            case ItemId.Pellets: Pellets(ci, ink); break;
            case ItemId.Pouches: Pouches(ci, ink); break;
            case ItemId.Coil: Coil(ci, ink); break;
            case ItemId.Filter: Filter(ci, ink); break;
            case ItemId.LedCap: LedCap(ci, ink); break;
        }
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// Książka w locie: nie jest ze sklepiku, ale rysuje ją ten sam długopis.
    public static void Book(CanvasItem ci, Vector2 c, float scale = 1f, bool faded = false)
    {
        var ink = faded ? new Color(UiKit.InkSoft, 0.7f) : UiKit.Ink;
        ci.DrawSetTransform(c, -0.28f, new Vector2(scale, scale));
        var pages = new Vector2[] { new(-15f, 19f), new(18f, 19f), new(18f, 25f), new(-15f, 25f) };
        ci.DrawColoredPolygon(pages, UiKit.PaperWhite);
        UiKit.Outline(ci, pages, ink, 2f);
        var cover = new Vector2[] { new(-18f, -24f), new(18f, -24f), new(18f, 19f), new(-18f, 19f) };
        ci.DrawColoredPolygon(cover, faded ? UiKit.PaperWhite : new Color("c9584c"));
        ci.DrawLine(new Vector2(-12f, -24f), new Vector2(-12f, 19f), ink, 2f, true);
        ci.DrawRect(new Rect2(-5f, -15f, 17f, 11f), UiKit.PaperWhite);
        ci.DrawLine(new Vector2(-1f, -9.5f), new Vector2(8f, -9.5f), ink, 1.8f, true);
        UiKit.Outline(ci, cover, ink, 2.4f);
        foreach (float y in new[] { -14f, -2f, 10f }) ci.DrawLine(new Vector2(-33f - 0.2f * y, y), new Vector2(-24f, y - 1f), ink, 2f, true);
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// Czerwony kubeczek z widocznym poziomem; line = z kreską, do której się nalewa. Też nie ze sklepiku.
    public static void Cup(CanvasItem ci, Vector2 c, float scale, float level, bool line, bool faded)
    {
        var ink = faded ? new Color(UiKit.InkSoft, 0.6f) : UiKit.Ink;
        ci.DrawSetTransform(c, 0f, new Vector2(scale, scale));
        const float top = -25f, bottom = 25f, wide = 19f, slim = 13f;
        static float Half(float y) => Mathf.Lerp(wide, slim, (y - top) / (bottom - top));
        static Vector2[] Belt(float a, float b) => new Vector2[] { new(-Half(a), a), new(Half(a), a), new(Half(b), b), new(-Half(b), b) };
        var body = Belt(top, bottom);
        ci.DrawColoredPolygon(body, faded ? new Color(UiKit.PaperWhite, 0.7f) : new Color("d8483c"));
        if (!faded) ci.DrawColoredPolygon(Belt(top + 4f, bottom - 4f), new Color("e98f83"));
        if (level > 0.01f) ci.DrawColoredPolygon(Belt(Mathf.Lerp(bottom - 4f, top + 4f, Mathf.Clamp(level, 0f, 1f)), bottom - 4f), new Color("d9ecf5"));
        if (line)
        {
            float a = Mathf.Lerp(bottom - 4f, top + 4f, PartyState.LineTo), b = Mathf.Lerp(bottom - 4f, top + 4f, PartyState.LineFrom);
            ci.DrawColoredPolygon(Belt(a, b), new Color(UiKit.GreenPen, faded ? 0.15f : 0.35f));
            ci.DrawLine(new Vector2(-Half(a) - 5f, (a + b) * 0.5f), new Vector2(Half(a) + 5f, (a + b) * 0.5f), faded ? ink : UiKit.GreenPen, 2.4f, true);
        }
        UiKit.Outline(ci, body, ink, 2.4f);
        ci.DrawLine(new Vector2(-wide - 2f, top), new Vector2(wide + 2f, top), ink, 3.6f, true);
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// Termos z „herbatą”, przechylony jak do lania.
    public static void Thermos(CanvasItem ci, Vector2 c, float scale = 1f, bool faded = false)
    {
        var ink = faded ? new Color(UiKit.InkSoft, 0.7f) : UiKit.Ink;
        ci.DrawSetTransform(c, 0.42f, new Vector2(scale, scale));
        var body = new Vector2[] { new(-11f, -13f), new(11f, -13f), new(11f, 26f), new(-11f, 26f) };
        var neck = new Vector2[] { new(-8f, -27f), new(8f, -27f), new(10f, -13f), new(-10f, -13f) };
        ci.DrawColoredPolygon(neck, faded ? UiKit.PaperWhite : new Color("aeb6c4"));
        UiKit.Outline(ci, neck, ink, 2.2f);
        ci.DrawColoredPolygon(body, faded ? UiKit.PaperWhite : new Color("3f7a58"));
        if (!faded) ci.DrawLine(new Vector2(-6f, -9f), new Vector2(-6f, 22f), new Color(1f, 1f, 1f, 0.35f), 3f, true);
        ci.DrawRect(new Rect2(-11f, 1f, 22f, 12f), UiKit.PaperWhite);
        ci.DrawLine(new Vector2(-6f, 7f), new Vector2(6f, 7f), ink, 1.8f, true);
        UiKit.Outline(ci, body, ink, 2.4f);
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    static void Bar(CanvasItem ci, Vector2 a, Vector2 b, float half, Color fill, Color ink)
    {
        var n = (b - a).Normalized().Orthogonal() * half;
        var p = new[] { a + n, b + n, b - n, a - n };
        ci.DrawColoredPolygon(p, fill);
        UiKit.Outline(ci, p, ink, 2.2f);
    }

    /// Kulka z pogniecionego papieru.
    static void Ball(CanvasItem ci, Vector2 c, float r, int seed, Color ink)
    {
        var p = new Vector2[9];
        for (int i = 0; i < p.Length; i++)
        {
            float a = i * Mathf.Tau / p.Length, rr = r * (1f + 0.13f * UiKit.Hash(seed + i));
            p[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
        }
        ci.DrawColoredPolygon(p, UiKit.PaperWhite);
        UiKit.Outline(ci, p, ink, 2f);
        if (r < 6f) return;
        ci.DrawPolyline(new[] { p[1], c + new Vector2(-r * 0.1f, r * 0.15f), p[4] }, ink, 1.5f, true);
        ci.DrawLine(c + new Vector2(-r * 0.1f, r * 0.15f), p[7].Lerp(c, 0.25f), ink, 1.5f, true);
    }

    static void Tube(CanvasItem ci, Color ink)
    {
        Vector2 a = new(-26f, 20f), b = new(10f, -9f);
        Bar(ci, a, b, 6.5f, Barrel, ink);
        Bar(ci, a.Lerp(b, 0.12f), a.Lerp(b, 0.26f), 7.5f, UiKit.PaperWhite, ink);
        ci.DrawLine(a.Lerp(b, 0.4f) + new Vector2(-2f, -3f), a.Lerp(b, 0.85f) + new Vector2(-2f, -3f), new Color(1f, 1f, 1f, 0.7f), 2.4f, true);
        Ball(ci, new Vector2(22f, -19f), 5.5f, 4, ink);
        ci.DrawLine(new Vector2(4f, -22f), new Vector2(12f, -25f), ink, 2f, true);
        ci.DrawLine(new Vector2(19f, -5f), new Vector2(24f, -9f), ink, 2f, true);
    }

    static void Pellets(CanvasItem ci, Color ink)
    {
        Ball(ci, new Vector2(1f, -11f), 11f, 40, ink);
        Ball(ci, new Vector2(-14f, 10f), 12f, 12, ink);
        Ball(ci, new Vector2(12f, 12f), 12.5f, 27, ink);
        Ball(ci, new Vector2(23f, -8f), 5.5f, 61, ink);
    }

    static void Pouches(CanvasItem ci, Color ink)
    {
        // puszka widziana z góry, w środku saszetki
        ci.DrawCircle(Vector2.Zero, 26f, Tin);
        ci.DrawCircle(Vector2.Zero, 20f, TinDark);
        Bar(ci, new Vector2(-13f, -4f), new Vector2(3f, -11f), 5f, UiKit.PaperWhite, ink);
        Bar(ci, new Vector2(-5f, 9f), new Vector2(13f, 1f), 5.5f, UiKit.PaperWhite, ink);
        UiKit.PenEllipse(ci, Vector2.Zero, 26f, 26f, ink, 2.4f, 2);
        ci.DrawArc(Vector2.Zero, 20f, 0f, Mathf.Tau, 28, ink, 1.8f, true);
        ci.DrawArc(Vector2.Zero, 23f, 3.6f, 4.6f, 8, new Color(1f, 1f, 1f, 0.7f), 2.4f, true);
    }

    static void Coil(CanvasItem ci, Color ink)
    {
        var p = new Vector2[56];
        for (int i = 0; i < p.Length; i++)
        {
            float t = i / (p.Length - 1f), a = t * Mathf.Tau * 4.5f + Mathf.Pi * 0.5f;
            p[i] = new Vector2(-17f + 34f * t + 5f * Mathf.Cos(a), 2f + 12f * Mathf.Sin(a));
        }
        ci.DrawLine(p[0], new Vector2(-24f, 25f), ink, 2.4f, true);
        ci.DrawLine(p[^1], new Vector2(24f, -20f), ink, 2.4f, true);
        ci.DrawPolyline(p, ink, 6f, true);
        ci.DrawPolyline(p, Copper, 3f, true);
    }

    static void Filter(CanvasItem ci, Color ink)
    {
        var cone = new[] { new Vector2(-19f, -25f), new Vector2(19f, -25f), new Vector2(3f, 2f), new Vector2(-3f, 2f) };
        var funnel = new[] { new Vector2(-25f, -17f), new Vector2(25f, -17f), new Vector2(5f, 6f), new Vector2(5f, 21f), new Vector2(-5f, 17f), new Vector2(-5f, 6f) };
        ci.DrawColoredPolygon(cone, UiKit.PaperWhite);
        UiKit.Outline(ci, cone, ink, 2f);
        ci.DrawLine(new Vector2(-7f, -25f), new Vector2(-1f, -8f), ink, 1.5f, true);
        ci.DrawLine(new Vector2(8f, -25f), new Vector2(2f, -8f), ink, 1.5f, true);
        ci.DrawColoredPolygon(funnel, new Color(Glass, 0.85f));
        UiKit.Outline(ci, funnel, ink, 2.2f);
        ci.DrawCircle(new Vector2(1f, 27f), 2.6f, ink);
    }

    static void LedCap(CanvasItem ci, Color ink)
    {
        // dioda ze światłem po bokach i zatyczka tuż nad nią
        var dome = new Vector2[13];
        for (int i = 0; i < dome.Length; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / (dome.Length - 1f);
            dome[i] = new Vector2(Mathf.Cos(a) * 10f, 13f + Mathf.Sin(a) * 12f);
        }
        ci.DrawColoredPolygon(dome, Led);
        UiKit.Outline(ci, dome, ink, 2f);
        Bar(ci, new Vector2(-22f, 18f), new Vector2(22f, 18f), 5f, UiKit.PaperDark, ink);
        foreach (float d in new[] { -1f, 1f })
        {
            ci.DrawLine(new Vector2(15f * d, 7f), new Vector2(24f * d, 4f), ink, 2f, true);
            ci.DrawLine(new Vector2(13f * d, 1f), new Vector2(20f * d, -5f), ink, 2f, true);
        }
        var cap = new[] { new Vector2(-13f, -8f), new Vector2(-13f, -20f), new Vector2(-8f, -26f), new Vector2(8f, -26f), new Vector2(13f, -20f), new Vector2(13f, -8f) };
        ci.DrawColoredPolygon(cap, Cap);
        UiKit.Outline(ci, cap, ink, 2.2f);
        ci.DrawLine(new Vector2(-7f, -20f), new Vector2(-7f, -12f), new Color(1f, 1f, 1f, 0.45f), 2.4f, true);
    }
}
