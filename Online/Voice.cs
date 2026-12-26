using Godot;
using System;
using System.Collections.Generic;
using System.Text;

namespace OstatniaLawka;

/// Czat głosowy w sali: mikrofon działa tylko przy wciśniętym V, głosy innych słychać z ich miejsc.
/// Nic nie trafia na dysk, własnego głosu nie słychać (szyna mikrofonu jest wyciszona, własne miejsce nie ma głośnika).
public partial class OnlineRoom
{
    const int VoiceRate = 16000, VoiceQueueMax = 6, VoiceAhead = 1600;   // kolejka do 240 ms, w generatorze do 100 ms
    const float VoiceGain = 1.6f;
    static readonly StringName VoiceMicBus = "VoiceMic";

    sealed class VoiceEar
    {
        public AudioStreamPlayer3D Player = null!;
        public AudioStreamGeneratorPlayback? Playback;
        public readonly Queue<short[]> Queue = new();
        public int Cap;
        public bool Primed;
        public byte Seq;
        public float Quiet = 9f, Heard = 9f;
    }

    ClassLink? _vLink;
    Window? _vWindow;
    bool _vOff;
    string? _vMicError;
    readonly VoiceEar?[] _vEars = new VoiceEar?[5];
    readonly HashSet<int> _vMuted = new();   // numery osób: wyciszenie zostaje na kolejne rundy i idzie za graczem na inne miejsce
    readonly bool[] _vKeys = new bool[5];
    ClassLink? _vMuteLink;
    bool _vPress;
    readonly Queue<(int Seat, byte[] Data)> _vIn = new();
    readonly Vector2[] _vOut = new Vector2[VoiceCodec.Samples];

    // Nadawanie: mikrofon -> mono 16 kHz -> ramki po 40 ms.
    AudioStreamPlayer? _vMic;
    AudioEffectCapture? _vCapture;
    bool _vTalking;
    readonly short[] _vPcm = new short[VoiceCodec.Samples];
    int _vFill, _vPred, _vIndex, _vFade;
    byte _vSeq;
    double _vStep = 3, _vPos;
    float _vLowA = 1f, _vLow1, _vLow2, _vPrev, _vSilent;

    PanelContainer? _vPanel;
    Label? _vLabel;
    StyleBoxFlat? _vBoxIdle, _vBoxLive;
    string _vText = "";

    void VoiceBegin(ClassLink link)
    {
        VoiceClear();
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--voice-test") >= 0) GD.Print(VoiceCodec.SelfTest());
        _vLink = link;
        if (_vMuteLink != link) _vMuted.Clear();
        _vMuteLink = link;
        link.VoiceReceived += VoiceIncoming;
        _vOff = DisplayServer.GetName() == "headless" || OS.HasFeature("dedicated_server");
        if (_vOff) return;

        _vWindow = GetWindow();
        _vWindow.FocusExited += VoiceFocusLost;

        for (int seat = 0; seat < _vEars.Length; seat++)
        {
            if (seat == link.Seat) continue;
            var player = new AudioStreamPlayer3D
            {
                Stream = new AudioStreamGenerator { MixRate = VoiceRate, BufferLength = 0.2f },
                Bus = AudioServer.GetBusIndex("Sfx") >= 0 ? "Sfx" : "Master",
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                UnitSize = 5f, MaxDistance = 40f, VolumeDb = 4f, MaxDb = 6f, PanningStrength = 1.5f,
            };
            AddChild(player);
            _vEars[seat] = new VoiceEar { Player = player };
        }

        VoiceMicOpen();

        _vBoxIdle = UiKit.PaperBox(UiKit.Paper, 12, 6);
        _vBoxLive = UiKit.PaperBox(UiKit.Note, 12, 6);
        _vPanel = UiKit.Place(new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 1f, 0.5f, -252, -70, 236, 36);
        _vPanel.GrowHorizontal = Control.GrowDirection.Begin;       // dłuższy komunikat nie wychodzi za krawędź ekranu
        _vPanel.AddThemeStyleboxOverride("panel", _vBoxIdle);
        _vLabel = UiKit.Lbl("", 17, UiKit.Ink, UiKit.PlainBold);
        _vLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _vPanel.AddChild(_vLabel);
        _hud.AddChild(_vPanel);
        _vText = "";
    }

