using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Testy i zrzuty dalszego ciągu piwa: Gufer, impreza i wytrzeźwiałka albo zły vape i pobudka pod Grompem.
public sealed partial class Dev
{
    /// Kadry co pół sekundy, sceny lecą jednym ciągiem. --only=gufer_wodka albo gufer_piwo, a do tego opcjonalnie sekunda, np. gufer_piwo_04.
    void GuferShots()
    {
        foreach (var (name, pick) in new[] { ("gufer_wodka", 2), ("gufer_piwo", 1) })
            for (int i = 0; i < 250; i++)
            {
                float at = 0.5f * i;
                _list.Add(($"{name}_{at:000.0}", () => { if (_filmed != pick || _filmAt > at) { Pub(pick); _filmed = pick; _filmAt = 0f; } Sim(at - _filmAt); _filmAt = at; }, 0f));
            }
    }

    int _filmed;
    float _filmAt;

    /// Od wejścia do knajpy przez wybór przy Guferze: 1 zostaje przy piwie, 2 pije wódkę.
    void Pub(int answer)
    {
        Keys();
        _g.PlayFinale(EndingKind.Piwo);
        for (int f = 0; f < 60 * 90 && !_g.Finale.Choosing; f++) { if (f % 20 == 0) _g.Finale.Skip(); _g.Step(1f / 60f); }
        Sim(0.5f);
        G.In.Answer = answer;
        _g.Step(1f / 60f);
        Keys();
    }

    void RunGufer()
    {
        void Check(string what, bool ok) => GD.Print($"{(ok ? "OK  " : "BLAD")} gufer: {what} (faza={G.S.Phase}, {G.F.Big})");
        bool Home() => _g.Room.Visible && !_g.Pub.Visible && !_g.Yard.Staged && !_g.After.Staged && !_g.Sober.Staged && !_g.Rainbow.Staged && _g.Finale.Cam.Environment == null && _g.Finale.Cam.Far < 100f;
        var cues = new List<string>();
        void Heard(string id) => cues.Add(id);
        Bus.FinaleCue += Heard;

        // Leci do napisów w zwykłym tempie. Zwraca czas, a po drodze zapisuje, które plany były na scenie.
        (float seconds, string sets) Watch()
        {
            string sets = "";
            int n = 0;
            while (G.F.Music <= 0f && G.S.Phase == GamePhase.Ending && n++ < 60 * 240)
            {
                string now = _g.After.Staged ? "impreza " : _g.Sober.Staged ? "izba " : _g.Rainbow.Staged ? "tecza " : _g.Yard.Staged ? "gromp " : "";
                if (now != "" && !sets.EndsWith(now)) sets += now;
                _g.Step(1f / 60f);
            }
            return (n / 60f, sets.Trim());
        }

        void Credits(string name, EndingKind kind)
        {
            for (int f = 0; f < 60 * 60 && G.F.BigA < 0.5f; f++) { if (f % 30 == 0) _g.Finale.Skip(); _g.Step(1f / 60f); }
            Check($"{name}: karta z tytulem, zapisane, sala wrocila", G.F.Big == name && SaveData.Seen(kind) && SaveData.Finished && Home());
            _g.ToMenu();
        }

        SaveData.Endings = 0;
        cues.Clear(); Pub(2);
        var (time, sets) = Watch();
        Check($"wodka: {time:0} s, plany: {sets}", sets == "impreza izba" && time is > 45f and < 110f);
        Check($"wodka: dzwieki {string.Join(' ', cues)}", cues.Contains("impreza_start") && cues.Contains("impreza_stop") && cues.Contains("izba_start") && cues.Contains("saszetki") && cues.Contains("knajpa_stop"));
        Credits("Wytrzeźwiałka", EndingKind.Wytrzezwialka);

        cues.Clear(); Pub(1);
        (time, sets) = Watch();
        Check($"piwo: {time:0} s, plany: {sets}", sets == "tecza gromp" && time is > 70f and < 150f);
        Check($"piwo: dzwieki {string.Join(' ', cues)}", cues.Contains("rechot") && cues.Contains("teczowa_start") && cues.Contains("teczowa_stop") && cues.Contains("kasa"));
        Credits("Nowy vape", EndingKind.Piwo);

        Keys(); _g.PlayFinale(EndingKind.Piwo);
        for (int f = 0; f < 60 * 90 && !_g.Finale.Choosing; f++) _g.Step(1f / 60f);
        for (int f = 0; f < 60 * 25 && _g.Finale.Choosing; f++) _g.Step(1f / 60f);
        Sim(12f);
        Check("milczenie przy Guferze to odmowa", !_g.After.Staged && _g.Pub.Visible && G.S.Phase == GamePhase.Ending);

        // przewijanie i ucieczka w dowolnym miejscu
        foreach (var (pick, kind) in new[] { (1, EndingKind.Piwo), (2, EndingKind.Wytrzezwialka) })
        {
            SaveData.Endings = 0;
            Pub(pick);
            int n = 0;
            while (G.S.Phase != GamePhase.Menu && n++ < 60 * 120) { if (n % 20 == 0) _g.Finale.Skip(); _g.Step(1f / 60f); }
            Check($"{kind} przewijane trwa {n / 60} s", G.S.Phase == GamePhase.Menu && SaveData.Seen(kind) && Home());
            bool clean = true;
            for (float at = 1f; at < 110f; at += 7.3f)
            {
                SaveData.Endings = 0;
                Pub(pick);
                Sim(at);
                bool ends = G.F.Music > 0f || SaveData.Endings != 0;
                _g.ToMenu(); Sim(0.2f);
                clean &= G.S.Phase == GamePhase.Menu && Home() && (ends || SaveData.Endings == 0);
            }
            Check($"{kind}: Esc w trakcie wraca czysto do menu", clean);
        }
        Pub(2); Sim(20f); _g.ToMenu(); Play(0);
        Check("po przerwanej imprezie zwykla lekcja", G.S.Phase == GamePhase.Playing && _g.Player.Cam.Current && Home());
        _g.ToMenu();
        Bus.FinaleCue -= Heard;
    }
}
