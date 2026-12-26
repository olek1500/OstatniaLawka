using Godot;
using System;
using S = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Egzamin w multiplayerze: samo ściąganie. Prowadzący pisze pytania na tablicy (każda 1/10 tablicy odsłania kolejne),
/// studenci ściągają z telefonu i stawiają krzyżyki. O postępie, dowodach i wyniku decyduje gospodarz.
internal sealed partial class LessonMatch
{
    public const int XSlice = 48, XCount = ExamState.Count, XPass = ExamState.Pass;
    // akcje (ClassLink.Act): telefon 0/1, krzyżyk = pytanie * 4 + (litera - 1), pisanie 0/1
    public const byte ActPhone = 30, ActMark = 31, ActWrite = 32;
    const float XProof = 3f;                 // tyle sekund donos kapusia trzyma dowód po schowaniu telefonu

    public readonly bool[] XPhone = new bool[Seats], XWrite = new bool[Seats], XFail = new bool[Seats];
    public readonly byte[] XAt = new byte[Seats], XRight = new byte[Seats];
    public readonly byte[,] XKey = new byte[Seats, XCount];     // 1..4 = A..D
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
            for (int k = 0; k < XCount; k++) XKey[i, k] = (byte)_rng.Next(1, 5);
        }
        XOpen = 1;
    }

    /// Zamiast Breathe: dowodem jest telefon (albo urządzenie) w ręce, a po donosie kapusia także niedawno schowany telefon.
    public void Study(Pupil p, int i, float dt)
    {
        bool seen = XPhone[i] || p.Has(Raised);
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
            if (XKey[seat, at] == mark) XRight[seat]++;
            XAt[seat]++;
        }
    }

    /// Wynik ławki do kartki lobby.
    public string ExamLine(int i)
    {
        var p = Class[i];
        string how = p.Caught ? "przyłapany na ściąganiu" : p.Done ? "zdane" : XFail[i] ? "oblane" : "nie zdążył";
        return $"Ławka {i + 1}   ·   {how}   ·   {XRight[i]}/{XAt[i]} dobrych";
    }

    // 4 x 8 bajtów na ławkę (stan, pytanie, dobre, klucz 20 bitów) + bajt odsłoniętych pytań
    public void ExamPack(byte[] b, int at,int owner)
    {
        Array.Clear(b, at, XSlice);
        for (int i = 0; i < Seats; i++)
        {
            int o = at + i * 8, key = 0;
            if (owner == i && Stage == Phase.Playing) for (int k = 0; k < XCount; k++) key |= (XKey[i, k] - 1 & 3) << 2 * k;
            b[o] = (byte)((XPhone[i] ? 1 : 0) | (XWrite[i] ? 2 : 0) | (XFail[i] ? 4 : 0));
            b[o + 1] = XAt[i];
            b[o + 2] = XRight[i];
            b[o + 3] = (byte)key; b[o + 4] = (byte)(key >> 8); b[o + 5] = (byte)(key >> 16);
        }
        b[at + 32] = (byte)XOpen;
    }

    public void ExamRead(byte[] b, int at)
    {
        for (int i = 0; i < Seats; i++)
        {
            int o = at + i * 8, key = b[o + 3] | b[o + 4] << 8 | b[o + 5] << 16;
            XPhone[i] = (b[o] & 1) != 0; XWrite[i] = (b[o] & 2) != 0; XFail[i] = (b[o] & 4) != 0;
            XAt[i] = b[o + 1];
            XRight[i] = b[o + 2];
            for (int k = 0; k < XCount; k++) XKey[i, k] = (byte)((key >> 2 * k & 3) + 1);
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
    readonly bool[] _xKeys = new bool[4];
    int _xSent;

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
        Note(link.Teacher ? "Pisz pytania na tablicy i łap ściągających. PPM wskazuje winnego."
            : "PPM telefon   ·   LPM przepisz podpowiedź   ·   1–4 zaznacz A–D", 10f);
    }

    void ExamClear()
    {
        for (int i = 0; i < Seats; i++) { _xPhones[i]?.QueueFree(); _xPhones[i] = null; }
        _xInfo?.QueueFree();
        _xInfo = null;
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
        i.Phone = free && Input.IsMouseButtonPressed(MouseButton.Right);
        i.Inhale = i.Exhale = i.Tube = i.Fan = false;
        int mark = i.Mark;
        for (int k = 0; k < 4; k++)
        {
            bool down = Input.IsPhysicalKeyPressed(Key.Key1 + k) || Input.IsPhysicalKeyPressed(Key.Kp1 + k);
            if (down && !_xKeys[k]) mark = k + 1;
            _xKeys[k] = down;
        }
        if (left && !_xLeft && x.Known) mark = x.Now;
        _xLeft = left;
        i.Mark = free && x.At < m.XOpen ? mark : 0;      // pytania spoza tablicy jeszcze nie ma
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
            for (int k = 0; k < ExamState.Count; k++) x.Key[k] = m.XKey[seat, k];   // klucz losuje gospodarz
            if (x.At >= m.XOpen && !x.Done) x.Load = 0f;                             // bez pytania nie ma podpowiedzi
            bool phone = G.S.PhoneRaise > 0.5f, write = x.Writing > 0f;
            if (phone != _xPhone) link.Act(LessonMatch.ActPhone, (byte)((_xPhone = phone) ? 1 : 0));
            if (write != _xWrite) link.Act(LessonMatch.ActWrite, (byte)((_xWrite = write) ? 1 : 0));
            for (; _xSent < x.At && _xSent < ExamState.Count; _xSent++)
                link.Act(LessonMatch.ActMark, (byte)(_xSent * 4 + Math.Clamp(x.Marks[_xSent], 1, 4) - 1));
        }

        if (_xInfo == null) return;
        _xInfo.Visible = !m.Over;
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
            _xInfo.Text = p.Caught ? "Przyłapany na ściąganiu."
                : p.Done ? "Arkusz oddany, zdane. Siedź grzecznie do końca."
                : m.XFail[seat] ? $"Arkusz oddany: {m.XRight[seat]}/{LessonMatch.XCount}. Za mało, oblane."
                : at >= LessonMatch.XCount ? "Schowaj telefon i poczekaj, aż nikt nie patrzy."
                : at >= m.XOpen ? $"Pytanie {at + 1} po zapisie na tablicy lub za {Mathf.Max(0, Mathf.CeilToInt(at * 22f - (LessonMatch.Duration - m.Left)))} s."
                : G.X.Known ? $"Pytanie {at + 1}/{LessonMatch.XCount}: jest podpowiedź. Puść PPM i kliknij LPM, żeby ją przepisać."
                : $"Pytanie {at + 1}/{LessonMatch.XCount}   ·   trzymaj PPM, żeby ściągać   ·   1–4 strzelasz sam";
        }
        else _xInfo.Text = "";
    }
}
