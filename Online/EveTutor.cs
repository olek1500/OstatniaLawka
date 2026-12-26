using Godot;
using System;

namespace OstatniaLawka;

// Opiekun roku na Wigilii online. Gracz chodzi wokół stołu, dzieli się opłatkiem i rozmawia: wtedy nie widzi stołu.
// AI to obchód z Party (Core/Party.cs), tylko z kilkoma uczniami do pilnowania zamiast jednego.
internal sealed partial class LessonMatch
{
    public const float ETalkTime = 4.5f, EShareTime = 3f, EConduct = 5f, EGuestRest = 14f, EShareRest = 30f, ETurnBack = 0.5f;
    public const float ECarolTime = 9f, ECarolWarn = 2.5f, EFalsePenalty = 5f, ECatchRest = 3f, EInviteTime = 12f;
    const float EReach = 1.25f, ECone = 1.10f, EConeMany = 0.85f;
    static readonly int[] EQuotaFor = { 22, 23, 24, 25 };
    public const int EStudentAt = 20, ECarolAt = 30;     // ETalkTo: 0-8 gość, 20-23 uczeń, 30 dyryguje

    public int EWafers, EQuota, EFalse, ETalkTo = -1;
    public float ETalk, ETurn, ECarol, ECarolIn;         // 0..1 rozmowa, odwrót po rozmowie, kolęda trwa, kolęda zaraz
    public readonly float[] EGuestWait = new float[PartyPlan.Guests], EShareWait = new float[Seats];
    // AI
    const float EHeat = 2.6f;                  // stół patrzy na opiekuna w kilka osób, więc zauważa szybciej niż w grze solo
    public PartyTask ETask;
    public int ESpot, EFocus;
    public float ESight;
    public readonly float[] ESus = new float[Seats], EGaze = new float[Seats];
    public byte ETalkN, ETalkId, ESayN, ESayId;          // licznik i numer: rozmowa z gościem, kwestia opiekuna
    public enum ELines { Scan, Suspect, Share, Visit }
    readonly float[] _eCalm = new float[Seats], _eFull = new float[Seats], _eAlone = new float[PartyPlan.Spots.Length];
    float _eT, _eLen, _eU, _eTo, _ePace, _eSightTo, _eYawTo, _eTalkIn, _eVisitIn;
    int _eLooks, _eWay, _eCarols;
    bool _eFake, _eShared;

    /// Gość, z którym opiekun teraz rozmawia, albo -1: ten nie podaje kubeczka.
    public int ETalkGuest => Coop ? ETask == PartyTask.Chat ? PartyPlan.Spots[ESpot].Guest : -1 : ETalkTo is >= 0 and < PartyPlan.Guests ? ETalkTo : -1;
    static LevelConfig ECfg => Levels.Party;

    // ---------- podłoga ----------

    /// Tu zaczyna opiekun-gracz: po prawej stronie stołu, twarzą do niego.
    public static readonly Vector2 EPost = new(0.6f, 1.8f);
    public const float EPostYaw = 0.5f * Mathf.Pi;

    static readonly float[][] EFloor =
    {
        new[] { -3.6f, 1.7f, -4.4f, -1.15f }, new[] { 0.36f, 2.9f, -2.3f, 3.45f }, new[] { 0.36f, 2.1f, 3.4f, 4.5f },
        new[] { -1.55f, 0.5f, 4.02f, 4.5f }, new[] { -3.6f, -3f, -1.2f, -0.45f }, new[] { -0.62f, 0.4f, -1.2f, -0.42f },
    };

    /// Najbliższe miejsce, w którym opiekun może stanąć: dookoła stołu, bez choinki i zapasowych krzeseł.
    public static Vector2 EWalk(Vector2 p)
    {
        var best = p;
        float min = float.MaxValue;
        foreach (var r in EFloor)
        {
            var q = new Vector2(Mathf.Clamp(p.X, r[0], r[1]), Mathf.Clamp(p.Y, r[2], r[3]));
            float d = q.DistanceSquaredTo(p);
            if (d < min) { min = d; best = q; }
        }
        return best;
    }

