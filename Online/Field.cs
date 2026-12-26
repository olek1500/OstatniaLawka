using Godot;
using System;

namespace OstatniaLawka;

/// WF online: mecz z kampanii (Core/Football.cs) liczony przez gospodarza bez węzłów. Grają dwie drużyny AI, trener AI chodzi przy linii i pilnuje.
/// Strona 0 to bramka z gry solo (z = +4), strona 1 to druga (z = -30). Jeden gracz zawsze stoi po stronie 0 i wtedy wszystko liczy się dokładnie jak w solo.
/// We dwóch obie bramki są równe: atak na drugą to odbicie ataku na pierwszą. Każdy ogląda mecz ze swojej strony (FieldShow), więc obu rysują te same moduły.
internal sealed partial class LessonMatch
{
    public const float FMid = 0.5f * (PitchState.LineZ + PitchState.FarZ), FKeeperZ = PitchState.KeeperZ;
    public const byte FLanded = 64, FOdd = 128;     // pad: strzał doleciał na ekranie gracza, parzystość kopnięcia, którego to dotyczy
    const float FWait = 0.4f;                       // najwyżej tyle gospodarz czeka na dłonie gracza z opóźnieniem
    const float FShout = 0.6f;                      // szansa na sekundę, że trener odwróci się do krzyczącego
    public static float FDuration => Levels.All[Gym].Duration;
    static LevelConfig FLevel => Levels.All[Gym];

    /// Bramkarz na danym miejscu. Oddech i cel są w Pupil.
    public sealed class Keeper
    {
        public float X, Raise, JumpT = -1f, Susp;   // JumpT: sekundy od wybicia, ujemne = stoi
        public int JumpSide;
        public byte Combo, Puffs, Saves;
        // tylko gospodarz
        public float InX, Slack, Calm, Top, Best;   // Top: szczyt podejrzeń od ostatniego buchu
        public bool Cough, Landed, Odd;
        public bool Fan;                         // macha rękami na dym
        public bool Busy => Raise > 0.35f || Cough || Fan;
    }

    public readonly Keeper[] FK = { new(), new(), new(), new() };
    /// Mecz widziany ze strony 0. Atak na stronę 1 to fazy Our..., także gdy stoi tam gracz.
    public readonly PitchState FB = new();
    public readonly int[] FSeat = { 0, -1 };        // kto stoi w której bramce, -1 = bramkarz AI
    public readonly byte[] FGoals = new byte[2];    // wpuszczone przez każdą ze stron
    public Vector3 FCoach;
    public float FGaze;
    public int FLook, FEyesAt;                      // na którą bramkę patrzy trener i na którą patrzą zawodnicy
    public TeacherState FTeacher;
    public byte FKicks, FSaid, FLine;               // liczniki kopnięć i kwestii trenera, numer kwestii
    public int FKicker = -1;
    public int FStamp;                              // rośnie z każdą migawką

    int _fOwner, _fTo, _fTurn, _fTurns, _fLooks;
    Vector3 _fFrom, _fAim;
    float _fFly, _fFlyTime, _fPass, _fPlayZ, _fPlayX, _fGoalZ, _fShift, _fCoachT, _fCoachFor, _fHeld;

    /// Dwóch graczy, po jednym w każdej bramce.
    public bool FDuo => FSeat[1] >= 0;
    public int FSide(int seat) => FSeat[0] == seat ? 0 : FSeat[1] == seat ? 1 : -1;
    static float Flip(float z) => 2f * FMid - z;
    static Vector3 Flip(Vector3 v) => v with { Z = Flip(v.Z) };
    int FAt => FB.Ours ? 1 : 0;
    bool FRoll(float chance) => _rng.NextDouble() < chance;

    public void FieldStart()
    {
        Left = FDuration;
        FSeat[0] = FSeat[1] = -1;
        for (int i = Seats - 1; i >= 0; i--)
        {
            FK[i] = new Keeper();
            if (Class[i].Peer == 0) continue;
            FSeat[1] = FSeat[0];
            FSeat[0] = i;
        }
        var b = FB;
        b.On = true;
        b.Hold = 0.9f;
        b.HeldFar = false;
        b.Eyes = 0f;
        b.Shooter = -1;
        b.Target = new Vector3(0f, 1f, PitchState.LineZ);
        FGoals[0] = FGoals[1] = FKicks = FSaid = FLine = 0;
        FKicker = -1;
        bool duo = FDuo;
        _fTurn = duo ? _rng.Next(2) : 0;
        _fTurns = 1;
        _fShift = duo ? 0.5f : 0f;
        _fPlayZ = _fGoalZ = duo ? FMid : -19f;
        _fPlayX = _fHeld = 0f;
        b.Phase = PitchPhase.Far;
        b.Time = 0f;
        for (int i = 0; i < PitchState.Count; i++) b.Men[i] = new Man { Team = i / 4, Pos = FAnchor(i) };
        _fOwner = 4;
        _fTo = -1;
        _fPass = 1f;
        b.Ball = FFeet(_fOwner);
        b.BallVel = Vector3.Zero;
        FBegin(PitchPhase.Far, 6.5f);
        FCoach = new Vector3(Football.CoachX, 0f, duo ? FMid : -9f);
        FTeacher = TeacherState.Writing;
        FGaze = _fCoachT = 0f;
        _fCoachFor = 6f;
        FLook = FEyesAt = _fLooks = 0;
    }

    /// Ruch i skok liczy PlayerRig gracza, gospodarz pilnuje tylko prędkości. Pos = (x, kod skoku), Trace = jak wysoko jest urządzenie.
    public void FieldFeed(int seat, ClassPad pad)
    {
        if ((uint)seat >= Seats) return;
        var (k, p) = (FK[seat], Class[seat]);
        p.Flags = pad.Flags;
        p.Report = pad.Lung / 255f;
        k.InX = Mathf.Clamp(pad.Pos.X, -PitchState.KeeperRange, PitchState.KeeperRange);
        float raise = Mathf.Clamp(pad.Trace / BoardSeconds, 0f, 1f);
        k.Raise = (pad.Flags & Raised) != 0 ? raise : MathF.Min(raise, 0.35f);      // po zerwaniu łącza flagi gasną, więc ręka nie wisi w górze
        k.JumpSide = pad.Pos.Y < 5f ? 0 : Math.Clamp((int)(pad.Pos.Y / 5f) - 2, -1, 1);
        k.JumpT = pad.Pos.Y < 5f ? -1f : pad.Pos.Y - 5f * (k.JumpSide + 2);
        k.Fan = (pad.Flags & Fanning) != 0;
        k.Landed = (pad.Flags & FLanded) != 0;
        k.Odd = (pad.Flags & FOdd) != 0;
    }

    public static float FJumpCode(int side, float t) => t < 0f ? 0f : 5f * (side + 2) + t;

    public void FieldStep(float dt)
    {
        FRoster();
        foreach (int i in FSeat) if (i >= 0) FKeep(i, dt);
        FPhase(dt);
        FMove(dt);
        FCoachStep(dt);
        bool all = true, caught = false;
        foreach (int i in FSeat)
        {
            if (i < 0) continue;
            var p = Class[i];
            FSuspect(i, dt);
            caught |= p.Caught;
            if (p.Goal >= GoalDone && p.Lung < 0.02f && p.Cloud < CloudClear && !p.Has(Exhaling) && !p.Has(Coughing)) p.Done = true;
            all &= p.Done;
        }
        if (FSeat[0] < 0) return;
        if (caught) { FTeacher = TeacherState.Catching; Finish(Ending.Caught, true); }
        else if (all) Finish(Ending.Passed, false);
        else if (Left <= 0f) Finish(Ending.Bell, true);
    }

