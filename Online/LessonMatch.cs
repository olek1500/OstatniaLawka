using Godot;
using System;

namespace OstatniaLawka;

/// Runda multiplayera: lekcja analizy z żywym prowadzącym. Liczy ją tylko gospodarz, klienci dostają migawki i je rysują.
/// Student wysyła gesty swojego PlayerRig, prowadzący pozycję i wzrok. O celu, dymie, kapusiu i wpadkach decyduje gospodarz.
internal sealed partial class LessonMatch
{
    public const int Seats = 4;
    public const float Duration = 360f;      // sekundy do dzwonka
    public const float BoardSeconds = 90f;   // tyle pisania zapełnia tablicę
    public const float Gain = 1f / 15f;          // cel za pełny buch, jak LevelConfig.GainPerPuff
    public const float GoalDone = 0.98f;
    // oddech jak w PlayerRig bez ulepszeń ze sklepiku
    public const float InhaleTime = 2f, MinPuff = 0.06f, HoldLimit = 4.5f, HoldBonus = 0.75f;
    // dym jak w SmokeSystem na pierwszej lekcji: Smoke = tanh(1.4 * (nad ławką + 0.4 * pod ławką))
    const float HalfLife = 3.2f, HalfLifeLow = 3.8f, Decay = 1.25f, FanBoost = 3f;
    public const float CloudSeen = 0.3f, CloudClear = 0.25f;
    public const float Close = 2.3f;         // z tej odległości prowadzący widzi, co dzieje się pod ławką
    public const float Linger = 0.35f;       // dowód żyje jeszcze chwilę, bo prowadzący widzi salę z opóźnieniem sieci
    // prowadzący
    public const float Speed = 2.3f, EyeY = 1.64f, TurnTime = 0.7f, WriteZone = -3.4f, Penalty = 4f, EndTime = 3.6f;
    public static readonly Vector2 Spawn = new(0.4f, -3.7f);
    // gesty studenta (bity) i prowadzącego
    public const byte Raised = 1, Inhaling = 2, Exhaling = 4, Ducked = 8, Fanning = 16, Coughing = 32, Write = 1;

    public enum Phase { Lobby, Playing, Results }
    public enum Pose { Stand, Walk, Write, Turn, Back }     // Turn = odwraca się do sali, Back = wraca do tablicy
    public enum Ending { None, Bell, Passed, Caught }

    // Ławki graczy: 1 = ławka z gry solo, 2 = wolna przy drzwiach, 3 = miejsce kumpla, 4 = przed dwójką.
    static readonly (int Col, int Row)[] Spots = { (0, 3), (2, 3), (1, 3), (2, 2) };
    public const float Rise = 0.42f;
    public float FloorY(float z) => Aula ? Rise * Mathf.Clamp((z + 0.75f) / 1.6f, 0f, 3f) : 0f;
    public Vector3 Desk(int i) => new(Layout.DeskX[Spots[i].Col], Layout.DeskSize.Y + (Aula ? Spots[i].Row * Rise : 0f), Layout.DeskZ[Spots[i].Row]);
    public Vector3 Chair(int i) => Desk(i) + new Vector3(0f, -Layout.DeskSize.Y, Layout.SeatBehindDesk);
    public Vector3 Eye(int i) => Desk(i) - Layout.PlayerDesk + Layout.PlayerEye;

    public sealed class Pupil
    {
        public int Peer;
        // od klienta
        public byte Flags;
        public float Yaw, Pitch;             // stopnie, yaw + w prawo, pitch + w górę
        public float Report;                 // płuca według klienta
        // w migawce
        public float Lung, Goal, Cloud;
        public bool Caught, Done;
        public byte Mark;                    // licznik wypuszczonego dymu (masa x 200, zawija się): z niego reszta rysuje kłęby
        // tylko gospodarz
        public float Peak, Held, Grace, High, Low, Hot, Told, Out;
        public bool Burned;
        public bool Active => Peer != 0 && !Caught && !Done;
        public bool Has(byte flag) => (Flags & flag) != 0;
    }

    public readonly Pupil[] Class = { new(), new(), new(), new() };
    public Phase Stage;
    public float Left, Board;
    // prowadzący: Pos = (x, z), Yaw w radianach (0 = twarzą do tablicy), Pitch + w górę
    public Vector2 Pos = Spawn;
    public float Yaw = Mathf.Pi, Pitch;
    public Pose State;
    public float Turn, Cooldown, CallTime;
    public int LastCall = -1;
    public bool Correct;
    public byte Calls;                       // licznik wskazań, klient po zmianie odgrywa reakcję
    // kapuś AI: 0 nic, 1 zapowiedź, 2 patrzy, 3 donosi
    public int Snitch, Target = -1;
    public float StepT, Seen;
    public byte Said;                        // licznik donosów
    public Ending End;
    public bool TeacherWon;
    public float EndT;
    // wejście prowadzącego (gospodarz)
    public Vector2 InPos = Spawn;
    public float InYaw = Mathf.Pi, InPitch;
    public bool InWrite;
    bool _wrote;
    readonly Random _rng = new();

