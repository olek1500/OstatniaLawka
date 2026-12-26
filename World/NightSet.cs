using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Plan jednej sceny z zakończeń z Guferem: impreza, wytrzeźwiałka, tęczowa kraina. Buduje się dopiero przy pierwszym wejściu, po ciemku, więc nie wydłuża startu gry.
/// Kadry i kwestie prowadzi Finale. Zegar chodzi też bez obrazu, żeby testy szły tym samym tempem.
public abstract partial class NightSet : Node3D, IModule
{
    /// Ktoś na planie: model, miejsce i to, jak długo jeszcze mówi.
    protected sealed class Actor
    {
        public StudentModel M = null!;
        public Vector3 At;
        public float Yaw, Talk, Off;               // Off: przesunięcie zegara, żeby nikt nie ruszał się równo z sąsiadem
        public bool Speaks => Talk > 0f;

        public void Put(Vector3 at, float yawDeg)
        {
            At = at;
            Yaw = Mathf.DegToRad(yawDeg);
            Place();
        }

        public void Place() => M.Transform = new Transform3D(new Basis(Vector3.Up, Yaw), At);
        public Vector3 Head => M.Transform * M.HeadCenter;
    }

    protected Actor[] Cast = Array.Empty<Actor>();
    protected bool Built, On;
    protected float T, Clock;                      // od początku ujęcia i od wejścia na plan
    protected Godot.Environment? Sky;
    readonly float[] _talk = new float[8];

    protected static Vector3 V(float x, float y, float z) => new(x, y, z);
    protected static Basis Rot(Vector3 axis, float deg) => new(axis, Mathf.DegToRad(deg));
    protected static float Ease(float k) { k = Mathf.Clamp(k, 0f, 1f); return k * k * (3f - 2f * k); }

    protected abstract Vector3 Home { get; }
    protected abstract void Raise();
    protected abstract void Pose(float dt);
    protected virtual void Clear() { }

    public Godot.Environment? Env => Sky;
    public bool Staged => On;

    public void Build()
    {
        Position = Home;
        Visible = false;
    }

    public void ResetForLevel(LevelConfig cfg) => Stage(false);

    public virtual void Stage(bool on)
    {
        if (on == On) return;
        On = on;
        Visible = on;
        T = Clock = 0f;
        Array.Clear(_talk);
        if (!on || DisplayServer.GetName() == "headless") return;
        if (!Built) { Raise(); Built = true; }
        Clear();
    }

    /// Nowe ujęcie: wszyscy od razu stoją w swojej pozie, bez dolatywania z poprzedniej.
    protected void Snap()
    {
        T = 0f;
        if (!Built) return;
        for (int i = 0; i < Cast.Length; i++) Cast[i].M.ResetPose(31 + 7 * i);
        for (int n = 0; n < 24; n++) { Pose(0.05f); foreach (var a in Cast) if (a.M.Visible) a.M.Animate(0.05f); }
        T = 0f;
    }

    /// Mówi who przez tyle sekund: ruszają się usta.
    public void Talk(int who, float seconds)
    {
        if (On && who >= 0 && who < _talk.Length) _talk[who] = seconds;
    }

    public void Tick(float dt)
    {
        if (!On) return;
        if (G.S.Phase != GamePhase.Ending) { Stage(false); return; }
        T += dt;
        Clock += dt;
        for (int i = 0; i < _talk.Length; i++) _talk[i] = Mathf.Max(0f, _talk[i] - dt);
        if (!Built || dt <= 0f) return;
        for (int i = 0; i < Cast.Length; i++) Cast[i].Talk = _talk[i];
        Pose(dt);
        foreach (var a in Cast) if (a.M.Visible) a.M.Animate(dt);
    }

    // ================= klocki =================

    /// Ta sama czwórka co w knajpie i Gufer pod numerem 4.
    protected void Friends()
    {
        var looks = PubRoom.Looks();
        Cast = new Actor[looks.Length + 1];
        for (int i = 0; i < looks.Length; i++)
        {
            var m = new StudentModel { Name = $"Znajomy_{i}" };
            AddChild(m);
            m.Build(looks[i]);
            PubRoom.Lining(m, looks[i]);
            NightProps.Bare(m);
            Cast[i] = new Actor { M = m, Off = i * 1.37f };
        }
        Cast[^1] = new Actor { M = NightProps.Gufer(this), Off = 5.1f };
    }

    /// Patrzy w punkt planu.
    protected static void Gaze(Actor a, Vector3 at)
    {
        var d = a.M.Transform.AffineInverse() * at - a.M.HeadCenter;
        a.M.Put(Ch.LookYaw, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), -80f, 80f));
        a.M.Put(Ch.LookPitch, Mathf.Clamp(-Mathf.RadToDeg(Mathf.Atan2(d.Y, Mathf.Sqrt(d.X * d.X + d.Z * d.Z))), -60f, 75f));
    }

    protected OmniLight3D Omni(string name, Vector3 at, float range, float energy, string color)
    {
        var l = new OmniLight3D
        {
            Name = name, Position = at, OmniRange = range, OmniAttenuation = 0.9f, LightEnergy = energy, LightColor = new Color(color), LightSpecular = 0.2f, LightVolumetricFogEnergy = 0f, ShadowEnabled = false,
        };
        AddChild(l);
        return l;
    }

    /// Wnętrze bez nieba: samo światło otoczenia i lekka poświata.
    protected static Godot.Environment Indoors(string ambient, float energy, float glow = 0.6f) => new()
    {
        BackgroundMode = Godot.Environment.BGMode.Color,
        BackgroundColor = new Color("08070c"),
        AmbientLightSource = Godot.Environment.AmbientSource.Color,
        AmbientLightColor = new Color(ambient),
        AmbientLightEnergy = energy,
        TonemapMode = Godot.Environment.ToneMapper.Filmic,
        TonemapWhite = 2.2f,
        SsaoEnabled = true,
        SsaoRadius = 0.6f,
        SsaoIntensity = 1.4f,
        GlowEnabled = true,
        GlowIntensity = glow,
        GlowBloom = 0.03f,
        GlowHdrThreshold = 1.1f,
        GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
    };
}
