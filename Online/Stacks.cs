using Godot;
using System;
using System.Collections.Generic;
using S = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

// Czytelnia online: bibliotekarka (człowiek) stempluje karty i poluje na słuch, czytelnicy palą po cichu,
// odciągają ją rzucanymi książkami i razem zbierają wspólny cel. Zasady hałasu, dymu i rzutu są z gry solo.
internal sealed partial class LessonMatch
{
    public const byte ActThrow = 90, ActPick = 91, ActCatch = 92;
    // Liczby dobrane symulacją botów dla 1, 2 i 4 czytelników: runda trwa zwykle 2-5 minut i rozstrzyga ją umiejętność, nie skład.
    public const float SGain = 1f / 15f, TeamShare = 0.75f, CardNeed = 60f, CatchReach = 3.2f, PickReach = 1.3f, OutTime = 14f, Recycle = 35f, FalseAlarm = 6f, CatchRest = 3f;
    public const int LivesEach = 2;
    public const int Books = LibraryState.MaxBooks;
    static readonly (int Col, int Row)[] SSpots = { (0, 3), (1, 3), (0, 2), (1, 2) };
    public static readonly Vector2 Post = new(LibraryPlan.Post.X, LibraryPlan.Post.Z);

    public static Vector3 SDesk(int i) => new(Layout.DeskX[SSpots[i].Col], Layout.PlayerDesk.Y, Layout.DeskZ[SSpots[i].Row]);
    public static Vector3 SChair(int i) => new(SDesk(i).X, 0f, SDesk(i).Z + Layout.SeatBehindDesk);
    public static Vector3 SEye(int i) => SDesk(i) - Layout.PlayerDesk + Layout.PlayerEye;
    public static float Flat(Vector3 a, Vector2 b) => new Vector2(a.X, a.Z).DistanceTo(b);
    /// Kierunek wzroku studenta z pada: yaw + w prawo, pitch + w górę (stopnie).
    public static Vector3 PupilDir(float yaw, float pitch)
    {
        float y = Mathf.DegToRad(yaw), p = Mathf.DegToRad(pitch);
        return new(MathF.Sin(y) * MathF.Cos(p), MathF.Sin(p), -MathF.Cos(y) * MathF.Cos(p));
    }

    /// Czy bibliotekarka nie może tu stanąć: ściany, regały, lada, ławki z krzesłami.
    public static bool Solid(Vector2 p)
    {
        if (MathF.Abs(p.X) > 3.7f || MathF.Abs(p.Y) > 4.7f) return true;
        foreach (var k in LibraryPlan.Blocks)
            if (p.X > k.Min.X - 0.22f && p.X < k.Max.X + 0.22f && p.Y > k.Min.Z - 0.22f && p.Y < k.Max.Z + 0.22f + (k.Min.Y > 0f ? 0.6f : 0f)) return true;
        return false;
    }

    /// Boss = gdzie stała bibliotekarka w chwili rzutu (książka może w nią trafić, jak w grze solo).
    /// Stage: 0 na regaliku, 1 leci albo leży, 2 zebrana (wraca na regalik po Recycle).
    public struct SBook { public byte Seq, Stage; public Vector3 From, Vel; public Vector2 Boss; public float T; public BookFlight Flight; public int By; }

    public readonly SBook[] Shelf = new SBook[Books];
    public readonly float[] SNoise = new float[Seats], SOut = new float[Seats];
    public readonly byte[] SPuffs = new byte[Seats], SThrows = new byte[Seats], SBusts = new byte[Seats];
    public int Lives, Carried, False;
    public float Cards, Team, SCool, PickT, PointT;
    public Vector3 STarget;
    bool _sWant;

    public bool Lying(int k) => Shelf[k].Stage == 1 && Shelf[k].T >= Shelf[k].Flight.Time;
    public int Mess { get { int n = 0; for (int k = 0; k < Books; k++) if (Lying(k)) n++; return n; } }
    public int OnRack { get { int n = 0; foreach (var b in Shelf) if (b.Stage == 0) n++; return n; } }

    public void StacksStart()
    {
        Array.Clear(Shelf); Array.Clear(SNoise); Array.Clear(SOut); Array.Clear(SPuffs); Array.Clear(SThrows); Array.Clear(SBusts);
        Lives = Count * LivesEach;
        Carried = False = 0;
        Cards = Team = SCool = PickT = PointT = 0f;
        Pos = InPos = Post;
        _sWant = false;
    }

    public void StacksFeed(int seat, ClassPad pad)
    {
        if (seat == Seats) _sWant = (pad.Flags & Write) != 0;
    }