    /// Po końcu piłka dolatuje i drużyny grają dalej, ale nic już nie zmienia wyniku. Po wpadce trener biegnie do winnego.
    void FieldAfter(float dt)
    {
        var b = FB;
        if (End == Ending.Caught)
        {
            int side = FSeat[1] >= 0 && Class[FSeat[1]].Caught ? 1 : 0;
            if (FSeat[side] < 0) return;
            float z = PitchState.KeeperZ - 1.05f;
            FCoach = MeshKit.Damp(FCoach, new Vector3(FK[FSeat[side]].X + 0.15f, 0f, side == 0 ? z : Flip(z)), 5f, dt);
            FLook = side;
            FGaze = 1f;
            if (b.Ball.Y <= PitchState.BallR) return;
            b.BallVel.Y -= 9.8f * dt;
            b.Ball.Y = Mathf.Max(PitchState.BallR, b.Ball.Y + b.BallVel.Y * dt);
            return;
        }
        if (b.Phase == PitchPhase.Far && b.Time > b.Length - 0.5f) b.Time = 0f;
        foreach (int i in FSeat) if (i >= 0) FSlide(FK[i], dt);
        FPhase(dt);
        FMove(dt);
        FGaze = 0f;
        FTeacher = TeacherState.Writing;
    }

    // ---------- kto stoi w bramkach ----------

    /// Bramkę po graczu przejmuje AI. Gdy zostaje ten z drugiej strony, całe boisko odwraca się tak, żeby grał po stronie 0, czyli jak w solo.
    void FRoster()
    {
        bool left = false;
        for (int s = 0; s < 2; s++)
            if (FSeat[s] >= 0 && Class[FSeat[s]].Peer == 0) { FSeat[s] = -1; left = true; }
        if (!left) return;
        if (FSeat[0] < 0 && FSeat[1] >= 0)
        {
            Turned(FB, FB);
            (FSeat[0], FSeat[1]) = (FSeat[1], FSeat[0]);
            (FGoals[0], FGoals[1]) = (FGoals[1], FGoals[0]);
            _fFrom = Flip(_fFrom);
            _fAim = Flip(_fAim);
            _fPlayZ = Flip(_fPlayZ);
            _fGoalZ = Flip(_fGoalZ);
            _fShift = 1f - _fShift;
            _fTurn = 1 - _fTurn;
            if (_fOwner >= 0) _fOwner = (_fOwner + 4) % 8;
            if (_fTo >= 0) _fTo = (_fTo + 4) % 8;
            if (FKicker >= 0) FKicker = (FKicker + 4) % 8;
            FCoach = Flip(FCoach);
            FLook = 1 - FLook;
            FEyesAt = 1 - FEyesAt;
        }
        if (FEyesAt == 1) { FB.Eyes = 0f; FEyesAt = 0; }
        if (FLook == 1) { FLook = 0; FGaze = _fCoachT = 0f; FTeacher = TeacherState.Writing; }
        if (FB.Phase == PitchPhase.OurShot) FB.HeldFar = Mathf.Abs(FB.Target.X) < PitchState.HalfGoal && !FRoll(Football.OurGoalChance);
    }

    static PitchPhase Turned(PitchPhase p, bool held) => p switch
    {
        PitchPhase.Attack => PitchPhase.OurRun, PitchPhase.Shot => PitchPhase.OurShot, PitchPhase.Goal => PitchPhase.OurGoal,
        PitchPhase.Saved or PitchPhase.Miss => PitchPhase.OurMiss,
        PitchPhase.OurRun => PitchPhase.Attack, PitchPhase.OurShot => PitchPhase.Shot, PitchPhase.OurGoal => PitchPhase.Goal,
        PitchPhase.OurMiss => held ? PitchPhase.Saved : PitchPhase.Miss,
        _ => p,
    };

    /// Ten sam mecz z drugiej bramki: odbicie wzdłuż boiska i zamiana drużyn. Lewo i prawo zostają, więc trener u obu chodzi przy tej samej linii co w solo.
    static void Turned(PitchState a, PitchState b)
    {
        var (phase, held) = (a.Phase, a.HeldFar);
        b.On = true;
        b.Phase = Turned(phase, held);
        b.HeldFar = phase == PitchPhase.Saved;
        b.Time = a.Time;
        b.Length = a.Length;
        b.Hold = a.Hold;
        b.Eyes = a.Eyes;
        b.Ball = Flip(a.Ball);
        b.BallVel = a.BallVel with { Z = -a.BallVel.Z };
        b.Target = Flip(a.Target);
        b.Shooter = a.Shooter < 0 ? -1 : (a.Shooter + 4) % 8;
        for (int i = 0; i < 4; i++)
        {
            var (x, y) = (a.Men[i], a.Men[i + 4]);
            b.Men[i] = Turned(y, 0);
            b.Men[i + 4] = Turned(x, 1);
        }
    }

    static Man Turned(Man m, int team) => m with { Team = team, Pos = Flip(m.Pos), Vel = m.Vel with { Z = -m.Vel.Z } };

    /// Mecz tak, jak widzi go gracz z podanej strony: jego bramka jest zawsze ta z gry solo.
    public void FieldShow(PitchState to, int side)
    {
        if (side == 1) Turned(FB, to);
        else
        {
            var a = FB;
            to.On = true;
            to.Phase = a.Phase; to.HeldFar = a.HeldFar; to.Time = a.Time; to.Length = a.Length; to.Hold = a.Hold;
            to.Ball = a.Ball; to.BallVel = a.BallVel; to.Target = a.Target; to.Shooter = a.Shooter;
            Array.Copy(a.Men, to.Men, PitchState.Count);
        }
        to.Eyes = FEyesAt == side ? FB.Eyes : 0f;
        to.Saves = FSeat[side] < 0 ? 0 : FK[FSeat[side]].Saves;
        to.Conceded = FGoals[side];
        to.Scored = FGoals[1 - side];
    }

    public Vector3 FCoachFrom(int side) => side == 0 ? FCoach : Flip(FCoach);

    // ---------- zawodnicy (Football.Anchor, MoveMen) ----------

    void FBegin(PitchPhase p, float length)
    {
        FB.Phase = p;
        FB.Time = 0f;
        FB.Length = length;
    }

    Vector3 FAnchor(int i)
    {
        int k = i % 4;
        bool front = k is 1 or 2;
        float side = k switch { 0 => -5.2f, 1 => -1.6f, 2 => 1.8f, _ => 5.4f };
        float attack = front ? 2.2f : -0.6f, defend = front ? 4.4f : 1.4f, depth;
        if (!FDuo) depth = i < 4 ? attack - 5.2f * _fShift : defend - 4.4f * _fShift;
        // Dwie bramki graczy: ustawienie z solo i jego odbicie, _fShift 0 = atak na stronę 0, 1 = na stronę 1.
        else depth = i < 4 ? Mathf.Lerp(attack, -defend, _fShift) : Mathf.Lerp(defend, -attack, _fShift);
        float wave = MathF.Sin(FB.Time * 0.9f + i * 1.7f);
        var p = new Vector3(side + 0.35f * _fPlayX + 0.8f * wave, 0f, _fPlayZ + depth + 0.9f * MathF.Cos(FB.Time * 0.7f + i * 2.3f));
        p.X = Mathf.Clamp(p.X, -PitchState.HalfW + 0.5f, PitchState.HalfW - 0.5f);
        p.Z = Mathf.Clamp(p.Z, FDuo ? Flip(0.6f) : PitchState.FarZ + 2f, 0.6f);
        return p;
    }

    Vector3 FFeet(int i)
    {
        ref var m = ref FB.Men[i];
        var dir = m.Vel.LengthSquared() > 0.2f ? m.Vel.Normalized() : new Vector3(0f, 0f, m.Team == 0 ? 1f : -1f);
        return m.Pos + dir * 0.42f + new Vector3(0f, PitchState.BallR, 0f);
    }

