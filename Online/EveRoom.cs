using Godot;

namespace OstatniaLawka;

/// Haki dla Wigilii online. W zwykłej grze nic z tego nie jest wołane, a _net zostaje false.
public partial class PartyRoom
{
    bool _net;
    int _netLent;
    Vector3 _netFace;

    /// Krzesła graczy zwalniają goście, a kto podał kubeczek i na kogo patrzy sala, mówi migawka. Wołać po ResetForLevel i co klatkę.
    public void OnlineTable(int taken, int lent, Vector3 face)
    {
        _net = true;
        _netLent = lent;
        _netFace = face;
        if (!_built) return;
        for (int i = 0; i < _guests.Length; i++) _guests[i].M.Visible = (taken >> i & 1) == 0;
    }

    /// Powrót do zwykłej gry.
    public void OnlineOff()
    {
        _net = false;
        if (!_built) return;
        foreach (var g in _guests) g.M.Visible = true;
    }

    /// Kubeczki, które krążą między graczami, rysuje EveView, bo stoją przed kilkoma osobami naraz.
    void NetCups()
    {
        foreach (var c in _queue) c.Root.Visible = false;
        foreach (var c in _out) c.Root.Visible = false;
        _puddle.Visible = false;
    }
}
