using Godot;
using Ch = OstatniaLawka.TeacherModel.Ch;
using Lip = OstatniaLawka.TeacherModel.Lip;
using Hold = OstatniaLawka.TeacherModel.Hold;

namespace OstatniaLawka;

/// Hospitant: prof. Komisja, który wchodzi na Automatykę po jednej trzeciej lekcji i siada z tyłu. Sam obraz: stan bierze z G.H i nic tam nie zapisuje.
/// Kątem oka mają się różnić trzy sylwetki: Notes (nisko, nos w kartce), Tell (wyrasta zza kolegi i poprawia okulary), Watch (obrócony do gracza i zamarły).
public partial class Inspector : Node3D, IModule
{
    const float Pi = Mathf.Pi, Tau = Mathf.Tau;
    const float Speed = 1.75f;                   // tempo G.H.Pos
    const float HipsZ = -0.04f;                  // siedzi bliżej ławki niż student, bo jest grubszy, a oparcie stoi w miejscu
    const float SeatThigh = 71.6f;               // biodra na 0.585: uda leżą na siedzisku (0.45), kolana mieszczą się pod półką ławki (0.59)
    static readonly Vector3 Beside = Inspection.Seat + new Vector3(0.48f, 0f, HipsZ);   // staje obok krzesła i wsuwa się bokiem
    static readonly Vector3 Corridor = new(4.95f, 0f, -4f);

    // teczka na ławce: grzbiet w środku, kartka do pisania po prawej; pod spodem leży czyjś zeszyt
    static readonly Transform3D OnDesk = new(new Basis(Vector3.Up, 0.05f), new Vector3(2.50f, 0.754f, 3.565f));
    // teczka pod lewą pachą, w układzie tułowia: grzbietem do góry
    static readonly Transform3D UnderArm = new(new Basis(new Vector3(-0.10f, -0.995f, 0f), new Vector3(0.995f, -0.10f, 0f), new Vector3(0f, 0f, 1f)), new Vector3(-0.268f, 0.37f, -0.05f));
    static readonly Vector3 PenRest = new(2.83f, 0.748f, 3.57f);
    const int Lines = 8;

    TeacherModel _m = null!;
    Node3D _folder = null!, _cover = null!, _penDesk = null!;
    readonly MeshInstance3D[] _line = new MeshInstance3D[Lines];

    GamePhase _phase = GamePhase.Menu;
    float _phaseT, _clock, _gazeWas;
    bool _saw;                                   // patrzył w chwili, gdy gracz wpadł

    // chód: model idzie śladem G.H.Pos, bo zaczyna jeszcze w korytarzu
    Vector3 _pos, _lead, _dir;
    readonly Vector3[] _trail = new Vector3[8];
    int _n, _i;
    float _yaw, _gait, _walkAmt;

    Vector3 _look, _handR, _handL;
    float _headYaw, _headPitch;                  // radiany względem ciała
    float _penDown, _open, _written;             // 1 = długopis odłożony; 1 = teczka otwarta; ile linijek zapisał

    public void Build()
    {
        Visible = false;
        if (DisplayServer.GetName() == "headless") return;   // boty go nie oglądają
        _m = new TeacherModel { Name = "Model", Calm = true };
        AddChild(_m);
        _m.Construct(Levels.All[^1].Look);
        _m.BuildSeat();
        BuildProps();
    }

    public void ResetForLevel(LevelConfig cfg)
    {
        Visible = false;
        _phase = G.S.Phase;
        _phaseT = _gazeWas = 0f;
        _saw = false;
    }

