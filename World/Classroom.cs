using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Sala: bryła, meble, tablica z pisanym tekstem, zegar, światło, widok za oknem i okno gracza.
/// Zdarzenia losowe (prąd, slajdy, czajnik, czujnik, drzwi, gołąb, głośnik) są w Classroom.Events.cs.
public partial class Classroom : Node3D, IModule
{
    const float Wall = 0.25f, LamperiaY = 1.35f, StripeY = 1.4f;
    const float FrameX = -4.1f, FrameT = 0.06f;
    static readonly Color WindowPaint = new("f1ecdf");

    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static float WinW(int i) => i == Layout.WindowZ.Length - 1 ? 1.3f : 1.7f;

    // Pora dnia na poziom (0 = wczesne popołudnie, 4 = prawie zmierzch). Do strojenia tylko tutaj.
    static readonly float[] SunY = { -0.42f, -0.38f, -0.33f, -0.26f, -0.18f };
    static readonly Color[] SunCol = { new("ffe9c8"), new("ffe0b0"), new("ffd193"), new("ffb871"), new("ff9358") };
    static readonly float[] SunE = { 2.3f, 2.3f, 2.2f, 1.8f, 1.0f };
    static readonly float[] SunFog = { 3.2f, 3.4f, 3.8f, 4.4f, 5.0f };
    static readonly Color[] SkyTop = { new("7fa8cc"), new("7a9fc6"), new("6c8cb8"), new("54689a"), new("2b3860") };
    static readonly Color[] SkyHor = { new("e4e4dc"), new("eeddc2"), new("f1cda0"), new("eeac7a"), new("bd7768") };
    static readonly Color[] Ambient = { new("e6e4df"), new("e8e2d6"), new("e8ddcc"), new("ddd3cc"), new("c9c8d6") };
    static readonly float[] AmbientE = { 0.46f, 0.45f, 0.43f, 0.40f, 0.36f };
    static readonly float[] Lamps = { 0.75f, 0.8f, 0.88f, 1.02f, 1.25f };       // mnożnik świateł dopełniających
    static readonly float[] TubeGlow = { 0.9f, 1.0f, 1.2f, 1.7f, 2.4f };       // emisja świetlówek
    static readonly float[] LitWindows = { 0.12f, 0.2f, 0.4f, 0.75f, 1f };

    readonly System.Random _vis = new(77);
    Node3D _lesson = null!, _desks = null!, _front = null!;    // tablica; ławki po lewej i na środku; ławki po prawej z biurkiem
    int _lvl;
    float _time;

    public void Build()
    {
        var b = new ClassroomProps.Batch();
        var l = new ClassroomProps.Batch();                    // to, co znika, gdy lekcja jest w czytelni
        var d = new ClassroomProps.Batch();                    // ławki: na Wigilii wszystkie są złączone w jeden stół (PartyRoom)
        var f = new ClassroomProps.Batch();
        _lesson = MeshKit.Pivot(this, Vector3.Zero, "Lekcja");
        _desks = MeshKit.Pivot(this, Vector3.Zero, "Lawki");
        _front = MeshKit.Pivot(this, Vector3.Zero, "LawkiPrawe");
        BuildLight();
        BuildShell(b);
        BuildWindows(b);
        BuildFurniture(d, f);
        BuildBoard(l);
        BuildClock(b);
        BuildEvents(l);
        b.Flush(this);
        l.Flush(_lesson);
        d.Flush(_desks);
        f.Flush(_front);
        BuildOutside();
        Bus.WindowRequested += OnWindowRequested;
        Bus.SensorAlarm += OnSensorAlarm;
        ResetForLevel(G.Level);
    }

    public override void _ExitTree()
    {
        Bus.WindowRequested -= OnWindowRequested;
        Bus.SensorAlarm -= OnSensorAlarm;
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        _lvl = Mathf.Clamp(cfg.Set, 0, SunY.Length - 1);
        if (_snowfall != null) _snowfall.Visible = true;
        _lesson.Visible = cfg.Where != Place.Library;
        _desks.Visible = cfg.Where != Place.Party;
        _front.Visible = cfg.Where is not (Place.Library or Place.Party);
        ResetEvents(cfg);
        ResetWindow();
        SetupBoardText(cfg);
        _tick = int.MinValue;
        ApplyDaytime();
        TickClock(0f);
        Pose();
    }

    public void Tick(float dt)
    {
        _time += dt;
        TickEvents(dt);
        TickWindow(dt);
        TickBoard();
        TickClock(dt);
        TickLamps(dt);
        QueuePose();
    }

    // ================= bryła =================

