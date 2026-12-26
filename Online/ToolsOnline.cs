using Godot;
using System;

namespace OstatniaLawka;

// Tryb z dymem: spluwka na kapusia i okno. Gospodarz liczy stan, reszta dostaje go w swoim kawałku migawki (48 bajtów).
internal sealed partial class LessonMatch
{
    public const byte ActStun = 50, ActOpen = 51, ActShut = 52;
    public const int Pellets = 3;                 // kulek na rundę
    public const float StunSeconds = 10f, VentOpen = 3f, WinJam = 15f, WinGaze = 0.9f;
    public static readonly Vector3 WinAt = new(-4f, 1.85f, Layout.WindowZ[^1]);

    public bool WinOpen;
    public float WinAmt, WinCool, SnitchOff;      // WinAmt 0..1 uchylenie, WinCool sekundy do ponownego otwarcia
    public byte Orders, Stuns, WinBy;             // liczniki zdarzeń i kto otworzył
    public readonly byte[] Shots = new byte[Seats];

    public float Vent => 1f + (VentOpen - 1f) * WinAmt;
    public bool SnitchDisabled => SnitchOff > 0f;

    /// Czy prowadzący z tego miejsca patrzy na okno.
    public bool OnWindow(Vector3 head, float yaw, float pitch) => LookDir(yaw, pitch).Dot(((Aula ? new Vector3(-6.6f, 3.3f, 4f) : WinAt) - head).Normalized()) > WinGaze;

    public void ToolsStart()
    {
        WinOpen = false;
        WinAmt = WinCool = SnitchOff = 0f;
        WinBy = 0;
        Array.Clear(Shots);
    }

    public void ToolsStep(float dt)
    {
        if (Stage != Phase.Playing || Over) return;
        SnitchOff = MathF.Max(0f, SnitchOff - dt);
        if (!WinOpen) WinCool = MathF.Max(0f, WinCool - dt);
        WinAmt = Mathf.MoveToward(WinAmt, WinOpen ? 1f : 0f, dt / (WinOpen ? 0.6f : 0.2f));
        if (SnitchOff > 0f) { Snitch = 0; Target = -1; StepT = MathF.Max(StepT, 2f); }
    }

    public void ToolsAct(int seat, byte code, byte value)
    {
        if (Stage != Phase.Playing || Over) return;
        bool pupil = (uint)seat < Seats && Class[seat].Active;
        switch (code)
        {
            case ActStun:
                if (!pupil || Shots[seat] >= Pellets) break;
                Shots[seat]++;
                SnitchOff = StunSeconds;
                Stuns++;
                if (Snitch != 3 && Target >= 0) Class[Target].Told = 0f;
                Snitch = 0; Target = -1; StepT = MathF.Max(StepT, 2f);
                break;
            case ActOpen:
                if (!pupil || WinOpen || WinCool > 0f) break;
                WinOpen = true;
                WinBy = (byte)seat;
                break;
            case ActShut:
                if (seat != Seats || !WinOpen || State is Pose.Write or Pose.Back || !OnWindow(Head, Yaw, Pitch)) break;
                WinOpen = false;
                WinCool = WinJam;
                Orders++;
                break;
        }
    }

    public void ToolsPack(byte[] b, int at)
    {
        b[at] = (byte)(WinOpen ? 1 : 0);
        b[at + 1] = (byte)Math.Clamp((int)MathF.Ceiling(WinCool * 4f), 0, 255);
        b[at + 2] = (byte)Math.Clamp((int)MathF.Ceiling(SnitchOff * 10f), 0, 255);
        b[at + 3] = Orders;
        b[at + 4] = Stuns;
        b[at + 5] = WinBy;
        b[at + 6] = (byte)Math.Clamp((int)(WinAmt * 255f), 0, 255);
        for (int i = 0; i < Seats; i++) b[at + 7 + i] = Shots[i];
    }

    public void ToolsRead(byte[] b, int at)
    {
        WinOpen = (b[at] & 1) != 0;
        WinCool = b[at + 1] / 4f;
        SnitchOff = b[at + 2] / 10f;
        Orders = b[at + 3];
        Stuns = b[at + 4];
        WinBy = b[at + 5];
        WinAmt = b[at + 6] / 255f;
        for (int i = 0; i < Seats; i++) Shots[i] = b[at + 7 + i];
    }
}

public partial class OnlineRoom
{
    Label? _toolTip;
    ClassLink? _toolLink;
    bool _toolsOn, _wKey, _fKey, _winWas;
    byte _orders, _stuns;

