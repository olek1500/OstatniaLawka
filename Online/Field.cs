using Godot;
using System;

namespace OstatniaLawka;

/// WF online: prowadzący jest napastnikiem i trenerem, studenci razem bronią bramki na Orliku z gry solo.
/// Piłkę, strzały, obrony i punkty liczy gospodarz. Klient wysyła ruch, wzrok i gesty, a rysuje z migawki.
internal sealed partial class LessonMatch
{
    public const int FGoalsNeed = 6, FPtsNeed = 24;
    public const float FKeeperSpeed = 3.4f, FRunSpeed = 5.2f, FTake = 1.35f, FEyeY = 1.7f, FMaxPower = 1.3f;
    public const float FDiveFly = 0.5f, FDiveDown = 0.8f, FJump = 0.62f, FPuff = 1.6f;
    const float FCurl = 20f, FPlane = PitchState.KeeperZ - 0.2f;
    static readonly float[] FReach = { 0.95f, 0.6f, 0.46f, 0.4f };      // im więcej bramkarzy, tym krótsze ręce każdego
    static readonly float[] FStretch = { 0.75f, 0.45f, 0.4f, 0.4f };   // o tyle dalej w rzucie
    static readonly Vector2[] FSpots = { new(0f, -7f), new(-4.5f, -8.5f), new(3.5f, -11f), new(5.5f, -6.5f), new(-2.5f, -12.5f), new(-6f, -5.5f) };

    public enum FBall : byte { Spot, Live, Held, Dead }
    public enum FEvent : byte { None, Goal, Catch, Parry, Post, Miss, Card, False, Puff }

    public sealed class Keeper
    {
        public float X, T, Lung, Bench;
        public byte Dive, Saves, Puffs, Cards;       // Dive: 0 stoi, 1 rzut w lewo (-X), 2 w prawo, 3 wyskok
        public bool Vape;
        public bool Down => Dive is 1 or 2 && T >= FDiveFly;
        public bool Busy => Vape || Lung > 0.05f || Bench > 0f;   // z e-papierosem w ręce nie złapiesz, jak w grze solo
    }

    public readonly Keeper[] FK = { new(), new(), new(), new() };
    public FBall FMode;
    public Vector3 FPos, FVel;
    public Vector2 FStriker;
    public float FYaw, FPitch, FPower, FWait, FSpin;
    public byte FGoals, FPts, FKicks, FFeints, FEvents, FTurn, FWho;   // FTurn: kto teraz łapie, reszta tylko paruje
    public FEvent FLast;
    readonly ClassPad[] _fPads = new ClassPad[Seats + 1];
    float _fModeT, _fStill, _fFeint, _fSaid;
    bool _fCharge, _fNet;
    int _fSpot, _fHolder;
    Vector2 _fRun;

    public static float FLine(int seat) => (seat - 1.5f) * 1.1f;
    /// Sam na sam piłka leci tyle co w kampanii (ok. 0,55 s). Im gęściej w bramce, tym mocniejszy strzał.
    float FGain => 8f + 2f * Math.Clamp(Count, 1, Seats);
    bool CanTake => FMode is FBall.Spot or FBall.Live && FPos.Y < 1.1f && new Vector2(FPos.X, FPos.Z).DistanceTo(FStriker) < FTake;

    public void FieldStart()
    {
        for (int i = 0; i < Seats; i++) FK[i] = new Keeper { X = FLine(i) };
        FGoals = FPts = FKicks = FFeints = FEvents = FWho = 0;
        FLast = FEvent.None;
        FStriker = new Vector2(0f, -9f);
        FYaw = Mathf.Pi;
        FPitch = FPower = FWait = _fFeint = 0f;
        _fRun = Vector2.Zero;
        _fCharge = false;
        _fSpot = 0;
        _fSaid = 0f;
        for (int i = 0; i < Seats; i++) _fPads[i] = new ClassPad { Pos = new Vector2(FLine(i), 0f) };
        _fPads[Seats] = new ClassPad { Pos = FStriker, Yaw = 180f };
        FTurn = Seats - 1;
        Respawn();
    }

    /// Zanim dojdzie pierwszy pakiet gracza, pokój podaje pozycje startowe z sali: na boisku nikt nie ma za nimi biec.
    public void FieldFeed(int seat, ClassPad pad)
    {
        if ((uint)seat > Seats) return;
        if (seat == Seats ? pad.Pos == Spawn || pad.Pos == Vector2.Zero : pad.Equals(default(ClassPad))) _fPads[seat].Flags = 0;
        else _fPads[seat] = pad;
    }

    public void FieldStep(float dt)
    {
        _fSaid += dt;
        if (Class[FTurn].Peer == 0) NextTurn();      // łapacz wyszedł z gry
        StepStriker(dt);
        for (int i = 0; i < Seats; i++) if (Class[i].Peer != 0) StepKeeper(i, dt);
        StepBall(dt);
        if (FGoals >= FGoalsNeed) Finish(Ending.Caught, true);
        else if (FPts >= FPtsNeed || Left <= 0f) Finish(Ending.Passed, false);
    }

    /// Po dzwonku albo ostatnim golu piłka dolatuje, ale nic już nie zmienia w wyniku.
    void FieldAfter(float dt)
    {
        FPower = 0f;
        foreach (var k in FK) if (k.Dive != 0) k.T = MathF.Min(k.T + dt, k.Dive == 3 ? FJump : FDiveFly + 0.4f);
        if (FMode == FBall.Dead) Settle(dt);
        else if (FMode == FBall.Live) { _fNet = MathF.Abs(FPos.X) < PitchState.HalfGoal; Settle(dt); }
    }

