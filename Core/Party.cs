using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Czym zajmuje się opiekun roku. Chat, Carol: zajęty ludźmi, nie patrzy. Tell, Turn, Look: kończy rozmowę i rozgląda się.
/// Stroll: przechodzi do następnej osoby. Visit, Share: idzie z opłatkiem do gracza i stoi nad nim. Mind: zajęty zdarzeniem.
public enum PartyTask { Chat, Tell, Turn, Look, Stroll, Visit, Share, Carol, Mind, Catch, Rest }

/// Kubeczek w drodze: pusty do gracza albo pełny do gościa.
public struct Cup
{
    public bool On;
    public int Who;             // czyj
    public float T;             // 0..1 droga
    public float Fill;          // ile nalane
}

/// Stan Wigilii. Zapisuje go tylko Party, a Raise PlayerRig.
public sealed class PartyState
{
    public const int Slots = 3;                  // tyle pustych kubeczków mieści się przed graczem
    public const float Low = 0.66f;              // od tylu kubeczek jest nalany
    public const float LineFrom = 0.78f, LineTo = 0.90f;   // równo do kreski
    public bool On;                              // ta lekcja to Wigilia
    public PartyTask Task;
    public float Time, Length;                   // ile trwa zajęcie i ile potrwa
    public float Yaw, Sight;                     // obrót tułowia i kierunek wzroku: 0 = w stronę tablicy, Pi = do tyłu sali
    public int Spot;                             // przy kim stoi, numer z PartyPlan.Spots
    public Vector3 Target;                       // na co patrzy, gdy zajmuje go zdarzenie
    public int Want, Done;                       // ile kubeczków trzeba nalać i ile już poszło
    public float Vape;                           // 0..1 druga połowa celu: buchy
    public int Perfect, Spilled;                 // nalane równo do kreski i rozlane
    public readonly Cup[] Queue = new Cup[Slots];   // puste przed graczem, 0 = ten, do którego się leje
    public readonly Cup[] Out = new Cup[4];         // pełne, jadą po stole do ludzi
    public float Fill => Queue[0].Fill;
    /// Pusty kubeczek stoi pod termosem.
    public bool Ready => Queue[0].On && Queue[0].T >= 1f;
    public bool Pouring;                         // wódka się leje
    public float SpillAge;                       // sekundy od rozlania
    public readonly float[] Drank = new float[PartyPlan.Guests];   // sekundy od wypicia ostatniego kubeczka
    public readonly int[] Cups = new int[PartyPlan.Guests];        // ile kto już wypił
    public float Raise;                          // (PlayerRig) 0..1 termos uniesiony nad kubeczek
    /// Idzie do gracza albo już nad nim stoi.
    public bool After => Task is PartyTask.Visit or PartyTask.Share;
    /// 0..1 jak bardzo impreza się rozkręciła.
    public float Merry => Want > 0 ? Mathf.Clamp((float)Done / Want, 0f, 1f) : 0f;
}

/// Rozstawienie Wigilii w metrach: stół ze złączonych ławek, goście, droga opiekuna dookoła. Wspólne dla logiki, sali i dźwięku.
public static class PartyPlan
{
    public const float X0 = -3.15f, X1 = -0.55f, Z0 = -0.25f, Z1 = 3.75f, TopY = 0.74f;   // blat: 2 na 8 ławek
    public const int Guests = 9, Sawi = 0;

    /// (gdzie siedzi, obrót w stopniach: 0 = przodem do tablicy, 180 = przodem do gracza)
    public static readonly (Vector3 Pos, float Yaw)[] Seats =
    {
        (new(-3.45f, 0f, 1.25f), -90f), (new(-3.45f, 0f, 0.25f), -90f), (new(-3.45f, 0f, 2.25f), -90f),
        (new(-2.5f, 0f, -0.57f), 180f), (new(-1.2f, 0f, -0.57f), 180f),
        (new(-0.23f, 0f, 0.25f), 90f), (new(-0.23f, 0f, 1.25f), 90f), (new(-0.23f, 0f, 2.25f), 90f), (new(-0.23f, 0f, 3.25f), 90f),
    };

