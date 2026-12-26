using Godot;
using System;

namespace OstatniaLawka;

// Warianty zwykłej lekcji z dymem. Mechanika: snop rzutnika odsłania chmurę w jednym rzędzie ławek.
// Termodynamika: para z czajnika zasłania ławki. Automatyka: detektor hałasu zbiera podejrzenia, a prowadzący robi kontrole.
// Stan liczy gospodarz po Breathe, reszta dostaje 32 bajty migawki.
internal sealed partial class LessonMatch
{
    public const byte ActDevice = 80, ActPupil = 81;          // R prowadzącego i R studenta
    public const byte Mechanika = 1, Termodynamika = 4, Automatyka = 5;
    public const float LampTime = 18f, BoilTime = 14f, ScanTime = 12f, CoverOn = 0.5f, Inspectable = 0.5f, KettleReach = 2.7f;
    const float AutoLamp = 12f;              // w kooperacji nikt nie gasi lampy ręcznie, więc świeci krócej
    public static readonly Vector2 KettleAt = new(Layout.KettlePos.X, Layout.KettlePos.Z);

    public byte CMode;                       // rzutnik: rząd 1..3, czajnik i detektor: 1 = działa
    public byte CAux;                        // rzutnik: 1 = nieostry, czajnik: ile razy starczy wody
    public byte CEv, CLast;                  // licznik zdarzeń i ostatnie: rodzaj * 8 + ławka (4 = nikt)
    public float CT, CCool, CDazzle;         // czas pracy urządzenia, blokada, oślepienie prowadzącego
    // na ławkę: odsłonięty dym / zasłona z pary / podejrzenie, odpoczynek sztuczki, stukanie
    public readonly float[] CSus = new float[Seats], CWait = new float[Seats], CTap = new float[Seats];
    float _cBoard, _cBoil, _cAuto, _cWarm;   // _cWarm: lampa się rozgrzewa albo lustro obraca, snop jeszcze niczego nie zdradza
    const float WarmOn = 2.5f, WarmTurn = 1.2f, HazeSeen = 0.15f;

    public static int Lane(int seat) => Spots[seat].Col + 1;
    public bool Lit(int seat) => Course == Mechanika && CMode == Lane(seat) && CAux == 0;
    public bool NearKettle => Pos.DistanceTo(KettleAt) < KettleReach;
    static bool Dirty(Pupil p) => p.Lung > 0.02f || p.Has(Raised) || p.High + p.Low > 0.06f;
    Vector2 Flat(int seat) { var e = Eye(seat); return new Vector2(e.X, e.Z); }
    void Tell(int kind, int seat) { CLast = (byte)(kind * 8 + seat); CEv++; }
    /// Ekran jest opuszczony: na tablicy nie da się pisać.
    bool Screened => Course == Mechanika && CMode != 0;
    void Halt(float cool) { CMode = 0; CT = 0f; CCool = cool; _cAuto = Course == Mechanika ? Rand(25f, 45f) : Rand(14f, 26f); }

    public void CoursesStart()
    {
        CMode = 0;
        CAux = Course == Termodynamika ? (byte)(Coop ? 2 : 3) : (byte)0;
        CT = CCool = CDazzle = _cBoil = _cWarm = 0f;
        _cBoard = Board;
        _cAuto = Rand(8f, 14f);
        Array.Clear(CSus); Array.Clear(CWait); Array.Clear(CTap);
    }

    public void CoursesStep(float dt)
    {
        if (Course == 0) return;
        CCool = MathF.Max(0f, CCool - dt);
        CDazzle = MathF.Max(0f, CDazzle - dt);
        for (int i = 0; i < Seats; i++) { CWait[i] = MathF.Max(0f, CWait[i] - dt); CTap[i] = MathF.Max(0f, CTap[i] - dt); }
        if (CMode != 0 && (CT -= dt) <= 0f)
        {
            Halt(8f);
            if (Course == Mechanika) CAux = 0;
            Tell(2, Seats);
        }
        if (Screened && Job == JobBeam) { Halt(0f); CAux = 0; Tell(2, Seats); }     // zepsuty rzutnik nie świeci
        if (Coop) CoursesAuto(dt);
        switch (Course)
        {
            case Mechanika: Beam(dt); break;
            case Termodynamika: Steam(dt); break;
            case Automatyka: Listen(dt); break;
        }
    }

