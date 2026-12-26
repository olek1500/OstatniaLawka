using Godot;
using System;

namespace OstatniaLawka;

// Wigilia klasowa online: uczniowie siedzą przy stole zamiast części gości i mają jeden termos na wszystkich.
// Kubeczki stają przed różnymi osobami, więc termos krąży po stole. Druga połowa celu to buchy, jak w grze solo.
// Tu są zasady stołu i migawka, opiekun roku (gracz albo AI) jest w EveTutor.cs, a obraz w EveView.cs.
internal sealed partial class LessonMatch
{
    // akcje: podaj termos (value = ławka), poproś o termos, zagadaj opiekuna, wskaż ucznia (value = ławka)
    public const byte ActPass = 90, ActAsk = 91, ActCall = 92, ActPoint = 93;
    public const byte Lifting = 64, Pouring = 128;       // gesty ucznia: termos w górze, leje
    public const float ETime = 200f, EFlow = 0.50f, EOutTime = 10f, EAskTime = 4f, ECallWait = 25f, ECupPatience = 22f;
    const float ECupIn = 0.75f, ECupOut = 0.8f, ETail = 0.4f;
    // liczby dobrane botami dla 1-4 uczniów
    static readonly int[] ECupsFor = { 9, 13, 17, 21 }, EPuffsFor = { 6, 10, 14, 18 }, ELivesFor = { 3, 4, 5, 6 }, ELivesAi = { 2, 3, 3, 4 };

