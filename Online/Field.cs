using Godot;
using System;

namespace OstatniaLawka;

/// WF online: jeden albo dwóch bramkarzy na Orliku z gry solo kontra mgr Gwizdek, którego prowadzi AI.
/// Wygrywają buchami: każdy musi zrobić swoje, więc jeden kryje bramkę, gdy drugi buszy. Trener strzela, a palących łapie gwizdkiem.
/// Trenera, piłkę, obrony i buchy liczy gospodarz. Klient wysyła ruch i gesty, a rysuje z migawki.
internal sealed partial class LessonMatch
{
    public const int FGoalsNeed = 8;
    public const float FKeeperSpeed = 3.4f, FRunSpeed = 4.4f, FTake = 1.35f, FEyeY = 1.7f, FBench = 6f;
    public const float FDiveFly = 0.5f, FDiveDown = 0.8f, FJump = 0.62f, FPuff = 1.6f;
    const float FCurl = 20f, FPlane = PitchState.KeeperZ - 0.2f;
    static readonly int[] FNeeds = { 17, 20 };                  // buchy na głowę: sam i we dwóch
    static readonly float[] FReach = { 0.95f, 0.78f }, FStretch = { 0.75f, 0.6f };      // zasięg na stojąco i o ile dalej w rzucie; we dwóch bramkę się dzieli
    static readonly Vector2[] FSpots = { new(0f, -7f), new(-4.5f, -8.5f), new(3.5f, -11f), new(5.5f, -6.5f), new(-2.5f, -12.5f), new(-6f, -5.5f) };

    public enum FBall : byte { Spot, Live, Held, Dead }
    public enum FEvent : byte { None, Goal, Catch, Parry, Post, Miss, Card, Puff }

    /// Co robi trener. Notes: notuje tyłem do bramki. Raise: krótki gwizd i podnosi głowę. Scan: rozgląda się po bramce.
    /// Run: biegnie do piłki i patrzy na nią. Aim: zamach, widzi tylko róg. Watch: patrzy, co się stało z piłką.
    public enum FPlan : byte { Notes, Raise, Scan, Run, Aim, Watch }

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
    public FPlan FStage;
    public float FYaw, FPitch, FPower, FSeen, FSpin;            // FSeen 0..1: ile brakuje do gwizdka
    public byte FGoals, FKicks, FFeints, FEvents, FTurn, FWho;   // FTurn: kto teraz łapie, reszta tylko paruje
    public FEvent FLast;
    readonly ClassPad[] _fPads = new ClassPad[Seats + 1];
    float _fModeT, _fStill, _fSaid;
    bool _fNet;
    int _fSpot, _fHolder;
    Vector2 _fRun;

    // trener: ile jeszcze potrwa etap, siła i miejsce strzału, bieg w bok, refleks przy gwizdku
    float _fT, _fWant, _fStrafe, _fNerve;
    bool _fTrick, _fScan, _fScanned;
    Vector3 _fAim, _fLook;

    int FTeam => Math.Clamp(Count, 1, 2) - 1;
    /// Ile buchów musi zrobić każdy z bramkarzy.
    public int FNeed => FNeeds[FTeam];
    /// Miejsce startowe na linii: sam pośrodku, we dwóch po bokach, bez względu na numery miejsc.
    public float FLine(int seat)
    {
        int rank = 0;
        for (int i = 0; i < seat; i++) if (Class[i].Peer != 0) rank++;
        return (rank - 0.5f * (Count - 1)) * 2.2f;
    }
    Vector3 FEye => new(FStriker.X, FEyeY, FStriker.Y);
    /// We dwóch jest gęściej, więc trener strzela trochę mocniej. Lot trwa tyle co w kampanii, ok. 0,5-0,8 s.
    float FGain => 10f + 2f * FTeam;
    bool CanTake => FMode is FBall.Spot or FBall.Live && FPos.Y < 1.1f && new Vector2(FPos.X, FPos.Z).DistanceTo(FStriker) < FTake;