    /// Droga opiekuna dookoła stołu, od okien przez przód sali i prawą stronę aż do ławki gracza. Chodzi tylko po niej.
    public static readonly Vector3[] Lane =
    {
        new(-3.30f, 0f, -0.52f), new(-3.22f, 0f, -1.20f), new(-0.75f, 0f, -1.20f), new(-0.40f, 0f, -0.60f), new(0.42f, 0f, -0.10f),
        new(0.42f, 0f, 0.82f), new(0.42f, 0f, 1.82f), new(0.42f, 0f, 2.80f), new(0.42f, 0f, 3.75f), new(-0.10f, 0f, 4.12f), new(-1.46f, 0f, 4.08f),
    };
    /// Przystanki: (punkt na Lane, z kim rozmawia).
    public static readonly (int At, int Guest)[] Spots = { (0, 3), (3, 4), (5, 5), (6, 6), (7, 7) };

    static readonly float[] Along = MakeAlong();
    static float[] MakeAlong()
    {
        var a = new float[Lane.Length];
        for (int i = 1; i < a.Length; i++) a[i] = a[i - 1] + Lane[i].DistanceTo(Lane[i - 1]);
        return a;
    }
    /// Odległość punktu nr i od początku drogi.
    public static float At(int i) => Along[i];
    public static float End => Along[^1];
    public static Vector3 Point(float u)
    {
        int i = 1;
        while (i < Lane.Length - 1 && u > Along[i]) i++;
        return Lane[i - 1].Lerp(Lane[i], Mathf.Clamp((u - Along[i - 1]) / (Along[i] - Along[i - 1]), 0f, 1f));
    }

    /// Multiplayer: przesuwa dźwięk termosu i kubeczków przed innego gracza. W grze solo zawsze Identity.
    public static Transform3D Place = Transform3D.Identity;
    /// Miejsca pustych kubeczków przed graczem; pierwszy jest pod termosem.
    public static readonly Vector3[] CupAt = { new(-2.27f, TopY, 3.09f), new(-2.10f, TopY, 2.95f), new(-1.94f, TopY, 2.83f) };
    /// Gdzie stoi termos, gdy nikt nie leje.
    public static readonly Vector3 Thermos = new(-2.74f, TopY, 3.20f);
    public const float CupH = 0.115f, CupR = 0.044f;

    /// Kubeczek gościa stoi na stole na wprost niego.
    public static Vector3 GuestCup(int who)
    {
        var (p, yaw) = Seats[who];
        float a = Mathf.DegToRad(yaw);
        var ahead = new Vector3(-Mathf.Sin(a), 0f, -Mathf.Cos(a));
        var side = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));     // jego prawa ręka
        return new Vector3(p.X, TopY, p.Z) + ahead * 0.50f + side * 0.17f;
    }

    /// Kubeczek jedzie po stole z ręki do ręki. t 0..1.
    public static Vector3 Slide(Vector3 from, Vector3 to, float t)
    {
        float k = t * t * (3f - 2f * t);
        var p = from.Lerp(to, k);
        p.Y += 0.05f * Mathf.Sin(k * Mathf.Pi);
        return p;
    }
}

/// Logika Wigilii klasowej, bez obrazu: opiekun krąży wokół stołu i rozmawia z ludźmi, a gracz dolewa z termosu do kubeczków.
/// Pisze w pola prowadzącego (Gaze, Teacher, TeacherPos, TeacherHead), bo Teacher ma tu wolne, tak jak w bibliotece.
public sealed class Party : IModule
{
    const float Pi = Mathf.Pi;
    const float HeadY = 1.68f, Cone = 1.10f, MindCone = 0.7f;      // Cone: połowa pola widzenia w radianach
    const float FlowUp = 0.92f, Flow = 0.50f;                      // od takiego uniesienia termosu leci; część kubeczka na sekundę
    const float CupIn = 0.75f, CupOut = 0.8f;                      // sekundy podania kubeczka
    const float CatchTime = 1.25f, Jolt = 0.16f;
    public const string Id = "oplatek";

