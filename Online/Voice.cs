using Godot;
using System;
using System.Collections.Generic;
using System.Text;

namespace OstatniaLawka;

/// Czat głosowy w sali: mikrofon jest otwarty przez całą rundę, V wycisza siebie, głosy innych słychać z ich miejsc.
/// Szept niesie się na sąsiednie ławki, mowa na głos po całej sali. Nic nie trafia na dysk, własnego głosu nie słychać
/// (szyna mikrofonu jest wyciszona, własne miejsce nie ma głośnika).
public partial class OnlineRoom
{
    const int VoiceRate = 16000, VoiceQueueMax = 6, VoiceAhead = 1600;   // kolejka do 240 ms, w generatorze do 100 ms
    const float VoiceGain = 1.6f, VoiceAway = 0.5f;                       // po tylu sekundach bez fokusu okna mikrofon się wyłącza
    static readonly StringName VoiceMicBus = "VoiceMic";

    internal enum VoiceState { NoMic, Muted, Silent, Live }

    sealed class VoiceEar
    {
        public AudioStreamPlayer3D Player = null!;
        public AudioStreamGeneratorPlayback? Playback;
        public readonly Queue<(short[] Pcm, float Loud, float Level)> Queue = new();
        public VoiceMeter Meter = null!;
        public int Cap;
        public bool Primed;
        public byte Seq;
        public float Quiet = 9f, Heard = 9f, Loud, Volume;
    }

    ClassLink? _vLink;
    Window? _vWindow;
    bool _vOff;
    string? _vMicError;
    readonly VoiceEar?[] _vEars = new VoiceEar?[5];
    // Według numerów osób: zostają na kolejne rundy i idą za graczem na inne miejsce.
    readonly HashSet<int> _vMuted = new();
    readonly Dictionary<int, VoiceMeter> _vMeters = new();
    readonly bool[] _vKeys = new bool[5];
    ClassLink? _vMuteLink;
    readonly Queue<(int Seat, byte[] Data)> _vIn = new();
    readonly Vector2[] _vOut = new Vector2[VoiceCodec.Samples];

    // Własny mikrofon. Wybór i zgoda obowiązują do zamknięcia gry.
    static bool _vSelfMute, _vInformed;
    bool _vPress;
    float _vAway, _vRead;

    // Nadawanie: mikrofon -> mono 16 kHz -> ramki po 40 ms -> bramka.
    AudioStreamPlayer? _vMic;
    AudioEffectCapture? _vCapture;
    bool _vRunning;
    readonly short[] _vPcm = new short[VoiceCodec.Samples], _vDec = new short[VoiceCodec.Samples];
    VoiceSender _vSender = new();
    VoiceMeter _vOwn = new();
    int _vFill, _vPred, _vIndex, _vFade;
    byte _vSeq;
    double _vStep = 3, _vPos, _vPlayed;                                  // _vPlayed: energia głosów oddanych do głośnika od ostatniej ramki
    float _vLowA = 1f, _vLow1, _vLow2, _vPrev, _vSilent, _vSent = 9f;

    PanelContainer? _vPanel;
    VoiceIcon? _vIcon;
    VoiceSign? _vSign;
    Label? _vLabel;
    StyleBoxFlat? _vBoxIdle, _vBoxLive;
    string _vText = "";