    public void StacksStep(float dt)
    {
        var before = Pos;
        Pos = Pos.MoveToward(InPos, Speed * 1.5f * dt);
        SCool = MathF.Max(0f, SCool - dt);
        PickT = MathF.Max(0f, PickT - dt);
        PointT = MathF.Max(0f, PointT - dt);

        for (int k = 0; k < Books; k++)
        {
            ref var b = ref Shelf[k];
            float was = b.T;
            b.T += dt;
            if (b.Stage == 2 && b.T > Recycle) b.Stage = 0;
            if (b.Stage == 1 && was < b.Flight.Time && b.T >= b.Flight.Time) Landed(b);
        }

        // Stempluje tylko za ladą i tylko gdy na podłodze nie leży żadna książka: po to się nimi rzuca.
        bool stamp = _sWant && Pos.DistanceTo(Post) < 0.6f && Mess == 0 && PickT <= 0f;
        if (stamp) { Cards = MathF.Min(CardNeed, Cards + dt); Carried = 0; }
        State = stamp ? Pose.Write : Pos.DistanceTo(before) > 0.3f * dt ? Pose.Walk : Pose.Stand;

        int n = 0;
        float sum = 0f;
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            if (p.Peer == 0) continue;
            n++;
            StacksBreath(p, i, dt);
            sum += p.Goal;
        }
        if (n == 0) return;
        Team = MathF.Min(1f, sum / (n * TeamShare));
        if (Lives <= 0) Finish(Ending.Caught, true);
        else if (Team >= 1f) Finish(Ending.Passed, false);
        else if (Left <= 0f) { if (Cards >= CardNeed) Finish(Ending.Caught, true); else Finish(Ending.Passed, false); }
    }

    void Landed(in SBook b)
    {
        // Jak solo: książka za blisko własnej ławki zdradza, skąd leciała. Trafiona bibliotekarka wie to tym bardziej.
        if (Flat(b.Flight.Rest, new Vector2(SDesk(b.By).X, SDesk(b.By).Z)) < Library.CloseBy) SNoise[b.By] = 1f;
        if (b.Flight.Kind == BookHit.Boss || Flat(b.Flight.Rest, Pos) < 0.8f) { Class[b.By].Hot = 3f; SNoise[b.By] = 1f; }
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    Vector3 SHead => new(Pos.X, EyeY, Pos.Y);

    /// Oddech i dym jak Breathe, hałas jak Library.TickNoise. Cel idzie do wspólnej puli.
    void StacksBreath(Pupil p, int i, float dt)
    {
        bool busted = SOut[i] > 0f;
        SOut[i] = MathF.Max(0f, SOut[i] - dt);
        bool duck = p.Has(Ducked), fan = p.Has(Fanning), cough = p.Has(Coughing), raised = p.Has(Raised);
        bool inhale = p.Has(Inhaling) && raised && !cough, exhale = p.Has(Exhaling) && !cough;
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
                    p.Goal = MathF.Min(1f, p.Goal + SGain * p.Peak);
                    if (p.Peak > 0.5f && SPuffs[i] < 255) SPuffs[i]++;
                }
                p.Peak = p.Held = 0f;
                p.Burned = false;
            }
        }
        float k = MathF.Log(2f) * Decay * (fan ? FanBoost : 1f) * dt;
        p.High *= MathF.Exp(-k / HalfLife);
        p.Low *= MathF.Exp(-k / HalfLifeLow);
        p.Cloud = MathF.Tanh(1.4f * (p.High + 0.4f * p.Low));

        float rate = (inhale ? 0.03f + Smooth(LibraryState.BubblesFrom, 1f, p.Lung) : 0f) + (exhale ? 0.04f : 0f) + (fan ? 0.10f : 0f) + (cough ? 1.2f : 0f)
            + (AloudNow(i) ? 0.2f + 0.8f * MathF.Max(0f, Talk[i] - Speech.Aloud) : 0f);      // rozmowa na głos; szept nie robi hałasu
        SNoise[i] = Math.Clamp(SNoise[i] + (rate > 0.03f ? rate : -0.07f) * dt, 0f, 1f);

        // Dowód to tylko to, co bibliotekarka może zobaczyć: regały zasłaniają, pod blat widać dopiero z bliska.
        var eye = SEye(i);
        bool close = Flat(eye, Pos) < Close;
        bool seen = !LibraryPlan.Hidden(SHead, eye) && (raised && (!duck || close) || exhale && before > 0f && !duck || p.Cloud > CloudSeen
            || fan && p.Cloud > 0.12f || duck && close && p.Low > 0.1f);
        p.Hot = MathF.Max(seen ? Linger : 0f, p.Hot - dt);
    }

    public void StacksAct(int seat, byte code, byte value)
    {
        if (Stage != Phase.Playing || Over) return;
        if (code == ActThrow && (uint)seat < Seats && Class[seat].Peer != 0 && SOut[seat] <= 0f)
        {
            int k = Array.FindIndex(Shelf, b => b.Stage == 0);
            if (k < 0) return;
            var p = Class[seat];
            Vector3 f = PupilDir(p.Yaw, p.Pitch), right = f.Cross(Vector3.Up).Normalized(), up = right.Cross(f), eye = SEye(seat);
            ref var b = ref Shelf[k];
            // Zaokrąglone tak jak w migawce, żeby każdy policzył dokładnie ten sam lot.
            b.From = Mm(eye - right * 0.17f + up * 0.03f + f * 0.42f);   // PlayerRig.ThrowFrom
            b.Vel = Mm(PlayerRig.BookVelocity(f));
            b.Boss = new Vector2(Mm(Pos.X), Mm(Pos.Y));
            b.Flight = LibraryPlan.Fly(b.From, b.Vel, new Vector3(b.Boss.X, 0f, b.Boss.Y));
            b.Seq++; b.Stage = 1; b.T = 0f; b.By = seat;
            if (SThrows[seat] < 255) SThrows[seat]++;
            // Rzut na jej oczach to dowód jak dym.
            if (State != Pose.Write && !LibraryPlan.Hidden(SHead, eye) && LookDir(Yaw, Pitch).Dot((eye - SHead).Normalized()) > 0.45f) p.Hot = 2.5f;
        }
        else if (code == ActPick && seat == Seats && PickT <= 0f)
        {
            int best = -1;
            float min = PickReach;
            for (int k = 0; k < Books; k++)
            {
                float d = Lying(k) ? Flat(Shelf[k].Flight.Rest, Pos) : 99f;
                if (d < min) { min = d; best = k; }
            }
            if (best < 0) return;
            STarget = Shelf[best].Flight.Rest;
            Shelf[best].Stage = 2; Shelf[best].T = 0f;
            Carried++;
            PickT = 0.9f;
        }
        else if (code == ActCatch && seat == Seats && value < Seats && SCool <= 0f && State != Pose.Write)
        {
            var p = Class[value];
            var eye = SEye(value);
            if (p.Peer == 0 || SOut[value] > 0f || Flat(eye, Pos) > CatchReach || LibraryPlan.Hidden(SHead, eye)) return;
            LastCall = value;
            Calls++;
            PointT = 1.8f;
            STarget = eye;
            Correct = p.Hot > 0f;
            if (!Correct) { SCool = FalseAlarm; False++; return; }
            Lives--;
            SCool = CatchRest;                          // wypisuje upomnienie: jednym ruchem nie zgarnie całej sali
            SOut[value] = OutTime;
            if (SBusts[value] < 255) SBusts[value]++;
            p.High = p.Low = p.Hot = SNoise[value] = 0f;
        }
    }

    // ---------- migawka (160 bajtów) ----------

    static void W(byte[] b, int at, float v) { short s = (short)Math.Clamp(MathF.Round(v * 1000f), -32767f, 32767f); b[at] = (byte)s; b[at + 1] = (byte)(s >> 8); }
    static float R(byte[] b, int at) => (short)(b[at] | b[at + 1] << 8) / 1000f;
    static void W3(byte[] b, int at, Vector3 v) { W(b, at, v.X); W(b, at + 2, v.Y); W(b, at + 4, v.Z); }
    static Vector3 R3(byte[] b, int at) => new(R(b, at), R(b, at + 2), R(b, at + 4));
    static float Mm(float v) => (short)Math.Clamp(MathF.Round(v * 1000f), -32767f, 32767f) / 1000f;
    static Vector3 Mm(Vector3 v) => new(Mm(v.X), Mm(v.Y), Mm(v.Z));
    static byte U(float v, float scale) => (byte)Math.Clamp(MathF.Round(v * scale), 0f, 255f);

    public void StacksPack(byte[] b, int at)
    {
        b[at] = (byte)Math.Max(0, Lives); b[at + 1] = (byte)Carried; b[at + 2] = (byte)Math.Min(255, False);
        b[at + 3] = (byte)((PickT > 0f ? 1 : 0) | (PointT > 0f ? 2 : 0));
        int cards = (int)(Cards / CardNeed * 65535f);
        b[at + 4] = (byte)cards; b[at + 5] = (byte)(cards >> 8);
        b[at + 6] = U(Team, 255f); b[at + 7] = U(SCool, 20f);
        for (int i = 0; i < Seats; i++)
        {
            b[at + 8 + i] = U(SNoise[i], 255f); b[at + 12 + i] = U(SOut[i], 8f);
            b[at + 16 + i] = SPuffs[i]; b[at + 20 + i] = SThrows[i]; b[at + 24 + i] = SBusts[i];
        }
        W3(b, at + 28, STarget);
        for (int k = 0; k < Books; k++)
        {
            int o = at + 40 + 14 * k;
            b[o] = Shelf[k].Seq; b[o + 1] = Lying(k) ? (byte)3 : Shelf[k].Stage;       // 3 = już spadła
            W(b, at + 110 + 4 * k, Shelf[k].Boss.X); W(b, at + 112 + 4 * k, Shelf[k].Boss.Y);
            W3(b, o + 2, Shelf[k].From); W3(b, o + 8, Shelf[k].Vel);
        }
    }

    public void StacksRead(byte[] b, int at)
    {
        Lives = b[at]; Carried = b[at + 1]; False = b[at + 2];
        PickT = (b[at + 3] & 1) != 0 ? 0.1f : 0f; PointT = (b[at + 3] & 2) != 0 ? 0.1f : 0f;
        Cards = (b[at + 4] | b[at + 5] << 8) / 65535f * CardNeed;
        Team = b[at + 6] / 255f; SCool = b[at + 7] / 20f;
        for (int i = 0; i < Seats; i++)
        {
            SNoise[i] = b[at + 8 + i] / 255f; SOut[i] = b[at + 12 + i] / 8f;
            SPuffs[i] = b[at + 16 + i]; SThrows[i] = b[at + 20 + i]; SBusts[i] = b[at + 24 + i];
        }
        STarget = R3(b, at + 28);
        for (int k = 0; k < Books; k++)
        {
            int o = at + 40 + 14 * k;
            ref var s = ref Shelf[k];
            if (b[o] != s.Seq)
            {
                // Ten sam lot liczy każdy u siebie z punktu startu i prędkości.
                s.Seq = b[o]; s.From = R3(b, o + 2); s.Vel = R3(b, o + 8); s.T = 0f;
                s.Boss = new Vector2(R(b, at + 110 + 4 * k), R(b, at + 112 + 4 * k));
                s.Flight = LibraryPlan.Fly(s.From, s.Vel, new Vector3(s.Boss.X, 0f, s.Boss.Y));
            }
            // Lot rysuje widok klienta, ale o tym, że książka już leży i blokuje karty, mówi gospodarz.
            bool down = b[o + 1] == 3;
            s.Stage = down ? (byte)1 : Math.Min(b[o + 1], (byte)2);
            if (down) s.T = MathF.Max(s.T, s.Flight.Time);
        }
    }

    public string StacksResult()
    {
        string why = Lives <= 0 ? "Sala dostała o jedno upomnienie za dużo." : Team >= 1f ? "Czytelnicy zrobili swoje po cichu."
            : Cards >= CardNeed ? "Dzwonek. Wszystkie karty podstemplowane." : "Dzwonek. Karty niepodstemplowane, bo ciągle coś spadało.";
        string text = $"{why}\nKarty {Cards / CardNeed:P0}   ·   Wspólny cel {Team:P0}   ·   Zapas upomnień {Lives}   ·   Fałszywe alarmy {False}";
        for (int i = 0; i < Seats; i++)
            if (Class[i].Peer != 0) text += $"\nStolik {i + 1}   ·   pełne buchy {SPuffs[i]}   ·   rzuty {SThrows[i]}   ·   upomnienia {SBusts[i]}";
        return text;
    }
}