    /// Z kim można stąd porozmawiać: gość albo uczeń, na którego opiekun patrzy. Ta sama funkcja podpowiada klientowi.
    public int EPartner(Vector2 at, float yaw)
    {
        if (ECarol > 0f) return ECarolAt;
        int best = -1, taken = ETaken;
        float min = 9f;
        void Try(int id, Vector3 who, float reach)
        {
            float d = Flat(who, at), off = MathF.Abs(Mathf.Wrap(Bearing2(at, who) - yaw, -Mathf.Pi, Mathf.Pi));
            if (d < reach && off < 0.9f && d + off < min) { min = d + off; best = id; }
        }
        foreach (var (_, g) in PartyPlan.Spots)
            if ((taken >> g & 1) == 0 && EGuestWait[g] <= 0f) Try(g, PartyPlan.Seats[g].Pos, EReach);
        for (int i = 0; i < Seats; i++)
            if (Class[i].Peer != 0 && EOut[i] <= 0f && EShareWait[i] <= 0f) Try(EStudentAt + i, EEye(i), 1.35f);
        return best;
    }

    static float Bearing2(Vector2 at, Vector3 to) => MathF.Atan2(-(to.X - at.X), -(to.Z - at.Y));
    static float Toward(float a, float b, float rate, float dt) => MeshKit.Damp(a, a + Mathf.Wrap(b - a, -Mathf.Pi, Mathf.Pi), rate, dt);

    void EveTutorStart()
    {
        EWafers = EFalse = _eCarols = 0;
        EQuota = EQuotaFor[Math.Clamp(_eCount, 1, Seats) - 1];
        ETalkTo = -1;
        ETalk = ETurn = ECarol = ECarolIn = 0f;
        Array.Clear(EGuestWait); Array.Clear(EShareWait); Array.Clear(ESus); Array.Clear(EGaze); Array.Clear(_eCalm); Array.Clear(_eFull); Array.Clear(_eAlone);
        ETask = PartyTask.Look;
        ESpot = 3;
        EFocus = 0;
        ESight = Mathf.Pi;
        Pos = EPost;
        Yaw = InYaw = EPostYaw;
        if (!Coop) return;
        _eU = _eTo = PartyPlan.At(PartyPlan.Spots[ESpot].At);
        _ePace = 0f;
        _eWay = -1;
        _eVisitIn = Rand(26f, 36f);
        _eFake = _eShared = false;
        EvePlace();
        Yaw = ESight = _eYawTo = _eSightTo = Bearing2(Pos, SpotHead);
        ToTalk();
    }

    void EveTutorStep(float dt)
    {
        for (int g = 0; g < EGuestWait.Length; g++) EGuestWait[g] = MathF.Max(0f, EGuestWait[g] - dt);
        for (int i = 0; i < Seats; i++) EShareWait[i] = MathF.Max(0f, EShareWait[i] - dt);
        StepCarol(dt);
        if (Coop) EveAi(dt); else EveHuman(dt);
    }

    /// Im weselej, tym głośniej: po jednej i po dwóch trzecich kubeczków stół zaczyna kolędę.
    void StepCarol(float dt)
    {
        if (ECarol > 0f) { ECarol = MathF.Max(0f, ECarol - dt); return; }
        if (ECarolIn > 0f)
        {
            ECarolIn = MathF.Max(0f, ECarolIn - dt);
            if (ECarolIn > 0f) return;
            if (Coop && !Idle) { ECarolIn = 0.3f; return; }        // AI najpierw kończy to, co zaczął
            ECarol = ECarolTime;
            if (Coop) Do(PartyTask.Carol, ECarolTime);
            return;
        }
        if (_eCarols >= 2 || EDone * 3 < EWant * (_eCarols + 1)) return;
        _eCarols++;
        ECarolIn = ECarolWarn;
    }

