using Godot;
using System;
using S = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Egzamin w multiplayerze: samo ściąganie. Prowadzący pisze pytania na tablicy (każda 1/10 tablicy odsłania kolejne),
/// studenci ściągają z telefonu i stawiają krzyżyki. Klucz jest wspólny, ale telefon każdego ma tylko część odpowiedzi: resztę trzeba wyszeptać. O postępie, dowodach i wyniku decyduje gospodarz.
internal sealed partial class LessonMatch
{
    public const int XSlice = 48, XCount = ExamState.Count, XPass = ExamState.Pass;
    // akcje (ClassLink.Act): telefon 0/1, krzyżyk = pytanie * 4 + (litera - 1), pisanie 0/1
    public const byte ActPhone = 30, ActMark = 31, ActWrite = 32;
    // palce: komu * 40 + pytanie * 4 + (litera - 1); puszczenie klawisza przerywa
    public const byte ActSign = 33, ActSignOff = 34;
    public const float SignTime = 2.5f;      // tyle trzeba trzymać rękę w górze, wolniej niż szept
    const float XProof = 3f;                 // tyle sekund donos kapusia trzyma dowód po schowaniu telefonu

    public readonly bool[] XPhone = new bool[Seats], XWrite = new bool[Seats], XFail = new bool[Seats];
    public readonly byte[] XAt = new byte[Seats], XRight = new byte[Seats];
    readonly byte[] _xKey = new byte[XCount];                   // 1..4 = A..D; u klienta tylko to, co ma w telefonie, reszta to 0
    readonly ushort[] _xHold = new ushort[Seats];               // które pytania ma w telefonie dana ławka (bity)
    public readonly bool[] XSign = new bool[Seats];             // pokazuje coś na palcach: widzi to cała sala
    // co pokazano danej ławce: od kogo (ławka + 1), pytanie * 4 + (litera - 1), ile jeszcze to pamięta
    public readonly byte[] XGotBy = new byte[Seats], XGot = new byte[Seats];
    public readonly float[] XGotT = new float[Seats], XSignT = new float[Seats];
    readonly float[] _xSignWait = new float[Seats];
    readonly byte[] _xSignVal = new byte[Seats];
    public readonly float[] XEv = new float[Seats];             // tylko gospodarz: jak świeży jest widok telefonu
    public int XOpen = 1;                                       // ile pytań jest już na tablicy

    /// Ile pytań odsłania tablica zapisana w danej części.
    public static int OpenFor(float board) => board >= BoardSeconds ? XCount : 1 + (int)(XCount * board / BoardSeconds);

    public void ExamStart()
    {
        for (int i = 0; i < Seats; i++)
        {
            XPhone[i] = XWrite[i] = XFail[i] = false;
            XAt[i] = XRight[i] = 0;
            XEv[i] = 0f;
            XSign[i] = false;
            XSignT[i] = XGotT[i] = _xSignWait[i] = 0f;
            XGotBy[i] = XGot[i] = 0;
            _xHold[i] = 0;
        }
        for (int k = 0; k < XCount; k++) _xKey[k] = (byte)_rng.Next(1, 5);
        XOpen = 1;
        ExamDeal();
    }

    /// Litera 1..4 z telefonu danej ławki albo 0, gdy nie ma tam tego pytania.
    public int KeyFor(int seat, int question) => Holds(seat, question) ? _xKey[question] : 0;
    public bool Holds(int seat, int question) => (uint)seat < Seats && (uint)question < XCount && (_xHold[seat] >> question & 1) != 0;
    bool Writing(int i) => Class[i].Peer != 0 && Class[i].Active && !XFail[i] && XAt[i] < XCount;

    /// Każde pytanie ma w telefonie ktoś, kto jeszcze pisze. Po wpadce, wyjściu albo oddaniu arkusza pytania przechodzą na resztę, po równo.
    void ExamDeal()
    {
        int all = 0;
        for (int i = 0; i < Seats; i++) if (Writing(i)) all |= _xHold[i]; else _xHold[i] = 0;
        if (all == (1 << XCount) - 1) return;
        int first = _rng.Next(XCount);
        for (int n = 0; n < XCount; n++)
        {
            int k = (first + n * 3) % XCount, pick = -1, ties = 0, least = 99;
            if ((all >> k & 1) != 0) continue;
            for (int i = 0; i < Seats; i++)
            {
                if (!Writing(i)) continue;
                int has = System.Numerics.BitOperations.PopCount(_xHold[i]);
                if (has < least) { least = has; ties = 0; }
                if (has == least && _rng.Next(++ties) == 0) pick = i;
            }
            if (pick < 0) return;
            _xHold[pick] |= (ushort)(1 << k);
        }
    }

