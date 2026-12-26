using System;
using Godot;

namespace OstatniaLawka;

/// Co się dzieje na boisku. Far: gra daleko, nikt nie patrzy. Attack: biegną na nas. Shot: piłka leci w bramkę.
/// Saved, Goal, Miss: skutek strzału, potem znowu Far.
/// OurRun, OurShot: nasi atakują bramkę rywali, nikt nie patrzy na gracza. OurGoal: nasi strzelili i się cieszą. OurMiss: obronił ich bramkarz albo obok.
public enum PitchPhase { Far, Attack, Shot, Saved, Goal, Miss, OurRun, OurShot, OurGoal, OurMiss }

/// Zawodnik z pola. Team 0 = rywale (strzelają nam), 1 = nasi.
public struct Man
{
    public Vector3 Pos, Vel;
    public int Team;
    public float Kick;      // 1 w chwili kopnięcia, gaśnie do 0 w ok. 0,4 s
    public bool Ball;       // ma piłkę przy nodze
}

/// Stan meczu. Zapisuje go tylko Football. Pozycję bramkarza (G.S.KeeperX) daje PlayerRig.
/// Boisko leży w układzie sali: nasza bramka stoi na linii z = +4 i patrzy w -Z, środek bramki to x = 0.
public sealed class PitchState
{
    public const int Count = 8;
    public const float LineZ = 4f, KeeperZ = 3.55f, KeeperRange = 2.1f, Eye = 1.62f;
    public const float HalfGoal = 2.5f, GoalH = 2.1f, HalfW = 9f, FarZ = -30f;
    public const float Reach = 0.95f;            // tyle w bok od środka ciała bramkarz łapie na stojąco; w skoku sięga dalej (G.S.KeeperLeft, KeeperRight)
    public const float TopStand = 1.6f;          // tak wysoko łapie bez skoku (G.S.KeeperTop)
    public const float BallR = 0.11f;

    public bool On;                              // ta lekcja to WF
    public PitchPhase Phase;
    public float Time, Length;                   // ile trwa faza i ile potrwa
    public Vector3 Ball, BallVel;
    public Vector3 Target;                       // gdzie strzał przetnie linię bramki (ważne w Shot, Saved, Goal, Miss)
    public int Shooter = -1;
    public float Eyes;                           // 0..1 jak bardzo zawodnicy patrzą na bramkę gracza
    public int Saves, Conceded, Scored;          // obrony, gole wpuszczone i strzelone przez naszych
    public float Hold = 0.9f;                    // ile sekund po obronie bramkarz trzyma piłkę; po skoku dłużej, bo musi wstać
    public bool HeldFar;                         // OurShot, OurMiss: strzał naszych idzie prosto w bramkarza rywali
    public readonly Man[] Men = new Man[Count];
    public float Left => Mathf.Max(0f, Length - Time);
    /// Gra toczy się pod bramką rywali: nasi atakują, strzelają albo właśnie strzelili.
    public bool Ours => Phase >= PitchPhase.OurRun;
    /// Na naszą bramkę nikt teraz nie idzie.
    public bool Quiet => Phase == PitchPhase.Far || Ours;
    /// Strzał leci tam, dokąd bramkarz bez skoku już nie zdąży albo nie sięgnie.
    public bool NeedsJump
    {
        get
        {
            if (Phase != PitchPhase.Shot || Mathf.Abs(Target.X) > HalfGoal) return false;
            float walk = 3.4f * Mathf.Max(0f, Left - 0.16f);
            return Target.Y > TopStand || Mathf.Abs(Target.X - G.S.KeeperX) > 0.9f * Reach + walk;
        }
    }
}

/// Logika meczu i trenera, bez obrazu. Trener pisze w pola prowadzącego (Gaze, Teacher, TeacherPos, TeacherHead), bo Teacher na WF ma wolne.
public sealed class Football : IModule
{
    // Do strojenia. WF online (Online/Field.cs) liczy z tych samych liczb.
    internal const float FarMin = 5.5f, FarMax = 9f, AttackMin = 2.7f, AttackMax = 3.4f, FlightMin = 0.55f, FlightMax = 0.78f;
    internal const float OnTarget = 0.88f, PassSpeed = 15f, RunSpeed = 5.6f;
    internal const float GoalBlame = 0.26f, SaveCalm = 0.10f;
    internal const float OurChance = 0.36f, OurGoalChance = 0.5f, OurSaveChance = 0.55f;   // co ile spokojnych chwil atakują nasi, ile z tego goli, ile reszty broni bramkarz
    internal const int OurGoalPoints = 60;
    internal const float CoachTell = 0.85f, CoachMin = 5f, CoachMax = 9f, CoachScanMin = 1.1f, CoachScanMax = 2f;
    internal const float CoachX = 7.6f, CoachH = 1.72f;