    void VoiceMicOpen()
    {
        _vMicError = VoiceMicCheck();
        if (_vMicError == null && _vMic == null)
        {
            int bus = AudioServer.GetBusIndex(VoiceMicBus);
            if (bus < 0)
            {
                AudioServer.AddBus();
                bus = AudioServer.BusCount - 1;
                AudioServer.SetBusName(bus, VoiceMicBus);
            }
            while (AudioServer.GetBusEffectCount(bus) > 0) AudioServer.RemoveBusEffect(bus, 0);
            AudioServer.SetBusSend(bus, "Master");
            AudioServer.SetBusMute(bus, true);   // bez odsłuchu własnego głosu
            _vCapture = new AudioEffectCapture { BufferLength = 0.5f };
            AudioServer.AddBusEffect(bus, _vCapture);
            _vMic = new AudioStreamPlayer { Stream = new AudioStreamMicrophone(), Bus = VoiceMicBus };
            AddChild(_vMic);
        }
    }

    bool VoiceMuted(ClassLink link, int seat) => _vMuted.Contains(link.Person(seat));

    void VoiceView(ClassLink link, float dt)
    {
        if (_vLink != link) return;
        VoiceDrain(link);
        if (_vOff) return;

        bool focus = _vWindow != null && _vWindow.HasFocus();
        for (int seat = 0; seat < _vKeys.Length; seat++)
        {
            bool down = focus && Input.IsPhysicalKeyPressed(Key.F1 + seat);
            if (down && !_vKeys[seat] && seat != link.Seat && _vEars[seat] is { } ear)
            {
                int who = link.Person(seat);
                if (!_vMuted.Remove(who) && who != 0 && _vMuted.Add(who)) VoiceHush(ear);
            }
            _vKeys[seat] = down;
        }

        bool typing = GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;
        bool press = _playing && G.S.Phase == GamePhase.Playing && !link.Match.Over && focus && !typing && Input.IsPhysicalKeyPressed(Key.V);
        if (press && !_vPress) VoiceMicOpen();       // mikrofon mógł zostać podłączony już w trakcie rundy
        _vPress = press;
        VoiceTalk(press && _vMicError == null);
        if (_vTalking) VoiceCapture(link, dt);

        for (int seat = 0; seat < _vEars.Length; seat++)
            if (_vEars[seat] is { } ear) VoicePlay(ear, VoicePosition(link, seat), dt);
        VoiceHud(link);
    }

    void VoiceClear()
    {
        VoiceTalk(false);
        if (_vLink != null) _vLink.VoiceReceived -= VoiceIncoming;
        _vLink = null;
        if (_vWindow != null && IsInstanceValid(_vWindow)) _vWindow.FocusExited -= VoiceFocusLost;
        _vWindow = null;
        lock (_vIn) _vIn.Clear();
        for (int seat = 0; seat < _vEars.Length; seat++)
        {
            if (_vEars[seat] is { } ear && IsInstanceValid(ear.Player))
            {
                ear.Player.Stop();
                ear.Player.QueueFree();
            }
            _vEars[seat] = null;
        }
        if (_vMic != null && IsInstanceValid(_vMic)) _vMic.QueueFree();
        _vMic = null;
        _vCapture = null;
        int bus = AudioServer.GetBusIndex(VoiceMicBus);
        if (bus > 0) AudioServer.RemoveBus(bus);
        if (_vPanel != null && IsInstanceValid(_vPanel)) _vPanel.QueueFree();
        _vPanel = null;
        _vLabel = null;
    }

    // ---------- mikrofon ----------

