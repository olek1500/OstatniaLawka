using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Dalszy ciąg piwa: Gufer pyta, czy może coś mocniejszego. Zgoda kończy się imprezą i wytrzeźwiałką,
/// odmowa pustym stolikiem, złym vapem spod krzesła, tęczową krainą i pobudką pod Grompem.
public partial class Finale
{
    bool _night;                                 // trwa któraś z obu ścieżek
    float _tilt, _dizzy;                         // przechył kadru w stopniach; 0..1 kołysanie, gdy gracz ma w czubie

    /// Zdejmuje plany z obu ścieżek i prostuje kamerę. Wołane przy każdym resecie i na początku napisów.
    void NightOver()
    {
        _tilt = _dizzy = 0f;
        if (!_night) return;
        _night = false;
        LeaveSet();
        Bus.RaiseFinaleCue("noc_stop");
    }

    /// Wchodzi na plan z własnym światłem i niebem. Sala znika razem ze swoim słońcem.
    void Enter(NightSet set, float far = FarInside)
    {
        G_.Pub.Stage(false);
        Bus.RaiseFinaleCue("knajpa_stop");
        LeaveSet();
        set.Stage(true);
        G_.Room.Visible = false;
        Cam.Environment = set.Env;
        Cam.Far = far;
    }

    void LeaveSet()
    {
        G_.After.Stage(false);
        G_.Sober.Stage(false);
        G_.Rainbow.Stage(false);
        G_.Yard.Stage(false);
        G_.Room.Visible = true;
        ComeInside();
    }

    /// Pytanie na karcie. Odpowiedź trafia do _picked: 1 to A, 2 to D. Milczenie znaczy A.
    IEnumerable<float> Ask(string question, string a, string d)
    {
        _picked = 0;
        G.F.Hint = "";
        _choiceLeft = 20f;
        Bus.RaiseFinaleChoice(new Question(question, a, d, 0), _choiceLeft);
        while (_choiceLeft > 0f) yield return 0f;
        Bus.RaiseFinaleChoice(null, 0f);
        Hush();
        G.F.Hint = Keys;
    }

    // ================= Gufer przy stole =================

    float Gufer(string what, float fov = 40f)
    {
        var head = G_.Pub.HeadOf(PubRoom.Gufer);
        Shot(G_.Pub.Seat, head.Lerp(G_.Pub.Look, 0.16f), fov, 3.2f);
        G.F.RookAt = head;
        float t = Student("Gufer", what);
        G_.Pub.Say(PubRoom.Gufer, t);
        return t;
    }

    IEnumerable<float> Stronger()
    {
        var pub = G_.Pub;
        _night = true;
        Hush();
        pub.GuferDo(GuferAct.Come);
        Shot(pub.Seat, pub.Look + new Vector3(0.62f, 0.22f, -0.3f), 46f, 1.8f);
        foreach (float t in Until(() => pub.GuferDone, 4f)) yield return t;
        pub.GuferDo(GuferAct.Offer);
        yield return Gufer("Siema. Gufer jestem.");
        yield return Pal(3, "Nie ma pana na liście studentów.");
        yield return Gufer("Na żadnej mnie nie ma.") + 0.2f;
        yield return Gufer("Może chcecie czegoś mocniejszego?", 34f);
        Shot(pub.Seat, pub.Look + new Vector3(0f, 0.14f, 0f), 50f, 2.4f);
        foreach (float t in Ask("Gufer stawia wódkę", "Zostaję przy piwie", "Polej")) yield return t;
        foreach (float t in _picked == 2 ? Vodka() : Sensible()) yield return t;
    }

    // ================= zgoda: impreza i wytrzeźwiałka =================

    IEnumerable<float> Vodka()
    {
        _kind = EndingKind.Wytrzezwialka;
        var pub = G_.Pub;
        Shot(pub.Seat, pub.HeadOf(PubRoom.Gufer).Lerp(pub.Look, 0.3f), 46f, 2.6f);
        yield return You("Jednego. Symbolicznie.");
        yield return Gufer("Pierwszy zawsze jest symboliczny.", 34f) + 0.1f;
        Hush();
        Cut(PubRoom.PourSeat, PubRoom.PourLook, 40f);
        Shot(PubRoom.PourSeat, PubRoom.PourLook, 32f, 0.6f);
        pub.PourRound();
        Bus.RaiseFinaleCue("nalewa");
        foreach (float t in Until(() => pub.Poured, 5f)) yield return t;
        Bus.RaiseFinaleCue("nalane");
        yield return 0.5f;
        foreach (float t in Dark(0.7f)) yield return t;
        G_.Pub.Stage(false);
        Bus.RaiseFinaleCue("knajpa_stop");
        foreach (float t in Card("Kilka godzin później", "Symboliczny był tylko pierwszy.", 2.8f)) yield return t;
        foreach (float t in Blur()) yield return t;
        foreach (float t in Sobering()) yield return t;
    }