    /// Klient widzi tylko ostatnie zdarzenie z migawki, więc buch nie może zasłonić świeżego gola ani obrony.
    void FSay(FEvent e, int who)
    {
        if (e == FEvent.Puff && _fSaid < 0.15f) return;
        if (e != FEvent.Puff) _fSaid = 0f;
        FLast = e;
        FWho = (byte)who;
        FEvents++;
    }

    /// Piłka wraca na kolejny punkt, a rękawice łapacza przechodzą na następnego bramkarza.
    void Respawn()
    {
        var s = FSpots[_fSpot++ % FSpots.Length];
        FPos = new Vector3(s.X, PitchState.BallR, s.Y);
        FVel = Vector3.Zero;
        FMode = FBall.Spot;
        FSpin = _fModeT = _fStill = 0f;
        NextTurn();
    }

    void NextTurn()
    {
        for (int n = 1; n <= Seats; n++)
        {
            int i = (FTurn + n) % Seats;
            if (Class[i].Peer != 0) { FTurn = (byte)i; break; }
        }
    }

    // ---------- napastnik ----------

    void StepStriker(float dt)
    {
        var pad = _fPads[Seats];
        var was = FStriker;
        FStriker = FStriker.MoveToward(pad.Pos.Clamp(new Vector2(-8.5f, -16f), new Vector2(8.5f, -1.5f)), FRunSpeed * 1.5f * dt);
        if (dt > 0f) _fRun = _fRun.Lerp((FStriker - was) / dt, 1f - MathF.Exp(-dt / 0.12f));
        Gaze();
        FWait = MathF.Max(0f, FWait - dt);
        _fFeint = MathF.Max(0f, _fFeint - dt);
        bool press = (pad.Flags & 1) != 0;
        if (press && FWait <= 0f && CanTake)
        {
            FPower = MathF.Min(FMaxPower, FPower + dt / 0.9f);
            _fCharge = true;
            return;
        }
        if (_fCharge && !press && FPower > 0.08f && CanTake) Shoot();
        FPower = 0f;
        _fCharge = false;
    }

    void Gaze()
    {
        FYaw = Mathf.DegToRad(_fPads[Seats].Yaw);
        FPitch = Mathf.DegToRad(Mathf.Clamp(_fPads[Seats].Pitch, -60f, 60f));
    }

    /// Kamera nad prawym barkiem, żeby trener nie zasłaniał sobie bramki. Z niej idzie też celownik strzału i gwizdka.
    public static Vector3 FCam(Vector2 at, float yaw, float pitch)
    {
        var p = new Vector3(at.X + 0.7f * MathF.Cos(yaw), FEyeY + 0.55f, at.Y - 0.7f * MathF.Sin(yaw)) - LookDir(yaw, pitch) * 3.2f;
        return p with { Y = MathF.Max(p.Y, 0.35f) };
    }

    /// Celownik wskazuje punkt w bramce, siła daje prędkość. Słaby strzał opada pod celownik, przeładowany ucieka,
    /// a bieg w bok podkręca piłkę: leci łukiem, ale wraca w to samo miejsce.
    void Shoot()
    {
        var dir = LookDir(FYaw, FPitch);
        var from = FCam(FStriker, FYaw, FPitch);
        var aim = from + dir * (dir.Z > 0.05f ? MathF.Min(60f, (PitchState.LineZ - from.Z) / dir.Z) : 30f);
        float over = MathF.Max(0f, FPower - 1f), power = MathF.Min(FPower, 1f);
        float wild = 0.2f + 6f * over + 0.1f * _fRun.Length();
        aim += new Vector3(Rand(-wild, wild), Rand(-0.4f, 1f) * wild, 0f);
        aim.Y = MathF.Max(aim.Y, 0.15f);
        var to = aim - FPos;
        float time = to.Length() / (10f + FGain * power + 4f * over);
        FVel = to / time + Vector3.Up * (0.42f * 9.8f * time);
        FSpin = Mathf.Clamp(_fRun.Dot(new Vector2(MathF.Cos(FYaw), -MathF.Sin(FYaw))) / FRunSpeed, -1f, 1f);
        var flat = new Vector3(FVel.Z, 0f, -FVel.X);
        if (flat.LengthSquared() > 1f) FVel -= flat.Normalized() * (0.5f * FSpin * FCurl * time);
        FMode = FBall.Live;
        _fModeT = _fStill = 0f;
        FKicks++;
    }

    // ---------- bramkarze ----------

    void StepKeeper(int i, float dt)
    {
        var k = FK[i];
        var pad = _fPads[i];
        k.Bench = MathF.Max(0f, k.Bench - dt);
        if (k.Dive != 0)
        {
            k.T += dt;
            if (k.Dive < 3 && k.T < FDiveFly) k.X = Mathf.Clamp(k.X + (k.Dive == 1 ? -3.4f : 3.4f) * dt, -3.2f, 3.2f);
            if (k.T >= (k.Dive == 3 ? FJump : FDiveFly + FDiveDown)) { k.Dive = 0; k.T = 0f; }
            return;
        }
        k.X = Mathf.MoveToward(k.X, Mathf.Clamp(pad.Pos.X, -2.9f, 2.9f), FKeeperSpeed * 1.5f * dt);
        bool raise = (pad.Flags & Raised) != 0 && k.Bench <= 0f && (k.Vape || k.Lung <= 0f);   // następny buch dopiero po pełnym wydechu
        if (raise) k.Lung = MathF.Min(1f, k.Lung + dt / FPuff);
        else if (k.Lung > 0f)
        {
            if (k.Vape && k.Lung >= 0.97f) { k.Puffs++; FPts++; FSay(FEvent.Puff, i); }
            k.Lung = MathF.Max(0f, k.Lung - dt / 0.6f);      // wydech: chmurę jeszcze widać i ręce są zajęte
        }
        k.Vape = raise;
    }