    static string? VoiceMicCheck()
    {
        if (!ProjectSettings.GetSetting("audio/driver/enable_input", false).AsBool()) return "Mikrofon wyłączony w grze";
        string[] devices = AudioServer.GetInputDeviceList();
        if (devices.Length == 0) return "Brak mikrofonu";
        if (Array.IndexOf(devices, AudioServer.InputDevice) < 0) AudioServer.InputDevice = "Default";   // odłączone urządzenie
        return null;
    }

    void VoiceFocusLost() => VoiceTalk(false);

    void VoiceTalk(bool on)
    {
        if (on == _vTalking) return;
        if (_vMic == null || _vCapture == null || !IsInstanceValid(_vMic)) { _vTalking = false; return; }
        if (on)
        {
            if ((_vMicError = VoiceMicCheck()) != null) return;
            float mix = Mathf.Max(8000f, AudioServer.GetMixRate());
            _vStep = mix / VoiceRate;
            _vLowA = mix <= VoiceRate * 1.05f ? 1f : 1f - Mathf.Exp(-Mathf.Tau * 6800f / mix);   // filtr przed zejściem do 16 kHz
            _vPos = 0;
            _vLow1 = _vLow2 = _vPrev = _vSilent = 0f;
            _vFill = _vPred = _vIndex = _vFade = 0;
            _vCapture.ClearBuffer();
            _vMic.Play();
            _vTalking = true;
            return;
        }
        _vTalking = false;
        _vMic.Stop();   // zatrzymuje też wejście sterownika: mikrofon nie zostaje włączony
        _vCapture.ClearBuffer();
        if (_vFill > 0 && _vLink != null)   // końcówka słowa dopełniona ciszą
        {
            Array.Clear(_vPcm, _vFill, _vPcm.Length - _vFill);
            VoiceSend(_vLink);
        }
        _vFill = 0;
    }

    void VoiceCapture(ClassLink link, float dt)
    {
        int n = _vCapture!.GetFramesAvailable();
        if (n <= 0)
        {
            _vSilent += dt;
            return;
        }
        _vSilent = 0f;
        foreach (Vector2 frame in _vCapture.GetBuffer(n))
        {
            _vLow1 += (((frame.X + frame.Y) * 0.5f) - _vLow1) * _vLowA;
            _vLow2 += (_vLow1 - _vLow2) * _vLowA;
            // Interpolacja liniowa między poprzednią (0) a bieżącą (1) próbką wejścia.
            for (; _vPos < 1.0; _vPos += _vStep)
            {
                float s = (_vPrev + (_vLow2 - _vPrev) * (float)_vPos) * VoiceGain;
                if (_vFade < 160) s *= _vFade++ / 160f;   // bez trzasku po włączeniu
                _vPcm[_vFill++] = (short)Mathf.Clamp(s * 32767f, -32768f, 32767f);
                if (_vFill == _vPcm.Length) VoiceSend(link);
            }
            _vPos -= 1.0;
            _vPrev = _vLow2;
        }
    }

    void VoiceSend(ClassLink link)
    {
        link.SendVoice(VoiceCodec.Encode(_vPcm, _vSeq++, ref _vPred, ref _vIndex));
        _vFill = 0;
    }

    // ---------- odbiór ----------

    /// Może przyjść z wątku sieci, więc tylko odkłada pakiet; dekodowanie jest w VoiceView.
    void VoiceIncoming(int seat, byte[] data)
    {
        lock (_vIn)
            if (_vIn.Count < 48) _vIn.Enqueue((seat, data));
    }

    void VoiceDrain(ClassLink link)
    {
        while (true)
        {
            (int seat, byte[] data) packet;
            lock (_vIn)
            {
                if (_vIn.Count == 0) return;
                packet = _vIn.Dequeue();
            }
            if (packet.seat < 0 || packet.seat >= _vEars.Length || packet.seat == link.Seat || VoiceMuted(link, packet.seat)) continue;
            if (packet.data == null || _vEars[packet.seat] is not { } ear) continue;
            var pcm = new short[VoiceCodec.Samples];
            if (!VoiceCodec.Decode(packet.data, pcm)) continue;
            int step = (sbyte)(packet.data[0] - ear.Seq);
            if (ear.Quiet < 0.5f && step <= 0 && step > -32) continue;   // powtórka albo spóźniony pakiet
            ear.Seq = packet.data[0];
            ear.Quiet = 0f;
            ear.Queue.Enqueue(pcm);
            while (ear.Queue.Count > VoiceQueueMax) ear.Queue.Dequeue();   // zator: gubimy najstarsze, opóźnienie nie rośnie
        }
    }

