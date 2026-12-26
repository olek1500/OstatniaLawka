using Godot;

namespace OstatniaLawka;

/// Zdarzenie losowe. Logika jest tutaj, a obraz i ruch robią metody modułów (Teacher, Students, Room, Smoke).
/// Na egzaminie (G.X.On) część zdarzeń mówi co innego, ale działa tak samo.
public abstract class GameEvent
{
    internal Game G_ = null!;
    public float Time;
    public bool Done;

    public abstract string Id { get; }
    public abstract string Title { get; }
    /// Rada dla gracza, jedno krótkie zdanie.
    public abstract string Hint { get; }
    /// true = okazja, false = zagrożenie.
    public abstract bool Good { get; }
    public virtual float Warn => 1.5f;
    public abstract float Length { get; }

    /// Czy świat na to pozwala (np. prowadzący nie stoi właśnie nad graczem).
    public virtual bool CanStart(Game g) => g.Teacher.Interruptible;
    public abstract void Begin();
    public virtual void Tick(float dt) { }
    /// Wołane zawsze, także przy przerwaniu lekcji. Musi posprzątać.
    public abstract void End();
}

public sealed class PhoneEvent : GameEvent
{
    public override string Id => "telefon";
    public override string Title => "Komuś dzwoni telefon";
    public override string Hint => G.X.On ? "Komisja szuka winnego. To nie Ty!" : "Prowadzący szuka winnego.";
    public override bool Good => true;
    public override float Warn => 0.6f;
    public override float Length => 6f;
    public override void Begin() => G_.Teacher.Focus(G_.Students.StartPhone(Length), Length, G.Level.Say(Id, "Czyj to telefon?"));
    public override void End() { G_.Students.StopPhone(); G_.Teacher.EndFocus(); }
}

public sealed class StudentQuestionEvent : GameEvent
{
    static int _next;                 // kolejna rozmowa z Talks, żeby się nie powtarzały jedna po drugiej
    (string Ask, string Reply) _talk;
    float _replyAt;                   // kiedy prowadzący odpowie, -1 = już powiedział
    /// Pytanie jest nagrane, więc między kwestiami nie trzeba podkładać mamrotania.
    public bool Voiced { get; private set; }
    public override string Id => "pytanie";
    public override string Title => G.X.On ? "Ktoś dopytuje o treść zadania" : "Ktoś zadaje długie pytanie";
    public override string Hint => G.X.On ? "Komisja tłumaczy tylko jemu." : "Prowadzący tłumaczy tylko jemu.";
    public override bool Good => true;
    public override float Warn => 1f;
    public override float Length => 8f;
    public override void Begin()
    {
        var at = G_.Students.StartQuestion(Length);
        G_.Teacher.Focus(at, Length);
        Talk();
    }

    void Talk()
    {
        var all = G.Level.Talks;
        _talk = all[_next++ % all.Length];
        var clip = Voices.Student(_talk.Ask);
        Voiced = clip != null;
        _replyAt = Time + (Voiced ? Voices.Length(clip) + 0.45f : 2.9f);
        Bus.RaiseStudentSaid(_talk.Ask);
    }

    public override void Tick(float dt)
    {
        if (_replyAt < 0f || Time < _replyAt) return;
        _replyAt = -1f;
        Bus.RaiseTeacherSaid(_talk.Reply);
    }
    public override void End() { G_.Students.StopQuestion(); G_.Teacher.EndFocus(); }
}

public sealed class LatecomerEvent : GameEvent
{
    public override string Id => "spozniony";
    public override string Title => "Wchodzi spóźnialski";
    public override string Hint => "Wszyscy patrzą na drzwi.";
    public override bool Good => true;
    public override float Warn => 0.8f;
    public override float Length => 7f;
    public override void Begin()
    {
        G_.Room.SetDoor(true);
        G_.Students.StartLatecomer();
        G_.Teacher.Focus(Layout.DoorPos, Length, G.Level.Say(Id, "Zaczęliśmy kwadrans temu."));
    }
    public override void Tick(float dt)
    {
        if (Time > 1.6f) G_.Room.SetDoor(false);
        // Prowadzący odprowadza go wzrokiem tylko do połowy sali, inaczej zobaczyłby gracza.
        var p = G_.Students.LatecomerPos;
        G_.Teacher.MoveFocus(new Vector3(p.X, 1.4f, Mathf.Min(p.Z, 0.5f)));
    }
    public override void End() { G_.Room.SetDoor(false); G_.Teacher.EndFocus(); }
}