    void FMove(float dt)
    {
        var b = FB;
        bool ours = b.Phase is PitchPhase.OurRun or PitchPhase.OurShot, theirs = b.Phase is PitchPhase.Attack or PitchPhase.Shot;
        int cheer = b.Phase == PitchPhase.Goal ? 0 : b.Phase == PitchPhase.OurGoal && b.Time < 2.6f ? 1 : -1;
        _fShift = MeshKit.Damp(_fShift, ours ? 1f : theirs || !FDuo ? 0f : 0.5f, 1.6f, dt);
        for (int i = 0; i < PitchState.Count; i++)
        {
            ref var m = ref b.Men[i];
            var want = FAnchor(i);
            if (i == _fOwner && b.Phase is PitchPhase.Attack or PitchPhase.OurRun && i == _fOwner) want = new Vector3(Mathf.Clamp(_fPlayX, -6f, 6f), 0f, _fPlayZ + (ours ? -2.4f : 2.4f));
            else if (_fOwner >= 0 && m.Team != b.Men[_fOwner].Team && i % 4 == _fOwner % 4) want = b.Men[_fOwner].Pos + new Vector3(0.9f, 0f, b.Phase == PitchPhase.OurRun ? -1.5f : 1.5f);
            else if (i == _fTo) want = _fAim with { Y = 0f };
            if (cheer == m.Team && b.Shooter >= 0 && i != b.Shooter) want = b.Men[b.Shooter].Pos + new Vector3(MathF.Sin(i * 2.1f), 0f, MathF.Cos(i * 2.1f)) * 1.1f;
            var to = want - m.Pos;
            float dist = to.Length();
            float speed = Mathf.Min(dist * 2.2f, ours || theirs ? Football.RunSpeed : 0.72f * Football.RunSpeed);
            var vel = dist > 0.05f ? to / dist * speed : Vector3.Zero;
            for (int j = 0; j < PitchState.Count; j++)
            {
                if (j == i) continue;
                var gap = m.Pos - b.Men[j].Pos;
                float d = gap.Length();
                if (d is > 0.01f and < 0.95f) vel += gap / d * (0.95f - d) * 5f;
            }
            m.Vel = MeshKit.Damp(m.Vel, vel, 7f, dt);
            m.Pos += m.Vel * dt;
            m.Pos.Y = 0f;
            m.Kick = Mathf.Max(0f, m.Kick - dt / 0.4f);
            m.Ball = i == _fOwner;
        }
    }

    // ---------- piłka ----------

    void FKick(int who, Vector3 to, float time)
    {
        if (who >= 0) FB.Men[who].Kick = 1f;
        FKicker = who;
        FKicks++;
        _fFrom = FB.Ball;
        _fAim = to;
        _fFly = 0f;
        _fFlyTime = Mathf.Max(0.12f, time);
        _fOwner = -1;
    }

    void FPassTo(int to)
    {
        if (_fOwner < 0) return;
        ref var m = ref FB.Men[to];
        var at = m.Pos + m.Vel * 0.5f;
        int from = _fOwner;
        _fTo = to;
        FKick(from, at + new Vector3(0f, PitchState.BallR, 0f), at.DistanceTo(FB.Men[from].Pos) / Football.PassSpeed + 0.12f);
    }

    int FMate(int team, int not)
    {
        int k = team * 4 + _rng.Next(4);
        return k == not ? team * 4 + (k + 1 - team * 4) % 4 : k;
    }

    bool FFly(float dt, float hop)
    {
        var b = FB;
        _fFly = Mathf.Min(1f, _fFly + dt / _fFlyTime);
        var was = b.Ball;
        b.Ball = _fFrom.Lerp(_fAim, _fFly) + new Vector3(0f, hop * 4f * _fFly * (1f - _fFly), 0f);
        if (dt > 0f) b.BallVel = (b.Ball - was) / dt;
        return _fFly >= 1f;
    }

    void FPlay(float dt)
    {
        var b = FB;
        if (_fOwner >= 0)
        {
            var was = b.Ball;
            b.Ball = MeshKit.Damp(b.Ball, FFeet(_fOwner), 14f, dt);
            if (dt > 0f) b.BallVel = (b.Ball - was) / dt;
            return;
        }
        if (_fTo < 0 || !FFly(dt, 0.02f * _fFrom.DistanceTo(_fAim))) return;
        _fOwner = _fTo;
        _fTo = -1;
        _fPass = Rand(0.8f, 1.7f);
    }

    // ---------- fazy ----------