    // ---------- opiekun-gracz ----------

    void EveHuman(float dt)
    {
        var before = Pos;
        bool talks = InWrite && ETurn <= 0f && Cooldown <= 0f;
        ETurn = MathF.Max(0f, ETurn - dt);
        bool here = InPos.DistanceTo(Spawn) > 0.01f && InPos != Vector2.Zero;      // zanim przyjdzie pierwszy prawdziwy pakiet
        if (ETalkTo < 0 && here) Pos = Pos.MoveToward(EWalk(InPos), Speed * 1.5f * dt);
        Pitch = Mathf.Clamp(InPitch, -1.3f, 1.3f);
        if (here) Yaw = InYaw;
        int who = ETalkTo;
        if (who < 0 && talks) { who = EPartner(Pos, Yaw); ETalk = 0f; if (who is >= 0 and < PartyPlan.Guests) NextTalk(); }
        bool gone = who == ECarolAt ? ECarol <= 0f : who >= EStudentAt && (Class[who - EStudentAt].Peer == 0 || EOut[who - EStudentAt] > 0f);
        if (who >= 0 && (!talks || gone)) { who = -1; ETurn = ETurnBack; }
        if (who >= 0)
        {
            ETalk += dt / (who == ECarolAt ? EConduct : who >= EStudentAt ? EShareTime : ETalkTime);
            if (ETalk >= 1f)
            {
                if (who == ECarolAt) { EWafers += 2; ECarol = MathF.Min(ECarol, 0.1f); }
                else if (who >= EStudentAt)
                {
                    int i = who - EStudentAt;
                    EWafers += EInvite[i] > 0f ? 2 : 1;             // zaproszenie kusi, a reszta stołu ma wtedy spokój
                    EInvite[i] = 0f;
                    EShareWait[i] = EShareRest;
                }
                else { EWafers++; EGuestWait[who] = EGuestRest; }
                who = -1;
                ETurn = ETurnBack;
            }
        }
        if (who < 0) ETalk = 0f;
        ETalkTo = who;
        for (int k = 0; k < PartyPlan.Spots.Length; k++) if (who == PartyPlan.Spots[k].Guest) ESpot = k;
        if (who is >= EStudentAt and < ECarolAt) EFocus = who - EStudentAt;
        ESight = Yaw;
        State = who >= 0 ? Pose.Write : ETurn > 0f ? Pose.Turn : Pos.DistanceTo(before) > 0.3f * dt ? Pose.Walk : Pose.Stand;
        ETask = State switch { Pose.Write => who == ECarolAt ? PartyTask.Carol : who >= EStudentAt ? PartyTask.Share : PartyTask.Chat, Pose.Turn => PartyTask.Turn, Pose.Walk => PartyTask.Stroll, _ => PartyTask.Look };
    }

    /// O ile metrów wzrok opiekuna mija głowę albo tułów ucznia.
    public static float EMiss(int i, bool duck, Vector3 from, Vector3 dir)
    {
        var rig = ERig(i);
        var head = rig * (Layout.PlayerEye + (duck ? new Vector3(0.2f, -0.55f, 0.05f) : Vector3.Zero));
        float Off(Vector3 at)
        {
            var v = at - from;
            float t = v.Dot(dir);
            return t <= 0f ? float.MaxValue : (v - dir * t).Length();
        }
        return MathF.Min(Off(head), Off(head + Vector3.Down * 0.35f));
    }

    void EvePoint(int i)
    {
        if ((uint)i >= Seats || Cooldown > 0f || ETalkTo >= 0 || ETurn > 0f) return;
        var p = Class[i];
        if (p.Peer == 0 || EOut[i] > 0f || EMiss(i, p.Has(Ducked), Head, LookDir(Yaw, Pitch)) > 0.6f) return;
        EveVerdict(i, p.Hot > 0f);
    }

