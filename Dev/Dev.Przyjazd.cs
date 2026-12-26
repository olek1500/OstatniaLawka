using Godot;

namespace OstatniaLawka;

/// Testy i zrzuty sceny otwarcia: przyjazd Kukirinem.
public sealed partial class Dev
{
    void ArrivalShots()
    {
        void Begin() { Keys(); _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiContinue(); }
        foreach (float at in new[] { 2f, 5f, 6f, 6.6f, 7f, 7.6f, 9f, 11f, 13f, 40f, 42f, 43f, 44f, 46f, 47.5f, 48.5f, 49.5f, 50.5f, 51.5f, 52.5f, 53.5f, 54.5f, 56f, 58f, 60f, 62f, 64f, 66f, 68f, 70f, 72f, 74f })
            _list.Add(($"y_przyjazd_{at:00.0}", () => { Begin(); Sim(at); }, 0f));
        // mini gierka: dziury_ to gracz, który omija, trafienia_ to gracz, który nic nie robi; sekundy od początku omijania
        foreach (float at in new[] { 0.4f, 1.5f, 3f, 4.4f, 6f, 7.5f, 9f, 10.5f })
            _list.Add(($"y_przyjazd_dziury_{at:00.0}", () => { Begin(); ToDodge(); DriveFor(at, true); }, 0f));
        foreach (float at in new[] { 0.10f, 0.22f, 0.5f, 6f })
            _list.Add(($"y_przyjazd_trafienie_{at:0.00}", () => { Begin(); ToDodge(); while (_g.Yard.Hits == 0 && _g.Yard.Dodging) DriveFor(1f / 60f, false); DriveFor(at, false); }, 0f));
        foreach (float at in new[] { 1.8f, 4.4f, 5.4f, 6.6f, 7.6f, 8.6f, 9.2f, 10f, 11f, 12f, 13f, 14f, 15f, 16f, 16.5f, 17f, 18f, 18.4f, 19f, 20f, 21f, 23f, 25f, 28f })
            _list.Add(($"y_przyjazd_gromp_{at:00.0}", () => { Begin(); ToDodge(); DriveFor(30f, true, true); Sim(at); }, 0f));
    }

    /// Do początku omijania dziur, ze zwykłym tempem kwestii.
    void ToDodge() { for (int n = 0; n < 60 * 60 && !_g.Yard.Dodging; n++) _g.Step(1f / 60f); }

    /// Prowadzi hulajnogę przez tyle sekund. steer: omija dziury. stop: przerywa, gdy mini gierka się skończy.
    void DriveFor(float seconds, bool steer, bool stop = false)
    {
        for (float t = 0f; t < seconds && !(stop && !_g.Yard.Dodging); t += 1f / 60f)
        {
            G.In.Move = steer && _g.Yard.Dodging ? SteerClear() : 0f;
            _g.Step(1f / 60f);
        }
        G.In.Move = 0f;
    }

    /// Kierowca testowy: patrzy tylko na najbliższy rząd dziur i jedzie w najbliższe miejsce, gdzie koło się mieści.
    float SteerClear()
    {
        var at = _g.Yard.RidePos - Layout.YardOrigin;
        float row = float.MinValue, best = at.X, cost = float.MaxValue;
        foreach (var h in YardHoles.All) if (h.Z - h.Rz < at.Z + 0.1f) row = Mathf.Max(row, h.Z);
        if (row < at.Z - 9f) return 0f;
        for (float x = -1.6f; x <= 1.6f; x += 0.05f)
        {
            bool free = true;
            foreach (var h in YardHoles.All) free &= Mathf.Abs(h.Z - row) > 1.5f || Mathf.Abs(x - h.X) > h.Rx + 0.14f;
            if (!free || Mathf.Abs(x - at.X) >= cost) continue;
            cost = Mathf.Abs(x - at.X);
            best = x;
        }
        return Mathf.Clamp((best - at.X) * 7f, -1f, 1f);
    }

