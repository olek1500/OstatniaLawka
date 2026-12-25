using Godot;

namespace OstatniaLawka;

/// Co robi hospitant. Away: jeszcze go nie ma. Enter: idzie od drzwi. Sit: siada. Notes: notuje.
/// Tell: podnosi głowę (ostrzeżenie). Watch: patrzy na gracza.
public enum InspectStep { Away, Enter, Sit, Notes, Tell, Watch }

/// Stan hospitacji. Zapisuje go tylko Inspection.
public sealed class InspectState
{
    public bool Here;                   // wszedł do sali
    public InspectStep Step;
    public float T, Length;             // czas w kroku i ile potrwa
    public float Gaze;                  // 0..1 jak bardzo patrzy na gracza
    public Vector3 Pos;                 // stopy
    public Vector3 Head;
    public Vector3 Dir = Vector3.Back;  // kierunek marszu, poziomy
}

/// Hospitacja na Automatyce: w połowie lekcji przychodzi prof. Komisja, siada w ostatnim rzędzie i co jakiś czas zerka na gracza.
public sealed class Inspection : IModule
{
    // Do strojenia
    const float Speed = 1.75f, SitTime = 1.1f, TellTime = 0.95f;
    const float NotesMin = 5.5f, NotesMax = 9.5f, WatchMin = 1.1f, WatchMax = 1.9f;

    /// Od drzwi prawą stroną sali do wolnego miejsca w ostatnim rzędzie (Layout.LateCol, LateRow).
    public static readonly Vector3 Seat = new(Layout.DeskX[Layout.LateCol], 0f, Layout.DeskZ[Layout.LateRow] + Layout.SeatBehindDesk);
    static readonly Vector3[] Path =
    {
        new(3.95f, 0f, -4f), new(3.62f, 0f, -3.9f), new(3.62f, 0f, Seat.Z + 0.1f), new(Seat.X + 0.55f, 0f, Seat.Z + 0.1f), Seat,
    };
    readonly Game _g;
    int _leg;
    bool _doorShut;

    public Inspection(Game g) => _g = g;
    public void Build() { }

    public void ResetForLevel(LevelConfig cfg)
    {
        var h = G.H;
        h.Here = false;
        h.Step = InspectStep.Away;
        h.T = h.Length = h.Gaze = 0f;
        h.Pos = Path[0];
        h.Head = Path[0] + new Vector3(0f, 1.7f, 0f);
        h.Dir = Vector3.Back;
        _leg = 1;
        _doorShut = false;
    }

    /// Wejście do sali. Woła je zdarzenie "hospitacja".
    public void Enter()
    {
        if (G.H.Here) return;
        G.H.Here = true;
        G.H.Pos = Path[0];
        _leg = 1;
        Go(InspectStep.Enter, 99f);
        _g.Room.SetDoor(true);
    }

    static void Go(InspectStep s, float length)
    {
        var was = G.H.Step;
        G.H.Step = s;
        G.H.T = 0f;
        G.H.Length = length;
        Bus.RaiseInspector(was, s);
    }

    public void Tick(float dt)
    {
        var h = G.H;
        if (!h.Here || Phases.Away(G.S.Phase)) return;
        h.T += dt;
        bool play = G.S.Phase == GamePhase.Playing;
        switch (h.Step)
        {
            case InspectStep.Enter:
            {
                var to = Path[_leg] - h.Pos;
                float d = to.Length();
                if (d > 0.01f) h.Dir = to / d;
                h.Pos += h.Dir * Mathf.Min(d, Speed * dt);
                if (!_doorShut && h.T > 1.5f) { _doorShut = true; _g.Room.SetDoor(false); }
                if (d > Speed * dt) break;
                if (++_leg >= Path.Length) { h.Pos = Seat; Go(InspectStep.Sit, SitTime); }
                break;
            }
            case InspectStep.Sit:
                if (h.T >= h.Length) Go(InspectStep.Notes, G.Rand(3.5f, 5.5f));
                break;
            case InspectStep.Notes:
                if (play && h.T >= h.Length) Go(InspectStep.Tell, TellTime);
                break;
            case InspectStep.Tell:
                if (h.T >= h.Length) Go(play ? InspectStep.Watch : InspectStep.Notes, G.Rand(WatchMin, WatchMax));
                break;
            case InspectStep.Watch:
                if (h.T >= h.Length || !play) Go(InspectStep.Notes, G.Rand(NotesMin, NotesMax));
                break;
        }
        bool looks = h.Step == InspectStep.Watch;
        h.Gaze = Mathf.MoveToward(h.Gaze, looks ? 1f : 0f, dt / (looks ? 0.18f : 0.25f));
        h.Head = h.Pos + new Vector3(0f, h.Step == InspectStep.Enter ? 1.72f : 1.30f, h.Step == InspectStep.Enter ? 0f : -0.05f);
    }
}