    void VoicePlay(VoiceEar ear, Vector3 at, float dt)
    {
        ear.Quiet += dt;
        ear.Heard += dt;
        ear.Player.GlobalPosition = at;
        if (!ear.Primed && ear.Queue.Count > 0 && (ear.Queue.Count >= 2 || ear.Quiet > 0.08f))
        {
            if (!ear.Player.Playing || ear.Playback == null)
            {
                ear.Player.Play();
                ear.Playback = ear.Player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
                ear.Cap = ear.Playback?.GetFramesAvailable() ?? 0;
            }
            ear.Primed = ear.Playback != null;
        }
        if (ear.Primed && ear.Playback is { } playback)
        {
            while (ear.Queue.Count > 0)
            {
                int free = playback.GetFramesAvailable();
                if (free < VoiceCodec.Samples || ear.Cap - free >= VoiceAhead) break;
                short[] pcm = ear.Queue.Dequeue();
                for (int i = 0; i < pcm.Length; i++) _vOut[i] = new Vector2(pcm[i], pcm[i]) / 32768f;
                playback.PushBuffer(_vOut);
                ear.Heard = 0f;
            }
            if (ear.Queue.Count == 0 && ear.Quiet > 0.2f) ear.Primed = false;   // po przerwie znów zbieramy zapas
        }
        if (ear.Quiet > 1.5f && ear.Player.Playing) VoiceHush(ear);
    }

    static void VoiceHush(VoiceEar ear)
    {
        ear.Queue.Clear();
        ear.Primed = false;
        ear.Playback = null;
        ear.Heard = 9f;
        if (ear.Player.Playing) ear.Player.Stop();
    }

    // ---------- HUD ----------

    static string VoiceName(int seat) => seat == 4 ? "Prowadzący" : $"Student {seat + 1}";

    void VoiceHud(ClassLink link)
    {
        if (_vPanel == null || _vLabel == null) return;
        var text = new StringBuilder(_vMicError ?? (_vTalking ? _vSilent > 1.5f ? "Mikrofon milczy — sprawdź system" : "MÓWISZ…" : "V — mów  ·  F1–F5 wycisz"));
        if (link.Lag > 2.5f) text.Insert(0, $"Brak odpowiedzi gospodarza ({Mathf.FloorToInt(link.Lag)} s)\n");
        else if (link.Notice != "") text.Insert(0, link.Notice.Replace(". ", ".\n") + "\n");
        for (int seat = 0; seat < _vEars.Length; seat++)
        {
            if (seat == link.Seat || _vEars[seat] is not { } ear) continue;
            if (VoiceMuted(link, seat)) text.Append($"\nF{seat + 1}  {VoiceName(seat)} — wyciszony");
            else if (ear.Heard < 0.3f) text.Append($"\n» {VoiceName(seat)} mówi");
        }
        string now = text.ToString();
        if (now == _vText) return;
        _vText = now;
        _vLabel.Text = now;
        _vPanel.AddThemeStyleboxOverride("panel", (_vTalking && _vMicError == null ? _vBoxLive : _vBoxIdle)!);
    }
}

/// IMA ADPCM 4 bity/próbkę. Pakiet 324 bajty = 40 ms mono 16 kHz: [numer][indeks kroku][predyktor LE] + 320 bajtów kodu.
/// Każdy pakiet niesie stan kodera, więc dekoduje się sam, bez poprzednich.
public static class VoiceCodec
{
    public const int Samples = 640, Header = 4, PacketSize = Header + Samples / 2;

