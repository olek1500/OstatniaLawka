using Godot;
using System;

namespace OstatniaLawka;

/// Kooperacja: cała sala gra przeciw prowadzącemu AI. AI steruje tym samym wejściem co człowiek (InPos, InYaw, InPitch,
/// InWrite, Trace, Accuse, Action), więc obowiązują go te same zasady: kreda, obowiązki, odwrót od tablicy, kara za pomyłkę.
/// Widzi tylko to, co ma w polu widzenia, reaguje z ludzkim opóźnieniem i zapowiada wskazanie dłuższym spojrzeniem.
internal sealed partial class LessonMatch
{
    public const byte ActDivert = 70, ActHush = 71;
    public const float DivertTime = 3.2f, DivertWait = 30f, HushWait = 22f;
    enum Ai { Write, Scan, Patrol, Errand, Divert }

    // w migawce
    public readonly float[] DivCd = new float[Seats], HushCd = new float[Seats];
    public int DivSeat = -1, Suspect = -1;       // kto zagaduje, komu prowadzący się przygląda
    public float DivT, Stare;                    // Stare 0..1: ile brakuje do wskazania
    public byte DivN, HushN, HushBy, Mood;       // liczniki zdarzeń, kto uciszył (ławka + 1), co robi prowadzący (Ai)

    // tylko gospodarz
    readonly float[] _aiSus = new float[Seats], _aiSee = new float[Seats];
    Ai _ai;
    Vector2 _aiAt, _aiGoal;
    float _aiYaw, _aiPitch, _aiT, _aiReact, _aiWait, _aiFix, _aiPatrolIn, _aiTalkIn;
    int _aiFocus, _aiLooks;                      // _aiFocus: ławka, Seats = okno, -1 = przed siebie
    byte _aiSaid;
    int _aiTip;                                  // donos rywala, na który już zareagował
    bool _aiAsk, _aiGo;                          // _aiGo: już ruszył do kredy albo obowiązku

    /// Tyle przygląda się dowodowi, zanim wskaże: kolega zdąży wcisnąć H. Telefon chowa się od razu, więc na egzaminie jest szybszy.
    float React() => ExamMode ? Rand(0.42f, 0.65f) : Rand(0.9f, 1.3f);

    public void CoopStart()
    {
        Array.Clear(DivCd); Array.Clear(HushCd); Array.Clear(_aiSus); Array.Clear(_aiSee);
        DivSeat = Suspect = _aiFocus = -1;
        DivT = Stare = 0f;
        DivN = HushN = HushBy = 0;
        _ai = Ai.Write;
        _aiAt = _aiGoal = Spawn;
        _aiYaw = Mathf.Pi; _aiPitch = 0f;
        _aiT = Rand(5f, 8f);
        _aiReact = React();
        _aiWait = -1f;
        _aiTalkIn = 0f;
        _aiPatrolIn = Rand(30f, 45f);
        _aiSaid = Said;
        _aiAsk = _aiGo = false;
        _aiTip = -1;
    }

    public void CoopAct(int seat, byte code, byte value)
    {
        if ((uint)seat >= Seats || Stage != Phase.Playing || Over || !Class[seat].Active) return;
        if (code == ActDivert && DivCd[seat] <= 0f && DivT <= 0f && !Busy)
        {
            // Zagadanie ratuje kolegę: prowadzący gubi wątek i patrzy na pytającego. Cena: pytający jest pod lupą,
            // dostaje pytanie przy tablicy albo prowadzący nadrabia stracony czas szybszym pisaniem.
            DivSeat = seat; DivT = DivertTime; DivN++;
            for (int i = 0; i < Seats; i++)
            {
                DivCd[i] = i == seat ? DivertWait : MathF.Max(DivCd[i], 8f);
                _aiSee[i] = 0f;
                if (i != seat) _aiSus[i] *= 0.3f;
            }
            _aiReact = Rand(0.5f, 0.7f);
            _aiAsk = AskWait <= 0f;
            if (!_aiAsk) Bonus = MathF.Max(Bonus, 2.5f);
        }
        else if (code == ActHush && HushCd[seat] <= 0f && Snitch is 1 or 2 && Target >= 0 && Target != seat)
        {
            // Uciszenie kapusia, zanim doniesie na kolegę. Cena: syknięcie słychać, prowadzący odwraca się do uciszającego.
            Rest(Rand(6f, 10f));
            HushCd[seat] = HushWait; HushN++; HushBy = (byte)(seat + 1);
            _aiSus[seat] = MathF.Max(_aiSus[seat], 1.1f);
        }
    }