    void BuildProps()
    {
        Color cloth = new("6d2430"), ink = new("26304f");
        _folder = MeshKit.Pivot(this, Vector3.Zero, "Teczka");
        MeshKit.Box(_folder, new Vector3(0.222f, 0.006f, 0.306f), cloth, new Vector3(0.111f, 0.003f, 0f));
        MeshKit.Box(_folder, new Vector3(0.205f, 0.003f, 0.285f), Palette.Paper, new Vector3(0.113f, 0.0075f, 0f));
        MeshKit.Cyl(_folder, 0.007f, 0.007f, 0.306f, cloth.Darkened(0.25f), new Vector3(0f, 0.006f, 0f), new Vector3(90f, 0f, 0f), 10);
        for (int i = 0; i < Lines; i++)
            _line[i] = MeshKit.Box(_folder, new Vector3(1f, 0.0008f, 0.0038f), ink, new Vector3(LineX0, 0.0094f, LineZ(i)));
        _cover = MeshKit.Pivot(_folder, Vector3.Zero, "Okladka");
        MeshKit.Box(_cover, new Vector3(0.222f, 0.005f, 0.306f), cloth, new Vector3(-0.111f, 0f, 0f));
        MeshKit.Box(_cover, new Vector3(0.200f, 0.002f, 0.280f), Palette.Paper, new Vector3(-0.112f, 0.0033f, 0f));
        for (int i = 0; i < 5; i++)              // protokół: rubryki i jedna czerwona uwaga
            MeshKit.Box(_cover, new Vector3(i == 3 ? 0.08f : 0.15f, 0.0008f, 0.004f), i == 3 ? Palette.Red : ink, new Vector3(i == 3 ? -0.147f : -0.112f, 0.0047f, -0.10f + 0.045f * i));

        _penDesk = MeshKit.Pivot(this, PenRest, "Dlugopis");
        _penDesk.RotationDegrees = new Vector3(90f, 24f, 0f);
        MeshKit.Cyl(_penDesk, 0.0065f, 0.0065f, 0.125f, new Color("7a1f1a"), Vector3.Zero, null, 10);
        MeshKit.Cyl(_penDesk, 0.0012f, 0.0055f, 0.016f, new Color("d9b45a"), new Vector3(0f, 0.070f, 0f), null, 10);
    }

    const float LineX0 = 0.034f, LineLen = 0.155f;
    static float LineZ(int i) => -0.112f + 0.030f * i;

    // ------------------------------------------------------------------ pętla

    public void Tick(float dt)
    {
        if (_m == null || dt <= 0f) return;
        var h = G.H;
        if (G.S.Phase != _phase)
        {
            _phase = G.S.Phase;
            _phaseT = 0f;
            _saw = _phase == GamePhase.Caught && _gazeWas > 0.5f;
        }
        _phaseT += dt;
        _gazeWas = h.Gaze;
        bool here = h.Here && !Phases.Away(_phase);
        if (here != Visible)
        {
            Visible = here;
            if (here) Arrive();
        }
        if (!here) return;

        _clock += dt;
        _m.Neutral();
        Vector3 before = _pos;
        switch (h.Step)
        {
            case InspectStep.Enter: Walk(dt); break;
            case InspectStep.Sit: SitDown(1.1f * h.T / Mathf.Max(0.1f, h.Length), dt); break;
            default: Seated(dt); break;
        }
        Gait(before, dt);
        _m.Layer(Ch.HeadYaw, Mathf.RadToDeg(_headYaw));
        _m.Layer(Ch.HeadPitch, Mathf.RadToDeg(_headPitch));
        _m.LookAtPoint = _look;
        _m.HandR = _handR;
        _m.HandL = _handL;
        _m.Position = _pos;
        _m.Rotation = new Vector3(0f, _yaw, 0f);
        _m.Apply(dt);
        PlaceProps();
    }

    /// Pojawia się: zwykle w korytarzu za drzwiami, a gdy hospitacja już trwa, od razu na krześle.
    void Arrive()
    {
        var h = G.H;
        _gait = _walkAmt = _headYaw = _headPitch = _written = 0f;
        _lead = _trail[0] = h.Pos;
        _dir = h.Dir;
        _n = 1;
        _i = 0;
        bool walks = h.Step == InspectStep.Enter;
        _pos = walks ? Corridor : Inspection.Seat + new Vector3(0f, 0f, HipsZ);
        _yaw = walks ? Pi * 0.5f : 0f;
        _penDown = _open = walks ? 0f : 1f;
        _look = _pos + Forward(_yaw) * 3f + new Vector3(0f, 1.5f, 0f);
        _handR = _handL = _pos + Forward(_yaw) * 0.4f + new Vector3(0f, 0.8f, 0f);
        _m.Sit(!walks);
        _m.Settle();
    }