public partial class OnlineRoom
{
    ClassLink? _sLink;
    Control? _sEar;
    readonly List<(Vector3 At, float Age)> _sThuds = new();
    readonly List<(float X, float Power, Color Ink)> _sMarks = new();
    readonly float[] _sT = new float[LessonMatch.Books];
    float _sStamp, _sSpeed;
    bool _sOut;

    internal void StacksBegin(ClassLink link)
    {
        var m = link.Match;
        bool student = !link.Teacher;
        _sLink = link;
        var taken = new List<Vector3>();
        var smoke = _game.Smoke;
        smoke.Fans.Clear();
        smoke.Desks.Clear();
        for (int i = 0; i < Seats; i++)
        {
            if (m.Class[i].Peer != 0) taken.Add(LessonMatch.SChair(i));
            _pupils[i].Position = LessonMatch.SChair(i);
            _pupils[i].ResetPose(40 + i);
            _pupils[i].Visible = _vapes[i].Visible = false;
            _mark[i] = m.Class[i].Mark;
            _owed[i] = _coughT[i] = 0f;
            smoke.Desks.Add(LessonMatch.SDesk(i));
        }
        var post = new Vector3(LessonMatch.Post.X, LessonMatch.EyeY, LessonMatch.Post.Y);
        _game.Students.OnlineCast(taken.ToArray(), student ? LessonMatch.SEye(link.Seat) : post);
        _game.Player.Position = student ? LessonMatch.SDesk(link.Seat) - Layout.PlayerDesk : Vector3.Zero;
        _game.Player.Visible = _game.Hud.Visible = student;
        _game.Teacher.Visible = _teacher.Visible = false;
        if (!student) _game.Librarian.Visible = false;          // własnego modelu nie widać z jego oczu
        _cam.Environment = _game.Player.Cam.Environment;
        _cam.Attributes = _game.Player.Cam.Attributes;
        _cam.Position = post;
        if (!student) _cam.Current = true;

        _tPos = _rPos = LessonMatch.Post;
        _tYaw = _rYaw = Mathf.Pi;
        _tPitch = _rPitch = _bob = _time = _roomSmoke = _sSpeed = _point = 0f;
        _held = _over = _sOut = false;
        _calls = m.Calls;
        _look = Vector2.Zero;
        if (student)
        {
            // Jak w SeatClass: PlayerRig zaczyna ze wzrokiem dla ławki z gry solo, więc obracamy głowę na środek sali z tej ławki.
            var eye = LessonMatch.SEye(link.Seat);
            float want = Mathf.Atan2(-eye.X, eye.Z - Layout.BoardCenter.Z), home = Mathf.Atan2(-Layout.PlayerEye.X, Layout.PlayerEye.Z - Layout.BoardCenter.Z);
            _look.X = Mathf.RadToDeg(want - home) / Mathf.Max(0.01f, _game.Player.MouseSensitivity);
        }
        _sStamp = 9f;
        _sThuds.Clear();
        Array.Clear(_sT);

        if (_sEar == null)
        {
            _sEar = UiKit.Place(new Control { MouseFilter = Control.MouseFilterEnum.Ignore }, 0.5f, 0f, -270, 68, 540, 40);
            _hud.AddChild(_sEar);
            _sEar.Draw += DrawEar;
        }
        _sEar.Visible = !student;
        _oral.Visible = false;
        _tag.GetParent<Control>().Visible = true;
        // U czytelnika górę ekranu zajmują oczy bibliotekarki, a dół płuca: pasek i podpowiedź idą pod oczy.
        UiKit.Place(_tag.GetParent<Control>(), 0.5f, 0f, -340, student ? TeacherEyes.H + 4f : 16, 680, 44);
        UiKit.Place(_note.GetParent<Control>(), 0.5f, 0f, -335, student ? TeacherEyes.H + 54f : 116, 670, 44);
        if (student) UiKit.Place(_hint, 0.5f, 0f, -500, TeacherEyes.H + 54f, 1000, 40);
        Note(student ? "LPM wdech · PPM wydech · Ctrl pod ławkę · F wachluj · 1 trzymaj i puść: rzut książką"
            : "Stempluj za ladą (LPM) · słuchaj paska · PPM przyłap z bliska · E podnieś książkę", 9f);
        Bus.BookThrown -= StacksThrown;
        Bus.BookThrown += StacksThrown;
    }