    // ---------- prowadzący AI ----------

    bool Facing => State is not (Pose.Write or Pose.Back) && Turn <= 0f;
    bool Quiet => (uint)_aiFocus >= Seats || _aiSee[_aiFocus] < 0.05f;
    Vector3 AimAt(int f) => f == Seats ? (Aula ? new Vector3(-6.6f, 3.3f, 4f) : WinAt)
        : Eye(f) + Vector3.Down * (Class[f].Has(Ducked) ? 0.5f : 0.15f);
    float Off(int f) => LookDir(_aiYaw, _aiPitch).AngleTo((AimAt(f) - Head).Normalized());

    public void CoopStep(float dt)
    {
        for (int i = 0; i < Seats; i++)
        {
            DivCd[i] = MathF.Max(0f, DivCd[i] - dt);
            HushCd[i] = MathF.Max(0f, HushCd[i] - dt);
        }
        DivT = DivSeat >= 0 && Class[DivSeat].Active ? MathF.Max(0f, DivT - dt) : 0f;
        _aiPatrolIn -= dt;
        _aiTalkIn -= dt;
        Notice(dt);

        bool there = _aiAt.DistanceTo(Walk(_aiGoal)) < 0.05f, write = false;
        if (DivSeat >= 0 && DivT > 0f)
        {
            _ai = Ai.Divert; _aiFocus = DivSeat; _aiGoal = _aiAt;
            if (_aiAsk && Facing && Off(DivSeat) < 0.12f) { _aiAsk = false; Action(Seats, 1, (byte)DivSeat); }
        }
        else
        {
            if (DivSeat >= 0) { DivSeat = -1; Scan(1, -1); }
            if (!Errand(dt)) switch (_ai)
            {
                case Ai.Errand: Scan(2, -1); break;         // wrócił do zajęć: najpierw rzut oka na salę
                case Ai.Write:
                    if (Screened) { Scan(2, -1); break; }       // ekran zasłania tablicę: zostaje mu patrzenie na salę
                    _aiGoal = new Vector2(Mathf.Lerp(-2.4f, 1.1f, Board / BoardSeconds), -4.25f);
                    _aiFocus = -1;
                    int loud = Top();
                    if (there) { write = true; _aiT -= dt; }
                    if (loud >= 0 && _aiSus[loud] >= 1f)                    // donos, kaszel, syknięcie albo gadanie
                    {
                        if (AloudNow(loud)) _aiTalkIn = 12f;
                        Scan(2, loud);
                    }
                    else if (_aiT <= 0f || Board >= BoardSeconds) Scan(Math.Min(Count + 1, _rng.Next(2, 5)), -1);
                    break;
                case Ai.Scan: Glance(dt); break;
                case Ai.Patrol:
                    if ((uint)_aiFocus >= Seats || !Class[_aiFocus].Active) { Scan(1, -1); break; }
                    if (there && (_aiT -= dt) <= 0f && Quiet) { _aiSus[_aiFocus] *= 0.3f; Scan(2, -1); }
                    break;
            }
        }
        Steer(dt, write);
        Mood = (byte)_ai;
    }

    /// Co prowadzący zauważa: tylko w polu widzenia, po ciemku tylko z bliska. Kaszel i donos słyszy nawet plecami.
    void Notice(float dt)
    {
        var look = LookDir(_aiYaw, _aiPitch);
        bool facing = Facing, view = false;
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            if (!p.Active) { _aiSus[i] = _aiSee[i] = 0f; continue; }
            var eye = Eye(i);
            float off = Off(i);
            bool sees = facing && off < 0.95f && (!Dark || new Vector2(eye.X, eye.Z).DistanceTo(Pos) < Close + 0.8f);
            bool proof = p.Hot > 0f || p.Told > 0f;
            if (sees && proof) _aiSus[i] += dt * (off < 0.3f ? 2.4f : 0.9f);
            else if (sees && p.Has(Ducked)) _aiSus[i] = MathF.Max(_aiSus[i], MathF.Min(0.6f, _aiSus[i] + 0.3f * dt));
            else _aiSus[i] = MathF.Max(0f, _aiSus[i] - 0.12f * dt);
            if (p.Has(Coughing)) _aiSus[i] = MathF.Max(_aiSus[i], MathF.Min(1.1f, _aiSus[i] + 0.9f * dt));
            // Gadanie na głos słyszy jak kaszel. Od tablicy odrywa go najwyżej raz na 12 s, żeby paplanina nie zatrzymała lekcji.
            if (AloudNow(i) && i != DivSeat) _aiSus[i] = MathF.Max(_aiSus[i], MathF.Min(_aiTalkIn > 0f ? 0.8f : 1.1f, _aiSus[i] + (0.35f + 0.6f * Talk[i]) * dt));
            _aiSus[i] = MathF.Min(_aiSus[i], 1.5f);
            bool locked = i == _aiFocus && sees && proof && Miss(i, Head, look) < 0.45f;
            view |= locked;
            _aiSee[i] = locked ? _aiSee[i] + dt : MathF.Max(0f, _aiSee[i] - 2f * dt);
        }
        if (Said != _aiSaid)
        {
            _aiSaid = Said;
            if (Target >= 0) _aiSus[Target] = 1.3f;
        }