    void RunArrival()
    {
        void Check(string what, bool ok) => GD.Print($"{(ok ? "OK  " : "BLAD")} {what} (faza={G.S.Phase})");
        bool Inside() => !_g.Yard.Staged && !_g.Yard.Visible && _g.Room.Visible && _g.Finale.Cam.Environment == null && _g.Finale.Cam.Far < 100f && G.F.Ride == 0f;
        var cues = new System.Collections.Generic.List<string>();
        void Heard(string id) => cues.Add(id);
        Bus.FinaleCue += Heard;

        Keys(); _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiNewGame(); Sim(0.1f);
        Check("nowa gra zaczyna sie od przyjazdu", G.S.Phase == GamePhase.Ending && _g.Finale.Cam.Current && !SaveData.Arrived);
        int n = 0; float top = 0f; bool staged = false;
        while (G.S.Phase == GamePhase.Ending && n++ < 60 * 120) { _g.Step(1f / 60f); top = Mathf.Max(top, G.F.Ride); staged |= _g.Yard.Staged && !_g.Room.Visible; }
        Check($"przyjazd trwa {n / 60} s, potem wstep do pierwszej lekcji", n is > 60 * 50 and < 60 * 90 && G.S.Phase == GamePhase.Intro && G.Level.Index == 0 && SaveData.Arrived);
        Check($"przyjazd: plac byl na scenie, silnik do {top:0.00}", staged && top is > 0.95f and <= 1.05f);
        var first = _g.Player.Cam.GlobalTransform;
        _g.Step(1f / 60f);
        Check("po przyjezdzie pierwsza klatka jest juz z kamery gracza", first.Origin.DistanceTo(_g.Player.Cam.GlobalPosition) < 0.05f && first.Basis.Z.Dot(_g.Player.Cam.GlobalBasis.Z) > 0.999f);
        int bumps = cues.RemoveAll(c => c == "dziura");
        Check($"przyjazd: dzwieki {string.Join(' ', cues)}", string.Join(' ', cues) == "przyjazd_start drzwi_sklepu kasa drzwi_sklepu puszka rozladowana hamowanie bach wrona przyjazd_stop");
        Check($"dziury: bez sterowania {bumps} z {YardHoles.All.Length} i jedzie dalej", bumps is >= 3 and < 10);
        Check("po przyjezdzie wraca sala, niebo i kamera", Inside());

        // omijanie dziur: test zagląda do środka mini gierki
        _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiContinue(); ToDodge();
        string marks = G.F.Marks;
        n = 0;
        float wide = 0f;
        while (_g.Yard.Dodging && n++ < 60 * 40) { DriveFor(1f / 60f, true); wide = Mathf.Max(wide, Mathf.Abs(_g.Yard.RidePos.X - Layout.YardOrigin.X)); }
        Check($"dziury: kto omija, ma {_g.Yard.Hits} trafien w {n / 60f:0.0} s, znaczki {_g.Yard.Marks}", _g.Yard.Hits == 0 && _g.Yard.Marks.Trim('v').Trim('.') == "" && n is > 60 * 9 and < 60 * 20 && marks.Length == YardHoles.All.Length);
        Check($"dziury: hulajnoga zostaje na alei ({wide:0.00} m od osi)", wide < 1.7f);
        Sim(0.2f);
        Check("po dziurach postoj pod Grompem, znaczki znikaja", _g.Yard.Shopping && G.F.Marks == "" && G.S.Phase == GamePhase.Ending);
        float deep = 0f, back = 99f;                        // jak głęboko wszedł za próg i jak blisko hulajnogi wrócił
        bool empty = !_g.Yard.Stocked;
        for (n = 0; _g.Yard.Shopping && n < 60 * 40; n++)
        {
            _g.Step(1f / 60f);
            var me = _g.Yard.OnFoot - Layout.YardOrigin;
            deep = Mathf.Max(deep, YardShop.DoorAt.X - me.X);
            if (_g.Yard.Stocked) back = Mathf.Min(back, me.DistanceTo(YardShop.StopAt));
        }
        Check($"postoj trwa {n / 60f:0.0} s i jedzie dalej", n is > 60 * 10 and < 60 * 26 && G.S.Phase == GamePhase.Ending && !_g.Yard.Dodging);
        Check($"Gromp: wchodzi bez energola {deep:0.0} m za prog, wychodzi z energolem i wraca do hulajnogi ({back:0.0} m)", empty && deep > 3f && back < 0.6f && _g.Yard.Stocked);

        _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiContinue(); ToDodge(); DriveFor(2f, true);
        _g.Finale.Skip(); Sim(0.1f);
        Check("spacja przewija dziury od razu pod sklep", _g.Yard.Shopping && G.F.Marks == "");
        _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiContinue(); ToDodge(); DriveFor(3f, true); _g.ToMenu(); Sim(0.2f);
        Check("Esc w trakcie dziur wraca czysto do menu", G.S.Phase == GamePhase.Menu && Inside() && G.F.Marks == "" && !SaveData.Arrived);

        _g.ToMenu(); SaveData.Arrived = true; Bus.RaiseUiContinue(); Check("drugi raz bez przyjazdu", G.S.Phase == GamePhase.Intro && G.Level.Index == 0);
        _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiContinue(); n = 0;
        while (G.S.Phase == GamePhase.Ending && n++ < 60 * 60) { if (n % 20 == 0) _g.Finale.Skip(); _g.Step(1f / 60f); }
        Check($"przyjazd przewijany trwa {n / 60} s", n < 60 * 20 && G.S.Phase == GamePhase.Intro && SaveData.Arrived && Inside());

        bool clean = true;
        foreach (float at in new[] { 1f, 6f, 10f, 17f, 25f, 30f, 36f, 43f, 50f, 54f, 62f, 70f })
        {
            _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiContinue(); Sim(at);
            clean &= G.S.Phase == GamePhase.Ending;
            _g.ToMenu(); Sim(0.2f);
            clean &= G.S.Phase == GamePhase.Menu && Inside() && !SaveData.Arrived;
        }
        Check("Esc w trakcie przyjazdu wraca czysto do menu", clean);
        Bus.FinaleCue -= Heard;
    }
}