    void VoiceBegin(ClassLink link)
    {
        VoiceClear();
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--voice-test") >= 0) GD.Print(VoiceCodec.SelfTest());
        _vLink = link;
        if (_vMuteLink != link) { _vMuted.Clear(); _vMeters.Clear(); }
        _vMuteLink = link;
        link.VoiceReceived += VoiceIncoming;
        if (!_vInformed) _vSelfMute = true;         // runda ruszyła, zanim gracz przeczytał o mikrofonie: włącza go sam
        _vInformed = true;
        _vOff = DisplayServer.GetName() == "headless" || OS.HasFeature("dedicated_server");
        if (_vOff) return;

        _vWindow = GetWindow();
        for (int seat = 0; seat < _vEars.Length; seat++)
        {
            if (seat == link.Seat) continue;
            var player = new AudioStreamPlayer3D
            {
                Stream = new AudioStreamGenerator { MixRate = VoiceRate, BufferLength = 0.2f },
                Bus = AudioServer.GetBusIndex("Sfx") >= 0 ? "Sfx" : "Master",
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled,       // odległość liczy Speech.Gain, bo zależy od głośności mówcy
                MaxDb = 6f, PanningStrength = 1.5f,
            };
            AddChild(player);
            _vEars[seat] = new VoiceEar { Player = player };
        }

        _vMicError = VoiceMicCheck();
        _vPress = true;                             // klawisz trzymany od lobby nie liczy się jako wciśnięcie
        _vBoxIdle = UiKit.PaperBox(UiKit.Paper, 12, 6);
        _vBoxLive = UiKit.PaperBox(UiKit.Note, 12, 6);
        _vPanel = UiKit.Place(new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 1f, 0.5f, -252, -70, 236, 36);
        _vPanel.GrowHorizontal = Control.GrowDirection.Begin;       // dłuższy komunikat nie wychodzi za krawędź ekranu
        _vPanel.AddThemeStyleboxOverride("panel", _vBoxIdle);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        _vPanel.AddChild(row);
        _vIcon = new VoiceIcon();
        row.AddChild(_vIcon);
        _vLabel = UiKit.Lbl("", 17, UiKit.Ink, UiKit.PlainBold);
        _vLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        row.AddChild(_vLabel);
        _hud.AddChild(_vPanel);
        if (link.Teacher) _hud.AddChild(_vSign = UiKit.Full(new VoiceSign()));
        _vText = "";
    }

