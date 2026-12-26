using System;
using Godot;

namespace OstatniaLawka;

/// Płuca napełniane dymem i pierścień wstrzymywanego oddechu z czerwoną strefą przed atakiem kaszlu. Pod spodem podpowiedź.
public partial class LungGauge : Control
{
    public const float W = 460f, H = 204f;
    public const float BreathLimit = 4.5f, BreathDanger = 3.3f;
    const float R = 64f;
    static readonly Vector2 C = new(W * 0.5f, 76f);

    // lewy płat, wypukły, względem środka pierścienia; prawy to lustro
    static readonly Vector2[] Lobe =
    {
        new(-8f, -22f), new(-15f, -27f), new(-23f, -21f), new(-30f, -5f), new(-34f, 13f), new(-33f, 29f), new(-26f, 35f), new(-15f, 31f), new(-7f, 23f), new(-6f, 2f),
    };

    readonly Vector2[] _left = new Vector2[Lobe.Length], _right = new Vector2[Lobe.Length];
    string _hint = "";
    bool _urgent;
    int _key;
    static bool _parried;       // WF: gracz obronił już coś w skoku, więc nie trzeba mu przypominać o Spacji

    /// Na egzaminie płuca milczą: jedną, najważniejszą podpowiedź wybiera ExamHint.
    public bool Quiet;