    // ------------------------------------------------------------------ wejście

    void Walk(float dt)
    {
        var h = G.H;
        if (h.Dir.Dot(_dir) < 0.999f && _n < _trail.Length) _trail[_n++] = _lead;   // minął zakręt, model jeszcze tam dojdzie
        _dir = h.Dir;
        _lead = h.Pos;
        Vector3 end = h.Pos.X < Beside.X ? Beside : h.Pos;
        Advance(end, dt);

        // W progu kłania się prowadzącemu, potem patrzy, dokąd idzie.
        float t = h.T, bow = Mathf.Sin(Mathf.Clamp((t - 0.45f) / 0.6f, 0f, 1f) * Pi);
        bool greets = t < 1.15f;
        _look = greets ? G.S.TeacherHead : _pos + Forward(_yaw) * 2.5f + new Vector3(0f, 1.25f, 0f);
        AimHead(dt, greets ? 13f : 6f);
        _m.Goal(Ch.Lean, 4f + 9f * bow);
        _m.Layer(Ch.HeadPitch, -17f * bow);
        _m.Goal(Ch.TorsoYaw, greets ? 12f : 0f);
        Face(greets ? Lip.Flat : Lip.Frown, greets ? 0.014f : 0f, greets ? 2f : 12f, 0f);
        BehindBack();
        CarryFolder();
    }

    /// Reszta śladu, a na końcu punkt end. W progu zwalnia, potem dogania G.H.Pos.
    void Advance(Vector3 end, float dt)
    {
        float left = (end - (_i < _n ? _trail[_n - 1] : _pos)).Length();
        Vector3 at = _pos;
        for (int i = _i; i < _n; i++) { left += (_trail[i] - at).Length(); at = _trail[i]; }
        float speed = Mathf.Min(2.3f, Speed + 1.1f * Mathf.Max(0f, left - 0.02f)) * (G.H.T < 0.8f ? 0.86f : 1f), step = speed * dt;
        bool moved = false;
        while (step > 1e-5f)
        {
            Vector3 to = _i < _n ? _trail[_i] : end, d = to - _pos;
            float len = d.Length();
            if (len <= step)
            {
                _pos = to;
                step -= len;
                if (_i >= _n) break;
                _i++;
                continue;
            }
            _pos += d * (step / len);
            TurnTo(Mathf.Atan2(-d.X, -d.Z), 8f, dt);
            moved = true;
            break;
        }
        if (!moved) TurnTo(0f, 9f, dt);          // stoi przy krześle: przodem do ławki
    }

    /// Cykl chodu z realnie przebytej drogi, ten sam co u prowadzącego.
    void Gait(Vector3 before, float dt)
    {
        Vector3 v = (_pos - before) / dt;
        float speed = G.H.Step == InspectStep.Enter ? v.Length() : 0f;
        bool moving = speed > 0.06f;
        _walkAmt = MeshKit.Damp(_walkAmt, moving ? 1f : 0f, moving ? 11f : 9f, dt);
        if (_walkAmt < 0.004f) { _walkAmt = 0f; return; }
        float a = _m.StepDeg + 3f, k = _walkAmt;
        float cycle = 4f * _m.LegLength * Mathf.Sin(a * Pi / 180f) * Mathf.Lerp(0.55f, 1f, k);
        _gait = (_gait + Tau * dt * (moving ? speed / cycle : 1.2f)) % Tau;
        float sn = Mathf.Sin(_gait), cs = Mathf.Cos(_gait), waddle = _m.Waddle * k;
        LegCycle(sn, cs, a * k, _m.KneeDeg * k, Ch.ThighR, Ch.KneeR, Ch.FootR);
        LegCycle(-sn, -cs, a * k, _m.KneeDeg * k, Ch.ThighL, Ch.KneeL, Ch.FootL);
        _m.Layer(Ch.HipX, -0.02f * cs * waddle);
        _m.Layer(Ch.HipRoll, 1.6f * cs * waddle);
        _m.Layer(Ch.TorsoRoll, 2.2f * cs * waddle);
        _m.Layer(Ch.HipYaw, 5f * sn * k);
        _m.Layer(Ch.TorsoYaw, -8f * sn * k);
        _m.Layer(Ch.HeadRoll, -1.2f * cs * waddle);
    }