    /// Krótkie zaciemnienie między urywkami: film się urywa.
    IEnumerable<float> Gap(float black = 0.28f)
    {
        foreach (float t in Dark(0.22f)) yield return t;
        yield return black;
    }

    void Party(PartyAct act, float fade = 0.25f, float tilt = 0f)
    {
        var (at, look, fov) = AfterParty.Frame(act);
        G_.After.Do(act);
        _tilt = tilt;
        Cut(at, look, fov);
        Fade(0f, fade);
    }

    /// Ktoś na imprezie: numery jak przy stole.
    float Reveler(int who, string what)
    {
        float t = Student(who == PubRoom.Gufer ? "Gufer" : PalNames[who], what);
        G_.After.Talk(who, t);
        return t;
    }

    /// Co gracz pamięta z imprezy.
    IEnumerable<float> Blur()
    {
        Enter(G_.After);
        _dizzy = 0.45f;
        Bus.RaiseFinaleCue("impreza_start");

        Party(PartyAct.Toast, 0.4f, -5f);
        foreach (float t in Until(() => G_.After.Clinked, 1.5f)) yield return t;
        Bus.RaiseFinaleCue("kieliszki");
        Student("Wszyscy", "Do dna!");
        yield return 2.2f;
        foreach (float t in Gap()) yield return t;

        _dizzy = 0.8f;
        Party(PartyAct.Dance, 0.25f, 4f);
        var (at, look, _) = AfterParty.Frame(PartyAct.Dance);
        Shot(at + new Vector3(-1.1f, -0.1f, -0.55f), look, 50f, 0.5f);
        yield return 3.6f;
        foreach (float t in Gap()) yield return t;

        Party(PartyAct.Speech, 0.25f, -7f);
        yield return 0.4f;
        yield return Reveler(3, "Ja nikomu nie powiem!");
        yield return Reveler(3, "Bo już nie pamiętam!") + 0.3f;
        foreach (float t in Gap()) yield return t;

        Party(PartyAct.Conga, 0.25f, 6f);
        yield return 2.9f;
        foreach (float t in Gap()) yield return t;

        _dizzy = 1f;
        Party(PartyAct.Cone, 0.25f, 5f);
        yield return 0.4f;
        yield return You("Skąd masz pachołek?");
        yield return Reveler(PubRoom.Gufer, "Jaki pachołek?") + 0.4f;
        foreach (float t in Gap(0.7f)) yield return t;

        // z podłogi: stoją nad nim, a za oknem robi się niebiesko
        _dizzy = 0.6f;
        Bus.RaiseFinaleCue("impreza_dalej");
        Party(PartyAct.Floor, 0.9f, 24f);
        yield return 1.0f;
        yield return Reveler(0, "Żyje?");
        yield return Reveler(3, "Oddycha. Zapisałem godzinę.");
        Bus.RaiseFinaleCue("syrena");
        yield return 0.9f;
        yield return Reveler(PubRoom.Gufer, "To chyba po nas.") + 0.5f;
        foreach (float t in Dark(1.3f)) yield return t;
        Bus.RaiseFinaleCue("impreza_stop");
        yield return 1.2f;
    }

    /// Powieki: pasy schodzą się na środku ekranu. 0 oczy otwarte, 1 zamknięte.
    IEnumerable<float> Lids(float to, float seconds)
    {
        const float open = 1f, shut = 5.2f;
        float from = G.F.Bars, goal = Mathf.Lerp(open, shut, to), start = _time;
        _skipSeen = false;
        while (_time - start < seconds && !_skipSeen)
        {
            G.F.Bars = _barsGoal = Mathf.Lerp(from, goal, Smooth((_time - start) / seconds));
            yield return 0f;
        }
        G.F.Bars = _barsGoal = goal;
    }

