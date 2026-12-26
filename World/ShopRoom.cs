using System;
using Godot;

namespace OstatniaLawka;

/// Sklepik na korytarzu: drewniana budka, pani Krysia i sześć towarów na ladzie. Żyje tylko w fazie Shop.
/// Układ lokalny: lico budki to z = 0, kupujący stoi po stronie +Z, korytarz ucieka w -Z po lewej.
public partial class ShopRoom : Node3D, IModule
{
    public Camera3D Cam = null!;
    /// Kamera, do której wracamy po wyjściu. Ustawia Game.
    public Camera3D? ReturnCam;
    /// Bieżąca kwestia pani Krysi i ile sekund ma jeszcze wisieć dymek. Rysuje je Hud.
    public string Line = "";
    public float LineTime;

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    // Do strojenia: kadr, światło, rozstaw towarów.
    static readonly Vector3 CamAt = new(-0.82f, 1.66f, 3.0f), CamFrom = new(-1.75f, 1.74f, 4.55f);
    const float CamPitch = -4f, CamFov = 42f, EnterTime = 1.7f;
    const float KeyE = 2.6f, FillE = 0.8f, PickE = 2.6f, AmbientE = 0.46f;
    const float Step = 0.38f, CounterY = 1f;
    static readonly Vector3 KrysiaAt = new(0.17f, 0f, -0.64f);

    static readonly string[] Welcome =
    {
        "Co podać, kochaneczku?", "Tylko bez okruchów na ladzie.", "Drożdżówki są z wczoraj. Dzisiejsze też.", "Szybciutko, bo mam przerwę.",
    };
    static readonly string[] Thanks = { "Smacznego. Czy coś.", "Smacznego. Czy coś.", "Paragon? Jaki paragon.", "Tylko nie na korytarzu." };
    static readonly string[] Comment =      // w kolejności ItemId
    {
        "Ja nic nie widziałam.",
        "Papier z recyklingu. Czyli z kosza.",
        "Góra dwie na lekcję, bo potem czkawka.",
        "Grzałka. Do herbaty, prawda?",
        "Chemia szuka go od wtorku.",
        "Naparstek po babci. Taśma gratis.",
    };

    sealed class Slot
    {
        public Node3D Node = null!;
        public Label3D Price = null!;
        public Vector3 Base;
        public float Lift, Spin, No;
        public float Gone = -1f;            // sekundy od zakupu, -1 = stoi na ladzie
    }

    readonly Slot[] _slots = new Slot[Inventory.Shop.Length];
    readonly Random _vis = new(31);
    Shopkeeper _krysia = null!;
    Godot.Environment _env = null!;
    SpotLight3D _key = null!, _pick = null!;
    OmniLight3D _fill = null!;
    Node3D _lamp = null!;
    readonly StandardMaterial3D[] _bulbs = new StandardMaterial3D[3];

    bool _open, _greeted;
    int _hover = -1, _said = -1, _welcome;
    float _time, _enter, _dwell, _busy, _focus;
    Vector3 _zoom, _pickAt;

    // ================= moduł =================

    public void Build()
    {
        Position = Layout.ShopOrigin;
        var b = new ClassroomProps.Batch();
        BuildCorridor(b);
        BuildBooth(b);
        BuildStock(b);
        BuildCounter(b);
        BuildCat();
        b.Flush(this);
        BuildLight();

        _krysia = new Shopkeeper { Name = "PaniKrysia", Position = KrysiaAt, RotationDegrees = V(0f, 180f, 0f) };
        AddChild(_krysia);
        _krysia.Build();

        _welcome = _vis.Next(Welcome.Length);
        Visible = false;
        Bus.PhaseChanged += OnPhase;
        Bus.UiShopHover += OnHover;
        Bus.BuyResult += OnBuy;
    }

    public override void _ExitTree()
    {
        Bus.PhaseChanged -= OnPhase;
        Bus.UiShopHover -= OnHover;
        Bus.BuyResult -= OnBuy;
    }

    /// Wejście do sklepiku samo resetuje lekcję, więc trwającej wizyty nie wolno tu przerwać.
    public void ResetForLevel(LevelConfig cfg)
    {
        Stage(false);
        if (_open) RefreshPrices();
    }

    void OnPhase(GamePhase from, GamePhase to)
    {
        if (to == GamePhase.Shop) Open(); else if (!_staged) Close();
    }

    void Open()
    {
        if (_open) return;
        _open = Visible = true;
        _greeted = false;
        _hover = _said = -1;
        _enter = _dwell = _busy = _focus = 0f;
        _zoom = Vector3.Zero;
        Line = "";
        LineTime = 0f;
        foreach (var s in _slots) { s.Lift = s.Spin = s.No = 0f; s.Gone = -1f; }
        RefreshPrices();
        PoseCamera(0f);
        _krysia.Customer = Cam.Position;
        _krysia.ResetPose();
        PoseSlots(0f);
        PoseLight(0f);
        Cam.Current = true;
    }

    void Close()
    {
        if (!_open) return;
        _open = Visible = false;
        _hover = -1;
        Line = "";
        LineTime = 0f;
        if (ReturnCam != null) ReturnCam.Current = true;
        else Cam.ClearCurrent();
    }

    public void Tick(float dt)
    {
        if (_staged && G.S.Phase != GamePhase.Ending) Stage(false);
        if (G.S.Phase != GamePhase.Shop && !_staged) { Close(); return; }
        Open();
        _time += dt;
        _enter += dt;
        _busy = Mathf.Max(0f, _busy - dt);
        LineTime = Mathf.Max(0f, LineTime - dt);

        if (!_greeted && _enter > 0.45f)
        {
            _greeted = true;
            if (_busy <= 0f && !_staged)
            {
                _krysia.Greet();
                Say(Welcome[_welcome++ % Welcome.Length], 3.4f);
                _busy = 1.3f;
            }
        }
        if (_hover >= 0 && _hover != _said && _busy <= 0f)
        {
            _dwell += dt;                                   // przelot myszą po liście nie wywołuje kazania
            if (_dwell > 0.16f) { _said = _hover; Say(Comment[_hover], 2.8f); }
        }
        else if (_hover < 0 && LineTime <= 0f) _said = -1;

        PoseCamera(dt);
        _krysia.Customer = Cam.Position;
        _krysia.Animate(dt);
        PoseSlots(dt);
        PoseLight(dt);
        PoseCat(dt);
        PoseBin();
    }

    // ================= zakończenie "Rzuciłem" =================

    static readonly Vector3 BinAt = new(-1.72f, 0f, 0.35f);
    bool _staged;
    float _toss = -1f, _binLook;
    Node3D? _bin, _junk;

    /// Scena końcowa w fazie Ending: ten sam sklepik, ale z koszem i bez zakupów.
    public void Stage(bool on)
    {
        if (on == _staged) return;
        _staged = on;
        if (on)
        {
            if (_bin == null) BuildBin();
            _open = false;
            Open();
            _toss = -1f;
            foreach (var s in _slots) s.Price.Visible = false;
        }
        else
        {
            foreach (var s in _slots) s.Price.Visible = true;
            Close();
        }
        _bin!.Visible = on;
        _junk!.Visible = false;
    }

    public void StageSay(string text, float time) => Say(text, time);
    public void StageGift() { _busy = 3f; _krysia.Sell(); }
    /// Urządzenie leci z ręki gracza do kosza.
    public void StageToss() => _toss = _time;
    public bool Tossing => _toss >= 0f;
    public bool Tossed => _toss >= 0f && _time - _toss > 0.75f;