    void LegCycle(float sn, float cs, float thigh, float knee, Ch t, Ch n, Ch f)
    {
        _m.Layer(t, thigh * sn + knee * 0.22f * Mathf.Max(0f, cs));
        _m.Layer(n, 4f * _walkAmt + knee * Mathf.Max(0f, cs));
        _m.Layer(f, (sn > 0f ? 11f : 20f) * sn * _walkAmt);
    }

    void BehindBack()
    {
        _m.HoldR = Hold.Back;
        _m.PoleR = new Vector3(1f, -0.2f, 0.7f);
        _m.Goal(Ch.IkR, 1f);
        _m.ChalkInHand = false;
    }

    /// Lewa ręka przyciska teczkę do boku; dłoń trzyma jej dolny róg.
    void CarryFolder()
    {
        _handL = _m.Torso.GlobalTransform * (UnderArm * new Vector3(0.205f, -0.012f, -0.09f));
        _m.PoleL = new Vector3(-0.75f, 0.1f, 0.9f);
        _m.Goal(Ch.IkL, 1f);
        _m.Goal(Ch.CurlL, 0.55f);
        _m.Goal(Ch.ArmLZ, 14f);
    }

    // ------------------------------------------------------------------ siada

    /// u w sekundach (0..1.1): ugina nogi obok krzesła, wsuwa się bokiem między krzesło a ławkę i opada na siedzisko.
    void SitDown(float u, float dt)
    {
        float slide = Smooth(0.20f, 0.62f, u), squat = 0.55f * Smooth(0.02f, 0.34f, u) + 0.45f * Smooth(0.55f, 0.95f, u);
        _pos = MeshKit.Damp(_pos, Beside.Lerp(Inspection.Seat + new Vector3(0f, 0f, HipsZ), slide), 40f, dt);
        TurnTo(0f, 12f, dt);
        Squat(squat);
        _m.Sit(squat > 0.4f);
        float step = Mathf.Sin(slide * Tau);     // dwa kroczki w bok
        if (step > 0f) { _m.Layer(Ch.ThighL, 10f * step); _m.Layer(Ch.KneeL, 16f * step); }
        else { _m.Layer(Ch.ThighR, -10f * step); _m.Layer(Ch.KneeR, -16f * step); }

        float land = Mathf.Sin(Mathf.Clamp((u - 0.80f) / 0.3f, 0f, 1f) * Pi);
        _m.Goal(Ch.Lean, 13f * Mathf.Sin(Mathf.Clamp(u / 0.95f, 0f, 1f) * Pi) + 2f);
        _m.Layer(Ch.Shrug, -0.012f * land);
        _look = new Vector3(Inspection.Seat.X, 0.8f, Layout.DeskZ[Layout.LateRow]);
        AimHead(dt, 8f);
        Face(Lip.Frown, 0f, 12f, 0f);
        _m.ChalkInHand = false;

        // prawa dłoń podpiera się o blat, lewa kładzie na nim teczkę
        float put = Smooth(0.55f, 1.05f, u);
        _handR = MeshKit.Damp(_handR, PenRest + new Vector3(0.03f, 0.02f, 0.10f), 14f, dt);
        _m.Goal(Ch.IkR, u > 0.25f ? 1f : 0f);
        _m.Goal(Ch.CurlR, 0.15f);
        CarryFolder();
        _handL = _handL.Lerp(OnDesk * LeftPage, put);
        _open = _penDown = 0f;
    }

    static readonly Vector3 LeftPage = new(-0.17f, 0.020f, 0.07f);