    internal void StacksClear()
    {
        Bus.BookThrown -= StacksThrown;
        _sLink = null;
        if (_sEar != null) _sEar.Visible = false;
        UiKit.Place(_tag.GetParent<Control>(), 0.5f, 0f, -247, 16, 494, 44);
        UiKit.Place(_hint, 0.5f, 1f, -500, -62, 1000, 40);
        _aim.Modulate = Colors.White;
        foreach (var model in _pupils) model.Visible = false;
        foreach (var vape in _vapes) vape.Visible = false;
        _game.Player.Position = Vector3.Zero;
        _game.Player.Visible = true;
        _game.Smoke.Fans.Clear();
        _game.Smoke.Desks.Clear();
        _game.Students.OnlineOff();
        _look = Vector2.Zero;
        _held = false;
    }

    /// PlayerRig rzucił lokalnie: o locie decyduje gospodarz z kierunku wzroku w padzie.
    void StacksThrown(Vector3 from, Vector3 vel) => _sLink?.Act(LessonMatch.ActThrow);

    internal ClassPad StacksPad()
    {
        if (_sLink is not { Teacher: true }) return Pad();
        return new ClassPad
        {
            Flags = _held ? LessonMatch.Write : (byte)0, Pos = _tPos,
            Yaw = Mathf.RadToDeg(Mathf.Wrap(_tYaw, -Mathf.Pi, Mathf.Pi)), Pitch = Mathf.RadToDeg(_tPitch),
        };
    }

    internal Vector3 StacksVoice(int seat) => seat >= Seats ? G.S.TeacherHead : LessonMatch.SEye(Mathf.Max(0, seat));

