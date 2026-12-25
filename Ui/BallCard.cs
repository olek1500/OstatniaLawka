using System;
using Godot;

namespace OstatniaLawka;

/// WF, lewy dolny róg zamiast okna i zeszytu: podgląd boiska, wielki napis, gdzie jest gra, i licznik obron.
/// To główne ostrzeżenie bramkarza, więc stan widać też z koloru kartki: żółta = idą na nas, czerwona = strzał.
public partial class BallCard : Control
{
    public const float W = 338f, H = 236f;
    const float X = 142f, Room = W - X - 14f;
    float _warn, _shot;
    int _key;
    readonly PitchMap _map;

    public BallCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = new Vector2(W * 0.5f, H * 0.5f);
        RotationDegrees = 0.9f;
        _map = UiKit.Place(new PitchMap(), 0f, 0f, 20f, 22f, PitchMap.W, PitchMap.H);
        AddChild(_map);
    }

    public void Reset()
    {
        _warn = _shot = 0f;
        _key = 0;
        QueueRedraw();
    }

    /// Po akcji wszyscy jeszcze chwilę patrzą na bramkę.
    static bool Watched => G.B.Eyes > 0.25f;

    public void Tick(float dt)
    {
        var b = G.B;
        bool shot = b.Phase == PitchPhase.Shot, warn = shot || b.Phase == PitchPhase.Attack || b.Phase != PitchPhase.Far && Watched;
        _warn = MeshKit.Damp(_warn, warn ? 1f : 0f, warn ? 20f : 9f, dt);
        _shot = MeshKit.Damp(_shot, shot ? 1f : 0f, shot ? 30f : 9f, dt);
        _map.QueueRedraw();
        int key = HashCode.Combine(b.Phase, b.Saves, b.Conceded, Watched, ShotArrow.Way, (int)(_warn * 24f), (int)(_shot * 24f));
        if (key == _key) return;
        _key = key;
        QueueRedraw();
    }

    static string Top() => G.B.Phase switch
    {
        PitchPhase.Far => "Piłka",
        PitchPhase.Attack => "Idą na",
        PitchPhase.Shot => "STRZAŁ!",
        PitchPhase.Saved => "Obrona!",
        PitchPhase.Goal => "Gol!",
        _ => "Obok!",
    };

    static string Low() => G.B.Phase switch
    {
        PitchPhase.Far => "daleko",
        PitchPhase.Attack => "Ciebie!",
        PitchPhase.Shot => ShotArrow.Way < 0 ? "w lewo" : ShotArrow.Way > 0 ? "w prawo" : "w Ciebie",
        _ => Watched ? "patrzą..." : "spokój",
    };

    public override void _Draw()
    {
        var b = G.B;
        var r = new Rect2(0f, 0f, W, H);
        UiKit.Sheet(this, r, UiKit.Paper.Lerp(UiKit.Note, _warn).Lerp(TeacherEyes.Stare, _shot), 24f);
        if (_shot > 0.05f) DrawRect(r, new Color(UiKit.RedPen, _shot), false, 6f);
        UiKit.Tape(this, new Vector2(W * 0.5f, 0f), 88f, 26f, 0.06f);

        string top = Top(), low = Low();
        bool calm = b.Phase == PitchPhase.Far || !Watched && b.Phase is not (PitchPhase.Attack or PitchPhase.Shot);
        var ink = b.Phase is PitchPhase.Attack or PitchPhase.Goal ? UiKit.RedPen : UiKit.Ink;      // na czerwonej kartce czytelny jest tylko granat
        int size = Mathf.Min(UiKit.FitSize(UiKit.HandBold, top, Room, 37), UiKit.FitSize(UiKit.HandBold, low, Room, 37));
        if (calm) UiKit.Highlight(this, X, 97f, UiKit.TextWidth(UiKit.HandBold, low, size), size, UiKit.GreenMarker);
        UiKit.Write(this, UiKit.HandBold, top, X, 55f, size, ink);
        UiKit.Write(this, UiKit.HandBold, low, X, 97f, size, ink);

        UiKit.Pen(this, new Vector2(X, 122f), new Vector2(W - 16f, 121f), UiKit.InkFaint, 2f, 5);
        Count("Obrony", b.Saves, 158f, UiKit.GreenPen);
        Count("Wpuszczone", b.Conceded, 200f, b.Conceded > 0 ? UiKit.RedPen : UiKit.InkSoft);
    }

    void Count(string label, int n, float y, Color ink)
    {
        UiKit.WriteIn(this, UiKit.Hand, label, X, y, Room - 44f, 23, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.HandBold, $"{n}", W - 56f, y + 2f, 40f, 32, ink, HorizontalAlignment.Right);
    }
}
