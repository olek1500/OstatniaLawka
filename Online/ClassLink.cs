using Godot;
using System;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

namespace OstatniaLawka;

/// To, co gracz wysyła gospodarzowi: gesty, wzrok w stopniach, a prowadzący także pozycję (x, z).
internal struct ClassPad
{
    public byte Flags, Lung;
    public float Yaw, Pitch, Trace;
    public Vector2 Pos;
}

// Gospodarz symuluje rundę niezależnie od wybranej roli. Klient wysyła tylko gesty, wzrok i wybór miejsca.
internal sealed partial class ClassLink : IDisposable
{
    const byte Version = 11, HelloTag = 0xD5;     // powitanie [znacznik, wersja] ma stały format w każdej wersji
    const int InSize = 21, JobsAt = 39, ExamAt = JobsAt + 48, ToolsAt = ExamAt + 48, CoopAt = ToolsAt + 48, CourseAt = CoopAt + 24, SocialAt = CourseAt + 32, SpecialAt = JobsAt, Head = SocialAt + 32, Per = 10, SeqAt = Head + Per * LessonMatch.Seats, AloudAt = SeqAt + 2, Size = AloudAt + 1;
    public const int Lecturer = LessonMatch.Seats;
    readonly TcpServer _server = new();
    readonly ClassTunnel _tunnel = new();
    readonly List<Connection> _connections = new();
    readonly int[] _roles = new int[Lecturer + 1];
    readonly ClassPad[] _pads = new ClassPad[Lecturer + 1];
    public readonly LessonMatch Match = new();
    public bool Host { get; private set; }
    public int Seat { get; private set; } = -1;
    public bool Teacher => Seat == Lecturer;
    public byte Round => _round;
    public string Invite => _tunnel.Invite;
    public string ErrorText = "";
    public bool Occupied(int role) => _roles[role] != 0;
    public bool CanStart => Host && Occupied(Lecturer) && Match.Count > 0 && Match.Count <= Places;
    float _send, _opening;
    int _next = 2, _choice = -1;
    byte _round, _callSeq, _callSeat;
    string _secret = "", _url = "";
    const int Retries = 6;
    float _retryIn, _joining, _noticeT;
    int _retries;
    string _notice = "", _reason = "";
    /// Krótki komunikat dla gracza: kto wyszedł, kto ma inną wersję gry.
    public string Notice => _noticeT > 0f ? _notice : "";
    void Tell(string text) { _notice = text; _noticeT = 8f; }
    /// Stały numer gracza w pokoju, niezależny od miejsca.
    public int Person(int role) => (uint)role > Lecturer ? 0 : _roles[role];
    /// Sekundy ciszy od gospodarza (u gracza, który dołączył).
    public float Lag => !Host && _connections.Count > 0 ? _connections[0].Silence : 0f;
    public string Joining => _retries == 0 ? "Sprawdzam zaproszenie…" :
        $"Tunel jeszcze nie odpowiada. Ponawiam połączenie ({_retries}/{Retries})…";

    const float Burst = 400f, Rate = 90f;     // zwykły gracz wysyła do 45 pakietów na sekundę; zapas pokrywa kilkusekundowe zacięcie

    sealed class Connection : IDisposable
    {
        public readonly WebSocketPeer Socket = new() { InboundBufferSize = 65536, MaxQueuedPackets = 192 };
        public float VoiceBudget = 6, Budget = Burst;
        public int Id;
        public float Silence;
        public bool SentKey, Keyed, Closing;
        public byte Call;

        // Numery migawek i potwierdzenia: widać, ile danych stoi w drodze, także w buforach tunelu.
        readonly ulong[] _sentAt = new ulong[256];
        byte _sent, _acked;
        public byte Heard;
        public byte Stamp() { _sentAt[++_sent] = Time.GetTicksMsec(); return _sent; }
        public void Ack(byte seq) { if ((byte)(_sent - seq) < (byte)(_sent - _acked)) _acked = seq; }
        /// Wiek najstarszej niepotwierdzonej migawki w sekundach.
        public float Delay => _sent == _acked ? 0f : (Time.GetTicksMsec() - _sentAt[(byte)(_acked + 1)]) / 1000f;