    /// Nagroda za celny donos: odpowiedź, której temu studentowi brakuje najbliżej.
    void ExamGrant(int seat)
    {
        for (int k = XAt[seat]; k < XCount; k++)
            if (!Holds(seat, k)) { _xHold[seat] |= (ushort)(1 << k); return; }
    }

    void ExamStep(float dt)
    {
        ExamDeal();
        for (int i = 0; i < Seats; i++)
        {
            XGotT[i] = MathF.Max(0f, XGotT[i] - dt);
            _xSignWait[i] = MathF.Max(0f, _xSignWait[i] - dt);
            if (!XSign[i]) continue;
            int to = _xSignVal[i] / 40;
            if (!Present(i) || !Present(to) || XPhone[i] || Class[i].Has(Ducked)) { XSign[i] = false; continue; }
            if ((XSignT[i] += dt) < SignTime) continue;
            // Gospodarz nie sprawdza litery: można się pomylić albo skłamać.
            XSign[i] = false;
            _xSignWait[i] = 2f;
            XGotBy[to] = (byte)(i + 1);
            XGot[to] = (byte)(_xSignVal[i] % 40);
            XGotT[to] = 8f;
            if (!Rival && Assists[i] < 255) Assists[i]++;
        }
    }

    /// Zamiast Breathe: dowodem jest telefon (albo urządzenie) w ręce, a po donosie kapusia także niedawno schowany telefon.
    public void Study(Pupil p, int i, float dt)
    {
        bool seen = XPhone[i] || XSign[i] || p.Has(Raised);     // litera na palcach to też ściąganie na widoku
        XEv[i] = seen ? XProof : MathF.Max(0f, XEv[i] - dt);
        p.Told = MathF.Max(0f, p.Told - dt);
        p.Hot = seen || p.Told > 0f && XEv[i] > 0f ? Linger : MathF.Max(0f, p.Hot - dt);
        p.Lung = p.Cloud = 0f;
        p.Goal = XAt[i] / (float)XCount;
        if (XAt[i] < XCount || XFail[i]) return;
        if (XRight[i] < XPass) XFail[i] = true;                 // oddał arkusz bez zaliczenia: już nie gra
        else if (!seen && p.Hot <= 0f) p.Done = true;
    }

    public void ExamAct(int seat, byte code, byte value)
    {
        if ((uint)seat >= Seats || Stage != Phase.Playing || Over) return;
        var p = Class[seat];
        if (code == ActPhone) XPhone[seat] = value != 0 && p.Active;
        else if (code == ActWrite) XWrite[seat] = value != 0;
        else if (code == ActMark)
        {
            int at = value >> 2, mark = (value & 3) + 1;
            if (!p.Active || XFail[seat] || at != XAt[seat] || at >= XCount || at >= XOpen) return;
            if (_xKey[at] == mark) XRight[seat]++;
            XAt[seat]++;
        }
        else if (code == ActSignOff) XSign[seat] = false;
        else if (code == ActSign)
        {
            int to = value / 40, question = value % 40 / 4;
            if (XSign[seat] || _xSignWait[seat] > 0f || to == seat || !Present(seat) || !Present(to) || question >= XOpen || XPhone[seat]) return;
            XSign[seat] = true;
            XSignT[seat] = 0f;
            _xSignVal[seat] = value;
        }
    }

    /// Wynik ławki do kartki lobby.
    public string ExamLine(int i)
    {
        var p = Class[i];
        string how = p.Caught ? "przyłapany na ściąganiu" : p.Done ? "zdane" : XFail[i] ? "oblane" : "nie zdążył";
        return $"Ławka {i + 1}   ·   {how}   ·   {XRight[i]}/{XAt[i]} dobrych";
    }