    void VoiceMicOpen()
    {
        _vMicError = VoiceMicCheck();
        if (_vMicError != null || _vMic != null) return;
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

    bool VoiceMuted(ClassLink link, int seat) => _vMuted.Contains(link.Person(seat));

    /// Mikrofon działa tylko w trwającej rundzie, gdy gracz o tym wie, nie wyciszył się i jest w oknie gry.
    internal static bool VoiceWants(bool informed, bool muted, bool playing, bool over, float away) =>
        informed && !muted && playing && !over && away < VoiceAway;

    internal static VoiceState VoiceStateOf(string? error, bool muted, bool running, float sinceSent) =>
        muted ? VoiceState.Muted : error != null ? VoiceState.NoMic : running && sinceSent < 0.2f ? VoiceState.Live : VoiceState.Silent;

    void VoiceView(ClassLink link, float dt)
    {
        if (_vLink != link) return;
        VoiceDrain(link);
        if (_vOff) return;

        bool focus = _vWindow != null && _vWindow.HasFocus();
        _vAway = focus ? 0f : _vAway + dt;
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

        bool typing = GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit || link.Teacher && link.Match.Mini;     // hasło w laptopie
        bool press = focus && !typing && Input.IsPhysicalKeyPressed(Key.V);
        if (press && !_vPress)
        {
            // Bez mikrofonu V sprawdza jeszcze raz: mógł zostać podłączony już w trakcie rundy.
            if (_vSelfMute || _vMicError == null) _vSelfMute = !_vSelfMute;
            _vMicError = VoiceMicCheck();
        }
        _vPress = press;
        bool want = VoiceWants(_vInformed, _vSelfMute, _playing && G.S.Phase != GamePhase.Menu, link.Match.Over, _vAway);
        if (want && _vMicError == null && !_vRunning) VoiceMicOpen();
        VoiceRun(want && _vMicError == null);
        _vSent += dt;
        if (_vRunning) VoiceCapture(link, dt);

        var cam = GetViewport().GetCamera3D();
        for (int seat = 0; seat < _vEars.Length; seat++)
            if (_vEars[seat] is { } ear) VoicePlay(ear, VoicePosition(link, seat), cam, dt);
        if (_vSign != null) VoiceSigns(link, cam, dt);
        VoiceHud(link);
    }

    void VoiceClear()
    {
        VoiceRun(false);
        if (_vLink != null) _vLink.VoiceReceived -= VoiceIncoming;
        _vLink = null;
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
        if (_vSign != null && IsInstanceValid(_vSign)) _vSign.QueueFree();
        _vPanel = null;
        _vLabel = null;
        _vIcon = null;
        _vSign = null;
    }

    // ---------- lobby ----------

    HBoxContainer? _vCard;
    VoiceIcon? _vCardIcon;
    Label? _vCardText;
    InkButton? _vCardButton;

    /// Wiersz w lobby: mikrofon będzie otwarty w rundzie i można się od razu wyciszyć. Bez jego pokazania mikrofon się nie włączy.
    void VoiceLobby(ClassLink? link, float dt)
    {
        if (_vCard == null)
        {
            if (link == null) return;
            _vCard = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _vCard.AddThemeConstantOverride("separation", 14);
            _vCard.AddChild(_vCardIcon = new VoiceIcon());
            _vCard.AddChild(_vCardText = UiKit.Lbl("", 19, UiKit.Ink, UiKit.Plain));
            _vCard.AddChild(_vCardButton = UiKit.Btn("", false, () => _vSelfMute = !_vSelfMute, 19));
            _vCardButton.CustomMinimumSize = new Vector2(190, 44);
            var box = _status.GetParent();
            box.AddChild(_vCard);
            box.MoveChild(_vCard, _status.GetIndex());
        }
        _vCard.Visible = link != null && link.Seat >= 0;
        if (!_vCard.Visible) return;
        if ((_vRead += dt) > 2f) _vInformed = true;
        _vCardIcon!.Set(_vSelfMute ? VoiceState.Muted : VoiceState.Silent, 0f);
        _vCardText!.Text = _vSelfMute ? "W rundzie będziesz wyciszony. V włącza mikrofon."
            : "Uwaga: w rundzie mikrofon jest cały czas otwarty. V wycisza. Najlepiej w słuchawkach.";
        _vCardButton!.Text = _vSelfMute ? "Włącz mikrofon" : "Wycisz mnie";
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

    void VoiceRun(bool on)
    {
        if (on == _vRunning) return;
        if (_vMic == null || _vCapture == null || !IsInstanceValid(_vMic)) { _vRunning = false; return; }
        if (on)
        {
            float mix = Mathf.Max(8000f, AudioServer.GetMixRate());
            _vStep = mix / VoiceRate;
            _vLowA = mix <= VoiceRate * 1.05f ? 1f : 1f - Mathf.Exp(-Mathf.Tau * 6800f / mix);   // filtr przed zejściem do 16 kHz
            _vPos = _vPlayed = 0;
            _vLow1 = _vLow2 = _vPrev = _vSilent = 0f;
            _vFill = _vPred = _vIndex = _vFade = 0;
            _vSender = new VoiceSender();
            _vCapture.ClearBuffer();
            _vMic.Play();
            _vRunning = true;
            return;
        }
        _vRunning = false;
        _vMic.Stop();   // zatrzymuje też wejście sterownika: mikrofon nie zostaje włączony
        _vCapture.ClearBuffer();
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
                if (_vFill < _vPcm.Length) continue;
                _vFill = 0;
                float played = Speech.Db((float)Math.Sqrt(_vPlayed));
                _vPlayed = 0;
                _vSender.Feed(_vPcm, played, pcm => VoiceSend(link, pcm));
            }
            _vPos -= 1.0;
            _vPrev = _vLow2;
        }
    }