    void Squat(float k)
    {
        float a = SeatThigh * k;                 // goleń zostaje pionowo, więc stopa leży płasko
        _m.Layer(Ch.ThighR, a); _m.Layer(Ch.KneeR, a);
        _m.Layer(Ch.ThighL, a); _m.Layer(Ch.KneeL, a);
    }

    // ------------------------------------------------------------------ na krześle

    void Seated(float dt)
    {
        var h = G.H;
        _pos = Inspection.Seat + new Vector3(0f, 0f, HipsZ);
        TurnTo(0f, 12f, dt);
        _m.Sit(true);
        Squat(1f);
        _m.Goal(Ch.IkR, 1f);
        _m.Goal(Ch.IkL, 1f);
        _m.PoleR = new Vector3(1f, -0.35f, 0.55f);  // łokcie szeroko nad blatem
        _m.PoleL = new Vector3(-1f, -0.35f, 0.55f);
        _open = Mathf.MoveToward(_open, 1f, dt / 0.4f);
        switch (_phase)
        {
            case GamePhase.Caught: Witness(dt); return;
            case GamePhase.Won: case GamePhase.TimeUp: Finish(dt); return;
        }
        switch (h.Step)
        {
            case InspectStep.Tell: Tell(0.95f * h.T / Mathf.Max(0.1f, h.Length), dt); break;
            case InspectStep.Watch: Watch(dt); break;
            default: Notes(1f, dt); break;
        }
    }

    /// Pisze: skulony nad kartką, głowa w dół, wodzi nosem za długopisem.
    void Notes(float speed, float dt)
    {
        MovePen(0f, dt);
        bool writes = _penDown <= 0f && _open >= 1f;
        if (writes)
        {
            float pause = Mathf.PosMod(_clock, 5.2f) < 0.8f ? 0f : 1f;                // co jakiś czas myśli, ale głowy nie podnosi
            _written += pause * speed * dt / 1.5f;
            if (_written >= Lines) _written = 0f;                                      // nowa kartka
        }
        int row = Mathf.Min((int)_written, Lines - 1);
        float at = _written - row, sweep = Mathf.Min(1f, at / 0.88f);
        if (at > 0.88f) sweep = 1f - (at - 0.88f) / 0.12f;                             // powrót na początek wiersza
        Vector3 tip = OnDesk * new Vector3(LineX0 + LineLen * sweep, 0.011f + (at > 0.88f ? 0.012f : 0f), LineZ(row));
        if (writes) tip += new Vector3(0.003f * Mathf.Sin(_clock * 21f), 0f, 0.0045f * Mathf.Sin(_clock * 27f));
        Pen(tip, dt);

        _look = tip;
        AimHead(dt, 9f);
        _m.Goal(Ch.Lean, 15f);
        _m.Goal(Ch.NeckOut, 13f);
        _m.Layer(Ch.HeadRoll, 3f * Mathf.Sin(_clock * 1.3f));
        _m.Layer(Ch.Lean, 0.6f * Mathf.Sin(_clock * 1.6f));
        Page(dt);
        Face(Lip.Frown, -0.004f, 15f, 0f);
        _m.Goal(Ch.LidU, 12f);
    }

    /// Ostrzeżenie: odkłada długopis, prostuje się z rozmachem i poprawia okulary. Dopiero na końcu źrenice uciekają do gracza.
    void Tell(float t, float dt)
    {
        MovePen(1f, dt);
        Pen(OnDesk * new Vector3(LineX0, 0.012f, 0f), dt);
        float up = Smooth(0.08f, 0.30f, t);
        _look = t > 0.72f ? G.S.CameraPos : up < 0.5f ? _look : new Vector3(0.6f, 1.62f, 1.4f);    // ponad kolegą, na salę
        AimHead(dt, 13f, 0.62f);
        _m.Goal(Ch.Lean, Mathf.Lerp(15f, -5f, up));
        _m.Goal(Ch.Shrug, 0.035f * Mathf.Sin(Mathf.Clamp((t - 0.05f) / 0.5f, 0f, 1f) * Pi));
        _m.Goal(Ch.TorsoYaw, 8f * up);
        float specs = Smooth(0.22f, 0.42f, t) * (1f - Smooth(0.78f, 0.95f, t));
        Vector3 rim = AtHead(new Vector3(-0.150f, -0.045f + 0.012f * Smooth(0.45f, 0.6f, t), -0.215f));
        _handL = MeshKit.Damp(_handL, (OnDesk * LeftPage).Lerp(rim, specs), 22f, dt);
        _m.PoleL = new Vector3(-0.9f, -0.75f, 0.1f);
        _m.Goal(Ch.CurlL, 0.25f);
        _m.Goal(Ch.Glare, t > 0.42f && t < 0.80f ? 1f : 0f);
        Face(Lip.Small, 0.012f, 4f, 0f);
        _m.Goal(Ch.LidU, 44f);
    }

