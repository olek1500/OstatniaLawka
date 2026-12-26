using Godot;

namespace OstatniaLawka;

/// Multiplayer: oknem rządzi gospodarz, a sala tylko odgrywa uchylenie i trzaśnięcie z gry solo.
public partial class Classroom
{
    /// Wołać co klatkę po Tick. Otwarte okno nie zamyka się samo, zamknięte nie ma własnego zacięcia.
    public void OnlineWindow(bool open, float dt)
    {
        var s = G.S;
        s.WindowCooldown = 0f;
        if (open)
        {
            if (_win != WinState.Open)
            {
                _win = WinState.Open;
                _winT = 0f;
                _gust.Emitting = true;
                Bus.RaiseWindowToggled(true);
            }
            if (s.Phase != GamePhase.Playing) _winT += dt;      // TickWindow liczy czas tylko w trakcie gry
            _winT = Mathf.Min(_winT, OpenFor - 2f);             // nigdy nie dochodzi do samoczynnego trzaśnięcia
        }
        else if (_win == WinState.Open) _winT = OpenFor;        // następny TickWindow trzaska oknem
    }

    public void OnlineWindowOff() => ResetWindow();
}
