using Godot;
using System;
using System.Diagnostics;
using System.IO;
using RandomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator;
using System.Text.RegularExpressions;

namespace OstatniaLawka;

// Publiczny jest tylko lokalny WebSocket tej rundy. Klucz nie trafia do adresu URL.
internal sealed class ClassTunnel : IDisposable
{
    const string Domain = ".trycloudflare.com";
    readonly Process _process = new();
    volatile string _slug = "";
    volatile bool _registered;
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
            _process.BeginErrorReadLine();
            _process.BeginOutputReadLine();
            return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    void OnLine(object sender, DataReceivedEventArgs e)
    {
        if (e.Data == null) return;
        // Cloudflared wypisuje adres jeszcze przed rejestracją połączenia.
        if (e.Data.Contains("Registered tunnel connection", StringComparison.OrdinalIgnoreCase))
            _registered = true;
        if (_slug != "") return;
        var match = Regex.Match(e.Data, @"https://([a-z0-9-]{1,63})\.trycloudflare\.com\b");
        if (match.Success) _slug = match.Groups[1].Value;
    }

    public void Dispose()
    {
        try { if (_started && !_process.HasExited) _process.Kill(); }
        catch (InvalidOperationException) { }
        finally { _process.Dispose(); }
    }
}