    internal bool StacksInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured) _look += motion.Relative;
            return true;
        }
        if (e is InputEventKey { PhysicalKeycode: Key.Escape or Key.V or Key.F1 or Key.F2 or Key.F3 or Key.F4 or Key.F5 }) return false;
        if (_sLink is not { Teacher: true } link || link.Match.Over) return true;
        var m = link.Match;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            int seat = StacksAim(m);
            if (_held) Note("Najpierw oderwij się od kart.", 2f);
            else if (m.SCool > 0f) Note(m.Correct ? $"Jeszcze wypisujesz upomnienie: {m.SCool:0.0} s." : $"Fałszywy alarm. Jeszcze {m.SCool:0.0} s wstydu.", 2f);
            else if (seat < 0) Note("Podejdź bliżej i wyceluj w czytelnika.", 2.5f);
            else link.Act(LessonMatch.ActCatch, (byte)seat);
        }
        else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.E })
        {
            if (m.Mess == 0) Note("Nic tu nie leży.", 1.5f);
            else link.Act(LessonMatch.ActPick);
        }
        return true;
    }

    /// Czytelnik na celowniku: w zasięgu, niezasłonięty regałem, nie przepisuje właśnie regulaminu.
    int StacksAim(LessonMatch m)
    {
        var dir = LessonMatch.LookDir(_tYaw, _tPitch);
        int best = -1;
        float min = 0.4f;
        for (int i = 0; i < Seats; i++)
        {
            var eye = LessonMatch.SEye(i);
            if (m.Class[i].Peer == 0 || m.SOut[i] > 0f || LessonMatch.Flat(eye, _tPos) > LessonMatch.CatchReach || LibraryPlan.Hidden(_cam.Position, eye)) continue;
            var v = eye + Vector3.Down * 0.2f - _cam.Position;
            float t = v.Dot(dir), miss = t <= 0f ? 9f : (v - dir * t).Length();
            if (miss < min) { min = miss; best = i; }
        }
        return best;
    }

    // ---------- klatka ----------

    internal void StacksView(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        var l = G.L;
        bool student = !link.Teacher, stamping = m.State == LessonMatch.Pose.Write;
        _time += dt;
        _noteT -= dt;
        s.TimeLeft = m.Left;

        if (student) StacksSit(link, dt); else StacksLead(m, dt);

        // Bibliotekarka: prawdziwy model z gry solo, sterowany stanem z migawki.
        var before = _rPos;
        if (!student) { _rPos = _tPos; _rYaw = _tYaw; _rPitch = _tPitch; }
        else
        {
            float k = 1f - Mathf.Exp(-14f * dt);
            _rPos = _rPos.DistanceTo(m.Pos) > 2.5f ? m.Pos : _rPos.Lerp(m.Pos, k);
            _rYaw = Mathf.LerpAngle(_rYaw, m.Yaw, k);
            _rPitch = Mathf.Lerp(_rPitch, m.Pitch, k);
        }
        _sSpeed = MeshKit.Damp(_sSpeed, _rPos.DistanceTo(before) / Mathf.Max(dt, 1e-4f), 8f, dt);
        float loud = 0f;
        for (int i = 0; i < Seats; i++) if (m.Class[i].Peer != 0) loud = Mathf.Max(loud, m.SNoise[i]);
        var task = stamping ? LibTask.Stamp : m.PickT > 0f ? LibTask.Pick : m.PointT > 0f ? LibTask.Mind
            : _sSpeed > 0.2f ? (loud > 0.6f ? LibTask.Hunt : m.Carried > 0 ? LibTask.Carry : LibTask.Round) : m.Over ? LibTask.Rest : LibTask.Look;
        l.Task = task;
        l.Yaw = l.Sight = stamping ? Mathf.Pi : _rYaw;
        l.Carried = m.Carried;
        l.Target = m.STarget;
        l.Tricks = 1;
        _sStamp += dt;
        if (stamping && !m.Over && _sStamp >= 0.95f) { _sStamp = 0f; Bus.RaiseStamped(); }    // stukot słychać w całej sali: wtedy nie patrzy
        l.Stamp = stamping ? _sStamp : 9f;
        var state = stamping ? TeacherState.Writing : task == LibTask.Hunt ? TeacherState.Investigating : _sSpeed > 0.2f ? TeacherState.Walking : TeacherState.Scanning;
        if (state != s.Teacher) { var old = s.Teacher; s.Teacher = state; Bus.RaiseTeacher(old, state); }
        s.TeacherPos = new Vector3(_rPos.X, 0f, _rPos.Y);
        s.TeacherHead = s.TeacherPos + new Vector3(0f, 1.5f, 0f);
        if (student)
        {
            var to = s.CameraPos - s.TeacherHead;
            float dot = LessonMatch.LookDir(_rYaw, _rPitch).Dot(to.Normalized());
            s.Gaze = s.Watch = stamping || LibraryPlan.Hidden(s.TeacherHead, s.CameraPos) ? 0f : Mathf.Clamp((dot - 0.8f) / 0.15f, 0f, 1f);
            _game.Librarian.Tick(dt);
        }

        StacksBooks(link, dt);
        StacksReact(link);
        StacksPupils(link, dt);

        s.Smoke = _roomSmoke;
        if (student) _game.Player.Tick(dt);
        _game.Smoke.Tick(dt);
        _roomSmoke = s.Smoke;
        _game.Room.Tick(dt);
        _game.Reading.Tick(dt);
        _game.Students.Tick(dt);
        if (student)
        {
            s.Smoke = m.Class[link.Seat].Cloud;
            _game.Hud.Tick(dt);
        }
        _game.Sound.Tick(dt);
        StacksHud(link);
    }

    void StacksSit(ClassLink link, float dt)
    {
        var m = link.Match;
        var s = G.S;
        var i = G.In;
        var l = G.L;
        bool busted = m.SOut[link.Seat] > 0f;
        bool on = GetWindow().HasFocus() && s.Phase == GamePhase.Playing && !m.Over && !busted;
        i.Look = _look;
        _look = Vector2.Zero;
        i.Inhale = on && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsPhysicalKeyPressed(Key.Space));
        i.Exhale = on && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsPhysicalKeyPressed(Key.E));
        i.Duck = on && (Input.IsPhysicalKeyPressed(Key.Ctrl) || Input.IsPhysicalKeyPressed(Key.S));
        i.Fan = on && Input.IsPhysicalKeyPressed(Key.F);
        i.Tube = on && (Input.IsPhysicalKeyPressed(Key.Key1) || Input.IsMouseButtonPressed(MouseButton.Middle));
        i.WindowPressed = i.PouchPressed = i.Phone = i.JumpPressed = false;
        i.Answer = i.Mark = 0;
        i.Move = 0f;

        s.Goal = m.Team;                              // kartka z celem pokazuje wspólną pulę całej sali
        s.GoalReached = m.Team >= 0.995f;
        s.Combo = 0;
        var p = m.Class[link.Seat];
        bool dirty = s.VapeRaise > 0.4f && s.Duck < 0.5f || s.Exhaling || p.Cloud > LessonMatch.CloudSeen;
        s.Suspicion = MeshKit.Damp(s.Suspicion, s.Gaze > 0.5f && dirty ? 0.9f : 0.5f * s.Gaze * p.Cloud, 4f, dt);
        l.Noise = m.SNoise[link.Seat];
        float rate = s.Coughing ? 1f : (s.Inhaling ? 0.09f + 3f * Mathf.SmoothStep(LibraryState.BubblesFrom, 1f, s.Lung) : 0f) + (s.Exhaling ? 0.12f : 0f) + (s.Fanning ? 0.3f : 0f);
        l.Loud = MeshKit.Damp(l.Loud, Mathf.Clamp(rate, 0f, 1f), 12f, dt);
        if (busted && !_sOut) Note($"Upomnienie! Przepisujesz regulamin przez {LessonMatch.OutTime:0} s. Reszta gra dalej.", 6f);
        if (!busted && _sOut && !m.Over) Note("Wracasz do gry. Ciszej tym razem.", 3f);
        _sOut = busted;
    }

    void StacksLead(LessonMatch m, float dt)
    {
        var s = G.S;
        bool on = GetWindow().HasFocus() && !m.Over;
        var look = on ? _look : Vector2.Zero;
        _look = Vector2.Zero;
        var before = _tPos;
        _held = on && m.Mess == 0 && _tPos.DistanceTo(LessonMatch.Post) < 0.6f && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsPhysicalKeyPressed(Key.Space));
        if (_held)
        {
            // Głowa w kartach: sali nie widać, zostaje słuch.
            _tPos = _tPos.MoveToward(LessonMatch.Post, LessonMatch.Speed * dt);
            _tYaw = Turned(_tYaw, Mathf.Pi, 6f * dt);
            _tPitch = MeshKit.Damp(_tPitch, -1.05f, 7f, dt);
        }
        else
        {
            float sens = Mathf.DegToRad(_game.Player.MouseSensitivity);
            _tYaw = Mathf.Wrap(_tYaw - look.X * sens, -Mathf.Pi, Mathf.Pi);
            _tPitch = Mathf.Clamp(_tPitch - look.Y * sens, -1.2f, 1.2f);
            float ahead = 0f, aside = 0f;
            if (on && m.PickT <= 0f)
            {
                ahead = (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down) ? 1f : 0f);
                aside = (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1f : 0f);
            }
            var move = new Vector2(-Mathf.Sin(_tYaw), -Mathf.Cos(_tYaw)) * ahead + new Vector2(Mathf.Cos(_tYaw), -Mathf.Sin(_tYaw)) * aside;
            if (move.LengthSquared() > 1f) move = move.Normalized();
            move *= LessonMatch.Speed * dt;
            bool stuck = LessonMatch.Solid(_tPos);                 // gdyby stanęła w meblu, może z niego wyjść
            var x = new Vector2(_tPos.X + move.X, _tPos.Y);
            if (stuck || !LessonMatch.Solid(x)) _tPos = x;
            var z = new Vector2(_tPos.X, _tPos.Y + move.Y);
            if (stuck || !LessonMatch.Solid(z)) _tPos = z;
        }
        float pace = _tPos.DistanceTo(before) / Mathf.Max(dt, 1e-4f) / LessonMatch.Speed;
        _bob = (_bob + pace * dt * 9.5f) % Mathf.Tau;
        float dip = m.PickT > 0f ? 0.5f : 0f;
        _cam.Position = new Vector3(_tPos.X, MeshKit.Damp(_cam.Position.Y, LessonMatch.EyeY - dip + 0.018f * Mathf.Min(1f, pace) * Mathf.Sin(_bob * 2f), 14f, dt), _tPos.Y);
        _cam.Rotation = new Vector3(_tPitch, _tYaw, 0f);
        s.CameraPos = _cam.Position;
        s.CameraForward = LessonMatch.LookDir(_tYaw, _tPitch);
        s.MouthPos = _cam.Position + new Vector3(0f, -0.12f, 0f);
        s.Gaze = s.Watch = 0f;
        G.L.Noise = G.L.Loud = 0f;
    }

    /// Książki z migawki trafiają do G.L, a rysuje je prawdziwy ReadingRoom: regalik, lot, odbicie, leżenie.
    void StacksBooks(ClassLink link, float dt)
    {
        var m = link.Match;
        var l = G.L;
        for (int k = 0; k < LessonMatch.Books; k++)
        {
            ref var b = ref m.Shelf[k];
            ref var o = ref l.Loose[k];
            if (!link.Host) b.T += dt;
            if (b.Stage != 1) { o.Stage = b.Stage == 0 ? BookStage.Shelf : BookStage.Gone; _sT[k] = 0f; continue; }
            var f = b.Flight;
            float fall = Mathf.Max(0.22f, Mathf.Sqrt(2f * Mathf.Max(0f, f.Hit.Y - f.Rest.Y) / LibraryPlan.Gravity)), q = (b.T - f.Time) / fall;
            o.From = b.From; o.Vel = b.Vel; o.Flight = f;
            if (b.T < f.Time) { o.Stage = BookStage.Flying; o.T = b.T; o.Pos = LibraryPlan.At(b.From, b.Vel, b.T); }
            else if (q < 1f) { o.Stage = BookStage.Falling; o.T = b.T - f.Time; o.Pos = f.Hit.Lerp(f.Rest, q) + Vector3.Up * (0.36f * q * (1f - q)); }
            else { o.Stage = BookStage.Lying; o.Pos = f.Rest; }
            if (_sT[k] < f.Time && b.T >= f.Time)
            {
                Bus.RaiseBookLanded(f.Hit, f.Kind);
                if (f.Kind == BookHit.Student) Bus.RaiseStudentSaid("Ała!");
                _sThuds.Add((f.Rest, 0f));
                if (link.Teacher) Note("Coś spadło! Dopóki leży, kart nie podstemplujesz.", 3f);
            }
            _sT[k] = b.T;
        }
        l.Lent = LessonMatch.Books;
        l.Books = m.OnRack;
    }

    void StacksReact(ClassLink link)
    {
        var m = link.Match;
        bool teacher = link.Teacher;
        if (m.Calls != _calls)
        {
            _calls = m.Calls;
            bool me = m.LastCall == link.Seat;
            Bus.RaiseTeacherSaid(m.Correct ? "Tu się czyta. Nie charczy." : "Hm. Przesłyszałam się.");
            if (m.Correct) { if (teacher) Note($"Przyłapany! Sali zostało upomnień: {m.Lives}.", 3.5f); else if (!me) Note("Ktoś z sali dostał upomnienie.", 3.5f); }
            else Note(teacher ? "Fałszywy alarm. Nic tam nie było." : me ? "Wskazała Ciebie, ale nic nie znalazła. Uff." : "Fałszywy alarm. Macie chwilę spokoju.", 3.5f);
        }
        if (!m.Over || _over) return;
        _over = true;
        Note(m.TeacherWon ? "Koniec. Wygrywa bibliotekarka!" : "Koniec. Wygrywają czytelnicy!", 6f);
        if (!teacher && G.S.Phase == GamePhase.Playing) Phase(m.TeacherWon ? GamePhase.TimeUp : GamePhase.Won);
    }

    /// Pozostali czytelnicy: te same pozy i dym co w sali, tylko przy stolikach czytelni.
    void StacksPupils(ClassLink link, float dt)
    {
        var m = link.Match;
        var smoke = _game.Smoke;
        smoke.Fans.Clear();
        for (int i = 0; i < Seats; i++)
        {
            var p = m.Class[i];
            var model = _pupils[i];
            byte fresh = (byte)(p.Mark - _mark[i]);
            _mark[i] = p.Mark;
            bool shown = p.Peer != 0 && i != link.Seat;
            model.Visible = shown;
            if (!shown) { _vapes[i].Visible = false; _owed[i] = 0f; continue; }

            bool raised = p.Has(LessonMatch.Raised), duck = p.Has(LessonMatch.Ducked), fan = p.Has(LessonMatch.Fanning);
            bool cough = p.Has(LessonMatch.Coughing), busted = m.SOut[i] > 0f;
            _coughT[i] = cough ? _coughT[i] + dt : 0f;
            var chair = LessonMatch.SChair(i);
            model.Neutral();
            model.Omega = 13f;
            model.Zeta = 0.8f;
            Face(model, -p.Yaw, Mathf.Clamp(-p.Pitch, -30f, 45f));
            if (busted)
            {
                // przepisuje regulamin: nos w zeszycie
                Face(model, 0f, 34f);
                model.Put(S.Lean, 26f);
                model.Face(-0.6f, 0.1f, 0.2f);
            }
            else if (cough)
            {
                float hit = Mathf.Exp(-7f * Mathf.PosMod(_coughT[i], 0.34f));
                model.Pen = false;
                model.Put(S.Lean, 13f);
                model.Put(S.LookPitch, 22f);
                model.AddLean = 7f * hit;
                model.HandR(model.HeadPoint(new Vector3(0.045f, -0.125f, -0.165f)), new Vector3(52f, model.Now(S.LookYaw) + 58f, 0f), 1f);
            }
            else
            {
                if (duck) { model.Put(S.Lean, 58f); model.Put(S.Sink, 0.12f); model.Put(S.LookPitch, 30f); }
                if (raised)
                {
                    if (!duck) model.Put(S.Lean, 24f);
                    model.HandR(model.HeadPoint(new Vector3(0.03f, -0.075f, -0.215f)), new Vector3(58f, 10f, 0f), 0.85f);
                    model.Pen = false;
                }
                else if (p.Has(LessonMatch.Exhaling)) model.Face(0f, 0.45f, 0.3f, 0f, 0.8f);
                if (fan)
                {
                    float wave = Mathf.Sin(_time * 20f);
                    model.Notebook = StudentModel.Book.Held;
                    model.HandL(new Vector3(-0.12f + 0.10f * wave, duck ? 0.66f : 1.08f, -0.34f), new Vector3(-55f, 12f * wave, 0f), 0.6f);
                }
            }
            model.Animate(dt);

            var hand = chair + new Vector3(model.Now(S.RX), model.Now(S.RY), model.Now(S.RZ));
            var mouth = chair + model.HeadCenter + new Vector3(0f, -0.055f, -0.13f).Rotated(Vector3.Up, Mathf.DegToRad(model.Now(S.LookYaw)));
            var vape = _vapes[i];
            vape.Visible = raised && !cough && !busted;
            if (vape.Visible)
            {
                var to = (mouth - hand).Normalized();
                vape.Position = hand.Lerp(mouth, 0.35f);
                if (to.LengthSquared() > 0.5f && Mathf.Abs(to.Y) < 0.98f) vape.LookAt(vape.GlobalPosition - to, Vector3.Up);
            }
            _owed[i] += fresh / 200f;
            if (_owed[i] > 0f)
            {
                float part = _owed[i] < 0.004f ? _owed[i] : Mathf.Min(_owed[i], 1.5f * dt);
                _owed[i] -= part;
                var dir = LessonMatch.PupilDir(p.Yaw, p.Pitch);
                Bus.RaiseSmoke(part, mouth + dir * 0.08f, dir, duck);
            }
            if (fan && !busted) smoke.Fans.Add(mouth);
        }
    }

    // ---------- HUD ----------

    void StacksHud(ClassLink link)
    {
        var m = link.Match;
        bool teacher = link.Teacher;
        int left = Mathf.CeilToInt(m.Left), mess = m.Mess;
        _note.GetParent<Control>().Visible = _noteT > 0f;
        _hint.Visible = !m.Over && (teacher || _noteT <= 0f);
        _aim.Visible = teacher && !m.Over && !_held;
        string time = $"{left / 60}:{left % 60:00}";
        if (!teacher)
        {
            int seat = link.Seat;
            _tag.Text = $"{time}   ·   Wspólny cel {m.Team:P0}   ·   Upomnienia {m.Lives}   ·   Książki {m.OnRack}";
            _hint.Text = m.SOut[seat] > 0f ? $"Przepisujesz regulamin: {m.SOut[seat]:0} s"
                : m.SNoise[seat] > 0.75f ? "Za głośno! Bulgot słychać przy ladzie. Odczekaj."
                : m.State == LessonMatch.Pose.Write ? "Stuka pieczątką: nie patrzy, ale słucha      1  rzuć książkę daleko od siebie"
                : mess > 0 ? "Idzie po książkę. Teraz można głośniej." : "Chodzi po sali. Palcie na zmianę i rzucajcie, gdy podchodzi do kolegi.";
            return;
        }
        _tag.Text = $"{time}   ·   Karty {m.Cards / LessonMatch.CardNeed:P0}   ·   Upomnienia sali {m.Lives}   ·   Na podłodze {mess}";
        bool home = _tPos.DistanceTo(LessonMatch.Post) < 0.6f;
        _hint.Text = _held ? "Stemplujesz. Puść LPM, żeby podnieść głowę"
            : m.SCool > 0f ? $"{(m.Correct ? "Wypisujesz upomnienie" : "Fałszywy alarm")}. Wskażesz znowu za {m.SCool:0.0} s"
            : mess > 0 ? "E  podnieś książkę z bliska      dopóki leży, nie stemplujesz"
            : home ? "LPM  stempluj karty      PPM  przyłap      pasek u góry: skąd dochodzi hałas"
            : m.Cards >= LessonMatch.CardNeed ? "Karty gotowe. Pilnuj sali do dzwonka      PPM  przyłap z bliska"
            : "WASD  chodź      PPM  przyłap z bliska      wróć za ladę stemplować";
        _aim.Modulate = StacksAim(m) >= 0 ? UiKit.Note : Colors.White;

        // Pasek słuchu: im ciszej, tym bardziej znacznik błądzi. Huk książki wskazuje dokładnie.
        _sMarks.Clear();
        for (int i = 0; i < Seats; i++)
        {
            float n = m.SNoise[i];
            if (m.Class[i].Peer == 0 || n < 0.25f) continue;
            _sMarks.Add((Bearing(LessonMatch.SEye(i), (1f - n) * 0.7f * Mathf.Sin(_time * 0.7f + i * 2.1f)), n, UiKit.RedPen));
        }
        float step = (float)GetProcessDeltaTime();
        for (int k = _sThuds.Count - 1; k >= 0; k--)
        {
            var t = _sThuds[k];
            t.Age += step;
            if (t.Age > 5f) { _sThuds.RemoveAt(k); continue; }
            _sThuds[k] = t;
            _sMarks.Add((Bearing(t.At, 0f), 1f - t.Age / 5f, UiKit.Ink));
        }
        _sEar!.QueueRedraw();
    }

    /// Gdzie na pasku leży źródło: -1 lewy brzeg (z lewej lub za plecami), 0 na wprost, 1 prawy brzeg.
    float Bearing(Vector3 at, float error)
    {
        float yaw = Mathf.Atan2(-(at.X - _tPos.X), -(at.Z - _tPos.Y)) + error;
        return Mathf.Clamp(Mathf.Wrap(_tYaw - yaw, -Mathf.Pi, Mathf.Pi) / (Mathf.Pi * 0.5f), -1f, 1f);
    }

    void DrawEar()
    {
        var ear = _sEar!;
        var size = ear.Size;
        ear.DrawRect(new Rect2(0f, 10f, size.X, 20f), new Color(UiKit.Paper, 0.88f));
        ear.DrawRect(new Rect2(0f, 10f, size.X, 20f), UiKit.Ink, false, 2f);
        ear.DrawRect(new Rect2(size.X * 0.5f - 1f, 4f, 2f, 32f), UiKit.InkSoft);
        ear.DrawString(UiKit.PlainBold, new Vector2(8f, 26f), "SŁUCH", HorizontalAlignment.Left, -1f, 14, UiKit.InkSoft);
        foreach (var (x, power, ink) in _sMarks)
        {
            float w = 8f + 18f * power, cx = size.X * 0.5f + x * (size.X * 0.5f - 16f);
            ear.DrawRect(new Rect2(cx - w * 0.5f, 12f, w, 16f), new Color(ink, 0.35f + 0.65f * power));
            if (Mathf.Abs(x) >= 0.999f) ear.DrawString(UiKit.PlainBold, new Vector2(cx - 5f, 9f), x < 0f ? "‹" : "›", HorizontalAlignment.Left, -1f, 16, ink);
        }
    }
}
