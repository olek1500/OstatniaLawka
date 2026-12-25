using Godot;
using System;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

namespace OstatniaLawka;

// Gospodarz symuluje mecz niezależnie od wybranej roli. Klient wysyła tylko gesty i wybór miejsca.
internal sealed class ClassLink : IDisposable
{
    const byte Version = 2;
    const int Size = 16 + 5 * LessonMatch.Seats + 2;
    public const int Lecturer = LessonMatch.Seats;
    readonly TcpServer _server = new();
    readonly ClassTunnel _tunnel = new();
    readonly List<Connection> _connections = new();
    readonly int[] _roles = new int[Lecturer + 1];
    readonly byte[] _input = new byte[Lecturer + 1];
    public readonly LessonMatch Match = new();
    public bool Host { get; private set; }
    public int Seat { get; private set; } = -1;
    public bool Teacher => Seat == Lecturer;
    public string Invite => _tunnel.Invite;
    public string ErrorText = "";
    public bool Occupied(int role) => _roles[role] != 0;
    public bool CanStart => Host && Occupied(Lecturer) && Match.Count > 0;
    float _send, _opening;
    int _next = 2, _choice = -1, _call = -1;
    byte _round;
    string _secret = "";

    sealed class Connection : IDisposable
    {
        public readonly WebSocketPeer Socket = new() { InboundBufferSize = 16384, MaxQueuedPackets = 64 };
        public int Id;
        public float Silence;
        public bool SentKey;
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
        var c = new Connection();
        _connections.Add(c);
        return c.Socket.ConnectToUrl(url);
    }

    public void Start()
    {
        if (!CanStart || Match.Stage == LessonMatch.Phase.Playing) return;
        _round++;
        Array.Clear(_input);
        Match.Start();
        _send = 0;
    }

    public void Choose(int role)
    {
        if ((uint)role > Lecturer || Match.Stage == LessonMatch.Phase.Playing || role == Seat) return;
        if (Host) Move(1, role);
        else _choice = role;
    }

    void Move(int id, int role)
    {
        int old = Array.IndexOf(_roles, id);
        if (old < 0 || (Occupied(role) && id != 1)) return;
        (_roles[role], _roles[old]) = (id, _roles[role]);
        Refresh();
    }

    void Refresh()
    {
        Seat = Array.IndexOf(_roles, 1);
        for (int i = 0; i < Lecturer; i++)
            if (_roles[i] != Match.Class[i].Peer) Match.Class[i] = new LessonMatch.Pupil { Peer = _roles[i] };
        if (Match.Stage != LessonMatch.Phase.Playing || !Occupied(Lecturer) || Match.Count == 0)
            Match.Stage = LessonMatch.Phase.Lobby;
        _send = 0;
    }

    public void Accuse(int index)
    {
        if (!Teacher || (uint)index >= Lecturer || Match.Stage != LessonMatch.Phase.Playing) return;
        if (Host) Match.Accuse(index);
        else { _call = index; _send = 0; }
    }

    bool Receive(Connection c, byte[] data)
    {
        if (!Host) return ReadState(data);
        if (c.Id == 0)
        {
            if (Match.Stage == LessonMatch.Phase.Playing || data.Length != 24 ||
                !CryptographicOperations.FixedTimeEquals(data, Encoding.ASCII.GetBytes(_tunnel.Secret))) return false;
            int free = Occupied(Lecturer) ? Array.IndexOf(_roles, 0) : Lecturer;
            if (free < 0) return false;
            _roles[free] = c.Id = _next++;
            Refresh();
            return true;
        }
        if (data.Length != 5 || data[0] != Version || data[2] > 4 || data[3] > Lecturer + 1 || data[4] > Lecturer) return false;
        if (data[1] != _round) return true;
        if (Match.Stage != LessonMatch.Phase.Playing)
        {
            if (data[3] != 0) Move(c.Id, data[3] - 1);
            return true;
        }
        int role = Array.IndexOf(_roles, c.Id);
        if (role < 0) return false;
        _input[role] = data[2];
        if (role == Lecturer && data[4] != 0) Match.Accuse(data[4] - 1);
        return true;
    }

    bool Poll(Connection c, float dt)
    {
        c.Silence += dt;
        var ws = c.Socket;
        ws.Poll();
        var state = ws.GetReadyState();
        if (state == WebSocketPeer.State.Closed || c.Silence > (Host && c.Id == 0 ? 6 : 15)) return false;
        if (state != WebSocketPeer.State.Open) return true;
        if (!Host && !c.SentKey)
        {
            c.SentKey = true;
            ws.Send(Encoding.ASCII.GetBytes(_secret));
        }
        if (ws.GetAvailablePacketCount() > 48) return false;
        while (ws.GetAvailablePacketCount() > 0)
        {
            if (!Receive(c, ws.GetPacket())) return false;
            c.Silence = 0;
        }
        if (Host && c.Id != 0 && c.Silence > 0.6f) _input[Array.IndexOf(_roles, c.Id)] = 0;
        return true;
    }