    void BuildShell(ClassroomProps.Batch b)
    {
        const float hw = Layout.HalfW, hl = Layout.HalfL, h = Layout.Height;

        var floor = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(2f * hw, 2f * hl) },
            MaterialOverride = ClassroomProps.ParquetMaterial(2f * hw, 2f * hl),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Name = "Podloga",
        };
        AddChild(floor);

        b.At(Vector3.Zero);
        b.Slab(-hw - Wall, hw + Wall, h, h + 0.2f, -hl - Wall, hl + Wall, Palette.Ceiling);
        Band(b, -hw - Wall, hw + Wall, -hl - Wall, -hl);
        Band(b, -hw - Wall, hw + Wall, hl, hl + Wall);
        const float dz = -4f, dhw = 0.56f;      // drzwi
        const float dw = ClassroomProps.DoorHalf;
        Band(b, hw, hw + Wall, -hl, dz - dw);
        Band(b, hw, hw + Wall, dz + dw, hl);
        b.Slab(hw, hw + Wall, ClassroomProps.DoorTop, h, dz - dw, dz + dw, Palette.WallUpper);

        // ściana okienna: filary między otworami oraz pasy pod i nad oknami
        float z = -hl;
        for (int i = 0; i <= Layout.WindowZ.Length; i++)
        {
            bool last = i == Layout.WindowZ.Length;
            float z0 = last ? hl : Layout.WindowZ[i] - WinW(i) * 0.5f;
            if (z0 > z + 0.001f) Band(b, -hw - Wall, -hw, z, z0);
            if (last) break;
            z = Layout.WindowZ[i] + WinW(i) * 0.5f;
            b.Slab(-hw - Wall, -hw, 0f, Layout.WindowSillY, z0, z, Palette.WallLower);
            b.Slab(-hw - Wall, -hw, Layout.WindowTopY, h, z0, z, Palette.WallUpper);
        }

        // listwy przypodłogowe i przysufitowe
        var lath = Palette.WoodDark;
        b.Slab(-hw, hw, 0f, 0.09f, -hl, -hl + 0.02f, lath, false);
        b.Slab(-hw, hw, 0f, 0.09f, hl - 0.02f, hl, lath, false);
        b.Slab(-hw, -hw + 0.02f, 0f, 0.09f, -hl, hl, lath, false);
        b.Slab(hw - 0.02f, hw, 0f, 0.09f, -hl, dz - dhw, lath, false);
        b.Slab(hw - 0.02f, hw, 0f, 0.09f, dz + dhw, hl, lath, false);
        b.Slab(-hw, hw, h - 0.05f, h, -hl, -hl + 0.03f, WindowPaint, false);
        b.Slab(-hw, hw, h - 0.05f, h, hl - 0.03f, hl, WindowPaint, false);
        b.Slab(-hw, -hw + 0.03f, h - 0.05f, h, -hl, hl, WindowPaint, false);
        b.Slab(hw - 0.03f, hw, h - 0.05f, h, -hl, hl, WindowPaint, false);

        _doorLeaf = ClassroomProps.Door(b, this, dz, _exitMat);
        ClassroomProps.Corridor(b, _hallMats[0], _hallMats[1], _hallMats[2], _hallMats[3]);
        ClassroomProps.NoSmokingSign(b, V(3.05f, 1.95f, -hl + 0.001f));
        ClassroomProps.BackWall(b, this);
        BuildLamps(b);
    }

    /// Pełna ściana: lamperia, pasek, góra.
    static void Band(ClassroomProps.Batch b, float x0, float x1, float z0, float z1)
    {
        b.Slab(x0, x1, 0f, LamperiaY, z0, z1, Palette.WallLower);
        b.Slab(x0, x1, LamperiaY, StripeY, z0, z1, Palette.WallStripe);
        b.Slab(x0, x1, StripeY, Layout.Height, z0, z1, Palette.WallUpper);
    }

    // Lampy numerowane rzędami: 0..2 przy oknach (przód, środek, tył), 3..5 przy drzwiach.
    const int LampCount = 6, BadLamp = 4;
    readonly StandardMaterial3D[] _tubeMats = new StandardMaterial3D[LampCount];
    readonly float[] _lamp = new float[LampCount];   // 0..1, ile lampa teraz świeci
    float _flickT;
    bool _flickOff;

    void BuildLamps(ClassroomProps.Batch b)
    {
        const float y = Layout.Height - 0.13f;
        int j = 0;
        for (int ix = -1; ix <= 1; ix += 2)
            for (int iz = -1; iz <= 1; iz++)
            {
                float x = ix * 1.9f, z = iz * 3f;
                b.At(Vector3.Zero);
                b.Box(V(0.26f, 0.045f, 1.36f), WindowPaint, V(x, y, z), default, false);
                b.Box(V(0.24f, 0.05f, 0.03f), Palette.MetalLight, V(x, y - 0.035f, z - 0.66f), default, false);
                b.Box(V(0.24f, 0.05f, 0.03f), Palette.MetalLight, V(x, y - 0.035f, z + 0.66f), default, false);
                b.Tube(V(x, y, z - 0.45f), V(x, Layout.Height, z - 0.45f), 0.008f, Palette.MetalLight, false);
                b.Tube(V(x, y, z + 0.45f), V(x, Layout.Height, z + 0.45f), 0.008f, Palette.MetalLight, false);
                var m = _tubeMats[j++] = MeshKit.NewMat(new Color("fff6e2"), 0.6f, 0f, 1f);
                b.Tube(b.TubeM, V(x - 0.06f, y - 0.04f, z - 0.645f), V(x - 0.06f, y - 0.04f, z + 0.645f), 0.017f, m, false);
                b.Tube(b.TubeM, V(x + 0.06f, y - 0.04f, z - 0.645f), V(x + 0.06f, y - 0.04f, z + 0.645f), 0.017f, m, false);
            }
    }

    /// Ile prądu dostaje każda lampa: awaria, wyłącznik przy slajdach, przygasanie. Na późnych poziomach jedna czasem mruga.
    void TickLamps(float dt)
    {
        if (_lvl >= 3)
        {
            _flickT -= dt;
            if (_flickT <= 0f)
            {
                _flickOff = !_flickOff;
                float r = (float)_vis.NextDouble();
                _flickT = _flickOff ? 0.03f + 0.07f * r : (_vis.NextDouble() < 0.45 ? 0.05f + 0.1f * r : 2.5f + 5f * r);
            }
        }
        float all = (1f - 0.98f * _dim) * (1f - 0.22f * _sens) * (1f - 0.1f * _spk * Mathf.Abs(Mathf.Sin(_time * 9f)));
        float omen = WarnOf("prad");                // przed awarią światło się krztusi
        float k = 1f - Mathf.Exp(-50f * dt);
        for (int j = 0; j < LampCount; j++)
        {
            float want = LampPower(j) * all;
            if (omen > 0f && Spark(j, _time, 13f) > 0.92f - 0.35f * omen) want *= 0.3f;
            _lamp[j] = Mathf.Lerp(_lamp[j], want, k);
        }
    }

    // ================= meble =================

    /// Ławki po lewej i na środku stoją też w czytelni (d), reszta tylko na lekcji (f).
    void BuildFurniture(ClassroomProps.Batch d, ClassroomProps.Batch f)
    {
        var r = new System.Random(21);
        var top = ClassroomProps.DeskTopMaterial();
        for (int c = 0; c < Layout.DeskX.Length; c++)
            for (int k = 0; k < Layout.DeskZ.Length; k++)
            {
                float x = Layout.DeskX[c], z = Layout.DeskZ[k];
                bool mine = c == Layout.PlayerCol && k == Layout.PlayerRow;
                var to = c == 2 || (c, k) == (0, 0) ? f : d;
                ClassroomProps.Desk(to, x, z, top, !mine && r.Next(2) == 0, !mine);
                float yaw = mine ? 0f : -5f + 10f * (float)r.NextDouble();
                ClassroomProps.Chair(to, V(x, 0f, z + Layout.SeatBehindDesk), yaw);
                if (mine) ClassroomProps.PlayerDeskDetails(d, _desks);
                else ClassroomProps.DeskClutter(to, x, z, !((c, k) is (0, 0) or (1, 0) or (2, 3)), r);
            }
        ClassroomProps.TeacherDesk(f, top);
        ClassroomProps.Chair(f, V(Layout.TeacherDesk.X + 0.2f, 0f, Layout.TeacherDesk.Z - 0.47f), 172f); // poza zasięgiem skrzydła drzwi
    }

    // ================= tablica =================

    const int ChalkFs = 48;             // piksele czcionki; rozmiar w metrach ustala PixelSize
    const float TextX = -1.6f;          // lewy brzeg tekstu względem środka tablicy
    const float TextMaxW = 3.6f;

    Node3D _board = null!;
    Font _chalk = null!;
    Label3D _title = null!, _keep = null!;
    MeshInstance3D _underline = null!;
    readonly List<Label3D> _lines = new();
    readonly TextLine _probe = new();
    string[] _text = System.Array.Empty<string>();
    float[][] _advance = System.Array.Empty<float[]>();   // szerokość podciągu [linia][liczba znaków] w metrach
    float[][] _ascent = System.Array.Empty<float[]>();    // wysokość nad linią bazową, żeby napis nie skakał
    Vector2[] _base = System.Array.Empty<Vector2>();
    float[] _tilt = System.Array.Empty<float>();
    int[] _cut = System.Array.Empty<int>();
    int _total, _shown = -1;

    void BuildBoard(ClassroomProps.Batch b)
    {
        var size = Layout.BoardSize;
        _board = MeshKit.Pivot(_lesson, Layout.BoardCenter, "Tablica");
        MeshKit.Add(_board, new QuadMesh { Size = size }, ClassroomProps.BoardMaterial(), Vector3.Zero);

        const float f = 0.07f, d = 0.075f;
        float hx = size.X * 0.5f, hy = size.Y * 0.5f;
        b.At(Layout.BoardCenter);
        b.Box(V(size.X, size.Y, 0.04f), Palette.Board, V(0f, 0f, -0.022f));
        b.Box(V(size.X + 2f * f, f, d), Palette.BoardFrame, V(0f, hy + f * 0.5f, -0.012f));
        b.Box(V(size.X + 2f * f, f, d), Palette.BoardFrame, V(0f, -hy - f * 0.5f, -0.012f));
        b.Box(V(f, size.Y, d), Palette.BoardFrame, V(-hx - f * 0.5f, 0f, -0.012f));
        b.Box(V(f, size.Y, d), Palette.BoardFrame, V(hx + f * 0.5f, 0f, -0.012f));

        // półka, kreda, gąbka
        float sy = -hy - 0.055f;
        b.Box(V(size.X, 0.02f, 0.1f), Palette.BoardFrame, V(0f, sy, 0.06f));
        b.Box(V(size.X, 0.025f, 0.012f), Palette.WoodDark, V(0f, sy + 0.008f, 0.112f));
        Color[] chalks = { Palette.Chalk, Palette.Chalk, new("f0d874"), new("e79a9a"), Palette.Chalk };
        for (int i = 0; i < chalks.Length; i++)
        {
            float cx = -0.6f + i * 0.21f, len = 0.075f - (i % 3) * 0.018f;
            b.Tube(V(cx, sy + 0.019f, 0.06f + (i % 2) * 0.02f), V(cx + len, sy + 0.019f, 0.066f), 0.0085f, chalks[i], false);
        }
        b.Box(V(0.17f, 0.05f, 0.08f), new Color("d9b45c"), V(1.25f, sy + 0.037f, 0.06f), V(0f, 9f, 0f));
        b.Box(V(0.172f, 0.014f, 0.082f), new Color("e9e6da"), V(1.25f, sy + 0.017f, 0.06f), V(0f, 9f, 0f));

        _chalk = new SystemFont
        {
            FontNames = new[] { "Segoe Print", "Chalkboard SE", "Comic Sans MS", "Comic Neue", "Purisa" },
            GenerateMipmaps = true,
        };
        _title = ChalkLabel(new Color(Palette.Chalk, 0.85f));
        _title.PixelSize = 0.165f / ChalkFs;
        _title.Position = V(TextX, 0.545f, 0.006f);
        _title.VerticalAlignment = VerticalAlignment.Center;
        _underline = MeshKit.Add(_board, new BoxMesh { Size = Vector3.One }, MeshKit.Mat(Palette.Chalk, 1f), V(0f, 0.43f, 0.002f));
        _underline.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        // stały napis w rogu, którego nikt nie odważył się zetrzeć
        var keep = _keep = ChalkLabel(new Color(Palette.Chalk, 0.55f));
        keep.Text = "NIE ŚCIERAĆ!";
        keep.PixelSize = 0.085f / ChalkFs;
        keep.HorizontalAlignment = HorizontalAlignment.Right;
        keep.VerticalAlignment = VerticalAlignment.Center;
        keep.Position = V(hx - 0.1f, -hy + 0.1f, 0.006f);
        keep.RotationDegrees = V(0f, 0f, 3f);
    }

    Label3D ChalkLabel(Color c)
    {
        var l = new Label3D
        {
            Font = _chalk,
            FontSize = ChalkFs,
            Modulate = c,
            OutlineSize = 4,                                   // miękka obwódka pogrubia kredę z daleka
            OutlineModulate = new Color(Palette.Chalk, 0.28f),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        _board.AddChild(l);
        return l;
    }

    void SetupBoardText(LevelConfig cfg)
    {
        _title.Text = cfg.Subject;
        _probe.Clear();
        _probe.AddString(cfg.Subject, _chalk, ChalkFs);
        float tw = _probe.GetLineWidth() * _title.PixelSize;
        _underline.Scale = V(tw + 0.08f, 0.008f, 0.002f);
        _underline.Position = V(TextX + tw * 0.5f, 0.435f, 0.002f);
        _underline.RotationDegrees = V(0f, 0f, 0.5f);

        _text = cfg.Board;
        int n = _text.Length;
        while (_lines.Count < n) _lines.Add(ChalkLabel(new Color(Palette.Chalk, 0.96f)));
        for (int i = 0; i < _lines.Count; i++) { _lines[i].Text = ""; _lines[i].Visible = i < n; }

        _advance = new float[n][];
        _ascent = new float[n][];
        _base = new Vector2[n];
        _tilt = new float[n];
        _cut = new int[n];
        _chalkLit = -1f;                                       // nowe napisy też muszą dostać jasność
        _total = 0;
        _shown = -1;
        float step = 0.94f / Mathf.Max(n, 4);
        for (int i = 0; i < n; i++)
        {
            string s = _text[i];
            _total += s.Length;
            var w = new float[s.Length + 1];
            var a = new float[s.Length + 1];
            for (int k = 1; k <= s.Length; k++)
            {
                _probe.Clear();
                _probe.AddString(s.Substring(0, k), _chalk, ChalkFs);
                w[k] = _probe.GetLineWidth();
                a[k] = _probe.GetLineAscent();
            }
            float px = step * 1.02f / ChalkFs;
            if (w[s.Length] * px > TextMaxW) px = TextMaxW / w[s.Length];
            for (int k = 0; k <= s.Length; k++) { w[k] *= px; a[k] *= px; }
            _advance[i] = w;
            _ascent[i] = a;
            _tilt[i] = Mathf.DegToRad((((i * 37 + cfg.Set * 11) % 7) - 3) * 0.2f);
            _base[i] = new Vector2(TextX + (((i * 53 + cfg.Set * 7) % 5) - 2) * 0.018f, 0.2f - i * step);
            _cut[i] = -1;
            _lines[i].PixelSize = px;
            _lines[i].Rotation = V(0f, 0f, _tilt[i]);
        }
    }

    float _chalkLit = -1f;

    /// Napisy nie korzystają ze świateł, więc przygasza się je razem z salą.
    void SetChalkLight(float v)
    {
        if (Mathf.Abs(v - _chalkLit) < 0.015f) return;
        _chalkLit = v;
        Dim(_title, v);
        Dim(_keep, v);
        foreach (var l in _lines) Dim(l, v);
    }

    static void Dim(Label3D l, float v)
    {
        var c = Palette.Chalk;
        l.Modulate = new Color(c.R * v, c.G * v, c.B * v, l.Modulate.A);
        l.OutlineModulate = new Color(c.R * v, c.G * v, c.B * v, l.OutlineModulate.A);
    }

    void TickBoard()
    {
        int shown = Mathf.Clamp(Mathf.FloorToInt(G.S.BoardProgress * _total + 0.001f), 0, _total);
        if (shown == _shown) return;
        _shown = shown;
        int rest = shown;
        for (int i = 0; i < _text.Length; i++)
        {
            int c = Mathf.Min(rest, _text[i].Length);
            rest -= c;
            if (c == _cut[i]) continue;
            _cut[i] = c;
            _lines[i].Text = _text[i].Substring(0, c);
            float up = _ascent[i][c];
            _lines[i].Position = V(_base[i].X - up * Mathf.Sin(_tilt[i]), _base[i].Y + up * Mathf.Cos(_tilt[i]), 0.006f);
        }
    }

    /// Punkt (świat), w którym powstaje kolejna litera. Kreska chodzi w górę i w dół w rytm liter.
    public Vector3 ChalkTip()
    {
        if (_slide > 0.35f) return SlidePointer();             // przy slajdach pokazuje na ekran, nie pisze po nim
        if (_total == 0) return Layout.BoardCenter;
        float p = Mathf.Clamp(G.S.BoardProgress, 0f, 1f) * _total;
        int i = 0;
        while (i < _text.Length - 1 && p >= _text[i].Length) p -= _text[i++].Length;
        int len = _text[i].Length;
        int k = Mathf.Clamp(Mathf.FloorToInt(p), 0, len);
        float fr = k < len ? p - k : 0f;
        float x = Mathf.Lerp(_advance[i][k], _advance[i][Mathf.Min(k + 1, len)], fr);
        float y = 0.075f + 0.045f * Mathf.Sin(fr * Mathf.Tau);
        float c = Mathf.Cos(_tilt[i]), s = Mathf.Sin(_tilt[i]);
        return _board.ToGlobal(V(_base[i].X + x * c - y * s, _base[i].Y + x * s + y * c, 0.008f));
    }

    // ================= zegar =================

    Node3D _hourHand = null!, _minHand = null!, _secHand = null!;
    int _tick;
    float _tickT;

    void BuildClock(ClassroomProps.Batch b)
    {
        var pos = V(0f, 2.74f, -Layout.HalfL);
        b.At(pos);
        b.Round(V(0.62f, 0.06f, 0.62f), Palette.WoodDark, V(0f, 0f, 0.03f), V(90f, 0f, 0f));
        b.Round(V(0.55f, 0.064f, 0.55f), new Color("fbf8ee"), V(0f, 0f, 0.032f), V(90f, 0f, 0f), false);
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12f;
            bool big = i % 3 == 0;
            float len = big ? 0.06f : 0.032f, rad = 0.255f - len * 0.5f;
            b.Box(V(big ? 0.02f : 0.011f, len, 0.003f), i == 0 ? Palette.Red : Palette.Ink,
                V(Mathf.Sin(a) * rad, Mathf.Cos(a) * rad, 0.065f), V(0f, 0f, -Mathf.RadToDeg(a)), false);
        }
        b.Round(V(0.04f, 0.01f, 0.04f), Palette.Red, V(0f, 0f, 0.084f), V(90f, 0f, 0f), false);

        var root = MeshKit.Pivot(this, pos, "Zegar");
        _hourHand = Hand(root, 0.028f, 0.135f, 0.068f, Palette.Ink);
        _minHand = Hand(root, 0.02f, 0.215f, 0.073f, Palette.Ink);
        _secHand = Hand(root, 0.008f, 0.235f, 0.078f, Palette.Red);
    }

    static Node3D Hand(Node3D root, float w, float len, float z, Color c)
    {
        var p = MeshKit.Pivot(root, new Vector3(0f, 0f, z));
        var m = MeshKit.Box(p, new Vector3(w, len + 0.04f, 0.004f), c, new Vector3(0f, len * 0.5f - 0.02f, 0f));
        m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return p;
    }

    /// Lekcja to umowne 45 minut: wskazówka rusza z kwadransa i dochodzi do 12 na dzwonek.
    void TickClock(float dt)
    {
        var s = G.S;
        bool idle = s.Phase is GamePhase.Menu or GamePhase.Shop or GamePhase.Intro;
        float left = (s.Phase is GamePhase.Menu or GamePhase.Shop) ? 0.45f : Mathf.Clamp(s.TimeLeft / Mathf.Max(G.Level.Duration, 1f), 0f, 1f);
        _minHand.RotationDegrees = new Vector3(0f, 0f, 270f * left);
        _hourHand.RotationDegrees = new Vector3(0f, 0f, -30f * (12 + _lvl - 0.75f * left));

        int sec = idle ? -Mathf.FloorToInt(_time) : Mathf.CeilToInt(s.TimeLeft);
        _tickT += dt;
        if (sec != _tick) { _tick = sec; _tickT = 0f; }
        // skok o jedną kreskę z krótkim odbiciem
        float kick = 6f * Mathf.Exp(-26f * _tickT) * Mathf.Cos(60f * _tickT);
        _secHand.RotationDegrees = new Vector3(0f, 0f, (sec % 60) * 6f + kick);
    }

    // ================= okna =================

    enum WinState { Shut, Open, Slam }
    const float OpenFor = 10f, SlamTime = 0.16f, OpenAngle = 38f, JamCooldown = 18f;

    WinState _win = WinState.Shut;
    float _winT, _angle, _slamFrom, _sinceShut = 99f, _sinceJam = 99f, _wind, _windPhase;
    Node3D _sash = null!, _handle = null!;
    ShaderMaterial _curtainMat = null!, _curtainRest = null!;
    MeshInstance3D _myCurtain = null!;
    StandardMaterial3D _glass = null!;
    const float CurtainTop = 2.92f, CurtainH = 1.95f, CurtainZ = 3.08f;
    GpuParticles3D _gust = null!;
    static readonly StringName PWind = "wind", PPhase = "phase", PTint = "tint";

    const string CurtainShader = @"