        public void Dispose()
        {
            Socket.Close();
            Socket.Dispose();
        }
    }

    public Error Open(string? code)
    {
        Host = code == null;
        if (Host)
        {
            if (_server.Listen(0, "127.0.0.1") != Error.Ok || !_tunnel.Start(_server.GetLocalPort()))
                return Error.CantCreate;
            _roles[Lecturer] = 1;
            Seat = Lecturer;
            return Error.Ok;
        }
        if (!ClassTunnel.Parse(code!, out var url, out _secret)) return Error.InvalidParameter;
        _url = url;
        return Connect(url);
    }

    Error Connect(string url)
    {
        var c = new Connection();
        _connections.Add(c);
        return c.Socket.ConnectToUrl(url);
    }

    public void Start()
    {
        if (!CanStart || Match.Stage == LessonMatch.Phase.Playing) return;
        _round++;
        Array.Clear(_pads);
        _pads[Lecturer] = new ClassPad { Pos = LessonMatch.Spawn, Yaw = 180f };
        Match.Start();
        _send = 0;
    }

    public void Choose(int role)
    {
        if (Match.Coop && role == Lecturer) return;
        if ((uint)role > Lecturer || Match.Stage == LessonMatch.Phase.Playing || role == Seat) return;
        if (Host) Move(1, role);
        else _choice = role;
    }

    void Move(int id, int role)
    {
        if (Match.Coop && role == Lecturer || role >= Places && role != Lecturer) return;
        int old = Array.IndexOf(_roles, id);
        if (old < 0 || (Occupied(role) && id != 1)) return;
        (_roles[role], _roles[old]) = (id, _roles[role]);
        Refresh();
    }

    void Refresh()
    {
        if (Match.Stage != LessonMatch.Phase.Playing) Squeeze();
        Seat = Array.IndexOf(_roles, 1);
        for (int i = 0; i < Lecturer; i++)
            if (_roles[i] != Match.Class[i].Peer) Match.Class[i] = new LessonMatch.Pupil { Peer = _roles[i] };
        if (Match.Stage != LessonMatch.Phase.Playing || !Occupied(Lecturer) || Match.Count == 0)
            Match.Stage = LessonMatch.Phase.Lobby;
        _send = 0;
    }

    /// Prowadzący wskazuje ławkę. Rozstrzyga gospodarz; klient tylko zgłasza.
    public void Accuse(int index)
    {
        if (!Teacher || (uint)index >= Lecturer || Match.Stage != LessonMatch.Phase.Playing) return;
        if (Host) Match.Accuse(index);
        else { _callSeq++; _callSeat = (byte)(index + 1); _send = 0; }
    }

    static short Short(byte[] b, int at) => (short)(b[at] | b[at + 1] << 8);
    static int Word(byte[] b, int at) => b[at] | b[at + 1] << 8;

    static void Put(byte[] b, int at, float value)
    {
        short v = (short)Math.Clamp(MathF.Round(value), -32767f, 32767f);
        b[at] = (byte)v;
        b[at + 1] = (byte)(v >> 8);
    }

    static void PutWord(byte[] b, int at, float value)
    {
        int v = (int)Math.Clamp(MathF.Round(value), 0f, 65535f);
        b[at] = (byte)v;
        b[at + 1] = (byte)(v >> 8);
    }

    static byte Unit(float value, float scale) => (byte)Math.Clamp(MathF.Round(value * scale), 0f, 255f);

    readonly Queue<(byte Code, byte Value)> _actions = new();