    public LungGauge()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        for (int i = 0; i < Lobe.Length; i++)
        {
            _left[i] = C + Lobe[i];
            _right[i] = C + new Vector2(-Lobe[i].X, Lobe[i].Y);
        }
    }

    public void Reset()
    {
        Modulate = Colors.White;
        _parried = false;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        var s = G.S;
        _parried |= G.B.On && G.B.Phase == PitchPhase.Saved && G.B.Hold > 1f;       // dłuższe trzymanie piłki = obrona w skoku
        _hint = Hint(s, out _urgent);
        if (Quiet) { _hint = ""; _urgent = false; }
        bool idle = s.Lung < 0.01f && !s.Inhaling && !s.Coughing && _hint.Length == 0;
        float a = MeshKit.Damp(Modulate.A, idle && s.Mod.Dark < 0.3f ? 0.6f : 1f, 8f, dt);    // po ciemku półprzezroczysty papier gaśnie
        if (Mathf.Abs(a - Modulate.A) > 0.002f) Modulate = new Color(1f, 1f, 1f, a);

        int pulse = _urgent ? (int)(Time.GetTicksMsec() / 110) % 2 : 0;
        int key = HashCode.Combine((int)(s.Lung * 90f), (int)(s.BreathHeld * 30f), _hint, _urgent, pulse, s.Coughing);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    static string Fan => G.X.On ? "arkuszem" : G.B.On ? "rękami" : "zeszytem";       // na egzaminie leży tylko test, na bramce nic

    /// Jedna najważniejsza rzecz do zrobienia teraz.
    public static string Hint(GameState s, out bool urgent)
    {
        urgent = false;
        bool pitch = G.B.On, attack = pitch && G.B.Phase is PitchPhase.Attack or PitchPhase.Shot;
        if (s.Coughing) { urgent = true; return "Kaszel!"; }
        if (attack && s.VapeRaise > 0.35f) { urgent = true; return "Puść LPM, idą na Ciebie!"; }     // z vape'em w ręku nic nie złapie
        if (attack && s.Fanning) { urgent = true; return "Puść F, idą na Ciebie!"; }
        if (attack && ShotArrow.Jump && !_parried && !s.KeeperJump) { urgent = true; return ShotArrow.Up ? "Spacja: wyskocz!" : "Spacja: rzuć się!"; }
        if (G.L.On && Library(s, out string said, out urgent)) return said;
        if (G.P.On && Party(s, out string told, out urgent)) return told;
        if (s.Inhaling)
        {
            urgent = s.Lung > 0.97f;
            return urgent ? "Puść LPM, płuca pełne!" : "Puść LPM, kiedy wystarczy";
        }
        if (s.Exhaling) return "";
        if (s.TubeRaise > 0.5f) return "Puść 1, żeby strzelić";
        if (s.Lung > 0.02f)
        {
            urgent = s.BreathHeld > BreathDanger;
            return urgent ? "PPM: wypuść, zaraz kaszel!" : "PPM: wypuść";
        }
        if (attack && G.B.Saves + G.B.Conceded < 2 && !s.KeeperJump) return "A i D: ruch na bramce";
        if (pitch && s.Smoke > (s.GoalReached ? 0.25f : 0.4f)) return s.Fanning ? "" : $"F: machaj {Fan}";
        if (s.GoalReached) return s.Smoke >= 0.25f && !pitch ? $"F: machaj {Fan}" + (!G.Level.Online ? ", Q: okno" : G.L.On ? "" : ", W: okno") : "";
        if (s.Puffs == 0 && s.Goal < 0.01f && s.Watch < 0.05f) return "Przytrzymaj LPM: wdech";
        if (s.Smoke > 0.4f && !s.Fanning) return $"F: machaj {Fan}";
        return "";
    }

    /// Biblioteka: bulgotanie i rzut książką. false = nic szczególnego, wystarczą zwykłe podpowiedzi.
    static bool Library(GameState s, out string hint, out bool urgent)
    {
        var l = G.L;
        urgent = false;
        hint = "";
        if (l.Raise > 0.5f) hint = "Puść 1, żeby rzucić";
        else if (l.Task == LibTask.Hunt && l.Books > 0 && l.Tricks < 2) { hint = "1: rzuć książką w regały!"; urgent = true; }
        else if (s.Inhaling && s.Lung > LibraryState.BubblesFrom && s.Lung <= 0.97f && s.Mod.NoiseMask < 0.5f)
        {
            urgent = l.Noise > 0.35f;
            hint = "Bulgocze! Puść LPM";
        }
        return hint.Length > 0;
    }

    /// Wigilia: lanie z termosu. false = nic szczególnego.
    static bool Party(GameState s, out string hint, out bool urgent)
    {
        var p = G.P;
        urgent = false;
        hint = "";
        if (p.Raise > 0.3f && s.Watch > 0.25f) { hint = "Puść 1, patrzy!"; urgent = true; }
        else if (p.Pouring) { urgent = p.Fill >= PartyState.LineFrom; hint = urgent ? "Puść 1!" : "Puść 1 przy kresce"; }
        else if (s.Lung > 0.02f || s.Inhaling || s.Exhaling || s.Watch > 0.05f || s.GoalReached) return false;
        else if (p.Ready && p.Done == 0) hint = "Przytrzymaj 1: lej z termosu";
        else if (p.Done >= p.Want && s.Smoke < 0.3f) hint = "Kubeczki rozdane, został vape";
        else if (p.Vape >= 1f && s.Smoke < 0.3f && p.Ready) hint = "Buchy zrobione, lej dalej";
        return hint.Length > 0;
    }

    public override void _Draw()
    {
        var s = G.S;
        for (int i = 3; i >= 1; i--) DrawCircle(C + new Vector2(1.5f * i, 2.4f * i), R + 9f, new Color(0f, 0f, 0f, 0.08f));
        DrawCircle(C, R + 9f, UiKit.Paper);

        // pierścień oddechu, od góry zgodnie z zegarem
        const float top = -Mathf.Pi * 0.5f;
        float danger = top + Mathf.Tau * BreathDanger / BreathLimit;
        DrawArc(C, R, 0f, Mathf.Tau, 64, UiKit.InkFaint, 9f, true);
        DrawArc(C, R, danger, top + Mathf.Tau, 24, UiKit.RedSoft, 9f, true);
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Lerp(danger, top + Mathf.Tau, i / 6f);
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(C + d * (R - 5f), C + d.Rotated(0.05f) * (R + 6f), UiKit.RedPen, 2f, true);
        }
        float held = Mathf.Clamp(s.BreathHeld / BreathLimit, 0f, 1f);
        if (held > 0.005f)
        {
            float end = top + Mathf.Tau * held;
            DrawArc(C, R, top, end, 64, s.BreathHeld > BreathDanger ? UiKit.RedPen : UiKit.Ink, 9f, true);
            DrawCircle(C + new Vector2(Mathf.Cos(end), Mathf.Sin(end)) * R, 7f, s.BreathHeld > BreathDanger ? UiKit.RedPen : UiKit.Ink);
        }

        DrawLobe(_left, s.Lung);
        DrawLobe(_right, s.Lung);
        if (G.L.On)      // kreska, od której vape bulgocze
        {
            float y = Mathf.Lerp(C.Y + 35f, C.Y - 28f, LibraryState.BubblesFrom);
            for (int i = -4; i < 4; i++) DrawLine(new Vector2(C.X + i * 9.5f + 1.5f, y), new Vector2(C.X + i * 9.5f + 7.5f, y), UiKit.RedPen, 2.2f, true);
        }
        var ink = s.Coughing ? UiKit.RedPen : UiKit.Ink;
        DrawLine(C + new Vector2(0f, -42f), C + new Vector2(0f, -20f), ink, 6f, true);
        DrawLine(C + new Vector2(0f, -21f), C + new Vector2(-9f, -9f), ink, 4f, true);
        DrawLine(C + new Vector2(0f, -21f), C + new Vector2(9f, -9f), ink, 4f, true);

        if (_hint.Length > 0) Slip(this, _hint, 156f, _urgent);
    }

    void DrawLobe(Vector2[] lobe, float lung)
    {
        DrawColoredPolygon(lobe, new Color("f3cfc6"));
        if (lung > 0.02f)
        {
            float y = Mathf.Lerp(C.Y + 35f, C.Y - 28f, Mathf.Clamp(lung, 0f, 1f));
            var smoke = UiKit.ClipBelow(lobe, y);
            if (smoke.Length >= 3) DrawColoredPolygon(smoke, lung > 0.97f ? new Color("6f7c95") : UiKit.SmokeInk);
        }
        UiKit.Outline(this, lobe, G.S.Coughing ? UiKit.RedPen : UiKit.Ink, 2.4f);
    }

    /// Karteczka z podpowiedzią na środku kontrolki szerokiej na room. Na egzaminie tę samą rysuje ExamHint.
    public static void Slip(CanvasItem ci, string hint, float y, bool urgent, float room = W)
    {
        int size = UiKit.FitSize(UiKit.Hand, hint, room - 50f, 24);
        float w = UiKit.TextWidth(UiKit.Hand, hint, size) + 40f;
        bool flash = urgent && Time.GetTicksMsec() / 110 % 2 == 0;
        var r = new Rect2((room - w) * 0.5f, y, w, 42f);
        UiKit.Sheet(ci, r, urgent ? UiKit.NotePink : UiKit.Note, 0f);
        UiKit.Write(ci, UiKit.Hand, hint, r.Position.X + 20f, r.Position.Y + 29f, size, urgent && !flash ? UiKit.RedPen : UiKit.Ink);
    }
}