    void FPhase(float dt)
    {
        var b = FB;
        b.Time += dt;
        int at = FAt;
        bool human = b.Phase != PitchPhase.Far && FSeat[at] >= 0;
        switch (b.Phase)
        {
            case PitchPhase.Far:
                b.Eyes = Mathf.MoveToward(b.Eyes, 0f, 1.6f * dt);
                _fPlayZ = MeshKit.Damp(_fPlayZ, _fGoalZ, 0.9f, dt);
                _fPlayX = MeshKit.Damp(_fPlayX, 4f * MathF.Sin(b.Time * 0.6f), 1.2f, dt);
                FPlay(dt);
                _fPass -= dt;
                if (_fOwner < 0) break;
                if (b.Time >= b.Length)
                {
                    if (b.Men[_fOwner].Team != _fTurn) { if (_fPass < 0.6f) FPassTo(FMate(_fTurn, -1)); break; }
                    bool ai = FSeat[_fTurn] < 0;
                    FBegin(_fTurn == 0 ? PitchPhase.Attack : PitchPhase.OurRun, ai ? Rand(2.6f, 3.4f) : Rand(Football.AttackMin, Football.AttackMax));
                    if (!ai && FEyesAt != _fTurn) { FEyesAt = _fTurn; b.Eyes = 0f; }
                    _fGoalZ = _fPlayZ;
                    _fPass = b.Length * Rand(0.35f, 0.55f);
                    break;
                }
                if (_fPass > 0f) break;
                _fGoalZ = FDuo ? FMid + Rand(-3f, 3f) : Rand(-25f, -15f);      // we dwóch środek gry jest w połowie drogi między bramkami
                FPassTo(FMate(FRoll(0.75f) ? b.Men[_fOwner].Team : 1 - b.Men[_fOwner].Team, _fOwner));
                break;

            case PitchPhase.Attack:
            case PitchPhase.OurRun:
            {
                float k = Mathf.Clamp(b.Time / b.Length, 0f, 1f);
                b.Eyes = human ? Mathf.Max(b.Eyes, 0.85f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp(b.Time / 1.4f, 0f, 1f))) : Mathf.MoveToward(b.Eyes, 0f, 1.6f * dt);
                _fPlayZ = Mathf.Lerp(_fGoalZ, at == 0 ? -8f : human ? Flip(-8f) : -20.5f, Mathf.SmoothStep(0f, 1f, k));
                _fPlayX = MeshKit.Damp(_fPlayX, (human ? 5f : 3.5f) * MathF.Sin(_fGoalZ * 3f), 1f, dt);
                FPlay(dt);
                _fPass -= dt;
                if (_fOwner >= 0 && _fPass <= 0f && k < 0.7f) { FPassTo(FMate(at, _fOwner)); _fPass = 99f; }
                if (k >= 1f && _fOwner >= 0) { if (human) FShoot(at); else FShootAi(); }
                break;
            }

            case PitchPhase.Shot:
            case PitchPhase.OurShot:
                b.Eyes = human ? 1f : 0f;
                if (!FFly(dt, human ? 0.35f : 0.3f)) break;
                if (!human) { FLandAi(); break; }
                // Obronę rozstrzyga to, gdzie były dłonie, gdy piłka doleciała na ekranie bramkarza, a nie gospodarza.
                var pad = FK[FSeat[at]];
                _fHeld += dt;
                if (Over || pad.Landed && pad.Odd == (FKicks % 2 == 1) || _fHeld >= FWait) FLand(at);
                break;

            case PitchPhase.OurGoal when !human:
            case PitchPhase.OurMiss when !human:
            {
                bool goal = b.Phase == PitchPhase.OurGoal;
                b.Eyes = 0f;
                if (b.Time >= (goal ? 2.6f : 1.1f)) { FReturn(dt, goal ? 0 : -1); break; }
                if (b.HeldFar) { b.Ball = MeshKit.Damp(b.Ball, new Vector3(b.Ball.X, 1.05f, PitchState.FarZ + 1.1f), 9f, dt); b.BallVel = Vector3.Zero; break; }
                FDrop(dt, PitchState.FarZ - (goal ? 1.1f : 2.6f), 1);
                break;
            }

            case PitchPhase.Saved:
            case PitchPhase.OurMiss when b.HeldFar:
                b.Eyes = Mathf.MoveToward(b.Eyes, 0f, dt / b.Length * 1.1f);
                if (b.Time >= b.Hold) { FReturn(dt, 1 - at); break; }
                var hands = new Vector3(FK[FSeat[at]].X, 1.05f, PitchState.KeeperZ - 0.42f);
                b.Ball = at == 0 ? hands : Flip(hands);
                b.BallVel = Vector3.Zero;
                break;

            default:    // gol albo pudło w bramce gracza
            {
                bool goal = b.Phase is PitchPhase.Goal or PitchPhase.OurGoal;
                if (b.Time > (goal ? 1.5f : 0.3f)) b.Eyes = Mathf.MoveToward(b.Eyes, 0f, 0.9f * dt);
                float net = PitchState.LineZ + (goal ? 1.1f : 3f);
                // Radość strzelców trwa w solo 2,6 s. We dwóch ten sam gol widać z obu stron, więc gra czeka na nią także w bramce gracza.
                if (b.Time < (goal && FDuo ? 2.6f : 1.5f)) FDrop(dt, at == 0 ? net : Flip(net), at);
                else FReturn(dt, 1 - at);
                break;
            }
        }
    }

    /// Wpada w siatkę albo toczy się za bramkę i zostaje na ziemi.
    void FDrop(float dt, float limit, int at)
    {
        var b = FB;
        b.BallVel = new Vector3(b.BallVel.X * 0.9f, b.BallVel.Y - 9.8f * dt, b.BallVel.Z * 0.9f);
        b.Ball += b.BallVel * dt;
        b.Ball.Z = at == 0 ? Mathf.Min(b.Ball.Z, limit) : Mathf.Max(b.Ball.Z, limit);
        if (b.Ball.Y < PitchState.BallR) { b.Ball.Y = PitchState.BallR; b.BallVel.Y *= -0.4f; }
    }

    void FShoot(int at)
    {
        var b = FB;
        b.Shooter = _fOwner;
        bool on = FRoll(Football.OnTarget);
        float side = FRoll(0.5f) ? 1f : -1f, z = at == 0 ? PitchState.LineZ : PitchState.FarZ;
        b.Target = on
            ? new Vector3(Rand(-2.3f, 2.3f), FRoll(Mode.High) ? Rand(1.72f, 1.96f) : Rand(0.25f, 1.5f), z)
            : new Vector3(side * Rand(2.95f, 4.2f), Rand(0.3f, 2.4f), z);
        FShot(at, Rand(Football.FlightMin, Football.FlightMax) * Mode.Flight);
    }

    void FShootAi()
    {
        var b = FB;
        b.Shooter = _fOwner;
        float side = FRoll(0.5f) ? 1f : -1f;
        bool goal = FRoll(Football.OurGoalChance);
        b.HeldFar = !goal && FRoll(Football.OurSaveChance);
        b.Target = goal ? new Vector3(side * Rand(1.2f, 2.15f), Rand(0.3f, 1.8f), PitchState.FarZ)
            : b.HeldFar ? new Vector3(side * Rand(0f, 0.9f), Rand(0.6f, 1.4f), PitchState.FarZ + 1.1f)
            : new Vector3(side * Rand(3f, 4.3f), Rand(0.4f, 2.6f), PitchState.FarZ);
        FShot(1, Rand(0.5f, 0.7f));
    }

    void FShot(int at, float time)
    {
        FBegin(at == 0 ? PitchPhase.Shot : PitchPhase.OurShot, time);
        FKick(_fOwner, FB.Target, time);
        _fTo = -1;
        _fHeld = 0f;
    }

    void FLandAi()
    {
        var b = FB;
        bool goal = !b.HeldFar && Mathf.Abs(b.Target.X) < PitchState.HalfGoal;
        FBegin(goal ? PitchPhase.OurGoal : PitchPhase.OurMiss, goal ? 4.2f : 2.4f);
        _fFrom = b.Ball;
        _fFly = 0f;
        if (!goal || Over) return;
        FGoals[1]++;
        FBlame(FSeat[0], -Football.SaveCalm);        // trener w dobrym humorze
    }

    void FLand(int at)
    {
        var b = FB;
        int seat = FSeat[at];
        var k = FK[seat];
        var (left, right, top) = PlayerRig.KeeperReach(k.JumpSide, k.JumpT);
        float off = b.Target.X - k.X;
        bool miss = Mathf.Abs(b.Target.X) > PitchState.HalfGoal;
        bool saved = !miss && b.Target.Y <= top && off >= -left && off <= right && !k.Busy;
        b.HeldFar = saved && at == 1;
        if (miss) FBegin(at == 0 ? PitchPhase.Miss : PitchPhase.OurMiss, 2.6f);
        else if (saved)
        {
            b.Hold = k.JumpT >= 0f ? 1.5f : 0.9f;
            FBegin(at == 0 ? PitchPhase.Saved : PitchPhase.OurMiss, b.Hold + 1.3f);
        }
        else FBegin(at == 0 ? PitchPhase.Goal : PitchPhase.OurGoal, 3f);
        _fFrom = b.Ball;
        _fFly = 0f;
        if (miss || Over) return;
        if (saved) k.Saves++; else FGoals[at]++;
        FBlame(seat, saved ? -Football.SaveCalm : Football.GoalBlame);
    }

    /// Piłka wraca na środek gry. team: do kogo leci, -1 = do kogokolwiek.
    void FReturn(float dt, int team)
    {
        var b = FB;
        if (_fFly <= 0f)
        {
            int at = FAt;
            _fTo = team < 0 ? _rng.Next(PitchState.Count) : 4 * team + _rng.Next(4);
            _fGoalZ = FDuo ? FMid + Rand(-3f, 3f) : Rand(-22f, -16f);
            float z = b.Men[_fTo].Pos.Z;
            FKick(-1, new Vector3(b.Men[_fTo].Pos.X, PitchState.BallR, at == 1 && FDuo ? Mathf.Max(z, Flip(-9f)) : Mathf.Min(z, -9f)), 1.2f);
        }
        _fPlayZ = MeshKit.Damp(_fPlayZ, _fGoalZ, 1.4f, dt);
        if (!FFly(dt, 2.6f)) return;
        _fOwner = _fTo;
        _fTo = -1;
        _fPass = 0.8f;
        b.Shooter = -1;
        b.HeldFar = false;
        int was = _fTurn;
        if (FDuo) { if (_fTurns >= 2 || !FRoll(Football.OurChance)) _fTurn = 1 - was; }     // ta sama bramka najwyżej dwa razy z rzędu
        else _fTurn = was == 0 && FRoll(Football.OurChance) ? 1 : 0;
        _fTurns = _fTurn == was ? _fTurns + 1 : 1;
        FBegin(PitchPhase.Far, Rand(Football.FarMin, Football.FarMax));
    }

    // ---------- trener (Football.TickCoach) ----------

    void FCoachStep(float dt)
    {
        var b = FB;
        bool duo = FDuo;
        float z = duo ? FMid + 0.55f * (b.Ball.Z - FMid) : Mathf.Clamp(b.Ball.Z * 0.55f, -14f, -1.5f);
        FCoach = new Vector3(Football.CoachX, 0f, Mathf.MoveToward(FCoach.Z, z, 1.5f * dt));
        _fCoachT += dt;
        float often = duo ? 0.5f : 1f;               // dwie bramki do obejścia: przerwy między spojrzeniami są o połowę krótsze. Na jedną i tak wypada ich mniej niż w solo, za to wpadka kończy grę obu
        if (b.Phase != PitchPhase.Far)
        {
            int at = FAt;
            _fCoachT = 0f;
            if (FSeat[at] < 0)
            {
                FGaze = MeshKit.Damp(FGaze, 0f, 12f, dt);
                _fCoachFor = Rand(Football.CoachMin, Football.CoachMax) * 0.7f;
                FTeacher = TeacherState.Writing;
                return;
            }
            FTurnTo(at);
            bool over = b.Phase is not (PitchPhase.Attack or PitchPhase.Shot or PitchPhase.OurRun or PitchPhase.OurShot);
            FTeacher = b.Eyes > 0.25f ? TeacherState.Scanning : over && b.Eyes < 0.2f ? TeacherState.Writing : TeacherState.Pausing;
            FGaze = MeshKit.Damp(FGaze, 0.75f * b.Eyes, 6f, dt);
            _fCoachFor = Rand(Football.CoachMin, Football.CoachMax) * 0.6f * often;
            return;
        }
        switch (FTeacher)
        {
            case TeacherState.Pausing when _fCoachT >= Football.CoachTell:
                _fCoachT = 0f;
                _fCoachFor = Rand(Football.CoachScanMin, Football.CoachScanMax);
                FTeacher = TeacherState.Scanning;
                if (FRoll(0.45f)) { FLine = (byte)_rng.Next(FLevel.ScanLines.Length); FSaid++; }
                break;
            case TeacherState.Pausing:
                break;
            case TeacherState.Scanning when _fCoachT >= _fCoachFor:
                _fCoachT = 0f;
                _fCoachFor = Rand(Football.CoachMin, Football.CoachMax) * often;
                FTeacher = TeacherState.Writing;
                break;
            case TeacherState.Scanning:
                break;
            default:
                FTeacher = TeacherState.Writing;
                if (b.Left <= 1f) break;
                int loud = duo ? FLoud() : -1;
                bool heard = loud >= 0 && _fCoachT > 1f && FRoll(FShout * dt);
                if (!heard && _fCoachT < _fCoachFor) break;
                _fCoachT = 0f;
                FTeacher = TeacherState.Pausing;
                int to = heard ? loud : FPick();
                _fLooks = to == FLook ? _fLooks + 1 : 1;
                FTurnTo(to);
                break;
        }
        bool scan = FTeacher == TeacherState.Scanning;
        FGaze = MeshKit.Damp(FGaze, scan ? 1f : 0f, scan ? 7f : 12f, dt);
    }

    void FTurnTo(int side)
    {
        if (FLook == side) return;
        FLook = side;
        FGaze = 0f;
    }

    /// Kto krzyczy przez boisko. Bez mikrofonu nikt, i wtedy trener wybiera sam.
    int FLoud()
    {
        int best = -1;
        for (int s = 0; s < 2; s++)
            if (AloudNow(FSeat[s]) && (best < 0 || Talk[FSeat[s]] > Talk[FSeat[best]])) best = s;
        return best;
    }

    /// Na którą bramkę spojrzy: chętniej na podejrzanego, ale nigdy trzeci raz z rzędu na tę samą.
    int FPick()
    {
        if (!FDuo) return 0;
        if (_fLooks >= 2) return 1 - FLook;
        float a = 0.5f + FK[FSeat[0]].Susp, b = 0.5f + FK[FSeat[1]].Susp;
        return FRoll(a / (a + b)) ? 0 : 1;
    }

    // ---------- bramkarze: ruch, oddech, podejrzenia ----------

    static void FSlide(Keeper k, float dt)
    {
        // Pakiety przychodzą co 50 ms i skokami, więc zapas drogi zbiera się przez chwilę. Szybciej niż w wybiciu do skoku i tak się nie da.
        k.Slack = MathF.Min(0.5f, k.Slack + 5.4f * dt);
        float x = Mathf.MoveToward(k.X, k.InX, k.Slack);
        k.Slack -= MathF.Abs(x - k.X);
        k.X = x;
    }

    void FKeep(int i, float dt)
    {
        var (k, p) = (FK[i], Class[i]);
        FSlide(k, dt);
        bool cough = p.Has(Coughing), inhale = p.Has(Inhaling) && k.Raise > 0.5f && !cough, exhale = p.Has(Exhaling) && !cough;
        if (cough && !k.Cough) k.Susp = MathF.Max(k.Susp, MathF.Min(0.99f, k.Susp + 0.10f * FLevel.SuspicionMul));
        k.Cough = cough;

        // Oddech jak w Breathe, ale z liczbami boiska i serią z Rules.OnPuffed.
        float before = p.Lung;
        p.Grace = inhale ? 0.25f : MathF.Max(0f, p.Grace - dt);
        if (p.Report > p.Lung) { if (p.Grace > 0f) p.Lung = MathF.Min(p.Report, p.Lung + 1.2f * dt / InhaleTime); }
        else p.Lung = p.Report;
        if (before <= 0f && p.Lung > 0f) { p.Peak = p.Held = 0f; p.Burned = false; }
        p.Peak = MathF.Max(p.Peak, p.Lung);
        if (cough && before > 0f) p.Burned = true;
        if (p.Lung > 0f && !inhale && !exhale && !cough) p.Held += dt;
        float gone = before - p.Lung;
        if (gone > 0f)
        {
            float mass = gone * (cough ? 1f : 1f - HoldBonus * MathF.Min(1f, p.Held / HoldLimit));
            p.High += mass;
            p.Out += mass;
            p.Mark = (byte)((int)(p.Out * 200f) & 255);
            if (p.Lung <= 0f)
            {
                if (p.Burned || p.Peak < MinPuff) k.Combo = 0;
                else
                {
                    k.Combo = (byte)(k.Top > 0.35f ? 1 : Math.Min(250, k.Combo + 1));
                    k.Top = k.Susp;
                    k.Puffs++;
                    p.Goal = MathF.Min(1f, p.Goal + FLevel.GainPerPuff * p.Peak * MathF.Min(1f + 0.1f * (k.Combo - 1), 1.3f));
                }
                p.Peak = p.Held = 0f;
                p.Burned = false;
            }
        }
        p.High *= MathF.Exp(-MathF.Log(2f) * FLevel.SmokeDecayMul * (k.Fan ? FanBoost : 1f) / HalfLife * dt);
        p.Cloud = MathF.Tanh(1.4f * p.High);
    }

    /// Skok podejrzeń z solo. Sam gol nie wystarczy do wpadki: ostatni krok trener musi zobaczyć.
    void FBlame(int i, float amount)
    {
        if (i < 0) return;
        var k = FK[i];
        if (amount <= 0f) { k.Susp = MathF.Max(0f, k.Susp + amount); return; }
        k.Susp = MathF.Max(k.Susp, MathF.Min(0.99f, k.Susp + amount * FLevel.SuspicionMul));
        k.Calm = 0f;
    }

    /// Ile z bramki gracza widzi trener.
    public float FSees(int i) => FSeat[FLook] == i ? FGaze : 0f;

    /// Rules.Tick: tempo podejrzeń z tego, co widać, i powolne uspokajanie.
    void FSuspect(int i, float dt)
    {
        var (k, p) = (FK[i], Class[i]);
        float seen = FSees(i), watch = MathF.Max(seen, FSeat[FEyesAt] == i ? FB.Eyes : 0f), smoke = FLevel.SmokeSeen;
        float heat = 1.9f * k.Raise + 1.05f * MathF.Max(0f, MathF.Min(1.3f, p.Cloud * smoke) - 0.12f)
            + (p.Has(Exhaling) && p.Lung > 0f ? 0.9f * smoke : 0f) + (k.Cough ? 0.15f : 0f) + (k.Fan ? 0.10f + 0.25f * p.Cloud : 0f);
        heat *= watch * FLevel.SuspicionMul;
        if (heat > 0.02f)
        {
            k.Susp = MathF.Min(seen > 0.1f ? 1f : 0.99f, k.Susp + heat * dt);
            k.Calm = 0f;
        }
        else
        {
            k.Calm += dt;
            if (k.Calm > 0.8f) k.Susp = MathF.Max(0f, k.Susp - (watch > 0.1f ? 0.03f : 0.05f) * dt);
        }
        k.Top = MathF.Max(k.Top, k.Susp);
        k.Best = MathF.Max(k.Best, k.Susp);
        if (k.Susp >= 1f) p.Caught = true;
    }

    // ---------- migawka: 104 ze 160 bajtów ----------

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

    static byte FUnit(float v) => (byte)(Mathf.Clamp(v, 0f, 1f) * 255f);

    public void FieldPack(byte[] b, int at)
    {
        var m = FB;
        b[at++] = (byte)((int)m.Phase | (m.HeldFar ? 16 : 0) | FEyesAt << 5 | FLook << 6);
        b[at++] = (byte)(m.Shooter + 1 | FKicker + 1 << 4);
        b[at++] = (byte)(FSeat[0] + 1 | FSeat[1] + 1 << 4);
        b[at++] = FKicks; b[at++] = FSaid; b[at++] = FLine; b[at++] = (byte)FTeacher;
        b[at++] = FGoals[0]; b[at++] = FGoals[1]; b[at++] = FUnit(m.Eyes); b[at++] = FUnit(FGaze); b[at++] = (byte)(m.Hold * 100f);
        FPut(b, ref at, m.Time); FPut(b, ref at, m.Length);
        FPut(b, ref at, m.Ball.X); FPut(b, ref at, m.Ball.Y); FPut(b, ref at, m.Ball.Z);
        FPut(b, ref at, m.BallVel.X); FPut(b, ref at, m.BallVel.Y); FPut(b, ref at, m.BallVel.Z);
        FPut(b, ref at, m.Target.X); FPut(b, ref at, m.Target.Y);
        FPut(b, ref at, FCoach.X); FPut(b, ref at, FCoach.Z);
        int owner = 0;
        for (int i = 0; i < PitchState.Count; i++)
        {
            ref readonly var man = ref m.Men[i];
            if (man.Ball) owner = i + 1;
            FPut(b, ref at, man.Pos.X); FPut(b, ref at, man.Pos.Z);
            b[at++] = (byte)(sbyte)Math.Clamp(man.Vel.X * 18f, -127f, 127f); b[at++] = (byte)(sbyte)Math.Clamp(man.Vel.Z * 18f, -127f, 127f);
        }
        b[at++] = (byte)owner;
        foreach (int seat in FSeat)
        {
            var k = seat < 0 ? new Keeper() : FK[seat];
            FPut(b, ref at, k.X);
            FPut(b, ref at, FJumpCode(k.JumpSide, k.JumpT));
            b[at++] = FUnit(k.Raise); b[at++] = FUnit(k.Susp); b[at++] = seat < 0 ? (byte)0 : FUnit(Class[seat].Goal);
            b[at++] = k.Combo; b[at++] = k.Puffs; b[at++] = k.Saves;
        }
    }

    public void FieldRead(byte[] b, int at)
    {
        var m = FB;
        FStamp++;
        int head = b[at++], men = b[at++], seats = b[at++];
        m.On = true;
        m.Phase = (PitchPhase)Math.Min(head & 15, (int)PitchPhase.OurMiss);
        m.HeldFar = (head & 16) != 0;
        FEyesAt = head >> 5 & 1;
        FLook = head >> 6 & 1;
        m.Shooter = Math.Min(men & 15, PitchState.Count) - 1;
        FKicker = Math.Min(men >> 4, PitchState.Count) - 1;
        FSeat[0] = Math.Min(seats & 15, Seats) - 1;
        FSeat[1] = Math.Min(seats >> 4, Seats) - 1;
        FKicks = b[at++]; FSaid = b[at++]; FLine = b[at++]; FTeacher = (TeacherState)b[at++];
        FGoals[0] = b[at++]; FGoals[1] = b[at++]; m.Eyes = b[at++] / 255f; FGaze = b[at++] / 255f; m.Hold = b[at++] / 100f;
        m.Time = FGet(b, ref at); m.Length = FGet(b, ref at);
        m.Ball = new Vector3(FGet(b, ref at), FGet(b, ref at), FGet(b, ref at));
        m.BallVel = new Vector3(FGet(b, ref at), FGet(b, ref at), FGet(b, ref at));
        m.Target = new Vector3(FGet(b, ref at), FGet(b, ref at), !m.Ours ? PitchState.LineZ : PitchState.FarZ + (m.HeldFar && !FDuo ? 1.1f : 0f));
        FCoach = new Vector3(FGet(b, ref at), 0f, FGet(b, ref at));
        for (int i = 0; i < PitchState.Count; i++)
        {
            ref var man = ref m.Men[i];
            man.Team = i / 4;
            man.Pos = new Vector3(FGet(b, ref at), 0f, FGet(b, ref at));
            man.Vel = new Vector3((sbyte)b[at++] / 18f, 0f, (sbyte)b[at++] / 18f);
        }
        int owner = b[at++] - 1;
        for (int i = 0; i < PitchState.Count; i++) m.Men[i].Ball = i == owner;
        foreach (int seat in FSeat)
        {
            var k = seat < 0 ? new Keeper() : FK[seat];
            k.X = FGet(b, ref at);
            float jump = FGet(b, ref at);
            k.JumpSide = jump < 5f ? 0 : Math.Clamp((int)(jump / 5f) - 2, -1, 1);
            k.JumpT = jump < 5f ? -1f : jump - 5f * (k.JumpSide + 2);
            k.Raise = b[at++] / 255f; k.Susp = b[at++] / 255f;
            float goal = b[at++] / 255f;
            if (seat >= 0) Class[seat].Goal = goal;
            k.Combo = b[at++]; k.Puffs = b[at++]; k.Saves = b[at++];
        }
    }

    // ---------- teksty ----------

    /// Cel i sterowanie do lobby.
    public static string FieldBrief => $"Stoicie na bramkach, a grają dwie drużyny AI. Każdy musi zrobić swój cel ({Mathf.RoundToInt(1f / FLevel.GainPerPuff)} pełnych buchów) i pozbyć się dymu przed dzwonkiem, czyli w {FDuration:0} s.\n"
        + "Zaciągaj się, gdy piłka jest pod drugą bramką. Gdy biegną na Ciebie, schowaj vape'a i broń: gol podnosi podejrzenia, obrona je obniża.\n"
        + "Trener AI chodzi przy linii i patrzy na jedną bramkę naraz. Wpadka jednego kończy grę obu. Kolega usłyszy Cię tylko, gdy krzykniesz, ale trener też.\n"
        + "A / D ruch · Spacja skok w stronę ruchu · LPM wdech · PPM lub E wydech · F machaj na dym (wtedy nie łapiesz)";

    public string FieldResult()
    {
        string text = End switch
        {
            Ending.Caught => "Trener zobaczył o jedną chmurę za dużo.",
            Ending.Bell => "Dzwonek był szybszy.",
            _ => "Cel zrobiony, powietrze czyste.",
        };
        if (FSeat[0] >= 0) text += $"\nWynik meczu  {FGoals[1]}:{FGoals[0]}";
        foreach (int i in FSeat)
            if (i >= 0)
                text += $"\nGracz {i + 1}   ·   {(Class[i].Caught ? "wpadka" : Class[i].Done ? "zaliczone" : "bez zaliczenia")}   ·   cel {Class[i].Goal:P0}   ·   buchy {FK[i].Puffs}   ·   obrony {FK[i].Saves}   ·   wpuszczone {FGoals[FSide(i)]}";
        return text;
    }
}

