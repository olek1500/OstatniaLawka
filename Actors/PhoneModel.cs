using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Obrazek rysowany w 2D i położony na płaskiej siatce: ekran telefonu i arkusz egzaminacyjny.
/// Siatka leży w płaszczyźnie XY, przodem do +Z, góra obrazka to +Y. Rysuje się tylko po Refresh().
public sealed class LivePanel
{
    public readonly MeshInstance3D Face;
    readonly SubViewport _view;
    readonly Control _page;

    /// px: rozmiar obrazka w pikselach, size: rozmiar siatki w metrach. shaded = papier w świetle sali, bez niego obraz świeci sam.
    public LivePanel(Node3D parent, Vector2I px, Vector2 size, bool shaded, Action<CanvasItem> draw, string name)
    {
        _view = new SubViewport
        {
            Name = name + "Obraz", Size = px, Disable3D = true, GuiDisableInput = true,
            Msaa2D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        parent.AddChild(_view);          // najpierw do drzewa, dopiero potem GetTexture()
        var page = new Control { Name = "Strona", Size = new Vector2(px.X, px.Y), MouseFilter = Control.MouseFilterEnum.Ignore };
        page.Draw += () => draw(page);   // sygnał leci w trakcie rysowania, tak jak _Draw
        _view.AddChild(page);
        _page = page;

        var mat = new StandardMaterial3D
        {
            AlbedoTexture = _view.GetTexture(), Roughness = 0.9f,
            ShadingMode = shaded ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,   // tekstura widoku nie ma mipmap
        };
        Face = MeshKit.Add(parent, new QuadMesh { Size = size }, mat, Vector3.Zero, null, name);
        Face.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    /// Przerysowuje obrazek w tej klatce, raz.
    public void Refresh()
    {
        _page.QueueRedraw();
        // Po jednym rysowaniu silnik sam wraca do Disabled, ale właściwość dalej mówi Once, więc przestawiamy ją od nowa.
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
}

/// Telefon z odpowiedziami. Pytań nikt nie zna, więc odpowiedź to sama litera. Lokalnie: ekran patrzy w +Z, góra telefonu w +Y, początek układu w środku obudowy.
public sealed class PhoneModel
{
    public const float W = 0.0745f, H = 0.146f, Thick = 0.0095f;   // razem z etui
    const int Pw = 360, Ph = 736;                                 // ekran w pikselach

    public readonly Node3D Root;
    readonly LivePanel _screen;
    readonly OmniLight3D _light;
    (int at, int load, int dots, int pop, int pending, int focus, bool over) _shown;
    bool _dirty = true;
    float _beat, _knownT;   // _beat: zegar skaczących kropek, w skupieniu biegnie szybciej

    // Co gracz odpisał na poprzednią odpowiedź. Bez liter, żeby nic nie udawało bieżącej.
    static readonly string[] Thanks =
    {
        "dzięki, a jakie było pytanie?", "kocham Cię, Kujon", "skąd wiesz, skoro test jest pusty?", "wierzę na słowo", "szybciej, on patrzy",
        "mama dziękuje", "piszę, piszę", "stawiam drożdżówkę", "jeszcze jedno, błagam",
    };
    static readonly string[] Busy = { "pytań nikt nie widział", "są tylko odpowiedzi", "ale jest prawie pewien" };
    static readonly string[] Rush = { "dym idzie z klawiatury", "palców już nie widać", "myśli za całą grupę" };
    static readonly Color Low = new("ff8a7a"), Glass = new("0c0d10"), Hot = new("d9701e");
    const float RushBeat = 2.4f;

    public PhoneModel(Node3D parent)
    {
        Root = MeshKit.Pivot(parent, Vector3.Zero, "Telefon");
        const float front = 0.0004f + Thick * 0.5f;                // szybka wystaje z etui o włos
        Plate(Root, W, H, 0.0110f, 0f, MeshKit.Mat(new Color("ef6f8f"), 0.6f));
        Plate(Root, 0.0700f, 0.1415f, 0.0095f, 0.0004f, MeshKit.Mat(Glass, 0.25f));
        _screen = new LivePanel(Root, new Vector2I(Pw, Ph), new Vector2(0.0665f, 0.0665f * Ph / Pw), false, Draw, "Ekran");
        _screen.Face.Position = new Vector3(0f, 0f, front + 0.0002f);
        _light = new OmniLight3D
        {
            Name = "BlaskEkranu", LightColor = new Color("dfe8ff"), LightEnergy = 0f, OmniRange = 0.6f, LightSpecular = 0.2f,
            LightVolumetricFogEnergy = 0f, ShadowEnabled = false, Position = new Vector3(0f, 0f, 0.07f),
        };
        Root.AddChild(_light);
        Root.Visible = false;
    }

    /// Płytka o zaokrąglonych rogach: dwa klocki i cztery walce.
    static void Plate(Node3D parent, float w, float h, float r, float z, Material mat)
    {
        MeshKit.Add(parent, new BoxMesh { Size = new Vector3(w - 2f * r, h, Thick) }, mat, new Vector3(0f, 0f, z));
        MeshKit.Add(parent, new BoxMesh { Size = new Vector3(w, h - 2f * r, Thick) }, mat, new Vector3(0f, 0f, z));
        for (int k = 0; k < 4; k++)
        {
            float x = (w * 0.5f - r) * (k % 2 == 0 ? -1f : 1f), y = (h * 0.5f - r) * (k < 2 ? -1f : 1f);
            MeshKit.Add(parent, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = Thick, RadialSegments = 24, Rings = 1 }, mat, new Vector3(x, y, z), new Vector3(90f, 0f, 0f));
        }
    }

    public void Reset()
    {
        _dirty = true;
        _beat = _knownT = 0f;
        _light.LightEnergy = 0f;
        Root.Visible = false;
    }

    /// Co klatkę. Obrazek odświeża tylko wtedy, gdy telefon widać i coś się na nim zmieniło.
    public void Tick(float dt)
    {
        var x = G.X;
        int focus = x.Done ? 0 : Mathf.CeilToInt(x.Focus);
        _beat += dt * (focus > 0 ? RushBeat : 1f);
        _knownT = x.Known && !x.Done ? _knownT + dt : 0f;
        if (!Root.Visible) return;

        float dark = Mathf.Clamp(G.S.Mod.Dark, 0f, 1f), ping = x.Known ? Mathf.Exp(-5f * _knownT) : 0f;
        _light.LightEnergy = Mathf.Lerp(0.022f, 0.060f, dark) * (1f + 0.6f * ping);

        bool wait = !x.Known && !x.Done;
        var now = (x.At, (int)(x.Load * 100f), wait ? (int)(_beat * 14f) % 14 : 0, x.Known ? Mathf.Min(6, (int)(_knownT * 36f)) : 0, x.Pending, focus, G.S.Phase == GamePhase.Caught);
        if (!_dirty && now == _shown) return;
        _shown = now;
        _dirty = false;
        _screen.Refresh();
    }

    // ===================== ekran =====================

    void Draw(CanvasItem ci)
    {
        var x = G.X;
        bool over = G.S.Phase == GamePhase.Caught, rush = x.Focus > 0f && !x.Done && !over;
        ci.DrawRect(new Rect2(0f, 0f, Pw, Ph), UiKit.Paper);
        UiKit.GridLines(ci, new Rect2(0f, 156f, Pw, Ph - 156f), 24f);
        DrawTop(ci, x);

        ci.DrawRect(new Rect2(0f, 104f, Pw, 52f), UiKit.Note);
        string band = over ? "Rozmowa usunięta" : x.Done ? "To już wszystkie" : $"Odpowiedź {x.At + 1} z {ExamState.Count}";
        UiKit.WriteIn(ci, UiKit.PlainBold, band, 16f, 142f, rush ? 238f : 328f, 34, UiKit.Ink, HorizontalAlignment.Center);
        if (rush) DrawFocus(ci, Mathf.CeilToInt(x.Focus));

        if (over) DrawSign(ci, "Kujon opuścił grupę", UiKit.RedPen);
        else if (x.Done) DrawSign(ci, "Oddawaj i uciekaj", UiKit.Ink);
        else
        {
            if (x.At > 0) DrawThanks(ci, Thanks[(x.At - 1) % Thanks.Length]);
            if (x.Known && x.Now != 0) DrawAnswer(ci, x.Now);
            else DrawWaiting(ci, x.Load, rush);
        }

        string field = x.Pending == 0 || over || x.Done ? "Napisz wiadomość" : $"Chowaj telefon i pisz {ExamState.Letter(x.Pending)}";
        Card(ci, new Rect2(16f, 680f, 276f, 42f), UiKit.PaperWhite, UiKit.PaperDark, 2, 21);
        UiKit.WriteIn(ci, UiKit.Plain, field, 34f, 708f, 240f, 20, UiKit.InkSoft);
        ci.DrawCircle(new Vector2(322f, 701f), 21f, UiKit.Cover);
        ci.DrawColoredPolygon(new Vector2[] { new(314f, 691f), new(334f, 701f), new(314f, 711f) }, UiKit.PaperWhite);
        DrawCrack(ci);
        DrawCorners(ci);
    }

    /// Godzina, jedna kreska zasięgu, bateria na wykończeniu i nazwa grupy.
    static void DrawTop(CanvasItem ci, ExamState x)
    {
        ci.DrawRect(new Rect2(0f, 0f, Pw, 34f), UiKit.Cover.Darkened(0.25f));
        ci.DrawRect(new Rect2(0f, 34f, Pw, 70f), UiKit.Cover);
        UiKit.Write(ci, UiKit.PlainBold, $"10:{40 + x.At}", 28f, 25f, 20, UiKit.PaperWhite);
        for (int k = 0; k < 4; k++)
            ci.DrawRect(new Rect2(222f + 8f * k, 20f - 4f * k, 5f, 6f + 4f * k), new Color(UiKit.PaperWhite, k == 0 ? 1f : 0.3f));
        UiKit.WriteIn(ci, UiKit.PlainBold, $"{Mathf.Max(1, 10 - x.At)}%", 256f, 25f, 48f, 20, Low, HorizontalAlignment.Right);
        ci.DrawRect(new Rect2(310f, 10f, 28f, 15f), UiKit.PaperWhite, false, 2f);
        ci.DrawRect(new Rect2(339f, 14f, 3f, 7f), UiKit.PaperWhite);
        ci.DrawRect(new Rect2(313f, 13f, 4f, 9f), Low);

        ci.DrawCircle(new Vector2(40f, 69f), 24f, UiKit.Note);
        UiKit.WriteIn(ci, UiKit.PlainBold, "3", 16f, 79f, 48f, 28, UiKit.Ink, HorizontalAlignment.Center);
        UiKit.WriteIn(ci, UiKit.PlainBold, "Grupa 3, tajne", 76f, 66f, 270f, 26, UiKit.PaperWhite);
        UiKit.Write(ci, UiKit.Plain, "28 osób, nikt nie zna pytań", 76f, 90f, 18, new Color(UiKit.PaperWhite, 0.75f));
    }

    /// Poprzedni dymek: mały, wyszarzony, po stronie gracza.
    static void DrawThanks(CanvasItem ci, string text)
    {
        float w = UiKit.TextWidth(UiKit.Plain, text, 18) + 28f;
        Card(ci, new Rect2(344f - w, 166f, w, 36f), new Color(UiKit.PaperDark, 0.6f), UiKit.PaperDark, 0, 14);
        UiKit.Write(ci, UiKit.Plain, text, 358f - w, 190f, 18, new Color(UiKit.InkSoft, 0.6f));
    }

    /// Ile sekund skupienia zostało po buchu: błyskawica i licznik na pasku z numerem.
    static void DrawFocus(CanvasItem ci, int secs)
    {
        Card(ci, new Rect2(262f, 111f, 86f, 38f), Hot, Hot, 0, 19);
        var at = new Vector2(284f, 130f);
        ci.DrawColoredPolygon(new Vector2[] { at + new Vector2(2f, -14f), at + new Vector2(-9f, 2f), at + new Vector2(-1f, 2f), at + new Vector2(-3f, 14f), at + new Vector2(9f, -3f), at + new Vector2(1f, -3f) }, UiKit.PaperWhite);
        UiKit.WriteIn(ci, UiKit.PlainBold, $"{secs} s", 294f, 138f, 48f, 22, UiKit.PaperWhite, HorizontalAlignment.Center);
    }

    /// rush: gracz jest po buchu, więc odpowiedzi lecą szybciej i widać to po Kujonie.
    void DrawWaiting(CanvasItem ci, float load, bool rush)
    {
        var edge = rush ? Hot : UiKit.Ink;
        Card(ci, new Rect2(16f, 226f, 300f, 150f), UiKit.PaperWhite, edge, 3, 28);
        if (rush)
        {
            UiKit.WriteIn(ci, UiKit.PlainBold, "Kujon pisze", 40f, 268f, 252f, 34, UiKit.Ink);
            UiKit.WriteIn(ci, UiKit.PlainBold, "jak szalony!", 40f, 307f, 252f, 34, Hot);
        }
        else UiKit.WriteIn(ci, UiKit.PlainBold, "Kujon pisze...", 40f, 280f, 252f, 36, UiKit.Ink);
        for (int k = 0; k < 3; k++)
        {
            float hop = Mathf.Max(0f, Mathf.Sin(_beat * Mathf.Tau - 0.9f * k));
            var at = rush ? new Vector2(62f + 40f * k, 350f - 14f * hop) : new Vector2(66f + 48f * k, 334f - 16f * hop);
            ci.DrawCircle(at, rush ? 10f : 13f, UiKit.InkSoft.Lerp(edge, hop));
        }
        Card(ci, new Rect2(24f, 424f, 312f, 34f), UiKit.PaperWhite, edge, 3, 17);
        float w = 300f * Mathf.Clamp(load, 0f, 1f);
        var fill = rush ? Hot : UiKit.GreenPen;
        if (w > 2f) Card(ci, new Rect2(30f, 430f, w, 22f), fill, fill, 0, Mathf.Min(11, (int)(w * 0.5f)));
        var lines = rush ? Rush : Busy;
        UiKit.WriteIn(ci, UiKit.PlainBold, $"{(int)(load * 100f)}%", 24f, 512f, 312f, 40, edge, HorizontalAlignment.Center);
        UiKit.WriteIn(ci, UiKit.Plain, lines[Mathf.Clamp((int)(load * lines.Length), 0, lines.Length - 1)], 24f, 552f, 312f, 24, UiKit.InkSoft, HorizontalAlignment.Center);
    }

    /// Najważniejsza rzecz na egzaminie: litera ma być czytelna w ułamku sekundy, więc zajmuje całą kartę.
    void DrawAnswer(CanvasItem ci, int right)
    {
        var card = new Rect2(16f, 210f, 328f, 458f);
        Card(ci, card, UiKit.PaperWhite, UiKit.Ink, 5, 28);

        // Litera wskakuje z małym przestrzałem. Skala zamiast rozmiaru czcionki, żeby nie wypiekać kolejnych krojów.
        // Karta jest wyższa niż szersza, więc litera też: pionowo rozciągnięta o tall, a w poziomie najwyżej na szerokość karty.
        const int big = 400;
        const float tall = 1.24f;
        float t = Mathf.Clamp(_knownT / 0.16f, 0f, 1f), s = 0.75f + 0.25f * t + 0.18f * Mathf.Sin(Mathf.Pi * t) * t;
        string letter = ExamState.Letter(right);
        float w = UiKit.TextWidth(UiKit.PlainBold, letter, big), wide = Mathf.Min(1f, 296f / w);
        ci.DrawSetTransform(card.GetCenter(), 0f, new Vector2(s * wide, s * tall));
        UiKit.Write(ci, UiKit.PlainBold, letter, -0.5f * w, 0.355f * big, big, UiKit.Ink);
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    static void DrawSign(CanvasItem ci, string text, Color c)
    {
        Card(ci, new Rect2(16f, 214f, 328f, 450f), UiKit.PaperWhite, c, 5, 28);
        DrawBlock(ci, text, new Rect2(32f, 230f, 296f, 418f), 84, c);
    }

    /// Tekst wyśrodkowany w ramce: zawijany, a jak trzeba, to coraz mniejszy.
    static void DrawBlock(CanvasItem ci, string text, Rect2 r, int size, Color c)
    {
        var f = UiKit.PlainBold;
        string[] lines;
        while (true)
        {
            lines = UiKit.Wrap(f, text, r.Size.X, size);
            float wide = 0f;
            foreach (string l in lines) wide = Mathf.Max(wide, UiKit.TextWidth(f, l, size));
            if (size <= UiKit.MinFont || (wide <= r.Size.X && lines.Length * size * 1.2f <= r.Size.Y)) break;
            size -= 2;
        }
        float step = size * 1.2f, y = r.Position.Y + (r.Size.Y - lines.Length * step) * 0.5f + size * 0.95f;
        for (int i = 0; i < lines.Length; i++)
            UiKit.WriteIn(ci, f, lines[i], r.Position.X, y + i * step, r.Size.X, size, c, HorizontalAlignment.Center);
    }

    static readonly Dictionary<(Color, Color, int, int), StyleBoxFlat> Boxes = new();

    static void Card(CanvasItem ci, Rect2 r, Color bg, Color edge, int border, int radius)
    {
        if (!Boxes.TryGetValue((bg, edge, border, radius), out var b))
        {
            b = Boxes[(bg, edge, border, radius)] = new StyleBoxFlat { BgColor = bg, BorderColor = edge };
            b.SetBorderWidthAll(border);
            b.SetCornerRadiusAll(radius);
        }
        ci.DrawStyleBox(b, r);
    }

    static readonly Vector2[][] Crack =
    {
        new Vector2[] { new(350f, 724f), new(318f, 702f), new(286f, 694f), new(246f, 700f) },
        new Vector2[] { new(350f, 724f), new(330f, 690f), new(318f, 660f), new(290f, 632f) },
        new Vector2[] { new(350f, 724f), new(344f, 686f), new(338f, 644f), new(352f, 604f) },
        new Vector2[] { new(350f, 724f), new(322f, 718f), new(280f, 728f) },
        new Vector2[] { new(286f, 694f), new(290f, 664f), new(330f, 690f), new(344f, 686f) },
    };

    /// Pajączek w rogu szybki: jasna rysa z ciemnym cieniem.
    static void DrawCrack(CanvasItem ci)
    {
        ci.DrawSetTransform(new Vector2(1.5f, 1.5f), 0f, Vector2.One);
        foreach (var line in Crack) ci.DrawPolyline(line, new Color(0.08f, 0.09f, 0.16f, 0.45f), 1.6f, true);
        ci.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        foreach (var line in Crack) ci.DrawPolyline(line, new Color(1f, 1f, 1f, 0.9f), 1.6f, true);
    }

    /// Siatka ekranu jest prostokątna, więc rogi zaokrągla kolor szybki.
    static void DrawCorners(CanvasItem ci)
    {
        const float r = 30f;
        const int n = 8;
        for (int k = 0; k < 4; k++)
        {
            float sx = k % 2 == 0 ? 1f : -1f, sy = k < 2 ? 1f : -1f;
            var at = new Vector2(sx > 0f ? 0f : Pw, sy > 0f ? 0f : Ph);
            var p = new Vector2[n + 2];
            p[0] = at;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Pi * 0.5f * i / n;
                p[i + 1] = at + new Vector2(sx * r * (1f - Mathf.Sin(a)), sy * r * (1f - Mathf.Cos(a)));
            }
            ci.DrawColoredPolygon(p, Glass);
        }
    }
}