    // 4 x 8 bajtów na ławkę (stan, pytanie, dobre, klucz 20 bitów, maska 10 bitów) + bajt odsłoniętych pytań + 4 bajty o palcach.
    // Klucz jest wspólny, więc migawka niesie tylko litery z telefonu odbiorcy. Liczba dobrych też zdradzałaby odpowiedzi, dlatego czeka na oddanie arkusza.
    public void ExamPack(byte[] b, int at,int owner)
    {
        Array.Clear(b, at, XSlice);
        for (int i = 0; i < Seats; i++)
        {
            int o = at + i * 8, key = 0;
            b[o] = (byte)((XPhone[i] ? 1 : 0) | (XWrite[i] ? 2 : 0) | (XFail[i] ? 4 : 0) | (XSign[i] ? 8 : 0));
            b[o + 1] = XAt[i];
            b[o + 2] = Stage != Phase.Playing || owner == i && XFail[i] ? XRight[i] : (byte)0;
            if (owner != i || Stage != Phase.Playing) continue;
            for (int k = 0; k < XCount; k++) if (Holds(i, k)) key |= (_xKey[k] - 1 & 3) << 2 * k;
            b[o + 6] = (byte)_xHold[i]; b[o + 7] = (byte)(_xHold[i] >> 8);
            if (XGotT[i] > 0f) { b[at + 33] = XGotBy[i]; b[at + 34] = XGot[i]; b[at + 35] = (byte)MathF.Ceiling(XGotT[i] * 20f); }
            b[at + 36] = XSign[i] ? (byte)Math.Clamp(XSignT[i] / SignTime * 255f, 0f, 255f) : (byte)0;
            b[o + 3] = (byte)key; b[o + 4] = (byte)(key >> 8); b[o + 5] = (byte)(key >> 16);
        }
        b[at + 32] = (byte)XOpen;
    }

    public void ExamRead(byte[] b, int at)
    {
        for (int i = 0; i < Seats; i++)
        {
            int o = at + i * 8, key = b[o + 3] | b[o + 4] << 8 | b[o + 5] << 16;
            XSign[i] = (b[o] & 8) != 0;
            _xHold[i] = (ushort)((b[o + 6] | b[o + 7] << 8) & (1 << XCount) - 1);
            XGotBy[i] = Math.Min(b[at + 33], (byte)Seats); XGot[i] = (byte)(b[at + 34] % 40); XGotT[i] = b[at + 35] / 20f;     // zapisane tylko dla odbiorcy migawki
            XSignT[i] = b[at + 36] / 255f * SignTime;
            XPhone[i] = (b[o] & 1) != 0; XWrite[i] = (b[o] & 2) != 0; XFail[i] = (b[o] & 4) != 0;
            XAt[i] = b[o + 1];
            XRight[i] = b[o + 2];
            for (int k = 0; k < XCount; k++) if (Holds(i, k)) _xKey[k] = (byte)((key >> 2 * k & 3) + 1);
        }
        XOpen = Math.Clamp((int)b[at + 32], 1, XCount);
    }
}

public partial class OnlineRoom
{
    // telefon nad kolanami jak w PlayerRig.PhoneLap, względem ławki gracza
    static readonly Vector3 XLap = new Vector3(-2.505f, 0.668f, 3.915f) - Layout.PlayerDesk;
    readonly Node3D?[] _xPhones = new Node3D?[Seats];
    ClassLink? _xLink;
    Label? _xInfo;
    bool _xPhone, _xWrite, _xLeft;
    readonly bool[] _xKeys = new bool[4], _xKnow = new bool[LessonMatch.XCount];     // _xKnow: litery już odczytane z telefonu
    int _xSent, _xHeld;
    float _xRead, _xSignAsk;
    bool _xSign, _xGot;
    Label? _xMates;
    static readonly Key[] XLetters = { Key.A, Key.B, Key.C, Key.D };

