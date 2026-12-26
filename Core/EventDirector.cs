using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// Losuje i prowadzi zdarzenia na lekcji. Naraz trwa najwyżej jedno. Pierwszy w kolejce Tick, bo zeruje Mods.
public sealed class EventDirector : IModule
{
    readonly Game _g;
    readonly Dictionary<string, GameEvent> _all = new();
    float _wait;
    int _count;
    string _last = "";
    bool _running, _inspected;

    public EventDirector(Game g) => _g = g;

    public void Build()
    {
        foreach (var e in new GameEvent[]
        {
            new PhoneEvent(), new StudentQuestionEvent(), new LatecomerEvent(), new RadioEvent(), new DraughtEvent(), new PowerCutEvent(),
            new PigeonEvent(), new QuizEvent(), new SlidesEvent(), new KettleEvent(), new SensorEvent(), new AnswerEvent(), new InspectionEvent(),
            new CopierEvent(), new RoundEvent(), new WaferEvent(), new CarolEvent(),
        })
        {
            e.G_ = _g;
            _all[e.Id] = e;
        }
    }

    public IEnumerable<string> Ids => _all.Keys;

    public void ResetForLevel(LevelConfig cfg)
    {
        Stop();
        _count = 0;
        _last = "";
        _inspected = false;
        _wait = G.Rand(8f, 13f);
        G.S.Mod.Reset();
    }

    /// Kończy to, co trwa, i przywraca zwykłe zasady.
    public void Stop()
    {
        var e = G.Event;
        G.Event = null;
        G.EventWarn = G.EventLeft = 0f;
        G.S.Mod.Reset();
        if (e == null) return;
        if (_running) e.End();
        _running = false;
        Bus.RaiseEventEnded(e);
    }

    public void Force(string id)
    {
        Stop();
        Announce(_all[id]);
    }

    void Announce(GameEvent e)
    {
        G.Event = e;
        G.EventWarn = e.Warn;
        G.EventLeft = e.Length;
        _running = false;
        Bus.RaiseEventWarned(e);
    }

    GameEvent? Pick()
    {
        var cfg = G.Level;
        if (cfg.Signature != "" && _count % 2 == 0) return _all[cfg.Signature];
        float sum = 0;
        foreach (var (id, w) in cfg.Events) if (id != _last) sum += w;
        if (sum <= 0) return null;
        float r = G.Rand(0f, sum);
        foreach (var (id, w) in cfg.Events)
        {
            if (id == _last) continue;
            r -= w;
            if (r <= 0f) return _all[id];
        }
        return null;
    }

    public void Tick(float dt)
    {
        var s = G.S;
        s.Mod.Reset();
        if (s.Phase != GamePhase.Playing) { if (G.Event != null) Stop(); return; }

        if (G.Event is { } e)
        {
            if (G.EventWarn > 0f)
            {
                G.EventWarn -= dt;
                if (G.EventWarn > 0f) return;
                // Prowadzący zajęty graczem: zdarzenie czeka, aż skończy.
                if (!e.CanStart(_g)) { G.EventWarn = 0.25f; return; }
                G.EventWarn = 0f;
                _running = true;
                e.Time = 0f;
                e.Done = false;
                e.Begin();
                Bus.RaiseEventStarted(e);
            }
            e.Time += dt;
            G.EventLeft = Mathf.Max(0f, e.Length - e.Time);
            e.Tick(dt);
            if (e.Time >= e.Length || e.Done) { Stop(); _wait = G.Rand(8f, 14f); }
            return;
        }

        // Hospitacja nie jest losowa: przychodzi po jednej trzeciej lekcji, gdy tylko nic innego nie trwa.
        if (G.Level.Inspector && !_inspected && s.TimeLeft < Inspection.Arrive * G.Level.Duration)
        {
            _inspected = true;
            Announce(_all["hospitacja"]);
            return;
        }

        _wait -= dt;
        if (_wait > 0f || s.TimeLeft < 14f || s.GoalReached) return;
        var next = Pick();
        if (next == null || !next.CanStart(_g)) { _wait = 1f; return; }
        _count++;
        _last = next.Id;
        Announce(next);
    }
}