    void BuildBin()
    {
        _bin = MeshKit.Pivot(this, BinAt, "Kosz");
        var steel = new Color("5d6f73");
        MeshKit.Cyl(_bin, 0.24f, 0.19f, 0.66f, steel, V(0f, 0.33f, 0f), null, 24);
        MeshKit.Cyl(_bin, 0.215f, 0.215f, 0.012f, new Color("15181a"), V(0f, 0.662f, 0f), null, 24);
        MeshKit.Add(_bin, new TorusMesh { InnerRadius = 0.215f, OuterRadius = 0.255f }, MeshKit.Mat(steel.Lightened(0.25f)), V(0f, 0.665f, 0f));
        MeshKit.Box(_bin, V(0.2f, 0.13f, 0.006f), Palette.Paper, V(0f, 0.42f, 0.222f), V(-4f, 0f, 2f));
        MeshKit.Box(_bin, V(0.13f, 0.014f, 0.008f), Palette.Red, V(0f, 0.445f, 0.226f), V(-4f, 0f, 2f));
        MeshKit.Box(_bin, V(0.09f, 0.012f, 0.008f), Palette.Ink, V(0f, 0.405f, 0.223f), V(-4f, 0f, 2f));
        _junk = MeshKit.Pivot(this, Vector3.Zero, "Urzadzenie");
        MeshKit.Box(_junk, V(0.05f, 0.15f, 0.03f), Palette.Vape, Vector3.Zero);
        MeshKit.Box(_junk, V(0.028f, 0.04f, 0.018f), Palette.VapeTip, V(0f, 0.092f, 0f));
        MeshKit.Add(_junk, new BoxMesh { Size = V(0.012f, 0.05f, 0.004f) }, MeshKit.Mat(Palette.VapeLed, 0.5f, 0f, 2f), V(0f, 0.02f, 0.017f));
    }

    void PoseBin()
    {
        if (!_staged || _junk == null) return;
        float k = _toss < 0f ? -1f : (_time - _toss) / 0.75f;
        _junk.Visible = k is >= 0f and < 1f;
        if (!_junk.Visible) return;
        var from = Cam.Position + V(0.28f, -0.34f, -0.7f);
        var p = from.Lerp(BinAt + V(0f, 0.66f, 0f), k);
        p.Y += 0.75f * 4f * k * (1f - k) * 0.5f;
        _junk.Position = p;
        _junk.RotationDegrees = V(420f * k, 60f * k, 200f * k);
    }

    void Say(string text, float time)
    {
        float voice = Voices.Length(Voices.Shop(text));
        Line = text;
        LineTime = Mathf.Max(time, voice + 0.5f);
        _krysia.Talk(voice > 0f ? voice : Mathf.Min(time * 0.6f, text.Length * 0.055f));
        Bus.RaiseShopSaid(text);
    }

    void OnHover(ItemId? id)
    {
        if (!_open) return;
        int i = id is { } x ? (int)x : -1;
        if (i == _hover) return;
        _hover = i;
        _dwell = 0f;
        if (!_greeted) _said = i;               // notes sam zaznacza coś na wejściu: najpierw powitanie, bez komentarza
        if (i >= 0) _krysia.Consider(_slots[i].Base + V(0f, 0.14f, 0f), _greeted);
        else _krysia.Relax();
    }

    void OnBuy(ItemId id, bool ok)
    {
        if (!_open) return;
        var s = _slots[(int)id];
        if (ok)
        {
            s.Gone = 0f;
            _krysia.Sell();
            Say(Thanks[_vis.Next(Thanks.Length)], 3f);
        }
        else
        {
            s.No = 0.6f;
            _krysia.Refuse();
            Say(Inventory.Price(id) >= 0 ? "Na kreskę nie dajemy."
                : id == ItemId.Pellets && Inventory.Has(ItemId.Tube) == 0 ? "A czym to będziesz strzelać?"
                : "Masz już. Nie bądź pazerny.", 2.8f);
        }
        _greeted = true;
        _busy = 2.2f;
        _said = (int)id;
        RefreshPrices();
    }