    readonly Game _g;
    int _owner = -1, _to = -1;                   // kto ma piłkę, do kogo leci podanie
    Vector3 _from, _aim;                         // podanie albo strzał: skąd i dokąd
    float _fly, _flyTime, _nextPass, _playZ, _playX, _goalZ, _shift;
    int _turn;                                   // kto ruszy z akcją po tym Far: 0 rywale, 1 nasi
    float _coachT, _coachFor, _gaze, _caughtT;
    Vector3 _coach;
    bool _said;
    float _waved;                                // jak długo gracz macha na dym; ujemne = koledzy już to skomentowali

    public Football(Game g) => _g = g;
    public void Build() { }

    public void ResetForLevel(LevelConfig cfg)
    {
        var b = G.B;
        b.On = cfg.Where == Place.Pitch;
        b.Saves = b.Conceded = b.Scored = 0;
        b.Hold = 0.9f;
        b.HeldFar = false;
        _turn = 0;                               // pierwsza akcja idzie na gracza, żeby było wiadomo, o co chodzi
        _shift = 0f;
        b.Shooter = -1;
        b.Eyes = 0f;
        b.Target = new Vector3(0f, 1f, PitchState.LineZ);
        _playZ = _goalZ = -19f;
        _playX = 0f;
        for (int i = 0; i < PitchState.Count; i++) b.Men[i] = new Man { Team = i < 4 ? 0 : 1, Pos = Anchor(i) };
        _owner = 4;
        _to = -1;
        _nextPass = 1f;
        b.Ball = Feet(_owner);
        b.BallVel = Vector3.Zero;
        Begin(PitchPhase.Far, 6.5f);
        _coach = new Vector3(CoachX, 0f, -9f);
        _coachT = _gaze = _caughtT = 0f;
        _coachFor = 6f;
        _said = false;
        _waved = 0f;
        if (b.On) PublishCoach(TeacherState.Writing);
    }

    static void Begin(PitchPhase p, float length)
    {
        G.B.Phase = p;
        G.B.Time = 0f;
        G.B.Length = length;
    }

    // ---------- zawodnicy ----------

    /// Miejsce w ustawieniu względem środka gry.
    Vector3 Anchor(int i)
    {
        int k = i % 4;
        float side = k switch { 0 => -5.2f, 1 => -1.6f, 2 => 1.8f, _ => 5.4f };
        float depth = i < 4 ? (k is 1 or 2 ? 2.2f : -0.6f) : (k is 1 or 2 ? 4.4f : 1.4f);   // nasi stoją bliżej naszej bramki
        depth -= _shift * (i < 4 ? 5.2f : 4.4f);                                             // atak naszych: rywale cofają się pod swoją bramkę, nasi idą do przodu
        float wave = MathF.Sin(G.B.Time * 0.9f + i * 1.7f);
        var p = new Vector3(side + 0.35f * _playX + 0.8f * wave, 0f, _playZ + depth + 0.9f * MathF.Cos(G.B.Time * 0.7f + i * 2.3f));
        p.X = Mathf.Clamp(p.X, -PitchState.HalfW + 0.5f, PitchState.HalfW - 0.5f);
        p.Z = Mathf.Clamp(p.Z, PitchState.FarZ + 2f, 0.6f);
        return p;
    }

    static Vector3 Feet(int i)
    {
        ref var m = ref G.B.Men[i];
        var dir = m.Vel.LengthSquared() > 0.2f ? m.Vel.Normalized() : new Vector3(0f, 0f, m.Team == 0 ? 1f : -1f);
        return m.Pos + dir * 0.42f + new Vector3(0f, PitchState.BallR, 0f);
    }

