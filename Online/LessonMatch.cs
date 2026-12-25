using System;

namespace OstatniaLawka;

// Zegar, postęp i wykroczenia liczy wyłącznie gospodarz.
internal sealed class LessonMatch
{
    public const int Seats = 4;
    public const float Duration = 90, BoardSeconds = 36, TaskSeconds = 7;
    public enum Phase : byte { Lobby, Playing, Results }
    public Phase Stage;
    public float Left, Board, Cooldown, Turn;
    public int Watching = -1, Report = -1, LastCall = -1;
    public bool Writing, Correct;
    public float ReportTime, CallTime;
    public readonly Pupil[] Class = { new(), new(), new(), new() };
    float _watchTime;

    public sealed class Pupil
    {
        public int Peer, First, Held;
        public float Work, Evidence, Attention;
        public bool Caught;
        public bool Done => Work >= 3 * TaskSeconds;
        public bool Active => Peer != 0 && !Caught && !Done;
        public int Task => (First + (int)(Work / TaskSeconds)) % 3 + 1;
    }

    public int Count
    {
        get
        {
            int n = 0;
            foreach (var p in Class) if (p.Peer != 0) n++;
            return n;
        }
    }
    public bool TeacherWon => Board >= BoardSeconds && !Array.Exists(Class, p => p.Peer != 0 && p.Done);

    public void Start()
    {
        if (Count == 0 || Stage == Phase.Playing) return;
        Stage = Phase.Playing;
        Left = Duration;
        Board = Cooldown = Turn = ReportTime = CallTime = _watchTime = 0;
        Watching = Report = LastCall = -1;
        Writing = Correct = false;
        foreach (var p in Class)
        {
            p.First = Random.Shared.Next(3);
            p.Held = 0;
            p.Work = p.Evidence = p.Attention = 0;
            p.Caught = false;
        }
    }

    public void Accuse(int index)
    {
        if (Stage != Phase.Playing || Writing || Turn > 0 || Cooldown > 0 ||
            (uint)index >= Seats || !Class[index].Active) return;
        var p = Class[index];
        LastCall = index;
        CallTime = 1.8f;
        Correct = p.Evidence > 0 || (Report == index && ReportTime > 0);
        Cooldown = Correct ? 1f : 3f;
        if (Correct)
        {
            p.Caught = true;
            p.Held = 0;
            if (Report == index) ReportTime = 0;
        }
    }

    public void Step(float dt, bool write)
    {
        if (Stage != Phase.Playing) return;
        if (Count == 0) { Stage = Phase.Lobby; return; }
        Left = Math.Max(0, Left - dt);
        Cooldown = Math.Max(0, Cooldown - dt);
        ReportTime = Math.Max(0, ReportTime - dt);
        CallTime = Math.Max(0, CallTime - dt);
        if (Writing && !write) Turn = 0.32f;
        Writing = write;
        Turn = Math.Max(0, Turn - dt);
        if (Writing) Board = Math.Min(BoardSeconds, Board + dt);

        _watchTime -= dt;
        if (_watchTime <= 0 || Watching < 0 || !Class[Watching].Active)
        {
            _watchTime = 3.8f;
            for (int n = 0; n < Seats; n++)
            {
                Watching = (Watching + 1) % Seats;
                if (Class[Watching].Active) break;
            }
        }
        for (int i = 0; i < Seats; i++)
        {
            var p = Class[i];
            if (!p.Active) continue;
            bool busy = p.Held == p.Task;
            p.Evidence = busy ? 0.85f : Math.Max(0, p.Evidence - dt);
            p.Attention = Math.Clamp(p.Attention + (busy && Watching == i ? dt : -dt * 1.4f), 0, 2);
            if (p.Attention >= 2)
            {
                Report = i;
                ReportTime = 2.4f;
                p.Attention = 0;
                _watchTime = 0;
            }
            if (!busy) continue;
            p.Work = Math.Min(3 * TaskSeconds, p.Work + dt);
            if (p.Done || p.Held != p.Task) p.Held = 0;
        }
        if (Left <= 0 || Array.Exists(Class, p => p.Peer != 0 && p.Done) ||
            (Board >= BoardSeconds && !Array.Exists(Class, p => p.Active)))
            Stage = Phase.Results;
    }
}