    void EveVerdict(int i, bool right)
    {
        LastCall = i;
        Calls++;
        CallTime = 2.5f;
        Correct = right;
        Cooldown = right ? ECatchRest : EFalsePenalty;
        if (right) { Bust(i); return; }
        EFalse++;
        EWafers = Math.Max(0, EWafers - 1);
    }

    /// Uczeń zagaduje. AI idzie do niego z opłatkiem, a człowiek widzi zaproszenie warte dwa opłatki.
    void EveCall(int seat)
    {
        if (Coop && !Idle) return;
        for (int i = 0; i < Seats; i++) ECallCd[i] = i == seat ? ECallWait : MathF.Max(ECallCd[i], 8f);
        if (Coop) Visit(seat);
        else { EInvite[seat] = EInviteTime; EShareWait[seat] = 0f; }
    }

    // ---------- opiekun AI ----------

    bool Idle => ETask is PartyTask.Chat or PartyTask.Tell or PartyTask.Turn or PartyTask.Look or PartyTask.Stroll;
    Vector3 SpotHead => PartyPlan.Seats[PartyPlan.Spots[ESpot].Guest].Pos;

    static float EveLane(int seat) => seat switch { 0 => PartyPlan.End, 1 => PartyPlan.At(7) + 0.45f, 2 => PartyPlan.At(0), _ => PartyPlan.At(3) };

    void EvePlace() { var p = PartyPlan.Point(_eU); Pos = new Vector2(p.X, p.Z); }

    void Do(PartyTask t, float length) { ETask = t; _eT = 0f; _eLen = length; }

    void Go(PartyTask t, float u) { _eTo = u; _ePace = 0f; Do(t, 99f); }

    void ToTalk()
    {
        float u = PartyPlan.At(PartyPlan.Spots[ESpot].At);
        if (!Mathf.IsEqualApprox(_eU, u)) { Go(PartyTask.Stroll, u); return; }
        Do(PartyTask.Chat, Rand(ECfg.WriteMin, ECfg.WriteMax));
        _eTalkIn = 0.7f;
    }

    void ELineOut(ELines kind)
    {
        ESayId = (byte)((int)kind << 5 | _rng.Next(32));
        ESayN++;
    }

    void NextTalk() { ETalkId = (byte)_rng.Next(ECfg.Talks.Length); ETalkN++; }

    bool Free(int spot) => (ETaken >> PartyPlan.Spots[spot].Guest & 1) == 0;

    /// Obchód jak w Party.NextSpot, z pominięciem gości, których miejsca zajęli gracze.
    void NextStop()
    {
        int last = PartyPlan.Spots.Length - 1, next = ESpot;
        if (_rng.NextDouble() < 0.75)
            for (int n = 0; n < 2 && next == ESpot; n++)
            {
                for (int i = ESpot + _eWay; i >= 0 && i <= last; i += _eWay) if (Free(i)) { next = i; break; }
                if (next == ESpot) _eWay = -_eWay;
            }
        else for (int i = 0; i <= last; i++) if (i != ESpot && Free(i) && (next == ESpot || _eAlone[i] > _eAlone[next])) next = i;
        _eWay = next > ESpot ? 1 : -1;
        ESpot = next;
        Go(PartyTask.Stroll, PartyPlan.At(PartyPlan.Spots[next].At));
    }

    void Visit(int seat)
    {
        EFocus = seat;
        _eShared = false;
        _eVisitIn = Rand(32f, 46f);
        Go(PartyTask.Visit, EveLane(seat));
        ELineOut(ELines.Visit);
    }

    bool Stride(float speed, float dt)
    {
        _ePace = Mathf.MoveToward(_ePace, speed, 5f * dt);
        float was = _eU;
        _eU = Mathf.MoveToward(_eU, _eTo, _ePace * dt);
        if (!Mathf.IsEqualApprox(was, _eU)) _eYawTo = Bearing2(Pos, PartyPlan.Point(Mathf.MoveToward(_eU, _eTo, 0.18f)));
        EvePlace();
        return Mathf.IsEqualApprox(_eU, _eTo);
    }