    internal static readonly string[] OrderLines = { "Mnie też dolej.", "Podasz herbatkę?", "Jeszcze pół.", "Tej samej herbaty.", "Zimno tu. Dolej.", "Barszczyku z termosu!" };
    internal static readonly string[] ThanksLines = { "Dobra ta herbata.", "Uch. Mocna herbata.", "O, z cytryną.", "Zdrowie roku!", "To na pewno kompot?", "Ciepło mi w uszy." };
    internal static readonly string[] SawiLines = { "Ja nie jestem pijany.", "Kocham was wszystkich.", "Ta choinka się rusza.", "Kto kręci salą?", "Jeszcze jedną i śpiewam." };
    /// Kwestie Sawiego są podpisane, żeby było wiadomo, kto potem leży w szatni.
    public static bool SaysSawi(string text) => Array.IndexOf(SawiLines, text) >= 0;
    internal static readonly string[] ShareLines = { "Zdrowia. I żeby pan zdał.", "Czego panu życzyć? Obecności.", "Spokojnych świąt. Niespokojnej sesji." };

    readonly Game _g;
    float _u, _to, _speed, _gaze, _sightTo, _yawTo, _nextCup, _talkIn, _replyIn, _sayCd, _guestCd, _alarm;
    bool _fake, _shared, _said, _latch, _hintLow;
    string _reply = "";
    int _talk, _line, _order, _cheer, _wish, _way = -1;
    Vector3 _pos;
    readonly float[] _alone = new float[PartyPlan.Spots.Length];   // od ilu sekund przy tym miejscu nie stał

    public Party(Game g) => _g = g;

    static PartyState P => G.P;

    public void Build() => Bus.PhaseChanged += OnPhase;

    public void ResetForLevel(LevelConfig cfg)
    {
        P.On = cfg.Where == Place.Party;
        P.Want = Mode.Cups;
        P.Done = P.Perfect = P.Spilled = 0;
        P.Vape = P.Raise = 0f;
        P.Pouring = false;
        P.SpillAge = 99f;
        Array.Clear(P.Queue);
        Array.Clear(P.Out);
        Array.Clear(P.Cups);
        Array.Fill(P.Drank, 99f);
        P.Queue[0] = new Cup { On = true, Who = 2, T = 1f };
        P.Queue[1] = new Cup { On = true, Who = PartyPlan.Sawi, T = 1f };
        _nextCup = 4f;
        P.Spot = 3;
        _way = -1;
        Array.Clear(_alone);
        _u = _to = PartyPlan.At(PartyPlan.Spots[P.Spot].At);
        _pos = PartyPlan.Point(_u);
        _speed = _gaze = _sayCd = _guestCd = _alarm = _replyIn = 0f;
        _fake = _shared = _said = _latch = _hintLow = false;
        P.Yaw = P.Sight = _yawTo = _sightTo = YawTo(_pos, GuestHead);
        Begin(PartyTask.Chat, P.On ? G.Rand(cfg.WriteMin, cfg.WriteMax) : 1f);
        _talkIn = 1.2f;
        if (P.On) Publish();
    }

    void Begin(PartyTask t, float length)
    {
        P.Task = t;
        P.Time = 0f;
        P.Length = length;
    }

    static Vector3 GuestHead => PartyPlan.Seats[PartyPlan.Spots[P.Spot].Guest].Pos + new Vector3(0f, 1.2f, 0f);

    // ---------- termos i kubeczki ----------

    void TickCups(float dt)
    {
        P.SpillAge += dt;
        for (int i = 0; i < P.Drank.Length; i++) P.Drank[i] += dt;

        // dolewka: leci, dopóki gracz trzyma klawisz
        ref var cup = ref P.Queue[0];
        if (!G.In.Tube) _latch = false;
        P.Pouring = P.Raise > FlowUp && G.In.Tube && !_latch && P.Ready;
        if (P.Pouring)
        {
            cup.Fill += Flow * dt;
            if (cup.Fill >= 1f) Spill(ref cup);
        }
        else if (cup.On && cup.Fill > 0f && P.Raise < FlowUp)
        {
            if (cup.Fill >= PartyState.Low) Serve();
            else if (!_hintLow) { _hintLow = true; Bus.RaiseToast("Niedolane. Dolej do kreski."); }
        }

        for (int i = 0; i < P.Queue.Length; i++) if (P.Queue[i].On) P.Queue[i].T = Mathf.Min(1f, P.Queue[i].T + dt / CupIn);
        for (int i = 0; i < P.Out.Length; i++)
        {
            ref var o = ref P.Out[i];
            if (!o.On) continue;
            o.T += dt / CupOut;
            if (o.T < 1f) continue;
            o.On = false;
            P.Drank[o.Who] = 0f;
            P.Cups[o.Who]++;
            Cheer(o.Who);
        }

        if (P.Done + Waiting >= P.Want) return;                    // reszta ma już dosyć
        _nextCup -= dt;
        if (_nextCup > 0f || Waiting >= PartyState.Slots) return;
        _nextCup = G.Rand(3.2f, 5.2f);
        for (int i = 0; i < P.Queue.Length; i++)
        {
            if (P.Queue[i].On) continue;
            P.Queue[i] = new Cup { On = true, Who = NextGuest() };
            break;
        }
        Bus.RaiseCupPassed(false);
        if (_guestCd > 0f || !G.Chance(0.45f)) return;
        _guestCd = 7f;
        Bus.RaiseStudentSaid(OrderLines[_order++ % OrderLines.Length]);
    }

