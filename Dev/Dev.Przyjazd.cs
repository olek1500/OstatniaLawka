using Godot;

namespace OstatniaLawka;

/// Testy i zrzuty sceny otwarcia: przyjazd Kukirinem.
public sealed partial class Dev
{
    void ArrivalShots()
    {
        foreach (float at in new[] { 2f, 5f, 6f, 6.6f, 7f, 7.6f, 9f, 11f, 13.5f, 14.5f, 15.5f, 16.3f, 17f, 18f, 20f, 22f, 22.7f, 23.5f, 24.5f, 25.5f, 26.2f, 26.8f, 27.2f, 27.6f, 28.5f, 30f, 31f, 32f, 33f, 34f, 35.5f, 37f, 39f, 41f, 43f, 45f, 47f, 48.5f })
            _list.Add(($"y_przyjazd_{at:00.0}", () => { Keys(); SaveData.NewRun(); Bus.RaiseUiContinue(); Sim(at); }, 0f));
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
        Check($"przyjazd trwa {n / 60} s, potem wstep do pierwszej lekcji", n is > 60 * 30 and < 60 * 60 && G.S.Phase == GamePhase.Intro && G.Level.Index == 0 && SaveData.Arrived);
        Check($"przyjazd: plac byl na scenie, silnik do {top:0.00}", staged && top is > 0.95f and <= 1.05f);
        Check($"przyjazd: dzwieki {string.Join(' ', cues)}", string.Join(' ', cues) == "przyjazd_start rozladowana hamowanie bach wrona przyjazd_stop");
        Check("po przyjezdzie wraca sala, niebo i kamera", Inside());

        _g.ToMenu(); Bus.RaiseUiContinue(); Check("drugi raz bez przyjazdu", G.S.Phase == GamePhase.Intro && G.Level.Index == 0);
        _g.ToMenu(); SaveData.NewRun(); Bus.RaiseUiContinue(); n = 0;
        while (G.S.Phase == GamePhase.Ending && n++ < 60 * 60) { if (n % 20 == 0) _g.Finale.Skip(); _g.Step(1f / 60f); }
        Check($"przyjazd przewijany trwa {n / 60} s", n < 60 * 15 && G.S.Phase == GamePhase.Intro && SaveData.Arrived && Inside());

        bool clean = true;
        foreach (float at in new[] { 1f, 6f, 10f, 17f, 25f, 28f, 36f, 46f })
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
