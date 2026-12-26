using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Scenka po Wigilii klasowej: gracz znajduje Sawiego na podłodze rozwalonej szatni, a wykładowcy go zabierają. Potem sklepik i egzamin.
/// To nie zakończenie, więc nie zapisuje się w SaveData.Endings.
public partial class Finale
{
    public void PlayCloakroom()
    {
        int cups = G.P.Cups[PartyPlan.Sawi];    // tyle mu dziś nalano; reset lekcji to skasuje
        G_.ResetFor(Levels.Party);
        Calm();
        G.F.Fade = _fadeGoal = 1f;
        G.F.Bars = _barsGoal = 1f;
        _script = Found(cups).GetEnumerator();
        G_.SetPhase(GamePhase.Ending);
        Cam.Current = true;
    }

    float Sawi(string what)
    {
        G.F.RookAt = G_.Cloak.Face;
        float t = Student("Sawi", what);
        G_.Cloak.Speak(Cloakroom.Sawi, t - 0.5f);
        return t;
    }

    float Lecturer(int who, string what)
    {
        G.S.TeacherHead = G_.Cloak.HeadOf(who);
        float t;
        if (who == Cloakroom.Prof) t = Prof(what);
        else
        {
            Bus.RaiseFinaleSaid(Levels.Party.Look.Name, what);
            Bus.RaiseTeacherSaid(what);
            t = Mathf.Max(Read(what), Voices.Length(Voices.Teacher(what)) + 0.6f);
        }
        G_.Cloak.Speak(who, t - 0.5f);
        return t;
    }

    /// Ile mu nalano, własnymi słowami.
    static string Poured(int cups) => cups switch
    {
        0 => "Ja mu nawet nie nalałem.",
        1 => "Nalałem mu jeden kubeczek. Jeden.",
        2 => "Nalałem mu jeden. No dobra, dwa.",
        3 => "Nalałem mu dwa. No dobra, trzy.",
        _ => "Nalałem mu trzy. No dobra, straciłem rachubę.",
    };

    IEnumerable<float> Found(int cups)
    {
        const int host = Cloakroom.Host, prof = Cloakroom.Prof;
        var cloak = G_.Cloak;
        cloak.Stage(true);
        foreach (float t in Card("Po Wigilii", "Szatnia. Kurtki leżą na podłodze. Sawi też.", 2.8f)) yield return t;
        Bus.RaiseFinaleCue("szatnia_start");
        Cut(Cloakroom.Entry, Cloakroom.MessAt, 60f);
        G.F.Hint = Keys;
        Fade(0f, 1.1f);
        yield return 2.4f;

        // idzie po kurtkę i znajduje Sawiego
        Shot(Cloakroom.Entry, cloak.Face, 50f, 1.4f);
        Walk(1.25f, Cloakroom.Closer);
        foreach (float t in Until(() => !OnFoot)) yield return t;
        if (OnFoot) Settle();
        Shot(Cloakroom.Closer, cloak.Face + new Vector3(-0.22f, 0f, 0.12f), 38f, 2f);
        yield return 1.5f;
        yield return You("Sawi. Wstawaj.");
        yield return Sawi("Nie mogę. Podłoga mnie trzyma.") + 0.2f;
        yield return Sawi("Dobra ta herbata. Z prądem.");
        Hush();
        cloak.Act(CloakAct.Come);
        yield return 0.8f;
        Shot(Cloakroom.Closer, Cloakroom.GateAt, 44f, 3.4f);
        yield return You("Ktoś idzie.") - 0.6f;

        // chowa się za kurtkami i patrzy stamtąd
        Hush();
        Cut(Cloakroom.Cover, Cloakroom.GateAt, 46f);
        Shot(Cloakroom.Cover, Cloakroom.SpotAt + new Vector3(0.1f, 0.84f, 0f), 54f, 1.1f);
        foreach (float t in Until(() => cloak.Done, 6f)) yield return t;
        cloak.Act(CloakAct.Talk);
        yield return 0.6f;
        yield return Lecturer(host, "Jest Sawi. Mówiłem, że kurtki nie chrapią.") + 0.2f;
        Shot(Cloakroom.Cover, Cloakroom.SpotAt + new Vector3(0.05f, 0.88f, 0f), 52f, 1.6f);
        yield return Lecturer(prof, "Kto wygrał, on czy szatnia?");
        yield return Lecturer(host, "Szatnia. Przez nokaut.") + 0.2f;
        yield return Lecturer(prof, "Czym on się tak urządził?");
        yield return Lecturer(host, "Herbatą z termosu. Próbowałem. Bardzo dobra.") + 0.3f;
        Shot(Cloakroom.Cover, cloak.Face + new Vector3(-0.15f, 0.06f, 0f), 23f, 2.4f);   // samo zbliżenie na niego, bez uciętych głów
        yield return Sawi("Panie doktorze, ja pana kocham.");
        Shot(Cloakroom.Cover, Cloakroom.SpotAt + new Vector3(0.05f, 0.88f, 0f), 53f, 4f);
        yield return Lecturer(host, "Ja pana też. Pan profesor bierze lewą, ja prawą.") + 0.1f;

        Hush();
        cloak.Act(CloakAct.Lift);
        Bus.RaiseFinaleCue("podnosza");
        foreach (float t in Until(() => cloak.Done, 4f)) yield return t;
        cloak.Act(CloakAct.Carry);
        Shot(Cloakroom.Cover, Cloakroom.GateAt, 40f, 0.8f);
        yield return Lecturer(prof, "Dwadzieścia dwa lata i nie umie pić.");
        yield return Sawi("Lecę!") + 0.2f;
        yield return Lecturer(prof, "Siódmego stycznia zdaje u mnie.");
        foreach (float t in Until(() => cloak.Done, 5f)) yield return t;
        Hush();

        // została czapka
        Shot(Cloakroom.After, Cloakroom.HatAt, 38f, 1.8f);
        yield return 1.8f;
        yield return You(Poured(cups)) + 0.3f;
        foreach (float t in Dark(1.1f)) yield return t;
        Bus.RaiseFinaleCue("szatnia_stop");
        cloak.Stage(false);
        foreach (float t in Card("Siódmy stycznia", "Egzamin komisyjny. Sawi przyszedł w okularach przeciwsłonecznych.", 3.4f)) yield return t;
        G_.GoOn();
    }

    /// Kroki i głosy wykładowców idą za nimi, także przez kurtki.
    void TickCloak()
    {
        var cloak = G_.Cloak;
        if (!cloak.Visible && !cloak.Staged) return;
        G.S.TeacherPos = cloak.FeetOf(Cloakroom.Host);
        G.S.Teacher = cloak.Walking ? TeacherState.Walking : TeacherState.Writing;
    }
}
