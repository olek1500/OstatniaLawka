using Godot;
using System;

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
        Relay(packet,null);
    }

    void Relay(byte[] packet, Connection? source)
    {
        foreach (var target in _connections)
        {
            if (target == source || target.Closing || Host && target.Id == 0) continue;
            var ws = target.Socket;
            if (ws.GetReadyState() == WebSocketPeer.State.Open && ws.GetCurrentOutboundBufferedAmount() < 1300 &&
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
            Relay(packet,c);
        }
        VoiceReceived?.Invoke(sender,packet[3..]);
    }

    public void SelectLesson(int level, bool coop)
    {
        if (!Host || Match.Stage == LessonMatch.Phase.Playing || (uint)level >= Levels.All.Length) return;
        if (level is 2 or 3) coop = false;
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
    public bool Special => Level is 2 or 3;
    public void SetLesson(int level,bool coop)
    {
        Level = (byte)level;
        ExamMode = Level == 6;
        Coop = coop && !Special;
        Course = Level is 1 or 4 or 5 ? Level : (byte)0;
        if (Special || Coop) Rival = false;
        if (Special) Aula = false;
    }
}