    void ExamBegin(ClassLink link)
    {
        ExamClear();
        _xLink = link;
        for (int i = 0; i < Seats; i++)
        {
            var phone = _xPhones[i] = MeshKit.Pivot(this, Vector3.Zero, $"Telefon_{i + 1}");
            MeshKit.Box(phone, new Vector3(0.0745f, 0.0095f, 0.146f), Palette.Ink, Vector3.Zero);
            MeshKit.Add(phone, new BoxMesh { Size = new Vector3(0.066f, 0.002f, 0.136f) }, MeshKit.Mat(new Color("bfe0ff"), 0.4f, 0f, 2.2f), new Vector3(0f, 0.005f, 0f));
            phone.Visible = false;
        }
        _xInfo = UiKit.Place(UiKit.Lbl("", 20, Colors.White, UiKit.PlainBold), 0.5f, 1f, -500, -104, 1000, 40);
        _xInfo.HorizontalAlignment = HorizontalAlignment.Center;
        _xInfo.AddThemeConstantOverride("outline_size", 7);
        _xInfo.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.07f, 0.12f, 0.85f));
        _hud.AddChild(_xInfo);
        _xMates = UiKit.Place(UiKit.Lbl("", 18, UiKit.Note, UiKit.PlainBold), 0.5f, 1f, -500, -134, 1000, 30);
        _xMates.HorizontalAlignment = HorizontalAlignment.Center;
        _xMates.AddThemeConstantOverride("outline_size", 7);
        _xMates.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.07f, 0.12f, 0.85f));
        _hud.AddChild(_xMates);
        Note(link.Teacher ? "Pisz pytania na tablicy i łap ściągających. PPM wskazuje winnego."
            : link.Match.Count > 1 ? "Masz w telefonie część odpowiedzi. Resztę wyszeptajcie sobie albo pokażcie palcami [G]."
            : "PPM telefon   ·   LPM przepisz podpowiedź   ·   1–4 zaznacz A–D", 10f);
    }

    void ExamClear()
    {
        for (int i = 0; i < Seats; i++) { _xPhones[i]?.QueueFree(); _xPhones[i] = null; }
        _xInfo?.QueueFree();
        _xMates?.QueueFree();
        _xInfo = _xMates = null;
        Array.Clear(_xKnow);
        _xHeld = 0;
        _xRead = _xSignAsk = 0f;
        _xSign = _xGot = false;
        _xLink = null;
        _xPhone = _xWrite = _xLeft = false;
        _xSent = 0;
        Array.Clear(_xKeys);
    }

    /// Hak wejścia: po Game.ReadInput, przed tickami modułów. PPM trzyma telefon, LPM przepisuje podpowiedź, 1–4 zaznacza. Palenia nie ma.
    void ExamInput()
    {
        var link = _xLink;
        if (link == null || link.Teacher || link.Seat < 0) return;
        var m = link.Match;
        var x = G.X;
        var i = G.In;
        bool left = Input.IsMouseButtonPressed(MouseButton.Left), free = GetWindow().HasFocus() && !m.Over && m.Class[link.Seat].Active && !m.XFail[link.Seat];
        bool sign = free && Input.IsPhysicalKeyPressed(Key.G);
        i.Phone = free && !sign && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsPhysicalKeyPressed(Key.Space));
        i.Inhale = i.Exhale = i.Tube = i.Fan = false;
        int mark = i.Mark;
        for (int k = 0; k < 4; k++)
        {
            bool down = Input.IsPhysicalKeyPressed(Key.Key1 + k) || Input.IsPhysicalKeyPressed(Key.Kp1 + k) || Input.IsPhysicalKeyPressed(XLetters[k]);
            if (down && !_xKeys[k]) mark = k + 1;
            _xKeys[k] = down;
        }
        if (sign && mark != 0) ExamSign(link, mark);
        if (!sign && _xSign) { _xSign = false; link.Act(LessonMatch.ActSignOff); }
        if (sign) mark = 0;
        if (left && !_xLeft && x.Known && x.Now != 0) mark = x.Now;
        _xLeft = left;
        i.Mark = free && x.At < m.XOpen ? mark : 0;      // pytania spoza tablicy jeszcze nie ma
    }

    /// Ściąga na palcach dla wybranego kolegi: dotyczy pytania, na którym on właśnie stoi. Literę wybiera pokazujący, więc może skłamać.
    void ExamSign(ClassLink link, int letter)
    {
        var m = link.Match;
        if (_xSign) return;
        if (_partner < 0 || _partner == link.Seat || !m.Present(_partner)) ChooseMate(link);
        if (_partner < 0) { Note("Nie ma komu podpowiadać.", 2f); return; }
        int question = m.XAt[_partner];
        if (question >= m.XOpen) { Note($"Gracz {_partner + 1} czeka na następne pytanie.", 2f); return; }
        link.Act(LessonMatch.ActSign, (byte)(_partner * 40 + question * 4 + letter - 1));
        _xSign = true;
        _xSignAsk = 1f;
    }

    void ExamSignNote(LessonMatch m) => Note(m.XAt[_partner] < m.XOpen
        ? $"Gracz {_partner + 1}, pytanie {m.XAt[_partner] + 1}: trzymaj G i wciśnij 1–4 (A–D). T zmienia osobę." : $"Gracz {_partner + 1} czeka na następne pytanie. T zmienia osobę.", 3f);

    /// Telefon oddaje litery z własnej części: najpierw bieżące pytanie, potem kolejne odsłonięte, żeby było co podać dalej.
    void ExamPhone(LessonMatch m, int seat, float dt)
    {
        var x = G.X;
        int hold = 0;
        for (int k = 0; k < ExamState.Count; k++)
        {
            x.Key[k] = m.KeyFor(seat, k);
            if (m.Holds(seat, k)) hold |= 1 << k; else _xKnow[k] = false;
        }
        if (_xHeld != 0 && (hold & ~_xHeld) != 0) Note("Masz w telefonie nowe odpowiedzi.", 3f);
        _xHeld = hold;
        if (x.Done) return;
        bool here = x.At < m.XOpen && m.Holds(seat, x.At), up = G.S.PhoneRaise > 0.85f;
        if (!here) x.Load = 0f;                                     // bez pytania albo bez odpowiedzi nie ma podpowiedzi
        else if (x.Known) _xKnow[x.At] = true;
        else if (_xKnow[x.At]) x.Load = 1f;
        int next = -1;
        for (int k = m.XOpen - 1; k >= 0; k--) if (m.Holds(seat, k) && !_xKnow[k]) next = k;
        if (!up || here && !_xKnow[x.At] || next < 0) { _xRead = 0f; return; }
        if ((_xRead += dt / 2.2f) < 1f) return;
        _xRead = 0f;
        _xKnow[next] = true;
        Note($"Telefon: pytanie {next + 1}, odpowiedź {ExamState.Letter(m.KeyFor(seat, next))}. Podaj dalej.", 4f);
    }

    /// Kto na czym stoi i czy znam odpowiedź: bez tego osoba bez mikrofonu nie wiedziałaby, komu pomóc.
    void ExamMates(LessonMatch m, int seat)
    {
        string text = "";
        for (int k = 0; k < LessonMatch.XCount; k++) if (_xKnow[k]) text += $" {k + 1}{ExamState.Letter(m.KeyFor(seat, k))}";
        if (text != "") text = "Znasz:" + text;
        for (int i = 0; i < Seats; i++)
        {
            if (i == seat || !m.Present(i) || m.XAt[i] >= LessonMatch.XCount) continue;
            text += $"   ·   Gracz {i + 1}: pyt. {m.XAt[i] + 1}" + (m.XAt[i] < m.XOpen && _xKnow[m.XAt[i]] ? " (znasz)" : "");
        }
        _xMates!.Text = text.TrimStart(' ', '·');
        bool got = m.XGotT[seat] > 0f && m.XGotBy[seat] != 0;
        if (got) Note($"Gracz {m.XGotBy[seat]} pokazuje na palcach: pytanie {m.XGot[seat] / 4 + 1}, odpowiedź {ExamState.Letter(m.XGot[seat] % 4 + 1)}.", 0.3f);
        else if (m.XSign[seat]) Note($"Pokazujesz graczowi {_partner + 1}. Trzymaj G i uważaj, widać Cię.   {m.XSignT[seat] / LessonMatch.SignTime:P0}", 0.3f);
        if (got && !_xGot) _noteT = 0.3f;
        _xGot = got;
    }

    /// Hak pozy: w ShowPupils, w ostatniej gałęzi (gra, bez kaszlu), przed model.Animate.
    void ExamPose(int i, StudentModel model)
    {
        var m = _xLink?.Match;
        if (m == null) return;
        if (m.XPhone[i])
        {
            // głowa w dół, lewa ręka pod blatem: tak wygląda ściąganie z tyłu sali
            model.Put(S.Lean, 15f);
            model.Put(S.LookPitch, 42f);
            model.Put(S.LookYaw, -6f);
            model.HandL(m.Desk(i) + XLap - m.Chair(i) + new Vector3(-0.02f, -0.03f, 0.02f), new Vector3(25f, 0f, 0f), 0.7f);
        }
        else if (m.XSign[i])
        {
            // dłoń przy ramieniu, palce w stronę sali: prowadzący widzi gest, ale nie literę
            model.HandL(new Vector3(-0.32f, 1.16f, -0.26f), new Vector3(-80f, 0f, 0f), 0.1f);
            model.Put(S.Lean, 6f);
        }
        else if (m.XWrite[i])
        {
            model.Put(S.Lean, 12f);
            model.Put(S.LookPitch, 30f);
        }
    }

    void ExamView(ClassLink link, float dt)
    {
        var m = link.Match;
        _xLink = link;
        int seat = link.Seat;
        bool student = !link.Teacher && seat >= 0 && seat < Seats;

        for (int i = 0; i < Seats; i++)
        {
            var phone = _xPhones[i];
            if (phone == null) continue;
            var p = m.Class[i];
            bool caught = p.Caught, on =p.Peer != 0 && i != seat && (p.Caught || m.XPhone[i] && !p.Done);
            phone.Visible = on;
            if (!on) continue;
            // przyłapany trzyma telefon w podniesionej lewej ręce, obok urządzenia z ClassView
            phone.Transform = caught
                ? new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(80f)), m.Chair(i) + new Vector3(-0.44f, 1.20f, -0.13f))
                : new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(29f)), m.Desk(i) + XLap);
        }

        if (student)
        {
            var x = G.X;
            ExamPhone(m, seat, dt);
            if (_xSign && !m.XSign[seat] && (_xSignAsk -= dt) <= 0f) _xSign = false;     // gest skończony albo odrzucony
            bool phone = G.S.PhoneRaise > 0.5f, write = x.Writing > 0f;
            if (phone != _xPhone) link.Act(LessonMatch.ActPhone, (byte)((_xPhone = phone) ? 1 : 0));
            if (write != _xWrite) link.Act(LessonMatch.ActWrite, (byte)((_xWrite = write) ? 1 : 0));
            for (; _xSent < x.At && _xSent < ExamState.Count; _xSent++)
                link.Act(LessonMatch.ActMark, (byte)(_xSent * 4 + Math.Clamp(x.Marks[_xSent], 1, 4) - 1));
        }

        if (_xInfo == null) return;
        _xInfo.Visible = _xMates!.Visible = !m.Over;
        _xMates.Text = "";
        if (link.Teacher)
        {
            string rows = "";
            for (int i = 0; i < Seats; i++)
                if (m.Class[i].Peer != 0)
                    rows += $"      Ł{i + 1} {(m.Class[i].Caught ? "wpadka" : m.Class[i].Done ? "zdane" : m.XFail[i] ? "oblane" : $"{m.XAt[i]}/{LessonMatch.XCount}")}";
            _xInfo.Text = $"Pytań dostępnych: {m.XOpen}/{LessonMatch.XCount}{rows}";
        }
        else if (student)
        {
            var p = m.Class[seat];
            int at = G.X.At;
            if (p.Active && !m.XFail[seat] && m.Count > 1) ExamMates(m, seat);
            _xInfo.Text = p.Caught ? "Przyłapany na ściąganiu."
                : p.Done ? "Arkusz oddany, zdane. Siedź grzecznie do końca."
                : m.XFail[seat] ? $"Arkusz oddany: {m.XRight[seat]}/{LessonMatch.XCount}. Za mało, oblane."
                : at >= LessonMatch.XCount ? "Schowaj telefon i poczekaj, aż nikt nie patrzy."
                : at >= m.XOpen ? $"Pytanie {at + 1} po zapisie na tablicy lub za {Mathf.Max(0, Mathf.CeilToInt(at * 22f - (LessonMatch.Duration - m.Left)))} s."
                : G.X.Known ? $"Pytanie {at + 1}/{LessonMatch.XCount}: jest podpowiedź. Puść PPM i kliknij LPM, żeby ją przepisać."
                : !m.Holds(seat, at) ? $"Pytanie {at + 1}/{LessonMatch.XCount}: nie ma go w Twoim telefonie. Szeptem zapytaj kolegów   ·   1–4 zaznacz A–D"
                : $"Pytanie {at + 1}/{LessonMatch.XCount}   ·   trzymaj PPM, żeby ściągać   ·   1–4 strzelasz sam";
        }
        else _xInfo.Text = "";
    }
}
