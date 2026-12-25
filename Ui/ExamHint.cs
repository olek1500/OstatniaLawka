using System;
using Godot;

namespace OstatniaLawka;

/// Podpowiedź przy dolnej krawędzi w czasie egzaminu: zawsze jedna rzecz do zrobienia teraz, z płuc, z rąk albo z testu.
/// Litery z telefonu nie podaje.
public partial class ExamHint : Control
{
    public const float W = 560f, H = 42f;
    string _text = "";
    bool _urgent;
    int _key;

    public ExamHint()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Reset(LevelConfig cfg)
    {
        Visible = cfg.Exam;
        _text = "";
        _urgent = false;
        _key = 0;
        QueueRedraw();
    }

    public void Tick()
    {
        _text = Hint(G.S, G.X, out _urgent);
        int key = HashCode.Combine(_text, _urgent ? (int)(Time.GetTicksMsec() / 110) % 2 : -1);
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    /// Najpierw to, co zaraz wyda gracza, potem to, co blokuje krzyżyk, na końcu zwykłe rady.
    static string Hint(GameState s, ExamState x, out bool urgent)
    {
        bool phone = s.PhoneRaise > 0.1f;
        string lungs = LungGauge.Hint(s, out urgent);
        if (urgent) return lungs;                                    // kaszel, pełne płuca, za długo wstrzymany oddech
        if (s.Watch > 0.3f && (phone || s.Inhaling))
        {
            urgent = true;
            return phone ? "Patrzy! Puść spację!" : "Patrzy! Puść LPM!";
        }
        if (s.TubeRaise > 0.5f) return "Puść 1, żeby strzelić";
        if (x.Done || x.Writing > 0f) return "";
        if (x.Pending != 0)
            return phone ? "Puść spację, żeby zaznaczyć"
                : s.VapeRaise > 0.1f ? "Schowaj vape'a, żeby zaznaczyć"
                : s.Fanning ? "Odłóż arkusz, żeby zaznaczyć"
                : s.Duck > 0.1f ? "Wyjdź spod ławki, żeby zaznaczyć" : "";
        if (x.Known) return "Wciśnij A, B, C albo D";
        if (s.Inhaling || s.Lung > 0.02f) return lungs;
        if (phone) return "Czekaj na odpowiedź...";
        if (s.Smoke > 0.4f) return lungs;
        return s.Watch < 0.05f ? "Przytrzymaj spację: telefon pod ławką" : "";
    }

    public override void _Draw()
    {
        if (_text.Length > 0) LungGauge.Slip(this, _text, 0f, _urgent, W);
    }
}