    bool Covers(int i, Vector3 at)
    {
        var k = FK[i];
        if (k.Busy) return false;
        int n = Math.Clamp(Count, 1, Seats) - 1;
        float r = FReach[n] * (i == FTurn ? 1f : 0.85f), left = r, right = r, top = PitchState.TopStand;
        if (k.Dive == 3) { left = right = 0.75f * r; top = 2.45f; }
        else if (k.Dive != 0)
        {
            float far = r + (k.Down ? 0.67f : 1f) * FStretch[n];
            left = k.Dive == 1 ? far : 0.25f;
            right = k.Dive == 2 ? far : 0.25f;
            top = k.Down ? 0.6f : 1.95f;
        }
        float d = at.X - k.X;
        return d >= -left && d <= right && at.Y <= top;
    }

    void Save(int i, Vector3 at)
    {
        var k = FK[i];
        k.Saves++;
        bool clean = i == FTurn && (FVel.Length() < 10f + 0.55f * FGain || MathF.Abs(at.X - k.X) < 0.45f);
        FSpin = _fModeT = _fStill = 0f;
        if (clean)
        {
            FPts += (byte)(k.Dive != 0 ? 3 : 2);
            _fHolder = i;
            FMode = FBall.Held;
            FSay(FEvent.Catch, i);
            return;
        }
        // Sparowana piłka zostaje w grze: napastnik może dobijać, póki bramkarz leży.
        FPts++;
        FPos = at with { Z = FPlane - 0.05f };
        FVel = new Vector3(0.3f * FVel.X + (at.X >= k.X ? 1f : -1f) * Rand(1.5f, 4f), Rand(2f, 4.5f), -FVel.Z * Rand(0.3f, 0.5f));
        FSay(FEvent.Parry, i);
    }

    // ---------- piłka ----------

    void Fly(float dt)
    {
        var flat = new Vector3(FVel.Z, 0f, -FVel.X);
        if (FSpin != 0f && flat.LengthSquared() > 1f) FVel += flat.Normalized() * (FSpin * FCurl * dt);
        FVel.Y -= 9.8f * dt;
        FPos += FVel * dt;
        if (FPos.Y > PitchState.BallR) return;
        FPos.Y = PitchState.BallR;
        FSpin = 0f;
        FVel.Y = FVel.Y < -1.5f ? -0.55f * FVel.Y : 0f;
        var roll = new Vector2(FVel.X, FVel.Z).MoveToward(Vector2.Zero, 2.4f * dt);
        FVel.X = roll.X;
        FVel.Z = roll.Y;
    }

    /// Lot w siatkę albo za bramkę, jak w grze solo.
    void Settle(float dt)
    {
        Fly(dt);
        float lim = PitchState.LineZ + (_fNet ? 1.1f : 3f);
        if (FPos.Z > lim) { FPos.Z = lim; FVel = new Vector3(0f, FVel.Y, 0f); }
    }

    void StepBall(float dt)
    {
        _fModeT += dt;
        if (FMode == FBall.Spot) return;
        if (FMode == FBall.Held)
        {
            var k = FK[_fHolder];
            FPos = new Vector3(k.X, k.Down ? 0.4f : 1.15f, PitchState.KeeperZ - 0.3f);
            FVel = Vector3.Zero;
            if (_fModeT > 1.4f) Respawn();
            return;
        }
        if (FMode == FBall.Dead)
        {
            Settle(dt);
            if (_fModeT > 1.8f) Respawn();
            return;
        }
        var was = FPos;
        Fly(dt);
        if (MathF.Abs(FPos.X) > 9.3f) { FPos.X = MathF.Sign(FPos.X) * 9.3f; FVel.X *= -0.5f; }
        if (FPos.Z < -19f) { FPos.Z = -19f; FVel.Z *= -0.5f; }
        Vector3 Cross(float z) => was.Lerp(FPos, (z - was.Z) / (FPos.Z - was.Z));
        if (was.Z < FPlane && FPos.Z >= FPlane)
        {
            var at = Cross(FPlane);
            int who = -1;
            for (int i = 0; i < Seats; i++)
                if (Class[i].Peer != 0 && (who < 0 || i == FTurn) && Covers(i, at)) who = i;
            if (who >= 0) { Save(who, at); return; }
        }
        if (was.Z < PitchState.LineZ && FPos.Z >= PitchState.LineZ)
        {
            var at = Cross(PitchState.LineZ);
            float dx = MathF.Abs(at.X) - PitchState.HalfGoal, dy = at.Y - PitchState.GoalH;
            if (dx < 0.16f && dy < 0.16f && (dx > -0.06f || dy > -0.06f))
            {
                FPos = at with { Z = PitchState.LineZ - 0.05f };
                FVel = new Vector3(0.6f * FVel.X, 0.5f * FVel.Y, -0.55f * FVel.Z);
                FSpin = 0f;
                FSay(FEvent.Post, Seats);
                return;
            }
            _fNet = dx < 0f && dy < 0f;
            if (_fNet) FGoals++; else FPts++;
            FSay(_fNet ? FEvent.Goal : FEvent.Miss, Seats);
            FMode = FBall.Dead;
            _fModeT = 0f;
            return;
        }
        _fStill = FPos.Y <= PitchState.BallR + 0.01f && FVel.Length() < 0.6f ? _fStill + dt : 0f;
        // Piłka, do której napastnik nie dojdzie, wraca szybko. Ta w jego zasięgu czeka na dobitkę.
        if (!_fCharge && (_fStill > (FPos.Z > -0.4f || FPos.Z < -17f ? 0.8f : 5f) || _fModeT > 14f)) Respawn();
    }