    public void FieldStart()
    {
        for (int i = 0; i < Seats; i++) FK[i] = new Keeper { X = FLine(i) };
        FGoals = FKicks = FFeints = FEvents = FWho = 0;
        FLast = FEvent.None;
        FStriker = new Vector2(0f, -10f);
        FYaw = FPitch = FPower = FSeen = 0f;
        _fRun = Vector2.Zero;
        _fSpot = 0;
        _fSaid = 0f;
        _fScanned = false;
        for (int i = 0; i < Seats; i++) _fPads[i] = new ClassPad { Pos = new Vector2(FLine(i), 0f) };
        FStage = FPlan.Notes;
        _fT = 5f;                                   // jak w kampanii: chwila na rozejrzenie się przed pierwszą akcją
        _fNerve = Rand(0.45f, 0.8f);
        FTurn = Seats - 1;
        Respawn();
    }

    /// Zanim dojdzie pierwszy pakiet gracza, pokój podaje pusty: bramkarz ma wtedy stać, a nie biec na środek.
    public void FieldFeed(int seat, ClassPad pad)
    {
        if ((uint)seat >= Seats) return;
        if (pad.Equals(default(ClassPad))) _fPads[seat].Flags = 0;
        else _fPads[seat] = pad;
    }

    public void FieldStep(float dt)
    {
        _fSaid += dt;
        if (Class[FTurn].Peer == 0) NextTurn();      // łapacz wyszedł z gry
        StepCoach(dt);
        for (int i = 0; i < Seats; i++) if (Class[i].Peer != 0) StepKeeper(i, dt);
        StepBall(dt);
        bool all = Count > 0;
        for (int i = 0; i < Seats; i++) if (Class[i].Peer != 0 && FK[i].Puffs < FNeed) all = false;
        if (FGoals >= FGoalsNeed) Finish(Ending.Caught, true);
        else if (all) Finish(Ending.Passed, false);
        else if (Left <= 0f) Finish(Ending.Bell, true);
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

    // ---------- trener ----------

    void Plan(FPlan p, float time) { FStage = p; _fT = time; }

    void StepCoach(float dt)
    {
        var was = FStriker;
        var ball = new Vector2(FPos.X, FPos.Z);
        var away = (ball - new Vector2(0f, PitchState.LineZ)).Normalized();
        _fT -= dt;
        switch (FStage)
        {
            case FPlan.Notes:
                if (FMode == FBall.Spot) Walk(ball + away * 2.4f, 2.4f, dt);
                Gaze(FEye + new Vector3(0f, -1f, -1.4f), dt);
                if (_fT > 0f || FMode != FBall.Spot) break;
                _fScan = !_fScanned && Rand(0f, 1f) < 0.5f;
                _fScanned = _fScan;
                Plan(FPlan.Raise, 0.85f);
                break;
            case FPlan.Raise:
                Gaze(new Vector3(0f, 1.4f, PitchState.KeeperZ), dt);
                if (_fT <= 0f) { if (_fScan) Plan(FPlan.Scan, Rand(1.1f, 2f)); else Plan(FPlan.Run, 0f); }
                break;
            case FPlan.Scan:
                Gaze(new Vector3(1.8f * MathF.Sin(3f * _fT), 1.4f, PitchState.KeeperZ), dt);
                if (_fT <= 0f) Plan(FPlan.Notes, Rand(1.4f, 2.6f));
                break;
            case FPlan.Run:
                Gaze(FPos, dt);
                if (FMode is FBall.Held or FBall.Dead || FPos.Z > -0.4f && FMode == FBall.Live) { Plan(FPlan.Watch, 0.9f); break; }
                Walk(ball + away * 0.6f, FRunSpeed, dt);
                if (CanTake && FStriker.DistanceTo(ball + away * 0.6f) < 0.25f) Take(FMode == FBall.Live);
                break;
            case FPlan.Aim:
                Gaze(_fLook, dt);
                if (!CanTake) { FPower = 0f; Plan(FPlan.Run, 0f); break; }
                if (_fT > 0f) break;
                FPower = MathF.Min(_fWant, FPower + dt / 0.9f);
                if (_fTrick && FPower > 0.55f)
                {
                    // Zwód: zamach bez strzału. Kto rzucił się za wcześnie, leży, a trener mierzy od nowa.
                    _fTrick = false;
                    FPower = 0f;
                    FFeints++;
                    FPick();
                    _fT = 0.35f;
                    break;
                }
                if (FPower > _fWant - 0.35f) FStriker.X += _fStrafe * dt;   // pół kroku w bok podkręca piłkę
                if (FPower < _fWant) break;
                _fRun = new Vector2(_fStrafe, 0f);
                Shoot();
                FPower = 0f;
                Plan(FPlan.Watch, 0.9f);
                break;
            default:
                Gaze(FPos with { Y = MathF.Max(FPos.Y, 0.8f) }, dt);
                if (FMode == FBall.Live)
                {
                    // Piłka jeszcze gra: po odbiciu trener potrzebuje chwili i biegnie dobić.
                    if (_fModeT < 0.35f || FVel.Z > 1f) { _fT = 0.9f; break; }
                    if (FPos.Z < -0.4f) Plan(FPlan.Run, 0f);
                    break;
                }
                if (_fT > 0f) break;
                _fScanned = false;
                Plan(FPlan.Notes, Rand(2.4f, 4.2f) + (FMode == FBall.Held ? 1.5f : 0f));   // po obronie notuje dłużej: obrona kupuje czas na buchy
                break;
        }
        FStriker = FStriker.Clamp(new Vector2(-8.5f, -16f), new Vector2(8.5f, -1.5f));
        if (dt > 0f && FStage != FPlan.Aim) _fRun = (FStriker - was) / dt;
        Whistle(dt);
    }

    void Walk(Vector2 to, float speed, float dt) => FStriker = FStriker.MoveToward(to, speed * dt);

    void Gaze(Vector3 at, float dt)
    {
        var d = at - FEye;
        float yaw = MathF.Atan2(-d.X, -d.Z), pitch = MathF.Atan2(d.Y, MathF.Sqrt(d.X * d.X + d.Z * d.Z));
        FYaw = Mathf.Wrap(FYaw + Mathf.Clamp(Mathf.Wrap(yaw - FYaw, -Mathf.Pi, Mathf.Pi), -6f * dt, 6f * dt), -Mathf.Pi, Mathf.Pi);
        FPitch = Mathf.MoveToward(FPitch, pitch, 4f * dt);
    }

    void Take(bool again)
    {
        Plan(FPlan.Aim, again ? 0.05f : 0.25f);
        FPower = 0f;
        _fWant = again ? Rand(0.45f, 0.75f) : Rand(0f, 1f) < 0.08f ? Rand(1.08f, 1.2f) : Rand(0.78f, 1f);
        _fTrick = !again && Rand(0f, 1f) < 0.22f;
        _fStrafe = !again && Rand(0f, 1f) < 0.35f ? (Rand(0f, 1f) < 0.5f ? -2.2f : 2.2f) : 0f;
        FPick();
    }

    /// Szuka luki: liczą się wolne ręce, więc róg przy palącym jest dla niego pusty. Na wprost patrzy tam, gdzie strzeli, chyba że blefuje.
    void FPick()
    {
        float best = float.MinValue;
        for (int c = 0; c < 21; c++)
        {
            var at = new Vector3(0.7f * (c % 7 - 3), (c / 7) switch { 0 => 0.4f, 1 => 1f, _ => 1.8f }, PitchState.LineZ);
            float gap = 2.2f;
            for (int i = 0; i < Seats; i++)
                if (Class[i].Peer != 0 && !FK[i].Busy) gap = MathF.Min(gap, MathF.Abs(FK[i].X - at.X));
            float score = gap + (c >= 14 ? 0.2f : 0f) + Rand(-0.9f, 0.9f);
            if (score > best) { best = score; _fAim = at; }
        }
        _fLook = _fTrick || Rand(0f, 1f) < 0.15f ? _fAim with { X = -_fAim.X } : _fAim;
    }

    /// Czy trener ma palącego przed oczami: urządzenie przy ustach albo dym, w polu ostrego widzenia.
    bool FSees(int i)
    {
        var k = FK[i];
        if (Class[i].Peer == 0 || k.Bench > 0f || !k.Vape && k.Lung <= 0.05f) return false;
        return (new Vector3(k.X, 1.5f, PitchState.KeeperZ) - FEye).Normalized().Dot(LookDir(FYaw, FPitch)) > 0.98f;   // ok. 11 stopni
    }

    /// Gwiżdże dopiero, gdy przez chwilę naprawdę widzi. Przy zamachu widzi tylko róg bramki i woli strzelić.
    void Whistle(float dt)
    {
        int who = -1;
        if (FStage is FPlan.Raise or FPlan.Scan or FPlan.Watch)
            for (int i = 0; i < Seats; i++)
                if (FSees(i) && (who < 0 || FK[i].Lung > FK[who].Lung)) who = i;
        FSeen = who >= 0 ? FSeen + dt / _fNerve : MathF.Max(0f, FSeen - 1.5f * dt);
        if (who < 0 || FSeen < 1f) return;
        var k = FK[who];
        k.Bench = FBench;
        k.Lung = FSeen = 0f;
        k.Vape = false;
        k.Cards++;
        if (k.Puffs > 0) k.Puffs--;
        _fNerve = Rand(0.45f, 0.8f);
        FSay(FEvent.Card, who);
    }

    /// Siła daje prędkość. Słaby strzał opada pod cel, przeładowany ucieka, a krok w bok podkręca piłkę: leci łukiem, ale wraca w to samo miejsce.
    void Shoot()
    {
        var aim = _fAim;
        float over = MathF.Max(0f, FPower - 1f), power = MathF.Min(FPower, 1f);
        float wild = 0.2f + 6f * over + 0.1f * _fRun.Length();
        aim += new Vector3(Rand(-wild, wild), Rand(-0.4f, 1f) * wild, 0f);
        aim.Y = MathF.Max(aim.Y, 0.15f);
        var to = aim - FPos;
        float time = to.Length() / (10f + FGain * power + 4f * over);
        FVel = to / time + Vector3.Up * (0.42f * 9.8f * time);
        FSpin = Mathf.Clamp(-_fRun.X / 5.2f, -1f, 1f);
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
            if (k.Vape && k.Lung >= 0.97f) { k.Puffs++; FSay(FEvent.Puff, i); }
            k.Lung = MathF.Max(0f, k.Lung - dt / 0.6f);      // wydech: chmurę jeszcze widać i ręce są zajęte
        }
        k.Vape = raise;
    }