    float Sees(int i, float cone) => 1f - Smooth(0.6f * cone, cone, MathF.Abs(Mathf.Wrap(Bearing2(Pos, EEye(i)) - ESight, -Mathf.Pi, Mathf.Pi)));

    /// Na kogo spojrzy: zwykle na tego, kto już mu podpadł albo stoi w dymie, ale nie zawsze.
    int NextFocus(int not)
    {
        int best = -1;
        float top = -1f;
        for (int i = 0; i < Seats; i++)
        {
            if (Class[i].Peer == 0 || EOut[i] > 0f || i == not) continue;
            float v = ESus[i] + 0.6f * Class[i].Cloud + (AloudNow(i) ? 0.6f : 0f) + 0.8f * (float)_rng.NextDouble();
            if (v > top) { top = v; best = i; }
        }
        return best >= 0 ? best : Math.Max(0, not);
    }

    void AheadOr(int seat, float share) => _eSightTo = Mathf.LerpAngle(_eYawTo, Bearing2(Pos, EEye(seat)), share);

    void EveAi(float dt)
    {
        var cfg = ECfg;
        float hot = 0f, look = 0f, cone = _eCount == 1 ? ECone : EConeMany;
        for (int i = 0; i < Seats; i++) if (Class[i].Peer != 0) hot = MathF.Max(hot, ESus[i] + 0.3f * Class[i].Cloud + (AloudNow(i) ? 0.4f : 0f));      // głośna rozmowa skraca pogawędkę z gościem, ale podejrzeń nie budzi
        for (int i = 0; i < _eAlone.Length; i++) _eAlone[i] = ETask == PartyTask.Chat && i == ESpot ? 0f : _eAlone[i] + dt;
        _eT += dt;
        _eVisitIn -= dt;
        var before = Pos;
        switch (ETask)
        {
            case PartyTask.Chat:
                _eYawTo = _eSightTo = Bearing2(Pos, SpotHead);
                if ((_eTalkIn -= dt) <= 0f && _eLen - _eT > 3.6f) { NextTalk(); _eTalkIn = Rand(7f, 10f); }
                _eT += dt * (1f / (1f - 0.4f * Mathf.Clamp(hot, 0f, 1f)) - 1f);       // im bardziej coś czuje, tym częściej patrzy
                if (_eT < _eLen) break;
                if (_eVisitIn <= 0f) { Visit(NextFocus(EFocus)); break; }
                _eFake = _rng.NextDouble() < cfg.FakeChance;
                Do(PartyTask.Tell, cfg.TellTime);
                break;
            case PartyTask.Tell:
                if (_eT < _eLen) break;
                if (_eFake) { _eFake = false; ToTalk(); break; }
                EFocus = NextFocus(-1);
                _eLooks = _eCount == 1 ? 1 : _rng.Next(1, 3);
                Do(PartyTask.Turn, cfg.TurnTime);
                break;
            case PartyTask.Turn:
                _eSightTo = Bearing2(Pos, EEye(EFocus));
                _eYawTo = Mathf.LerpAngle(Bearing2(Pos, SpotHead), _eSightTo, 0.7f);
                look = Smooth(0.3f, 1f, _eT / _eLen);
                if (_eT < _eLen) break;
                Do(PartyTask.Look, Rand(cfg.ScanMin, cfg.ScanMax));
                if (_rng.NextDouble() < 0.45) ELineOut(ESus[EFocus] > 0.45f ? ELines.Suspect : ELines.Scan);
                break;
            case PartyTask.Look:
                _eSightTo = Bearing2(Pos, EEye(EFocus));
                look = 1f;
                if (_eT < _eLen) break;
                if (--_eLooks > 0) { EFocus = NextFocus(EFocus); Do(PartyTask.Look, Rand(1.1f, 1.8f)); }
                else if (_rng.NextDouble() < cfg.WalkChance) NextStop();
                else ToTalk();
                break;
            case PartyTask.Stroll:
                AheadOr(EFocus, Class[EFocus].Cloud > 0.3f ? 0.7f : 0.15f);
                look = 1f;
                if (Stride(cfg.WalkSpeed, dt)) ToTalk();
                break;
            case PartyTask.Visit:
                if (Class[EFocus].Peer == 0 || EOut[EFocus] > 0f) { ToTalk(); break; }
                AheadOr(EFocus, MathF.Abs(_eTo - _eU) < 1f ? 1f : 0.4f);
                look = 1f;
                if (Stride(cfg.WalkSpeed * 1.1f, dt)) Do(PartyTask.Share, 2.6f);
                break;
            case PartyTask.Share:
                _eYawTo = _eSightTo = Bearing2(Pos, EEye(EFocus));
                look = 1f;
                var p = Class[EFocus];
                if (!_eShared && _eT > 0.5f)
                {
                    _eShared = true;
                    ELineOut(ELines.Share);
                    if (p.Hot <= 0f && p.Lung < 0.05f && p.Cloud < 0.2f)
                    {
                        EWafers++;
                        for (int i = 0; i < Seats; i++) ESus[i] = MathF.Max(0f, ESus[i] - 0.15f);
                    }
                }
                if (_eT >= _eLen) NextStop();
                break;
            case PartyTask.Carol:
                _eYawTo = _eSightTo = Bearing2(Pos, new Vector3(-1.85f, 0f, ESpot <= 1 ? 0.6f : -0.4f));
                if (_eT >= _eLen) ToTalk();
                break;
            default:                                    // Mind: pokazuje palcem na złapanego i reszty nie pilnuje
                _eYawTo = _eSightTo = Bearing2(Pos, EEye(EFocus));
                if (_eT >= _eLen) NextStop();
                break;
        }
        ESight = Toward(ESight, _eSightTo, ETask == PartyTask.Chat ? 6f : 9f, dt);
        Yaw = Toward(Yaw, _eYawTo, 7f, dt);
        Pitch = 0f;
        State = ETask switch { PartyTask.Chat or PartyTask.Tell or PartyTask.Carol => Pose.Write, PartyTask.Turn => Pose.Turn, _ => Pos.DistanceTo(before) > 0.3f * dt ? Pose.Walk : Pose.Stand };
        EveSuspect(look, cone, dt);
    }