    /// Bez żywego prowadzącego urządzeniami steruje sala: rzutnik zagląda tam, gdzie prowadzący coś podejrzewa, detektor sam się uzbraja i kontroluje.
    void CoursesAuto(float dt)
    {
        _cAuto -= dt;
        if (Course == Mechanika)
        {
            if (CMode == 0 && !AutoFree(AutoLamp)) return;
            if (CAux != 0) { if (_cAuto <= 0f) CAux = 0; return; }
            if (_cAuto > 0f || CCool > 0f) return;
            int lane = 0;
            float top = -1f;
            for (int i = 0; i < Seats; i++)
            {
                var p = Class[i];
                float v = p.Active ? _aiSus[i] + Rand(0f, 0.5f) : -1f;
                if (v > top) { top = v; lane = Lane(i); }
            }
            if (lane == 0) return;
            if (CMode == 0) { CT = AutoLamp; Tell(1, Seats); }
            _cAuto = 6f;
            Point((byte)lane);
        }
        else if (Course == Automatyka)
        {
            if (CMode == 0 && _cAuto <= 0f && CCool <= 0f && AutoFree(ScanTime)) { CMode = 1; CT = ScanTime; Tell(1, Seats); }
            for (int i = 0; i < Seats; i++) if (CSus[i] >= 1f) Inspect(i);
        }
    }

    /// Urządzenie rusza samo tylko wtedy, gdy zdąży skończyć przed następnym wydarzeniem: nigdy dwa naraz.
    bool AutoFree(float time) => Job == JobDone && !Empty && (_nextJob == _jobCount || _untilJob > time + 2f);