    IEnumerable<float> Sobering()
    {
        var room = G_.Sober;
        Enter(room);
        room.Do(SoberAct.Lie);
        Bus.RaiseFinaleCue("izba_start");
        _dizzy = 0.35f;
        _tilt = 6f;
        Cut(SoberRoom.Pillow, SoberRoom.CeilingAt, 62f);
        G.F.Bars = _barsGoal = 5.2f;
        G.F.Hint = "";
        Fade(0f, 0.3f);
        yield return 1.0f;

        // dwie próby otwarcia oczu
        foreach (float t in Lids(0.45f, 1.1f)) yield return t;
        yield return 0.4f;
        foreach (float t in Lids(1f, 0.7f)) yield return t;
        yield return 0.5f;
        _tilt = 2f;
        Shot(SoberRoom.Pillow, SoberRoom.WindowAt.Lerp(SoberRoom.CeilingAt, 0.12f), 58f, 1.1f);
        foreach (float t in Lids(0.12f, 1.6f)) yield return t;
        G.F.Hint = Keys;
        yield return You("Hotel?") + 0.2f;
        Shot(SoberRoom.Pillow, SoberRoom.WindowAt + new Vector3(-1.45f, 0.20f, 0f), 36f, 1.4f);
        Hush();
        yield return 3.2f;
        yield return You("Nie hotel.");

        // obok śpi Gufer
        Shot(SoberRoom.Pillow, SoberRoom.GuferAt, 48f, 1.5f);
        Hush();
        yield return 1.7f;
        float said = Student("Gufer", "Pierwszy… symboliczny…");
        room.Talk(1, said);
        yield return said + 0.3f;
        yield return You("Nigdy więcej.");

        // ręka sama wie, czego szuka
        Hush();
        _tilt = -3f;
        Shot(SoberRoom.Pillow + new Vector3(0.05f, 0.05f, 0.02f), SoberRoom.TableAt, 58f, 2f);
        yield return 0.9f;
        room.Do(SoberAct.Reach);
        yield return 0.7f;
        Bus.RaiseFinaleCue("klepie");
        yield return 0.45f;
        Bus.RaiseFinaleCue("kubek");
        yield return SoberRoom.GrabAt - 1.15f;
        Bus.RaiseFinaleCue("saszetki");
        yield return 0.7f;
        Shot(SoberRoom.Pillow + new Vector3(0.05f, 0.05f, 0.02f), SoberRoom.Pillow + new Vector3(0.20f, 0.02f, -0.42f), 50f, 2.6f);
        yield return SoberRoom.ReachTime - SoberRoom.GrabAt - 0.4f;

        // z boku: siedzi na brzegu łóżka i dochodzi do siebie
        _dizzy = 0.1f;
        _tilt = 0f;
        room.Do(SoberAct.Sit);
        Cut(SoberRoom.SideFrom, SoberRoom.SideLook, 40f);
        Shot(SoberRoom.SideFrom, SoberRoom.SideLook, 34f, 0.5f);
        foreach (float t in Lids(0f, 0.3f)) yield return t;
        yield return SoberRoom.PouchAt;
        Bus.RaiseFinaleCue("saszetka");
        yield return 1.7f;
        said = You("Wódki. Nigdy więcej wódki.");
        room.Talk(0, said);
        yield return said + 0.9f;
        _musicGoal = 1f;
        foreach (float t in Dark(1.6f)) yield return t;
        foreach (float t in Credits("Gufer pozdrawia. Z łóżka obok.")) yield return t;
    }

    // ================= odmowa: sam przy stole =================