    /// Podejrzenia jak w Rules.Heat, osobno dla każdego ucznia.
    void EveSuspect(float look, float cone, float dt)
    {
        int caught = -1;
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            if (p.Peer == 0 || EOut[i] > 0f) { ESus[i] = EGaze[i] = _eFull[i] = 0f; continue; }
            float want = look * Sees(i, cone);
            if (i == EFocus && ETask == PartyTask.Share) want = 1f;
            EGaze[i] = MeshKit.Damp(EGaze[i], want, want > EGaze[i] ? 11f : 15f, dt);
            float duck = p.Has(Ducked) ? 1f : 0f;
            float heat = (p.Has(Raised) ? 1.9f * (1f - 0.85f * duck) : 0f) + MathF.Max(0f, p.Cloud - 0.12f) * 1.05f
                + (p.Has(Exhaling) && p.Lung > 0f ? 0.9f * (1f - 0.6f * duck) : 0f) + (p.Has(Fanning) ? 0.10f + 0.25f * p.Cloud : 0f)
                + (_eLift[i] > 0f ? 0.85f : 0f) + (p.Has(Coughing) ? 0.15f : 0f);
            heat *= EGaze[i] * ECfg.SuspicionMul * EHeat;
            if (heat > 0.02f) { ESus[i] += heat * dt; _eCalm[i] = 0f; }
            else if ((_eCalm[i] += dt) > 0.8f) ESus[i] -= (EGaze[i] > 0.1f ? 0.03f : 0.05f) * dt;
            ESus[i] = Mathf.Clamp(ESus[i], 0f, 1f);
            // Wskazuje dopiero po chwili pewności i tylko, gdy dalej widzi dowód.
            _eFull[i] = ESus[i] >= 1f && EGaze[i] > 0.4f && p.Hot > 0f ? _eFull[i] + dt : 0f;
            if (_eFull[i] > 0.2f && Cooldown <= 0f && caught < 0) caught = i;
        }
        if (caught < 0) return;
        for (int i = 0; i < Seats; i++) ESus[i] *= 0.5f;
        ESus[caught] = 0f;
        EFocus = caught;
        Do(PartyTask.Mind, 2.2f);
        EveVerdict(caught, true);
    }

    /// Skok podejrzeń z konkretnej przyczyny, jak Rules.Blame. Człowiek ocenia sam.
    void EveBlame(int i, float amount)
    {
        if (Coop) { ESus[i] = MathF.Min(0.99f, ESus[i] + amount * ECfg.SuspicionMul); _eCalm[i] = 0f; }
    }

    // ---------- migawka ----------

    void EveTutorPack(byte[] b, int at, int seat)
    {
        bool pupil = (uint)seat < Seats;
        b[at] = (byte)Math.Min(255, EWafers); b[at + 1] = (byte)EQuota; b[at + 2] = (byte)Math.Min(255, EFalse);
        b[at + 3] = (byte)(ETalkTo + 1); b[at + 4] = U(ETalk, 255f); b[at + 5] = U(ETurn, 100f);
        b[at + 6] = U(ECarol, 20f); b[at + 7] = U(ECarolIn, 50f);
        b[at + 8] = (byte)ETask; b[at + 9] = (byte)(ESpot | EFocus << 4);
        W(b, at + 10, Mathf.Wrap(ESight, -Mathf.Pi, Mathf.Pi));
        b[at + 12] = ETalkN; b[at + 13] = ETalkId; b[at + 14] = ESayN; b[at + 15] = ESayId;
        // podejrzenia i wzrok zna tylko ten, kogo dotyczą
        b[at + 16] = pupil ? U(ESus[seat], 255f) : (byte)0; b[at + 17] = pupil ? U(EGaze[seat], 255f) : (byte)0;
        if (pupil) return;
        for (int g = 0; g < EGuestWait.Length; g++) b[at + 18 + g] = U(EGuestWait[g], 8f);
        for (int i = 0; i < Seats; i++) b[at + 27 + i] = U(EShareWait[i], 8f);
    }

    void EveTutorRead(byte[] b, int at)
    {
        EWafers = b[at]; EQuota = b[at + 1]; EFalse = b[at + 2];
        int to = b[at + 3] - 1;
        ETalkTo = to is >= 0 and < PartyPlan.Guests or >= EStudentAt and < EStudentAt + Seats or ECarolAt ? to : -1;     // zepsuty pakiet nie może wskazać nieistniejącej osoby
        ETalk = b[at + 4] / 255f; ETurn = b[at + 5] / 100f;
        ECarol = b[at + 6] / 20f; ECarolIn = b[at + 7] / 50f;
        ETask = (PartyTask)Math.Min(b[at + 8], (byte)PartyTask.Rest);
        ESpot = Math.Min(b[at + 9] & 15, PartyPlan.Spots.Length - 1); EFocus = b[at + 9] >> 4 & 3;
        ESight = R(b, at + 10);
        ETalkN = b[at + 12]; ETalkId = b[at + 13]; ESayN = b[at + 14]; ESayId = b[at + 15];
        for (int i = 0; i < Seats; i++) { ESus[i] = b[at + 16] / 255f; EGaze[i] = b[at + 17] / 255f; EShareWait[i] = b[at + 27 + i] / 8f; }
        for (int g = 0; g < EGuestWait.Length; g++) EGuestWait[g] = b[at + 18 + g] / 8f;
    }
}