    public void Act(byte code, byte value = 0)
    {
        if (Match.Stage != LessonMatch.Phase.Playing || Match.Over || Seat < 0) return;
        if (Host) Match.Action(Seat, code, value);
        else if (_actions.Count < 8) { _actions.Enqueue((code, value)); _send = 0; }
    }

    enum No : byte { None, Code, Full, Running, Closed, Version }

    const int CloseBase = 4000;

    /// Gospodarz odmawia, a powód niesie kod zamknięcia WebSocketu.
    bool Refuse(Connection c, No why)
    {
        if (why == No.Version) Tell(OldGame);
        c.Socket.Close(CloseBase + (int)why);
        c.Closing = true;
        c.Silence = 0f;
        return true;
    }

    const string OldGame = "Ktoś próbował dołączyć z inną wersją gry. Wszyscy muszą mieć tę samą.";

    static string Mismatch(int theirs) => theirs < Version
        ? "Gospodarz ma starszą wersję gry. Wszyscy muszą mieć tę samą, najnowszą wersję."
        : "Gospodarz ma nowszą wersję gry. Pobierz aktualną wersję i dołącz ponownie.";

    bool Greeted(Connection c, byte[] data)
    {
        // Odpowiadamy także innej wersji: wtedy gospodarz też dowie się o różnicy.
        bool sent = c.Socket.Send(new[] { HelloTag, Version }) == Error.Ok;
        if (data[1] == Version) return sent;
        ErrorText = Mismatch(data[1]);
        return false;
    }

    static string Reason(int code) => (No)(code - CloseBase) switch
    {
        No.Code => "Kod jest nieprawidłowy. Skopiuj całe zaproszenie jeszcze raz.",
        No.Full => "Pokój jest pełny. Mieści cztery osoby i prowadzącego.",
        No.Running => "Runda już trwa. Dołącz tym samym kodem, gdy się skończy.",
        No.Closed => "Gospodarz zamknął pokój.",
        No.Version => "Gospodarz ma inną wersję gry. Wszyscy muszą mieć tę samą.",
        _ => "",
    };

    bool Receive(Connection c, byte[] data)
    {
        if ((!Host || c.Id != 0) && data.Length > 0 && data[0] == VoiceTag)
        {
            Hear(c,data);
            return true;
        }
        if (!Host) return data.Length == 2 && data[0] == HelloTag ? Greeted(c, data) : ReadState(c, data);
        if (c.Id == 0)
        {
            if (!c.Keyed && !CryptographicOperations.FixedTimeEquals(data, Encoding.ASCII.GetBytes(_tunnel.Secret))) return Refuse(c, No.Code);
            if (c.Keyed && (data.Length != 2 || data[0] != HelloTag)) return false;
            if (c.Keyed && data[1] != Version) return Refuse(c, No.Version);
            if (Match.Stage == LessonMatch.Phase.Playing) return Refuse(c, No.Running);
            int free = Occupied(Lecturer) ? Array.IndexOf(_roles, 0) : Lecturer;
            if (free < 0) return Refuse(c, No.Full);
            if (!c.Keyed)
            {
                // Miejsce dostaje dopiero ten, kto odpowie na powitanie. Starsza gra tego nie umie i sama się rozłączy.
                c.Keyed = true;
                c.Socket.Send(new[] { HelloTag, Version });
                return true;
            }
            do _next = _next >= 250 ? 2 : _next + 1; while (Array.IndexOf(_roles, _next) >= 0);
            _roles[free] = c.Id = _next;
            Refresh();
            return true;
        }
        if (data.Length != InSize || data[0] != Version || data[2] > Lecturer + 1 || data[13] > Lecturer) return false;
        c.Heard = data[19];
        c.Ack(data[20]);
        if (data[1] != _round) return true;
        if (Match.Stage != LessonMatch.Phase.Playing)
        {
            c.Call = data[12];
            if (data[2] != 0) Move(c.Id, data[2] - 1);
            return true;
        }
        int role = Array.IndexOf(_roles, c.Id);
        if (role < 0) return false;
        _pads[role] = new ClassPad
        {
            Flags = data[3], Lung = data[14], Trace = Word(data,17) / 65535f * LessonMatch.BoardSeconds,
            Yaw = Mathf.Clamp(Short(data, 4) / 100f, -180f, 180f), Pitch = Mathf.Clamp(Short(data, 6) / 100f, -89f, 89f),
            Pos = new Vector2(Short(data, 8) / 1000f, Short(data, 10) / 1000f),
        };
        if (data[15] != 0)
        {
            Feed();
            Match.Action(role, data[15], data[16]);
        }
        if (data[12] != c.Call)
        {
            c.Call = data[12];
            if (!Match.Special && role == Lecturer && data[13] != 0)
            {
                Feed();                 // wskazanie liczy się dla wzroku z tego samego pakietu
                Match.Accuse(data[13] - 1);
            }
        }
        return true;
    }

