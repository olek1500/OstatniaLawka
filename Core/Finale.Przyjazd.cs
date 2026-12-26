using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Początek gry: przyjazd Kukirinem pod uczelnię. Sama scenka, bez sterowania. Leci raz na semestr, potem pierwsza lekcja.
public partial class Finale
{
    const float FarOutside = 260f, FarInside = 90f;

    bool _chase, _track;                         // _chase: kamera jedzie razem z graczem, _track: stoi i odprowadza go wzrokiem
    Vector3 _carry;                              // przesunięcie całego kadru z hulajnogą

    public void PlayArrival()
    {
        Calm();
        G.F.Fade = _fadeGoal = 1f;
        G.F.Bars = _barsGoal = 1f;
        _script = Arrive().GetEnumerator();
        G_.SetPhase(GamePhase.Ending);
        Cam.Current = true;
    }

    /// Plac ma własne niebo i słońce, a sala ze swoim słońcem znika. Salę przywraca każdy reset gry.
    void GoOutside()
    {
        G_.Yard.Stage(true);
        G_.Room.Visible = false;
        Cam.Environment = G_.Yard.Env;
        Cam.Far = FarOutside;
    }

    void ComeInside()
    {
        _chase = _track = false;
        _carry = Vector3.Zero;
        Cam.Environment = null;
        Cam.Far = FarInside;
    }

    /// Kadr przyczepiony do hulajnogi: punkty liczą się od miejsca, w którym ona stoi.
    void Chase(Vector3 at, Vector3 look, float fov)
    {
        _chase = true;
        _track = false;
        Cut(at, look, fov);
        _carry = G_.Yard.RidePos;
    }

    void Still(Vector3 at, Vector3 look, float fov, bool track = false)
    {
        _chase = false;
        _carry = Vector3.Zero;
        Cut(at, look, fov);
        _track = track;
    }

    float Rider(string what)
    {
        float t = You(what);
        G_.Yard.Speak(t - 0.7f);
        return t;
    }

    IEnumerable<float> Arrive()
    {
        var yard = G_.Yard;
        foreach (float t in Card("Poniedziałek, 7:52", "Zajęcia o ósmej. Do uczelni dwa kilometry. Bateria 9%.", 3f)) yield return t;
        GoOutside();

        // przy krawężniku: najpierw słychać, potem widać
        yard.Act(YardAct.Ride, 84f);
        Bus.RaiseFinaleCue("przyjazd_start");
        Still(Yard.Kerb, yard.Face, 50f, true);
        G.F.Hint = Keys;
        Fade(0f, 0.8f);
        yield return 4.3f;

        // oczami gracza
        yard.Act(YardAct.Ride, 92f);
        yard.Battery(4);
        yard.Eyes(true);
        Chase(new Vector3(0f, 1.62f, 0.42f), new Vector3(0f, 1.05f, -1.58f), 56f);
        yield return 1.1f;
        yield return Rider("Cztery procent. Wystarczy, jest z górki.") + 0.3f;
        Hush();

        // z boku, z chmurą za plecami
        yard.Eyes(false);
        yard.Act(YardAct.Ride, 70f, 0.75f);
        Chase(new Vector3(-2.9f, 1.25f, -2.0f), new Vector3(0.1f, 0.98f, -0.10f), 44f);
        Shot(new Vector3(-3.1f, 0.95f, 0.10f), new Vector3(0.1f, 0.99f, 0.28f), 46f, 0.7f);
        yield return 0.5f;
        yard.Vape();
        yield return 2.9f;
        yield return Rider("Ona na prąd, ja na parę.") + 0.3f;
        Hush();

        // pod samą bramą pada bateria
        yard.Act(YardAct.Ride, 46f);
        yard.Battery(1);
        yard.Eyes(true);
        Chase(new Vector3(0f, 1.58f, 0.36f), new Vector3(0f, 1.10f, -1.64f), 54f);
        yield return Rider("Jeden procent to jeszcze nie…") - 0.4f;
        yard.Battery(0);
        Bus.RaiseFinaleCue("rozladowana");
        Hush();
        yield return 1.0f;

        // plac: rozpęd jest, hamulców nie ma
        yard.Eyes(false);
        yard.Act(YardAct.Glide);
        Still(Yard.Gate, Yard.GateLook, 44f);
        foreach (float t in Until(() => yard.Sliding, 4f)) yield return t;
        Bus.RaiseFinaleCue("hamowanie");
        yield return 0.3f;
        Still(Yard.IceSide, Yard.IceLook, 44f);
        foreach (float t in Until(() => yard.Done, 4f)) yield return t;
        Bus.RaiseFinaleCue("bach");
        yard.Act(YardAct.Buried);
        yield return 0.95f;

        // zaspa i świadek
        Still(Yard.HeapSide, Yard.HeapLook, 46f);
        Shot(Yard.HeapSide, Yard.HeapLook, 40f, 0.7f);
        yield return 2.3f;
        Still(Yard.CrowSide, Yard.CrowAt, 27f);
        yield return 0.7f;
        yard.Caw();
        Bus.RaiseFinaleCue("wrona");
        Bus.RaiseFinaleSaid("Wrona", "Kra.");
        yield return 1.5f;
        Hush();

        // wstał, więc się nie liczy
        yard.Act(YardAct.Stand);
        yard.SetClock(7, 57);
        Still(Yard.Facing, Yard.FaceAt, 40f);
        Shot(Yard.Facing, Yard.FaceAt, 35f, 0.6f);
        yield return 1.5f;
        yield return Rider("Dojechałem.") + 0.2f;
        Hush();
        Still(Yard.ClockFrom, Yard.ClockAt, 17f);
        yield return 0.4f;
        yard.SetClock(7, 58);
        yield return Rider("Za dwie ósma. Pierwszy raz przed czasem.");

        // hulajnoga zostaje, gdzie stanęła
        yard.Act(YardAct.Walk);
        Still(Yard.Behind, Yard.DoorAt, 46f);
        Shot(Yard.Behind, Yard.DoorAt, 40f, 0.6f);
        yield return 0.8f;
        G.F.RookAt = Yard.DoorAt;
        yield return Student("Portier", "Z hulajnogą nie wpuszczam.") + 0.1f;
        yield return Rider("Zaparkowałem.") - 0.6f;
        foreach (float t in Until(() => yard.Done, 3.5f)) yield return t;
        foreach (float t in Dark(1f)) yield return t;
        Bus.RaiseFinaleCue("przyjazd_stop");
        SaveData.Arrived = true;
        SaveData.Save();
        G_.StartLevel(0);
    }

    void TickArrival()
    {
        var yard = G_.Yard;
        G.F.Ride = yard.Motor;
        if (!yard.Staged) return;
        if (_chase) _carry = yard.RidePos + new Vector3(0.0012f * Mathf.Sin(_time * 41f), 0.0022f * Mathf.Sin(_time * 53f), 0f);
        if (_track) { _lookGoal = yard.RidePos + new Vector3(0f, 0.62f, 0f); _camRate = 9f; }
    }
}