        // Donos rywala tylko kieruje wzrok prowadzącego, tak jak żywemu: dowód musi zobaczyć sam.
        if (TipSeat != _aiTip)
        {
            _aiTip = TipSeat;
            if (TipSeat >= 0 && Class[TipSeat].Active) _aiSus[TipSeat] = MathF.Max(_aiSus[TipSeat], 1.1f);
        }

        // Wskazanie dopiero po czasie reakcji; uczniowie widzą wcześniej, że prowadzący się przygląda.
        int f = _aiFocus;
        bool aimed = (uint)f < Seats && facing && Miss(f, Head, look) < 0.6f;
        Suspect = aimed ? f : -1;
        Stare = aimed ? Mathf.Clamp(_aiSee[f] / _aiReact, 0f, 1f) : 0f;
        if (!aimed || !view || _aiSee[f] < _aiReact || Cooldown > 0f || Busy) return;
        Yaw = _aiYaw; Pitch = _aiPitch;
        Accuse(f);
        _aiSee[f] = _aiSus[f] = 0f;
        _aiReact = React();
        _aiT = MathF.Max(_aiT, 1.2f);
    }

    int Top()
    {
        int top = -1;
        for (int i = 0; i < Seats; i++)
            if (Class[i].Active && (top < 0 || _aiSus[i] > _aiSus[top])) top = i;
        return top;
    }

    void Scan(int looks, int first)
    {
        _ai = Ai.Scan;
        _aiLooks = looks;
        _aiGoal = _aiAt;
        _aiFocus = first;
        _aiT = Rand(0.6f, 1.1f);
    }

    int NextLook()
    {
        int top = Top();
        if (top < 0) return -1;
        if (_aiSus[top] > 0.25f && top != _aiFocus) return top;
        if (!ExamMode && WinOpen && WinAmt > 0.6f && _aiFocus != Seats && _rng.Next(2) == 0) return Seats;
        int n = 0, pick = top;
        for (int i = 0; i < Seats; i++)
            if (Class[i].Active && i != _aiFocus && _rng.Next(++n) == 0) pick = i;
        return pick;
    }

    void Glance(float dt)
    {
        _aiGoal = _aiAt;
        int top = Top();
        if (top >= 0 && top != _aiFocus && _aiSus[top] > 0.6f && Quiet) { _aiFocus = top; _aiT = Rand(0.6f, 1.1f); }
        else if (_aiFocus < 0 || _aiFocus < Seats && !Class[_aiFocus].Active) { _aiFocus = NextLook(); _aiT = Rand(0.55f, 1.1f); }
        int f = _aiFocus;
        if (f < 0) { Resume(); return; }
        if (!Facing || Off(f) > 0.12f || (_aiT -= dt) > 0f || !Quiet) return;

        if (f == Seats) ToolsAct(Seats, ActShut, 0);
        else if (_aiSus[f] > 0.45f)
        {
            // Coś mu nie pasuje, ale dowodu nie ma: podejdzie bliżej albo wyrwie do odpowiedzi.
            bool duck = Class[f].Has(Ducked);
            _aiSus[f] *= 0.4f;
            if (_aiPatrolIn <= 0f && (duck || _rng.Next(3) == 0)) { Patrol(f); return; }
            if (AskWait <= 0f) Action(Seats, 1, (byte)f);
        }
        if (--_aiLooks > 0) { _aiFocus = NextLook(); _aiT = Rand(0.55f, 1.1f); }
        else Resume();
    }

    void Resume()
    {
        int n = 0, pick = -1;
        for (int i = 0; i < Seats; i++)
            if (Class[i].Active && _rng.Next(++n) == 0) pick = i;
        if (pick >= 0 && _aiPatrolIn <= 0f && (Board >= BoardSeconds || _rng.Next(5) < 2)) { Patrol(pick); return; }
        _ai = Ai.Write;
        _aiFocus = -1;
        _aiT = Rand(4.5f, 8.5f);
    }

    /// Spacer przejściem do ławki: z bliska widać, co dzieje się pod blatem.
    void Patrol(int seat)
    {
        var d = Desk(seat);
        _ai = Ai.Patrol;
        _aiFocus = seat;
        _aiGoal = new Vector2(d.X < 0f ? -1.25f : 1.25f, MathF.Min(4.6f, d.Z + 0.25f));
        _aiT = Rand(1.4f, 2.4f);
        _aiPatrolIn = Rand(38f, 60f);
    }

    /// Kreda i obowiązki z Jobs. Zwraca true, gdy prowadzący jest nimi zajęty.
    bool Errand(float dt)
    {
        if (Busy)
        {
            if (Mini && (_aiFix -= dt) <= 0f) JobsAct(Seats, ActFixed, 0);
            _ai = Ai.Errand; _aiGoal = _aiAt; _aiFocus = -1;
            return true;
        }
        int job = Empty ? 0 : Job;
        if (job >= JobDone) { _aiWait = -1f; _aiGo = false; return false; }
        if (!_aiGo)
        {
            if (_aiWait < 0f) _aiWait = job == JobLight ? Rand(0.8f, 1.6f) : Rand(1.5f, 4f);   // zanim się zorientuje
            _aiWait = MathF.Max(0f, _aiWait - dt);
            if (_aiWait > 0f || !Quiet) return false;
            _aiGo = true;
        }
        _ai = Ai.Errand; _aiGoal = JobSpot[job]; _aiFocus = -1;
        if (Pos.DistanceTo(JobSpot[job]) < JobReach * 0.8f)
        {
            JobsAct(Seats, job == 0 ? ActRefill : ActUse, (byte)job);
            _aiFix = Rand(6f, 10f);
            _aiWait = -1f;
            _aiGo = false;
        }
        return true;
    }

    /// Następny punkt drogi: między przejściami tylko przodem sali, biurko omija narożnikiem przy tablicy.
    Vector2 Way()
    {
        var g = Walk(_aiGoal);
        var corner = new Vector2(1.5f, -4.2f);
        bool aisle = _aiAt.Y > -1.9f, goalAisle = g.Y > -1.9f;
        if (aisle && (!goalAisle || MathF.Abs(g.X - _aiAt.X) > 0.4f)) return new Vector2(_aiAt.X, -2.15f);
        bool side = _aiAt.X > 1.6f && _aiAt.Y < -3.9f, goalSide = g.X > 1.6f && g.Y < -3.9f;
        if (!aisle && side != goalSide && (side || _aiAt != corner)) return corner;
        if (!aisle && goalAisle && MathF.Abs(g.X - _aiAt.X) > 0.05f) return new Vector2(g.X, -2.15f);
        return g;
    }

    void Steer(float dt, bool write)
    {
        var way = Way();
        var step = way - _aiAt;
        bool moving = step.Length() > 0.05f;
        _aiAt = Walk(_aiAt.MoveToward(way, Speed * dt));

        float yaw = 0f, pitch = 0f;                 // domyślnie tablica
        int f = _aiFocus;
        bool near = f == Seats || (uint)f < Seats && (!moving || new Vector2(Eye(f).X, Eye(f).Z).DistanceTo(_aiAt) < 3.4f);
        if (near)
        {
            var d = (AimAt(f) - Head).Normalized();
            yaw = MathF.Atan2(-d.X, -d.Z);
            pitch = MathF.Asin(Math.Clamp(d.Y, -1f, 1f));
        }
        else if (moving) { yaw = MathF.Atan2(-step.X, -step.Y); pitch = -0.08f; }
        else if (_ai == Ai.Errand) { yaw = _aiYaw; pitch = -0.35f; }
        _aiYaw += Mathf.Clamp(Mathf.Wrap(yaw - _aiYaw, -Mathf.Pi, Mathf.Pi), -4.2f * dt, 4.2f * dt);
        _aiPitch = Mathf.MoveToward(_aiPitch, pitch, 2.5f * dt);

        InPos = _aiAt;
        InYaw = _aiYaw;
        InPitch = _aiPitch;
        InWrite = write && MathF.Abs(Mathf.Wrap(_aiYaw, -Mathf.Pi, Mathf.Pi)) < 0.3f;
        // Kreda idzie po tablicy ludzkim tempem; po złej odpowiedzi albo zagadaniu prowadzący przyspiesza (Bonus).
        if (InWrite) Trace = MathF.Min(BoardLimit, MathF.Min(Board + 0.4f, MathF.Max(Trace, Board) + dt * (Bonus > 0f ? 1.15f : 0.62f)));
    }

    public void CoopPack(byte[] b, int at)
    {
        Array.Clear(b, at, 24);
        b[at] = Mood;
        b[at + 1] = (byte)(Suspect + 1);
        b[at + 2] = (byte)(Stare * 255f);
        b[at + 3] = (byte)(DivSeat + 1);
        b[at + 4] = (byte)Mathf.CeilToInt(DivT * 50f);
        for (int i = 0; i < Seats; i++)
        {
            b[at + 5 + i] = (byte)Mathf.CeilToInt(DivCd[i] * 4f);
            b[at + 9 + i] = (byte)Mathf.CeilToInt(HushCd[i] * 4f);
        }
        b[at + 13] = DivN;
        b[at + 14] = HushN;
        b[at + 15] = HushBy;
    }

    public void CoopRead(byte[] b, int at)
    {
        Mood = Math.Min(b[at], (byte)Ai.Divert);
        Suspect = Math.Min((int)b[at + 1], Seats) - 1;
        Stare = b[at + 2] / 255f;
        DivSeat = Math.Min((int)b[at + 3], Seats) - 1;
        DivT = b[at + 4] / 50f;
        for (int i = 0; i < Seats; i++)
        {
            DivCd[i] = b[at + 5 + i] / 4f;
            HushCd[i] = b[at + 9 + i] / 4f;
        }
        DivN = b[at + 13];
        HushN = b[at + 14];
        HushBy = Math.Min(b[at + 15], (byte)Seats);
    }
}