    /// Ostatnie wejście graczy trafia do symulacji.
    void Feed()
    {
        for (int i = 0; i < Lecturer; i++)
        {
            var p = Match.Class[i];
            var pad = _pads[i];
            p.Flags = pad.Flags;
            p.Report = pad.Lung / 255f;
            p.Yaw = pad.Yaw;
            p.Pitch = pad.Pitch;
        }
        if (Match.Special)
        {
            for(int i=0;i<=Lecturer;i++) if (Occupied(i))
            {
                if (Match.Level == 2) Match.StacksFeed(i,_pads[i]); else if (Match.Level == LessonMatch.Eve) Match.EveFeed(i,_pads[i]); else Match.FieldFeed(i,_pads[i]);
            }
            if (Match.Level==3) return;
        }
        if (Match.Coop) return;
        var t = _pads[Lecturer];
        Match.InPos = t.Pos;
        Match.InYaw = Mathf.DegToRad(t.Yaw);
        Match.InPitch = Mathf.DegToRad(t.Pitch);
        Match.Trace = t.Trace;
        Match.InWrite = (t.Flags & LessonMatch.Write) != 0;
        // Wzrok jest potrzebny od razu, pozycję dogania Step z ograniczeniem prędkości.
        Match.Yaw = Match.InYaw;
        Match.Pitch = Mathf.Clamp(Match.InPitch, -1.3f, 1.3f);
    }

    bool Poll(Connection c, float dt)
    {
        c.VoiceBudget = Math.Min(Host ? 8 : 32, c.VoiceBudget + dt * (Host ? 32 : 128));
        c.Silence += dt;
        var ws = c.Socket;
        ws.Poll();
        var state = ws.GetReadyState();
        if (c.Closing) return state != WebSocketPeer.State.Closed && c.Silence < 2f;
        if (!Host && state == WebSocketPeer.State.Closed) _reason = Reason(ws.GetCloseCode());
        c.Budget = Math.Min(Burst, c.Budget + dt * Rate);
        if (state == WebSocketPeer.State.Closed || c.Silence > (Host && c.Id == 0 ? 6 : 15)) return false;
        if (state != WebSocketPeer.State.Open) return true;
        if (!Host && !c.SentKey)
        {
            c.SentKey = true;
            ws.SetNoDelay(true);
            ws.Send(Encoding.ASCII.GetBytes(_secret));
        }
        // Po zacięciu czeka zaległa kolejka. Stan i akcje czytamy w całości, spóźniony głos przepada.
        bool late = ws.GetAvailablePacketCount() > 30;
        while (ws.GetAvailablePacketCount() > 0)
        {
            byte[] data = ws.GetPacket();
            c.Silence = 0;
            if (Host && --c.Budget < 0f)
            {
                if (c.Budget < -Burst) return false;     // zalewa pokój pakietami
                continue;
            }
            if (late && data.Length > 0 && data[0] == VoiceTag && (!Host || c.Id != 0)) continue;
            if (!Receive(c, data)) return false;
            if (c.Closing) return true;
        }
        if (Host && c.Id != 0 && c.Silence > 0.6f)
        {
            // cisza na łączu: gracz niczego nie trzyma, prowadzący nie pisze
            int role = Array.IndexOf(_roles, c.Id);
            if (role >= 0) _pads[role].Flags = 0;
        }
        return true;
    }