    public void Tick(float dt, int action, bool write)
    {
        if (Host)
        {
            if (_tunnel.Dead || (Invite == "" && (_opening += dt) > 65))
                ErrorText = "Tunel nie działa. Sprawdź internet i spróbuj ponownie.";
            if (_server.IsConnectionAvailable())
            {
                var stream = _server.TakeConnection();
                var conn = new Connection();
                if (_connections.Count < 10 && conn.Socket.AcceptStream(stream) == Error.Ok) _connections.Add(conn);
                else { stream.DisconnectFromHost(); conn.Dispose(); }
            }
        }
        for (int j = _connections.Count - 1; j >= 0; j--)
        {
            var c = _connections[j];
            if (Poll(c, dt)) continue;
            c.Dispose();
            _connections.RemoveAt(j);
            if (!Host) ErrorText = "Brak połączenia. Sprawdź kod, wolne miejsca i czy trwa runda.";
            else if (c.Id != 0)
            {
                _roles[Array.IndexOf(_roles, c.Id)] = 0;
                Refresh();
            }
        }
        byte held = (byte)(Teacher ? (write ? 4 : 0) : action);
        if (Host)
        {
            _input[Seat] = held;
            for (int i = 0; i < Lecturer; i++) Match.Class[i].Held = _input[i];
            Match.Step(dt, _input[Lecturer] == 4);
        }
        _send -= dt;
        if (_send > 0) return;
        _send = Match.Stage == LessonMatch.Phase.Playing ? 0.05f : 0.15f;
        foreach (var c in _connections)
        {
            if (c.Socket.GetReadyState() != WebSocketPeer.State.Open || c.Socket.GetCurrentOutboundBufferedAmount() > 2048) continue;
            if (Host)
            {
                if (c.Id != 0) c.Socket.Send(StateFor(Array.IndexOf(_roles, c.Id)));
            }
            else if (Seat >= 0)
            {
                c.Socket.Send(new byte[] { Version, _round, held, (byte)(_choice + 1), (byte)(_call + 1) });
                _choice = _call = -1;
            }
        }
    }

    // Pełna migawka co 50 ms. Klient dostaje tylko własny cel i widoczne gesty innych.
    byte[] StateFor(int seat)
    {
        var m = Match;
        var b = new byte[Size];
        b[0] = Version; b[1] = _round; b[2] = (byte)seat; b[3] = (byte)m.Stage;
        b[4] = (byte)Math.Ceiling(m.Left); b[5] = (byte)(m.Board * 5);
        b[6] = (byte)(m.Watching + 1); b[7] = (byte)(m.Report + 1);
        b[8] = (byte)(m.ReportTime * 50); b[9] = (byte)(m.LastCall + 1);
        b[10] = (byte)(m.CallTime * 50); b[11] = (byte)(m.Correct ? 1 : 0);
        b[12] = (byte)(m.Writing ? 1 : 0); b[13] = (byte)(m.Turn * 100);
        if (seat < Lecturer)
        {
            b[14] = (byte)m.Class[seat].First;
            b[15] = (byte)(m.Class[seat].Attention * 100);
        }
        b[^2] = (byte)(Occupied(Lecturer) ? 1 : 0);
        b[^1] = (byte)(m.Cooldown * 50);
        for (int i = 0; i < m.Class.Length; i++)
        {
            int k = 16 + 5 * i;
            var p = m.Class[i];
            b[k] = (byte)(p.Peer != 0 ? 1 : 0);
            b[k + 1] = (byte)(p.Caught ? 1 : 0);
            b[k + 2] = (byte)(p.Active && p.Held == p.Task ? p.Held : 0);
            b[k + 3] = (byte)(p.Work * 10);
            b[k + 4] = (byte)(p.Evidence * 100);
        }
        return b;
    }

    bool ReadState(byte[] b)
    {
        if (b.Length != Size || b[0] != Version || b[2] > Lecturer || b[3] > 2 ||
            b[6] > LessonMatch.Seats || b[7] > LessonMatch.Seats || b[9] > LessonMatch.Seats || b[14] > 2) return false;
        var m = Match;
        _round = b[1]; Seat = b[2]; m.Stage = (LessonMatch.Phase)b[3];
        m.Left = b[4]; m.Board = b[5] / 5f;
        m.Watching = b[6] - 1; m.Report = b[7] - 1; m.ReportTime = b[8] / 50f;
        m.LastCall = b[9] - 1; m.CallTime = b[10] / 50f;
        m.Correct = b[11] != 0; m.Writing = b[12] != 0; m.Turn = b[13] / 100f;
        if (!Teacher) { m.Class[Seat].First = b[14]; m.Class[Seat].Attention = b[15] / 100f; }
        _roles[Lecturer] = b[^2];
        m.Cooldown = b[^1] / 50f;
        for (int i = 0; i < m.Class.Length; i++)
        {
            int k = 16 + 5 * i;
            var p = m.Class[i];
            p.Peer = _roles[i] = b[k]; p.Caught = b[k + 1] != 0;
            p.Held = b[k + 2]; p.Work = b[k + 3] / 10f; p.Evidence = b[k + 4] / 100f;
        }
        return true;
    }

    public void Dispose()
    {
        _tunnel.Dispose();
        _server.Stop();
        _server.Dispose();
        foreach (var c in _connections) c.Dispose();
    }
}