    void VoiceSend(ClassLink link, short[] pcm)
    {
        _vOwn.Feed(pcm, _vSent > 0.3f);
        _vSent = 0f;
        link.SendVoice(VoiceCodec.Encode(pcm, _vSeq++, ref _vPred, ref _vIndex));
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
            int who = link.Person(packet.seat);
            if (!_vMeters.TryGetValue(who, out var meter)) _vMeters[who] = meter = new VoiceMeter();
            meter.Feed(pcm, ear.Quiet > 0.3f);
            ear.Meter = meter;
            ear.Seq = packet.data[0];
            ear.Quiet = 0f;
            ear.Queue.Enqueue((pcm, meter.Loud, meter.Level));
            while (ear.Queue.Count > VoiceQueueMax) ear.Queue.Dequeue();   // zator: gubimy najstarsze, opóźnienie nie rośnie
        }
    }

    void VoicePlay(VoiceEar ear, Vector3 at, Camera3D? cam, float dt)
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
        // Wyrównanie czułości mikrofonu jest stałe dla osoby i takie samo dla szeptu i krzyku, więc szeptu nie wyciąga na wierzch.
        float gain = Speech.Gain(ear.Loud, cam == null ? 0f : cam.GlobalPosition.DistanceTo(at))
            * Mathf.DbToLinear(ear.Meter is { Known: true } m ? Mathf.Clamp(-22f - m.Own, -8f, 8f) : 0f);
        ear.Volume = MeshKit.Damp(ear.Volume, gain, 18f, dt);
        ear.Player.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.0001f, ear.Volume));
        if (ear.Primed && ear.Playback is { } playback)
        {
            while (ear.Queue.Count > 0)
            {
                int free = playback.GetFramesAvailable();
                if (free < VoiceCodec.Samples || ear.Cap - free >= VoiceAhead) break;
                var (pcm, loud, level) = ear.Queue.Dequeue();
                for (int i = 0; i < pcm.Length; i++) _vOut[i] = new Vector2(pcm[i], pcm[i]) / 32768f;
                playback.PushBuffer(_vOut);
                ear.Loud = loud;
                float amp = Mathf.DbToLinear(level) * gain;
                _vPlayed += amp * amp;
                if (gain > 0.03f && level > Speech.Silent) ear.Heard = 0f;       // kogo nie słychać, tego HUD nie zdradza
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
        if (_vPanel == null || _vLabel == null || _vIcon == null) return;
        var state = VoiceStateOf(_vMicError, _vSelfMute, _vRunning, _vSent);
        _vIcon.Set(state, _vOwn.Loud);
        var text = new StringBuilder(state switch
        {
            VoiceState.Muted => "Wyciszony  ·  V włącza",
            VoiceState.NoMic => _vMicError + "  ·  V sprawdź",
            VoiceState.Live => _vOwn.Loud >= Speech.Aloud ? "Mówisz NA GŁOS" : "Szepczesz",
            _ => _vRunning && _vSilent > 1.5f ? "Mikrofon milczy — sprawdź system" : "Mikrofon otwarty  ·  V wycisza",
        });
        if (link.Lag > 2.5f) text.Insert(0, $"Brak odpowiedzi gospodarza ({Mathf.FloorToInt(link.Lag)} s)\n");
        else if (link.Notice != "") text.Insert(0, link.Notice.Replace(". ", ".\n") + "\n");
        for (int seat = 0; seat < _vEars.Length; seat++)
        {
            if (seat == link.Seat || _vEars[seat] is not { } ear) continue;
            if (VoiceMuted(link, seat)) text.Append($"\nF{seat + 1}  {VoiceName(seat)} — wyciszony");
            else if (ear.Heard < 0.3f) text.Append($"\n» {VoiceName(seat)} {(ear.Loud >= Speech.Aloud ? "mówi" : "szepcze")}");
        }
        string now = text.ToString();
        if (now == _vText) return;
        _vText = now;
        _vLabel.Text = now;
        _vPanel.AddThemeStyleboxOverride("panel", (state == VoiceState.Live ? _vBoxLive : _vBoxIdle)!);
    }

    /// Prowadzący: z której strony ktoś gada na głos. Kierunek co 30°, bez wskazania ławki.
    void VoiceSigns(ClassLink link, Camera3D? cam, float dt)
    {
        for (int i = 0; i < Seats; i++)
        {
            bool on = cam != null && link.Match.AloudNow(i) && !link.Match.Over && !link.Match.Mini && !VoiceMuted(link, i);
            float side = 0f;
            if (on)
            {
                var to = cam!.GlobalTransform.AffineInverse() * VoicePosition(link, i);
                side = Mathf.Snapped(Mathf.Atan2(to.X, -to.Z), Mathf.Pi / 6f);
            }
            _vSign!.Set(i, on, side, dt);
        }
        _vSign!.QueueRedraw();
    }
}