    void MoveMen(float dt)
    {
        var b = G.B;
        int cheer = b.Phase == PitchPhase.Goal ? 0 : b.Phase == PitchPhase.OurGoal && b.Time < 2.6f ? 1 : -1;
        _shift = MeshKit.Damp(_shift, b.Phase is PitchPhase.OurRun or PitchPhase.OurShot ? 1f : 0f, 1.6f, dt);
        for (int i = 0; i < PitchState.Count; i++)
        {
            ref var m = ref b.Men[i];
            var want = Anchor(i);
            if (i == _owner && b.Phase == PitchPhase.Attack) want = new Vector3(Mathf.Clamp(_playX, -6f, 6f), 0f, _playZ + 2.4f);
            else if (i == _owner && b.Phase == PitchPhase.OurRun) want = new Vector3(Mathf.Clamp(_playX, -6f, 6f), 0f, _playZ - 2.4f);
            else if (_owner >= 0 && m.Team != b.Men[_owner].Team && (i % 4) == (_owner % 4)) want = b.Men[_owner].Pos + new Vector3(0.9f, 0f, b.Phase == PitchPhase.OurRun ? -1.5f : 1.5f);  // kryje
            else if (i == _to) want = _aim with { Y = 0f };
            if (cheer == m.Team && b.Shooter >= 0 && i != b.Shooter) want = b.Men[b.Shooter].Pos + new Vector3(MathF.Sin(i * 2.1f), 0f, MathF.Cos(i * 2.1f)) * 1.1f;
            var to = want - m.Pos;
            float dist = to.Length();
            float speed = Mathf.Min(dist * 2.2f, b.Phase is PitchPhase.Attack or PitchPhase.Shot or PitchPhase.OurRun or PitchPhase.OurShot ? RunSpeed : 0.72f * RunSpeed);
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
            m.Ball = i == _owner;
        }
    }

    // ---------- piłka ----------

    void Kick(int who, Vector3 to, float time)
    {
        if (who >= 0) G.B.Men[who].Kick = 1f;
        _from = G.B.Ball;
        _aim = to;
        _fly = 0f;
        _flyTime = Mathf.Max(0.12f, time);
        _owner = -1;
        Bus.RaiseBallKicked(_from, G.B.Phase switch { PitchPhase.Shot => 1f, PitchPhase.OurShot => 0.85f, _ => 0.45f });
    }

    void Pass(int to)
    {
        if (_owner < 0) return;
        ref var m = ref G.B.Men[to];
        var at = m.Pos + m.Vel * 0.5f;
        int from = _owner;
        _to = to;
        Kick(from, at + new Vector3(0f, PitchState.BallR, 0f), at.DistanceTo(G.B.Men[from].Pos) / PassSpeed + 0.12f);
    }

    int Mate(int team, int not)
    {
        int k = team * 4 + G.Rng.Next(4);
        return k == not ? team * 4 + (k + 1 - team * 4) % 4 : k;
    }

    /// Lot piłki z łukiem; hop to wysokość łuku. Zwraca true, gdy doleciała.
    bool Fly(float dt, float hop)
    {
        var b = G.B;
        _fly = Mathf.Min(1f, _fly + dt / _flyTime);
        var was = b.Ball;
        b.Ball = _from.Lerp(_aim, _fly) + new Vector3(0f, hop * 4f * _fly * (1f - _fly), 0f);
        if (dt > 0f) b.BallVel = (b.Ball - was) / dt;
        return _fly >= 1f;
    }

    void TickPlay(float dt)
    {
        var b = G.B;
        if (_owner >= 0)
        {
            var was = b.Ball;
            b.Ball = MeshKit.Damp(b.Ball, Feet(_owner), 14f, dt);
            if (dt > 0f) b.BallVel = (b.Ball - was) / dt;
            return;
        }
        if (_to < 0 || !Fly(dt, 0.02f * _from.DistanceTo(_aim))) return;
        _owner = _to;
        _to = -1;
        _nextPass = G.Rand(0.8f, 1.7f);
    }

    // ---------- fazy ----------

