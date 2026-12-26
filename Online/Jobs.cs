using Godot;
using System;

namespace OstatniaLawka;

internal sealed partial class LessonMatch
{
    public const byte ActUse = 10, ActFixed = 11, ActQuit = 12, ActRefill = 13;
    public const byte JobDoor = 1, JobDesk = 2, JobBeam = 3, JobLight = 4, JobDone = 5;
    public const float JobReach = 1.25f, Stick = BoardSeconds / 1.5f;
    static readonly float[] JobTime = { 0, 3.2f, 2f, 0f, 0.6f };
    public static readonly Vector2[] JobSpot =
    {
        new(1.7f, Layout.TeacherDesk.Z), new(3.5f,-4.1f), new(1.7f,Layout.TeacherDesk.Z),
        new(1.7f,Layout.TeacherDesk.Z), new(3.5f,-4.3f)
    };
    public byte Job, Visitor, Formula, InitialChalk;
    public float JobT, Refill, Trace, Bonus;
    public bool Mini, Refilled, RollCall;
    public bool Dark => Job == JobLight;
    public float BoardLimit => Refilled ? BoardSeconds : Stick * InitialChalk / 100f;
    public float Chalk => Math.Max(0, InitialChalk / 100f + (Refilled ? 1f : 0f) - Board / Stick);
    public bool Empty => !Refilled && Board >= BoardLimit - 0.001f;
    public bool Busy => JobT > 0 || Mini || Refill > 0;
    public bool AtDesk => Pos.DistanceTo(JobSpot[0]) < JobReach;
    public bool JobNear => Job < JobDone && Pos.DistanceTo(JobSpot[Job]) < JobReach;
    readonly System.Collections.Generic.List<byte> _bagJobs = new();
    int _nextJob, _jobCount;
    float _untilJob, _remaining;

    public void JobsStart()
    {
        InitialChalk = (byte)_rng.Next(50,101);
        Visitor = new byte[] {1,4,5,6}[_rng.Next(4)];
        Formula = (byte)_rng.Next(256);
        RollCall = false;
        Job = JobDone;
        Refilled = Mini = false;
        JobT = Trace = Bonus = Refill = 0;
        // Wybrane w lobby wydarzenia na początek listy, w losowej kolejności; przy "często" lista może pójść drugi raz.
        _bagJobs.Clear();
        for (int lap = 0; lap < (EventRate == 3 ? 2 : 1); lap++)
        {
            var picked = new System.Collections.Generic.List<byte>();
            for (byte j = JobDoor; j <= JobLight; j++) if ((EventMask >> j - 1 & 1) != 0) picked.Add(j);
            for (int i = picked.Count - 1; i > 0; i--) { int k = _rng.Next(i + 1); (picked[i], picked[k]) = (picked[k], picked[i]); }
            _bagJobs.AddRange(picked);
        }
        _nextJob = 0;
        _jobCount = Math.Min(_bagJobs.Count, EventRate switch { 0 => 0, 1 => 2, 2 => _rng.Next(3,5), _ => 8 });
        _untilJob = EventRate == 3 ? Rand(25,40) : EventRate == 1 ? Rand(70,100) : Rand(45,60);
    }

    void FinishJob()
    {
        RollCall = false;
        Job = JobDone;
        JobT = 0;
        Mini = false;
        _untilJob = EventRate == 3 ? Rand(25,45) : EventRate == 1 ? Rand(90,130) : Rand(50,90);
    }

    public void JobsStep(float dt)
    {
        if (Refill > 0)
        {
            Refill = Math.Max(0, Refill-dt);
            if (Refill == 0) Refilled = true;
            return;
        }
        if (JobT > 0) { if ((JobT -= dt) <= 0)
            {
                if (Job == JobDesk && !Coop)
                {
                    JobT = 0;
                    RollCall = true;
                    AskWait = Math.Min(AskWait, Math.Max(0, AnswerTime));
                    _remaining = 32;
                }
                else FinishJob();
            } return; }
        if (Mini || Empty) return;
        if (Job != JobDone)
        {
            if ((_remaining -= dt) <= 0) FinishJob();
            return;
        }
        if (_nextJob == _jobCount || Left < 25f || (_untilJob -= dt) > 0) return;
        Job = _bagJobs[_nextJob++];
        _remaining = Job == JobBeam ? 65 : 32;
    }