public sealed class RadioEvent : GameEvent
{
    static readonly string[] Lines =
    {
        "Uwaga, uwaga. Właściciel granatowego opla proszony jest o przestawienie opla.",
        "Dziekanat jest dziś nieczynny. Jutro również.",
        "Znaleziono czapkę. Czapka jest do odebrania. To wszystko.",
        "Winda jest czynna. Prosimy nie korzystać.",
        "Stołówka informuje, że zupa była wczoraj.",
        "Student, który pożyczył projektor, proszony jest o film.",
        "Szukamy właściciela gołębia. Gołąb szuka kanapki.",
        "Uwaga, próbny alarm. Prosimy próbnie wyjść.",
        "Przypominamy o zakazie palenia. Ostatnia ławka wie.",
    };
    public override string Id => "radiowezel";
    public override string Title => "Radiowęzeł";
    public override string Hint => "Nikt nie usłyszy kaszlu ani okna.";
    public override bool Good => true;
    public override float Warn => 0.8f;
    public override float Length => 9f;
    public override bool CanStart(Game g) => true;
    public override void Begin() { G_.Room.SetSpeaker(true); Bus.RaiseAnnounced(Lines[G.Rng.Next(Lines.Length)]); }
    public override void Tick(float dt) => G.S.Mod.NoiseMask = 1f;
    public override void End() => G_.Room.SetSpeaker(false);
}

public sealed class CopierEvent : GameEvent
{
    public override string Id => "ksero";
    public override string Title => "Ktoś włączył ksero";
    public override string Hint => "Wyje na pół czytelni. Bulgocz do woli!";
    public override bool Good => true;
    public override float Warn => 1.2f;
    public override float Length => 9f;
    public override bool CanStart(Game g) => true;
    public override void Begin() => G_.Reading.SetCopier(true);
    public override void Tick(float dt) => G.S.Mod.NoiseMask = 1f;
    public override void End() => G_.Reading.SetCopier(false);
}

public sealed class RoundEvent : GameEvent
{
    public override string Id => "obchod";
    public override string Title => "Obchód czytelni";
    public override string Hint => "Idzie do Ciebie. Książka w regał ją zawróci!";
    public override bool Good => false;
    public override float Warn => 2.4f;
    public override float Length => 17f;
    public override void Begin() { Done = false; G_.Desk.Lap(); Bus.RaiseTeacherSaid("Sprawdzę, kto tu naprawdę czyta."); }
    public override void Tick(float dt) => Done = G.L.Task != LibTask.Round;
    public override void End() => G_.Desk.EndFocus();
}

public sealed class WaferEvent : GameEvent
{
    public override string Id => Party.Id;
    public override string Title => "Opiekun idzie z opłatkiem";
    public override string Hint => "Do Ciebie. Schowaj wszystko i życz mu zdrowia.";
    public override bool Good => false;
    public override float Warn => 2.2f;
    public override float Length => 15f;
    public override void Begin() { Done = false; G_.Host.Visit(); Bus.RaiseTeacherSaid(G.Level.Say(Id, "Jeszcze ostatnia ławka. Idę z opłatkiem.")); }
    public override void Tick(float dt) => Done = !G.P.After;
    public override void End() { if (G.P.After) G_.Host.EndFocus(); }
}

public sealed class CarolEvent : GameEvent
{
    public override string Id => "koleda";
    public override string Title => "Wszyscy śpiewają kolędę";
    public override string Hint => "Opiekun dyryguje z zamkniętymi oczami. Teraz!";
    public override bool Good => true;
    public override float Warn => 1.4f;
    public override float Length => 9f;
    public override void Begin() => G_.Host.Carol(Length);
    public override void Tick(float dt) => G.S.Mod.NoiseMask = 1f;
    public override void End() => G_.Host.EndFocus();
}