    // Ekran zasłania tablicę, więc przy włączonym rzutniku pisanie stoi. W snopie widać nawet rzadki dym i ten spod ławki, ale dopiero gdy lampa się rozgrzeje.
    void Beam(float dt)
    {
        _cWarm = MathF.Max(0f, _cWarm - dt);
        if (CMode != 0) Board = MathF.Min(Board, _cBoard); else _cBoard = Board;
        if (CDazzle > 0f) Cooldown = MathF.Max(Cooldown, CDazzle);
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            float haze = Lit(i) && p.Active && _cWarm <= 0f ? p.High + p.Low : 0f;
            CSus[i] = MathF.Tanh(2.2f * haze);
            if (haze > HazeSeen) p.Hot = Linger;
        }
    }

    // Para gęstnieje przy oknie; wachlujący w parze student pcha ją do sąsiadów, a nad ławką bez gracza przechodzi sama. Z daleka prowadzący nic w niej nie widzi.
    void Steam(float dt)
    {
        _cBoil = Mathf.MoveToward(_cBoil, CMode, dt / (CMode != 0 ? 2f : 3f));
        Span<float> want = stackalloc float[Seats];
        for (int i = 0; i < Seats; i++) want[i] = _cBoil * Mathf.Clamp(1.35f - Flat(i).DistanceTo(KettleAt) / 3.4f, 0f, 1f);
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < Seats; i++)
            {
                if (want[i] < CoverOn || Class[i].Active && !Class[i].Has(Fanning)) continue;
                for (int j = 0; j < Seats; j++)
                    if (j != i && Chair(i).DistanceTo(Chair(j)) < 3.1f) want[j] = MathF.Max(want[j], 0.85f * want[i]);
            }
        for (int i = 0; i < Seats; i++)
        {
            CSus[i] = Mathf.MoveToward(CSus[i], want[i], 0.7f * dt);
            if (CSus[i] >= CoverOn && Flat(i).DistanceTo(Pos) >= Close) Class[i].Hot = 0f;
        }
    }

    // Uzbrojony detektor przypisuje hałas najgłośniejszej ławce. Czysty kolega może więc zagłuszyć palącego.
    void Listen(float dt)
    {
        int loud = -1;
        float top = 0.05f;
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            if (!p.Active) { CSus[i] = 0f; continue; }
            float n = (p.Has(Coughing) ? 1.2f : 0f) + (p.Has(Exhaling) && p.Lung > 0f ? p.Has(Ducked) ? 0.15f : 0.35f : 0f)
                + (p.Has(Fanning) ? 0.5f : 0f) + (p.Has(Inhaling) ? 0.1f : 0f) + (CTap[i] > 0f ? 0.8f : 0f);
            if (n > top) { top = n; loud = i; }
        }
        for (int i = 0; i < Seats; i++)
            CSus[i] = Mathf.Clamp(CSus[i] + (CMode != 0 && i == loud ? 0.5f * top : -0.04f) * dt, 0f, 1f);
    }

    /// Kontrola ławki: trafiona działa jak donos kapusia, chybiona restartuje detektor i odbiera prowadzącemu wskazania.
    void Inspect(int i)
    {
        var p = Class[i];
        bool hit = Dirty(p);
        CSus[i] = 0f;
        if (hit) { p.Told = 4f; if (Coop) p.Hot = 1.5f; }
        else { Halt(15f); Cooldown = MathF.Max(Cooldown, Penalty); }
        Tell(hit ? 5 : 6, i);
    }

    public void CoursesAct(int seat, byte code, byte value)
    {
        if (Course == 0 || Stage != Phase.Playing || Over) return;
        if (code == ActDevice && seat == Seats && !Coop && !Busy) Device(value);
        else if (code == ActPupil && (uint)seat < Seats && Class[seat].Active && CWait[seat] <= 0f) Trick(seat);
    }

    void Point(byte lane)
    {
        if (lane != CMode) _cWarm = CMode == 0 ? WarmOn : WarmTurn;
        CMode = lane;
    }

    void Device(byte value)
    {
        switch (Course)
        {
            case Mechanika:                  // pilot na biurku: value = rząd, na który patrzy prowadzący (0 = żaden)
                if (!AtDesk || value > 3 || Job == JobBeam) break;
                if (CAux != 0) { CAux = 0; Tell(1, Seats); }
                else if (CMode == 0) { if (value != 0 && CCool <= 0f) { Point(value); CT = LampTime; Tell(1, Seats); } }
                else if (value == 0 || value == CMode) { Halt(4f); Tell(2, Seats); }
                else Point(value);
                break;
            case Termodynamika:              // wtyczkę trzeba wyciągnąć osobiście
                if (CMode == 0 || !NearKettle) break;
                Halt(18f);
                Tell(9, Seats);
                break;
            case Automatyka:                 // 0 = uzbrój przy biurku, inaczej kontrola ławki value - 1
                if (value == 0) { if (AtDesk && CMode == 0 && CCool <= 0f) { CMode = 1; CT = ScanTime; Tell(1, Seats); } }
                else if (value <= Seats && State is not (Pose.Write or Pose.Back) && Class[value - 1].Active
                    && CSus[value - 1] >= Inspectable && Miss(value - 1, Head, LookDir(Yaw, Pitch)) < 0.6f) Inspect(value - 1);
                break;
        }
    }

    void Trick(int seat)
    {
        var p = Class[seat];
        switch (Course)
        {
            case Mechanika:
                if (CMode == 0) break;
                if (Lit(seat))
                {
                    // lusterko: zajączek ze snopu prosto w oczy prowadzącego
                    float yaw = Mathf.DegToRad(p.Yaw), pitch = Mathf.DegToRad(p.Pitch);
                    var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), -MathF.Cos(yaw) * MathF.Cos(pitch));
                    bool hit = dir.Dot((Head - Eye(seat)).Normalized()) > 0.95f;
                    if (hit) { CDazzle = 3f; if (Coop) Halt(8f); }
                    CWait[seat] = hit ? 14f : 4f;
                    Tell(hit ? 3 : 8, seat);
                }
                else if (CAux == 0 && Lane(seat) != CMode)
                {
                    CAux = 1;                // „Nieostre!”: snop nic nie pokazuje, dopóki prowadzący nie wyostrzy przy biurku
                    CWait[seat] = 20f;
                    _cAuto = 6f;
                    Tell(4, seat);
                }
                break;
            case Termodynamika:
                if (CMode != 0 || CCool > 0f || CAux == 0) break;
                CMode = 1; CT = BoilTime; CAux--;
                CWait[seat] = 2f;
                Tell(1, seat);
                break;
            case Automatyka:
                CTap[seat] = 3f;
                CWait[seat] = 9f;
                Tell(7, seat);
                break;
        }
    }

    static byte Unit8(float v) => (byte)Math.Clamp((int)MathF.Ceiling(v), 0, 255);

    public void CoursesPack(byte[] b, int at)
    {
        b[at] = CMode; b[at + 1] = Unit8(CT * 10f); b[at + 2] = Unit8(CCool * 10f); b[at + 3] = CAux;
        b[at + 4] = Unit8(CDazzle * 50f); b[at + 5] = CEv; b[at + 6] = CLast;
        for (int i = 0; i < Seats; i++)
        {
            b[at + 7 + i] = Unit8(CSus[i] * 255f);
            b[at + 11 + i] = Unit8(CWait[i] * 10f);
            b[at + 15 + i] = Unit8(CTap[i] * 50f);
        }
    }

    public void CoursesRead(byte[] b, int at)
    {
        CMode = Math.Min(b[at], (byte)3); CT = b[at + 1] / 10f; CCool = b[at + 2] / 10f; CAux = b[at + 3];
        CDazzle = b[at + 4] / 50f; CEv = b[at + 5]; CLast = b[at + 6];
        for (int i = 0; i < Seats; i++)
        {
            CSus[i] = b[at + 7 + i] / 255f;
            CWait[i] = b[at + 11 + i] / 10f;
            CTap[i] = b[at + 15 + i] / 50f;
        }
    }
}