    void RefreshPrices()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var id = (ItemId)i;
            int p = Inventory.Price(id);
            string text = p >= 0 ? $"{p} zł"
                : id == ItemId.Pellets && Inventory.Has(ItemId.Tube) == 0 ? "do spluwki"
                : Inventory.Info(id).Consumable ? "wyprzedane" : "masz";
            var l = _slots[i].Price;
            l.Text = text;
            l.PixelSize = (text.Length > 7 ? 0.034f : 0.066f) / l.FontSize;
            l.Modulate = p >= 0 ? Palette.Red : new Color("6d675c");
        }
    }

    // ================= ruch =================

    static float BackOut(float k)
    {
        const float c = 1.70158f;
        float t = k - 1f;
        return 1f + (c + 1f) * t * t * t + c * t * t;
    }

    void PoseCamera(float dt)
    {
        float k = 1f - Mathf.Clamp(_enter / EnterTime, 0f, 1f);
        k = 1f - k * k * k;
        var want = _hover >= 0 ? V(0.02f + _slots[_hover].Base.X * 0.045f, -0.03f, -0.19f) : Vector3.Zero;
        _zoom = MeshKit.Damp(_zoom, want, 3.2f, dt);
        var sway = V(0.007f * Mathf.Sin(_time * 0.53f), 0.005f * Mathf.Sin(_time * 0.81f + 1f), 0f);
        Cam.Position = CamFrom.Lerp(CamAt, k) + _zoom + sway;
        // scena końcowa: wzrok idzie za urządzeniem do kosza i wraca
        _binLook = MeshKit.Damp(_binLook, _staged && _toss >= 0f && _time - _toss < 2.1f ? 1f : 0f, 5f, dt);
        Cam.RotationDegrees = V(Mathf.Lerp(-6f, CamPitch, k) - 12f * _binLook, Mathf.Lerp(-7f, 0f, k) + 9f * _binLook, 0f);

        // przy ekranie węższym niż 16:9 poszerzamy kąt, żeby towary nie uciekły za prawy brzeg
        var size = GetViewport().GetVisibleRect().Size;
        float narrow = size.X > 1f ? Mathf.Max(1f, 16f / 9f * size.Y / size.X) : 1f;
        float half = Mathf.Tan(Mathf.DegToRad(Mathf.Lerp(48f, CamFov, k) * 0.5f)) * narrow;
        Cam.Fov = Mathf.RadToDeg(2f * Mathf.Atan(half));
    }

    void PoseSlots(float dt)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var s = _slots[i];
            bool hot = i == _hover && s.Gone < 0f;
            s.Lift = MeshKit.Damp(s.Lift, hot ? 1f : 0f, hot ? 9f : 6f, dt);
            if (hot) s.Spin += 0.9f * dt;
            else s.Spin = MeshKit.Damp(Mathf.Wrap(s.Spin, -Mathf.Pi, Mathf.Pi), 0f, 6f, dt);
            s.No = Mathf.Max(0f, s.No - dt);

            float size = 1f + 0.16f * s.Lift, yaw = s.Spin, roll = 0f;
            var p = s.Base + V(0f, (0.075f + 0.012f * Mathf.Sin(_time * 2f)) * s.Lift, 0.05f * s.Lift);
            p.X += 0.05f * s.No * Mathf.Sin(s.No * 42f);                      // „nie ma mowy”
            if (i == (int)ItemId.Coil && !hot) yaw += 0.26f * _krysia.Tidy;

            if (s.Gone >= 0f)
            {
                s.Gone += dt;
                const float hop = 0.16f, fly = Shopkeeper.PackTime, back = 2.4f, end = back + 0.4f;
                if (s.Gone < hop) { float u = s.Gone / hop; p.Y += 0.16f * Mathf.Sin(u * Mathf.Pi * 0.5f); size *= 1f + 0.12f * Mathf.Sin(u * Mathf.Pi); }
                else if (s.Gone < fly)
                {
                    float u = (s.Gone - hop) / (fly - hop);
                    p = (p + V(0f, 0.16f, 0f)).Lerp(_krysia.BagMouth, u);
                    p.Y += 0.60f * u * (1f - u);
                    size *= Mathf.Lerp(1f, 0.38f, u);
                    yaw += 7f * u;
                    roll = 2.5f * u;
                }
                else if (s.Gone < back) size = 0f;
                else if (s.Gone < end) size *= Mathf.Max(0f, BackOut((s.Gone - back) / (end - back)));   // nowa sztuka spod lady
                else s.Gone = -1f;
            }
            bool on = size > 0.02f;
            if (s.Node.Visible != on) s.Node.Visible = on;
            if (!on) continue;
            s.Node.Position = p;
            s.Node.Rotation = V(0f, yaw, roll);
            s.Node.Scale = V(size, size, size);
        }
    }

    void PoseLight(float dt)
    {
        _focus = MeshKit.Damp(_focus, _hover >= 0 ? 1f : 0f, 5f, dt);
        float mains = 1f + 0.012f * Mathf.Sin(_time * 7.3f) * Mathf.Sin(_time * 1.9f);      // stara żarówka
        _key.LightEnergy = KeyE * mains * (1f - 0.25f * _focus);
        _fill.LightEnergy = FillE * mains * (1f - 0.22f * _focus);
        _env.AmbientLightEnergy = AmbientE * (1f - 0.18f * _focus);
        if (_hover >= 0)
        {
            var at = _slots[_hover].Base + V(0f, 0.18f, 0f);
            _pickAt = _focus < 0.08f ? at : MeshKit.Damp(_pickAt, at, 9f, dt);
        }
        _pick.Position = _pickAt + V(-0.22f, 0.82f, 0.95f);
        _pick.LightEnergy = PickE * _focus;
        _lamp.RotationDegrees = V(0.7f * Mathf.Sin(_time * 0.9f), 0f, 1.0f * Mathf.Sin(_time * 1.13f));
        for (int i = 0; i < _bulbs.Length; i++)
            _bulbs[i].EmissionEnergyMultiplier = 1.7f + 0.8f * Mathf.Sin(_time * 1.5f + i * Mathf.Tau / 3f);
        float hot = _slots[(int)ItemId.Coil].Lift;
        ShopItems.CoilGlow.EmissionEnergyMultiplier = 0.45f + (1.9f + 0.35f * Mathf.Sin(_time * 9f)) * hot;
    }

    // ================= światło i kamera =================

    void BuildLight()
    {
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("1c130d"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("ffd9b4"),
            AmbientLightEnergy = AmbientE,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = 2.2f,
            TonemapExposure = 1.05f,
            SsaoEnabled = true,
            SsaoRadius = 0.5f,
            SsaoIntensity = 2.0f,
            GlowEnabled = true,
            GlowIntensity = 0.5f,
            GlowBloom = 0.02f,
            GlowHdrThreshold = 1.1f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
        };
        Cam = new Camera3D { Name = "KameraSklepiku", Fov = CamFov, Near = 0.05f, Far = 30f, Position = CamAt, Environment = _env };
        AddChild(Cam);

        // Światło lampy stoi bliżej klienta niż klosz, żeby oświetlało przody towarów i twarz.
        var from = V(0.10f, 2.35f, 1.40f);
        _key = new SpotLight3D
        {
            Name = "Lampa", SpotRange = 6.5f, SpotAttenuation = 0.8f, SpotAngle = 56f, SpotAngleAttenuation = 1.3f,
            LightColor = new Color("ffd29a"), LightEnergy = KeyE, LightSpecular = 0.35f, ShadowEnabled = true, ShadowBlur = 1.6f,
            Transform = new Transform3D(Godot.Basis.LookingAt((V(0.10f, 1.30f, -0.30f) - from).Normalized(), Vector3.Up), from),
        };
        AddChild(_key);
        _fill = new OmniLight3D
        {
            Name = "Zarowka", OmniRange = 3.2f, OmniAttenuation = 0.9f, LightColor = new Color("ffab62"), LightEnergy = FillE,
            LightSpecular = 0.1f, ShadowEnabled = false, Position = V(0.38f, 2.20f, -1.00f),
        };
        AddChild(_fill);
        _pick = new SpotLight3D
        {
            Name = "Punktowe", SpotRange = 2.4f, SpotAttenuation = 0.9f, SpotAngle = 15f, SpotAngleAttenuation = 0.8f,
            LightColor = new Color("fff1d6"), LightEnergy = 0f, LightSpecular = 0.5f, ShadowEnabled = false,
            Transform = new Transform3D(Godot.Basis.LookingAt(V(0.22f, -0.82f, -0.95f).Normalized(), Vector3.Up), V(0f, 2f, 1f)),
        };
        AddChild(_pick);
    }

    // ================= korytarz =================

    const float LeftX = -3.4f, RightX = 1.36f, FarZ = -6f, NearZ = 5.2f, Ceil = 3.1f, Wall = 0.25f, BoothL = -1.32f, BackZ = -1.48f, InnerR = 2.25f;
    static readonly Color Cream = new("efe6d2"), Plank = new("a86f3c"), PlankB = new("9b6434"), PlankC = new("b57b45"), Inside = new("6a4527"), InsideB = new("5e3c21");

    /// Ściana korytarza: lamperia, pasek, góra.
    static void Band(ClassroomProps.Batch b, float x0, float x1, float z0, float z1)
    {
        b.Slab(x0, x1, -0.2f, 1.35f, z0, z1, Palette.WallLower);
        b.Slab(x0, x1, 1.35f, 1.40f, z0, z1, Palette.WallStripe);
        b.Slab(x0, x1, 1.40f, Ceil, z0, z1, Palette.WallUpper);
    }

    /// Zamknięta bryła: słońce sali świeci na całą scenę, więc ściany i sufit muszą je zatrzymać.
    void BuildCorridor(ClassroomProps.Batch b)
    {
        b.At(Vector3.Zero);
        b.Slab(LeftX - Wall, InnerR + Wall, Ceil, Ceil + Wall, FarZ - Wall, NearZ + Wall, Palette.Ceiling);
        b.Slab(LeftX - Wall, InnerR + Wall, -0.2f, -0.01f, FarZ - Wall, NearZ + Wall, Palette.FloorDark);
        Band(b, LeftX - Wall, LeftX, FarZ - Wall, NearZ + Wall);
        Band(b, LeftX, BoothL + Wall, FarZ - Wall, FarZ);
        Band(b, LeftX, RightX + Wall, NearZ, NearZ + Wall);
        Band(b, RightX, RightX + Wall, 0f, NearZ);
        Band(b, BoothL, BoothL + Wall, FarZ, BackZ - Wall);
        b.Slab(BoothL, RightX + Wall, 2.58f, Ceil, -Wall, -0.02f, Palette.WallUpper);                 // mur nad budką
        b.Slab(LeftX, LeftX + 0.02f, 0f, 0.09f, FarZ, NearZ, Palette.WoodDark, false);
        b.Slab(LeftX, BoothL, 0f, 0.09f, FarZ, FarZ + 0.02f, Palette.WoodDark, false);
        b.Slab(BoothL - 0.02f, BoothL, 0f, 0.09f, FarZ, BackZ - Wall, Palette.WoodDark, false);
        b.Slab(RightX - 0.02f, RightX, 0f, 0.09f, 0.1f, NearZ, Palette.WoodDark, false);

        var floor = MeshKit.Add(this, new PlaneMesh { Size = new Vector2(RightX - LeftX, NearZ - FarZ) }, Terrazzo(RightX - LeftX, NearZ - FarZ),
            V((RightX + LeftX) * 0.5f, 0f, (NearZ + FarZ) * 0.5f), null, "Lastryko");
        floor.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        Door(b, V(LeftX, 0f, -1.75f), "113");
        Door(b, V(LeftX, 0f, -4.95f), "114");
        NoticeBoard(b, V(LeftX, 1.72f, -3.35f));

        // ławka pod tablicą ogłoszeń
        b.At(V(LeftX + 0.24f, 0f, -3.35f), 90f);
        for (int i = 0; i < 3; i++) b.Box(V(1.25f, 0.025f, 0.085f), i == 1 ? PlankC : Plank, V(0f, 0.45f, -0.10f + i * 0.10f));
        for (int i = -1; i <= 1; i += 2)
        {
            b.Tube(V(i * 0.52f, 0f, -0.12f), V(i * 0.52f, 0.44f, -0.12f), 0.015f, Palette.Metal);
            b.Tube(V(i * 0.52f, 0f, 0.12f), V(i * 0.52f, 0.44f, 0.12f), 0.015f, Palette.Metal);
        }

        // okno na końcu korytarza: niebieski zmierzch dla kontrastu z ciepłą budką
        b.At(V(-2.62f, 1.62f, FarZ));
        b.Box(V(0.98f, 1.52f, 0.05f), Cream, V(0f, 0f, 0.01f));
        b.Box(V(0.86f, 1.40f, 0.02f), MeshKit.Mat(new Color("7f9fd2"), 0.7f, 0f, 0.75f), V(0f, 0f, 0.035f), default, false);
        b.Box(V(0.86f, 0.16f, 0.01f), MeshKit.Mat(new Color("dfe8f6"), 0.8f, 0f, 0.55f), V(0f, -0.62f, 0.048f), default, false);
        b.Box(V(0.045f, 1.42f, 0.05f), Cream, V(0f, 0f, 0.04f));
        b.Box(V(0.88f, 0.04f, 0.05f), Cream, V(0f, 0.28f, 0.04f));
        b.Box(V(1.06f, 0.04f, 0.16f), Cream, V(0f, -0.78f, 0.07f));

        // kule pod sufitem i ich plamy światła (dodawane, bez prawdziwych lamp)
        var globe = MeshKit.Mat(new Color("ffe2b0"), 0.5f, 0f, 1.35f);
        var pool = Pool(new Color("ffc27a"), 0.20f);
        foreach (float z in new[] { -1.9f, -4.6f })
        {
            b.At(V(-2.36f, 0f, z));
            b.Tube(V(0f, 2.86f, 0f), V(0f, Ceil, 0f), 0.010f, Palette.WoodDark, false);
            b.Round(V(0.11f, 0.03f, 0.11f), Palette.WoodDark, V(0f, 2.86f, 0f), default, false);
            b.Put(b.BallM, globe, ClassroomProps.Xf(V(0f, 2.74f, 0f), Vector3.One * 0.24f), false);
            b.Put(b.TopM, pool, ClassroomProps.Xf(V(0f, 0.004f, 0f), V(2.0f, 1f, 2.4f)), false);
            b.Put(b.QuadM, pool, ClassroomProps.Xf(V(LeftX + 2.36f + 0.012f, 2.15f, 0f), V(2.3f, 1.7f, 1f), V(0f, 90f, 0f)), false);
        }
        b.At(Vector3.Zero);
        b.Put(b.TopM, Pool(new Color("7f9fd2"), 0.22f), ClassroomProps.Xf(V(-2.62f, 0.005f, FarZ + 0.85f), V(1.5f, 1f, 1.7f)), false);

        // gaśnica: widać ją dopiero na szerokim ekranie
        b.At(V(RightX - 0.09f, 0.62f, 0.42f));
        b.Round(V(0.13f, 0.34f, 0.13f), Palette.Red, V(0f, 0.17f, 0f));
        b.Ball(0.128f, Palette.Red, V(0f, 0.34f, 0f));
        b.Round(V(0.04f, 0.08f, 0.04f), Palette.Ink, V(0f, 0.43f, 0f));
        b.Tube(V(0f, 0.45f, 0f), V(-0.02f, 0.47f, 0.09f), 0.009f, Palette.Ink);
    }

    /// Miękka plama światła na ścianie albo podłodze.
    static StandardMaterial3D Pool(Color c, float power)
    {
        var tex = ShopItems.Tex(64, 64, (x, y) =>
        {
            float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f, k = Mathf.Max(0f, 1f - Mathf.Sqrt(dx * dx + dy * dy));
            return Colors.Black.Lerp(Colors.White, k * k * (3f - 2f * k));
        });
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoTexture = tex,
            AlbedoColor = new Color(c, power),
        };
    }

    /// Lastryko w metrowych polach z cienką listwą.
    static StandardMaterial3D Terrazzo(float w, float l)
    {
        const int N = 192;
        var r = new Random(8);
        Color[] tint = { new("e9dfca"), new("7d5f4a"), new("c9b698"), new("5f5a52"), new("b98a66") };
        var chips = new (float x, float y, float r, Color c)[80];
        for (int i = 0; i < chips.Length; i++) chips[i] = ((float)r.NextDouble() * N, (float)r.NextDouble() * N, 1.6f + 3.2f * (float)r.NextDouble(), tint[r.Next(tint.Length)]);
        var tex = ShopItems.Tex(N, N, (x, y) =>
        {
            if (x < 2 || y < 2) return new Color("6f5f4c");
            foreach (var c in chips)
            {
                float dx = x - c.x, dy = y - c.y;
                if (Mathf.Abs(dx) + Mathf.Abs(dy) * 0.8f < c.r) return c.c;
            }
            return new Color("a4957f");
        });
        return ShopItems.TexMat(tex, V(w, l, 1f), 0.42f);
    }

    /// Drzwi sali na ścianie x = LeftX (lokalne +Z patrzy na korytarz).
    void Door(ClassroomProps.Batch b, Vector3 foot, string number)
    {
        Color leaf = new("96683c"), panel = new("a87746");
        b.At(foot, 90f);
        for (int i = -1; i <= 1; i += 2) b.Box(V(0.09f, 2.14f, 0.06f), Cream, V(i * 0.515f, 1.07f, 0.02f));
        b.Box(V(1.12f, 0.09f, 0.06f), Cream, V(0f, 2.10f, 0.02f));
        b.Box(V(0.94f, 2.05f, 0.03f), leaf, V(0f, 1.03f, 0.01f));
        b.Box(V(0.66f, 0.74f, 0.012f), panel, V(0f, 0.58f, 0.028f));
        b.Box(V(0.66f, 0.78f, 0.012f), panel, V(0f, 1.48f, 0.028f));
        b.Tube(V(0.38f, 1.05f, 0.07f), V(0.27f, 1.05f, 0.07f), 0.011f, Palette.MetalLight);
        b.Box(V(0.045f, 0.19f, 0.012f), Palette.MetalLight, V(0.39f, 1.03f, 0.03f));
        b.Box(V(0.20f, 0.12f, 0.012f), Palette.Paper, V(0f, 1.66f, 0.040f), default, false);
        ShopItems.Write(this, number, 0.09f, Palette.Ink, b.Origin * V(0f, 1.66f, 0.049f), V(0f, 90f, 0f));
    }

    void NoticeBoard(ClassroomProps.Batch b, Vector3 at)
    {
        b.At(at, 90f);
        b.Box(V(1.30f, 0.86f, 0.03f), Palette.WoodDark, V(0f, 0f, 0.015f));
        b.Box(V(1.22f, 0.78f, 0.012f), new Color("b98d5c"), V(0f, 0f, 0.028f));
        (float x, float y, float w, float h, Color c, float turn)[] notes =
        {
            (-0.42f, 0.16f, 0.26f, 0.34f, Palette.Paper, 2f), (-0.08f, 0.20f, 0.30f, 0.21f, new("f1dc8f"), -3f), (0.32f, 0.10f, 0.30f, 0.42f, Palette.Paper, 1f),
            (-0.40f, -0.22f, 0.22f, 0.20f, new("bcd6e2"), -4f), (-0.07f, -0.14f, 0.24f, 0.32f, Cream, 3f), (0.36f, -0.26f, 0.20f, 0.14f, new("efb8a8"), 5f),
        };
        foreach (var n in notes)
        {
            b.Box(V(n.w, n.h, 0.003f), n.c, V(n.x, n.y, 0.036f), V(0f, 0f, n.turn), false);
            b.Ball(0.020f, Palette.Red, V(n.x, n.y + n.h * 0.42f, 0.041f), false);
            for (int i = 0; i < 4; i++)
                b.Box(V(n.w * (0.72f - 0.12f * (i % 2)), 0.010f, 0.002f), new Color("8d897f"), V(n.x, n.y + n.h * (0.20f - i * 0.15f), 0.038f), V(0f, 0f, n.turn), false);
        }
    }

    // ================= budka =================

    const float Half = 1.2f;      // połowa szerokości okienka

    void BuildBooth(ClassroomProps.Batch b)
    {
        b.At(Vector3.Zero);
        // korpus: tył, lewy bok, część w głębi ściany po prawej, strop
        b.Slab(BoothL, InnerR + Wall, -0.2f, Ceil, BackZ - Wall, BackZ, InsideB);
        b.Slab(BoothL, BoothL + 0.09f, -0.2f, 2.58f, BackZ, -0.06f, InsideB);
        b.Slab(InnerR, InnerR + Wall, -0.2f, Ceil, BackZ, 0f, InsideB);
        b.Slab(RightX, InnerR + Wall, -0.2f, Ceil, -Wall, 0f, InsideB);
        b.Slab(BoothL, InnerR + Wall, 2.56f, Ceil, BackZ, -Wall, Inside);
        Color[] shell = { Plank, PlankB, PlankC, Plank, PlankC, PlankB, Plank };
        for (int i = 0; i < 21; i++)                                                                  // deski na tylnej ścianie
            b.Box(V(0.162f, 1.75f, 0.014f), i % 3 == 0 ? InsideB : Inside, V(-1.15f + i * 0.168f, 1.68f, BackZ + 0.006f));
        for (int i = 0; i < 9; i++)                                                                   // lewy bok od korytarza
            b.Box(V(0.016f, 2.50f, 0.172f), shell[i % shell.Length], V(BoothL - 0.008f, 1.27f, -0.14f - i * 0.176f));

        // front pod ladą
        for (int i = 0; i < 16; i++)
            b.Box(V(0.160f, 0.88f, 0.03f), shell[(i * 3) % shell.Length], V(-1.2375f + i * 0.165f, 0.51f, -0.02f));
        b.Slab(BoothL, RightX, 0f, 0.09f, -0.05f, 0.01f, Palette.WoodDark);

        // słupki, belka z szyldem, daszek
        for (int i = -1; i <= 1; i += 2)
        {
            b.Box(V(0.12f, 2.50f, 0.13f), PlankC, V(i * (Half + 0.06f), 1.25f, -0.005f));
            b.Box(V(0.026f, 1.16f, 0.145f), Palette.WoodDark, V(i * (Half + 0.004f), 1.62f, -0.005f), default, false);
        }
        b.Slab(Half + 0.12f, RightX, 0f, 2.53f, -0.06f, 0.03f, Palette.WoodDark);
        b.Slab(-Half, Half, 2.20f, 2.53f, -0.05f, 0.03f, Palette.WoodDark);
        b.Box(V(2.34f, 0.27f, 0.02f), new Color("27504a"), V(0f, 2.365f, 0.04f));
        b.Slab(-1.42f, RightX, 2.53f, 2.59f, -0.10f, 0.20f, Palette.WoodDark);
        ShopItems.Write(this, "SKLEPIK", 0.185f, new Color("f3c766"), V(-0.46f, 2.362f, 0.053f), Vector3.Zero);
        ShopItems.Write(this, "u pani Krysi", 0.072f, Palette.Paper, V(0.36f, 2.345f, 0.053f), V(0f, 0f, 3f));

        // falbanka z płótna
        const int scallops = 16;
        const float sw = 2f * Half / scallops;
        for (int i = 0; i < scallops; i++)
        {
            var c = i % 2 == 0 ? Palette.Red : Cream;
            float x = -Half + (i + 0.5f) * sw;
            b.Box(V(sw, 0.075f, 0.010f), c, V(x, 2.1925f, 0.068f), V(-6f, 0f, 0f));
            b.Round(V(sw, 0.010f, 0.105f), c, V(x, 2.155f, 0.072f), V(84f, 0f, 0f));
        }
        BuildBulbs();

        // półki na tylnej ścianie
        foreach (float y in ShelfY)
        {
            b.Slab(-1.23f, 1.38f, y - 0.028f, y, BackZ + 0.01f, BackZ + 0.27f, PlankC);
            b.Slab(-1.23f, 1.38f, y - 0.034f, y + 0.004f, BackZ + 0.262f, BackZ + 0.274f, Palette.WoodDark, false);
            for (int i = 0; i < 7; i++) b.Box(V(0.062f, 0.030f, 0.003f), Palette.Paper, V(-1.02f + i * 0.36f, y - 0.018f, BackZ + 0.276f), V(-6f, 0f, (i * 5 % 3 - 1) * 3f), false);
        }
        foreach (float x in new[] { -1.215f, 1.365f }) b.Slab(x, x + 0.026f, 0.95f, 2.40f, BackZ + 0.01f, BackZ + 0.27f, PlankB);

        // goła żarówka za plecami pani Krysi, tam gdzie stoi światło wypełniające
        b.Tube(V(0.38f, 2.24f, -1.00f), V(0.38f, 2.56f, -1.00f), 0.005f, Palette.Ink, false);
        b.Round(V(0.034f, 0.045f, 0.034f), Palette.Ink, V(0.38f, 2.245f, -1.00f), default, false);
        b.Put(b.BallM, MeshKit.Mat(new Color("ffd08a"), 0.5f, 0f, 2.6f), ClassroomProps.Xf(V(0.38f, 2.195f, -1.00f), V(0.060f, 0.075f, 0.060f)), false);

        // lampa nad ladą
        _lamp = MeshKit.Pivot(this, V(0.17f, 2.60f, 0.46f), "Klosz");
        var l = new ClassroomProps.Batch();
        l.Tube(V(0f, -0.14f, 0f), V(0f, 0.50f, 0f), 0.006f, Palette.Ink, false);
        var shade = new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.20f, Height = 0.13f, RadialSegments = 32, Rings = 1, CapBottom = false };
        l.Put(shade, MeshKit.Mat(new Color("2f6b57"), 0.35f), new Transform3D(Godot.Basis.Identity, V(0f, -0.205f, 0f)), false);
        l.Round(V(0.41f, 0.012f, 0.41f), new Color("1f4a3c"), V(0f, -0.268f, 0f), default, false);
        l.Round(V(0.385f, 0.004f, 0.385f), Cream, V(0f, -0.2745f, 0f), default, false);
        l.Put(l.BallM, MeshKit.Mat(new Color("ffe0a6"), 0.5f, 0f, 3f), ClassroomProps.Xf(V(0f, -0.272f, 0f), V(0.15f, 0.085f, 0.15f)), false);
        l.Flush(_lamp);
    }

    static readonly float[] ShelfY = { 1.354f, 1.714f, 2.054f };

    /// Lampki na drucie w czterech łukach.
    void BuildBulbs()
    {
        Color[] c = { new("ffb347"), new("ff6a4d"), new("7fd6b0") };
        for (int i = 0; i < 3; i++) _bulbs[i] = MeshKit.NewMat(c[i], 0.5f, 0f, 2f);
        var wire = new Vector3[49];
        var b = new ClassroomProps.Batch();
        for (int i = 0; i < wire.Length; i++)
        {
            float u = i / 48f, sag = Mathf.PosMod(u * 4f, 1f);
            wire[i] = V(Mathf.Lerp(-1.26f, 1.26f, u), 2.232f - 0.26f * sag * (1f - sag), 0.098f);
            if (i % 2 == 0 || i % 12 == 0) continue;
            b.Put(b.BallM, _bulbs[i / 2 % 3], ClassroomProps.Xf(wire[i] + V(0f, -0.020f, 0.002f), V(0.024f, 0.034f, 0.024f)), false);
            b.Round(V(0.012f, 0.012f, 0.012f), Palette.Ink, wire[i] + V(0f, -0.003f, 0.002f), default, false);
        }
        MeshKit.Add(this, ShopItems.Rope(wire, _ => 0.0028f, 5), MeshKit.Mat(Palette.Ink), Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        b.Flush(this);
    }

    // ================= lada i towary =================

    void BuildCounter(ClassroomProps.Batch b)
    {
        b.At(Vector3.Zero);
        const float z0 = -0.45f, z1 = 0.42f, w = 2.68f, cx = 0.02f;
        b.Box(V(w, 0.048f, z1 - z0), Palette.Wood, V(cx, CounterY - 0.025f, (z0 + z1) * 0.5f));
        b.Put(b.TopM, ClassroomProps.DeskTopMaterial(), ClassroomProps.Xf(V(cx, CounterY, (z0 + z1) * 0.5f), V(w, 1f, z1 - z0)), false);
        b.Tube(b.RoundM, V(cx - w * 0.5f, CounterY - 0.025f, z1), V(cx + w * 0.5f, CounterY - 0.025f, z1), 0.025f, MeshKit.Mat(Palette.WoodDark, 0.6f));
        foreach (float x in new[] { -1.05f, 0.02f, 1.09f }) b.Box(V(0.05f, 0.30f, 0.05f), Palette.WoodDark, V(x, 0.82f, 0.13f), V(-48f, 0f, 0f));

        for (int i = 0; i < _slots.Length; i++)
        {
            var id = (ItemId)i;
            bool high = i % 2 == 1;                                   // co drugi wyżej i głębiej, więc nic nic nie zasłania
            var foot = V((i - 2.5f) * Step, CounterY, high ? -0.07f : 0.17f);
            float h = ShopItems.Stand(b, id, foot, high);
            var s = _slots[i] = new Slot { Base = foot + V(0f, h, 0f) };
            s.Node = ShopItems.Make(this, id);
            s.Node.Position = s.Base;

            // karteczka z ceną: na licu skrzynki albo oparta przed podstawką
            var card = high ? V(foot.X, CounterY + 0.064f, foot.Z + 0.132f) : V(foot.X, CounterY + 0.052f, foot.Z + 0.176f);
            float back = high ? 0f : -16f, tilt = (i * 7 % 5 - 2) * 1.1f;
            b.At(Vector3.Zero);
            b.Box(V(0.205f, 0.100f, 0.004f), Palette.Paper, card, V(back, 0f, tilt));
            b.Box(V(0.205f, 0.008f, 0.0060f), Palette.Red, card + V(0f, 0.040f, high ? 0f : -0.0115f), V(back, 0f, tilt), false);
            s.Price = ShopItems.Write(this, "", 0.066f, Palette.Red, card + V(0f, -0.004f, 0.0045f), V(back, 0f, tilt));
        }

        // miseczka na drobne i dzwonek
        b.At(V(0.5f * Step, CounterY, 0.30f));
        b.Round(V(0.150f, 0.012f, 0.150f), new Color("27504a"), V(0f, 0.006f, 0f));
        b.Round(V(0.128f, 0.003f, 0.128f), new Color("3a6b63"), V(0f, 0.0125f, 0f), default, false);
        for (int i = 0; i < 6; i++) b.Round(V(0.030f, 0.004f, 0.030f), i % 2 == 0 ? new Color("d8b765") : Palette.MetalLight, V(0.032f * Mathf.Sin(i * 2.1f), 0.016f + 0.003f * (i % 2), 0.032f * Mathf.Cos(i * 2.1f)), V(i % 3 * 4f, 0f, 0f), false);
        b.At(V(2.5f * Step, CounterY, 0.29f));
        b.Round(V(0.100f, 0.012f, 0.100f), Palette.Ink, V(0f, 0.006f, 0f));
        b.Put(b.BallM, MeshKit.Mat(new Color("d8b765"), 0.28f, 0.4f), ClassroomProps.Xf(V(0f, 0.018f, 0f), V(0.088f, 0.070f, 0.088f)));
        b.Ball(0.014f, Palette.Ink, V(0f, 0.057f, 0f), false);

        Notice(b, V(-0.62f, 0.815f, 0.452f), new Vector2(0.62f, 0.29f), -1.6f, "Reklamacji\nnie uwzględnia się\npo dzwonku", 0.056f, Palette.Ink);
        Notice(b, V(0.60f, 0.850f, 0.452f), new Vector2(0.54f, 0.21f), 2.2f, "Nie wydaję\nreszty z miłości", 0.056f, new Color("1f2f6b"));
    }

    /// Kartka przyklejona do krawędzi lady.
    void Notice(ClassroomProps.Batch b, Vector3 at, Vector2 size, float tilt, string text, float h, Color ink)
    {
        b.At(Vector3.Zero);
        b.Box(V(size.X, size.Y, 0.003f), Palette.Paper, at, V(0f, 0f, tilt));
        for (int i = -1; i <= 1; i += 2)
            b.Box(V(0.085f, 0.030f, 0.004f), new Color("e7dca6"), at + V(i * size.X * 0.42f, size.Y * 0.47f, 0.001f), V(0f, 0f, i * 28f), false);
        ShopItems.Write(this, text, h, ink, at + V(0f, -0.006f, 0.0035f), V(0f, 0f, tilt));
    }

    // ================= towar na półkach =================

    void BuildStock(ClassroomProps.Batch b)
    {
        var r = new Random(14);
        float R(float lo, float hi) => lo + (hi - lo) * (float)r.NextDouble();
        Color Any() => Palette.Clothes[r.Next(Palette.Clothes.Length)];
        const float z = BackZ + 0.14f;
        float a = ShelfY[0], m = ShelfY[1], t = ShelfY[2];

        void Notebooks(float x0, float x1, float y)                                                 // grzbietami do klienta
        {
            b.At(Vector3.Zero);
            for (float x = x0; x < x1;)
            {
                float w = R(0.016f, 0.034f), h = R(0.19f, 0.245f);
                var c = Any();
                b.Box(V(w, h, 0.16f), c, V(x + w * 0.5f, y + h * 0.5f, z + 0.01f));
                b.Box(V(w + 0.001f, 0.030f, 0.002f), Palette.Paper, V(x + w * 0.5f, y + h * 0.72f, z + 0.091f), default, false);
                x += w + 0.002f;
            }
        }
        void Stack(float x, float y, int n)
        {
            for (int i = 0; i < n; i++) ClassroomProps.Book(b, V(x, y + i * 0.024f, z), 90f + R(-9f, 9f), Any(), 0.024f);
        }
        void Thermos(float x, float y, Color c)
        {
            b.At(V(x, y, z));
            b.Round(V(0.088f, 0.170f, 0.088f), c, V(0f, 0.085f, 0f));
            b.Round(V(0.090f, 0.014f, 0.090f), Palette.MetalLight, V(0f, 0.022f, 0f), default, false);
            b.Round(V(0.074f, 0.020f, 0.074f), Palette.MetalLight, V(0f, 0.180f, 0f));
            b.Round(V(0.070f, 0.056f, 0.070f), c.Darkened(0.25f), V(0f, 0.216f, 0f));
            b.Tube(V(0.044f, 0.145f, 0.02f), V(0.066f, 0.125f, 0.03f), 0.007f, Palette.Ink);
            b.Tube(V(0.066f, 0.125f, 0.03f), V(0.066f, 0.065f, 0.03f), 0.007f, Palette.Ink);
            b.Tube(V(0.066f, 0.065f, 0.03f), V(0.044f, 0.045f, 0.02f), 0.007f, Palette.Ink);
        }
        void Pens(float x, float y, Color cup)
        {
            b.At(V(x, y, z + 0.02f));
            b.Round(V(0.082f, 0.105f, 0.082f), cup, V(0f, 0.0525f, 0f));
            for (int i = 0; i < 9; i++)
            {
                float g = i * 2.4f, sx = Mathf.Sin(g), sz = Mathf.Cos(g), h = R(0.17f, 0.21f);
                b.Tube(V(sx * 0.018f, 0.05f, sz * 0.018f), V(sx * 0.046f, h, sz * 0.040f), 0.0052f, Any());
            }
        }
        var glass = MeshKit.NewMat(new Color(0.86f, 0.95f, 1f, 0.20f), 0.05f);
        void Jar(float x, float y, Color candy)
        {
            b.At(V(x, y, z));
            for (int i = 0; i < 22; i++)
            {
                float g = i * 2.4f, q = 0.040f * Mathf.Sqrt((i % 7 + 0.5f) / 7f);
                b.Ball(0.032f, i % 3 == 0 ? candy.Lightened(0.3f) : candy, V(Mathf.Sin(g) * q, 0.018f + i / 7 * 0.030f + R(0f, 0.008f), Mathf.Cos(g) * q), false);
            }
            b.Put(b.RoundM, glass, ClassroomProps.Xf(V(0f, 0.078f, 0f), V(0.128f, 0.156f, 0.128f)), false);
            b.Round(V(0.112f, 0.026f, 0.112f), Palette.Red, V(0f, 0.168f, 0f));
        }

        // dolna półka
        Pens(-1.12f, a, Palette.Clothes[1]);
        Pens(-1.01f, a, Palette.Clothes[2]);
        Thermos(-0.86f, a, new Color("3d6f8e"));
        Thermos(-0.72f, a, new Color("c8553d"));
        Thermos(-0.58f, a, new Color("5f7f56"));
        Notebooks(-0.46f, 0.52f, a);
        Buns(b, V(0.98f, a, z));

        // środkowa: kot śpi pośrodku lewej części (BuildCat)
        Notebooks(-1.16f, -0.92f, m);
        Jar(-0.20f, m, new Color("e88aa0"));
        Jar(-0.05f, m, new Color("7fae5a"));
        Radio(b, V(0.92f, m, z));
        Thermos(1.20f, m, new Color("e0a63a"));

        // górna
        Stack(-1.02f, t, 5);
        Stack(-0.78f, t, 3);
        b.At(V(-0.40f, t, z), 6f);
        b.Box(V(0.30f, 0.16f, 0.18f), new Color("b08b5c"), V(0f, 0.08f, 0f));
        b.Box(V(0.05f, 0.161f, 0.181f), new Color("d9c08f"), V(0f, 0.0805f, 0f), default, false);
        Pens(-0.12f, t, Palette.Clothes[7]);
        Jar(0.72f, t, new Color("eab04a"));
        Notebooks(0.84f, 1.14f, t);
        Thermos(1.26f, t, new Color("7d5a86"));

        Cables(b);
        Calendar(b, V(1.80f, 1.90f, BackZ + 0.016f));
    }

    /// Taca drożdżówek z serem i z dżemem.
    void Buns(ClassroomProps.Batch b, Vector3 at)
    {
        b.At(at);
        b.Box(V(0.62f, 0.012f, 0.23f), Palette.MetalLight, V(0f, 0.012f, 0.005f));
        b.Box(V(0.58f, 0.003f, 0.21f), Palette.Paper, V(0f, 0.0195f, 0.005f), default, false);
        for (int i = 0; i < 10; i++)
        {
            int row = i / 5;
            var p = V(-0.232f + (i % 5) * 0.116f, 0.046f + row * 0.004f, 0.062f - row * 0.105f);
            bool jam = (i + row) % 2 == 0;
            b.Put(b.BallM, MeshKit.Mat(i % 3 == 0 ? new Color("c07a35") : new Color("cf8d45"), 0.55f), ClassroomProps.Xf(p, V(0.112f, 0.064f, 0.100f), V(0f, i * 23f, 0f)));
            b.Put(b.BallM, MeshKit.Mat(jam ? new Color("a5262c") : new Color("f3e3a6"), jam ? 0.25f : 0.8f), ClassroomProps.Xf(p + V(0f, 0.022f, 0.006f), V(0.060f, 0.030f, 0.054f)), false);
            for (int k = 0; k < 4; k++)                                                             // kruszonka
                b.Box(V(0.010f, 0.007f, 0.009f), Cream, p + V(0.034f * Mathf.Sin(k * 1.7f + i), 0.030f, 0.030f * Mathf.Cos(k * 1.7f + i)), V(0f, k * 40f, 12f), false);
        }
        b.Box(V(0.170f, 0.066f, 0.004f), new Color("f1dc8f"), V(0.02f, 0.030f, 0.132f), V(-10f, 0f, 2f), false);
        ShopItems.Write(this, "wczorajsze", 0.030f, Palette.Ink, at + V(0.02f, 0.029f, 0.1365f), V(-10f, 0f, 2f));
    }

    static void Radio(ClassroomProps.Batch b, Vector3 at)
    {
        b.At(at, -7f);
        b.Box(V(0.270f, 0.155f, 0.095f), new Color("7a3b34"), V(0f, 0.080f, 0f));
        b.Box(V(0.250f, 0.135f, 0.004f), new Color("e3d3ac"), V(0f, 0.080f, 0.048f), default, false);
        b.Round(V(0.110f, 0.006f, 0.110f), new Color("4a2f22"), V(-0.062f, 0.080f, 0.051f), V(90f, 0f, 0f), false);
        for (int i = 0; i < 5; i++) b.Box(V(0.092f - 0.016f * Mathf.Abs(i - 2), 0.004f, 0.003f), new Color("8a6a48"), V(-0.062f, 0.052f + i * 0.014f, 0.055f), default, false);
        b.Box(V(0.098f, 0.032f, 0.004f), MeshKit.Mat(new Color("ffcf7a"), 0.5f, 0f, 0.9f), V(0.062f, 0.112f, 0.051f), default, false);
        b.Box(V(0.003f, 0.030f, 0.004f), Palette.Red, V(0.075f, 0.112f, 0.053f), default, false);
        for (int i = 0; i < 2; i++) b.Round(V(0.030f, 0.014f, 0.030f), Palette.Ink, V(0.038f + i * 0.050f, 0.056f, 0.055f), V(90f, 0f, 0f), false);
        b.Tube(V(0.115f, 0.155f, -0.02f), V(0.195f, 0.335f, -0.03f), 0.003f, Palette.MetalLight, false);
    }

    /// Zwinięte kable na haczykach pod kalendarzem.
    static void Cables(ClassroomProps.Batch b)
    {
        Color[] c = { Palette.Ink, new("e4ded0"), new("e0762f") };
        for (int i = 0; i < 3; i++)
        {
            b.At(V(1.545f + i * 0.215f, 1.440f, BackZ + 0.045f));
            var m = MeshKit.Mat(c[i], 0.6f);
            for (int k = 0; k < 3; k++)
                b.Put(b.HandleM, m, ClassroomProps.Xf(V(0.004f * (k - 1), -0.006f * k, -0.012f + 0.014f * k), V(0.185f - 0.010f * k, 0.085f, 0.205f - 0.008f * k), V(90f, 0f, 0f)));
            b.Box(V(0.030f, 0.050f, 0.050f), c[i].Lightened(0.12f), V(0f, -0.012f, 0.006f), V(0f, 0f, 8f));
            b.Box(V(0.032f, 0.044f, 0.022f), m, V(0.055f, -0.120f, 0.010f), V(0f, 0f, 14f));
            b.Tube(V(0f, 0.094f, -0.03f), V(0f, 0.094f, 0.045f), 0.005f, Palette.MetalLight);
        }
    }

    void Calendar(ClassroomProps.Batch b, Vector3 at)
    {
        b.At(at);
        b.Box(V(0.430f, 0.560f, 0.006f), Palette.Paper, Vector3.Zero);
        // obrazek: góry o zachodzie
        b.Box(V(0.400f, 0.230f, 0.002f), new Color("f0a860"), V(0f, 0.145f, 0.004f), default, false);
        b.Round(V(0.074f, 0.002f, 0.074f), new Color("fff0c0"), V(0.085f, 0.170f, 0.0052f), V(90f, 0f, 0f), false);
        b.Box(V(0.112f, 0.112f, 0.001f), new Color("7a6a8e"), V(-0.095f, 0.075f, 0.0062f), V(0f, 0f, 45f), false);
        b.Box(V(0.080f, 0.080f, 0.001f), new Color("5f5478"), V(0.020f, 0.068f, 0.0068f), V(0f, 0f, 45f), false);
        b.Box(V(0.400f, 0.062f, 0.003f), new Color("3f5a48"), V(0f, 0.052f, 0.0066f), default, false);
        for (int i = 0; i < 31; i++)
        {
            int day = i + 1, col = day % 7, row = day / 7;
            b.Box(V(0.034f, 0.024f, 0.001f), i < 18 ? new Color("cfc6b2") : col == 6 ? new Color("e7a79c") : new Color("e6decb"), V(-0.162f + col * 0.054f, -0.090f - row * 0.036f, 0.0042f), default, false);
        }
        b.Box(V(0.044f, 0.034f, 0.0012f), Palette.Red, V(-0.162f + 5 * 0.054f, -0.090f - 2 * 0.036f, 0.0040f), default, false);     // okienko z dzisiejszą datą
        b.Tube(V(-0.10f, 0.280f, 0f), V(0f, 0.350f, 0f), 0.003f, Palette.Ink, false);
        b.Tube(V(0.10f, 0.280f, 0f), V(0f, 0.350f, 0f), 0.003f, Palette.Ink, false);
        ShopItems.Write(this, "GRUDZIEŃ", 0.052f, Palette.Red, at + V(0f, -0.022f, 0.0062f), Vector3.Zero);
        ShopItems.Write(this, "byle do ferii", 0.027f, Palette.Ink, at + V(0f, -0.258f, 0.0062f), V(0f, 0f, 2f));
    }

    // ================= kot =================

    Node3D _catBody = null!, _catTail = null!;
    readonly Node3D[] _catEar = new Node3D[2];
    float _twitchIn = 2f, _twitch;

    void BuildCat()
    {
        Color fur = new("dc8f42"), dark = new("b5662a"), cream = new("f6e3c4"), pink = new("e39a90");
        var cat = MeshKit.Pivot(this, V(-0.58f, ShelfY[1], BackZ + 0.145f), "Kot");
        _catBody = MeshKit.Pivot(cat, Vector3.Zero, "Grzbiet");
        MeshKit.Ball(_catBody, V(0.390f, 0.172f, 0.230f), fur, V(0.010f, 0.080f, 0f));
        MeshKit.Ball(_catBody, V(0.190f, 0.158f, 0.190f), fur, V(0.110f, 0.074f, 0.028f));
        var stripe = MeshKit.Mat(dark);
        for (int i = 0; i < 5; i++)
        {
            float x = -0.070f + i * 0.050f, k = Mathf.Sqrt(1f - Mathf.Pow((x - 0.010f) / 0.195f, 2f));
            var arc = new Vector3[9];
            for (int n = 0; n < arc.Length; n++)
            {
                float g = Mathf.Lerp(-0.7f, 1.25f, n / 8f);
                arc[n] = V(x + 0.010f * g, 0.080f + 0.0865f * k * Mathf.Cos(g), 0.1155f * k * Mathf.Sin(g));
            }
            MeshKit.Add(_catBody, ShopItems.Rope(arc, s => 0.0085f * (1.1f - Mathf.Abs(2f * s - 1f)), 6), stripe, Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        var head = MeshKit.Pivot(cat, V(-0.150f, 0.068f, 0.070f), "Leb");
        head.RotationDegrees = V(6f, 10f, 9f);
        var b = new ClassroomProps.Batch();
        b.Put(b.BallM, MeshKit.Mat(fur), ClassroomProps.Xf(Vector3.Zero, V(0.150f, 0.126f, 0.130f)));
        b.Put(b.BallM, MeshKit.Mat(cream), ClassroomProps.Xf(V(-0.016f, -0.022f, 0.052f), V(0.044f, 0.034f, 0.036f)), false);
        b.Put(b.BallM, MeshKit.Mat(cream), ClassroomProps.Xf(V(0.016f, -0.022f, 0.052f), V(0.044f, 0.034f, 0.036f)), false);
        b.Put(b.BallM, MeshKit.Mat(pink), ClassroomProps.Xf(V(0f, -0.007f, 0.070f), V(0.016f, 0.011f, 0.010f)), false);
        for (int i = -1; i <= 1; i++) b.Box(V(0.009f, 0.004f, 0.030f), stripe, V(i * 0.018f, 0.054f - 0.003f * Mathf.Abs(i), 0.030f), V(28f, i * 8f, 0f), false);
        for (int i = -1; i <= 1; i += 2)
            for (int k = 0; k < 2; k++)
                b.Tube(V(i * 0.026f, -0.020f - k * 0.007f, 0.064f), V(i * 0.092f, -0.012f - k * 0.020f, 0.058f), 0.0009f, Palette.Paper, false);
        b.Flush(head);
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f;
            // zamknięte oko: łuk końcami w górę
            var lid = new Vector3[7];
            for (int i = 0; i < lid.Length; i++) { float q = i / 3f - 1f; lid[i] = V(s * 0.032f + q * 0.015f, 0.006f + 0.006f * q * q, 0.0605f - 0.004f * q * s); }
            MeshKit.Add(head, ShopItems.Rope(lid, _ => 0.0025f, 5), MeshKit.Mat(Palette.Ink), Vector3.Zero);
            _catEar[k] = MeshKit.Pivot(head, V(s * 0.044f, 0.046f, 0.006f), "Ucho");
            MeshKit.Cyl(_catEar[k], 0.002f, 0.029f, 0.052f, fur, V(0f, 0.020f, 0f), null, 4);
            MeshKit.Cyl(_catEar[k], 0.001f, 0.018f, 0.036f, pink, V(0f, 0.016f, 0.0085f), null, 4);
        }
        MeshKit.Ball(cat, V(0.080f, 0.036f, 0.046f), cream, V(-0.075f, 0.018f, 0.108f), V(0f, 20f, 0f));

        _catTail = MeshKit.Pivot(cat, V(0.185f, 0.034f, 0.02f), "Ogon");
        var tail = ShopItems.Smooth(18, Vector3.Zero, V(0.020f, -0.004f, 0.070f), V(-0.050f, -0.010f, 0.112f), V(-0.150f, -0.010f, 0.108f), V(-0.215f, -0.002f, 0.092f));
        MeshKit.Add(_catTail, ShopItems.Rope(tail, s => 0.0215f - 0.006f * s, 10), MeshKit.Mat(fur), Vector3.Zero);
        MeshKit.Ball(_catTail, V(0.046f, 0.035f, 0.034f), cream, tail[^1]);
    }

    void PoseCat(float dt)
    {
        float breath = Mathf.Sin(_time * 1.35f);
        _catBody.Scale = V(1f + 0.008f * breath, 1f + 0.040f * breath, 1f + 0.012f * breath);
        _twitchIn -= dt;
        if (_twitchIn <= 0f) { _twitchIn = 2.5f + 4f * (float)_vis.NextDouble(); _twitch = 0.45f; }
        _twitch = Mathf.Max(0f, _twitch - dt);
        _catEar[0].RotationDegrees = V(-8f, 0f, 16f + 40f * _twitch * Mathf.Sin(_twitch * 48f));
        _catEar[1].RotationDegrees = V(-8f, 0f, -16f);
        _catTail.RotationDegrees = V(0f, 3.5f * Mathf.Sin(_time * 0.8f) * Mathf.Max(0f, Mathf.Sin(_time * 0.23f)), 0f);
    }
}
