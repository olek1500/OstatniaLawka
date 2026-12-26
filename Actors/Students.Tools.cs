using Godot;

namespace OstatniaLawka;

/// Multiplayer: kapuś ogłuszony kulką. Czas liczy gospodarz, tutaj tylko poza i stan dla HUD-u i dźwięku.
public partial class Students
{
    bool _netStun;

    /// Wołać co klatkę po OnlineSnitch, a przed Tick. left = ile sekund jeszcze śpi według gospodarza.
    public void OnlineStun(float left, float dt)
    {
        var s = G.S;
        if (left > 0f)
        {
            if (!_netStun)
            {
                _netStun = true;
                if (s.SnitchStunned <= 0f) { _stunT = 0f; Bus.RaiseSnitchStunned(left); }   // u strzelca zrobił to już HitByPellet
            }
            s.SnitchStunned = left;
        }
        else if (_netStun) { _netStun = false; s.SnitchStunned = 0f; }
        else s.SnitchStunned = Mathf.Max(0f, s.SnitchStunned - 5f * dt);   // własne trafienie czeka na potwierdzenie gospodarza
        if (s.SnitchStunned <= 0f) return;
        _step = SnitchStep.Stunned;
        _stepT = s.SnitchStunned;
        _stunT += dt;
        _seen = 0f;
        s.SnitchWatching = false;
    }

    public void OnlineStunOff()
    {
        _netStun = false;
        G.S.SnitchStunned = 0f;
    }
}
