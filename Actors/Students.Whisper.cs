using Godot;

namespace OstatniaLawka;

/// Szepty kumpla z ławki obok: podpowiedzi dla początkujących na pierwszych dwóch lekcjach i raz przy pierwszym kapusiu.
/// Tylko mówi to, co i tak widać. Nie rusza G.Rand, więc przebieg lekcji zostaje ten sam.
public partial class Students
{
    const int WhisperLevels = 2;            // tyle pierwszych lekcji podpowiada
    const float WhisperGap = 8f;            // co najmniej tyle sekund między szeptami
    const float WarnGap = 3f;               // ostrzeżenie może przyjść wcześniej
    const float Close = 2.6f;               // z tylu metrów prowadzący "stoi obok"

    float _sinceWhisper, _writing;
    TeacherState _teacherWas;
    bool _saidWrite, _saidSmoke, _saidSmell, _saidLast, _saidSnitch, _clearDue;

    void ResetWhisper()
    {
        _sinceWhisper = WhisperGap;
        _writing = 0f;
        _teacherWas = TeacherState.Writing;
        _saidWrite = _saidSmoke = _saidSmell = _saidLast = _saidSnitch = _clearDue = false;
    }

    void Whisper(string line)
    {
        _sinceWhisper = 0f;
        Bus.RaiseBuddySaid(line);
    }

    void TickWhisper(float dt)
    {
        if (_net) return;                       // multiplayer: ławkę kumpla może zajmować gracz, a prowadzący usłyszałby "Teraz! Pisze!"
        var s = G.S;
        bool first = G.Level.Index < WhisperLevels, snitch = G.Level.Snitch && !G.X.On && Levels.All[G.Level.Index].Set == 2;
        if (_phase != GamePhase.Playing || Phases.Away(s.Phase) || G.B.On || G.L.On || !(first || snitch)) return;
        _sinceWhisper += dt;
        var was = _teacherWas;
        _teacherWas = s.Teacher;
        _writing = s.Teacher == TeacherState.Writing ? _writing + dt : 0f;
        if (was != TeacherState.TurningBack && s.Teacher == TeacherState.TurningBack) _clearDue = s.Suspicion < 0.4f;

        if (snitch)
        {
            if (!_saidSnitch && s.SnitchWatching) { _saidSnitch = true; Whisper("Kapuś patrzy. Udawaj, że myślisz."); }
            return;
        }

        bool vape = s.VapeRaise > 0.4f || s.Inhaling || s.Exhaling;
        if (_sinceWhisper >= WarnGap && vape)
        {
            if (s.Teacher is TeacherState.Walking or TeacherState.Investigating && s.TeacherPos.DistanceTo(Layout.PlayerDesk) < Close) { Whisper("Zwariowałeś? Stoi obok!"); return; }
            if (s.Teacher == TeacherState.Pausing && was == TeacherState.Writing) { Whisper("Chowaj, odwraca się!"); return; }
        }
        if (_sinceWhisper < WhisperGap || s.Teacher != TeacherState.Writing || _writing < 0.5f) return;

        if (!_saidSmoke && s.Smoke > 0.55f && !s.Fanning) { _saidSmoke = true; Whisper("Machaj tym zeszytem!"); }
        else if (!_saidSmell && s.Smell > 0.5f) { _saidSmell = true; Whisper("Ty, czuć na pół sali."); }
        else if (!_saidLast && s.Goal > 0.8f && !s.GoalReached) { _saidLast = true; Whisper("Dawaj, został ostatni."); }
        else if (!_saidWrite && !vape && s.Lung < 0.05f) { _saidWrite = true; Whisper("Teraz! Pisze!"); }
        else if (_clearDue && !vape) { _clearDue = false; Whisper("Dobra, czysto."); }
    }
}