public partial class OnlineRoom
{
    static readonly string[] CLane = { "", "przy oknie", "środkowy", "przy drzwiach" };
    Node3D? _cRoot;
    Node3D _cHead = null!;
    SpotLight3D _cSpot = null!;
    Label? _cTip;
    ColorRect? _cVeil;
    readonly GpuParticles3D?[] _cPuff = new GpuParticles3D?[Seats];
    readonly Label3D?[] _cGauge = new Label3D?[Seats];
    bool _cKey;
    byte _cEv;
    float _cAimX, _courseClock;

    void CoursesBegin(ClassLink link)
    {
        CoursesClear();
        var m = link.Match;
        var root = _cRoot = MeshKit.Pivot(this, Vector3.Zero, "Kurs");
        _cKey = true;
        _cEv = m.CEv;
        _cAimX = _courseClock = 0f;

        if (m.Course == LessonMatch.Automatyka)
            for (int i = 0; i < Seats; i++)
            {
                // wskaźnik podejrzenia nad ławką: widzą go wszyscy, więc zmyłkę da się umówić
                var g = _cGauge[i] = new Label3D
                {
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, PixelSize = 0.0035f, FontSize = 48,
                    OutlineSize = 12, Position = m.Eye(i) + new Vector3(0f, 0.5f, 0f), Visible = false,
                };
                root.AddChild(g);
            }
        else
        {
            bool steam = m.Course == LessonMatch.Termodynamika;
            var tint = steam ? new Color("f3f4f6") : new Color("cfe0ff");
            float size = steam ? 1.1f : 0.55f, alpha = steam ? 0.42f : 0.6f;
            var mat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, VertexColorUseAsAlbedo = true,
                AlbedoTexture = ClassroomProps.PuffTexture(), ProximityFadeEnabled = true, ProximityFadeDistance = 0.25f,
            };
            var ramp = new GradientTexture1D
            {
                Gradient = new Gradient
                {
                    Offsets = new[] { 0f, 0.15f, 0.6f, 1f },
                    Colors = new[] { new Color(tint, 0f), new Color(tint, alpha), new Color(tint, 0.6f * alpha), new Color(tint, 0f) },
                },
            };
            for (int i = 0; i < Seats; i++)
            {
                // kłęby nad ławką: para-zasłona albo dym rozświetlony snopem
                var p = _cPuff[i] = new GpuParticles3D
                {
                    Amount = steam ? 34 : 22, Lifetime = steam ? 3.6f : 2.2f, Emitting = false,
                    Position = m.Desk(i) + new Vector3(0f, steam ? 0.35f : 0.55f, 0.3f),
                    VisibilityAabb = new Aabb(new Vector3(-2f, -1f, -2f), new Vector3(4f, 4f, 4f)),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    ProcessMaterial = new ParticleProcessMaterial
                    {
                        EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.5f, 0.15f, 0.4f),
                        Direction = Vector3.Up, Spread = 40f, InitialVelocityMin = 0.05f, InitialVelocityMax = steam ? 0.22f : 0.1f,
                        Gravity = new Vector3(0f, 0.02f, 0f), ScaleMin = 0.7f * size, ScaleMax = 1.2f * size,
                        AngleMin = -180f, AngleMax = 180f, ColorRamp = ramp,
                    },
                    DrawPass1 = new QuadMesh { Size = Vector2.One, Material = mat },
                };
                root.AddChild(p);
            }
        }

        if (m.Aula && m.Course == LessonMatch.Termodynamika)
        {
            // Wyposażenie sali jest w auli ukryte: czajnik stoi na blacie obok ławki przy oknie, w zasięgu z przejścia.
            var kettle = ClassroomProps.Kettle(root);
            foreach (var part in kettle.Root.GetChildren())
                if (part is Node3D n && n != kettle.Pot) n.Visible = false;
            kettle.Root.Position = new Vector3(-3.4f, m.Desk(0).Y + 0.025f, Layout.DeskZ[3]) - Layout.KettlePos;
        }

        // uchylne lustro pod obiektywem rzutnika: kieruje drugi snop na wybrany rząd ławek
        _cHead = MeshKit.Pivot(root, (m.Aula ? new Vector3(0f, 3.98f, 0.1f) : RoomFx.BeamFrom + new Vector3(0f, -0.14f, 0.12f)), "Lustro");
        MeshKit.Box(_cHead, new Vector3(0.2f, 0.13f, 0.015f), new Color("dfe9ff"), new Vector3(0f, 0f, 0.03f), new Vector3(-20f, 0f, 0f));
        MeshKit.Cyl(_cHead, 0.012f, 0.012f, 0.14f, new Color("23262e"), new Vector3(0f, 0.07f, 0.03f));
        _cSpot = new SpotLight3D
        {
            SpotRange = m.Aula ? 11f : 9f, SpotAngle = 17f, SpotAttenuation = 0.6f, SpotAngleAttenuation = 3f, LightColor = new Color("eef3ff"),
            LightVolumetricFogEnergy = 10f, LightSpecular = 0.1f, ShadowEnabled = false, Visible = false,
        };
        _cHead.AddChild(_cSpot);
        _cHead.Visible = m.Course == LessonMatch.Mechanika;

        _cVeil = new ColorRect { Color = new Color(1f, 1f, 1f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _cVeil.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hud.AddChild(_cVeil);
        _cTip = UiKit.Lbl("", 20, Colors.White, UiKit.PlainBold);
        _cTip.HorizontalAlignment = link.Teacher ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        _cTip.MouseFilter = Control.MouseFilterEnum.Ignore;
        _cTip.AddThemeConstantOverride("outline_size", 7);
        _cTip.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.07f, 0.12f, 0.85f));
        _hud.AddChild(_cTip);
        if (link.Teacher) UiKit.Place(_cTip, 0.5f, 1f, -500, -140, 1000, 36);
        else UiKit.Place(_cTip, 0f, 1f, 26, -110, 900, 36);
    }

    void CoursesClear()
    {
        if (_cRoot == null) return;
        if (GodotObject.IsInstanceValid(_cRoot)) _cRoot.QueueFree();
        _cRoot = null;
        _cTip?.QueueFree();
        _cVeil?.QueueFree();
        _cTip = null;
        _cVeil = null;
        Array.Clear(_cPuff);
        Array.Clear(_cGauge);
        _game.Room.SetSlides(false);
        _game.Room.SetKettle(false);
        _game.Room.SetSensor(false);
        G.S.SensorHeat = 0f;
    }

    /// Rząd ławek, na który patrzy prowadzący (1..3), albo 0.
    int CoursesLane()
    {
        int best = 0;
        float min = 0.45f;
        for (int c = 0; c < 3; c++)
        {
            var to = new Vector2(Layout.DeskX[c], 2.7f) - _tPos;
            float off = Mathf.Abs(Mathf.Wrap(Mathf.Atan2(-to.X, -to.Y) - _tYaw, -Mathf.Pi, Mathf.Pi));
            if (off < min) { min = off; best = c + 1; }
        }
        return best;
    }

    void CoursesView(ClassLink link, float dt)
    {
        if (_cRoot == null) return;
        var m = link.Match;
        var s = G.S;
        bool boss = link.Teacher, live = m.Stage == LessonMatch.Phase.Playing && !m.Over, on = live && m.CMode != 0;
        int me = boss ? -1 : link.Seat, wait = me >= 0 ? Mathf.CeilToInt(m.CWait[me]) : 0, cool = Mathf.CeilToInt(m.CCool);
        float mine = me >= 0 ? m.CSus[me] : 0f;
        _courseClock += dt;
        bool can = GetWindow().HasFocus() && live && (boss ? !_held && _turn <= 0f && !m.Busy && !m.Coop : s.Phase == GamePhase.Playing);
        bool key = Input.IsPhysicalKeyPressed(Key.R), press = key && !_cKey && can;
        _cKey = key;

        // zdarzenia z migawki
        if (m.CEv != _cEv)
        {
            _cEv = m.CEv;
            int kind = m.CLast >> 3, who = m.CLast & 7;
            CoursesSay(m.Course, kind, boss, who == me);
        }

        string tip = "";
        float veil = 0f;
        switch (m.Course)
        {
            case LessonMatch.Mechanika:
            {
                bool blur = m.CAux != 0;
                int lane = boss ? CoursesLane() : 0;
                _game.Room.SetSlides(on);
                _cSpot.Visible = on;
                if (on)
                {
                    _cAimX = MeshKit.Damp(_cAimX, Layout.DeskX[m.CMode - 1], 5f, dt);
                    _cHead.LookAt(new Vector3(_cAimX, 0.9f + m.FloorY(2.7f), 2.7f), Vector3.Up);
                    _cSpot.SpotAngle = MeshKit.Damp(_cSpot.SpotAngle, blur ? 34f : 17f, 6f, dt);
                    _cSpot.LightEnergy = blur ? 0.5f + 0.25f * Mathf.Sin(_courseClock * 23f) : 2.4f * (1f + 0.03f * Mathf.Sin(_courseClock * 31f));
                }
                veil = boss ? 0.94f * Mathf.Clamp(m.CDazzle / 1.2f, 0f, 1f) : 0f;
                if (boss)
                {
                    tip = m.Coop ? "" : m.Job == LessonMatch.JobBeam ? "Rzutnik nie działa. Napraw go na laptopie" : blur ? m.AtDesk ? "R  wyostrz obraz" : "Obraz nieostry! Wróć do biurka i wyostrz go (R)"
                        : on ? $"Snop na rzędzie {CLane[m.CMode]}  ·  lampa {m.CT:0} s  ·  {(m.Aula ? "snop świeci po tablicy" : "ekran zasłania tablicę")}" + (m.AtDesk ? "  ·  R  przestaw albo zgaś" : "")
                        : cool > 0 ? $"Lampa rzutnika stygnie {cool} s"
                        : !m.AtDesk ? "Pilot rzutnika leży na biurku"
                        : lane > 0 ? $"R  skieruj snop na rząd {CLane[lane]}" : "Spójrz na rząd ławek i wciśnij R";
                    if (press) link.Act(LessonMatch.ActDevice, (byte)lane);
                }
                else
                {
                    bool lit = m.Lit(me), inLane = on && LessonMatch.Lane(me) == m.CMode;
                    tip = !on ? "Rzutnik zgaszony" : lit ? wait > 0 ? $"Jesteś w snopie: widać każdy dym  ·  lusterko za {wait} s"
                            : "Jesteś w snopie: widać każdy dym  ·  R  lusterko, celuj w prowadzącego"
                        : blur ? "Obraz nieostry: snop niczego nie pokazuje"
                        : inLane ? "" : wait > 0 ? $"Snop świeci na rząd {CLane[m.CMode]}"
                        : $"Snop świeci na rząd {CLane[m.CMode]}  ·  R  krzyknij „Nieostre!”";
                    if (press && on && wait == 0 && (lit || !blur && !inLane)) link.Act(LessonMatch.ActPupil);
                }
                break;
            }
            case LessonMatch.Termodynamika:
            {
                _game.Room.SetKettle(on);
                veil = 0.16f * mine;
                if (boss)
                {
                    tip = !on || m.Coop ? "" : m.NearKettle ? "R  wyciągnij wtyczkę czajnika"
                        : "Para zasłania ławki. Podejdź blisko albo wyłącz czajnik pod oknem z tyłu (R)";
                    if (press && on && m.NearKettle) link.Act(LessonMatch.ActDevice);
                }
                else
                {
                    tip = on ? (mine >= LessonMatch.CoverOn ? "Para Cię zasłania" : "Para tu nie sięga") + $"  ·  F  wachluj, pchniesz ją dalej  ·  {m.CT:0} s"
                        : m.CAux == 0 ? "Czajnik pusty" : cool > 0 ? $"Czajnik bez prądu jeszcze {cool} s" : $"R  nastaw czajnik (wody na {m.CAux}×)";
                    if (press && !on && m.CAux > 0 && cool == 0) link.Act(LessonMatch.ActPupil);
                }
                break;
            }
            case LessonMatch.Automatyka:
            {
                _game.Room.SetSensor(on);
                float top = 0f;
                foreach (float v in m.CSus) top = Mathf.Max(top, v);
                s.SensorHeat = on ? boss ? top : mine : 0f;
                if (boss)
                {
                    int seat = Aimed(link);
                    bool check = seat >= 0 && m.CSus[seat] >= LessonMatch.Inspectable;
                    tip = m.Coop ? "" : (on ? $"Detektor słucha {m.CT:0} s" : cool > 0 ? $"Detektor niegotowy {cool} s"
                        : m.AtDesk ? "R  uzbrój detektor hałasu" : "Panel detektora jest na biurku") + (check ? "  ·  R  kontrola tej ławki" : "");
                    if (press && check) link.Act(LessonMatch.ActDevice, (byte)(seat + 1));
                    else if (press && !on && cool == 0 && m.AtDesk) link.Act(LessonMatch.ActDevice);
                }
                else
                {
                    tip = $"Podejrzenie {mine * 100f:0}%  ·  " + (on ? "detektor słucha najgłośniejszej ławki" : "detektor milczy")
                        + (wait > 0 ? "" : "  ·  R  stukaj długopisem (zmyłka)");
                    if (press && wait == 0) link.Act(LessonMatch.ActPupil);
                }
                break;
            }
        }

        for (int i = 0; i < Seats; i++)
        {
            float v = live && m.Class[i].Peer != 0 ? m.CSus[i] : 0f;
            if (_cPuff[i] is { } puff)
            {
                bool emit = v > (m.Course == LessonMatch.Termodynamika ? 0.25f : 0.1f);
                if (emit != puff.Emitting) puff.Emitting = emit;
                puff.AmountRatio = Mathf.Clamp(v, 0.15f, 1f);
            }
            if (_cGauge[i] is { } g)
            {
                int n = Mathf.RoundToInt(v * 5f);
                g.Visible = v > 0.08f && m.Class[i].Active;
                g.Text = new string('▮', n) + new string('▯', 5 - n);
                g.Modulate = v >= LessonMatch.Inspectable ? new Color("ff5a3c") : new Color("ffd23a");
                g.Position = m.Eye(i) + new Vector3(m.CTap[i] > 0f ? 0.02f * Mathf.Sin(_courseClock * 40f) : 0f, 0.5f, 0f);
            }
        }
        _cVeil!.Color = new Color(1f, 1f, 1f, live ? veil : 0f);
        _cTip!.Text = live ? tip : "";
        _cTip.Modulate = tip.StartsWith("R  ") ? UiKit.Note : Colors.White;
    }

    void CoursesSay(byte course, int kind, bool boss, bool mine)
    {
        switch (course, kind)
        {
            case (LessonMatch.Mechanika, 1): Bus.RaiseTeacherSaid("Proszę spojrzeć na slajd."); break;
            case (LessonMatch.Mechanika, 2): Note("Rzutnik zgasł. Tablica znów jest wolna.", 3f); break;
            case (LessonMatch.Mechanika, 3): Note(boss ? "Zajączek z lusterka! Przez chwilę nikogo nie wskażesz." : "Zajączek prosto w oczy prowadzącego!", 3.5f); break;
            case (LessonMatch.Mechanika, 4):
                Bus.RaiseStudentSaid("Panie doktorze, nieostre!");
                Note(boss ? "Ktoś rozregulował ostrość. Wyostrz przy biurku." : "Snop rozmyty, dopóki prowadzący go nie wyostrzy.", 3.5f);
                break;
            case (LessonMatch.Mechanika, 8): if (mine) Note("Pudło. Celuj lusterkiem w głowę prowadzącego.", 2.5f); break;
            case (LessonMatch.Termodynamika, 1): Note(boss ? "Ktoś nastawił czajnik. Zaraz będzie para!" : "Czajnik nastawiony. Para zasłoni ławki przy oknie.", 3.5f); break;
            case (LessonMatch.Termodynamika, 2): Note("Czajnik się wyłączył. Para opada.", 3f); break;
            case (LessonMatch.Termodynamika, 9):
                Bus.RaiseTeacherSaid("Czajnik to nie pomoc naukowa!");
                if (!boss) Note("Prowadzący wyciągnął wtyczkę. Para opada.", 3.5f);
                break;
            case (LessonMatch.Automatyka, 1): Note(boss ? "Detektor hałasu słucha sali." : "Detektor hałasu uzbrojony. Cicho!", 3f); break;
            case (LessonMatch.Automatyka, 2): Note("Detektor skończył pomiar.", 2.5f); break;
            case (LessonMatch.Automatyka, 5):
                Bus.RaiseSensorAlarm();
                Bus.RaiseTeacherSaid("Kontrola! Co pan tam chowa?");
                Note(boss ? "Trafiona kontrola! Wskaż go, zanim pozbędzie się dowodów." : mine ? "Kontrola u Ciebie! Pozbądź się wszystkiego!" : "Kontrola w sali. Ktoś ma kłopoty.", 3.5f);
                break;
            case (LessonMatch.Automatyka, 6):
                Bus.RaiseTeacherSaid("Hm. Detektor chyba się rozstroił.");
                Note(boss ? "Pudło: czysta ławka. Detektor restartuje się 15 s." : "Fałszywy alarm! Detektor restartuje się 15 s.", 3.5f);
                break;
            case (LessonMatch.Automatyka, 7): if (!mine) Bus.RaiseStudentSaid("Stuk, stuk, stuk…"); break;
        }
    }
}
