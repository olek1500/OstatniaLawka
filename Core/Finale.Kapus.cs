using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Scenka przed Termodynamiką: podsłuchana wizyta Kapusia w gabinecie dr. Entropii.
public partial class Finale
{
    Gabinet? _gabinet;
    Action? _kapusDone;

    public void PlayKapus(Action done)
    {
        G_.ResetFor(Levels.All[Levels.FirstSnitch]);    // woła też ClearKapus, więc done zapisuje się dopiero potem
        Calm();
        _kapusDone = done;
        _gabinet = new Gabinet { Name = "Gabinet" };
        AddChild(_gabinet);
        _gabinet.Build();
        G_.Room.Visible = false;                 // razem z salą znika jej słońce
        Cam.Environment = _gabinet.Env;
        G.F.Fade = _fadeGoal = 1f;
        G.F.Bars = _barsGoal = 1f;
        _script = Informer(_gabinet).GetEnumerator();
        G_.SetPhase(GamePhase.Ending);
        G_.Students.StageCast(false, false, false);
        G_.Teacher.Stage(TeacherStage.Off);
        Cam.Current = true;
    }

    /// Bezpieczne w każdej chwili, także gdy scenki nie było.
    void ClearKapus()
    {
        _kapusDone = null;
        if (_gabinet == null) return;
        _gabinet.Visible = false;
        _gabinet.QueueFree();
        _gabinet = null;
        Cam.Environment = null;
        G_.Room.Visible = true;                  // na WF chowa ją z powrotem Game.ResetAll
    }

    void TickKapus(float dt)
    {
        if (_gabinet == null) return;
        _gabinet.Tick(dt);
        G.S.TeacherHead = Gabinet.ProfHead;
        G.S.TeacherPos = Gabinet.ProfFeet;
        G.S.Teacher = TeacherState.Writing;
        G.F.RookAt = Gabinet.KidHead;
    }

    float Entropia(string what, float seconds)
    {
        Bus.RaiseFinaleSaid(G.Level.Look.Name, what);
        Bus.RaiseTeacherSaid(what);
        float t = Mathf.Max(seconds, Voices.Length(Voices.Teacher(what)) + 0.3f);
        _gabinet?.Speak(Gabinet.Prof, t - 0.45f);
        return t;
    }

    float Kapus(string what, float seconds)
    {
        G.F.RookAt = Gabinet.KidHead;
        Bus.RaiseFinaleSaid("Kapuś", what);
        Bus.RaiseStudentSaid(what);
        float t = Mathf.Max(seconds, Voices.Length(Voices.Student(what)) + 0.3f);
        _gabinet?.Speak(Gabinet.Kid, t - 0.3f);
        return t;
    }

    static Vector3 Gab(float x, float y, float z) => Gabinet.World(new Vector3(x, y, z));

    /// Cięcie na a i od razu powolny najazd na b.
    void Drift(Vector3 a, Vector3 b, Vector3 look, float fovA, float fovB, float rate)
    {
        Cut(a, look, fovA);
        Shot(b, look, fovB, rate);
    }