    public bool Over => End != Ending.None;
    public int Count { get { int n = 0; foreach (var p in Class) if (p.Peer != 0) n++; return n; } }
    public int Need => Rival ? 1 : Coop ? Count : (Count + 1) / 2;
    public int Passed { get { int n = 0; foreach (var p in Class) if (p.Peer != 0 && p.Done) n++; return n; } }

    float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

    public void Start()
    {
        for (int i = 0; i < Seats; i++) Class[i] = new Pupil { Peer = Class[i].Peer };
        Stage = Phase.Playing;
        Left = Duration;
        Board = 0f;
        Pos = InPos = Spawn;
        Yaw = InYaw = Mathf.Pi;
        Pitch = InPitch = 0f;
        InWrite = _wrote = false;
        State = Pose.Stand;
        Turn = Cooldown = CallTime = EndT = 0f;
        LastCall = -1;
        Correct = TeacherWon = false;
        Snitch = 0; Target = -1; Seen = 0f;
        StepT = Rand(7f, 11f);
        End = Ending.None;
        Asked = -1;
        AnswerTime = AskWait = Verdict = 0;
        SpeechStart();
        if (Level==2) { StacksStart(); return; }
        if (Level==Eve) { EveStart(); return; }
        if (Level==3) { FieldStart(); return; }
        JobsStart();
        if (ExamMode) ExamStart(); else ToolsStart();
        SocialStart();
        if (Course!=0) CoursesStart();
        if (Coop) CoopStart();
    }

    // ---------- sala ----------

    // Gdzie prowadzący może stać: przód sali, dwa przejścia, pas przy drzwiach i tył za ostatnim rzędem. (x0, x1, z0, z1)
    static readonly float[][] Floor =
    {
        new[] { -3.5f, 3.6f, -4.4f, -1.95f }, new[] { -1.5f, -1f, -1.95f, 4.65f }, new[] { 1f, 1.5f, -1.95f, 4.65f },
        new[] { 3.4f, 3.65f, -1.95f, 4.65f }, new[] { -3.4f, 3.65f, 4.5f, 4.65f },
    };

    /// Najbliższy dozwolony punkt podłogi. Ta sama funkcja prowadzi klienta i sprawdza go u gospodarza.
    public static Vector2 Walk(Vector2 p)
    {
        var best = p;
        float min = float.MaxValue;
        foreach (var r in Floor)
        {
            var q = new Vector2(Mathf.Clamp(p.X, r[0], r[1]), Mathf.Clamp(p.Y, r[2], r[3]));
            float d = q.DistanceSquaredTo(p);
            if (d < min) { min = d; best = q; }
        }
        // biurko prowadzącego stoi w przedniej strefie
        const float x0 = 1.7f, z0 = -3.95f, z1 = -2.65f;
        if (best.X > x0 && best.Y > z0 && best.Y < z1)
        {
            float side = best.X - x0, front = best.Y - z0, back = z1 - best.Y;
            if (side <= front && side <= back) best.X = x0;
            else if (front <= back) best.Y = z0;
            else best.Y = z1;
        }
        return best;
    }