public partial class OnlineRoom
{
    const float PalVoice = 24f;                  // z tylu metrów słychać kolegę: zwykła mowa nie dochodzi, krzyk tak. Prawdziwe 33 m zjadłyby i krzyk

    readonly PitchState _fNext = new();          // stan z migawki, do którego płynie G.B
    ClassLink? _fLink;
    int _fSide, _fPal, _fSaid;
    byte _fKicks;
    bool _fDuo, _fJump, _fShooting, _fOver, _fTold, _fReached, _fBusy, _fHopped, _fLate;
    Vector3 _fFrom;
    float _fFromT, _fEndT, _fPalX;
    ClassPad _fLand;                             // ręce w chwili, gdy strzał doleciał na tym ekranie

    internal void FieldBegin(ClassLink link)
    {
        var m = link.Match;
        _fLink = link;
        _fSide = Math.Max(0, m.FSide(link.Seat));
        _fJump = _fShooting = _fOver = _fTold = _fReached = _fLate = false;
        _fKicks = m.FKicks;
        _fSaid = m.FSaid;
        _fEndT = _fPalX = 0f;
        _look = Vector2.Zero;
        for (int i = 0; i < Seats; i++)
        {
            _mark[i] = m.Class[i].Mark;
            _owed[i] = 0f;
            _pupils[i].Visible = _vapes[i].Visible = false;
        }
        _teacher.Visible = false;
        _roomSmoke = 0f;
        FieldDuo(m);
        m.FieldShow(G.B, _fSide);
        G.S.TeacherPos = m.FCoachFrom(_fSide);
        _game.Players.ResetForLevel(G.Level);
        _game.Player.Visible = _game.Hud.Visible = true;
        _oral.Visible = false;
        Note(_fDuo ? "Jeden patrzy na akcję, drugi się zaciąga. Kolega usłyszy tylko krzyk." : "Zaciągaj się, gdy piłka jest daleko. Gdy biegną na Ciebie, broń.", 7f);
    }

