using System;
using Godot;

namespace OstatniaLawka;

/// WF, lewy dolny róg zamiast okna i zeszytu: podgląd boiska, wielki napis, gdzie jest gra, licznik obron i wynik meczu.
/// To główne ostrzeżenie bramkarza, więc stan widać też z koloru kartki: żółta = idą na nas, czerwona = strzał, biała = spokój (także gdy atakują nasi).
public partial class BallCard : Control
{
    public const float W = 338f, H = 236f;
    const float X = 142f, Room = W - X - 14f;
    float _warn, _shot, _joy;      // _joy: gol naszych, kartka podskakuje i gaśnie do 0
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
        _warn = _shot = _joy = 0f;
        _key = 0;
        Scale = Vector2.One;
        QueueRedraw();
    }

    /// Po akcji wszyscy jeszcze chwilę patrzą na bramkę.
    static bool Watched => G.B.Eyes > 0.25f;

    public void Tick(float dt)
    {
        var b = G.B;
        bool shot = b.Phase == PitchPhase.Shot, warn = shot || b.Phase == PitchPhase.Attack || !b.Quiet && Watched;
        _warn = MeshKit.Damp(_warn, warn ? 1f : 0f, warn ? 20f : 9f, dt);
        _shot = MeshKit.Damp(_shot, shot ? 1f : 0f, shot ? 30f : 9f, dt);
        if (b.Phase == PitchPhase.OurGoal && b.Time < 0.1f) _joy = 1f;
        else if (_joy > 0f)
        {
            _joy = Mathf.Max(0f, _joy - dt / 1.6f);
            Scale = Vector2.One * (1f + 0.07f * _joy * Mathf.Abs(Mathf.Sin(_joy * 14f)));
        }
        _map.QueueRedraw();
        int aim = ShotArrow.Up ? 2 : ShotArrow.Way, score = b.Saves + 100 * b.Conceded + 10000 * b.Scored;
        int key = HashCode.Combine(b.Phase, score, b.HeldFar, Watched, aim, (int)(_warn * 24f), (int)(_shot * 24f));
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
        PitchPhase.OurRun or PitchPhase.OurShot => "Nasi",
        PitchPhase.OurGoal => "GOOOL!",
        PitchPhase.OurMiss => G.B.HeldFar ? "Bramkarz" : "Nasi",
        _ => "Obok!",
    };

    static string Low() => G.B.Phase switch
    {
        PitchPhase.Far => "daleko",
        PitchPhase.Attack => "Ciebie!",
        PitchPhase.Shot => ShotArrow.Way < 0 ? "w lewo" : ShotArrow.Way > 0 ? "w prawo" : ShotArrow.Up ? "górą!" : "w Ciebie",
        PitchPhase.OurRun => "atakują!",
        PitchPhase.OurShot => "strzelają!",
        PitchPhase.OurGoal => "dla nas",
        PitchPhase.OurMiss => G.B.HeldFar ? "złapał" : "pudłują",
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
        bool calm = b.Quiet || !Watched && b.Phase is not (PitchPhase.Attack or PitchPhase.Shot);
        var ink = b.Phase is PitchPhase.Attack or PitchPhase.Goal ? UiKit.RedPen : b.Phase == PitchPhase.OurGoal ? UiKit.GreenPen : UiKit.Ink;      // na czerwonej kartce czytelny jest tylko granat
        int size = Mathf.Min(UiKit.FitSize(UiKit.HandBold, top, Room, 37), UiKit.FitSize(UiKit.HandBold, low, Room, 37));
        if (calm) UiKit.Highlight(this, X, 97f, UiKit.TextWidth(UiKit.HandBold, low, size), size, UiKit.GreenMarker);
        UiKit.Write(this, UiKit.HandBold, top, X, 55f, size, ink);
        UiKit.Write(this, UiKit.HandBold, low, X, 97f, size, ink);

        UiKit.Pen(this, new Vector2(X, 122f), new Vector2(W - 16f, 121f), UiKit.InkFaint, 2f, 5);
        Count("Obrony", $"{b.Saves}", 158f, UiKit.GreenPen);
        Count("Mecz", $"{b.Scored}:{b.Conceded}", 200f, b.Scored > b.Conceded ? UiKit.GreenPen : b.Scored < b.Conceded ? UiKit.RedPen : UiKit.InkSoft);
        if (b.Phase == PitchPhase.OurGoal) Cheer();
    }

    void Count(string label, string value, float y, Color ink)
    {
        UiKit.WriteIn(this, UiKit.Hand, label, X, y, 92f, 23, UiKit.Ink);
        UiKit.WriteIn(this, UiKit.HandBold, value, W - 104f, y + 2f, 88f, 32, ink.Lerp(UiKit.Ink, _shot), HorizontalAlignment.Right);
    }

    /// Gol naszych: gwiazdki obok napisu.
    void Cheer()
    {
        var gold = new Color(UiKit.Marker, 0.95f);
        UiKit.Star(this, new Vector2(W - 36f, 82f), 15f, true, gold, 2.4f);
        UiKit.Star(this, new Vector2(W - 18f, 107f), 8f, true, new Color(UiKit.GreenMarker, 0.95f), 2f);
        UiKit.Star(this, new Vector2(W - 22f, 28f), 9f, true, gold, 2f);
    }
}