    /// Patrzy: tułów i głowa do gracza, jedna brew w górze i ani drgnie, nawet nie oddycha.
    void Watch(float dt)
    {
        MovePen(1f, dt);
        Pen(PenRest, dt);
        Stare(dt);
        Face(Lip.Frown, 0.002f, 11f, 1f);
        _m.Goal(Ch.LidU, 34f);
    }

    void Stare(float dt)
    {
        _look = G.S.CameraPos;
        AimHead(dt, 17f);
        _m.Goal(Ch.TorsoYaw, 34f);
        _m.Goal(Ch.Lean, -6f);
        _m.Goal(Ch.NeckOut, 3f);
        _handL = MeshKit.Damp(_handL, new Vector3(2.24f, 0.775f, 3.70f), 16f, dt);
        _m.Goal(Ch.CurlL, 0.12f);
    }

    /// Złapany. Jeśli hospitant to widział: kręci głową i zapisuje z pasją. Jeśli nie: najpierw sprawdza, co za hałas.
    void Witness(float dt)
    {
        float t = _saw ? _phaseT % 5.4f : _phaseT, head = _saw ? 1.9f : 2.6f;
        if (t > head) { Notes(_saw ? 2.4f : 1.2f, dt); return; }
        MovePen(1f, dt);
        Pen(PenRest, dt);
        Stare(dt);
        if (_saw)
        {
            _m.Layer(Ch.HeadYaw, 13f * Mathf.Sin(t * 8.5f) * Mathf.Sin(Mathf.Clamp(t / head, 0f, 1f) * Pi));
            Face(Lip.Frown, 0.006f, -10f, 0f);
            _m.Goal(Ch.LidU, 20f);
        }
        else
        {
            Face(Lip.Small, 0.026f, -2f, 0f);
            _m.Goal(Ch.LidU, 56f);
        }
    }

    /// Koniec lekcji: zamyka teczkę, splata na niej dłonie i kiwa głową prowadzącemu.
    void Finish(float dt)
    {
        MovePen(1f, dt);
        _open = Mathf.Max(0f, _open - 2f * dt / 0.4f);                                 // Seated otwiera, więc tu szybciej
        Pen(PenRest, dt);
        if (_phaseT > 0.5f)
        {
            _handR = MeshKit.Damp(_handR, OnDesk * new Vector3(0.12f, 0.035f, 0.05f), 9f, dt);
            _handL = MeshKit.Damp(_handL, OnDesk * new Vector3(0.05f, 0.050f, 0.05f), 9f, dt);
        }
        else Page(dt);
        _look = G.S.TeacherHead;
        AimHead(dt, 6f);
        _m.Goal(Ch.Lean, 5f);
        _m.Layer(Ch.HeadPitch, -13f * Mathf.Sin(Mathf.Clamp((_phaseT - 1.2f) / 0.7f, 0f, 1f) * Pi));
        Face(_phase == GamePhase.Won ? Lip.Smirk : Lip.Flat, 0.008f, 4f, 0f);
    }

    /// Lewa dłoń przytrzymuje lewą kartę.
    void Page(float dt)
    {
        _handL = MeshKit.Damp(_handL, OnDesk * LeftPage, 14f, dt);
        _m.Goal(Ch.CurlL, 0.1f);
    }