public sealed class DraughtEvent : GameEvent
{
    public override string Id => "przeciag";
    public override string Title => "Przeciąg";
    public override string Hint => "Dym zaraz zniknie. Wypuszczaj!";
    public override bool Good => true;
    public override float Warn => 1.8f;
    public override float Length => 4.5f;
    public override void Begin()
    {
        G_.Room.Draught();
        G_.Smoke.Gust(1f);
        G_.Teacher.Focus(Layout.DoorPos, 3f, G.Level.Say(Id, "Proszę zamknąć te drzwi."));
    }
    public override void Tick(float dt) => G.S.Mod.SmokeDecay = 5f;
    public override void End() { G_.Room.SetDoor(false); G_.Teacher.EndFocus(); }
}

public sealed class PowerCutEvent : GameEvent
{
    public override string Id => "prad";
    public override string Title => "Awaria prądu";
    public override string Hint => G.X.On ? "Po ciemku świeci i ekran, i dioda." : "Po ciemku widać głównie diodę.";
    public override bool Good => true;
    public override float Warn => 1.2f;
    public override float Length => 10f;
    public override void Begin() { G_.Room.SetPower(false); Bus.RaiseTeacherSaid(G.Level.Say(Id, "Spokojnie. Znam to na pamięć.")); }
    public override void Tick(float dt) { G.S.Mod.Dark = 1f; G.S.Mod.Sight = 0.4f; }
    public override void End() => G_.Room.SetPower(true);
}

public sealed class PigeonEvent : GameEvent
{
    public override string Id => "golab";
    public override string Title => "Gołąb na Twoim parapecie";
    public override string Hint => G.X.On ? "Cała sala patrzy na Ciebie. Schowaj wszystko!" : "Cała sala patrzy w Twoją stronę!";
    public override bool Good => false;
    public override float Warn => 2.2f;
    public override float Length => 6f;
    public override void Begin()
    {
        G_.Room.SetPigeon(true);
        G_.Students.LookAtPoint(Layout.PigeonPos, Length);
        G_.Teacher.Focus(Layout.PigeonPos, Length, G.Level.Say(Id, "O, gołąb."));
    }
    public override void Tick(float dt) => G.S.Mod.Crowd = 0.5f * Mathf.SmoothStep(0.3f, 1f, Time);
    public override void End() { G_.Room.SetPigeon(false); G_.Teacher.EndFocus(); }
}

public sealed class QuizEvent : GameEvent
{
    public override string Id => "kartkowka";
    public override string Title => G.X.On ? "Komisja rusza w salę" : "Wyciągamy karteczki";
    public override string Hint => G.X.On ? "Zajrzy pod ławki i pociągnie nosem." : "Prowadzący chodzi między ławkami.";
    public override bool Good => false;
    public override float Warn => 2.5f;
    public override float Length => 13f;
    public override void Begin() { G_.Teacher.QuizWalk(Length); Bus.RaiseTeacherSaid(G.Level.Say(Id, "Niezapowiedziana, bo inaczej by państwo przyszli.")); }
    public override void End() => G_.Teacher.EndFocus();
}

public sealed class SlidesEvent : GameEvent
{
    public override string Id => "slajdy";
    public override string Title => "Slajdy po ciemku";
    public override string Hint => "Dym świeci w snopie. Wydychaj pod ławkę.";
    public override bool Good => true;
    public override float Warn => 1.5f;
    public override float Length => 15f;
    public override void Begin() { G_.Room.SetSlides(true); Bus.RaiseTeacherSaid("Proszę zgasić światło. Mam tylko 140 slajdów."); }
    public override void Tick(float dt)
    {
        G.S.Mod.Dark = 0.8f;
        // Razem mniej groźnie niż przy świetle (0.4 * 1.5 = 0.6), a wydech pod ławkę jest prawie bezkarny.
        G.S.Mod.Sight = 0.4f;
        G.S.Mod.SmokeVisible = 1.5f;
    }
    public override void End() => G_.Room.SetSlides(false);
}