    static int Waiting
    {
        get
        {
            int n = 0;
            foreach (var c in P.Queue) if (c.On) n++;
            return n;
        }
    }

    /// Kto teraz podaje kubeczek. Sawi co trzeci raz, bo on już się nie hamuje.
    static int NextGuest()
    {
        bool Busy(int who)
        {
            foreach (var c in P.Queue) if (c.On && c.Who == who) return true;
            return who == PartyPlan.Spots[P.Spot].Guest && P.Task == PartyTask.Chat;
        }
        if (!Busy(PartyPlan.Sawi) && P.Cups[PartyPlan.Sawi] * 3 <= P.Done + 1) return PartyPlan.Sawi;
        for (int n = 0; n < 12; n++)
        {
            int who = 1 + G.Rng.Next(PartyPlan.Guests - 1);
            if (!Busy(who)) return who;
        }
        return PartyPlan.Sawi;
    }

    void Serve()
    {
        var c = P.Queue[0];
        for (int i = 0; i < P.Out.Length; i++) if (!P.Out[i].On) { P.Out[i] = c with { T = 0f }; break; }
        for (int i = 1; i < P.Queue.Length; i++) P.Queue[i - 1] = P.Queue[i];
        P.Queue[^1] = default;
        if (P.Queue[0].On) P.Queue[0].T = Mathf.Min(P.Queue[0].T, 0.5f);      // następny dopiero się dosuwa
        P.Done++;
        bool line = c.Fill is >= PartyState.LineFrom and <= PartyState.LineTo;
        if (line) P.Perfect++;
        G.S.Score += line ? 45 : 30;
        Bus.RaiseCupPassed(true);
        Bus.RaiseToast(P.Done == P.Want && P.Vape < 1f ? "Wszyscy mają. Został jeszcze vape." : line ? "Równo do kreski! +45" : "Podane. +30");
        _g.Rules.PartyGoal();
    }

    void Spill(ref Cup cup)
    {
        cup.Fill = 0f;
        _latch = true;
        P.Pouring = false;
        P.Spilled++;
        P.SpillAge = 0f;
        Bus.RaiseCupSpilled();
        Bus.RaiseToast("Rozlane! Puszczaj przy kresce.");
        _g.Rules.Blame(0.09f, Rules.SpillSeen);
    }

    void Cheer(int who)
    {
        if (_guestCd > 0f) return;
        bool sawi = who == PartyPlan.Sawi && P.Cups[who] >= 2;
        if (!sawi && !G.Chance(0.5f)) return;
        _guestCd = 5f;
        Bus.RaiseStudentSaid(sawi ? SawiLines[(P.Cups[who] - 2) % SawiLines.Length] : ThanksLines[_cheer++ % ThanksLines.Length]);
    }

    // ---------- chodzenie i wzrok ----------