    public void JobsAct(int seat, byte code, byte value)
    {
        if (seat != Seats || Stage != Phase.Playing || Over) return;
        if (code == ActRefill && Empty && AtDesk && !Busy) Refill = 1.1f;
        else if (code == ActUse && !Busy && !RollCall && !Empty && JobNear && value == Job)
        {
            if (Job == JobBeam) Mini = true;
            else JobT = JobTime[Job];
        }
        else if (code == ActFixed && Mini) FinishJob();
        else if (code == ActQuit) Mini = false;
    }

    public void JobsPack(byte[] b,int at)
    {
        b[at+8] = (byte)(RollCall ? 1 : 0);
        b[at] = Job;
        b[at+1] = (byte)((Refilled ? 1 : 0) | (Mini ? 2 : 0));
        b[at+2] = (byte)Mathf.CeilToInt(JobT*50);
        b[at+3] = Visitor;
        b[at+4] = Formula;
        b[at+5] = InitialChalk;
        b[at+6] = (byte)Mathf.CeilToInt(Refill*50);
        b[at+7] = (byte)Mathf.CeilToInt(Bonus*10);
    }

    public void JobsRead(byte[] b,int at)
    {
        RollCall = b[at+8] == 1;
        Job = Math.Clamp(b[at], JobDoor, JobDone);
        Refilled = (b[at+1]&1) != 0;
        Mini = (b[at+1]&2) != 0;
        JobT = Job == JobDone ? 0 : b[at+2]/50f;
        Visitor = b[at+3] is 1 or 4 or 5 or 6 ? b[at+3] : (byte)1;
        Formula = b[at+4];
        InitialChalk = Math.Clamp(b[at+5], (byte)50, (byte)100);
        Refill = b[at+6]/50f;
        Bonus = b[at+7]/10f;
    }
}