    void TickPhase(float dt)
    {
        var b = G.B;
        b.Time += dt;
        switch (b.Phase)
        {
            case PitchPhase.Far:
                b.Eyes = Mathf.MoveToward(b.Eyes, 0f, 1.6f * dt);
                _playZ = MeshKit.Damp(_playZ, _goalZ, 0.9f, dt);
                _playX = MeshKit.Damp(_playX, 4f * MathF.Sin(b.Time * 0.6f), 1.2f, dt);
                TickPlay(dt);
                _nextPass -= dt;
                if (_owner < 0) break;
                if (b.Time >= b.Length)
                {
                    // Akcja zaczyna się dopiero, gdy piłkę ma ta drużyna, która ma ruszyć.
                    if (b.Men[_owner].Team != _turn) { if (_nextPass < 0.6f) Pass(Mate(_turn, -1)); break; }
                    if (_turn == 1)
                    {
                        Begin(PitchPhase.OurRun, G.Rand(2.6f, 3.4f));
                        _goalZ = _playZ;
                        _nextPass = b.Length * G.Rand(0.35f, 0.55f);
                        Bus.RaisePitch(PitchPhase.OurRun);
                        break;
                    }
                    Begin(PitchPhase.Attack, G.Rand(AttackMin, AttackMax));
                    _goalZ = _playZ;
                    _nextPass = b.Length * G.Rand(0.35f, 0.55f);
                    Bus.RaisePitch(PitchPhase.Attack);
                    break;
                }
                if (_nextPass > 0f) break;
                _goalZ = G.Rand(-25f, -15f);
                Pass(Mate(G.Chance(0.75f) ? b.Men[_owner].Team : 1 - b.Men[_owner].Team, _owner));
                break;

            case PitchPhase.Attack:
            {
                float k = Mathf.Clamp(b.Time / b.Length, 0f, 1f);
                b.Eyes = Mathf.Max(b.Eyes, 0.85f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp(b.Time / 1.4f, 0f, 1f)));
                _playZ = Mathf.Lerp(_goalZ, -8f, Mathf.SmoothStep(0f, 1f, k));
                _playX = MeshKit.Damp(_playX, 5f * MathF.Sin(_goalZ * 3f), 1f, dt);
                TickPlay(dt);
                _nextPass -= dt;
                if (_owner >= 0 && _nextPass <= 0f && k < 0.7f) { Pass(Mate(0, _owner)); _nextPass = 99f; }
                if (k >= 1f && _owner >= 0) Shoot();
                break;
            }

            case PitchPhase.Shot:
                b.Eyes = 1f;
                if (Fly(dt, 0.35f)) Land();
                break;

            case PitchPhase.Saved:
                b.Eyes = Mathf.MoveToward(b.Eyes, 0f, dt / b.Length * 1.1f);
                if (b.Time < b.Hold) { b.Ball = G.S.KeeperHold; b.BallVel = Vector3.Zero; }
                else Return(dt, 1);
                break;

            case PitchPhase.OurRun:
            {
                float k = Mathf.Clamp(b.Time / b.Length, 0f, 1f);
                b.Eyes = Mathf.MoveToward(b.Eyes, 0f, 1.6f * dt);
                _playZ = Mathf.Lerp(_goalZ, -20.5f, Mathf.SmoothStep(0f, 1f, k));
                _playX = MeshKit.Damp(_playX, 3.5f * MathF.Sin(_goalZ * 3f), 1f, dt);
                TickPlay(dt);
                _nextPass -= dt;
                if (_owner >= 0 && _nextPass <= 0f && k < 0.7f) { Pass(Mate(1, _owner)); _nextPass = 99f; }
                if (k >= 1f && _owner >= 0) OurShoot();
                break;
            }

            case PitchPhase.OurShot:
                b.Eyes = 0f;
                if (Fly(dt, 0.3f)) OurLand();
                break;

            case PitchPhase.OurGoal:
            case PitchPhase.OurMiss:
            {
                b.Eyes = 0f;
                float wait = b.Phase == PitchPhase.OurGoal ? 2.6f : 1.1f;
                if (b.Time >= wait) { Return(dt, b.Phase == PitchPhase.OurGoal ? 0 : -1); break; }
                if (b.HeldFar) { b.Ball = MeshKit.Damp(b.Ball, new Vector3(b.Ball.X, 1.05f, PitchState.FarZ + 1.1f), 9f, dt); b.BallVel = Vector3.Zero; break; }
                b.BallVel = new Vector3(b.BallVel.X * 0.9f, b.BallVel.Y - 9.8f * dt, b.BallVel.Z * 0.9f);
                b.Ball += b.BallVel * dt;
                b.Ball.Z = Mathf.Max(b.Ball.Z, PitchState.FarZ - (b.Phase == PitchPhase.OurGoal ? 1.1f : 2.6f));
                if (b.Ball.Y < PitchState.BallR) { b.Ball.Y = PitchState.BallR; b.BallVel.Y *= -0.4f; }
                break;
            }

            case PitchPhase.Goal:
            case PitchPhase.Miss:
                if (b.Time > (b.Phase == PitchPhase.Goal ? 1.5f : 0.3f)) b.Eyes = Mathf.MoveToward(b.Eyes, 0f, 0.9f * dt);
                if (b.Time < 1.5f)
                {
                    // Wpada w siatkę albo toczy się za bramkę i zostaje na ziemi.
                    b.BallVel = new Vector3(b.BallVel.X * 0.9f, b.BallVel.Y - 9.8f * dt, b.BallVel.Z * 0.9f);
                    b.Ball += b.BallVel * dt;
                    b.Ball.Z = Mathf.Min(b.Ball.Z, PitchState.LineZ + (b.Phase == PitchPhase.Goal ? 1.1f : 3f));
                    if (b.Ball.Y < PitchState.BallR) { b.Ball.Y = PitchState.BallR; b.BallVel.Y *= -0.4f; }
                }
                else Return(dt, 1);
                break;
        }
    }

    void Shoot()
    {
        var b = G.B;
        b.Shooter = _owner;
        bool on = G.Chance(OnTarget);
        float side = G.Chance(0.5f) ? 1f : -1f;
        b.Target = on
            ? new Vector3(G.Rand(-2.3f, 2.3f), G.Chance(Mode.High) ? G.Rand(1.72f, 1.96f) : G.Rand(0.25f, 1.5f), PitchState.LineZ)
            : new Vector3(side * G.Rand(2.95f, 4.2f), G.Rand(0.3f, 2.4f), PitchState.LineZ);
        float time = G.Rand(FlightMin, FlightMax) * Mode.Flight;
        Begin(PitchPhase.Shot, time);
        Kick(_owner, b.Target, time);
        _to = -1;
        Bus.RaisePitch(PitchPhase.Shot);
    }

    /// Strzał naszych na bramkę rywali, o jego losie decyduje kość.
    void OurShoot()
    {
        var b = G.B;
        b.Shooter = _owner;
        float side = G.Chance(0.5f) ? 1f : -1f;
        bool goal = _force < 0 ? G.Chance(OurGoalChance) : _force == 1;
        _force = -1;
        b.HeldFar = !goal && G.Chance(OurSaveChance);
        b.Target = goal ? new Vector3(side * G.Rand(1.2f, 2.15f), G.Rand(0.3f, 1.8f), PitchState.FarZ)
            : b.HeldFar ? new Vector3(side * G.Rand(0f, 0.9f), G.Rand(0.6f, 1.4f), PitchState.FarZ + 1.1f)
            : new Vector3(side * G.Rand(3f, 4.3f), G.Rand(0.4f, 2.6f), PitchState.FarZ);
        float time = G.Rand(0.5f, 0.7f);
        Begin(PitchPhase.OurShot, time);
        Kick(_owner, b.Target, time);
        _to = -1;
        Bus.RaisePitch(PitchPhase.OurShot);
    }

    /// Dla Dev: przestawia lecący strzał na nowy cel albo zamawia akcję naszych z góry ustalonym końcem.
    public void DebugAim(Vector3 to) => _aim = to;
    public void DebugOurs(bool goal) { _turn = 1; _force = goal ? 1 : 0; }
    int _force = -1;

    void OurLand()
    {
        var b = G.B;
        bool goal = !b.HeldFar && Mathf.Abs(b.Target.X) < PitchState.HalfGoal;
        Begin(goal ? PitchPhase.OurGoal : PitchPhase.OurMiss, goal ? 4.2f : 2.4f);
        _from = b.Ball;
        _fly = 0f;
        if (goal && G.S.Phase == GamePhase.Playing)
        {
            b.Scored++;
            G.S.Score += OurGoalPoints;
            _g.Rules.Blame(-SaveCalm, 0);        // trener w dobrym humorze
            Bus.RaiseToast($"GOOOL! Nasi strzelili! +{OurGoalPoints}");
        }
        Bus.RaisePitch(b.Phase);
    }

    void Land()
    {
        var b = G.B;
        var s = G.S;
        bool miss = Mathf.Abs(b.Target.X) > PitchState.HalfGoal;
        bool vape = s.VapeRaise > 0.35f || s.Coughing, busy = vape || s.Fanning;      // kto macha na dym, ten też nie łapie
        float side = b.Target.X - s.KeeperX;
        bool high = b.Target.Y > s.KeeperTop, reach = !high && side >= -s.KeeperLeft && side <= s.KeeperRight;
        if (s.Phase != GamePhase.Playing)
        {
            // Lekcja już się skończyła: piłka dolatuje, ale nic nie zmienia w wyniku.
            Begin(miss || reach ? PitchPhase.Miss : PitchPhase.Goal, 2.6f);
            _from = b.Ball;
            _fly = 0f;
            return;
        }
        if (miss)
        {
            Begin(PitchPhase.Miss, 2.6f);
            Bus.RaiseToast("Obok!");
        }
        else if (reach && !busy)
        {
            b.Saves++;
            b.Hold = s.KeeperJump ? 1.5f : 0.9f;
            Begin(PitchPhase.Saved, b.Hold + 1.3f);
            int points = s.KeeperJump ? 80 : 50;
            s.Score += points;
            _g.Rules.Blame(-SaveCalm, 0);
            Bus.RaiseToast(s.KeeperJump ? $"Co za parada! +{points}" : $"Obrona! +{points}");
        }
        else
        {
            b.Conceded++;
            Begin(PitchPhase.Goal, 3f);
            _g.Rules.Blame(GoalBlame, vape ? Rules.GoalBusy : Rules.GoalIn);
            Bus.RaiseToast(busy ? "Gol. Z zajętymi rękami nie złapiesz." : high && !s.KeeperJump ? "Gol nad rękami. Do takich trzeba skoczyć." : "Gol. Wszyscy patrzą na Ciebie.");
        }
        _from = b.Ball;
        _fly = 0f;
        Bus.RaisePitch(b.Phase);
    }

    /// Piłka wraca do gry daleko od nas, potem znowu spokój. team: do kogo leci, -1 = do kogokolwiek.
    void Return(float dt, int team)
    {
        var b = G.B;
        if (_fly <= 0f)
        {
            _to = team < 0 ? G.Rng.Next(PitchState.Count) : 4 * team + G.Rng.Next(4);
            _goalZ = G.Rand(-22f, -16f);
            Kick(-1, new Vector3(b.Men[_to].Pos.X, PitchState.BallR, Mathf.Min(b.Men[_to].Pos.Z, -9f)), 1.2f);
        }
        _playZ = MeshKit.Damp(_playZ, _goalZ, 1.4f, dt);
        if (!Fly(dt, 2.6f)) return;
        _owner = _to;
        _to = -1;
        _nextPass = 0.8f;
        b.Shooter = -1;
        b.HeldFar = false;
        _turn = _turn == 0 && G.Chance(OurChance) ? 1 : 0;       // nasi nigdy dwa razy z rzędu
        Begin(PitchPhase.Far, G.Rand(FarMin, FarMax));
        Bus.RaisePitch(PitchPhase.Far);
    }

    static readonly string[] WaveLines = { "Czego machasz? I tak nie podam!", "Widzę cię! Nie musisz machać!", "On do nas macha czy odlatuje?" };

    /// Koledzy z pola biorą machanie do siebie. Raz na lekcję, i to dopiero, gdy ktoś macha na serio.
    void HearWave(float dt)
    {
        if (_waved < 0f || !G.S.Fanning) return;
        _waved += dt;
        if (_waved < 0.9f || !G.B.Quiet) return;
        _waved = -1f;
        Bus.RaiseStudentSaid(WaveLines[G.Rng.Next(WaveLines.Length)]);
    }

    // ---------- trener ----------

    void TickCoach(float dt)
    {
        var b = G.B;
        var s = G.S;
        float z = Mathf.Clamp(b.Ball.Z * 0.55f, -14f, -1.5f);
        _coach.Z = Mathf.MoveToward(_coach.Z, z, 1.5f * dt);
        _coach.X = CoachX;
        _coachT += dt;
        var st = s.Teacher;
        if (b.Ours)
        {
            // Nasi pod bramką rywali: trener ogląda tylko to.
            _gaze = MeshKit.Damp(_gaze, 0f, 12f, dt);
            _coachT = 0f;
            _coachFor = G.Rand(CoachMin, CoachMax) * 0.7f;
            PublishCoach(TeacherState.Writing);
            return;
        }
        if (b.Phase != PitchPhase.Far)
        {
            // Patrzy tam, gdzie piłka, czyli na nas. Po strzale wraca do notatek.
            bool over = b.Phase is PitchPhase.Saved or PitchPhase.Goal or PitchPhase.Miss;
            st = b.Eyes > 0.25f ? TeacherState.Scanning : over && b.Eyes < 0.2f ? TeacherState.Writing : TeacherState.Pausing;
            _gaze = MeshKit.Damp(_gaze, 0.75f * b.Eyes, 6f, dt);
            _coachT = 0f;
            _coachFor = G.Rand(CoachMin, CoachMax) * 0.6f;
            PublishCoach(st);
            return;
        }
        switch (st)
        {
            case TeacherState.Pausing when _coachT >= CoachTell:
                _coachT = 0f;
                _coachFor = G.Rand(CoachScanMin, CoachScanMax);
                st = TeacherState.Scanning;
                if (G.Level.ScanLines.Length > 0 && G.Chance(0.45f)) Bus.RaiseTeacherSaid(G.Level.ScanLines[G.Rng.Next(G.Level.ScanLines.Length)]);
                break;
            case TeacherState.Pausing:
                break;
            case TeacherState.Scanning when _coachT >= _coachFor:
                _coachT = 0f;
                _coachFor = G.Rand(CoachMin, CoachMax);
                st = TeacherState.Writing;
                break;
            case TeacherState.Scanning:
                break;
            default:
                st = TeacherState.Writing;
                if (_coachT >= _coachFor && b.Left > 1f) { _coachT = 0f; st = TeacherState.Pausing; }
                break;
        }
        _gaze = MeshKit.Damp(_gaze, st == TeacherState.Scanning ? 1f : 0f, st == TeacherState.Scanning ? 7f : 12f, dt);
        PublishCoach(st);
    }

    void PublishCoach(TeacherState st)
    {
        var s = G.S;
        var was = s.Teacher;
        s.Teacher = st;
        s.Gaze = Mathf.Clamp(_gaze, 0f, 1f);
        if (s.Gaze < 0.01f) s.Gaze = 0f;
        s.TeacherPos = _coach;
        s.TeacherHead = _coach + new Vector3(0f, CoachH, 0f);
        if (was != st) Bus.RaiseTeacher(was, st);
    }

    public void Tick(float dt)
    {
        var b = G.B;
        if (!b.On) return;
        var s = G.S;
        if (s.Phase == GamePhase.Playing)
        {
            TickPhase(dt);
            MoveMen(dt);
            TickCoach(dt);
            HearWave(dt);
            return;
        }
        if (s.Phase == GamePhase.Caught)
        {
            // Trener przybiega pod bramkę i gwiżdże prosto w twarz.
            _caughtT += dt;
            _coach = MeshKit.Damp(_coach, new Vector3(s.KeeperX + 0.15f, 0f, PitchState.KeeperZ - 1.05f), 5f, dt);
            _gaze = 1f;
            PublishCoach(TeacherState.Catching);
            if (b.Ball.Y > PitchState.BallR && dt > 0f)
            {
                b.BallVel.Y -= 9.8f * dt;
                b.Ball.Y = Mathf.Max(PitchState.BallR, b.Ball.Y + b.BallVel.Y * dt);
            }
            if (!_said && _caughtT > 0.7f) { _said = true; Bus.RaiseTeacherSaid(G.S.CaughtLine); }
            return;
        }
        // Menu, wstęp i koniec lekcji: spokojna gra daleko, bez patrzenia.
        if (s.Phase is GamePhase.Intro or GamePhase.Menu or GamePhase.Won or GamePhase.TimeUp)
        {
            if (b.Phase == PitchPhase.Far && b.Time > b.Length - 0.5f) b.Time = 0f;
            TickPhase(dt);
            MoveMen(dt);
            _gaze = 0f;
            PublishCoach(TeacherState.Writing);
        }
    }
}