    public static Vector3 LookDir(float yaw, float pitch) =>
        new(-MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), -MathF.Cos(yaw) * MathF.Cos(pitch));

    public Vector3 Head => new(Pos.X, EyeY + FloorY(Pos.Y), Pos.Y);

    /// O ile metrów promień wzroku mija głowę albo tułów studenta. Schowany pod ławką ma głowę niżej.
    public float Miss(int i, Vector3 from, Vector3 dir)
    {
        var head = Eye(i) + (Class[i].Has(Ducked) ? new Vector3(0.2f, -0.55f, 0.05f) : Vector3.Zero);
        float Off(Vector3 at)
        {
            var v = at - from;
            float t = v.Dot(dir);
            return t <= 0f ? float.MaxValue : (v - dir * t).Length();
        }
        return MathF.Min(Off(head), Off(head + Vector3.Down * 0.35f));
    }

    // ---------- krok gospodarza ----------

    public void Step(float dt)
    {
        if (Stage != Phase.Playing) return;
        CallTime = MathF.Max(0f, CallTime - dt);
        if (Over)
        {
            if (Level==3) FieldAfter(dt);
            EndT -= dt;
            if (EndT <= 0f) Stage = Phase.Results;
            return;
        }
        Left = MathF.Max(0f, Left - dt);
        Cooldown = MathF.Max(0f, Cooldown - dt);
        SpeechStep(dt);
        if (Level==2) { StacksStep(dt); return; }
        if (Level==Eve) { EveStep(dt); return; }
        if (Level==3) { FieldStep(dt); return; }
        if (Coop) CoopStep(dt);
        Lecture(dt);
        JobsStep(dt);
        // Prowadzący nie może zablokować testu, zostawiając ostatnie pytanie na sekundę przed dzwonkiem.
        if (ExamMode)
        {
            XOpen = Math.Max(OpenFor(Board), Math.Min(XCount, 1 + (int)((Duration - Left) / 22f)));
            ExamStep(dt);
        }
        else ToolsStep(dt);
        OralStep(dt);

        int n = 0, passed = 0, active = 0;
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            if (p.Peer == 0) continue;
            n++;
            if (p.Active)
            {
                if (ExamMode) Study(p, i, dt);
                else Breathe(p, i, dt);
            }
            if (p.Done) passed++;
            else if (p.Active && (!ExamMode || !XFail[i])) active++;
        }
        if (n == 0) return;
        if (Course!=0) CoursesStep(dt);
        SocialStep(dt);
        if (!SnitchOn || !ExamMode && SnitchDisabled) { Snitch = 0; Target = -1; Seen = 0; StepT = 3f; }
        else Snitching(dt);

        int need = Need;
        if (Rival && passed>0) Winner=Array.FindIndex(Class,p=>p.Peer!=0 && p.Done);
        if (passed >= need) Finish(Ending.Passed, false);
        else if (passed + active < need) Finish(Ending.Caught, true);
        else if (Left <= 0f) Finish(Ending.Bell, Board >= BoardSeconds);
    }

    void Finish(Ending end, bool teacherWon)
    {
        End = end;
        TeacherWon = teacherWon;
        EndT = EndTime;
        Snitch = 0;
        Target = -1;
    }

    void Lecture(float dt)
    {
        var before = Pos;
        Pos = Pos.MoveToward(Walk(InPos), Speed * 1.5f * dt);   // szybciej niż Speed się nie da, choćby klient twierdził inaczej
        Yaw = InYaw;
        Pitch = Mathf.Clamp(InPitch, -1.3f, 1.3f);
        bool hold = InWrite && !Busy && Board < BoardLimit && Pos.Y < WriteZone + 0.3f;
        bool writing = hold && Pos.Y < -4.1f && MathF.Abs(Mathf.Wrap(Yaw, -Mathf.Pi, Mathf.Pi)) < 0.5f;
        Turn = MathF.Max(0f, Turn - dt);
        if (_wrote && !hold) Turn = TurnTime;
        _wrote = hold;
        if (writing && Trace > Board)
        {
            float delta = MathF.Min(Trace - Board, dt * (Bonus > 0 ? 3.4f : 1.75f));
            Bonus = MathF.Max(0, Bonus - delta * 0.5f);
            Board = MathF.Min(BoardLimit, Board + delta);
            if (BoardLimit - Board < 0.002f) Board = BoardLimit;
        }
        State = writing ? Pose.Write : hold ? Pose.Back : Turn > 0f ? Pose.Turn
            : Pos.DistanceTo(before) > 0.3f * dt ? Pose.Walk : Pose.Stand;
    }

    void Breathe(Pupil p, int i, float dt)
    {
        bool duck = p.Has(Ducked), fan = p.Has(Fanning), cough = p.Has(Coughing), raised = p.Has(Raised);
        bool inhale = p.Has(Inhaling) && raised && !cough, exhale = p.Has(Exhaling) && !cough;
        float before = p.Lung;

        // Płuca rosną najwyżej w tempie wdechu, a opróżnia je klient: wypuszczony dym i tak trafia do chmury.
        p.Grace = inhale ? 0.25f : MathF.Max(0f, p.Grace - dt);
        if (p.Report > p.Lung)
        {
            if (p.Grace > 0f) p.Lung = MathF.Min(p.Report, p.Lung + 1.2f * dt / InhaleTime);
        }
        else p.Lung = p.Report;
        if (before <= 0f && p.Lung > 0f) { p.Peak = p.Held = 0f; p.Burned = false; }
        p.Peak = MathF.Max(p.Peak, p.Lung);
        if (cough && before > 0f) p.Burned = true;
        if (p.Lung > 0f && !inhale && !exhale && !cough) p.Held += dt;

        float gone = before - p.Lung;
        if (gone > 0f)
        {
            float mass = gone * (cough ? 1f : 1f - HoldBonus * MathF.Min(1f, p.Held / HoldLimit));
            if (duck) p.Low += mass; else p.High += mass;
            p.Out += mass;
            p.Mark = (byte)((int)(p.Out * 200f) & 255);
            if (p.Lung <= 0f)
            {
                if (!p.Burned && p.Peak >= MinPuff) p.Goal = MathF.Min(1f, p.Goal + Gain * p.Peak);
                p.Peak = p.Held = 0f;
                p.Burned = false;
            }
        }

        float k = MathF.Log(2f) * Decay * Vent * (fan ? FanBoost : 1f) * dt;
        p.High *= MathF.Exp(-k / HalfLife);
        p.Low *= MathF.Exp(-k / HalfLifeLow);
        p.Cloud = MathF.Tanh(1.4f * (p.High + 0.4f * p.Low));

        // Dowód to tylko to, co widać z miejsca prowadzącego: urządzenie w ręce, wydech, chmura, wachlowanie dymu.
        var eye = Eye(i);
        bool close = new Vector2(eye.X, eye.Z).DistanceTo(Pos) < Close;
        bool seen = raised && (!duck || close) || exhale && before > 0f && !duck || p.Cloud > CloudSeen
            || fan && p.Cloud > 0.12f || duck && close && p.Low > 0.1f;
        p.Hot = seen ? Linger : MathF.Max(0f, p.Hot - dt);
        p.Told = MathF.Max(0f, p.Told - dt);

        if (p.Goal >= GoalDone && p.Lung <= 0f && p.Cloud < CloudClear && p.Hot <= 0f && !raised && !exhale && !cough) p.Done = true;
    }

    /// Wskazanie przez prowadzącego. Liczy się tylko, gdy patrzy na salę, celuje w studenta i ten ma coś na sumieniu.
    public void Accuse(int i)
    {
        // Sam odwrót od tablicy pilnuje klient prowadzącego: jego kamera i tak należy do niego, a opóźnienie sieci nie zjada wtedy wskazań.
        if (Stage != Phase.Playing || Over || Busy || Cooldown > 0f || State is Pose.Write or Pose.Back || (uint)i >= Seats) return;
        var p = Class[i];
        if (!p.Active || Miss(i, Head, LookDir(Yaw, Pitch)) > 0.6f) return;
        // Donos kapusia wystarcza, dopóki student ma jeszcze dym w płucach albo wokół siebie.
        bool told = p.Told > 0f && (p.Lung > 0.02f || p.Has(Raised) || p.High + p.Low > 0.06f);
        LastCall = i;
        Calls++;
        CallTime = 2.5f;
        Correct = p.Hot > 0f || told;
        if (Correct) { p.Caught = true; RewardTip(i); }
        else Cooldown = Penalty;
    }

    // ---------- kapuś ----------

    void Snitching(float dt)
    {
        StepT -= dt;
        var t = Target >= 0 ? Class[Target] : null;
        switch (Snitch)
        {
            case 0:
                if (StepT > 0f) break;
                Target = Pick();
                if (Target < 0) { StepT = 2f; break; }
                Snitch = 1; StepT = 0.5f; Seen = 0f;
                break;
            case 1:
                if (StepT <= 0f) { Snitch = 2; StepT = Rand(1.6f, 2.6f); Seen = 0f; }
                break;
            case 2:
                if (t == null || !t.Active) { Rest(Rand(4f, 7f)); break; }
                if (ExamMode ? XPhone[Target] || XSign[Target] : t.Has(Raised) && !t.Has(Ducked) || t.Cloud > 0.4f) Seen += dt;
                if (Seen >= 0.7f)
                {
                    Snitch = 3; StepT = 2.4f;
                    t.Told = 3f;
                    Said++;
                }
                else if (StepT <= 0f) Rest(Rand(7f, 13f));
                break;
            default:
                if (StepT <= 0f) Rest(12f);
                break;
        }
    }

    /// Im więcej studentów, tym częściej kapuś się ogląda, żeby każdy miał go na karku podobnie często.
    void Rest(float time)
    {
        int n = 0;
        foreach (var p in Class) if (p.Active) n++;
        Snitch = 0;
        Target = -1;
        StepT = time * (n >= 3 ? 0.6f : n == 2 ? 0.8f : 1f);
    }

    int Pick()
    {
        int n = 0, pick = -1;
        for (int i = 0; i < Seats; i++)
            if (Class[i].Active && (!ExamMode || !XFail[i]) && _rng.Next(++n) == 0) pick = i;
        return pick;
    }
}