public partial class OnlineRoom
{
    Node3D? _jobs;
    Node3D _jMark = null!, _jChalk = null!, _jPapers = null!;
    StandardMaterial3D _jScreen = null!, _jLed = null!;
    OmniLight3D _jGlow = null!;
    CanvasLayer _jLayer = null!;
    ColorRect _jShade = null!;
    Label _jTask = null!;
    Godot.Environment? _jEnv;
    bool _jEnvOn;
    float _jEnvBright, _jDark, _jClock;
    bool _eDown;
    static readonly string[] JTask =
    {
        "Brak kredy. Podejdź do szuflady przy biurku.", "Ktoś puka. Podejdź do drzwi.", "Weź listę obecności z biurka.",
        "Zaloguj się na laptopie i napraw rzutnik.", "Zgasło światło! Włącznik jest przy drzwiach.", "",
    };
    static readonly string[] JUse = { "weź kredę", "porozmawiaj", "weź listę", "otwórz laptop", "włącz światło" };
    static readonly string[] JDoing = { "Szukasz całego kawałka kredy…", "— Masz listę obecności?  — Nie mam!", "Sprawdzasz listę…", "", "Pstryk!" };
    static readonly string[] JSeen =
    {
        "Skończyła się kreda", "Ktoś puka do drzwi", "Prowadzący sprawdza obecność", "Prowadzący walczy z rzutnikiem",
        "Zgasło światło!", "",
    };
    void JobsBegin(ClassLink link)
    {
        JobsClear();
        var root = _jobs = MeshKit.Pivot(this, Vector3.Zero, "Obowiazki");
        float hw = Layout.HalfW;
        var desk = Layout.TeacherDesk;
        float top = Mathf.Max(desk.Y, 0.74f);
        Color wood = new("8a5a33"), white = new("f3efe2"), dark = new("23262e");

        GuestBegin(link.Match.Visitor);
        if (link.Teacher) LaptopBegin();
        _jChalk = MeshKit.Pivot(root, new Vector3(desk.X-0.77f,top-0.18f,desk.Z));
        MeshKit.Box(_jChalk,new Vector3(0.39f,0.12f,0.46f),wood,new Vector3(0.19f,0,0));
        MeshKit.Box(_jChalk,new Vector3(0.018f,0.045f,0.18f),dark,new Vector3(-0.02f,0,0));
        for(int i=0;i<5;i++)
            MeshKit.Cyl(_jChalk,0.012f,0.012f,0.145f,white,new Vector3(0.13f,0.075f,i*0.04f-0.08f),new Vector3(0,0,90));

        // biurko: kartkówki i laptop od rzutnika
        _jPapers = MeshKit.Pivot(root, new Vector3(desk.X - 0.35f, top, desk.Z + 0.15f));
        for (int i = 0; i < 5; i++)
            MeshKit.Box(_jPapers, new Vector3(0.21f, 0.012f, 0.3f), i == 4 ? new Color("d94f3a") : white, new Vector3(0f, 0.008f + i * 0.013f, 0f),
                new Vector3(0f, i * 7f - 12f, 0f));
        var lap = MeshKit.Pivot(root, new Vector3(desk.X - 0.3f, top, desk.Z - 0.22f));
        lap.RotationDegrees = new Vector3(0f, 90f, 0f);          // ekran w stronę przejścia
        MeshKit.Box(lap, new Vector3(0.34f, 0.018f, 0.24f), dark, new Vector3(0f, 0.01f, 0f));
        MeshKit.Box(lap, new Vector3(0.34f, 0.23f, 0.014f), dark, new Vector3(0f, 0.13f, -0.125f), new Vector3(-12f, 0f, 0f));
        _jScreen = MeshKit.NewMat(new Color("d23a2e"), 0.4f, 0f, 1.6f);
        MeshKit.Add(lap, new BoxMesh { Size = new Vector3(0.3f, 0.19f, 0.004f) }, _jScreen, new Vector3(0f, 0.132f, -0.115f), new Vector3(-12f, 0f, 0f));

        // włącznik światła obok drzwi
        var sw = MeshKit.Pivot(root, new Vector3(hw - 0.012f, 1.3f, -4.72f));
        MeshKit.Box(sw, new Vector3(0.02f, 0.13f, 0.13f), white, Vector3.Zero);
        MeshKit.Box(sw, new Vector3(0.03f, 0.07f, 0.045f), new Color("d8d2c2"), Vector3.Zero, new Vector3(0f, 0f, 8f));
        _jLed = MeshKit.NewMat(new Color("38e07a"), 0.4f, 0f, 2f);
        MeshKit.Add(sw, new BoxMesh { Size = new Vector3(0.012f, 0.018f, 0.018f) }, _jLed, new Vector3(-0.012f, 0.085f, 0f));
        _jGlow = new OmniLight3D { LightColor = new Color("38e07a"), OmniRange = 2.6f, LightEnergy = 0f, Position = new Vector3(-0.25f, 0.1f, 0f) };
        sw.AddChild(_jGlow);

        // znacznik celu: wirujący żółty romb, tylko dla prowadzącego
        _jMark = MeshKit.Pivot(root, Vector3.Zero);
        var gold = MeshKit.NewMat(new Color("ffd23a"), 0.5f, 0f, 2.2f);
        gold.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        gold.NoDepthTest = true;
        MeshKit.Add(_jMark, new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.03f) }, gold, Vector3.Zero, new Vector3(0f, 0f, 45f));
        MeshKit.Add(_jMark, new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.03f) }, gold, new Vector3(0f, -0.17f, 0f), new Vector3(0f, 0f, 45f));

        // ekran: przyciemnienie, zadanie i laptop
        _jLayer = new CanvasLayer { Layer = 14 };
        root.AddChild(_jLayer);
        _jShade = new ColorRect { Color = new Color(0.01f, 0.02f, 0.08f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _jShade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _jLayer.AddChild(_jShade);
        _jTask = UiKit.Lbl("", 24, Colors.White, UiKit.PlainBold);
        _jTask.HorizontalAlignment = HorizontalAlignment.Center;
        _jTask.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.85f));
        _jTask.AddThemeConstantOverride("outline_size", 8);
        _jTask.MouseFilter = Control.MouseFilterEnum.Ignore;
        _jTask.AnchorLeft = 0f; _jTask.AnchorRight = 1f; _jTask.AnchorTop = _jTask.AnchorBottom = 1f;
        _jTask.OffsetTop = link.Teacher ? -215f : -260f; _jTask.OffsetBottom = -175f;
        _jLayer.AddChild(_jTask);
        _jDark = _jClock = 0f;
        _eDown = true;
    }

    void JobsClear()
    {
        if (_jEnv != null && GodotObject.IsInstanceValid(_jEnv))
        {
            _jEnv.AdjustmentBrightness = _jEnvBright;
            _jEnv.AdjustmentEnabled = _jEnvOn;
        }
        _jEnv = null;
        if (_jobs != null && GodotObject.IsInstanceValid(_jobs)) _jobs.QueueFree();
        _jobs = null;
        GuestClear();
        LaptopClear();
    }

    void JobsView(ClassLink link, float dt)
    {
        if (_jobs == null) return;
        var m = link.Match;
        bool live = m.Stage == LessonMatch.Phase.Playing && !m.Over, boss = link.Teacher;
        int job = m.Job;
        _jClock += dt;
        bool pressed = GetWindow().HasFocus() && Input.IsPhysicalKeyPressed(Key.E);
        bool interact = pressed && !_eDown;
        _eDown = pressed;
        float hw = Layout.HalfW;
        _jChalk.Position = new Vector3(Layout.TeacherDesk.X - 0.77f - 0.36f * Mathf.Sin(Mathf.Pi * m.Refill / 1.1f),0.58f,Layout.TeacherDesk.Z);
        _jPapers.Visible = job == LessonMatch.JobDesk && !m.RollCall;
        GuestView(live && job == LessonMatch.JobDoor, m.JobT > 0 && job == LessonMatch.JobDoor, dt);
        var screen = job != LessonMatch.JobBeam ? new Color("3fd27a") : _jClock % 1f < 0.5f ? new Color("d23a2e") : new Color("7a1f18");
        _jScreen.AlbedoColor = _jScreen.Emission = screen;

        // światło
        _jDark = MeshKit.Damp(_jDark, live && m.Dark ? 1f : 0f, m.Dark ? 9f : 4f, dt);
        var env = _cam.Environment;
        if (env != null && _jEnv != env)
        {
            if (_jEnv != null && GodotObject.IsInstanceValid(_jEnv)) { _jEnv.AdjustmentBrightness = _jEnvBright; _jEnv.AdjustmentEnabled = _jEnvOn; }
            _jEnv = env;
            _jEnvOn = env.AdjustmentEnabled;
            _jEnvBright = env.AdjustmentBrightness;
        }
        if (_jEnv != null)
        {
            float flick = _jDark > 0.02f && _jDark < 0.9f && m.Dark ? Mathf.Abs(Mathf.Sin(_jClock * 40f)) * 0.3f : 0f;
            _jEnv.AdjustmentEnabled = _jEnvOn || _jDark > 0.005f;
            _jEnv.AdjustmentBrightness = Mathf.Lerp(_jEnvOn ? _jEnvBright : 1f, 0.2f, Mathf.Clamp(_jDark - flick, 0f, 1f));
        }
        _jShade.Color = new Color(0.01f, 0.02f, 0.08f, (_jEnv != null ? 0.3f : 0.85f) * _jDark);
        _jGlow.LightEnergy = _jDark * 4f * (0.75f + 0.25f * Mathf.Sin(_jClock * 6f));
        _jLed.Emission = new Color("38e07a") * (1f + _jDark * 2f);

        bool refill = m.Empty || m.Refill > 0;
        int target = refill ? 0 : job;
        bool near = refill ? m.AtDesk : m.JobNear;
        bool active = live && target < LessonMatch.JobDone;
        _jMark.Visible = active && boss && !m.Busy && (!m.RollCall || refill);
        _jMark.Position = (target switch
        {
            LessonMatch.JobDoor => new Vector3(hw-0.3f,2.3f,-4f),
            LessonMatch.JobLight => new Vector3(hw-0.2f,1.62f,-4.72f),
            0 => _jChalk.Position + new Vector3(-0.1f,0.36f,0),
            _ => Layout.TeacherDesk + new Vector3(-0.35f,0.54f,0)
        }) + Vector3.Up * Mathf.Sin(_jClock*3.5f)*0.06f;
        _jMark.Rotation = new Vector3(0,_jClock*2.4f,0);
        if (boss) LaptopView(link,live && m.Mini,dt);
        _jTask.Text = !active || m.Mini ? "" : !boss ? JSeen[target]
            : m.Refill > 0 ? "Wyciągasz kredę…" : m.JobT > 0 ? JDoing[job]
            : m.RollCall && !refill ? "Lista obecności • wyceluj w ucznia i odpytaj [Q]"
            : JTask[target] + (near ? "\n[E] " + JUse[target] : "");
        _jTask.Modulate = near && boss ? new Color("ffe27a") : Colors.White;
        if (_jMark.Visible && near && interact && !_held)
            link.Act(refill ? LessonMatch.ActRefill : LessonMatch.ActUse, (byte)target);
    }
}