    internal void FieldClear()
    {
        _fLink = null;
        _game.Players.FarGuest = null;
        foreach (var vape in _vapes) vape.Visible = false;
        _look = Vector2.Zero;
        _fJump = false;
    }

    /// Kto stoi po drugiej stronie. Bez kolegi modelem rusza Footballers, jak w solo.
    void FieldDuo(LessonMatch m)
    {
        _fDuo = m.FDuo;
        _fPal = _fDuo ? m.FSeat[1 - _fSide] : -1;
        _game.Players.FarGuest = _fDuo ? FieldPal : null;
        foreach (var vape in _vapes) vape.Visible = false;
    }

    internal ClassPad FieldPad()
    {
        var pad = Pad();
        var (side, t) = _game.Player.KeeperLeap;
        pad.Pos = new Vector2(G.S.KeeperX, LessonMatch.FJumpCode(side, t));
        pad.Trace = G.S.VapeRaise * LessonMatch.BoardSeconds;
        if (_fLink is not { } link) return pad;
        if (G.B.Phase == PitchPhase.Shot && G.B.Time >= G.B.Length)
        {
            // Od chwili, gdy piłka doleciała, do wyroku gospodarza ręce zostają tam, gdzie były.
            if (!_fLate) { _fLand = pad; _fBusy = G.S.VapeRaise > 0.35f || G.S.Coughing || G.S.Fanning; _fHopped = G.S.KeeperJump; }
            _fLate = true;
            pad.Pos = _fLand.Pos;
            pad.Trace = _fLand.Trace;
            pad.Flags |= (byte)(_fLand.Flags & (LessonMatch.Raised | LessonMatch.Coughing) | LessonMatch.FLanded);
        }
        else _fLate = false;
        if (link.Match.FKicks % 2 == 1) pad.Flags |= LessonMatch.FOdd;
        return pad;
    }