    /// Krok po drodze wokół stołu. true = na miejscu.
    bool Walk(float speed, float dt)
    {
        _speed = Mathf.MoveToward(_speed, speed, 5f * dt);
        float before = _u;
        _u = Mathf.MoveToward(_u, _to, _speed * dt);
        var next = PartyPlan.Point(_u);
        if (!Mathf.IsEqualApprox(before, _u)) _yawTo = YawTo(_pos, PartyPlan.Point(Mathf.MoveToward(_u, _to, 0.18f)));
        _pos = next;
        return Mathf.IsEqualApprox(_u, _to);
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z));
    static float Turn(float a, float b, float rate, float dt) => MeshKit.Damp(a, a + Mathf.Wrap(b - a, -Pi, Pi), rate, dt);
    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// Ile gracza widzi: kąt od osi wzroku.
    float Sees(float cone)
    {
        float off = Mathf.Abs(Mathf.Wrap(YawTo(_pos, Layout.PlayerEye) - P.Sight, -Pi, Pi));
        return 1f - Smooth(0.6f * cone, cone, off);
    }

    // ---------- zajęcia ----------

    /// Obchód: zwykle do sąsiada dalej w tę samą stronę, czasem do kogoś, przy kim nie był najdłużej.
    void NextSpot()
    {
        int last = PartyPlan.Spots.Length - 1, next = P.Spot;
        if (P.Spot + _way < 0 || P.Spot + _way > last) _way = -_way;
        if (G.Chance(0.75f)) next += _way;
        else for (int i = 0; i <= last; i++) if (i != P.Spot && (next == P.Spot || _alone[i] > _alone[next])) next = i;
        _way = next > P.Spot ? 1 : -1;
        P.Spot = next;
        GoTo(PartyTask.Stroll, PartyPlan.At(PartyPlan.Spots[next].At));
    }

    void GoTo(PartyTask t, float u)
    {
        _to = u;
        _speed = 0f;
        Begin(t, 99f);
    }

    /// Wraca do rozmowy: stoi przy kimś albo dopiero do niego idzie.
    void ToChat()
    {
        float spot = PartyPlan.At(PartyPlan.Spots[P.Spot].At);
        if (!Mathf.IsEqualApprox(_u, spot)) { GoTo(PartyTask.Stroll, spot); return; }
        Begin(PartyTask.Chat, G.Rand(G.Level.WriteMin, G.Level.WriteMax));
        _talkIn = 0.7f;
        _replyIn = 0f;
    }

    void Say(string[] lines)
    {
        if (_sayCd > 0f || lines.Length == 0) return;
        _sayCd = 3f;
        Bus.RaiseTeacherSaid(lines[_line++ % lines.Length]);
    }

    /// Rozmowa: ktoś zagaduje, opiekun odpowiada. Co jakiś czas słychać kawałek.
    void TickTalk(float dt)
    {
        if (_replyIn > 0f)
        {
            _replyIn -= dt;
            if (_replyIn <= 0f) { Bus.RaiseTeacherSaid(_reply); _talkIn = G.Rand(5f, 8f); }
            return;
        }
        _talkIn -= dt;
        if (_talkIn > 0f || P.Length - P.Time < 3.6f || G.Level.Talks.Length == 0) return;
        var (ask, reply) = G.Level.Talks[_talk++ % G.Level.Talks.Length];
        _reply = reply;
        _replyIn = Mathf.Max(2.1f, Voices.Length(Voices.Student(ask)) + 0.35f);
        _guestCd = Mathf.Max(_guestCd, 5f);
        Bus.RaiseStudentSaid(ask);
    }

    void TickTask(float dt)
    {
        var s = G.S;
        var cfg = G.Level;
        float want = 0f;
        P.Time += dt;
        for (int i = 0; i < _alone.Length; i++) _alone[i] = P.Task == PartyTask.Chat && i == P.Spot ? 0f : _alone[i] + dt;
        _sayCd = Mathf.Max(0f, _sayCd - dt);
        _guestCd = Mathf.Max(0f, _guestCd - dt);
        switch (P.Task)
        {
            case PartyTask.Chat:
                _yawTo = _sightTo = YawTo(_pos, GuestHead);
                TickTalk(dt);
                float hurry = 1f - 0.4f * Mathf.Clamp(s.Smell + s.Suspicion, 0f, 1f);
                P.Time += dt * (1f / hurry - 1f);          // jak na innych lekcjach: im bardziej coś czuje, tym częściej patrzy
                if (P.Time < P.Length) break;
                _fake = G.Chance(cfg.FakeChance);
                Begin(PartyTask.Tell, cfg.TellTime);
                break;
            case PartyTask.Tell:
                if (P.Time < P.Length) break;
                if (_fake) { _fake = false; ToChat(); break; }
                Begin(PartyTask.Turn, cfg.TurnTime);
                break;
            case PartyTask.Turn:
                _sightTo = YawTo(_pos, Layout.PlayerEye);
                _yawTo = Mathf.LerpAngle(YawTo(_pos, GuestHead), _sightTo, 0.7f);
                want = Sees(Cone) * Smooth(0.3f, 1f, P.Time / P.Length);
                if (P.Time < P.Length) break;
                Begin(PartyTask.Look, G.Rand(cfg.ScanMin, cfg.ScanMax));
                if (G.Chance(0.45f)) Say(s.Suspicion > 0.45f && cfg.SuspectLines.Length > 0 ? cfg.SuspectLines : cfg.ScanLines);
                break;
            case PartyTask.Look:
                _sightTo = YawTo(_pos, Layout.PlayerEye);
                want = Sees(Cone);
                if (P.Time < P.Length) break;
                if (G.Chance(cfg.WalkChance)) NextSpot(); else ToChat();
                break;
            case PartyTask.Stroll:
                Ahead(0.15f);
                want = Sees(Cone);
                if (Walk(cfg.WalkSpeed, dt)) ToChat();
                break;
            case PartyTask.Visit:
                Ahead(_u > PartyPlan.At(7) ? 1f : 0.4f);
                want = Mathf.Max(Sees(Cone), _u > PartyPlan.At(8) ? 1f : 0f);
                if (!Walk(cfg.WalkSpeed * 1.1f, dt)) break;
                Begin(PartyTask.Share, 2.6f);
                _shared = false;
                break;
            case PartyTask.Share:
                _yawTo = _sightTo = YawTo(_pos, Layout.PlayerEye);
                want = 1f;
                if (!_shared && P.Time > 0.5f)
                {
                    _shared = true;
                    bool clean = s.VapeRaise < 0.1f && P.Raise < 0.1f && s.Lung < 0.05f && s.Smoke < 0.2f;
                    Bus.RaiseTeacherSaid(ShareLines[_wish++ % ShareLines.Length]);
                    if (clean) { _g.Rules.Blame(-0.15f, 0); s.Score += 30; Bus.RaiseToast("Opłatek na zgodę. +30"); }
                }
                if (P.Time < P.Length) break;
                NextSpot();                                // obchód idzie dalej, zamiast zaczynać się od nowa przy ławce gracza
                break;
            case PartyTask.Carol:
                _yawTo = _sightTo = YawTo(_pos, new Vector3(-1.85f, 0f, P.Spot <= 1 ? 0.6f : -0.4f));   // dyryguje z zamkniętymi oczami
                if (P.Time >= P.Length) ToChat();
                break;
            case PartyTask.Mind:
                _yawTo = _sightTo = YawTo(_pos, P.Target);
                want = Sees(MindCone);
                if (P.Time >= P.Length) ToChat();
                break;
        }
        P.Sight = Turn(P.Sight, _sightTo, P.Task == PartyTask.Chat ? 6f : 9f, dt);
        P.Yaw = Turn(P.Yaw, _yawTo, 7f, dt);
        _gaze = MeshKit.Damp(_gaze, want, want > _gaze ? 11f : 15f, dt);
    }

    /// Wzrok w marszu: przed siebie, a z wagą player także na gracza. Chmura przyciąga wzrok, jeśli idzie w jej stronę.
    void Ahead(float player)
    {
        float me = YawTo(_pos, Layout.PlayerEye);
        bool lured = G.S.Smoke > 0.3f && Mathf.Abs(Mathf.Wrap(me - _yawTo, -Pi, Pi)) < 1.3f;
        _sightTo = Mathf.LerpAngle(_yawTo, me, lured ? 1f : player);
    }

    // ---------- zdarzenia losowe ----------

    /// Można mu przerwać: nie idzie właśnie z opłatkiem do gracza.
    public bool Interruptible => G.S.Phase == GamePhase.Playing && P.Task is PartyTask.Chat or PartyTask.Tell or PartyTask.Turn or PartyTask.Look or PartyTask.Stroll;

    public void Focus(Vector3 point, float seconds, string? line)
    {
        if (!Interruptible && P.Task != PartyTask.Mind) return;
        P.Target = point;
        Begin(PartyTask.Mind, seconds);
        if (line != null) Bus.RaiseTeacherSaid(line);
    }

    public void MoveFocus(Vector3 point) { if (P.Task == PartyTask.Mind) P.Target = point; }

    public void EndFocus() { if (P.Task is PartyTask.Mind or PartyTask.Carol or PartyTask.Visit or PartyTask.Share && G.S.Phase == GamePhase.Playing) ToChat(); }

    /// Idzie z opłatkiem do gracza.
    public void Visit() { if (Interruptible) GoTo(PartyTask.Visit, PartyPlan.End); }

    /// Wszyscy śpiewają, on dyryguje.
    public void Carol(float seconds) { if (Interruptible) Begin(PartyTask.Carol, seconds); }

    public void DebugForce(PartyTask t, int spot = -1)
    {
        if (spot >= 0) { P.Spot = spot; _u = _to = PartyPlan.At(PartyPlan.Spots[spot].At); _pos = PartyPlan.Point(_u); }
        if (t == PartyTask.Share) { _u = _to = PartyPlan.End; _pos = PartyPlan.Point(_u); _shared = false; }
        if (t == PartyTask.Visit) Visit(); else Begin(t, 60f);
    }

    /// Dla testów i zrzutów: tyle kubeczków już poszło.
    public void DebugCups(int done)
    {
        P.Done = Mathf.Min(done, P.Want);
        for (int i = 0; i < done; i++) P.Cups[i % 3 == 0 ? PartyPlan.Sawi : 1 + i % (PartyPlan.Guests - 1)]++;
        _g.Rules.PartyGoal();
    }

    // ---------- pętla ----------

    void OnPhase(GamePhase from, GamePhase to)
    {
        if (!P.On) return;
        if (to == GamePhase.Caught)
        {
            _to = PartyPlan.End;
            _alarm = (Mathf.Abs(_to - _u) + 1f) / (CatchTime - Jolt);
            _said = false;
            Begin(PartyTask.Catch, 99f);
        }
        else if (to is GamePhase.Won or GamePhase.TimeUp) Begin(PartyTask.Rest, 99f);
    }

    public void Tick(float dt)
    {
        if (!P.On || dt <= 0f) return;
        switch (G.S.Phase)
        {
            case GamePhase.Playing:
                TickCups(dt);
                TickTask(dt);
                break;
            case GamePhase.Caught:
                P.Pouring = false;
                TickCatch(dt);
                break;
            default:
                P.Pouring = false;
                P.Time += dt;
                _gaze = 0f;
                P.Sight = Turn(P.Sight, _sightTo, 5f, dt);
                P.Yaw = Turn(P.Yaw, _yawTo, 5f, dt);
                break;
        }
        Publish();
    }

    void TickCatch(float dt)
    {
        P.Time += dt;
        bool there = P.Time > Jolt && Walk(_alarm, dt);
        if (P.Time > Jolt) _speed = _alarm;
        _sightTo = YawTo(_pos, Layout.PlayerEye);
        if (there) _yawTo = _sightTo;
        P.Sight = Turn(P.Sight, _sightTo, 16f, dt);
        P.Yaw = Turn(P.Yaw, _yawTo, 14f, dt);
        _gaze = 1f;
        if (_said || P.Time < CatchTime + 0.3f) return;
        _said = true;
        Bus.RaiseTeacherSaid(G.S.CaughtLine);
    }

    void Publish()
    {
        var s = G.S;
        var was = s.Teacher;
        s.Teacher = P.Task switch
        {
            PartyTask.Tell => TeacherState.Pausing,
            PartyTask.Turn => TeacherState.Turning,
            PartyTask.Look => TeacherState.Scanning,
            PartyTask.Stroll => TeacherState.Walking,
            PartyTask.Visit or PartyTask.Share => TeacherState.Investigating,
            PartyTask.Mind or PartyTask.Carol => TeacherState.Distracted,
            PartyTask.Catch => TeacherState.Catching,
            PartyTask.Rest => TeacherState.TurningBack,
            _ => TeacherState.Writing,
        };
        s.Gaze = _gaze < 0.01f ? 0f : Mathf.Clamp(_gaze, 0f, 1f);
        s.TeacherPos = _pos;
        s.TeacherHead = _pos + new Vector3(0f, HeadY, 0f);
        if (was != s.Teacher) Bus.RaiseTeacher(was, s.Teacher);
    }
}