    bool Covers(int i, Vector3 at)
    {
        var k = FK[i];
        if (k.Busy) return false;
        float r = FReach[FTeam] * (i == FTurn ? 1f : 0.85f), left = r, right = r, top = PitchState.TopStand;
        if (k.Dive == 3) { left = right = 0.75f * r; top = 2.45f; }
        else if (k.Dive != 0)
        {
            float far = r + (k.Down ? 0.67f : 1f) * FStretch[FTeam];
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
            _fHolder = i;
            FMode = FBall.Held;
            FSay(FEvent.Catch, i);
            return;
        }
        // Sparowana piłka zostaje w grze: napastnik może dobijać, póki bramkarz leży.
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
            if (_fNet) FGoals++;
            FSay(_fNet ? FEvent.Goal : FEvent.Miss, Seats);
            FMode = FBall.Dead;
            _fModeT = 0f;
            return;
        }
        _fStill = FPos.Y <= PitchState.BallR + 0.01f && FVel.Length() < 0.6f ? _fStill + dt : 0f;
        // Piłka, do której napastnik nie dojdzie, wraca szybko. Ta w jego zasięgu czeka na dobitkę.
        if (FStage != FPlan.Aim && (_fStill > (FPos.Z > -0.4f || FPos.Z < -17f ? 0.8f : 5f) || _fModeT > 14f)) Respawn();
    }

    // ---------- akcje: 92 rzut w lewo, 93 rzut w prawo, 94 wyskok ----------

    public void FieldAct(int seat, byte code, byte value)
    {
        if (Over || (uint)seat >= Seats || code is < 92 or > 94 || FK[seat] is not { Dive: 0, Busy: false } k) return;
        k.Dive = (byte)(code - 91);
        k.T = 0f;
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
        b[at++] = (byte)FMode; b[at++] = FGoals; b[at++] = (byte)FStage; b[at++] = FKicks; b[at++] = FFeints; b[at++] = FEvents;
        b[at++] = (byte)FLast; b[at++] = FWho; b[at++] = FTurn; b[at++] = (byte)(FPower * 190f); b[at++] = (byte)(Mathf.Clamp(FSeen, 0f, 1f) * 255f);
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
        FMode = (FBall)b[at++]; FGoals = b[at++]; FStage = (FPlan)b[at++]; FKicks = b[at++]; FFeints = b[at++]; FEvents = b[at++];
        FLast = (FEvent)b[at++]; FWho = b[at++]; FTurn = b[at++]; FPower = b[at++] / 190f; FSeen = b[at++] / 255f;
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

    /// Cel i sterowanie do lobby.
    public static string FieldBrief => $"Bramka na WF: sam zrób {FNeeds[0]} pełnych buchów, we dwóch po {FNeeds[1]} na głowę, zanim zadzwoni dzwonek albo trener strzeli {FGoalsNeed} goli.\n"
        + "Buszcie, gdy trener notuje. Gdy strzela, jeden kryje bramkę: z e-papierosem w ręce nie obronisz. Krótki gwizd znaczy, że zaraz spojrzy.\n"
        + "A / D ruch · LPM / PPM rzut w lewo / w prawo · Spacja wyskok · F przytrzymaj do końca i puść: buch";

    public string FieldResult()
    {
        string text = (End switch
        {
            Ending.Caught => "Trener strzelił komplet goli.",
            Ending.Bell => "Dzwonek, a buchów za mało.",
            _ => "Cel buchów zrobiony, bramka wytrzymała.",
        }) + $"\nGole trenera  {FGoals}/{FGoalsNeed}";
        for (int i = 0; i < Seats; i++)
            if (Class[i].Peer != 0)
                text += $"\nGracz {i + 1}   ·   buchy {FK[i].Puffs}/{FNeed}   ·   obrony {FK[i].Saves}   ·   kartki {FK[i].Cards}";
        return text;
    }
}