shader_type spatial;
render_mode cull_disabled;
uniform vec3 tint : source_color = vec3(0.78, 0.64, 0.35);
uniform float height = 1.95;
uniform float wind = 0.0;
uniform float phase = 0.0;

// lag: każda zasłona faluje w swoim czasie
float fold(float x, float down, float lag) {
	float z = sin(x * 78.0 + sin(down * 2.2) * 0.6) * (0.016 + 0.012 * down);
	float flap = 0.24 + 0.09 * sin(phase * 2.3 + lag - down * 4.0 + x * 5.0) + 0.035 * sin(phase * 5.1 + 2.0 * lag - down * 9.0);
	return z + wind * down * down * flap;
}

void vertex() {
	float e = 0.004;
	float lag = MODEL_MATRIX[3].z * 1.9;
	float z0 = fold(VERTEX.x, UV.y, lag);
	float zx = fold(VERTEX.x + e, UV.y, lag);
	float zd = fold(VERTEX.x, UV.y + e, lag);
	VERTEX.z += z0;
	NORMAL = normalize(vec3(-(zx - z0) / e, (zd - z0) / (e * height), 1.0));
}

void fragment() {
	ALBEDO = tint;
	ROUGHNESS = 0.95;
	SPECULAR = 0.1;
	BACKLIGHT = tint * 0.3;
}
";

    void BuildWindows(ClassroomProps.Batch b)
    {
        float y0 = Layout.WindowSillY, y1 = Layout.WindowTopY;
        var glass = _glass = MeshKit.NewMat(new Color(0.8f, 0.9f, 1f, 0.07f), 0.08f);
        var rib = ClassroomProps.RadiatorRib();
        int mine = Layout.WindowZ.Length - 1;

        for (int i = 0; i <= mine; i++)
        {
            float c = Layout.WindowZ[i], w = WinW(i), z0 = c - w * 0.5f, z1 = c + w * 0.5f;
            const float fx0 = FrameX - 0.05f, fx1 = FrameX + 0.03f;
            b.At(Vector3.Zero);
            b.Slab(fx0, fx1, y0, y0 + FrameT, z0, z1, WindowPaint);
            b.Slab(fx0, fx1, y1 - FrameT, y1, z0, z1, WindowPaint);
            b.Slab(fx0, fx1, y0, y1, z0, z0 + FrameT, WindowPaint);
            b.Slab(fx0, fx1, y0, y1, z1 - FrameT, z1, WindowPaint);
            // parapet w środku, blacha i śnieg na zewnątrz
            b.Slab(FrameX - 0.02f, -3.77f, y0 - 0.035f, y0 + 0.004f, z0 - 0.05f, z1 + 0.05f, WindowPaint);
            b.Slab(-4.36f, FrameX - 0.04f, y0 - 0.03f, y0 + 0.004f, z0 - 0.03f, z1 + 0.03f, Palette.Metal);
            b.Slab(-4.35f, FrameX - 0.07f, y0 + 0.004f, y0 + 0.05f, z0, z1, new Color("f4f7fb"));

            float sy0 = y0 + FrameT, sy1 = y1 - FrameT;
            if (i < mine)
            {
                b.Slab(fx0, fx1, y0, y1, c - 0.04f, c + 0.04f, WindowPaint);
                float sw = w * 0.5f - FrameT - 0.04f;
                b.At(V(FrameX + 0.02f, 0f, z1 - FrameT));
                ClassroomProps.Sash(b, glass, sw, sy0, sy1, WindowPaint);
                b.At(V(FrameX + 0.02f, 0f, c - 0.04f));
                ClassroomProps.Sash(b, glass, sw, sy0, sy1, WindowPaint);
                b.At(Vector3.Zero);
                b.Box(V(0.03f, 0.05f, 0.025f), Palette.MetalLight, V(FrameX + 0.055f, 1.75f, c));
                b.Box(V(0.016f, 0.12f, 0.02f), Palette.MetalLight, V(FrameX + 0.075f, 1.7f, c));
            }
            else BuildPlayerSash(glass, w - 2f * FrameT, sy0, sy1, z1 - FrameT);

            ClassroomProps.Radiator(b, rib, c, w - 0.4f);
        }

        ClassroomProps.Fern(b, V(-3.88f, y0 + 0.004f, 1.6f));
        ClassroomProps.Cactus(b, V(-3.89f, y0 + 0.004f, 2.55f));
        BuildCurtains(b);

        // śnieg wpadający przez uchylone okno
        _gust = Snow(26, 1.2f, V(0.05f, 0.7f, 0.35f), V(1f, -0.25f, -0.35f), 22f, 0.7f, 1.7f, 0.012f);
        _gust.Position = V(-3.95f, 1.75f, 3.85f);
        _gust.Preprocess = 0.0;
        _gust.Emitting = false;
        _gust.VisibilityAabb = new Aabb(V(-0.5f, -2.2f, -2.5f), V(3.2f, 3.4f, 4f));
        AddChild(_gust);
    }

    /// Zawias po stronie tyłu sali, więc szpara otwiera się przed graczem.
    void BuildPlayerSash(Material glass, float width, float y0, float y1, float hingeZ)
    {
        _sash = MeshKit.Pivot(this, V(FrameX + 0.02f, 0f, hingeZ), "OknoGracza");
        var sb = new ClassroomProps.Batch();
        ClassroomProps.Sash(sb, glass, width, y0, y1, WindowPaint);
        sb.Flush(_sash);
        _handle = MeshKit.Pivot(_sash, V(0.035f, 1.72f, -width + 0.028f), "Klamka");
        MeshKit.Cyl(_handle, 0.016f, 0.016f, 0.03f, Palette.MetalLight, Vector3.Zero, V(0f, 0f, 90f));
        MeshKit.Box(_handle, V(0.016f, 0.13f, 0.022f), Palette.MetalLight, V(0.022f, -0.055f, 0f));
    }

    void BuildCurtains(ClassroomProps.Batch b)
    {
        const float x = -3.7f, top = CurtainTop, h = CurtainH, w = 0.5f;
        b.At(Vector3.Zero);
        b.Tube(V(x, top + 0.025f, -4.7f), V(x, top + 0.025f, 4.85f), 0.014f, Palette.WoodDark);
        var shader = new Shader { Code = CurtainShader };
        var still = _curtainRest = new ShaderMaterial { Shader = shader };
        _curtainMat = new ShaderMaterial { Shader = shader };
        var tint = new Color("c4a05a");
        still.SetShaderParameter(PTint, tint);
        _curtainMat.SetShaderParameter(PTint, tint);
        var mesh = new QuadMesh { Size = new Vector2(w, h), SubdivideWidth = 44, SubdivideDepth = 14 };
        float[] zs = { -4.4f, -1.9f, 0.7f, CurtainZ };            // na filarach, ostatnia przy oknie gracza
        for (int i = 0; i < zs.Length; i++)
        {
            bool mine = i == zs.Length - 1;
            var c = MeshKit.Add(this, mesh, mine ? _curtainMat : still, V(x, top - h * 0.5f, zs[i]), V(0f, 90f, 0f));
            c.ExtraCullMargin = 1f;
            if (mine) _myCurtain = c;
            for (int k = 0; k < 5; k++)
                b.Round(V(0.042f, 0.008f, 0.042f), Palette.Wood, V(x, top + 0.02f, zs[i] - 0.2f + k * 0.1f), V(90f, 0f, 0f), false);
        }
    }

    void OnWindowRequested()
    {
        if (G.S.Phase != GamePhase.Playing || _win != WinState.Shut) return;
        if (G.S.WindowCooldown > 0f)
        {
            _sinceJam = 0f;
            Bus.RaiseToast("Okno się zacięło");
            return;
        }
        _win = WinState.Open;
        _winT = 0f;
        _gust.Emitting = true;
        Bus.RaiseWindowToggled(true);
    }

    void ResetWindow()
    {
        G.S.WindowOpen = 0f;
        G.S.WindowCooldown = 0f;
        _win = WinState.Shut;
        _winT = _angle = _wind = 0f;
        _sinceShut = _sinceJam = 99f;
        _gust.Emitting = false;
        PoseWindow(0f, 0f);
    }

    void TickWindow(float dt)
    {
        var s = G.S;
        bool playing = s.Phase == GamePhase.Playing;
        if ((s.Phase is GamePhase.Menu or GamePhase.Shop) && _win != WinState.Shut) ResetWindow();
        _sinceShut += dt;
        _sinceJam += dt;
        float handle = 0f;

        switch (_win)
        {
            case WinState.Open:
            {
                if (playing) _winT += dt;
                s.WindowOpen = Mathf.SmoothStep(0f, 1f, Mathf.Clamp(_winT / 0.45f, 0f, 1f));
                float k = Mathf.Clamp((_winT - 0.12f) / 0.45f, 0f, 1f);
                float warn = Mathf.Clamp((_winT - (OpenFor - 1.4f)) / 1.4f, 0f, 1f);   // trzęsie się, zanim trzaśnie
                float sway = 1.7f * Mathf.Sin(_time * 4.3f) + 0.9f * Mathf.Sin(_time * 7.1f);
                _angle = OpenAngle * BackOut(k) + k * sway + warn * (5f * Mathf.Sin(_time * 19f) - 7f);
                handle = -90f * Mathf.Clamp(_winT / 0.14f, 0f, 1f);
                if (_winT >= OpenFor)
                {
                    _win = WinState.Slam;
                    _winT = 0f;
                    _slamFrom = _angle;
                    _gust.Emitting = false;
                }
                break;
            }
            case WinState.Slam:
            {
                _winT += dt;
                float k = Mathf.Clamp(_winT / SlamTime, 0f, 1f);
                _angle = _slamFrom * (1f - k * k);
                s.WindowOpen = 1f - k * k;
                handle = -90f;
                if (k >= 1f)
                {
                    _win = WinState.Shut;
                    _sinceShut = 0f;
                    _angle = 0f;
                    s.WindowOpen = 0f;
                    s.WindowCooldown = JamCooldown;
                    Bus.RaiseWindowToggled(false);
                    if (playing) Bus.RaiseNoise(0.55f, "window");
                }
                break;
            }
            default:
                if (playing && s.WindowCooldown > 0f) s.WindowCooldown = Mathf.Max(0f, s.WindowCooldown - dt);
                _angle = _sinceShut < 0.8f ? 2.6f * Mathf.Exp(-7f * _sinceShut) * Mathf.Abs(Mathf.Sin(34f * _sinceShut)) : 0f;
                if (_sinceJam < 0.7f)
                {
                    float j = Mathf.Exp(-5f * _sinceJam) * Mathf.Sin(46f * _sinceJam);
                    handle = -16f * j;
                    _angle += 0.8f * Mathf.Abs(j);
                }
                break;
        }

        float gust = _win == WinState.Open ? 0.85f + 0.3f * Mathf.Sin(_time * 1.3f) : 0.03f;
        _wind = MeshKit.Damp(_wind, gust, _win == WinState.Open ? 3f : 1.8f, dt);
        _windPhase += dt * (0.6f + 1.2f * _wind + 4.5f * _draught);
        PoseWindow(_angle, handle);
    }

    void PoseWindow(float angle, float handle)
    {
        _sash.RotationDegrees = new Vector3(0f, -angle, 0f);      // minus = swobodny brzeg do środka sali (+X)
        _handle.RotationDegrees = new Vector3(handle, 0f, 0f);
        _curtainMat.SetShaderParameter(PWind, Mathf.Max(_wind, _draught));
        _curtainMat.SetShaderParameter(PPhase, _windPhase);
    }

    static float BackOut(float k)
    {
        const float c = 1.70158f;
        float t = k - 1f;
        return 1f + (c + 1f) * t * t * t + c * t * t;
    }

    // ================= światło =================

    DirectionalLight3D _sun = null!;
    Godot.Environment _env = null!;
    ProceduralSkyMaterial _sky = null!;
    /// row: rząd lamp, który to światło udaje. floor: ile z niego zostaje od okien, gdy lampy zgasną.
    readonly List<(Light3D light, float energy, Color color, int row, float floor)> _fills = new();

    void BuildLight()
    {
        _sky = new ProceduralSkyMaterial { SunAngleMax = 12f, SunCurve = 0.08f };
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = 2.2f,
            TonemapExposure = 1.05f,
            SsaoEnabled = true,
            SsaoRadius = 0.7f,
            SsaoIntensity = 1.8f,
            GlowEnabled = true,
            GlowIntensity = 0.45f,
            GlowBloom = 0.02f,
            GlowHdrThreshold = 1.1f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            // gęstość mała, smugi robi podbita energia mgły w słońcu
            VolumetricFogEnabled = true,
            VolumetricFogDensity = FogDensity,
            VolumetricFogAlbedo = new Color("fff4e2"),
            VolumetricFogAnisotropy = 0.2f,
            VolumetricFogLength = 16f,
            VolumetricFogSkyAffect = 0.35f,
        };
        AddChild(new WorldEnvironment { Environment = _env, Name = "Srodowisko" });

        _sun = new DirectionalLight3D
        {
            Name = "Slonce",
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowMaxDistance = 16f,
            LightAngularDistance = 0f,
            ShadowNormalBias = 1.6f,
            ShadowBlur = 1.3f,
        };
        AddChild(_sun);

        // front: twarz prowadzącego i tablica, potem środek i tył sali
        Fill(new OmniLight3D { OmniRange = 6.5f, OmniAttenuation = 0.5f }, V(0f, 2.75f, -2.5f), 0.75f, new Color("fff1dc"), 0, 0.08f);
        var key = new SpotLight3D { SpotRange = 9f, SpotAttenuation = 0.5f, SpotAngle = 42f };
        Fill(key, V(-2.4f, 2.5f, 0.2f), 1.5f, new Color("ffe9cf"), 0, 0.15f);
        key.LookAtFromPosition(key.Position, V(-0.1f, 1.45f, -4.6f), Vector3.Up);
        Fill(new OmniLight3D { OmniRange = 7f, OmniAttenuation = 0.6f }, V(0.8f, 2.7f, 1.2f), 0.6f, new Color("fff3e2"), 1, 0.05f);
        Fill(new OmniLight3D { OmniRange = 4f, OmniAttenuation = 0.6f }, V(-2.1f, 2.5f, 3.3f), 0.35f, new Color("fff0da"), 2, 0.12f);
    }

    void Fill(Light3D l, Vector3 pos, float energy, Color c, int row, float floor)
    {
        l.Position = pos;
        l.LightSpecular = 0.1f;
        l.LightVolumetricFogEnergy = 0f;
        l.ShadowEnabled = false;
        AddChild(l);
        _fills.Add((l, energy, c, row, floor));
    }

    static readonly Color Cool = new("8fa6cc"), AlarmRed = new("ff2414");
    const float FogDensity = 0.014f;
    readonly StandardMaterial3D[] _outMats = new StandardMaterial3D[7];
    readonly Color[] _outCols = new Color[7];
    float _outLit = -1f;

    /// JEDYNE miejsce, które ustawia światło sali (zdarzenia dokładają tylko własne lampy przez Extra). Składa porę dnia, prąd (_lamp, _dark), slajdy (_dim, _proj),
    /// czujnik (_sens, _alarm), parę (_boil) i drzwi. Czynniki liczą TickEvents i TickLamps.
    void PoseLight()
    {
        int i = _lvl;
        float flash = _alarm * (0.6f + 0.4f * Mathf.Cos(_alarm * 2f * Mathf.Tau));

        _sun.LightEnergy = SunE[i] * (1f - 0.88f * _dark) * (1f - 0.6f * _dim);
        _sun.LightColor = SunCol[i].Lerp(Cool, 0.85f * _dark);
        _sun.LightVolumetricFogEnergy = SunFog[i] * (1f + 1.2f * _dark);

        _env.AmbientLightColor = Ambient[i].Lerp(Cool, Mathf.Max(0.9f * _dark, 0.6f * _dim)).Lerp(AlarmRed, Mathf.Max(0.75f * flash, 0.14f * _sens));
        _env.AmbientLightEnergy = AmbientE[i] * (1f - 0.52f * _dark) * (1f - 0.58f * _dim) * (1f - 0.15f * _sens) + 0.45f * flash;
        _env.VolumetricFogDensity = FogDensity * (1f + 1.1f * _proj + 0.5f * _boil);

        foreach (var f in _fills)
        {
            float on = 0.5f * (_lamp[f.row] + _lamp[f.row + 3]);
            f.light.LightEnergy = f.energy * Lamps[i] * (Mathf.Lerp(f.floor, 1f, on) + 0.7f * flash);
            f.light.LightColor = f.color.Lerp(Cool, 0.85f * (1f - on)).Lerp(AlarmRed, 0.85f * flash);
        }
        for (int j = 0; j < LampCount; j++)
            _tubeMats[j].EmissionEnergyMultiplier = TubeGlow[i] * _lamp[j] * (j == BadLamp && _flickOff ? 0.12f : 1f);

        SetChalkLight((1f - 0.5f * _dark) * (1f - 0.5f * _dim));
        _exitMat.EmissionEnergyMultiplier = 0.7f + 1.8f * Mathf.Max(_dark, 0.7f * _dim);
        Lit(_exitLight, 0.8f * _dark + 0.35f * _dim);

        float hall = (1f - 0.55f * _dark) * (1f - 0.04f * i);
        if (Mathf.Abs(hall - _hallLit) > 0.01f)
        {
            _hallLit = hall;
            for (int j = 0; j < _hallMats.Length; j++) _hallMats[j].AlbedoColor = Scaled(HallCols[j].Lerp(Cool, 0.4f * _dark), hall);
        }
        Lit(_hallLight, 1.5f * hall * Mathf.Sin(Mathf.DegToRad(Mathf.Clamp(_doorA, 0f, 90f))));

        SetOutside((1f - 0.6f * _dark) * (1f - 0.5f * _dim));
    }

    /// Światło o zerowej mocy lepiej wyłączyć, bo i tak kosztuje.
    static void Lit(Light3D l, float energy)
    {
        l.Visible = energy > 0.005f;
        l.LightEnergy = energy;
    }

    static Color Scaled(Color c, float k) => new(c.R * k, c.G * k, c.B * k, c.A);

    /// Widok za oknem nie korzysta ze świateł, więc ciemnieje osobno.
    void SetOutside(float k)
    {
        if (Mathf.Abs(k - _outLit) < 0.01f) return;
        _outLit = k;
        _env.BackgroundEnergyMultiplier = k;
        for (int j = 0; j < _outMats.Length; j++) _outMats[j].AlbedoColor = Scaled(_outCols[j], k);
    }

    void ApplyDaytime()
    {
        int i = _lvl;
        _sun.Basis = Godot.Basis.LookingAt(new Vector3(1f, SunY[i], -0.35f).Normalized(), Vector3.Up);
        _sky.SkyTopColor = SkyTop[i];
        _sky.SkyHorizonColor = SkyHor[i];
        _sky.GroundHorizonColor = SkyHor[i];
        _sky.GroundBottomColor = SkyHor[i].Darkened(0.35f);
        _flickOff = false;
        _flickT = 2f;

        // sylwetki w perspektywie powietrznej: im później, tym ciemniejsze i więcej świateł w oknach
        var haze = SkyHor[i].Lerp(SkyTop[i], 0.45f);
        var wall = haze.Darkened(0.2f + 0.06f * i);
        var dark = wall.Darkened(0.22f);
        Outside(0, _towerMat, wall);
        Outside(1, _towerFarMat, wall.Lerp(haze, 0.45f));
        Outside(2, _darkWinMat, dark);
        Outside(3, _litWinMat, dark.Lerp(new Color("ffdc8c"), LitWindows[i]));
        Outside(4, _treeMat, new Color("4a4040").Lerp(haze, 0.16f).Darkened(0.05f * i));
        Outside(5, _snowMat, SkyHor[i].Lerp(new Color("f6f9ff"), 0.6f - 0.09f * i).Darkened(0.05f * i));
        Outside(6, _flakeMat, new Color("ffffff").Darkened(0.05f * i));
        _outLit = _hallLit = -1f;                              // PoseLight ma ustawić wszystko od nowa
    }

    GpuParticles3D? _snowfall;
    /// Nowy tekst na tablicy bez resetu sali (napisy końcowe).
    public void SetBoard(LevelConfig cfg) => SetupBoardText(cfg);

    void Outside(int slot, StandardMaterial3D m, Color c)
    {
        _outMats[slot] = m;
        _outCols[slot] = c;
    }

    // ================= za oknem =================

    StandardMaterial3D _towerMat = null!, _towerFarMat = null!, _darkWinMat = null!, _litWinMat = null!, _treeMat = null!, _snowMat = null!;
    StandardMaterial3D _flakeMat = Unlit();

    static StandardMaterial3D Unlit() => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

    /// Kierunek od gracza: 0 stopni = tablica, 90 = prosto przez okno. Baza stoi na ziemi, sala jest na drugim piętrze.
    static Vector3 Polar(float deg, float dist)
    {
        float a = Mathf.DegToRad(deg);
        return new Vector3(-4f - dist * Mathf.Sin(a), -6f, 4f - dist * Mathf.Cos(a));
    }

    void BuildOutside()
    {
        _towerMat = Unlit();
        _towerFarMat = Unlit();
        _darkWinMat = Unlit();
        _litWinMat = Unlit();
        _treeMat = Unlit();
        _snowMat = Unlit();
        var root = MeshKit.Pivot(this, Vector3.Zero, "ZaOknem");
        var r = new System.Random(4);
        var b = new ClassroomProps.Batch();

        var ground = MeshKit.Add(root, new PlaneMesh { Size = new Vector2(420f, 420f) }, _snowMat, V(-80f, -6f, -20f));
        ground.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        // (kąt, odległość, szerokość, wysokość)
        (float deg, float dist, float w, float h)[] towers =
        {
            (7f, 82f, 14f, 18f), (13f, 70f, 11f, 19f), (21f, 78f, 15f, 24f), (29f, 60f, 13f, 20f), (38f, 74f, 18f, 31f),
            (49f, 58f, 13f, 22f), (61f, 72f, 20f, 27f), (76f, 60f, 14f, 24f), (91f, 80f, 24f, 30f), (108f, 62f, 14f, 21f), (126f, 74f, 20f, 28f),
        };
        foreach (var t in towers)
            ClassroomProps.Tower(b, Polar(t.deg, t.dist), t.deg + (float)(r.NextDouble() * 16.0 - 8.0), V(t.w, t.h, 10f),
                t.dist > 71f ? _towerFarMat : _towerMat, _snowMat, _darkWinMat, _litWinMat, r);

        var twig = new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 1 };
        (float deg, float dist, float s)[] trees =
        {
            (12f, 30f, 1.1f), (18f, 24f, 1.05f), (30f, 17f, 1f), (37f, 25f, 1.2f), (45f, 15f, 0.95f), (68f, 19f, 1.05f), (86f, 14f, 0.95f), (104f, 21f, 1.15f),
        };
        foreach (var t in trees) ClassroomProps.Tree(b, twig, _treeMat, Polar(t.deg, t.dist), t.s, r);
        b.Flush(root);

        // cały pas opadu leży na zewnątrz ściany (x < -4.5)
        var snow = Snow(1300, 7f, V(5.5f, 0.6f, 16f), V(-0.05f, -1f, -0.22f), 7f, 1f, 1.7f, 0.026f);
        snow.Position = V(-10.8f, 6.5f, -4f);
        snow.VisibilityAabb = new Aabb(V(-9f, -13f, -22f), V(18f, 15f, 42f));
        root.AddChild(snow);
        _snowfall = snow;
    }

    GpuParticles3D Snow(int amount, float life, Vector3 extents, Vector3 dir, float spread, float v0, float v1, float size)
    {
        return new GpuParticles3D
        {
            Amount = amount,
            Lifetime = life,
            Preprocess = life,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = extents,
                Direction = dir,
                Spread = spread,
                InitialVelocityMin = v0,
                InitialVelocityMax = v1,
                Gravity = Vector3.Zero,
                ScaleMin = 0.6f,
                ScaleMax = 1.3f,
            },
            DrawPass1 = new SphereMesh { Radius = size * 0.5f, Height = size, RadialSegments = 5, Rings = 2, Material = _flakeMat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }
}