    /// Kamera cały czas stoi po stronie drzwi (+X), więc Entropia i Kapuś nie zamieniają się stronami.
    IEnumerable<float> Informer(Gabinet room)
    {
        // podsłuch: z korytarza przez szparę widać najpierw lampkę, potem ich obu
        Cut(Gab(3.60f, 1.38f, -0.42f), Gab(0f, 1.10f, -0.06f), 40f);
        Shot(Gab(2.52f, 1.32f, -0.30f), Gab(0f, 1.08f, -0.04f), 40f, 1.15f);
        Bus.RaiseFinaleCue("kapus_start");
        G.F.Hint = Keys;
        Fade(0f, 0.7f);
        yield return 2.5f;
        yield return Entropia("Ilu?", 1.3f);

        // zza ramienia Entropii
        Drift(Gab(0.79f, 1.42f, -1.52f), Gab(0.76f, 1.38f, -1.40f), Gab(0.02f, 1.09f, 0.60f), 33f, 29f, 0.7f);
        yield return Kapus("Czterech na pewno. Dwóch podejrzewam.", 3.1f);

        Drift(Gab(0.42f, 1.22f, 0.42f), Gab(0.39f, 1.23f, 0.34f), Gab(0f, 1.31f, -0.74f), 31f, 27f, 1.1f);
        yield return Entropia("Nazwiska?", 1.5f);

        // okulary, duma, laptop
        Hush();
        room.Act(GabinetAct.Excel);
        Drift(Gab(0.66f, 1.27f, -0.50f), Gab(0.60f, 1.25f, -0.42f), Gab(0.08f, 1.05f, 0.56f), 38f, 35f, 0.8f);
        yield return 0.7f;
        Bus.RaiseFinaleCue("kapus_laptop");
        yield return Kapus("Przygotowałem Excela.", 2.2f);

        // dowód rzeczowy
        Hush();
        room.Act(GabinetAct.Read);
        Drift(Gab(0.34f, 1.03f, -0.27f), Gab(0.37f, 1.01f, -0.20f), Gab(0.38f, 0.880f, 0.285f), 32f, 31f, 1f);
        yield return 2.8f;

        // Entropia czyta, podnosi wzrok i bez słowa sięga pod teczkę
        Drift(Gab(1.50f, 1.18f, 0.06f), Gab(1.32f, 1.14f, 0.02f), Gab(0f, 1.05f, -0.36f), 36f, 32f, 0.9f);
        yield return 0.8f;
        room.Act(GabinetAct.Reach);
        yield return 1f;

        // z miejsca Kapusia: kartka jedzie prosto na kamerę, ocena jest pod dłonią
        room.Act(GabinetAct.Slide);
        Bus.RaiseFinaleCue("kapus_kartka");
        Cut(Gab(0.12f, 0.96f, 0.44f), Gab(-0.02f, 0.80f, -0.12f), 38f);
        Shot(Gab(0.05f, 1.03f, 0.38f), Gab(-0.02f, Slab, 0.09f), 36f, 2.1f);
        yield return Gabinet.SlideTime;
        room.Act(GabinetAct.Reveal);
        Bus.RaiseFinaleCue("kapus_ocena");
        Drift(Gab(0.01f, 1.12f, 0.34f), Gab(0.01f, 1.10f, 0.33f), Gab(-0.02f, Slab, 0.105f), 32f, 31f, 1.8f);
        yield return 1.4f;

        // pauza
        room.Act(GabinetAct.Verdict);
        Drift(Gab(0.32f, 1.17f, -0.24f), Gab(0.27f, 1.16f, -0.14f), Gab(0f, 1.13f, 0.60f), 30f, 27f, 0.9f);
        yield return 1.6f;
        Drift(Gab(0.36f, 1.22f, 0.36f), Gab(0.34f, 1.23f, 0.30f), Gab(0f, 1.31f, -0.76f), 27f, 25f, 1f);
        yield return 0.9f;
        Drift(Gab(0.30f, 1.18f, -0.26f), Gab(0.28f, 1.17f, -0.20f), Gab(-0.04f, 1.12f, 0.58f), 33f, 31f, 0.9f);
        yield return Kapus("Umawialiśmy się na trzy i pół.", 2.4f);

        // koniec konsultacji
        Hush();
        room.Act(GabinetAct.Lamp);
        Drift(Gab(1.55f, 1.40f, -0.06f), Gab(1.62f, 1.41f, -0.06f), Gab(0f, 0.99f, -0.05f), 41f, 41f, 0.8f);
        yield return Gabinet.ClickAt;
        Bus.RaiseFinaleCue("kapus_lampa");
        yield return 0.7f;
        foreach (float t in Dark(0.3f)) yield return t;

        var done = _kapusDone;
        ClearKapus();                            // zeruje _kapusDone, więc done nie padnie drugi raz
        done?.Invoke();
    }

    const float Slab = 0.762f;                   // wysokość kartki na blacie
}