    // ---------- akcje: 90 zwód, 91 gwizdek, 92 rzut w lewo, 93 rzut w prawo, 94 wyskok ----------

    public void FieldAct(int seat, byte code, byte value)
    {
        if (Over) return;
        if (seat == Seats && code == 90 && _fCharge && _fFeint <= 0f)
        {
            // Zamach bez strzału: kto rzucił się za wcześnie, leży. Trzymany LPM od razu ładuje od nowa.
            FPower = 0f;
            _fCharge = false;
            FWait = 0.3f;
            _fFeint = 1.2f;
            FFeints++;
        }
        else if (seat == Seats && code == 91 && FWait <= 0f)
        {
            Gaze();                 // liczy się wzrok z tego samego pakietu co gwizdek
            var dir = LookDir(FYaw, FPitch);
            var from = FCam(FStriker, FYaw, FPitch);
            int best = -1;
            float min = 1.1f;
            for (int i = 0; i < Seats; i++)
            {
                if (Class[i].Peer == 0 || FK[i].Bench > 0f) continue;
                var v = new Vector3(FK[i].X, 1.5f, PitchState.KeeperZ) - from;
                if (v.Dot(dir) <= 0f) continue;
                float d = (v - dir * v.Dot(dir)).Length();
                if (d < min) { min = d; best = i; }
            }
            if (best >= 0 && (FK[best].Vape || FK[best].Lung > 0.05f))
            {
                var k = FK[best];
                k.Bench = 7f;
                k.Lung = 0f;
                k.Vape = false;
                k.Cards++;
                FPts = (byte)Math.Max(0, FPts - 2);
                FSay(FEvent.Card, best);
            }
            else
            {
                FWait = 3f;
                FSay(FEvent.False, Seats);
            }
        }
        else if ((uint)seat < Seats && code is >= 92 and <= 94 && FK[seat] is { Dive: 0, Busy: false } k)
        {
            k.Dive = (byte)(code - 91);
            k.T = 0f;
        }
    }

    // ---------- migawka: 73 ze 160 bajtów ----------

    static void FPut(byte[] b, ref int at, float v)
    {
        short s = (short)Math.Clamp(Mathf.RoundToInt(v * 100f), short.MinValue, short.MaxValue);
        b[at++] = (byte)s;
        b[at++] = (byte)(s >> 8);
    }

    static float FGet(byte[] b, ref int at)
    {
        at += 2;
        return (short)(b[at - 2] | b[at - 1] << 8) / 100f;
    }

    public void FieldPack(byte[] b, int at)
    {
        b[at++] = (byte)FMode; b[at++] = FGoals; b[at++] = FPts; b[at++] = FKicks; b[at++] = FFeints; b[at++] = FEvents;
        b[at++] = (byte)FLast; b[at++] = FWho; b[at++] = FTurn; b[at++] = (byte)(FPower * 190f); b[at++] = (byte)(FWait * 50f);
        FPut(b, ref at, FPos.X); FPut(b, ref at, FPos.Y); FPut(b, ref at, FPos.Z);
        FPut(b, ref at, FVel.X); FPut(b, ref at, FVel.Y); FPut(b, ref at, FVel.Z);
        FPut(b, ref at, FStriker.X); FPut(b, ref at, FStriker.Y); FPut(b, ref at, FYaw); FPut(b, ref at, FPitch);
        foreach (var k in FK)
        {
            FPut(b, ref at, k.X);
            b[at++] = k.Dive; b[at++] = (byte)(k.T * 100f); b[at++] = (byte)(k.Lung * 255f); b[at++] = (byte)(k.Bench * 30f);
            b[at++] = (byte)(k.Vape ? 1 : 0); b[at++] = k.Saves; b[at++] = k.Puffs; b[at++] = k.Cards;
        }
    }

    public void FieldRead(byte[] b, int at)
    {
        FMode = (FBall)b[at++]; FGoals = b[at++]; FPts = b[at++]; FKicks = b[at++]; FFeints = b[at++]; FEvents = b[at++];
        FLast = (FEvent)b[at++]; FWho = b[at++]; FTurn = b[at++]; FPower = b[at++] / 190f; FWait = b[at++] / 50f;
        FPos = new Vector3(FGet(b, ref at), FGet(b, ref at), FGet(b, ref at));
        FVel = new Vector3(FGet(b, ref at), FGet(b, ref at), FGet(b, ref at));
        FStriker = new Vector2(FGet(b, ref at), FGet(b, ref at));
        FYaw = FGet(b, ref at);
        FPitch = FGet(b, ref at);
        foreach (var k in FK)
        {
            k.X = FGet(b, ref at);
            k.Dive = b[at++]; k.T = b[at++] / 100f; k.Lung = b[at++] / 255f; k.Bench = b[at++] / 30f;
            k.Vape = b[at++] != 0; k.Saves = b[at++]; k.Puffs = b[at++]; k.Cards = b[at++];
        }
    }