/// Mikrofon narysowany w czterech stanach: nadajesz, cisza, wyciszony, brak mikrofonu.
public partial class VoiceIcon : Control
{
    OnlineRoom.VoiceState _state = OnlineRoom.VoiceState.Silent;
    int _bars;

    public VoiceIcon()
    {
        CustomMinimumSize = new Vector2(40f, 30f);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    internal void Set(OnlineRoom.VoiceState state, float loud)
    {
        int bars = state != OnlineRoom.VoiceState.Live ? 0 : loud >= Speech.Aloud ? 3 : 1;
        if (state == _state && bars == _bars) return;
        _state = state;
        _bars = bars;
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool off = _state is OnlineRoom.VoiceState.Muted or OnlineRoom.VoiceState.NoMic;
        var ink = _state switch { OnlineRoom.VoiceState.Live => UiKit.GreenPen, OnlineRoom.VoiceState.Silent => UiKit.Ink, _ => UiKit.RedPen };
        var body = _state == OnlineRoom.VoiceState.NoMic ? UiKit.InkFaint : ink;
        DrawLine(new Vector2(12f, 7f), new Vector2(12f, 14f), body, 9f);
        DrawCircle(new Vector2(12f, 7f), 4.5f, body);
        DrawCircle(new Vector2(12f, 14f), 4.5f, body);
        DrawArc(new Vector2(12f, 14f), 8.5f, 0f, Mathf.Pi, 14, body, 2.4f, true);
        DrawLine(new Vector2(12f, 22f), new Vector2(12f, 27f), body, 2.4f);
        DrawLine(new Vector2(6f, 27.5f), new Vector2(18f, 27.5f), body, 2.4f);
        for (int i = 0; i < _bars; i++) DrawArc(new Vector2(17f, 12f), 6f + 5f * i, -0.75f, 0.75f, 10, ink, 2.6f, true);
        if (off) DrawLine(new Vector2(2f, 3f), new Vector2(23f, 27f), UiKit.RedPen, 3.4f, true);
        if (_state == OnlineRoom.VoiceState.NoMic) DrawString(UiKit.PlainBold, new Vector2(27f, 22f), "?", HorizontalAlignment.Left, -1, 20, UiKit.RedPen);
    }
}

/// Fale dźwięku wokół celownika prowadzącego.
public partial class VoiceSign : Control
{
    readonly float[] _show = new float[LessonMatch.Seats], _side = new float[LessonMatch.Seats];

    public VoiceSign() { MouseFilter = MouseFilterEnum.Ignore; }

    public void Set(int i, bool on, float side, float dt)
    {
        _show[i] = Mathf.MoveToward(_show[i], on ? 1f : 0f, dt * 2.5f);
        if (on) _side[i] = side;
    }

    public override void _Draw()
    {
        for (int i = 0; i < _show.Length; i++)
        {
            if (_show[i] <= 0f) continue;
            float a = _side[i] - Mathf.Pi * 0.5f;       // 0 = przed siebie, czyli do góry ekranu
            for (int k = 0; k < 3; k++)
                DrawArc(Size * 0.5f, 150f + 13f * k, a - 0.10f - 0.04f * k, a + 0.10f + 0.04f * k, 12, new Color(UiKit.Note, _show[i] * (0.5f - 0.13f * k)), 4f, true);
        }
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
