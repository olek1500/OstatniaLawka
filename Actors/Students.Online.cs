using Godot;

namespace OstatniaLawka;

/// Haki dla multiplayera. W zwykłej grze nic z tego nie jest wołane, a _net zostaje false.
public partial class Students
{
    bool _net;

    /// Ławki zajęte przez ludzi zwalniają statyści, a sala patrzy na lokalnego gracza (eye), nie na ławkę z gry solo.
    /// Wołać po każdym ResetForLevel, bo ten znów sadza całą obsadę.
    public void OnlineCast(Vector3[] taken, Vector3 eye)
    {
        _net = true;
        foreach (var a in _all)
        {
            foreach (var seat in taken)
                if (Mathf.Abs(a.Pos.X - seat.X) < 0.3f && Mathf.Abs(a.Pos.Z - seat.Z) < 0.3f) a.M.Visible = false;
            a.YawToPlayer = Facing(a, eye);
        }
    }

    /// Stan kapusia policzony przez gospodarza: krok (0 nic, 1 zapowiedź, 2 patrzy, 3 donosi), ile zostało, ile już widział i na kogo patrzy.
    public void OnlineSnitch(int step, float left, float seen, Vector3 target)
    {
        _step = step switch { 1 => SnitchStep.Tell, 2 => SnitchStep.Watch, 3 => SnitchStep.Report, _ => SnitchStep.Idle };
        _stepT = left;
        _seen = seen;
        _snitch.YawToPlayer = Facing(_snitch, target);
    }

    /// Powrót do zwykłej gry.
    public void OnlineOff()
    {
        if (!_net) return;
        _net = false;
        _step = SnitchStep.Idle;
        _stepT = G.Rand(7f, 13f);
        _seen = 0f;
        G.S.SnitchWatching = false;
        foreach (var a in _all) a.YawToPlayer = Facing(a, Layout.PlayerEye);
    }

    static float Facing(Actor a, Vector3 eye)
    {
        var d = eye - a.Pos;
        return Mathf.Abs(d.X) < 0.2f ? -172f : YawTo(a, eye);
    }
}