    public string FieldResult()
    {
        string text = $"Gole trenera  {FGoals}/{FGoalsNeed}   ·   Punkty bramkarzy  {FPts}/{FPtsNeed}";
        for (int i = 0; i < Seats; i++)
            if (Class[i].Peer != 0)
                text += $"\nŁawka {i + 1}   ·   obrony {FK[i].Saves}   ·   buchy {FK[i].Puffs}   ·   kartki {FK[i].Cards}";
        return text;
    }
}

public partial class OnlineRoom
{
    static readonly string[] FKits = { "d9b22e", "3f9a6b", "8a5cc2", "e2602f" };
    Node3D? _fRoot;
    readonly Camera3D _fCam = new() { Fov = 72f, Near = 0.05f, Far = 120f };
    FieldHud _fHud = null!;
    FootballerModel _fStriker = null!;
    readonly FootballerModel[] _fKeep = new FootballerModel[LessonMatch.Seats];
    readonly Node3D[] _fTip = new Node3D[LessonMatch.Seats];
    readonly MeshInstance3D[] _fPuff = new MeshInstance3D[LessonMatch.Seats];
    readonly Label3D[] _fName = new Label3D[LessonMatch.Seats];
    MeshInstance3D _fBall = null!, _fShade = null!;
    Vector2 _fLook, _fPos;
    Vector3 _fShown, _fSeen;
    float _fX, _fYaw, _fPitch, _fRoll, _fKickT, _fNoteT, _fAge;
    byte _fKicks, _fFeints, _fEvents, _fDive;
    bool _fEnd;