    public void Tick(float dt, ClassPad pad)
    {
        _noticeT = Math.Max(0f, _noticeT - dt);
        for (int i = 0; i <= Lecturer; i++) _voiceGap[i] += dt;
        if (!Host && Seat < 0)
        {
            _joining += dt;
            if (_joining >= 60f)
            {
                ErrorText = "Pokój nie odpowiada. Poproś gospodarza o nowy kod.";
                return;
            }
            if (_retryIn > 0f)
            {
                _retryIn -= dt;
                if (_retryIn > 0f) return;
                if (Connect(_url) != Error.Ok)
                {
                    ErrorText = "Nie można połączyć się z tunelem. Sprawdź sieć i kod.";
                    return;
                }
            }
        }
        if (Host)
        {
            if (_tunnel.Dead || (Invite == "" && (_opening += dt) > 120))
                ErrorText = "Tunel nie działa. Sprawdź sieć i utwórz nowe lobby.";
            if (_server.IsConnectionAvailable())
            {
                var stream = _server.TakeConnection();
                var conn = new Connection();
                if (_connections.Count < 10 && conn.Socket.AcceptStream(stream) == Error.Ok)
                {
                    conn.Socket.SetNoDelay(true);
                    _connections.Add(conn);
                }
                else { stream.DisconnectFromHost(); conn.Dispose(); }
            }
        }
        for (int j = _connections.Count - 1; j >= 0; j--)
        {
            var c = _connections[j];
            if (Poll(c, dt)) continue;
            c.Dispose();
            _connections.RemoveAt(j);
            if (!Host)
            {
                // Ponawiaj tylko nieudany handshake. Po wysłaniu klucza host mógł już przydzielić miejsce.
                if (!c.SentKey && Seat < 0 && _retries < Retries)
                {
                    _retryIn = Math.Min(8f, 2f * ++_retries);
                    return;
                }
                if (ErrorText == "") ErrorText = _reason;
                if (ErrorText == "") ErrorText = !c.SentKey ? "Tunel niedostępny. Poproś gospodarza o nowe lobby i świeży kod."
                    : Seat < 0 ? "Pokój przerwał połączenie. Sprawdź, czy wszyscy mają tę samą wersję gry, i spróbuj ponownie."
                    : "Utracono połączenie z gospodarzem.";
            }
            else if (c.Id != 0)
            {
                int role = Array.IndexOf(_roles, c.Id);
                if (role < 0) continue;
                bool results = Match.Stage == LessonMatch.Phase.Results;
                bool broken = Match.Stage == LessonMatch.Phase.Playing;
                _roles[role] = 0;
                Refresh();
                if (results) Match.Stage = LessonMatch.Phase.Results;     // wyjście jednej osoby nie zabiera reszcie wyników
                Left(role, broken && Match.Stage == LessonMatch.Phase.Lobby);
            }
            else if (c.Keyed && !c.Closing) Tell(OldGame);
        }
        if (Host)
        {
            if (Match.Stage == LessonMatch.Phase.Playing)
            {
                if (Seat >= 0) _pads[Seat] = pad;
                Feed();
            }
            Match.Step(dt);
        }
        _send -= dt;
        if (_send > 0) return;
        _beat++;
        _send = Match.Stage == LessonMatch.Phase.Playing ? 0.05f : 0.15f;
        foreach (var c in _connections)
        {
            if (c.Socket.GetReadyState() != WebSocketPeer.State.Open || c.Socket.GetCurrentOutboundBufferedAmount() > 2048) continue;
            if (c.Closing || c.Delay > 1f && (_beat & 3) != 0) continue;     // zator: rzadsze migawki, zamiast coraz starszych
            if (Host)
            {
                if (c.Id == 0) continue;
                var state = StateFor(Array.IndexOf(_roles, c.Id));
                state[SeqAt] = c.Stamp();
                state[SeqAt + 1] = c.Heard;
                c.Socket.Send(state);
            }
            else if (Seat >= 0)
            {
                var b = new byte[InSize];
                b[0] = Version; b[1] = _round; b[2] = (byte)(_choice + 1); b[3] = pad.Flags;
                Put(b, 4, pad.Yaw * 100f); Put(b, 6, pad.Pitch * 100f);
                Put(b, 8, pad.Pos.X * 1000f); Put(b, 10, pad.Pos.Y * 1000f);
                PutWord(b,17,pad.Trace / LessonMatch.BoardSeconds * 65535f);
                b[12] = _callSeq; b[13] = _callSeat; b[14] = pad.Lung;
                b[19] = c.Stamp(); b[20] = c.Heard;
                if (_actions.TryPeek(out var action)) { b[15] = action.Code; b[16] = action.Value; }
                if (c.Socket.Send(b) == Error.Ok && b[15] != 0) _actions.Dequeue();
                _choice = -1;
            }
        }
    }