    IEnumerable<float> Sensible()
    {
        _kind = EndingKind.Piwo;
        var pub = G_.Pub;
        Shot(pub.Seat, pub.HeadOf(PubRoom.Gufer).Lerp(pub.Look, 0.3f), 46f, 2.6f);
        yield return You("Zostaję przy piwie.");
        yield return Gufer("Szanuję. U mnie jest reszta.") + 0.1f;

        // kapuś ma używanie
        yield return Pal(3, "Odmówił! Słyszeliście? Odmówił!", 34f) - 0.3f;
        pub.Mock(3.2f);
        Bus.RaiseFinaleCue("rechot");
        Shot(pub.Seat, pub.HeadOf(3), 25f, 2.2f);
        yield return 2.7f;
        yield return Pal(3, "To akurat powiem wszystkim!", 32f) - 0.2f;
        pub.Mock(2.2f);
        Bus.RaiseFinaleCue("rechot");
        yield return 1.4f;
        yield return Pal(2, "To my lecimy z Guferem. Zapłacisz, nie?") + 0.1f;

        // wszyscy wychodzą
        pub.GuferDo(GuferAct.Leave);
        pub.Go();
        Shot(pub.Seat, pub.Look + new Vector3(0.35f, 0.10f, 0f), 60f, 1.8f);
        Hush();
        yield return 3.2f;
        pub.Mock(2.5f);
        Bus.RaiseFinaleCue("rechot");
        foreach (float t in Until(() => pub.Empty, 6f)) yield return t;
        Bus.RaiseFinaleCue("sami");
        Shot(pub.Seat + new Vector3(0f, 0.05f, 0.10f), pub.Look, 62f, 0.7f);
        yield return 2.0f;
        pub.Sip();
        yield return 2.3f;
        yield return You("Przynajmniej jest cicho.") + 0.5f;
        Hush();

        // coś mruga pod krzesłem kapusia
        pub.VapeDo(VapeAct.Floor);
        Cut(PubRoom.UnderFrom, PubRoom.UnderLook, 52f);
        Shot(PubRoom.UnderFrom, PubRoom.UnderLook, 40f, 0.8f);
        yield return 0.7f;
        Bus.RaiseFinaleCue("oczy");
        yield return 1.1f;
        Bus.RaiseFinaleCue("oczy");
        yield return 0.4f;
        Cut(PubRoom.EvilFrom, PubRoom.EvilLook, 44f);
        Shot(PubRoom.EvilFrom, PubRoom.EvilLook, 34f, 0.7f);
        yield return 1.3f;
        yield return You("To nie mój. Mój nie patrzy.") + 0.2f;

        pub.VapeDo(VapeAct.Hold);
        Cut(pub.Seat, pub.Look, 50f);
        yield return 1.0f;
        yield return You("Jeden buch. Co się może stać.") + 0.1f;
        Hush();
        pub.VapeDo(VapeAct.Puff);
        yield return 0.4f;
        G.F.RookAt = pub.Seat;
        G.F.RookIn = 1f;
        yield return PubRoom.PuffIn - 0.4f;
        G.F.RookIn = 0f;
        yield return PubRoom.BlowAt - PubRoom.PuffIn;
        G.F.RookOut = 1f;
        Bus.RaiseFinaleCue("teczowieje");
        _dizzy = 0.7f;
        Shot(pub.Seat, pub.Look, 74f, 0.9f);
        yield return 1.5f;
        G.F.RookOut = 0f;
        yield return You("Czemu to smakuje na fioletowo?") + 0.2f;
        Hush();
        foreach (float t in Dark(0.6f)) yield return t;
        foreach (float t in Trip()) yield return t;
        foreach (float t in OutsideGromp()) yield return t;
    }

    // ================= tęczowa kraina =================

    void Vision(TripAct act, float fade = 0.3f, float tilt = 0f)
    {
        var (at, look, fov) = RainbowLand.Frame(act);
        G_.Rainbow.Do(act);
        _tilt = tilt;
        Cut(at, look, fov);
        Fade(0f, fade);
    }

    IEnumerable<float> Trip()
    {
        var land = G_.Rainbow;
        Enter(land, FarOutside);
        _dizzy = 0.6f;
        Bus.RaiseFinaleCue("teczowa_start");

        // lot nad drogą, pod łukami
        Vision(TripAct.Road, 0.5f, -4f);
        land.Haze(Cam.Position, (RainbowLand.Frame(TripAct.Road).look - _at).Normalized());
        Walk(6.2f, RainbowLand.Flight);
        _tilt = 6f;
        yield return 1.8f;
        yield return You("Ładnie tu.") + 1.6f;
        foreach (float t in Gap(0.1f)) yield return t;

        Vision(TripAct.Choir, 0.25f, -5f);
        _tilt = 5f;
        yield return 0.5f;
        float sung = Student("Chór Kapusiów", "Powiemy! Nie powiemy! Powiemy!");
        land.Talk(0, sung);
        yield return sung + 0.6f;
        foreach (float t in Gap(0.1f)) yield return t;

        Vision(TripAct.Rider, 0.25f, 4f);
        Shot(_at, _lookGoal + new Vector3(7f, 0.4f, 3.5f), 54f, 0.8f);
        yield return 0.8f;
        sung = Student("Gufer", "Ten też jest symboliczny!");
        land.Talk(5, sung);
        yield return sung + 0.5f;
        foreach (float t in Gap(0.1f)) yield return t;

        Vision(TripAct.Toad, 0.25f, -3f);
        Shot(_at, _lookGoal, 50f, 0.6f);
        yield return 1.0f;
        Bus.RaiseFinaleCue("kum");
        yield return Student("Ropucha", "Kum.") - 0.3f;
        yield return Student("Ropucha", "To nie twój vape.") + 0.3f;
        foreach (float t in Gap(0.1f)) yield return t;

        // wschód
        _dizzy = 1f;
        Vision(TripAct.Sun, 0.3f, 7f);
        _tilt = -5f;
        Hush();
        yield return 2.2f;
        Bus.RaiseFinaleCue("oczy");
        Shot(_at, _lookGoal, 34f, 0.7f);
        yield return Student("Zły vape", "Jeszcze jeden?") + 0.2f;
        yield return You("Nie, dzięki.") - 0.3f;
        yield return Student("Zły vape", "To nie było pytanie.") - 0.4f;
        Shot(_at, _lookGoal, 9f, 2.4f);
        foreach (float t in Dark(0.9f)) yield return t;
        Bus.RaiseFinaleCue("teczowa_stop");
        yield return 1.3f;
    }

