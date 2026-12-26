using System;
using System.Linq;

namespace OstatniaLawka;

/// Co gospodarz wybrał w lobby. Wybór zostaje przy zmianie mapy i po rundzie, nawet gdy dana mapa z niego nie korzysta.
internal sealed class RoomSetup
{
    public int Map;                         // 0 sala, 1 biblioteka, 2 WF, 3 wigilia
    public bool Exam, Aula, Ai, Rival, Snitch = true;
    public byte Device, Events = 15, Rate = 2;
    public int Level => Map switch { 1 => LessonMatch.Reading, 2 => LessonMatch.Gym, 3 => LessonMatch.Eve, _ => LessonMatch.RoomLevel(Exam, Device) };
}

internal sealed partial class ClassLink
{
    public readonly RoomSetup Setup = new();
    int _led;                               // kto prowadził, zanim zastąpiło go AI

    public int People { get { int n = 0; foreach (int id in _roles) if (id > 0) n++; return n; } }
    /// Ilu uczniów mieści mapa: na WF bramkarzy jest najwyżej dwóch.
    static int Room(int level) => level == LessonMatch.Gym ? 2 : LessonMatch.Seats;
    public int Places => Room(Match.Level);
    /// Czy mapę da się teraz wybrać. Na WF prowadzi AI, więc wszyscy muszą zmieścić się na bramce.
    public bool Fits(int map) => map != 2 || People <= 2;
    public bool AiFits => People <= LessonMatch.Seats;

    /// Przenosi wybór gospodarza do meczu. Zmiana, na którą jest za dużo osób, nie przechodzi.
    public void Change(Action<RoomSetup> edit)
    {
        if (!Host || Match.Stage == LessonMatch.Phase.Playing) return;
        int map = Setup.Map;
        edit(Setup);
        if (!Fits(Setup.Map)) Setup.Map = map;
        var s = Setup;
        Switch(s.Level, s.Map == 2 || s.Ai && s.Map != 1 && AiFits);
        Match.Rival = s.Rival && !Match.Special;
        Match.Aula = s.Aula && !Match.Special;
        Match.SnitchOn = s.Snitch;
        Match.EventMask = s.Events;
        Match.EventRate = s.Rate;
    }

    bool Switch(int level, bool ai)
    {
        if (ai && People > Room(level)) return false;
        bool led = _roles[Lecturer] == -1;       // miejsca liczą się z samych ról, nie z trybu meczu
        if (ai && !led)
        {
            // Prowadzący siada na pierwszym wolnym miejscu, a gdy AI odejdzie, wraca na swoje.
            _led = _roles[Lecturer];
            if (_led != 0) _roles[Array.IndexOf(_roles, 0, 0, Lecturer)] = _led;
            _roles[Lecturer] = -1;
        }
        else if (!ai && led)
        {
            if (_led == 0 || Array.IndexOf(_roles, _led) < 0) _led = 1;
            _roles[Array.IndexOf(_roles, _led)] = 0;
            _roles[Lecturer] = _led;
        }
        Match.SetLesson(level, ai);
        Match.Stage = LessonMatch.Phase.Lobby;
        Refresh();
        return true;
    }

    /// Na bramce są tylko dwa miejsca, więc gracze z dalszych ławek przesiadają się na wolne.
    void Squeeze()
    {
        for (int i = Places; i < Lecturer; i++)
        {
            int free = Array.IndexOf(_roles, 0, 0, Places);
            if (free < 0) return;
            (_roles[free], _roles[i]) = (_roles[i], 0);
        }
    }
}