    byte _beat;

    void Left(int role, bool broken) => Tell((role == Lecturer ? "Prowadzący opuścił pokój." : $"Gracz {role + 1} opuścił pokój.")
        + (broken ? " Runda przerwana." : ""));

    // Pełna migawka co 50 ms. Cel i własną chmurę zna tylko właściciel ławki, reszta widzi wyłącznie gesty.
    byte[] StateFor(int seat)
    {
        var m = Match;
        var b = new byte[Size];
        bool open = m.Stage != LessonMatch.Phase.Playing;
        b[0] = Version; b[1] = _round; b[2] = (byte)seat; b[3] = (byte)m.Stage;
        PutWord(b, 4, m.Left * 100f);
        PutWord(b, 6, m.Board / LessonMatch.BoardSeconds * 65535f);
        b[8] = (byte)_roles[Lecturer];     // numery osób, a w kooperacji 255
        b[9] = (byte)(m.TeacherWon ? 1 : 0);
        b[10] = (byte)m.End;
        Put(b, 11, m.Pos.X * 1000f); Put(b, 13, m.Pos.Y * 1000f);
        Put(b, 15, Mathf.RadToDeg(Mathf.Wrap(m.Yaw, -Mathf.Pi, Mathf.Pi)) * 100f);
        Put(b, 17, Mathf.RadToDeg(m.Pitch) * 100f);
        b[19] = (byte)m.State;
        b[20] = Unit(m.Cooldown, 50f);
        b[21] = m.Calls;
        b[22] = (byte)(m.LastCall + 1);
        b[23] = (byte)(m.Correct ? 1 : 0);
        b[24] = (byte)m.Snitch;
        b[25] = (byte)(m.Target + 1);
        b[26] = Unit(m.StepT, 50f);
        b[27] = Unit(m.Seen, 100f);
        b[28] = m.Said;
        b[29] = (byte)((m.ExamMode ? 1 : 0) | (m.Aula ? 2 : 0));
        b[30] = (byte)(m.Asked + 1);
        b[31] = m.QuestionId;
        b[32] = Unit(m.AnswerTime, 20f);
        b[33] = Unit(m.AskWait, 5f);
        b[34] = m.Verdict;
        b[37] = (byte)(m.Rival ? 1 : 0);
        b[35] = m.Level;
        b[36] = (byte)(m.Coop ? 1 : 0);
        b[38] = (byte)(m.EventMask & 15 | (m.EventRate & 3) << 4 | (m.SnitchOn ? 64 : 0));
        if (!open && seat == Lecturer) b[AloudAt] = m.AloudMask;       // znak dla prowadzącego, uczniowie nie widzą, że już ich słychać
        if (m.Stage != LessonMatch.Phase.Lobby)
        {
            if(m.Level == 2) m.StacksPack(b,SpecialAt);
            else if(m.Level == LessonMatch.Eve) m.EvePack(b,SpecialAt,seat);
            else if(m.Level == 3) m.FieldPack(b,SpecialAt);
            else
            {
                if(m.Coop) m.CoopPack(b,CoopAt);
                if(m.Course != 0) m.CoursesPack(b,CourseAt);
                m.SocialPack(b,SocialAt,seat);
            }
        }
        if (open && m.ExamMode && m.Stage == LessonMatch.Phase.Results) m.ExamPack(b, ExamAt,seat);
        if (!open && !m.Special)
        {
            m.JobsPack(b, JobsAt);
            if (m.ExamMode) m.ExamPack(b, ExamAt,seat);
            else m.ToolsPack(b, ToolsAt);
        }
        for (int i = 0; i < m.Class.Length; i++)
        {
            int k = Head + Per * i;
            var p = m.Class[i];
            bool mine = open || i == seat;
            b[k] = (byte)p.Peer;
            b[k + 1] = (byte)((p.Caught ? 1 : 0) | (p.Done ? 2 : 0));
            b[k + 2] = m.Level == LessonMatch.Eve ? m.EveFlags(i,seat) : p.Flags;
            Put(b, k + 3, p.Yaw * 100f);
            b[k + 5] = (byte)(sbyte)Math.Clamp(MathF.Round(p.Pitch), -90f, 90f);
            b[k + 6] = m.Level == LessonMatch.Eve && !open && seat == Lecturer ? (byte)0 : Unit(p.Lung, 255f);
            b[k + 7] = mine ? Unit(p.Goal, 255f) : (byte)0;
            b[k + 8] = mine ? Unit(p.Cloud, 255f) : (byte)0;
            b[k + 9] = p.Mark;
        }
        return b;
    }