    // ================= pobudka pod Grompem =================

    IEnumerable<float> OutsideGromp()
    {
        LeaveSet();
        var yard = G_.Yard;
        GoOutside();
        yard.SetClock(6, 5);
        yard.Act(YardAct.Wake);
        yard.Unseen(true);
        Bus.RaiseFinaleCue("mroz_start");
        _dizzy = 0.35f;
        _tilt = 9f;
        Still(Yard.WakeEye, Yard.WakeLook, 66f);
        G.F.Bars = _barsGoal = 5.2f;
        G.F.Hint = "";
        Fade(0f, 0.3f);
        yield return 0.8f;
        foreach (float t in Lids(0.5f, 0.9f)) yield return t;
        yield return 0.3f;
        foreach (float t in Lids(1f, 0.5f)) yield return t;
        yield return 0.4f;
        _tilt = 0f;
        foreach (float t in Lids(0.05f, 1.3f)) yield return t;
        G.F.Hint = Keys;
        Shot(Yard.WakeEye, Yard.ToadLook, 40f, 1.2f);
        yield return 1.4f;
        yield return Rider("My się znamy?") + 0.9f;
        Hush();

        // z boku: leży w śniegu przed wejściem, a potem wstaje i maca kieszenie
        _dizzy = 0f;
        yard.Unseen(false);
        Still(Yard.WakeSide, Yard.WakeSideLook, 50f);
        foreach (float t in Lids(0f, 0.2f)) yield return t;
        yield return 1.3f;
        yard.Act(YardAct.Rise);
        Bus.RaiseFinaleCue("wstaje");
        Shot(Yard.RiseSide, Yard.RiseLook, 42f, 1.7f);
        foreach (float t in Until(() => yard.Done, 3f)) yield return t;
        if (!yard.Done) { yield return 1.2f; Still(Yard.RiseSide, Yard.RiseLook, 42f); }
        Bus.RaiseFinaleCue("kieszenie");
        yield return 1.1f;
        yield return Rider("Gdzie mój vape?");
        yield return Rider("Nie ma. Kolegów też nie ma.") + 0.2f;
        Hush();

        // sklep otwarty od szóstej
        yard.Act(YardAct.Again);
        yard.Shop(true);
        Bus.RaiseFinaleCue("drzwi_sklepu");
        Still(Yard.ShopNear, Yard.ShopSign, 58f);
        Shot(Yard.ShopNear, Yard.ShopDoor, 50f, 0.7f);
        foreach (float t in Until(() => yard.Done, 5f)) yield return t;
        yard.Shop(false);
        yield return 0.4f;
        yard.Act(YardAct.Buy);
        Still(Yard.BuyEye, Yard.BuyLook, 46f);
        Shot(Yard.BuyEye, Yard.BuyLook, 40f, 0.8f);
        yield return Yard.TakeAt;
        Bus.RaiseFinaleCue("kasa");
        foreach (float t in Until(() => yard.Done, 2f)) yield return t;
        yield return Rider("Poproszę taki, co nie patrzy.") + 0.1f;
        Hush();

        // z powrotem na mrozie
        yard.Act(YardAct.Fresh);
        yard.Shop(true);
        Bus.RaiseFinaleCue("drzwi_sklepu");
        Still(Yard.FreshSide, Yard.FreshLook, 50f);
        yield return 1.6f;
        yard.Shop(false);
        foreach (float t in Until(() => yard.Done, 6f)) yield return t;
        Shot(Yard.FreshSide, Yard.FreshLook, 42f, 1.0f);
        yield return 0.4f;
        yard.FreshPuff();
        G.F.RookAt = Yard.FreshLook;
        yield return 0.45f;
        G.F.RookIn = 1f;
        yield return 1.05f;
        G.F.RookIn = 0f;
        yield return 0.3f;
        G.F.RookOut = 1f;
        yield return 1.3f;
        G.F.RookOut = 0f;
        yield return Rider("Biały. Dym jest biały. Dobrze.") + 0.8f;
        _musicGoal = 1f;
        foreach (float t in Dark(1.6f)) yield return t;
        foreach (float t in Credits("Stary się nie znalazł. Znajomi też nie.")) yield return t;
    }
}