    static float Held(Key k) => Input.IsPhysicalKeyPressed(k) ? 1f : 0f;
    static StandardMaterial3D Sheer(Color c) => new()
    {
        AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    void FieldBuild()
    {
        var root = _fRoot = MeshKit.Pivot(this, Vector3.Zero, "WfOnline");
        root.AddChild(_fCam);
        FootballerModel Man(Node3D parent, KitLook look)
        {
            var m = new FootballerModel();
            parent.AddChild(m);
            m.Build(look);
            return m;
        }
        // Trener w dresie i bramkarze w bluzach, uszyci z tych samych zawodników co w grze solo.
        _fStriker = Man(root, new KitLook { Style = KitHair.Short, Skin = Palette.Skin[2], Hair = Palette.Hair[4], Shirt = new Color("27433a"), Shorts = new Color("24262e"), Number = "10", Pants = true, LongSleeves = true, Beard = true, Tall = 1.05f });
        var ball = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 10 };
        for (int i = 0; i < LessonMatch.Seats; i++)
        {
            var kit = new Color(FKits[i]);
            _fTip[i] = MeshKit.Pivot(root, Vector3.Zero);
            _fKeep[i] = Man(_fTip[i], new KitLook { Style = (KitHair)(i + 2), Skin = Palette.Skin[i % 4], Hair = Palette.Hair[i], Shirt = kit, Trim = Palette.Ink, Digits = Palette.Ink, Shorts = new Color("2b2e36"), Number = $"{i + 1}", Pants = true, LongSleeves = true, Gloves = true });
            _fPuff[i] = MeshKit.Add(root, ball, Sheer(new Color(0.95f, 0.97f, 1f, 0.42f)), Vector3.Zero);
            _fPuff[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _fName[i] = ClassroomProps.Text(root, "", 0.2f, kit.Lightened(0.35f), Vector3.Zero, Vector3.Zero);
            _fName[i].Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        }
        _fBall = MeshKit.Add(root, ball, MeshKit.Mat(new Color("f4f1e8"), 0.55f), Vector3.Zero);
        var patch = MeshKit.Mat(new Color("23262e"), 0.6f);
        foreach (var d in new[] { Vector3.Up, Vector3.Down, Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back })
            MeshKit.Add(_fBall, ball, patch, d * 0.34f).Scale = Vector3.One * 0.4f;
        _fShade = MeshKit.Add(root, ball, Sheer(new Color(0f, 0f, 0f, 0.38f)), Vector3.Zero);
        _fShade.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _fHud = new FieldHud { MouseFilter = Control.MouseFilterEnum.Ignore };
        _hud.AddChild(UiKit.Full(_fHud));
    }

    void FieldBegin(ClassLink link)
    {
        if (_fRoot == null) FieldBuild();
        _fRoot!.Visible = _fHud.Visible = true;
        _game.Players.Visible = _game.Coach.Visible = _game.Player.Visible = false;   // bez meczu AI i bez trenera AI
        _fCam.Environment = _game.Pitch.Env;
        _fCam.Current = true;
        _fPos = new Vector2(0f, -9f);
        _fX = LessonMatch.FLine(link.Seat);
        _fYaw = link.Teacher ? Mathf.Pi : 0f;
        _fPitch = _fRoll = _fKickT = _fAge = 0f;
        _fLook = Vector2.Zero;
        _fKicks = _fFeints = _fEvents = _fDive = 0;
        _fEnd = false;
        _fShown = _fSeen = link.Match.FPos;
        _fStriker.ResetPose(new Vector3(0f, 0f, -9f), Mathf.Pi, 5);
        for (int i = 0; i < LessonMatch.Seats; i++) _fKeep[i].ResetPose(new Vector3(LessonMatch.FLine(i), 0f, PitchState.KeeperZ), 0f, 11 + 3 * i);
        G.B.Shooter = 0;
        FieldNote(link.Teacher ? $"Strzel {LessonMatch.FGoalsNeed} goli przed dzwonkiem. Gwizdkiem łap palaczy." : $"Dotrwajcie do dzwonka albo zbierzcie {LessonMatch.FPtsNeed} pkt: obrony i buchy.", 7f);
    }

    void FieldClear()
    {
        if (_fRoot == null) return;
        _fRoot.Visible = _fHud.Visible = false;
        _fCam.ClearCurrent();
        _game.Players.Visible = _game.Coach.Visible = _game.Player.Visible = true;    // ResetFor zaraz ustawi je po swojemu
    }

    void FieldNote(string text, float time)
    {
        _fHud.Note = text;
        _fNoteT = time;
    }

    Vector3 FieldVoice(int seat) => _link is not { } l ? Vector3.Zero
        : (uint)seat < LessonMatch.Seats ? new Vector3(l.Match.FK[seat].X, 1.5f, PitchState.KeeperZ)
        : new Vector3(l.Match.FStriker.X, LessonMatch.FEyeY, l.Match.FStriker.Y);

    ClassPad FieldPad()
    {
        if (_link is not { } link) return default;
        var pad = new ClassPad { Yaw = Mathf.RadToDeg(Mathf.Wrap(_fYaw, -Mathf.Pi, Mathf.Pi)), Pitch = Mathf.RadToDeg(_fPitch) };
        if (link.Teacher)
        {
            pad.Pos = _fPos;
            pad.Flags = (byte)(Input.MouseMode == Input.MouseModeEnum.Captured && Input.IsMouseButtonPressed(MouseButton.Left) ? 1 : 0);
        }
        else
        {
            pad.Pos = new Vector2(_fX, 0f);
            pad.Flags = Input.IsPhysicalKeyPressed(Key.F) ? LessonMatch.Raised : (byte)0;
        }
        return pad;
    }

    bool FieldInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured) _fLook += motion.Relative;
            return true;
        }
        if (_link is not { } link) return false;
        bool coach = link.Teacher;
        if (e is InputEventMouseButton button)
        {
            if (!button.Pressed) return true;
            if (coach && button.ButtonIndex == MouseButton.Right) link.Act(90);
            else if (!coach && button.ButtonIndex is MouseButton.Left or MouseButton.Right) link.Act((byte)(button.ButtonIndex == MouseButton.Left ? 92 : 93));
            return true;
        }
        if (e is not InputEventKey key) return false;
        var code = key.PhysicalKeycode;
        if (code is Key.Escape or Key.V or >= Key.F1 and <= Key.F5) return false;
        if (!key.Pressed || key.Echo) return true;
        if (coach && code == Key.Q) link.Act(91);
        else if (!coach && code == Key.Space) link.Act((byte)(Input.IsPhysicalKeyPressed(Key.A) ? 92 : Input.IsPhysicalKeyPressed(Key.D) ? 93 : 94));
        return true;
    }

    /// Płynnie dogania pozycję z migawki i podaje modelowi prędkość, żeby sam stawiał kroki.
    static void Pose(FootballerModel f, Vector3 at, float dt)
    {
        var p = MeshKit.Damp(f.Pos, at, 16f, dt);
        f.Vel = (p - f.Pos) / dt;
        f.Pos = p;
    }

    void FieldView(ClassLink link, float dt)
    {
        var m = link.Match;
        bool coach = link.Teacher, live = !m.Over;
        int me = link.Seat;
        dt = Mathf.Max(dt, 1e-4f);

        // sterowanie własną postacią i kamera
        const float sens = 0.0022f;
        _fYaw -= _fLook.X * sens;
        _fPitch = Mathf.Clamp(_fPitch - _fLook.Y * sens, -0.9f, 0.9f);
        _fLook = Vector2.Zero;
        float aside = Held(Key.D) - Held(Key.A), ahead = Held(Key.W) - Held(Key.S);
        if (coach)
        {
            _fYaw = Mathf.Wrap(_fYaw, -Mathf.Pi, Mathf.Pi);
            var move = (new Vector2(-Mathf.Sin(_fYaw), -Mathf.Cos(_fYaw)) * ahead + new Vector2(Mathf.Cos(_fYaw), -Mathf.Sin(_fYaw)) * aside).LimitLength(1f);
            // w zamachu trener tylko drepcze: te pół kroku w bok to podkręcenie piłki
            if (live) _fPos = (_fPos + move * (LessonMatch.FRunSpeed * (m.FPower > 0f ? 0.45f : 1f) * dt)).Clamp(new Vector2(-8.5f, -16f), new Vector2(8.5f, -1.5f));
            _fCam.Position = LessonMatch.FCam(_fPos, _fYaw, _fPitch);
            _fCam.Rotation = new Vector3(_fPitch, _fYaw, 0f);
        }
        else if ((uint)me < LessonMatch.Seats)
        {
            var k = m.FK[me];
            _fYaw = Mathf.Clamp(_fYaw, -1.35f, 1.35f);
            if (k.Dive != 0 || !live) _fX = MeshKit.Damp(_fX, k.X, 18f, dt);
            else _fX = Mathf.Clamp(_fX + aside * LessonMatch.FKeeperSpeed * dt, -2.9f, 2.9f);
            _fRoll = MeshKit.Damp(_fRoll, k.Dive == 1 ? 1f : k.Dive == 2 ? -1f : 0f, 12f, dt);
            float hop = k.Dive == 3 ? 0.55f * Mathf.Sin(Mathf.Pi * Mathf.Min(1f, k.T / LessonMatch.FJump)) : 0f;
            _fCam.Position = new Vector3(_fX - 0.5f * _fRoll, PitchState.Eye - 0.95f * Mathf.Abs(_fRoll) + hop - (k.Bench > 0f ? 0.5f : 0f), PitchState.KeeperZ);
            _fCam.Rotation = new Vector3(_fPitch, _fYaw, 0.8f * _fRoll);
            byte dive = (byte)(k.Dive + (k.Down ? 4 : 0));
            if (dive != _fDive && dive != 0) Bus.RaiseKeeperJumped(k.Dive == 1 ? -1 : k.Dive == 2 ? 1 : 0, k.Down);
            _fDive = dive;
        }

        // piłka: między migawkami leci dalej własną prędkością
        _fAge = m.FPos != _fSeen ? 0f : _fAge + dt;
        _fSeen = m.FPos;
        var want = m.FPos + m.FVel * Mathf.Min(_fAge, 0.12f);
        var was = _fShown;
        _fShown = _fShown.DistanceTo(want) > 3f ? want : MeshKit.Damp(_fShown, want, 24f, dt);
        var spin = new Vector3(_fShown.Z - was.Z, 0f, was.X - _fShown.X);
        var basis = _fBall.Basis.Orthonormalized();
        if (spin.Length() > 1e-4f) basis = new Basis(spin.Normalized(), Mathf.Min(spin.Length() / PitchState.BallR, 26f * dt)) * basis;
        _fBall.Transform = new Transform3D(basis.Scaled(Vector3.One * 0.25f), _fShown);
        float high = Mathf.Clamp(_fShown.Y / 3f, 0f, 1f);
        _fShade.Transform = new Transform3D(Basis.FromScale(new Vector3(0.3f + 0.25f * high, 0.01f, 0.3f + 0.25f * high)), new Vector3(_fShown.X, 0.012f, _fShown.Z));

        // stan boiska z gry solo: tablica wyników, siatka i dźwięki słuchają G.B
        var s = G.S;
        var head = new Vector3(m.FStriker.X, LessonMatch.FEyeY, m.FStriker.Y);
        s.CameraPos = _fCam.Position;
        s.TeacherHead = head;
        G.B.Scored = m.FPts;
        G.B.Conceded = m.FGoals;
        if (m.FKicks != _fKicks) { _fKicks = m.FKicks; _fKickT = 1f; Bus.RaiseBallKicked(m.FPos, 1f); }
        if (m.FFeints != _fFeints) { _fFeints = m.FFeints; _fKickT = 1f; }
        if (m.FEvents != _fEvents) { _fEvents = m.FEvents; FieldEvent(m); }
        _game.Pitch.Tick(dt);
        _game.Sound.Tick(dt);

        // trener
        _fKickT = Mathf.Max(0f, _fKickT - dt / 0.4f);
        Pose(_fStriker, coach ? new Vector3(_fPos.X, 0f, _fPos.Y) : head with { Y = 0f }, dt);
        _fStriker.Wind = Mathf.Clamp(m.FPower, 0f, 1f);
        _fStriker.Kick = _fKickT;
        _fStriker.Power = 1f;
        _fStriker.Spot = m.FPower > 0f ? head + LessonMatch.LookDir(m.FYaw, m.FPitch) * 8f : _fShown;
        _fStriker.Animate(dt);

        // bramkarze
        for (int i = 0; i < LessonMatch.Seats; i++)
        {
            var k = m.FK[i];
            bool on = m.Class[i].Peer != 0;
            _fTip[i].Visible = _fName[i].Visible = on && i != me;      // własne ciało zasłaniałoby kadr
            _fPuff[i].Visible = on && !k.Vape && k.Lung > 0.02f;
            if (!on) continue;
            var f = _fKeep[i];
            Pose(f, new Vector3(i == me ? _fX : k.X, 0f, PitchState.KeeperZ), dt);
            // Rzut kładzie całą sylwetkę wokół bioder, wyskok ją unosi.
            float fly = k.Dive is 1 or 2 ? Mathf.Clamp(Mathf.Min(k.T / 0.3f, (LessonMatch.FDiveFly + LessonMatch.FDiveDown - k.T) / 0.25f), 0f, 1f) : 0f;
            float lift = k.Dive == 3 ? 0.55f * Mathf.Sin(Mathf.Pi * Mathf.Min(1f, k.T / LessonMatch.FJump))
                : fly * Mathf.Lerp(0.25f, -0.35f, Mathf.SmoothStep(0.3f, LessonMatch.FDiveFly, k.T));
            var tip = new Basis(Vector3.Back, (k.Dive == 1 ? 1.4f : -1.4f) * fly);
            var hip = f.Pos + Vector3.Up * 0.55f;
            _fTip[i].Transform = new Transform3D(tip, hip - tip * hip + Vector3.Up * lift);
            f.Guard = f.Square = 1f;
            f.Spot = f.Reach = _fShown;
            f.Act = k.Bench > 0f ? KitAct.Slump : k.Vape ? KitAct.Call : k.Dive != 0 || _fShown.Z > 1.5f ? KitAct.Grab : KitAct.None;
            f.Animate(dt);
            _fName[i].Position = f.Pos + Vector3.Up * 2.15f;
            _fName[i].Text = k.Bench > 0f ? $"Ł. {i + 1}  ·  kartka" : i == m.FTurn && m.Count > 1 ? $"Ł. {i + 1}  ·  łapie" : $"Ł. {i + 1}";
            // Dym niesie ten sam wiatr, który na Orliku rozwiewa chmurę w grze solo.
            float out_ = 1f - k.Lung;
            _fPuff[i].Position = f.Pos + new Vector3(0f, 1.62f, -0.3f) + Pitch.Wind * (2.2f * out_);
            _fPuff[i].Scale = Vector3.One * (0.25f + 0.9f * out_);
        }

        // HUD
        var h = _fHud;
        int left = Mathf.CeilToInt(m.Left);
        if (m.Over && !_fEnd)
        {
            _fEnd = true;
            FieldNote(m.TeacherWon ? $"Koniec! Trener strzelił {LessonMatch.FGoalsNeed} goli i wygrywa."
                : m.FPts >= LessonMatch.FPtsNeed ? $"Koniec! Bramkarze mają {m.FPts} pkt i wygrywają." : "Dzwonek! Bramka obroniona, wygrywają bramkarze.", 9f);
        }
        _fNoteT -= dt;
        h.NoteT = _fNoteT;
        h.Top = $"{left / 60}:{left % 60:00}   ·   Trener  {m.FGoals}/{LessonMatch.FGoalsNeed}   ·   Bramkarze  {m.FPts}/{LessonMatch.FPtsNeed}";
        h.Cross = live;
        h.Bar = -1f;
        if (coach)
        {
            bool near = new Vector2(_fShown.X, _fShown.Z).DistanceTo(_fPos) < LessonMatch.FTake;
            if (m.FPower > 0f) { h.Bar = m.FPower / LessonMatch.FMaxPower; h.Mark = 1f / LessonMatch.FMaxPower; h.Hot = m.FPower > 1f; h.BarName = h.Hot ? "ZA MOCNO!" : "SIŁA"; }
            h.Hint = m.FWait > 0.35f ? $"Fałszywy gwizdek. Strzelisz za {m.FWait:0.0} s"
                : m.FPower > 0f ? "Puść LPM  strzał w celownik      PPM  zwód      A / D  podkręcenie"
                : near ? "Przytrzymaj LPM  zamach      Q  gwizdek na palacza"
                : "WASD  biegnij do piłki      Q  gwizdek na palacza z e-papierosem";
        }
        else if ((uint)me < LessonMatch.Seats)
        {
            var k = m.FK[me];
            if (k.Lung > 0f) { h.Bar = k.Lung; h.Mark = 0.97f; h.Hot = false; h.BarName = k.Vape ? "BUCH" : "WYDECH"; }
            if (m.Count > 1) h.Top += me == m.FTurn ? "   ·   ŁAPIESZ" : "   ·   PARUJESZ";
            h.Hint = k.Bench > 0f ? $"Kartka od trenera. Wracasz do gry za {Mathf.CeilToInt(k.Bench)} s"
                : k.Busy ? "Ręce zajęte: nie obronisz. Dociągnij do końca i puść F, żeby dostać punkt"
                : "A / D  ruch      LPM / PPM  rzut w lewo / w prawo      Spacja  wyskok      F  buch (+1)";
        }
        h.QueueRedraw();
    }

    void FieldEvent(LessonMatch m)
    {
        int n = m.FWho + 1;
        var b = G.B;
        b.Target = m.FPos;
        b.BallVel = m.FVel;
        switch (m.FLast)
        {
            case LessonMatch.FEvent.Goal:
                Bus.RaisePitch(PitchPhase.Goal);
                FieldNote($"GOL! Trener ma {m.FGoals} z {LessonMatch.FGoalsNeed}.", 3f);
                break;
            case LessonMatch.FEvent.Catch:
                Bus.RaisePitch(PitchPhase.Saved);
                FieldNote(m.FK[m.FWho].Dive != 0 ? $"Co za parada! Ławka {n} łapie w locie, +3" : $"Ławka {n} łapie, +2", 2.6f);
                break;
            case LessonMatch.FEvent.Parry:
                Bus.RaisePitch(PitchPhase.Saved);
                FieldNote($"Ławka {n} paruje, +1. Piłka w grze, uwaga na dobitkę!", 2.6f);
                break;
            case LessonMatch.FEvent.Post:
                Bus.RaiseBallKicked(m.FPos, 0.6f);
                FieldNote("Słupek! Piłka wraca w pole.", 2.2f);
                break;
            case LessonMatch.FEvent.Miss:
                Bus.RaisePitch(PitchPhase.Miss);
                FieldNote("Obok! +1 dla bramkarzy", 2.2f);
                break;
            case LessonMatch.FEvent.Card:
                FieldNote($"Gwizdek! Ławka {n} złapana z e-papierosem: kartka na 7 s i −2 pkt", 3.2f);
                break;
            case LessonMatch.FEvent.False:
                FieldNote("Fałszywy gwizdek: nikt nie palił. Trener traci 3 s.", 2.6f);
                break;
            case LessonMatch.FEvent.Puff:
                FieldNote($"Ławka {n}: pełny buch pod nosem trenera, +1", 2.2f);
                break;
        }
    }
}