    // Miejsca uczniów: 1 = ławka z gry solo, dalej krzesła gości z PartyPlan.Seats. Do każdego opiekun dojdzie.
    static readonly int[] EGuestSeat = { -1, 8, 3, 4 };
    public static (Vector3 Pos, float Yaw) EChair(int i) => i == 0 ? (new Vector3(Layout.PlayerEye.X, 0f, Layout.PlayerEye.Z), 0f) : PartyPlan.Seats[EGuestSeat[i]];
    /// Przesuwa i obraca wszystko, co PlayerRig i PartyPlan liczą dla ławki z gry solo.
    public static Transform3D ERig(int i)
    {
        var (p, yaw) = EChair(i);
        return new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), p) * new Transform3D(Basis.Identity, new Vector3(-Layout.PlayerEye.X, 0f, -Layout.PlayerEye.Z));
    }
    public static Vector3 EEye(int i) => ERig(i) * Layout.PlayerEye;

    public readonly Cup[][] ECups = { new Cup[PartyState.Slots], new Cup[PartyState.Slots], new Cup[PartyState.Slots], new Cup[PartyState.Slots] };
    public struct Sent { public bool On; public int Who, Seat; public float T; }
    public readonly Sent[] ESent = new Sent[6];          // pełne kubeczki w drodze do gości
    public readonly int[] EGuest = new int[PartyPlan.Guests];     // ile kto już wypił
    public int EHolder, EFrom, EDone, EWant, ELives;
    public float EPassT = 1f, EVape;                     // 0..1 droga termosu po stole, 0..1 wspólne buchy
    public readonly float[] EAsk = new float[Seats], EOut = new float[Seats], ECallCd = new float[Seats], EInvite = new float[Seats], ESpill = new float[Seats];
    public readonly byte[] EServed = new byte[Seats], ELine = new byte[Seats], ESpilled = new byte[Seats], EPuffs = new byte[Seats], EBusts = new byte[Seats];
    readonly float[] _eSay = new float[Seats], _eWantFill = new float[Seats], _eTail = new float[Seats], _eLift = new float[Seats];
    readonly bool[] _eLatch = new bool[Seats], _eCough = new bool[Seats];
    readonly float[][] _eAge = { new float[PartyState.Slots], new float[PartyState.Slots], new float[PartyState.Slots], new float[PartyState.Slots] };
    float _eNext, _ePassLen = 1f, _ePuffs;
    int _eCount;

    /// Ile pełnych buchów trzeba klasie na początku rundy.
    public int EPuffNeed => EPuffsFor[Math.Clamp(Count, 1, Seats) - 1];
    public bool EHas(int i) => EHolder == i && EPassT >= 1f;
    public bool EReady(int i) => ECups[i][0].On && ECups[i][0].T >= 1f;
    public bool EGoal => EDone >= EWant && EVape >= 0.999f;
    /// Goście, których miejsca zajęli gracze (bity).
    public int ETaken
    {
        get { int k = 0; for (int i = 1; i < Seats; i++) if (Class[i].Peer != 0) k |= 1 << EGuestSeat[i]; return k; }
    }
    /// Goście, których kubeczek jest teraz w obiegu (bity).
    public int ELent
    {
        get
        {
            int k = 0;
            foreach (var q in ECups) foreach (var c in q) if (c.On) k |= 1 << c.Who;
            foreach (var c in ESent) if (c.On) k |= 1 << c.Who;
            return k;
        }
    }
    int EWaiting { get { int n = 0; foreach (var q in ECups) foreach (var c in q) if (c.On) n++; return n; } }
    int ESlots(int seat) => _eCount == 1 && seat == 0 ? PartyState.Slots : 2;

    void EveStart()
    {
        Left = ETime;
        _eCount = Count;
        int k = Math.Clamp(_eCount, 1, Seats) - 1;
        EWant = ECupsFor[k];
        _ePuffs = EPuffsFor[k];
        ELives = (Coop ? ELivesAi : ELivesFor)[k];
        EDone = 0;
        EVape = 0f;
        foreach (var q in ECups) Array.Clear(q);
        Array.Clear(ESent); Array.Clear(EGuest); Array.Clear(EAsk); Array.Clear(EOut); Array.Clear(ECallCd); Array.Clear(EInvite);
        Array.Clear(EServed); Array.Clear(ELine); Array.Clear(ESpilled); Array.Clear(EPuffs); Array.Clear(EBusts);
        Array.Clear(_eSay); Array.Clear(_eWantFill); Array.Clear(_eTail); Array.Clear(_eLift); Array.Clear(_eLatch); Array.Clear(_eCough);
        Array.Fill(ESpill, 99f);
        EHolder = EFrom = 0;
        for (int i = Seats - 1; i >= 0; i--) if (Class[i].Peer != 0) EHolder = EFrom = i;
        EPassT = _ePassLen = 1f;
        EveTutorStart();
        // Na start kubeczek przed termosem, a drugi u kogoś innego, żeby od razu było po co go podać.
        PutCup(EHolder);
        PutCup(ENextSeat(EHolder));
        foreach (var q in ECups) for (int j = 0; j < q.Length; j++) q[j].T = 1f;
        _eNext = 4f;
    }

    public void EveFeed(int seat, ClassPad pad)
    {
        // klient niesie poziom w polu, którym w sali idzie ślad kredy
        if ((uint)seat < Seats) _eSay[seat] = Mathf.Clamp(pad.Trace / BoardSeconds, 0f, 1f);
    }

    int ENextSeat(int from)
    {
        for (int n = 1; n < Seats; n++)
        {
            int i = (from + n) % Seats;
            if (Class[i].Peer != 0 && EOut[i] <= 0f) return i;
        }
        return from;
    }

    void EveStep(float dt)
    {
        if (Count != _eCount) SomeoneLeft();
        for (int i = 0; i < Seats; i++)
        {
            EOut[i] = MathF.Max(0f, EOut[i] - dt);
            ECallCd[i] = MathF.Max(0f, ECallCd[i] - dt);
            EInvite[i] = MathF.Max(0f, EInvite[i] - dt);
            ESpill[i] = MathF.Min(99f, ESpill[i] + dt);
        }
        StepThermos(dt);
        for (int i = 0; i < Seats; i++)
            if (Class[i].Peer != 0) { StepPour(i, dt); EveBreath(i, dt); }
        StepCups(dt);
        EveTutorStep(dt);

        if (Over) return;
        if (ELives <= 0) Finish(Ending.Caught, true);
        else if (EGoal && AllClean()) Finish(Ending.Passed, false);
        else if (Left <= 0f) Finish(Ending.Bell, Coop || EWafers >= EQuota);
    }

    /// Jak w grze solo: po zrobieniu celu trzeba jeszcze pozbyć się dymu i odstawić termos.
    bool AllClean()
    {
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            if (p.Peer != 0 && EOut[i] <= 0f && (p.Lung > 0.02f || p.Cloud > CloudClear || p.Has(Raised) || _eLift[i] > 0f)) return false;
        }
        return true;
    }

    /// Kto wyszedł, zabiera ze sobą swoją część reszty celu, a termos wraca do gry.
    void SomeoneLeft()
    {
        int was = _eCount;
        _eCount = Count;
        if (_eCount == 0) return;
        for (int i = 0; i < Seats; i++)
        {
            if (Class[i].Peer != 0) continue;
            Array.Clear(ECups[i]);
            EAsk[i] = EOut[i] = EInvite[i] = _eLift[i] = _eTail[i] = 0f;
        }
        if (_eCount < was)
        {
            float cups = (float)ECupsFor[_eCount - 1] / ECupsFor[was - 1], puffs = (float)EPuffsFor[_eCount - 1] / EPuffsFor[was - 1];
            EWant = EDone + Math.Max(EWaiting, Mathf.CeilToInt((EWant - EDone) * cups));
            // Zrobione buchy zostają zrobione: maleje tylko to, co jeszcze brakuje.
            float left = (1f - EVape) * _ePuffs * puffs, done = EVape * _ePuffs;
            _ePuffs = MathF.Max(0.01f, done + left);
            EVape = done / _ePuffs;
        }
        if (Class[EHolder].Peer == 0) SendThermos(ENextSeat(EHolder));
    }

    // ---------- termos ----------

    void SendThermos(int to)
    {
        if (to == EHolder) return;
        EFrom = EHolder;
        EHolder = to;
        EPassT = 0f;
        _ePassLen = 0.55f + 0.18f * EEye(EFrom).DistanceTo(EEye(to));
        EAsk[to] = 0f;
        _eTail[EFrom] = _eLift[EFrom] = 0f;
    }

    void StepThermos(float dt)
    {
        if (EPassT < 1f) { EPassT = MathF.Min(1f, EPassT + dt / _ePassLen); return; }
        if (_eLift[EHolder] > 0f) return;
        // Prośba bez odpowiedzi spełnia się sama, więc nieobecny kolega nie blokuje stołu.
        for (int i = 0; i < Seats; i++)
        {
            if (EAsk[i] <= 0f) continue;
            EAsk[i] -= dt;
            if (EAsk[i] > 0f) continue;
            EAsk[i] = 0f;
            if (i != EHolder && Class[i].Peer != 0 && EOut[i] <= 0f) { SendThermos(i); return; }
        }
    }

    /// Klient podaje poziom ze swojego ekranu, bo trafienie w kreskę nie może zależeć od pingu. Gospodarz pilnuje tempa lania.
    void StepPour(int i, float dt)
    {
        var p = Class[i];
        ref var cup = ref ECups[i][0];
        bool lift = EHas(i) && EOut[i] <= 0f && p.Has(Lifting) && !p.Has(Raised) && !p.Has(Ducked);
        _eLift[i] = lift ? _eLift[i] + dt : 0f;
        bool want = p.Has(Pouring);
        if (_eLatch[i] && _eSay[i] < 0.5f) _eLatch[i] = false;
        if (!cup.On || _eLatch[i]) { _eTail[i] = 0f; return; }
        bool pour = want && _eLift[i] > 0.2f && cup.T >= 1f;
        if (pour) { _eTail[i] = ETail; _eWantFill[i] = _eSay[i]; }
        else if (_eTail[i] > 0f)
        {
            _eTail[i] -= dt;
            _eWantFill[i] = MathF.Max(_eWantFill[i], _eSay[i]);
        }
        else return;
        cup.Fill = MathF.Max(cup.Fill, MathF.Min(_eWantFill[i], cup.Fill + 1.3f * EFlow * dt));
        if (cup.Fill >= 0.999f)
        {
            cup.Fill = 0f;
            _eTail[i] = 0f;
            _eLatch[i] = true;
            ESpilled[i]++;
            ESpill[i] = 0f;
            EveBlame(i, 0.09f);
        }
        else if (!pour && (_eTail[i] <= 0f || cup.Fill >= _eWantFill[i] - 0.002f && !want))
        {
            _eTail[i] = 0f;
            if (cup.Fill >= PartyState.Low) Serve(i);
        }
    }

    void Serve(int i)
    {
        var q = ECups[i];
        int free = Array.FindIndex(ESent, c => !c.On);
        if (free < 0) free = 0;
        if (ESent[free].On) EGuest[ESent[free].Who]++;
        ESent[free] = new Sent { On = true, Who = q[0].Who, Seat = i };
        if (q[0].Fill is >= PartyState.LineFrom and <= PartyState.LineTo) ELine[i]++;
        for (int j = 1; j < q.Length; j++) { q[j - 1] = q[j]; _eAge[i][j - 1] = _eAge[i][j]; }
        q[^1] = default;
        if (q[0].On) q[0].T = MathF.Min(q[0].T, 0.5f);
        _eLatch[i] = true;
        EServed[i]++;
        EDone++;
    }

    // ---------- kubeczki ----------

    void PutCup(int seat)
    {
        int slot = Array.FindIndex(ECups[seat], c => !c.On);
        if (slot < 0 || slot >= ESlots(seat)) return;
        int busy = ELent | ETaken, talks = ETalkGuest;
        int who = -1, n = 0;
        // Blondyn co trzeci raz, bo on już się nie hamuje.
        if ((busy & 1) == 0 && EGuest[PartyPlan.Blond] * 3 <= EDone + 1 && EDone > 0) who = PartyPlan.Blond;
        else for (int g = 0; g < PartyPlan.Guests; g++)
            if ((busy >> g & 1) == 0 && g != talks && _rng.Next(++n) == 0) who = g;
        if (who < 0) return;
        ECups[seat][slot] = new Cup { On = true, Who = who };
        _eAge[seat][slot] = 0f;
    }

    void StepCups(float dt)
    {
        for (int k = 0; k < ESent.Length; k++)
        {
            ref var o = ref ESent[k];
            if (!o.On || (o.T += dt / ECupOut) < 1f) continue;
            o.On = false;
            EGuest[o.Who]++;
        }
        for (int i = 0; i < Seats; i++)
        {
            var q = ECups[i];
            for (int j = 0; j < q.Length; j++)
            {
                if (!q[j].On) continue;
                q[j].T = MathF.Min(1f, q[j].T + dt / ECupIn);
                // Kubeczek, przy którym nikt nie leje, wraca do gościa i stanie przed kimś innym.
                if (EHolder == i || _eCount == 1 || (_eAge[i][j] += dt) < ECupPatience) { if (EHolder == i) _eAge[i][j] = 0f; continue; }
                for (int r = j + 1; r < q.Length; r++) { q[r - 1] = q[r]; _eAge[i][r - 1] = _eAge[i][r]; }
                q[^1] = default;
                j--;
            }
        }
        if (EDone + EWaiting >= EWant || (_eNext -= dt) > 0f) return;
        int seat = -1, n = 0;
        for (int i = 0; i < Seats; i++)
            if (Class[i].Peer != 0 && EOut[i] <= 0f && !ECups[i][ESlots(i) - 1].On && _rng.Next(++n) == 0) seat = i;
        if (seat < 0) return;
        PutCup(seat);
        _eNext = Rand(3.2f, 5.2f) / (1f + 0.4f * (_eCount - 1));
    }

    // ---------- buchy ----------

    /// Oddech i dym jak Breathe w sali. Cel idzie do wspólnej puli, a dowodem jest tylko to, co widać przy stole.
    void EveBreath(int i, float dt)
    {
        var p = Class[i];
        bool busted = EOut[i] > 0f, duck = p.Has(Ducked), fan = p.Has(Fanning), cough = p.Has(Coughing), raised = p.Has(Raised);
        bool inhale = p.Has(Inhaling) && raised && !cough && _eLift[i] <= 0f, exhale = p.Has(Exhaling) && !cough;
        float before = p.Lung;
        p.Grace = inhale ? 0.25f : MathF.Max(0f, p.Grace - dt);
        if (p.Report <= p.Lung) p.Lung = p.Report;
        else if (p.Grace > 0f && !busted) p.Lung = MathF.Min(p.Report, p.Lung + 1.2f * dt / InhaleTime);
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
                if (!p.Burned && !busted && p.Peak >= MinPuff)
                {
                    EVape = MathF.Min(1f, EVape + p.Peak / _ePuffs);
                    if (p.Peak > 0.5f) EPuffs[i]++;
                }
                p.Peak = p.Held = 0f;
                p.Burned = false;
            }
        }
        float k = MathF.Log(2f) * Decay * (fan ? FanBoost : 1f) * dt;
        p.High *= MathF.Exp(-k / HalfLife);
        p.Low *= MathF.Exp(-k / HalfLifeLow);
        p.Cloud = MathF.Tanh(1.4f * (p.High + 0.4f * p.Low));
        if (cough && !_eCough[i]) EveBlame(i, 0.10f);
        _eCough[i] = cough;

        bool close = Flat(EEye(i), Pos) < Close;
        bool seen = !busted && (_eLift[i] > 0f || ESpill[i] < 1.5f || raised && (!duck || close) || exhale && before > 0f && !duck
            || p.Cloud > CloudSeen || fan && p.Cloud > 0.12f || duck && close && p.Low > 0.1f);
        p.Hot = busted ? 0f : seen ? Linger : MathF.Max(0f, p.Hot - dt);
    }

    /// Wpadka: upomnienie dla całej klasy, a złapany siedzi chwilę z rękami na stole. Termos przejmuje sąsiad.
    void Bust(int i)
    {
        ELives--;
        EBusts[i]++;
        EOut[i] = EOutTime;
        EAsk[i] = EInvite[i] = _eLift[i] = _eTail[i] = 0f;
        ECups[i][0].Fill = 0f;
        _eLatch[i] = true;
        var p = Class[i];
        p.High = p.Low = p.Hot = 0f;
        if (EHolder == i) SendThermos(ENextSeat(i));
    }

    // ---------- akcje ----------

    public void EveAct(int seat, byte code, byte value)
    {
        if (Stage != Phase.Playing || Over) return;
        if (seat == Seats) { if (code == ActPoint && !Coop) EvePoint(value); return; }
        if ((uint)seat >= Seats || Class[seat].Peer == 0 || EOut[seat] > 0f) return;
        if (code == ActPass && value < Seats && value != seat && EHas(seat) && _eLift[seat] <= 0f && Class[value].Peer != 0 && EOut[value] <= 0f) SendThermos(value);
        else if (code == ActAsk && EHolder != seat && EAsk[seat] <= 0f) EAsk[seat] = EAskTime;
        else if (code == ActCall && ECallCd[seat] <= 0f) EveCall(seat);
    }

    // ---------- migawka: 128 ze 160 bajtów ----------

    /// Gesty i płuca innych: opiekun nie dostaje tego, co dzieje się pod stołem, dopóki nie stoi blisko.
    public byte EveFlags(int i, int seat)
    {
        var p = Class[i];
        bool hidden = seat == Seats && p.Has(Ducked) && Flat(EEye(i), Pos) >= Close;
        return hidden ? (byte)(p.Flags & (Ducked | Coughing)) : p.Flags;
    }

    public void EvePack(byte[] b, int at, int seat)
    {
        bool open = Over || Stage == Phase.Results, pupil = (uint)seat < Seats;
        int ask = 0, invite = 0, lift = 0, pour = 0;
        for (int i = 0; i < Seats; i++)
        {
            if (EAsk[i] > 0f && pupil) ask |= 1 << i;
            if (EInvite[i] > 0f) invite |= 1 << i;
            if (_eLift[i] > 0f) lift |= 1 << i;
            if (_eTail[i] >= ETail - 0.01f) pour |= 1 << i;
        }
        b[at] = (byte)(EHolder | EFrom << 2);
        b[at + 1] = U(EPassT, 255f);
        b[at + 2] = (byte)(ask | invite << 4);
        b[at + 3] = (byte)(lift | pour << 4);
        b[at + 4] = (byte)Math.Max(0, ELives); b[at + 5] = (byte)EDone; b[at + 6] = (byte)EWant;
        b[at + 7] = pupil || open ? U(EVape, 255f) : (byte)0;      // ile buchów brakuje, wiedzą tylko uczniowie
        for (int i = 0; i < Seats; i++)
        {
            b[at + 8 + i] = U(EOut[i], 20f);
            b[at + 12 + i] = U(ECups[i][0].Fill, 255f);
            b[at + 16 + i] = U(ESpill[i], 20f);
            for (int j = 0; j < PartyState.Slots; j++)
            {
                var c = ECups[i][j];
                b[at + 20 + 3 * i + j] = c.On ? (byte)(c.Who + 1 | (int)(c.T * 15f) << 4) : (byte)0;
            }
            b[at + 32 + i] = EServed[i]; b[at + 36 + i] = ELine[i]; b[at + 40 + i] = ESpilled[i]; b[at + 44 + i] = EPuffs[i]; b[at + 48 + i] = EBusts[i];
        }
        for (int k = 0; k < ESent.Length; k++)
        {
            var c = ESent[k];
            b[at + 52 + 2 * k] = c.On ? (byte)(c.Who + 1 | c.Seat << 4) : (byte)0;
            b[at + 53 + 2 * k] = U(c.T, 255f);
        }
        for (int g = 0; g < EGuest.Length; g++) b[at + 64 + g] = (byte)EGuest[g];
        b[at + 73] = pupil ? U(ECallCd[seat], 8f) : (byte)0;
        EveTutorPack(b, at + 80, seat);
    }

    public void EveRead(byte[] b, int at)
    {
        EHolder = b[at] & 3; EFrom = b[at] >> 2 & 3;
        EPassT = b[at + 1] / 255f;
        ELives = b[at + 4]; EDone = b[at + 5]; EWant = b[at + 6];
        EVape = b[at + 7] / 255f;
        for (int i = 0; i < Seats; i++)
        {
            EAsk[i] = b[at + 2] >> i & 1;
            EInvite[i] = b[at + 2] >> 4 + i & 1;
            _eLift[i] = b[at + 3] >> i & 1;
            _eTail[i] = (b[at + 3] >> 4 + i & 1) * ETail;
            EOut[i] = b[at + 8 + i] / 20f;
            ESpill[i] = b[at + 16 + i] / 20f;
            for (int j = 0; j < PartyState.Slots; j++)
            {
                int c = b[at + 20 + 3 * i + j], who = (c & 15) - 1;
                ECups[i][j] = who is >= 0 and < PartyPlan.Guests ? new Cup { On = true, Who = who, T = (c >> 4) / 15f } : default;
            }
            ECups[i][0].Fill = b[at + 12 + i] / 255f;
            EServed[i] = b[at + 32 + i]; ELine[i] = b[at + 36 + i]; ESpilled[i] = b[at + 40 + i]; EPuffs[i] = b[at + 44 + i]; EBusts[i] = b[at + 48 + i];
            ECallCd[i] = b[at + 73] / 8f;          // własny licznik; cudzych klient nie zna i nie pokazuje
        }
        for (int k = 0; k < ESent.Length; k++)
        {
            int c = b[at + 52 + 2 * k], who = (c & 15) - 1;
            ESent[k] = who is >= 0 and < PartyPlan.Guests ? new Sent { On = true, Who = who, Seat = c >> 4 & 3, T = b[at + 53 + 2 * k] / 255f } : default;
        }
        for (int g = 0; g < EGuest.Length; g++) EGuest[g] = b[at + 64 + g];
        EveTutorRead(b, at + 80);
    }

    public bool ELifted(int i) => _eLift[i] > 0f;
    public bool EPours(int i) => _eTail[i] >= ETail - 0.01f;

    public string EveResult()
    {
        string why = End switch
        {
            Ending.Caught => "O jedno upomnienie za dużo. Termos zostaje u opiekuna.",
            Ending.Passed => "Wszyscy mają w kubeczkach, a w sali czyste powietrze.",
            _ => Coop ? "Dzwonek. Nie wszyscy dostali swoją herbatę." : TeacherWon ? "Dzwonek. Opiekun podzielił się opłatkiem z całą klasą." : "Dzwonek. Opiekun nie zdążył z opłatkiem.",
        };
        string text = $"{why}\nKubeczki {EDone}/{EWant}   ·   Buchy {Mathf.FloorToInt(EVape * 100f + 0.5f)}%   ·   Zapas upomnień {ELives}"
            + (Coop ? "" : $"   ·   Opłatki {EWafers}/{EQuota}   ·   Pomyłki {EFalse}");
        for (int i = 0; i < Seats; i++)
            if (Class[i].Peer != 0)
                text += $"\nŁawka {i + 1}   ·   nalane {EServed[i]} (do kreski {ELine[i]})   ·   rozlane {ESpilled[i]}   ·   buchy {EPuffs[i]}   ·   wpadki {EBusts[i]}";
        return text;
    }
}
