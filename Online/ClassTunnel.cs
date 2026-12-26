using Godot;
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RandomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator;
using System.Text.RegularExpressions;

namespace OstatniaLawka;

// Publiczny jest tylko lokalny WebSocket tej rundy. Klucz nie trafia do adresu URL.
internal sealed class ClassTunnel : IDisposable
{
    const string Domain = ".trycloudflare.com";
    const float ProofLimit = 40f;       // po tylu sekundach od rejestracji pokazujemy kod mimo braku potwierdzenia
    readonly Process _process = new();
    readonly CancellationTokenSource _stop = new();
    IntPtr _job;
    volatile string _slug = "";
    volatile bool _registered;          // kod można rozdać: adres jest w DNS i odpowiada z internetu
    int _connected;
    bool _started;
    public string Secret { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
    public string Invite => !_registered || _slug == "" ? "" : _slug + "#" + Secret;
    public bool Dead => _started && _process.HasExited;

    public static bool Parse(string code, out string url, out string secret)
    {
        url = secret = "";
        var m = Regex.Match(code, @"\A([a-z0-9-]{1,63})#([a-fA-F0-9]{24})\z");
        if (!m.Success) return false;
        url = "wss://" + m.Groups[1].Value + Domain + "/";
        secret = m.Groups[2].Value.ToUpperInvariant();
        return true;
    }

    public bool Start(int port)
    {
        string dir = Path.GetDirectoryName(OS.GetExecutablePath())!;
        string exe = Path.Combine(dir, "cloudflared.exe");
        if (!File.Exists(exe)) return false;
        _process.StartInfo = new ProcessStartInfo(exe,
            $"tunnel --no-autoupdate --url http://127.0.0.1:{port}")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true
        };
        _process.ErrorDataReceived += OnLine;
        _process.OutputDataReceived += OnLine;
        try
        {
            _started = _process.Start();
            if (!_started) return false;
            Leash();
            _process.BeginErrorReadLine();
            _process.BeginOutputReadLine();
            return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    void OnLine(object sender, DataReceivedEventArgs e)
    {
        if (e.Data == null) return;
        if (_slug == "")
        {
            var match = Regex.Match(e.Data, @"https://(?!api\.)([a-z0-9-]{1,63})\.trycloudflare\.com\b");
            if (match.Success) _slug = match.Groups[1].Value;
        }
        // Cloudflared wypisuje adres jeszcze przed rejestracją połączenia, a po rejestracji sieć Cloudflare
        // przez kilka sekund odpowiada na zmianę 530 i poprawnie. Dlatego kod czeka na próbę z zewnątrz.
        if (_slug != "" && e.Data.Contains("Registered tunnel connection", StringComparison.OrdinalIgnoreCase)
            && Interlocked.Exchange(ref _connected, 1) == 0)
            _ = Prove(_slug + Domain, _stop.Token);
    }

    // ---------- sprawdzenie z zewnątrz ----------

    async Task Prove(string host, CancellationToken stop)
    {
        var clock = Stopwatch.StartNew();
        int good = 0;
        bool named = false;
        try
        {
            while (good < 3 && clock.Elapsed.TotalSeconds < ProofLimit)
            {
                await Task.Delay(700, stop).ConfigureAwait(false);
                // Nie pytamy systemowego DNS o nasz adres. Zbyt wczesne pytanie zapamiętałoby „nie istnieje” nawet na minuty.
                named = named || (await Named(host, stop).ConfigureAwait(false) ?? clock.Elapsed.TotalSeconds > 10);
                good = named && await Answers(host, stop).ConfigureAwait(false) ? good + 1 : 0;
            }
            _registered = true;
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    /// Pytanie A wprost do serwera strefy. null = serwer nie odpowiada (np. sieć blokuje port 53).
    static async Task<bool?> Named(string host, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(2000);
        try
        {
            var ask = new MemoryStream();
            ask.Write(new byte[] { 0x4F, 0x4C, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 });
            foreach (string part in host.Split('.'))
            {
                ask.WriteByte((byte)part.Length);
                ask.Write(Encoding.ASCII.GetBytes(part));
            }
            ask.Write(new byte[] { 0, 0, 1, 0, 1 });
            var zone = await Dns.GetHostAddressesAsync("kevin.ns.cloudflare.com", AddressFamily.InterNetwork, limit.Token).ConfigureAwait(false);
            using var udp = new UdpClient(AddressFamily.InterNetwork);
            udp.Connect(zone[0], 53);
            await udp.SendAsync(ask.ToArray(), limit.Token).ConfigureAwait(false);
            byte[] reply = (await udp.ReceiveAsync(limit.Token).ConfigureAwait(false)).Buffer;
            return reply.Length >= 12 && (reply[3] & 15) == 0 && (reply[6] | reply[7]) != 0;
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or IndexOutOfRangeException)
        {
            stop.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// Pełny WebSocket przez brzeg Cloudflare do naszego serwera, z pominięciem DNS dla adresu pokoju.
    static async Task<bool> Answers(string host, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(5000);
        using var web = new HttpMessageInvoker(new SocketsHttpHandler
        {
            ConnectCallback = async (_, cancel) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync("api" + Domain, 443, cancel).ConfigureAwait(false);
                    return new NetworkStream(socket, true);
                }
                catch { socket.Dispose(); throw; }
            }
        });
        using var ws = new ClientWebSocket();
        try
        {
            await ws.ConnectAsync(new Uri("wss://" + host + "/"), web, limit.Token).ConfigureAwait(false);
            return ws.State == WebSocketState.Open;
        }
        catch (Exception e) when (e is WebSocketException or HttpRequestException or SocketException or OperationCanceledException)
        {
            stop.ThrowIfCancellationRequested();
            return false;
        }
    }

    // ---------- sprzątanie ----------

    // Zadanie Windows zamyka cloudflared także wtedy, gdy gra padnie albo zabije ją Menedżer zadań.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr security, string? name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] info, int size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    void Leash()
    {
        if (!OperatingSystem.IsWindows() || IntPtr.Size != 8) return;
        _job = CreateJobObjectW(IntPtr.Zero, null);
        if (_job == IntPtr.Zero) return;
        var info = new byte[144];                               // JOBOBJECT_EXTENDED_LIMIT_INFORMATION x64
        BitConverter.GetBytes(0x2000).CopyTo(info, 16);         // LimitFlags = KILL_ON_JOB_CLOSE
        if (SetInformationJobObject(_job, 9, info, info.Length)) AssignProcessToJobObject(_job, _process.Handle);
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { if (_started && !_process.HasExited) _process.Kill(); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        finally
        {
            _process.Dispose();
            if (_job != IntPtr.Zero) CloseHandle(_job);
            _job = IntPtr.Zero;
        }
    }
}