    /// Kolega stoi ponad 30 m dalej: głos dochodzi z jego strony, tylko trochę bliżej niż naprawdę.
    internal Vector3 FieldVoice(int seat)
    {
        if (seat >= Seats) return G.S.TeacherHead;
        var ear = G.S.CameraPos;
        if (_fLink is not { } link || seat == link.Seat) return ear;
        var pal = new Vector3(_fPalX, 1.6f, 2f * LessonMatch.FMid - LessonMatch.FKeeperZ);
        return ear + (pal - ear).Normalized() * PalVoice;
    }

    internal bool FieldInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured) _look += motion.Relative;
        }
        else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Space }) _fJump = true;
        return true;
    }

    internal void FieldView(ClassLink link, float dt)
    {
        var i = G.In;
        bool on = GetWindow().HasFocus() && G.S.Phase == GamePhase.Playing && !link.Match.Over;
        i.Look = _look;
        i.JumpPressed = on && _fJump;
        _look = Vector2.Zero;
        _fJump = false;
        i.Inhale = on && Input.IsMouseButtonPressed(MouseButton.Left);
        i.Exhale = on && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsPhysicalKeyPressed(Key.E));
        i.Move = !on ? 0f : (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1f : 0f);
        FieldFrame(link, dt);
    }

    /// Jedna klatka z gotowym G.In, w tej samej kolejności co Game.Step: gracz, dym, mecz, boisko, zawodnicy, trener, HUD.
    void FieldFrame(ClassLink link, float dt)
    {
        var m = link.Match;
        var (s, b, i) = (G.S, G.B, G.In);
        i.WindowPressed = i.PouchPressed = i.Duck = i.Tube = i.Phone = false;
        i.Answer = i.Mark = 0;
        _noteT -= dt;

        s.Smoke = _roomSmoke;
        _game.Player.Tick(dt);
        if (_fPal >= 0) FieldPuffs(m, dt);
        _game.Smoke.Tick(dt);
        _roomSmoke = s.Smoke;

        int side = m.FSide(link.Seat);
        bool turned = side >= 0 && (side != _fSide || _fDuo != m.FDuo);
        if (turned)
        {
            _fSide = side;
            FieldDuo(m);
            if (!m.Over) Note("Kolega wyszedł. Jego bramki broni teraz AI.", 5f);
        }
        FieldMatch(link, dt);
        FieldCoach(link, dt);
        FieldMe(m, m.FK[link.Seat], m.Class[link.Seat]);
        if (b.Phase == PitchPhase.Saved && b.Time < b.Hold) { b.Ball = s.KeeperHold; b.BallVel = Vector3.Zero; }
        if (m.Over) FieldEnd(m, m.Class[link.Seat], dt);

        _game.Pitch.Tick(dt);
        _game.Players.Tick(dt);
        _game.Coach.Tick(dt);
        _game.Hud.Tick(dt);
        _game.Sound.Tick(dt);
        FieldHint(m);
    }

    // ---------- stan z migawki ----------

    /// Mecz do G.B. Gospodarz ma go wprost, klient dociąga między migawkami, a lot strzału liczy sam, żeby piłka leciała gładko.
    void FieldMatch(ClassLink link, float dt)
    {
        var m = link.Match;
        var b = G.B;
        var was = b.Phase;
        var ball = b.Ball;
        if (link.Host) m.FieldShow(b, _fSide);
        else
        {
            var f = m.FB;
            f.Time += dt;
            f.Ball += f.BallVel * dt;
            f.Ball.Y = Mathf.Max(PitchState.BallR, f.Ball.Y);
            for (int k = 0; k < PitchState.Count; k++) f.Men[k].Pos += f.Men[k].Vel * dt;
            var n = _fNext;
            m.FieldShow(n, _fSide);
            bool same = n.Phase == was;
            b.On = true;
            b.Phase = n.Phase; b.HeldFar = n.HeldFar; b.Length = n.Length; b.Hold = n.Hold; b.Target = n.Target; b.Shooter = n.Shooter;
            b.Saves = n.Saves; b.Conceded = n.Conceded; b.Scored = n.Scored;
            b.Time = same && Mathf.Abs(n.Time - b.Time) < 0.5f ? Mathf.Max(b.Time, MeshKit.Damp(b.Time + dt, n.Time, 6f, dt)) : n.Time;
            b.Eyes = MeshKit.Damp(b.Eyes, n.Eyes, 14f, dt);
            for (int k = 0; k < PitchState.Count; k++)
            {
                ref var to = ref n.Men[k];
                ref var man = ref b.Men[k];
                man.Team = to.Team;
                man.Ball = to.Ball;
                man.Kick = Mathf.Max(0f, man.Kick - dt / 0.4f);
                man.Vel = MeshKit.Damp(man.Vel, to.Vel, 16f, dt);
                man.Pos = man.Pos.DistanceTo(to.Pos) > 3f ? to.Pos : MeshKit.Damp(man.Pos + to.Vel * dt, to.Pos, 10f, dt);
            }
            bool shot = n.Phase is PitchPhase.Shot or PitchPhase.OurShot;
            if (shot)
            {
                if (!_fShooting) { _fFrom = ball; _fFromT = Mathf.Min(b.Time, b.Length - 0.1f); }
                float u = Mathf.Clamp((b.Time - _fFromT) / Mathf.Max(0.1f, b.Length - _fFromT), 0f, 1f);
                b.Ball = _fFrom.Lerp(b.Target, u) + new Vector3(0f, (n.Phase == PitchPhase.Shot ? 0.35f : 0.3f) * 4f * u * (1f - u), 0f);
                b.BallVel = dt > 0f && u < 1f ? (b.Ball - ball) / dt : b.BallVel;
            }
            else
            {
                b.Ball = ball.DistanceTo(n.Ball) > 4f ? n.Ball : MeshKit.Damp(ball + n.BallVel * dt, n.Ball, 18f, dt);
                b.Ball.Y = Mathf.Max(PitchState.BallR, b.Ball.Y);
                b.BallVel = n.BallVel;
            }
            _fShooting = shot;
        }
        if (m.FKicks != _fKicks)
        {
            _fKicks = m.FKicks;
            int who = m.FKicker < 0 ? -1 : _fSide == 0 ? m.FKicker : (m.FKicker + 4) % PitchState.Count;
            if (who >= 0 && !link.Host) b.Men[who].Kick = 1f;
            Bus.RaiseBallKicked(ball, b.Phase switch { PitchPhase.Shot => 1f, PitchPhase.OurShot => 0.85f, _ => 0.45f });
        }
        if (b.Phase == was) return;
        if (!m.Over) FieldSay(b);
        Bus.RaisePitch(b.Phase);
    }

    /// Komunikaty z Football.Land i OurLand.
    void FieldSay(PitchState b)
    {
        var s = G.S;
        switch (b.Phase)
        {
            case PitchPhase.Miss: Bus.RaiseToast("Obok!"); break;
            case PitchPhase.Saved:
                int points = b.Hold > 1f ? 80 : 50;
                s.Score += points;
                Bus.RaiseToast(b.Hold > 1f ? $"Co za parada! +{points}" : $"Obrona! +{points}");
                break;
            case PitchPhase.Goal:
                Bus.RaiseToast(_fBusy ? "Gol. Z zajętymi rękami nie złapiesz." : b.Target.Y > PitchState.TopStand && !_fHopped ? "Gol nad rękami. Do takich trzeba skoczyć." : "Gol. Wszyscy patrzą na Ciebie.");
                break;
            case PitchPhase.OurGoal when _fDuo: Bus.RaiseToast("Gol w bramce kolegi."); break;
            case PitchPhase.OurGoal:
                s.Score += Football.OurGoalPoints;
                Bus.RaiseToast($"GOOOL! Nasi strzelili! +{Football.OurGoalPoints}");
                break;
            case PitchPhase.OurMiss when _fDuo && b.HeldFar: Bus.RaiseToast("Kolega obronił!"); break;
        }
    }

    void FieldCoach(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        bool me = m.FLook == _fSide;
        var at = m.FCoachFrom(_fSide);
        s.TeacherPos = link.Host || s.TeacherPos.DistanceTo(at) > 4f ? at : MeshKit.Damp(s.TeacherPos, at, 10f, dt);
        s.TeacherHead = s.TeacherPos + new Vector3(0f, Football.CoachH, 0f);
        float gaze = me ? m.FGaze : 0f;
        s.Gaze = link.Host ? gaze : MeshKit.Damp(s.Gaze, gaze, 20f, dt);
        if (s.Gaze < 0.01f) s.Gaze = 0f;
        s.Watch = Mathf.Clamp(Mathf.Max(s.Gaze, G.B.Eyes), 0f, 1f);
        // Gdy pilnuje drugiej bramki, stąd wygląda, jakby pisał: gwizdek i oczy na HUD dostaje tylko ten, na kogo patrzy.
        var state = me ? m.FTeacher : TeacherState.Writing;
        if (state != s.Teacher) { var old = s.Teacher; s.Teacher = state; Bus.RaiseTeacher(old, state); }
        if (m.FSaid == _fSaid) return;
        _fSaid = m.FSaid;
        if (me && G.Level.ScanLines.Length > 0) Bus.RaiseTeacherSaid(G.Level.ScanLines[m.FLine % G.Level.ScanLines.Length]);
    }

    /// Cel, podejrzenia i dym liczy gospodarz, a karty na ekranie są te same co w solo.
    void FieldMe(LessonMatch m, LessonMatch.Keeper k, LessonMatch.Pupil p)
    {
        var s = G.S;
        _fReached |= s.GoalReached;              // Rules.OnPuffed już o tym powiedział
        s.GoalReached = p.Goal >= LessonMatch.GoalDone;
        if (s.GoalReached && !_fReached) { _fReached = true; Bus.RaiseToast("Cel zrobiony. Pozbądź się dymu."); }
        s.Goal = s.GoalReached ? 1f : p.Goal;
        s.Combo = k.Combo;
        s.Puffs = k.Puffs;
        s.Suspicion = k.Susp;
        s.Smoke = p.Cloud;
        s.TimeLeft = m.Left;
    }

    void FieldEnd(LessonMatch m, LessonMatch.Pupil p, float dt)
    {
        var s = G.S;
        _fEndT += dt;
        if (!_fOver)
        {
            _fOver = true;
            if (p.Caught) s.CaughtReason = "Trener wszystko widział.";
            else if (m.TeacherWon) s.CaughtReason = m.End == LessonMatch.Ending.Caught ? "Kolega wpadł." : "Dzwonek był szybszy.";
            Phase(p.Caught ? GamePhase.Caught : m.TeacherWon ? GamePhase.TimeUp : GamePhase.Won);
            Note(p.Caught ? "Wpadka! Trener Cię przyłapał." : m.End == LessonMatch.Ending.Caught ? "Koniec. Trener przyłapał kolegę."
                : m.TeacherWon ? "Dzwonek był szybszy." : _fDuo ? "Koniec. Obaj zaliczyliście!" : "Koniec. Zaliczone!", 9f);
        }
        if (!p.Caught || _fTold || _fEndT < 0.7f) return;
        _fTold = true;
        Bus.RaiseTeacherSaid(s.CaughtLine);
    }

    void FieldHint(LessonMatch m)
    {
        _note.GetParent<Control>().Visible = _noteT > 0f;
        _aim.Visible = _hint.Visible = false;
        _tag.GetParent<Control>().Visible = _fPal >= 0 && !m.Over;
        if (_fPal < 0) return;
        var p = m.Class[_fPal];
        bool seen = m.FLook != _fSide && m.FGaze > 0.25f;
        _tag.Text = $"Kolega   ·   cel {p.Goal:P0}   ·   {(p.Done ? "zaliczone" : seen ? "trener patrzy na niego" : "trener go nie widzi")}";
    }

    // ---------- kolega w drugiej bramce ----------

    static Vector3 PalMouth(float x) => new(x, 1.5f, 2f * LessonMatch.FMid - LessonMatch.FKeeperZ + 0.16f);

    /// Rusza modelem bramkarza rywali tak, jak rusza się kolega.
    void FieldPal(FootballerModel model, float dt)
    {
        if (_fLink is not { } link || _fPal < 0) return;
        var b = G.B;
        var k = link.Match.FK[_fPal];
        float was = _fPalX;
        _fPalX = MeshKit.Damp(_fPalX, k.X, 14f, dt);
        var (lie, lift) = PlayerRig.KeeperBody(k.JumpSide, k.JumpT);
        bool held = b.Phase == PitchPhase.OurMiss && b.HeldFar && b.Time < b.Hold, vape = k.Raise > 0.3f, danger = b.Phase is PitchPhase.OurRun or PitchPhase.OurShot;
        model.Pos = new Vector3(_fPalX, 0f, PalMouth(0f).Z - 0.16f);
        model.Vel = k.JumpT >= 0f || dt <= 0f ? Vector3.Zero : new Vector3((_fPalX - was) / dt, 0f, 0f);
        model.Square = 1f;
        model.Guard = danger && !vape ? 1f : 0f;
        model.Spot = b.Ball;
        model.Stare = 0f;
        model.Reach = vape ? PalMouth(_fPalX) + new Vector3(0f, -0.05f, 0.1f) : b.Ball;
        model.Act = vape || held || k.JumpT >= 0f || b.Phase == PitchPhase.OurShot && b.Time > 0.1f ? KitAct.Grab : b.Phase == PitchPhase.OurGoal && b.Time is > 0.3f and < 2.4f ? KitAct.HeadHold : KitAct.None;
        model.Animate(dt);
        if (lie > 0f || lift > 0f)
            model.Transform = new Transform3D(new Basis(Vector3.Back, -1.3f * k.JumpSide * lie) * model.Basis, model.Position + new Vector3(0f, 0.16f * lie + lift, 0f));
        var prop = _vapes[_fPal];
        prop.Visible = vape && k.JumpT < 0f;
        prop.Position = PalMouth(_fPalX) + new Vector3(0f, -0.04f, 0.09f);
        prop.Rotation = Vector3.Zero;
    }

    /// Dym kolegi leci z jego bramki tym samym wiatrem co mój.
    void FieldPuffs(LessonMatch m, float dt)
    {
        var p = m.Class[_fPal];
        byte fresh = (byte)(p.Mark - _mark[_fPal]);
        _mark[_fPal] = p.Mark;
        _owed[_fPal] += fresh / 200f;
        if (_owed[_fPal] <= 0f) return;
        float part = _owed[_fPal] < 0.004f ? _owed[_fPal] : Mathf.Min(_owed[_fPal], 1.5f * dt);
        _owed[_fPal] -= part;
        Bus.RaiseSmoke(part, PalMouth(_fPalX), Vector3.Back, false);
    }
}