    static readonly int[] Steps =
    {
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
        130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066,
        2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767,
    };
    static readonly int[] Shift = { -1, -1, -1, -1, 2, 4, 6, 8 };

    static void Apply(int code, ref int pred, ref int index)
    {
        int step = Steps[index], delta = step >> 3;
        if ((code & 4) != 0) delta += step;
        if ((code & 2) != 0) delta += step >> 1;
        if ((code & 1) != 0) delta += step >> 2;
        pred = Math.Clamp((code & 8) != 0 ? pred - delta : pred + delta, short.MinValue, short.MaxValue);
        index = Math.Clamp(index + Shift[code & 7], 0, Steps.Length - 1);
    }

    /// pred i index to stan kodera niesiony między ramkami jednej wypowiedzi (na starcie zera).
    public static byte[] Encode(ReadOnlySpan<short> pcm, byte seq, ref int pred, ref int index)
    {
        var packet = new byte[PacketSize];
        pred = Math.Clamp(pred, short.MinValue, short.MaxValue);
        index = Math.Clamp(index, 0, Steps.Length - 1);
        packet[0] = seq;
        packet[1] = (byte)index;
        packet[2] = (byte)pred;
        packet[3] = (byte)(pred >> 8);
        for (int i = 0; i < Samples; i++)
        {
            int step = Steps[index], diff = (i < pcm.Length ? pcm[i] : 0) - pred, code = 0;
            if (diff < 0) { code = 8; diff = -diff; }
            if (diff >= step) { code |= 4; diff -= step; }
            if (diff >= step >> 1) { code |= 2; diff -= step >> 1; }
            if (diff >= step >> 2) code |= 1;
            Apply(code, ref pred, ref index);
            packet[Header + (i >> 1)] |= (byte)((i & 1) == 0 ? code : code << 4);
        }
        return packet;
    }

    public static bool Decode(ReadOnlySpan<byte> packet, Span<short> pcm)
    {
        if (packet.Length != PacketSize || pcm.Length < Samples || packet[1] >= Steps.Length) return false;
        int index = packet[1], pred = (short)(packet[2] | packet[3] << 8);
        for (int i = 0; i < Samples; i++)
        {
            int code = (packet[Header + (i >> 1)] >> ((i & 1) * 4)) & 15;
            Apply(code, ref pred, ref index);
            pcm[i] = (short)pred;
        }
        return true;
    }

    /// Test bez dźwięku i plików: 1 s sygnału, pakiety dekodowane od końca (każdy osobno), wynik to SNR.
    public static string SelfTest()
    {
        const int frames = 25;
        var src = new short[frames * Samples];
        for (int i = 0; i < src.Length; i++)
        {
            double t = i / 16000.0;
            src[i] = (short)(9000 * Math.Sin(Math.Tau * (180 + 900 * t) * t) + 3000 * Math.Sin(Math.Tau * 2300 * t));
        }
        var packets = new byte[frames][];
        int pred = 0, index = 0;
        for (int f = 0; f < frames; f++) packets[f] = Encode(src.AsSpan(f * Samples, Samples), (byte)f, ref pred, ref index);
        var dst = new short[src.Length];
        bool ok = true;
        for (int f = frames - 1; f >= 0; f--) ok &= packets[f].Length <= 360 && Decode(packets[f], dst.AsSpan(f * Samples, Samples));
        ok &= !Decode(new byte[PacketSize - 1], dst) && !Decode(new byte[] { 0, 200, 0, 0 }, dst);
        double signal = 0, noise = 0;
        for (int i = Samples; i < src.Length; i++)   // pierwsza ramka to rozbieg kroku od zera
        {
            signal += (double)src[i] * src[i];
            noise += (double)(src[i] - dst[i]) * (src[i] - dst[i]);
        }
        double snr = 10 * Math.Log10(signal / Math.Max(noise, 1));
        return $"VoiceCodec: pakiet {PacketSize} B, SNR {snr:0.0} dB — {(ok && snr > 18 ? "OK" : "BŁĄD")}";
    }
}