    bool ReadState(Connection c, byte[] b)
    {
        if (b.Length > 0 && b[0] != Version) ErrorText = Mismatch(b[0]);
        if (b.Length != Size || b[0] != Version || b[2] > Lecturer || b[3] > 2 || b[10] > 3 || b[19] > 4 ||
            b[22] > LessonMatch.Seats || b[24] > 3 || b[25] > LessonMatch.Seats ||
            b[35] >= Levels.All.Length) return false;
        c.Heard = b[SeqAt];
        c.Ack(b[SeqAt + 1]);
        var m = Match;
        if (Seat >= 0)
            for (int i = 0; i <= Lecturer; i++)
            {
                if (_roles[i] is 0 or 255) continue;
                bool stays = b[8] == _roles[i];
                for (int k = 0; k < Lecturer; k++) stays |= b[Head + Per * k] == _roles[i];
                if (!stays) Left(i, m.Stage == LessonMatch.Phase.Playing && b[3] == (byte)LessonMatch.Phase.Lobby);
            }
        if (_round != b[1] || b[3] != 1) _actions.Clear();
        _round = b[1]; Seat = b[2]; m.Stage = (LessonMatch.Phase)b[3];
        m.Left = Word(b, 4) / 100f;
        m.Board = Word(b, 6) / 65535f * LessonMatch.BoardSeconds;
        _roles[Lecturer] = b[8];
        m.TeacherWon = b[9] != 0;
        m.End = (LessonMatch.Ending)b[10];
        m.Pos = new Vector2(Short(b, 11) / 1000f, Short(b, 13) / 1000f);
        m.Yaw = Mathf.DegToRad(Short(b, 15) / 100f);
        m.Pitch = Mathf.DegToRad(Short(b, 17) / 100f);
        m.State = (LessonMatch.Pose)b[19];
        m.Cooldown = b[20] / 50f;
        m.Calls = b[21];
        m.LastCall = b[22] - 1;
        m.Correct = b[23] != 0;
        m.Snitch = b[24];
        m.Target = b[25] - 1;
        m.StepT = b[26] / 50f;
        m.Seen = b[27] / 100f;
        m.Said = b[28];
        m.SetLesson(b[35],b[36] != 0);
        m.EventMask = (byte)(b[38] & 15); m.EventRate = (byte)(b[38] >> 4 & 3); m.SnitchOn = (b[38] & 64) != 0;
        m.AloudMask = (byte)(b[AloudAt] & 15);
        m.Rival = b[37] != 0 && !m.Special;
        m.Aula = (b[29] & 2) != 0;
        m.Asked = Math.Min(Lecturer, (int)b[30]) - 1;
        m.QuestionId = b[31];
        m.AnswerTime = b[32] / 20f;
        m.AskWait = b[33] / 5f;
        m.Verdict = b[34];
        if (m.Stage == LessonMatch.Phase.Results && m.ExamMode) m.ExamRead(b, ExamAt);
        if (!m.Special && m.Stage == LessonMatch.Phase.Playing)
        {
            m.JobsRead(b, JobsAt);
            if (m.ExamMode) m.ExamRead(b, ExamAt);
            else m.ToolsRead(b, ToolsAt);
        }
        for (int i = 0; i < m.Class.Length; i++)
        {
            int k = Head + Per * i;
            var p = m.Class[i];
            p.Peer = _roles[i] = b[k];
            p.Caught = (b[k + 1] & 1) != 0;
            p.Done = (b[k + 1] & 2) != 0;
            p.Flags = b[k + 2];
            p.Yaw = Short(b, k + 3) / 100f;
            p.Pitch = (sbyte)b[k + 5];
            p.Lung = b[k + 6] / 255f;
            p.Goal = b[k + 7] / 255f;
            p.Cloud = b[k + 8] / 255f;
            p.Mark = b[k + 9];
        }
        if (m.Stage != LessonMatch.Phase.Lobby)
        {
            if(m.Level == 2) m.StacksRead(b,SpecialAt);
            else if(m.Level == LessonMatch.Eve) m.EveRead(b,SpecialAt);
            else if(m.Level == 3) m.FieldRead(b,SpecialAt);
            else
            {
                if(m.Coop) m.CoopRead(b,CoopAt);
                if(m.Course != 0) m.CoursesRead(b,CourseAt);
                m.SocialRead(b,SocialAt);
            }
        }
        return true;
    }

    bool _gone;
    public void Dispose()
    {
        if (_gone) return;
        _gone = true;
        if (Host) Farewell();
        foreach (var c in _connections) c.Dispose();
        _connections.Clear();       // pożegnalna ramka głosu nie może trafić do zamkniętego gniazda
        _tunnel.Dispose();
        _server.Stop();
        _server.Dispose();
    }

    /// Gracze mają od razu wiedzieć, że pokój zniknął. Tunel żyje jeszcze chwilę, żeby pożegnanie zdążyło wyjść.
    void Farewell()
    {
        bool wait = false;
        foreach (var c in _connections)
        {
            if (c.Id == 0 || c.Socket.GetReadyState() != WebSocketPeer.State.Open) continue;
            c.Socket.Close(CloseBase + (int)No.Closed);
            wait = true;
        }
        for (ulong end = Time.GetTicksMsec() + 400; wait && Time.GetTicksMsec() < end; OS.DelayMsec(10))
        {
            wait = false;
            foreach (var c in _connections)
            {
                c.Socket.Poll();
                wait |= c.Id != 0 && c.Socket.GetReadyState() != WebSocketPeer.State.Closed;
            }
        }
    }
}