public partial class OnlineRoom
{
    CanvasLayer? _coop;
    Label _cMood = null!, _cWarn = null!, _cHelp = null!, _cNote = null!;
    ColorRect _cBar = null!, _cFill = null!;
    float _cNoteT, _cClock;
    byte _cDivN, _cHushN;
    bool _cG, _cT;
    static readonly string[] CMood =
    {
        "Prowadzący pisze na tablicy", "Prowadzący rozgląda się po sali", "Prowadzący idzie między ławki",
        "Prowadzący jest zajęty", "Prowadzący dał się zagadać",
    };

    Label CoopLabel(int size, float top, float bottom, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var l = UiKit.Lbl("", size, Colors.White, UiKit.PlainBold);
        l.HorizontalAlignment = align;
        l.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.85f));
        l.AddThemeConstantOverride("outline_size", 7);
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        l.AnchorLeft = 0f; l.AnchorRight = 1f;
        l.OffsetLeft = 28f; l.OffsetRight = -28f; l.OffsetTop = top; l.OffsetBottom = bottom;
        _coop!.AddChild(l);
        return l;
    }

    void CoopBegin(ClassLink link)
    {
        CoopClear();
        _coop = new CanvasLayer { Layer = 13 };
        AddChild(_coop);
        // pod oczami prowadzącego (do 140) i dookoła kartki z komunikatem (176-220), nad pytaniem z odpytywania (296)
        _cMood = CoopLabel(18, 144f, 170f);
        _cWarn = CoopLabel(24, 220f, 252f);
        _cNote = CoopLabel(18, 268f, 294f);
        _cHelp = CoopLabel(17, -162f, -108f, HorizontalAlignment.Left);
        _cHelp.AnchorTop = _cHelp.AnchorBottom = 1f;
        _cBar = new ColorRect { Color = new Color(0f, 0f, 0f, 0.55f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _cBar.AnchorLeft = _cBar.AnchorRight = 0.5f;
        _cBar.OffsetLeft = -130f; _cBar.OffsetRight = 130f; _cBar.OffsetTop = 256f; _cBar.OffsetBottom = 266f;
        _coop.AddChild(_cBar);
        _cFill = new ColorRect { Color = new Color("ff5a3c"), MouseFilter = Control.MouseFilterEnum.Ignore };
        _cFill.Position = new Vector2(2f, 2f);
        _cBar.AddChild(_cFill);
        _cDivN = link.Match.DivN; _cHushN = link.Match.HushN;
        _cNoteT = _cClock = 0f;
        _cG = _cT = true;
    }

    void CoopClear()
    {
        if (_coop != null && GodotObject.IsInstanceValid(_coop)) _coop.QueueFree();
        _coop = null;
    }

    void CoopView(ClassLink link, float dt)
    {
        if (_coop == null) return;
        var m = link.Match;
        int me = link.Seat;
        bool live = m.Stage == LessonMatch.Phase.Playing && !m.Over;
        bool mine = live && (uint)me < LessonMatch.Seats && m.Class[me].Active;
        _coop.Visible = live;
        if (!live) { _cDivN = m.DivN; _cHushN = m.HushN; return; }
        _cClock += dt;

        // wejście: zbocze klawisza, o skutku decyduje gospodarz
        bool focus = GetWindow().HasFocus();
        bool g = focus && Input.IsPhysicalKeyPressed(Key.H), t = focus && Input.IsPhysicalKeyPressed(Key.Y);
        bool canDivert = mine && m.DivCd[me] <= 0f && m.DivT <= 0f && !m.Busy;
        bool canHush = mine && m.HushCd[me] <= 0f && m.Snitch is 1 or 2 && m.Target >= 0 && m.Target != me;
        if (g && !_cG && canDivert) link.Act(LessonMatch.ActDivert);
        if (t && !_cT && canHush) link.Act(LessonMatch.ActHush);
        _cG = g; _cT = t;

        // zapowiedzi: co robi prowadzący i na kogo patrzy
        _cMood.Text = CMood[Math.Min((int)m.Mood, CMood.Length - 1)];
        _cMood.Modulate = m.Mood is 1 or 2 ? new Color("ffe27a") : new Color(1f, 1f, 1f, 0.8f);
        bool onMe = mine && m.Suspect == me, onMate = m.Suspect >= 0 && !onMe;
        _cWarn.Text = onMe ? (m.Stare > 0.02f ? "Prowadzący ci się przygląda!" : "Prowadzący patrzy na ciebie")
            : onMate ? $"Prowadzący przygląda się ławce {m.Suspect + 1}" + (m.Stare > 0.02f && canDivert ? "  ·  [H] zagadaj go!" : "") : "";
        _cWarn.Modulate = m.Stare > 0.02f
            ? new Color("ff5a3c").Lerp(Colors.White, 0.5f + 0.5f * Mathf.Sin(_cClock * 14f))
            : onMe ? new Color("ffe27a") : new Color(1f, 1f, 1f, 0.85f);
        _cBar.Visible = m.Suspect >= 0 && m.Stare > 0.02f;
        _cFill.Size = new Vector2(256f * m.Stare, 6f);

        // zdarzenia zespołu
        if (m.DivN != _cDivN)
        {
            _cDivN = m.DivN;
            if (m.DivSeat >= 0)
                Note(m.DivSeat == me ? "— Panie profesorze, mam pytanie!   Teraz to ty jesteś na widoku."
                    : $"Ławka {m.DivSeat + 1} zagaduje prowadzącego. Macie chwilę!");
        }
        if (m.HushN != _cHushN)
        {
            _cHushN = m.HushN;
            Note(m.HushBy == me + 1 ? "— Ciii!   Kapuś odpuścił, ale prowadzący usłyszał syknięcie."
                : $"Ławka {m.HushBy} ucisza kapusia. Prowadzący się odwraca!");
        }
        _cNoteT = MathF.Max(0f, _cNoteT - dt);
        _cNote.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_cNoteT, 0f, 1f));

        // podpowiedź z licznikami
        if (!mine) { _cHelp.Text = ""; return; }
        string divert = m.DivCd[me] > 0f ? $"za {Mathf.CeilToInt(m.DivCd[me])} s"
            : m.Busy ? "prowadzący zajęty" : m.DivT > 0f ? "już zagadany" : "gotowe — odciąga wzrok od kolegi, ale ściąga go na ciebie";
        string hush = m.HushCd[me] > 0f ? $"za {Mathf.CeilToInt(m.HushCd[me])} s"
            : canHush ? $"TERAZ — kapuś patrzy na ławkę {m.Target + 1}!" : "gdy kapuś ogląda się na kolegę";
        _cHelp.Text = $"[H] Zagadaj prowadzącego  ·  {divert}" + (m.SnitchOn ? $"\n[Y] Ucisz kapusia  ·  {hush}" : "");
        _cHelp.Modulate = canHush ? new Color("ffe27a") : new Color(1f, 1f, 1f, 0.82f);

        void Note(string text)
        {
            _cNote.Text = text;
            _cNoteT = 3.5f;
        }
    }
}