    /// Długopis wędruje między kartką a miejscem obok teczki.
    void MovePen(float to, float dt) => _penDown = Mathf.MoveToward(_penDown, to, dt / 0.26f);

    /// Prawa dłoń: pisze w punkcie paper, odkłada długopis łukiem albo leży obok niego.
    void Pen(Vector3 paper, float dt)
    {
        float k = Smooth(0f, 0.8f, _penDown);
        bool held = _penDown < 0.85f;
        _m.ChalkInHand = held;
        Vector3 to = held ? paper.Lerp(PenRest, k) + new Vector3(0f, 0.10f * Mathf.Sin(k * Pi), 0f) : PenRest + new Vector3(0.03f, 0.020f, 0.09f);
        _handR = MeshKit.Damp(_handR, to, held ? 34f : 14f, dt);
        _m.Goal(Ch.CurlR, held ? 0.62f : 0.15f);
    }

    // ------------------------------------------------------------------ wspólne

    void PlaceProps()
    {
        float put = G.H.Step switch
        {
            InspectStep.Enter => 0f,
            InspectStep.Sit => Smooth(0.55f, 1.05f, 1.1f * G.H.T / Mathf.Max(0.1f, G.H.Length)),
            _ => 1f,
        };
        if (put >= 1f) _folder.Transform = OnDesk;
        else
        {
            var arm = _m.Torso.GlobalTransform * UnderArm;
            var at = arm.InterpolateWith(OnDesk, put);
            at.Origin += new Vector3(-0.10f, 0.16f, 0f) * Mathf.Sin(put * Pi);
            _folder.Transform = at;
        }
        _cover.Position = new Vector3(0f, Mathf.Lerp(0.0125f, 0.003f, _open), 0f);
        _cover.Rotation = new Vector3(0f, 0f, -Pi * (1f - Smooth(0f, 1f, _open)));
        for (int i = 0; i < Lines; i++)
        {
            float w = LineLen * Mathf.Clamp((_written - i) / 0.88f, 0f, 1f) * (i % 3 == 2 ? 0.7f : 1f);
            _line[i].Visible = w > 0.004f;
            if (w <= 0.004f) continue;
            _line[i].Scale = new Vector3(w, 1f, 1f);
            _line[i].Position = new Vector3(LineX0 + w * 0.5f, 0.0094f, LineZ(i));
        }
        bool down = _penDown >= 0.85f && G.H.Step > InspectStep.Sit;
        if (_penDesk.Visible != down) _penDesk.Visible = down;
    }

    /// Punkt względem oczu, liczony z kątów głowy (układ: x w prawo, z do tyłu).
    Vector3 AtHead(Vector3 local) => _m.HeadPos + Basis.FromEuler(new Vector3(_headPitch, _yaw + _headYaw, 0f)) * local;

    static Vector3 Forward(float yaw) => new(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    void TurnTo(float yaw, float rate, float dt) => _yaw = MeshKit.Damp(_yaw, _yaw + Mathf.Wrap(yaw - _yaw, -Pi, Pi), rate, dt);

    void AimHead(float dt, float rate, float limit = 1.42f)
    {
        Vector3 d = _look - _m.HeadPos;
        float flat = Mathf.Max(0.12f, Mathf.Sqrt(d.X * d.X + d.Z * d.Z));
        float yaw = Mathf.Clamp(Mathf.Wrap(Mathf.Atan2(-d.X, -d.Z) - _yaw, -Pi, Pi), -limit, limit);
        _headYaw = MeshKit.Damp(_headYaw, yaw, rate, dt);
        _headPitch = MeshKit.Damp(_headPitch, Mathf.Clamp(Mathf.Atan2(d.Y, flat), -0.80f, 0.5f), rate, dt);
    }

    void Face(Lip lip, float browY, float tilt, float asym)
    {
        _m.Mouth = lip;
        _m.Goal(Ch.BrowY, browY);
        _m.Goal(Ch.BrowTilt, tilt);
        _m.Goal(Ch.BrowAsym, asym);
    }
}
