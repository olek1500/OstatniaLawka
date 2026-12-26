using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Początek gry: przyjazd Kukirinem pod uczelnię. Gracz steruje tylko w środku jazdy, gdy omija dziury. Leci raz na semestr, potem pierwsza lekcja.
public partial class Finale
{
    const float FarOutside = 260f, FarInside = 90f;

    bool _chase, _track, _loose;                 // _chase: kamera jedzie razem z graczem, _loose: ale na boki idzie luźniej, _track: stoi i odprowadza go wzrokiem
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
        _chase = _track = _loose = false;
        G.F.Marks = "";
        _carry = Vector3.Zero;
        Cam.Environment = null;
        Cam.Far = FarInside;
    }

    /// Kadr przyczepiony do hulajnogi: punkty liczą się od miejsca, w którym ona stoi.
    void Chase(Vector3 at, Vector3 look, float fov)
    {
        _chase = true;
        _track = _loose = false;
        Cut(at, look, fov);
        _carry = G_.Yard.RidePos;
    }

    void Still(Vector3 at, Vector3 look, float fov, bool track = false)
    {
        _chase = _loose = false;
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

    static readonly string[] HoleLines = { "Auć.", "Amortyzacja: brak.", "Ta była nowa.", "Czuję każdy kręg.", "Zęby na miejscu? Na miejscu." };

    /// Mini gierka: A i D omijają dziury aż pod sklep. Trafić się nie da na tyle, żeby nie dojechać.
    IEnumerable<float> DodgeHoles()
    {
        var yard = G_.Yard;
        yard.Eyes(false);
        yard.Act(YardAct.Dodge);
        Chase(new Vector3(0f, 2.9f, 4.6f), new Vector3(0f, 0.55f, -4.2f), 56f);
        _loose = true;
        _carry = yard.Trail;
        G.F.Hint = "A i D albo strzałki: omijaj dziury";
        G.F.Marks = yard.Marks;
        int hits = 0;
        float quiet = _time + Rider("Miasto obrysowało dziury. Czyli naprawione.");
        _skipSeen = false;
        while (!yard.Done && !_skipSeen)
        {
            G.F.Marks = yard.Marks;
            if (yard.Hits > hits)
            {
                hits = yard.Hits;
                Bus.RaiseFinaleCue("dziura");
                if (_time > quiet || hits == 1) quiet = _time + Rider(HoleLines[(hits - 1) % HoleLines.Length]) + 0.6f;
            }
            yield return 0f;
        }
        G.F.Marks = "";
        G.F.Hint = Keys;
        Hush();
    }

    /// Postój pod Grompem: wchodzi po energola i z nim wychodzi. Kwestia przy hamowaniu zależy od tego, jak poszło z dziurami.
    IEnumerable<float> Gromp()
    {
        var yard = G_.Yard;
        bool raced = yard.Done;                  // przewinięta mini gierka nie ma wyniku
        int hits = yard.Hits;
        yard.Act(YardAct.Stop);
        Still(Yard.ShopWide, Yard.ShopLook, 52f);
        float said = raced ? Rider(hits == 0 ? "Zero dziur. Prawko kategorii K." : hits < 4 ? "Prawie czysto. Zęby na miejscu." : "Dziur zaliczyłem więcej niż przedmiotów.") : 0f, from = _time;
        foreach (float t in Until(() => yard.Done, 6f)) yield return t;
        yield return Mathf.Max(0.1f, said - (_time - from));

        // Gromp nic nie mówi: przy drzwiach jest tylko zwykły dzwonek
        void Doors()
        {
            yard.Shop(true);
            Bus.RaiseFinaleCue("drzwi_sklepu");
        }
        yard.Act(YardAct.Enter);
        Doors();
        Still(Yard.ShopNear, Yard.ShopSign, 61f);
        Shot(Yard.ShopNear, Yard.ShopDoor, 50f, 0.7f);
        Hush();
        foreach (float t in Until(() => yard.Done, 5f)) yield return t;
        yard.Shop(false);
        yield return 0.15f;

        // w środku, oczami lodówki
        yard.Act(YardAct.Fridge);
        Still(Yard.FridgeEye, Yard.FridgeLook, 52f);
        yield return 1.3f;
        yield return Rider("Hot dog nie. Energol tak.");
        Bus.RaiseFinaleCue("kasa");
        Hush();
        yield return 0.4f;

        // i z powrotem na mróz
        yard.Act(YardAct.Leave);
        Doors();
        Still(Yard.OutFrom, Yard.OutLook, 48f);
        _skipSeen = false;
        yield return 1.3f;
        yard.Shop(false);
        if (!_skipSeen)
        {
            Shot(Yard.SipSide, Yard.SipLook, 38f, 1.5f);
            foreach (float t in Until(() => yard.Done, 5f)) yield return t;
        }
        if (!yard.Done) Still(Yard.SipSide, Yard.SipLook, 38f);      // przewinięte: od razu stoi przy hulajnodze
        yard.Act(YardAct.Gulp);
        yield return Yard.OpenAt;
        Bus.RaiseFinaleCue("puszka");
        foreach (float t in Until(() => yard.Done, 3f)) yield return t;
        yard.Swallow();
        yield return Rider("Hulajnoga cztery procent, ja sto.") + 0.3f;
        Hush();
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
        yard.Act(YardAct.Ride, 112f);
        yard.Battery(4);
        yard.Eyes(true);
        Chase(new Vector3(0f, 1.62f, 0.42f), new Vector3(0f, 1.05f, -1.58f), 56f);
        yield return 1.1f;
        yield return Rider("Cztery procent. Wystarczy, jest z górki.") + 0.3f;
        Hush();

        foreach (float t in DodgeHoles()) yield return t;
        foreach (float t in Gromp()) yield return t;

        // z boku, z chmurą za plecami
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
        if (_chase) _carry = (_loose ? yard.Trail : yard.RidePos) + new Vector3(0.0012f * Mathf.Sin(_time * 41f), 0.0022f * Mathf.Sin(_time * 53f), 0f);
        if (_track) { _lookGoal = yard.RidePos + new Vector3(0f, 0.62f, 0f); _camRate = 9f; }
    }
}