public partial class OnlineRoom
{
    static readonly string[] FKits = { "d9b22e", "3f9a6b", "8a5cc2", "e2602f" };
    Node3D? _fRoot;
    readonly Camera3D _fCam = new() { Fov = 72f, Near = 0.05f, Far = 120f };
    FieldHud _fHud = null!;
    TeacherEyes _fEyes = null!;
    readonly Node3D[] _fVape = new Node3D[LessonMatch.Seats];
    Node3D _fMine = null!, _fClip = null!;
    LessonMatch.FPlan _fPlan;
    float _fUp, _fBackT;
    Vector3 _fBackFrom;
    LessonMatch.FBall _fMode;
    int _fLine;
    FootballerModel _fStriker = null!;
    readonly FootballerModel[] _fKeep = new FootballerModel[LessonMatch.Seats];
    readonly Node3D[] _fTip = new Node3D[LessonMatch.Seats];
    readonly MeshInstance3D[] _fPuff = new MeshInstance3D[LessonMatch.Seats];
    readonly Label3D[] _fName = new Label3D[LessonMatch.Seats];
    MeshInstance3D _fBall = null!, _fShade = null!;
    Vector2 _fLook;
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
        _fStriker = Man(root, new KitLook { Style = KitHair.Short, Skin = Palette.Skin[2], Hair = new Color("4a3527"), Shirt = new Color("c23b2e"), Shorts = new Color("1f2a44"), Number = "10", Pants = true, LongSleeves = true, Tall = 1.05f });
        _fClip = MeshKit.Pivot(root, Vector3.Zero, "Notatki");
        MeshKit.Box(_fClip, new Vector3(0.24f, 0.32f, 0.02f), new Color("7a5a3a"), Vector3.Zero);
        MeshKit.Box(_fClip, new Vector3(0.2f, 0.27f, 0.024f), Palette.Paper, Vector3.Zero);
        _fMine = FieldVape(_fCam, new Color(FKits[0]));
        var ball = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 10 };
        for (int i = 0; i < LessonMatch.Seats; i++)
        {
            var kit = new Color(FKits[i]);
            _fTip[i] = MeshKit.Pivot(root, Vector3.Zero);
            _fKeep[i] = Man(_fTip[i], new KitLook { Style = (KitHair)(i + 2), Skin = Palette.Skin[i % 4], Hair = Palette.Hair[i], Shirt = kit, Trim = Palette.Ink, Digits = Palette.Ink, Shorts = new Color("2b2e36"), Number = $"{i + 1}", Pants = true, LongSleeves = true, Gloves = true });
            _fVape[i] = FieldVape(_fTip[i], kit);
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
        // Te same oczy na skrawku kartki co w grze solo: żółta kartka = zaraz spojrzy, czerwona = patrzy, pasek = ile brakuje do gwizdka.
        _fHud.AddChild(UiKit.Place(_fEyes = new TeacherEyes { Loud = true }, 0.5f, 0f, -TeacherEyes.W * 0.5f, 0f, TeacherEyes.W, TeacherEyes.H));
    }

    static Node3D FieldVape(Node3D parent, Color c)
    {
        var vape = MeshKit.Pivot(parent, Vector3.Zero, "Urzadzenie");
        MeshKit.Box(vape, new Vector3(0.036f, 0.022f, 0.11f), c, Vector3.Zero);
        MeshKit.Box(vape, new Vector3(0.02f, 0.013f, 0.03f), Palette.VapeTip, new Vector3(0f, 0f, 0.066f));
        MeshKit.Add(vape, new BoxMesh { Size = new Vector3(0.02f, 0.004f, 0.05f) }, MeshKit.Mat(Palette.VapeLed, 0.5f, 0f, 2.5f), new Vector3(0f, 0.012f, -0.01f));
        vape.Visible = false;
        return vape;
    }

    void FieldBegin(ClassLink link)
    {
        if (_fRoot == null) FieldBuild();
        _fRoot!.Visible = _fHud.Visible = true;
        _game.Players.Visible = _game.Coach.Visible = _game.Player.Visible = false;   // bez meczu AI i bez trenera AI
        _fCam.Environment = _game.Pitch.Env;
        _fCam.Current = true;
        _fX = link.Match.FLine(link.Seat);
        _fYaw = _fPitch = _fRoll = _fKickT = _fAge = 0f;
        _fLook = Vector2.Zero;
        _fKicks = _fFeints = _fEvents = _fDive = 0;
        _fEnd = false;
        _fPlan = LessonMatch.FPlan.Notes;
        _fMode = LessonMatch.FBall.Spot;
        _fUp = _fBackT = 0f;
        _fEyes.Reset();
        G.S.Teacher = TeacherState.Writing;
        _fShown = _fSeen = link.Match.FPos;
        _fStriker.ResetPose(new Vector3(0f, 0f, -10f), 0f, 5);
        for (int i = 0; i < LessonMatch.Seats; i++) _fKeep[i].ResetPose(new Vector3(link.Match.FLine(i), 0f, PitchState.KeeperZ), 0f, 11 + 3 * i);
        G.B.Shooter = 0;
        FieldNote(link.Match.Count > 1 ? $"Każdy robi {link.Match.FNeed} buchów. Jeden buszy, drugi kryje bramkę!" : $"Zrób {link.Match.FNeed} buchów, gdy trener notuje. Przy strzale broń!", 7f);
    }

    void FieldClear()
    {
        if (_fRoot == null) return;
        _fRoot.Visible = _fHud.Visible = false;
        _fCam.ClearCurrent();
        G.S.Inhaling = G.S.Exhaling = false;
        G.S.Lung = G.S.Suspicion = G.S.Watch = 0f;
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
        return new ClassPad
        {
            Yaw = Mathf.RadToDeg(_fYaw), Pitch = Mathf.RadToDeg(_fPitch), Pos = new Vector2(_fX, 0f),
            Flags = Input.IsPhysicalKeyPressed(Key.F) ? LessonMatch.Raised : (byte)0,
        };
    }

    bool FieldInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured) _fLook += motion.Relative;
            return true;
        }
        if (_link is not { } link) return false;
        if (e is InputEventMouseButton button)
        {
            if (!button.Pressed) return true;
            if (button.ButtonIndex is MouseButton.Left or MouseButton.Right) link.Act((byte)(button.ButtonIndex == MouseButton.Left ? 92 : 93));
            return true;
        }
        if (e is not InputEventKey key) return false;
        var code = key.PhysicalKeycode;
        if (code is Key.Escape or Key.V or >= Key.F1 and <= Key.F5) return false;
        if (!key.Pressed || key.Echo) return true;
        if (code == Key.Space) link.Act((byte)(Input.IsPhysicalKeyPressed(Key.A) ? 92 : Input.IsPhysicalKeyPressed(Key.D) ? 93 : 94));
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
        bool live = !m.Over;
        int me = link.Seat;
        dt = Mathf.Max(dt, 1e-4f);

        // sterowanie własną postacią i kamera
        const float sens = 0.0022f;
        _fYaw -= _fLook.X * sens;
        _fPitch = Mathf.Clamp(_fPitch - _fLook.Y * sens, -0.9f, 0.9f);
        _fLook = Vector2.Zero;
        float aside = Held(Key.D) - Held(Key.A);
        if ((uint)me < LessonMatch.Seats)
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
            // e-papieros przy ustach w kadrze i te same odgłosy co w grze solo
            _fUp = MeshKit.Damp(_fUp, k.Vape ? 1f : 0f, 12f, dt);
            _fMine.Visible = _fUp > 0.03f;
            _fMine.Position = new Vector3(0.05f, Mathf.Lerp(-0.42f, -0.13f, _fUp), -0.3f);
            bool puffing = live && k.Vape && k.Lung < 0.99f;
            if (puffing != G.S.Inhaling) { if (puffing) Bus.RaiseInhaleStarted(); else Bus.RaiseInhaleEnded(k.Lung); }
            G.S.Inhaling = puffing;
            G.S.Exhaling = live && !k.Vape && k.Lung > 0.02f;
            G.S.Lung = k.Lung;
        }

        // piłka: między migawkami leci dalej własną prędkością
        _fAge = m.FPos != _fSeen ? 0f : _fAge + dt;
        _fSeen = m.FPos;
        var want = m.FPos + m.FVel * Mathf.Min(_fAge, 0.12f);
        var was = _fShown;
        if (m.FMode != _fMode)
        {
            if (m.FMode == LessonMatch.FBall.Spot && _fShown.DistanceTo(want) > 1f) { _fBackT = 1f; _fBackFrom = _fShown; }   // wraca łukiem, jak w kampanii
            _fMode = m.FMode;
        }
        if (_fMode != LessonMatch.FBall.Spot) _fBackT = 0f;
        if (_fBackT > 0f)
        {
            _fBackT = Mathf.Max(0f, _fBackT - dt / 1.2f);
            _fShown = _fBackFrom.Lerp(want, 1f - _fBackT) + Vector3.Up * (2.6f * 4f * _fBackT * (1f - _fBackT));
        }
        else _fShown = _fShown.DistanceTo(want) > 3f ? want : MeshKit.Damp(_fShown, want, 24f, dt);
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
        int saves = 0;
        foreach (var k in m.FK) saves += k.Saves;
        G.B.Scored = saves;
        G.B.Conceded = m.FGoals;
        if (m.FKicks != _fKicks) { _fKicks = m.FKicks; _fKickT = 1f; Bus.RaiseBallKicked(m.FPos, 1f); }
        if (m.FFeints != _fFeints) { _fFeints = m.FFeints; _fKickT = 1f; }
        if (m.FEvents != _fEvents) { _fEvents = m.FEvents; FieldEvent(m); }
        FieldCoach(m);
        _fEyes.Tick(dt);
        _game.Pitch.Tick(dt);
        _game.Sound.Tick(dt);

        // trener
        _fKickT = Mathf.Max(0f, _fKickT - dt / 0.4f);
        Pose(_fStriker, head with { Y = 0f }, dt);
        _fStriker.Wind = Mathf.Clamp(m.FPower, 0f, 1f);
        _fStriker.Kick = _fKickT;
        _fStriker.Power = 1f;
        var gaze = LessonMatch.LookDir(m.FYaw, m.FPitch);
        _fStriker.Spot = head + gaze * 8f;
        _fStriker.Act = m.FLast == LessonMatch.FEvent.Card && _fNoteT > 1.5f ? KitAct.Blame : KitAct.None;
        _fStriker.Animate(dt);
        _fClip.Visible = m.FStage == LessonMatch.FPlan.Notes;
        var front = new Vector3(gaze.X, 0f, gaze.Z).Normalized();
        _fClip.Position = _fStriker.Pos + front * 0.36f + Vector3.Up * 1.15f;
        _fClip.Rotation = new Vector3(-0.9f, m.FYaw, 0f);

        // bramkarze
        for (int i = 0; i < LessonMatch.Seats; i++)
        {
            var k = m.FK[i];
            bool on = m.Class[i].Peer != 0;
            _fTip[i].Visible = _fName[i].Visible = on && i != me;      // własne ciało zasłaniałoby kadr
            _fPuff[i].Visible = on && !k.Vape && k.Lung > 0.02f;
            _fVape[i].Visible = on && k.Vape;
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
            _fVape[i].Position = f.Pos + new Vector3(0f, 1.52f, -0.24f);
            _fName[i].Position = f.Pos + Vector3.Up * 2.15f;
            _fName[i].Text = $"G{i + 1}  ·  {k.Puffs}/{m.FNeed}" + (k.Bench > 0f ? "  ·  kartka" : k.Vape ? "  ·  buszy" : i == m.FTurn && m.Count > 1 ? "  ·  łapie" : "");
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
            FieldNote(m.End == LessonMatch.Ending.Caught ? $"Koniec! Trener strzelił {LessonMatch.FGoalsNeed} goli i wygrywa."
                : m.End == LessonMatch.Ending.Bell ? "Dzwonek! Za mało buchów, wygrywa trener." : "Cel buchów zrobiony! Wygrywają bramkarze.", 9f);
        }
        _fNoteT -= dt;
        h.NoteT = _fNoteT;
        h.Top = $"{left / 60}:{left % 60:00}   ·   Gole trenera  {m.FGoals}/{LessonMatch.FGoalsNeed}";
        h.Cross = live;
        h.Bar = -1f;
        h.Need = m.FNeed;
        h.Mine = h.Pal = -1;
        for (int i = 0; i < LessonMatch.Seats; i++)
            if (m.Class[i].Peer != 0) { if (i == me) h.Mine = m.FK[i].Puffs; else { h.Pal = m.FK[i].Puffs; h.PalName = $"Gracz {i + 1}"; } }
        if ((uint)me < LessonMatch.Seats)
        {
            var k = m.FK[me];
            if (k.Lung > 0f) { h.Bar = k.Lung; h.Mark = 0.97f; h.BarName = k.Vape ? (k.Lung >= 0.97f ? "PUŚĆ F!" : "BUCH") : "WYDECH"; }
            bool catcher = m.Count < 2 || me == m.FTurn;
            if (m.Count > 1) h.Top += k.Puffs >= m.FNeed ? "   ·   SWOJE MASZ: kryj kolegę" : catcher ? "   ·   ŁAPIESZ: kryj bramkę" : "   ·   PARUJESZ: pora na bucha";
            h.Hint = k.Bench > 0f ? $"Kartka od trenera. Wracasz do gry za {Mathf.CeilToInt(k.Bench)} s"
                : k.Busy ? "Ręce zajęte: nie obronisz. Dociągnij do końca i puść F, wtedy buch się liczy"
                : "A / D  ruch      LPM / PPM  rzut w lewo / w prawo      Spacja  wyskok      F  buch";
        }
        h.QueueRedraw();
    }

    /// Zapowiedzi trenera jak w kampanii: krótki gwizd, zanim spojrzy, kwestia przy rozglądaniu się i oczy na HUD.
    void FieldCoach(LessonMatch m)
    {
        var s = G.S;
        bool looks = m.FStage is LessonMatch.FPlan.Scan or LessonMatch.FPlan.Watch;     // w zamachu widzi tylko róg
        s.Suspicion = m.FSeen;
        s.Watch = s.Gaze = looks ? 1f : 0f;
        var state = looks ? TeacherState.Scanning : m.FStage == LessonMatch.FPlan.Notes ? TeacherState.Writing : TeacherState.Pausing;
        if (state != s.Teacher)
        {
            var old = s.Teacher;
            s.Teacher = state;
            Bus.RaiseTeacher(old, state);
        }
        if (m.FStage == _fPlan) return;
        _fPlan = m.FStage;
        if (_fPlan != LessonMatch.FPlan.Scan || G.Level.ScanLines.Length == 0 || m.FKicks % 2 != 0) return;
        string line = G.Level.ScanLines[_fLine++ % G.Level.ScanLines.Length];
        Bus.RaiseTeacherSaid(line);
        FieldNote($"Trener: „{line}”", 2.4f);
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
                FieldNote(m.FK[m.FWho].Dive != 0 ? $"Co za parada! Gracz {n} łapie w locie. Trener długo notuje." : $"Gracz {n} łapie. Trener długo notuje: czas na bucha!", 2.6f);
                break;
            case LessonMatch.FEvent.Parry:
                Bus.RaisePitch(PitchPhase.Saved);
                FieldNote($"Gracz {n} paruje. Piłka w grze, uwaga na dobitkę!", 2.6f);
                break;
            case LessonMatch.FEvent.Post:
                Bus.RaiseBallKicked(m.FPos, 0.6f);
                FieldNote("Słupek! Piłka wraca w pole.", 2.2f);
                break;
            case LessonMatch.FEvent.Miss:
                Bus.RaisePitch(PitchPhase.Miss);
                FieldNote("Obok!", 2.2f);
                break;
            case LessonMatch.FEvent.Card:
                _game.Sound.CoachWhistle();
                FieldNote($"Gwizdek! Gracz {n} złapany z e-papierosem: kartka na {LessonMatch.FBench:0} s i −1 buch", 3.2f);
                break;
            case LessonMatch.FEvent.Puff:
                FieldNote($"Gracz {n}: buch {m.FK[m.FWho].Puffs}/{m.FNeed}", 1.4f);
                break;
        }
    }
}