public sealed class KettleEvent : GameEvent
{
    public override string Id => "czajnik";
    public override string Title => "Czajnik zaraz się zagotuje";
    public override string Hint => "W parze nikt nie odróżni Twojej chmury.";
    public override bool Good => true;
    public override float Warn => 2.5f;
    public override float Length => 8f;
    public override bool CanStart(Game g) => true;
    public override void Begin() => G_.Room.SetKettle(true);
    public override void Tick(float dt) => G.S.Mod.SmokeVisible = 0.25f;
    public override void End() => G_.Room.SetKettle(false);
}

public sealed class SensorEvent : GameEvent
{
    public override string Id => "czujnik";
    public override string Title => "Czujnik dymu mierzy";
    public override string Hint => "Trzymaj chmurę małą, aż przestanie pikać.";
    public override bool Good => false;
    public override float Warn => 3f;
    public override float Length => 9f;
    public override bool CanStart(Game g) => true;
    public override void Begin() { Done = false; G_.Room.SetSensor(true); }
    public override void Tick(float dt)
    {
        G.S.Mod.Sensor = true;
        if (G.S.SensorHeat < 1f) return;
        Bus.RaiseSensorAlarm();
        G_.Rules.Blame(0.30f, Rules.Alarm);
        G_.Teacher.Focus(Layout.PlayerDesk, 3.5f, "A to co ma być?");
        Done = true;
    }
    public override void End() => G_.Room.SetSensor(false);
}

public sealed class AnswerEvent : GameEvent
{
    Question _q = null!;
    float _after;
    public override string Id => "odpowiedz";
    public override string Title => "Pytanie do ostatniej ławki";
    public override string Hint => "Płuca puste, zanim otworzysz usta!";
    public override bool Good => false;
    public override float Warn => 2.4f;
    public override float Length => 9f;
    const float Limit = 6f;

    public override void Begin()
    {
        Done = false;
        _after = -1f;
        _q = Questions.Draw(G.Level.Set);
        G_.Teacher.Ask(Length);
        Bus.RaiseTeacherSaid(_q.Text);
        Bus.RaiseQuestionAsked(_q, Limit);
    }

    public override void Tick(float dt)
    {
        if (_after >= 0f) { _after += dt; Done = _after > 1.4f; return; }
        if (G.In.Answer != 0 && G.S.Duck < 0.5f && !G.S.Coughing)
        {
            if (G.S.Lung > 0.05f || G.S.Exhaling)
            {
                G_.Player.Spill();
                Finish(AnswerResult.Smoke, 0.30f, "Pan... paruje.");
            }
            else if (G.In.Answer == _q.Right) Finish(AnswerResult.Right, -0.20f, "Zgadza się. Niemożliwe, ale zgadza się.");
            else Finish(AnswerResult.Wrong, 0.12f, "Nie. Po prostu nie.");
        }
        else if (Time >= Limit) Finish(AnswerResult.Late, 0.22f, "Cisza też jest odpowiedzią. Złą.");
    }

    void Finish(AnswerResult r, float suspicion, string line)
    {
        _after = 0f;
        G_.Rules.Blame(suspicion, r == AnswerResult.Smoke ? Rules.Spoke : Rules.Silent);
        if (r == AnswerResult.Right) { G.S.Score += 60; Bus.RaiseToast("Dobra odpowiedź! +60"); }
        Bus.RaiseTeacherSaid(line);
        Bus.RaiseQuestionAnswered(r);
        G_.Teacher.EndAsk(r == AnswerResult.Right);
    }

    public override void End() { if (_after < 0f) G_.Teacher.EndAsk(false); }
}

public sealed class InspectionEvent : GameEvent
{
    public override string Id => "hospitacja";
    public override string Title => "Hospitacja";
    public override string Hint => "Prof. Komisja siada z tyłu i będzie zerkać.";
    public override bool Good => false;
    public override float Warn => 1.6f;
    public override float Length => 6f;
    public override void Begin()
    {
        G_.Inspect.Enter();
        G_.Teacher.Greet(Layout.DoorPos, 3.5f, "O, pan profesor. Zapraszam.");
    }
    // Odprowadza gościa wzrokiem tylko przez przód sali, żeby nie zahaczyć o gracza.
    public override void Tick(float dt) => G_.Teacher.MoveFocus(new Vector3(G.H.Pos.X, 1.5f, Mathf.Min(G.H.Pos.Z, -1.5f)));
    public override void End() => G_.Teacher.EndFocus();
}
