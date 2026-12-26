using Godot;
using System;
using System.Collections.Generic;

namespace OstatniaLawka;

internal sealed partial class ClassLink
{
    // Dźwięk jest ulotny. Przy zatkanym łączu zachowujemy miejsce na stan gry.
    const byte VoiceTag = 0xD4;
    public event Action<int,byte[]>? VoiceReceived;
    public void SendVoice(byte[] frame)
    {
        if (Seat < 0 || Match.Stage != LessonMatch.Phase.Playing || Match.Over || frame.Length != VoiceCodec.PacketSize) return;
        byte[] packet = new byte[frame.Length+3];
        packet[0] = VoiceTag;
        packet[1] = _round;
        packet[2] = (byte)Seat;
        frame.CopyTo(packet,3);
        if (Host) Weigh(Seat,frame);
        Relay(packet,null);
    }

    void Relay(byte[] packet, Connection? source)
    {
        foreach (var target in _connections)
        {
            // Szeptu nie dostaje ten, kto siedzi za daleko (poza pierwszymi 0,2 s, zanim wiadomo, że to szept). Oszczędza to łącze gospodarza.
            if (Host && !Reaches(packet[2],Array.IndexOf(_roles,target.Id))) continue;
            if (target == source || target.Closing || Host && target.Id == 0) continue;
            var ws = target.Socket;
            if (ws.GetReadyState() == WebSocketPeer.State.Open && ws.GetCurrentOutboundBufferedAmount() < 2000 &&
                target.Delay < 0.7f)     // dane stoją w tunelu: głos tylko opóźniałby stan gry
                ws.Send(packet);
        }
    }

    void Hear(Connection c,byte[] packet)
    {
        if (packet.Length != VoiceCodec.PacketSize+3 || packet[1] != _round || Match.Stage != LessonMatch.Phase.Playing ||
            Match.Over || c.VoiceBudget < 1) return;
        int sender = Host ? Array.IndexOf(_roles,c.Id) : packet[2];
        if ((uint)sender > Lecturer || sender == Seat || !Occupied(sender)) return;
        c.VoiceBudget--;
        if (Host)
        {
            packet[2] = (byte)sender;
            Weigh(sender,packet.AsSpan(3));
            Relay(packet,c);
        }
        if (!Host || Reaches(sender,Seat)) VoiceReceived?.Invoke(sender,packet[3..]);
    }

    // Głośność liczy gospodarz z samego dźwięku. Miernik należy do osoby, więc zna jej poziom także po zmianie miejsca.
    readonly Dictionary<int,VoiceMeter> _meters = new();
    readonly float[] _voiceGap = new float[Lecturer+1];
    readonly short[] _weigh = new short[VoiceCodec.Samples];

    void Weigh(int seat,ReadOnlySpan<byte> frame)
    {
        if (!VoiceCodec.Decode(frame,_weigh)) return;
        if (!_meters.TryGetValue(_roles[seat],out var meter)) _meters[_roles[seat]] = meter = new VoiceMeter();
        meter.Feed(_weigh,_voiceGap[seat] > 0.3f);
        _voiceGap[seat] = 0f;
        if (meter.Level >= Speech.Silent) Match.SpeechHear(seat,meter.Loud);
    }

    bool Reaches(int from,int to) => from == to || (uint)from > Lecturer || (uint)to > Lecturer || !_meters.TryGetValue(_roles[from],out var meter)
        || meter.Level < -90f || meter.Level >= Speech.Silent && meter.Fresh || Match.InEarshot(from,to,meter.Loud);

    public void SelectLesson(int level, bool coop)
    {
        if (!Host || Match.Stage == LessonMatch.Phase.Playing || (uint)level >= Levels.All.Length) return;
        coop = level == LessonMatch.Gym || coop && level != LessonMatch.Reading;
        if (coop && !Match.Coop)
        {
            int free = Array.IndexOf(_roles,0,0,Lecturer);
            if (free < 0 && Occupied(Lecturer)) return;
            if (free >= 0) _roles[free] = _roles[Lecturer];
            _roles[Lecturer] = -1;
        }
        if (!coop && Match.Coop)
        {
            _roles[Lecturer] = 1;
            _roles[Seat] = 0;
        }
        Match.SetLesson(level,coop);
        Match.Stage = LessonMatch.Phase.Lobby;
        Refresh();
    }
}

internal sealed partial class LessonMatch
{
    public bool Coop;
    public byte Course;
    public byte Level;
    // Mapy: sala (z aulą), biblioteka, boisko, wigilia. Level to numer w Levels.All i wynika z mapy i ustawień sali.
    public const byte Reading = 2, Gym = 3;
    public static readonly byte Eve = (byte)Array.FindIndex(Levels.All, l => l.Where == Place.Party), Exam = (byte)Array.FindIndex(Levels.All, l => l.Exam);
    public const int Maps = 4;
    public int Map => Level == Reading ? 1 : Level == Gym ? 2 : Level == Eve ? 3 : 0;
    public bool Special => Map != 0;
    // Ustawienia sali z lobby. Wydarzenia: bit 0 gość, 1 lista obecności, 2 awaria rzutnika, 3 światło. Częstość: 0 brak, 1 rzadko, 2 zwykle, 3 często.
    public byte EventMask = 15, EventRate = 2;
    public bool SnitchOn = true;
    /// Sala z zadaniem i jednym urządzeniem (0 brak, albo Mechanika, Termodynamika, Automatyka).
    public static int RoomLevel(bool exam, int device) => exam ? Exam : device;
    public void SetLesson(int level,bool coop)
    {
        Level = (byte)level;
        ExamMode = Level == Exam;
        Coop = Level == Gym || coop && Level != Reading;     // WF prowadzi zawsze AI, bibliotekę zawsze człowiek
        Course = Level is 1 or 4 or 5 ? Level : (byte)0;
        if (Special || Coop) Rival = false;
        if (Special) Aula = false;
    }
}