    void ToolsBegin(ClassLink link)
    {
        var m = link.Match;
        _toolsOn = true;
        _toolLink = link;
        _wKey = _fKey = true;                     // klawisz trzymany od lobby nie liczy się jako wciśnięcie
        _winWas = m.WinOpen;
        _orders = m.Orders;
        _stuns = m.Stuns;
        Bus.PelletHit -= ToolsHit;
        if (!link.Teacher)
        {
            Inventory.Set(ItemId.Tube, 1);
            Inventory.Set(ItemId.Pellets, LessonMatch.Pellets);
            Bus.PelletHit += ToolsHit;
        }
        if (_toolTip == null)
        {
            _toolTip = UiKit.Lbl("", 20, Colors.White, UiKit.PlainBold);
            _toolTip.HorizontalAlignment = HorizontalAlignment.Center;
            _toolTip.VerticalAlignment = VerticalAlignment.Center;
            _toolTip.MouseFilter = Control.MouseFilterEnum.Ignore;
            _toolTip.AddThemeConstantOverride("outline_size", 7);
            _toolTip.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.07f, 0.12f, 0.85f));
            _hud.AddChild(_toolTip);
        }
        if (link.Teacher) UiKit.Place(_toolTip, 0.5f, 1f, -500, -102, 1000, 36);
        else UiKit.Place(_toolTip, 0f, 1f, 26, -72, 460, 36);
        if (!link.Teacher) _toolTip.HorizontalAlignment = HorizontalAlignment.Left;
        else _toolTip.HorizontalAlignment = HorizontalAlignment.Center;
        _toolTip.Visible = true;
    }

    /// Hak w Sit, po wyzerowaniu wejścia: spluwka pod 1 (trzymaj, celuj, puść).
    void ToolsInput(bool on) => G.In.Tube = on && Input.IsPhysicalKeyPressed(Key.Key1);

    void ToolsHit(PelletTarget kind, int who, Vector3 at)
    {
        if (kind == PelletTarget.Snitch && _toolsOn) _toolLink?.Act(LessonMatch.ActStun);
    }

    void ToolsView(ClassLink link, float dt)
    {
        if (!_toolsOn) return;
        var m = link.Match;
        var s = G.S;
        bool teacher = link.Teacher;
        bool on = GetWindow().HasFocus() && !m.Over && (teacher || s.Phase == GamePhase.Playing);
        bool aimed = teacher && m.OnWindow(_cam.Position, _tYaw, _tPitch);

        bool w = !teacher && Input.IsPhysicalKeyPressed(Key.W);
        if (w && !_wKey && on)
        {
            if (m.WinOpen) Note("Okno jest już otwarte.", 2f);
            else if (m.WinCool > 0f) Note($"Okno się zacięło. Spróbuj za {Mathf.CeilToInt(m.WinCool)} s.", 2f);
            else link.Act(LessonMatch.ActOpen);
        }
        _wKey = w;

        bool f = teacher && Input.IsPhysicalKeyPressed(Key.F);
        if (f && !_fKey && on)
        {
            if (!m.WinOpen) Note("Okno jest zamknięte.", 2f);
            else if (_held || _turn > 0f) Note("Najpierw odwróć się do sali.", 2f);
            else if (!aimed) Note("Spójrz na otwarte okno z tyłu sali i wciśnij F.", 2.5f);
            else link.Act(LessonMatch.ActShut);
        }
        _fKey = f;

        if (m.WinOpen != _winWas)
        {
            _winWas = m.WinOpen;
            if (m.WinOpen)
                Note(teacher ? "Ktoś otworzył okno! Spójrz na nie i wciśnij F." : m.WinBy == link.Seat
                    ? "Okno otwarte. Dym ucieka trzy razy szybciej." : "Ktoś otworzył okno. Dym ucieka szybciej.", 4f);
        }
        if (m.Orders != _orders)
        {
            _orders = m.Orders;
            Bus.RaiseTeacherSaid("Proszę natychmiast zamknąć to okno!");
            if (!teacher) Note($"Prowadzący kazał zamknąć okno. Zacięte na {LessonMatch.WinJam:0} s.", 3.5f);
        }
        if (m.Stuns != _stuns)
        {
            _stuns = m.Stuns;
            Note(teacher ? "Kapuś oberwał kulką i przysnął." : $"Kapuś oberwał kulką. Śpi przez {LessonMatch.StunSeconds:0} s.", 3.5f);
        }

        // Okno i śpiący kapuś u wszystkich, kłęby w sali rzedną w tempie gospodarza.
        _game.Room.OnlineWindow(m.WinOpen, dt);
        _game.Students.OnlineStun(m.Over ? 0f : m.SnitchOff, dt);
        s.Mod.SmokeDecay = m.Vent;

        var tip = _toolTip!;
        tip.Visible = !m.Over && (teacher ? m.WinOpen : s.Phase == GamePhase.Playing);
        if (!tip.Visible) return;
        if (teacher)
        {
            tip.Text = aimed ? "F  każ zamknąć okno" : "Okno otwarte: dym ucieka. Spójrz na nie i wciśnij F";
            tip.Modulate = aimed ? UiKit.Note : Colors.White;
        }
        else
        {
            int left = Inventory.Has(ItemId.Pellets);
            string tube = s.TubeRaise > 0.5f ? "puść 1, strzel" : left > 0 ? $"1  spluwka ({left})" : "kulki się skończyły";
            string win = m.WinOpen ? "okno otwarte" : m.WinCool > 0f ? $"okno za {Mathf.CeilToInt(m.WinCool)} s" : "W  okno";
            string nap = m.SnitchOff > 0f ? $"   ·   kapuś śpi {Mathf.CeilToInt(m.SnitchOff)} s" : "";
            tip.Text = $"{tube}   ·   {win}{nap}";
            tip.Modulate = Colors.White;
        }
    }

    void ToolsClear()
    {
        Bus.PelletHit -= ToolsHit;
        if (_toolTip != null) _toolTip.Visible = false;
        if (!_toolsOn) return;
        _toolsOn = false;
        _toolLink = null;
        if (_stashed)                             // plecak z gry solo jeszcze czeka: sprzęt rundy znika
        {
            Inventory.Set(ItemId.Tube, 0);
            Inventory.Set(ItemId.Pellets, 0);
        }
        G.In.Tube = false;
        G.S.Mod.SmokeDecay = 1f;
        _game.Room.OnlineWindowOff();
        _game.Students.OnlineStunOff();
    }
}
