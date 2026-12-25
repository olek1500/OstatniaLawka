using System;
using Godot;

namespace OstatniaLawka;

/// Papierowe kulki: lot ze smużką śliny, rozprysk i to, co zostaje na ścianie. Tworzy i tickuje PlayerRig.
/// Cel jest znany już przy strzale, tutaj tylko mija czas lotu i wołane jest Landed.
public partial class PelletFx : Node3D
{
    public const float Speed = 22f;
    const float Sag = 5f;                    // przyspieszenie łuku lotu, m/s^2
    const float StickTime = 6f, LieTime = 4f;
    const float TailLen = 0.42f, DropStep = 0.3f;
    const float DeskTop = 0.74f, DeskThick = 0.036f;
    const int MaxFlights = 4, MaxBlobs = 10, MaxBits = 48;

    /// Kulka doleciała: (w co, numer studenta albo -1, gdzie).
    public Action<PelletTarget, int, Vector3>? Landed;

    enum Rest { Free, Stuck, Falling, Lying }

    struct Flight
    {
        public bool On;
        public Vector3 From, To, Normal;
        public float T, Time, Size, Drip;
        public PelletTarget Kind;
        public int Who;
    }

    struct Blob
    {
        public Rest State;
        public Vector3 Pos, Vel, Normal;
        public float T, Size;
    }

    struct Bit
    {
        public Vector3 Pos, Vel;
        public float Age, Life, Size, Spin;
    }

    /// Pula drobinek rysowana jednym MultiMeshem.
    sealed class Bits
    {
        public readonly Bit[] All = new Bit[MaxBits];
        public int Count;
        public MultiMesh Mesh = null!;
        public bool Paper;                   // skrawek papieru (płaski, wiruje) albo kropla
    }

    readonly Flight[] _flights = new Flight[MaxFlights];
    readonly Node3D[] _balls = new Node3D[MaxFlights], _tails = new Node3D[MaxFlights];
    readonly Blob[] _blobs = new Blob[MaxBlobs];
    readonly Node3D[] _blobNodes = new Node3D[MaxBlobs], _drips = new Node3D[MaxBlobs];
    readonly Bits _paper = new() { Paper = true }, _wet = new();
    readonly Random _vis = new(23);          // tylko obraz, nie rusza losowości rozgrywki

    // =====================================================================
    public void Build()
    {
        var paper = MeshKit.Mat(Palette.Paper);
        var spit = MeshKit.NewMat(new Color(0.84f, 0.94f, 0.97f, 0.5f), 0.08f);
        var ball = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 9, Rings = 5 };   // kanciasta, bo żuta
        var drop = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 12, Rings = 6 };

        for (int i = 0; i < MaxFlights; i++)
        {
            _balls[i] = Piece(ball, paper, $"Kulka{i}");
            _tails[i] = Piece(drop, spit, $"Smuzka{i}");
        }
        for (int i = 0; i < MaxBlobs; i++)
        {
            _blobNodes[i] = Piece(ball, paper, $"Przyklejona{i}");
            _drips[i] = Piece(drop, spit, $"Sciek{i}");
        }
        MakeBits(_paper, new BoxMesh { Size = Vector3.One }, paper, "Skrawki");
        MakeBits(_wet, drop, spit, "Krople");
    }

    Node3D Piece(Mesh mesh, Material mat, string name)
    {
        var m = MeshKit.Add(this, mesh, mat, Vector3.Zero, null, name);
        m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        m.Visible = false;
        return m;
    }

    void MakeBits(Bits b, Mesh mesh, Material mat, string name)
    {
        b.Mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
        b.Mesh.InstanceCount = MaxBits;
        b.Mesh.VisibleInstanceCount = 0;
        AddChild(new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = b.Mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-Layout.HalfW - 0.5f, -0.2f, -Layout.HalfL - 0.5f),
                                  new Vector3(2f * Layout.HalfW + 1f, Layout.Height + 0.4f, 2f * Layout.HalfL + 1f)),
        });
    }

    /// Sprząta wszystko. Kulka w locie przepada bez trafienia.
    public void Clear()
    {
        for (int i = 0; i < MaxFlights; i++) { _flights[i] = default; _balls[i].Visible = _tails[i].Visible = false; }
        for (int i = 0; i < MaxBlobs; i++) { _blobs[i] = default; _blobNodes[i].Visible = _drips[i].Visible = false; }
        _paper.Count = _wet.Count = 0;
        _paper.Mesh.VisibleInstanceCount = _wet.Mesh.VisibleInstanceCount = 0;
    }

    /// Wystrzeliwuje kulkę w wyliczony wcześniej punkt. normal = kierunek od trafionej powierzchni.
    public void Shoot(Vector3 from, Vector3 to, Vector3 normal, PelletTarget kind, int who)
    {
        int slot = 0;
        for (int i = 0; i < MaxFlights; i++) if (!_flights[i].On) { slot = i; break; }
        if (_flights[slot].On) Land(slot);
        float dist = (to - from).Length();
        _flights[slot] = new Flight
        {
            On = true, From = from, To = to, Normal = normal, Kind = kind, Who = who,
            Time = Mathf.Max(0.03f, dist / Speed),
            Size = Mathf.Clamp(dist * 0.0062f, 0.026f, 0.055f),   // im dalej, tym większa, żeby było ją widać
        };
        for (int k = 0; k < 5; k++) AddBit(_wet, from, (to - from).Normalized() * R(0.6f, 2.2f) + Jitter(0.5f), R(0.2f, 0.4f), R(0.003f, 0.006f));
    }

    public void Tick(float dt)
    {
        for (int i = 0; i < MaxFlights; i++) if (_flights[i].On) Fly(i, dt);
        for (int i = 0; i < MaxBlobs; i++) if (_blobs[i].State != Rest.Free) Settle(i, dt);
        Run(_paper, dt);
        Run(_wet, dt);
    }

    // ===================== lot =====================

    static Vector3 Path(in Flight f, float t)
    {
        float u = t / f.Time;
        return f.From.Lerp(f.To, u) + Vector3.Up * (0.5f * Sag * t * (f.Time - t));   // łuk trafia dokładnie w cel
    }

    void Fly(int i, float dt)
    {
        ref var f = ref _flights[i];
        f.T += dt;
        if (f.T >= f.Time) { Land(i); return; }

        var p = Path(f, f.T);
        float gone = f.T * Speed;
        float size = Mathf.Lerp(0.013f, f.Size, Mathf.Min(1f, gone / 2.5f));
        var spin = new Basis(Vector3.Right, f.T * 41f) * new Basis(Vector3.Up, f.T * 23f);
        _balls[i].Transform = new Transform3D(spin.Scaled(new Vector3(size, size * 0.86f, size)), p);
        _balls[i].Visible = true;

        // Smużka: rozciągnięta, falująca nitka za kulką.
        var back = Path(f, Mathf.Max(0f, f.T - TailLen / Speed));
        _tails[i].Visible = (p - back).LengthSquared() > 1e-4f;
        if (_tails[i].Visible) _tails[i].Transform = Between(p, back + Vector3.Up * (0.008f * Mathf.Sin(f.T * 90f)), size * 0.45f);

        f.Drip += dt * Speed;
        if (f.Drip < DropStep) return;
        f.Drip = 0f;
        AddBit(_wet, p, (f.To - f.From).Normalized() * R(0.5f, 2.5f) + Jitter(0.3f), R(0.25f, 0.5f), size * R(0.2f, 0.4f));
    }

    void Land(int i)
    {
        var f = _flights[i];
        _flights[i].On = false;
        _balls[i].Visible = _tails[i].Visible = false;

        bool person = f.Kind != PelletTarget.Wall;
        for (int k = 0; k < 9; k++) AddBit(_paper, f.To + f.Normal * 0.01f, f.Normal * R(0.4f, 1.6f) + Vector3.Up * R(0f, 0.9f) + Jitter(0.8f), R(0.5f, 0.9f), f.Size * R(0.25f, 0.55f));
        for (int k = 0; k < 6; k++) AddBit(_wet, f.To + f.Normal * 0.01f, f.Normal * R(0.3f, 1.4f) + Jitter(0.9f), R(0.25f, 0.45f), f.Size * R(0.15f, 0.35f));

        int slot = 0;
        for (int k = 1; k < MaxBlobs; k++)
        {
            if (_blobs[slot].State == Rest.Free) break;
            if (_blobs[k].State == Rest.Free || _blobs[k].T > _blobs[slot].T) slot = k;           // wolne miejsce albo najstarsza
        }
        _blobs[slot] = new Blob
        {
            State = person ? Rest.Falling : f.Normal.Y > 0.5f ? Rest.Lying : Rest.Stuck,
            Pos = f.To + f.Normal * (f.Size * 0.2f),
            Vel = person ? f.Normal * 0.7f + Vector3.Up * 1.3f + Jitter(0.3f) : Vector3.Zero,
            Normal = f.Normal, Size = f.Size,
        };
        Settle(slot, 0f);
        Landed?.Invoke(f.Kind, f.Who, f.To);
    }

    // ===================== po trafieniu =====================

    void Settle(int i, float dt)
    {
        ref var b = ref _blobs[i];
        b.T += dt;
        float shrink = 1f, squash = 0.6f;
        bool drip = false;
        switch (b.State)
        {
            case Rest.Stuck:
            {
                squash = 0.5f + 0.3f * Mathf.Exp(-12f * b.T) * Mathf.Cos(40f * b.T);               // plask i drżenie
                drip = true;
                if (b.T > StickTime - 1f) b.Pos.Y -= 0.02f * dt;                                   // zaczyna zjeżdżać
                if (b.T >= StickTime) { b.State = Rest.Falling; b.T = 0f; b.Vel = b.Normal * 0.2f; }
                break;
            }
            case Rest.Falling:
            {
                squash = 0.86f;
                b.Vel.Y -= 9.8f * dt;
                float floor = FloorUnder(b.Pos) + b.Size * 0.4f;
                b.Pos += b.Vel * dt;
                if (b.Pos.Y <= floor && b.Vel.Y < 0f)
                {
                    b.Pos.Y = floor;
                    b.Vel = new Vector3(b.Vel.X * 0.4f, -b.Vel.Y * 0.35f, b.Vel.Z * 0.4f);
                    if (b.Vel.Y < 0.35f) { b.State = Rest.Lying; b.T = 0f; b.Normal = Vector3.Up; }
                }
                break;
            }
            default:
                shrink = Mathf.Clamp((LieTime - b.T) / 0.3f, 0f, 1f);
                if (b.T >= LieTime) b.State = Rest.Free;
                break;
        }

        bool on = b.State != Rest.Free;
        _blobNodes[i].Visible = on;
        _drips[i].Visible = on && drip;
        if (!on) return;
        float s = Mathf.Max(0.001f, b.Size * shrink);
        _blobNodes[i].Transform = new Transform3D(Upright(b.Normal, s, s * squash), b.Pos);
        if (!drip) return;
        // Ściek: rośnie w dół od przyklejonej kulki, z sufitu zwisa krócej.
        float len = b.Size * (0.6f + (b.Normal.Y < -0.5f ? 1.2f : 3.2f) * (1f - Mathf.Exp(-0.7f * b.T)));
        var top = b.Pos + b.Normal * (b.Size * 0.05f);
        _drips[i].Transform = Between(top, top + Vector3.Down * len, b.Size * 0.3f);
    }

    static float FloorUnder(Vector3 p)
    {
        if (p.Y < DeskTop) return 0f;
        foreach (float x in Layout.DeskX)
            foreach (float z in Layout.DeskZ)
                if (Mathf.Abs(p.X - x) < Layout.DeskSize.X * 0.5f && Mathf.Abs(p.Z - z) < Layout.DeskSize.Z * 0.5f) return DeskTop;
        return 0f;
    }

    void AddBit(Bits b, Vector3 pos, Vector3 vel, float life, float size)
    {
        if (b.Count >= MaxBits) return;
        b.All[b.Count++] = new Bit { Pos = pos, Vel = vel, Life = life, Size = size, Spin = R(-14f, 14f) };
    }

    static void Run(Bits b, float dt)
    {
        if (b.Count == 0) return;
        float drag = Mathf.Exp((b.Paper ? -2.2f : -0.8f) * dt);
        for (int i = b.Count - 1; i >= 0; i--)
        {
            ref var p = ref b.All[i];
            p.Age += dt;
            if (p.Age >= p.Life) { b.All[i] = b.All[--b.Count]; continue; }
            p.Vel *= drag;
            p.Vel.Y -= (b.Paper ? 5f : 9.8f) * dt;
            p.Pos += p.Vel * dt;
            if (p.Pos.Y < 0.004f) { p.Pos.Y = 0.004f; p.Vel = Vector3.Zero; }
        }
        for (int i = 0; i < b.Count; i++)
        {
            ref var p = ref b.All[i];
            float s = Mathf.Max(0.0005f, p.Size * Mathf.Min(1f, (p.Life - p.Age) / 0.15f));
            Basis basis;
            if (b.Paper)
            {
                float a = p.Spin * p.Age;
                basis = (new Basis(Vector3.Right, a) * new Basis(Vector3.Up, a * 0.7f + p.Spin)).Scaled(Vector3.One * s) * Basis.FromScale(new Vector3(1f, 0.12f, 0.7f));
            }
            else basis = Basis.FromScale(Vector3.One * s);
            b.Mesh.SetInstanceTransform(i, new Transform3D(basis, p.Pos));
        }
        b.Mesh.VisibleInstanceCount = b.Count;
    }

    // ===================== geometria sali =====================

    /// Pierwsza przeszkoda z Layout: ściany, sufit, podłoga, tablica, szyby i blaty. Zwraca odległość; dir jednostkowy.
    public static float HitRoom(Vector3 from, Vector3 dir, out Vector3 point, out Vector3 normal)
    {
        float best = 30f;
        var n = -dir;
        Side(from.X, dir.X, dir.X > 0f ? Layout.HalfW : -Layout.HalfW, dir.X > 0f ? Vector3.Left : Vector3.Right, ref best, ref n);
        Side(from.Y, dir.Y, dir.Y > 0f ? Layout.Height : 0f, dir.Y > 0f ? Vector3.Down : Vector3.Up, ref best, ref n);
        Side(from.Z, dir.Z, dir.Z > 0f ? Layout.HalfL : -Layout.HalfL, dir.Z > 0f ? Vector3.Forward : Vector3.Back, ref best, ref n);

        if (dir.Z < -1e-4f)
        {
            // Tablica z ramą wystaje przed ścianę.
            float t = (Layout.BoardCenter.Z + 0.005f - from.Z) / dir.Z;
            var p = from + dir * t;
            if (t > 0f && t < best && Mathf.Abs(p.X - Layout.BoardCenter.X) < Layout.BoardSize.X * 0.5f + 0.07f
                && Mathf.Abs(p.Y - Layout.BoardCenter.Y) < Layout.BoardSize.Y * 0.5f + 0.07f) { best = t; n = Vector3.Back; }
        }
        if (dir.X < -1e-4f && n == Vector3.Right)
        {
            // Szyba jest cofnięta względem ściany.
            float t = (-Layout.HalfW - 0.075f - from.X) / dir.X;
            var p = from + dir * t;
            if (p.Y > Layout.WindowSillY && p.Y < Layout.WindowTopY)
                for (int i = 0; i < Layout.WindowZ.Length; i++)
                    if (Mathf.Abs(p.Z - Layout.WindowZ[i]) < (i == Layout.WindowZ.Length - 1 ? 0.65f : 0.85f)) best = t;
        }

        var half = new Vector3(Layout.DeskSize.X * 0.5f, DeskThick * 0.5f, Layout.DeskSize.Z * 0.5f);
        foreach (float x in Layout.DeskX)
            foreach (float z in Layout.DeskZ)
                Slab(from, dir, new Vector3(x, DeskTop - half.Y, z), half, ref best, ref n);
        Slab(from, dir, Layout.TeacherDesk + Vector3.Down * half.Y, new Vector3(0.75f, half.Y, 0.35f), ref best, ref n);

        point = from + dir * best;
        normal = n;
        return best;
    }

    static void Side(float p, float d, float wall, Vector3 wallNormal, ref float best, ref Vector3 n)
    {
        if (Mathf.Abs(d) < 1e-5f) return;
        float t = (wall - p) / d;
        if (t > 0f && t < best) { best = t; n = wallNormal; }
    }

    static void Slab(Vector3 from, Vector3 dir, Vector3 center, Vector3 half, ref float best, ref Vector3 n)
    {
        float near = 0f, far = best;
        int axis = -1;
        for (int a = 0; a < 3; a++)
        {
            float p = from[a] - center[a], d = dir[a];
            if (Mathf.Abs(d) < 1e-6f)
            {
                if (Mathf.Abs(p) > half[a]) return;
                continue;
            }
            float t0 = (-half[a] - p) / d, t1 = (half[a] - p) / d;
            if (t0 > t1) (t0, t1) = (t1, t0);
            if (t0 > near) { near = t0; axis = a; }
            far = Mathf.Min(far, t1);
            if (near > far) return;
        }
        if (axis < 0) return;
        best = near;
        float s = dir[axis] > 0f ? -1f : 1f;
        n = axis == 0 ? new Vector3(s, 0f, 0f) : axis == 1 ? new Vector3(0f, s, 0f) : new Vector3(0f, 0f, s);
    }

    // ===================== matematyka =====================

    float R(float a, float b) => a + (float)_vis.NextDouble() * (b - a);
    Vector3 Jitter(float k) => new(R(-k, k), R(-k, k), R(-k, k));

    /// Kula o średnicy 1 spłaszczona wzdłuż normalnej.
    static Basis Upright(Vector3 normal, float width, float height)
    {
        var y = normal.Normalized();
        var x = y.Cross(Mathf.Abs(y.Z) > 0.95f ? Vector3.Right : Vector3.Back).Normalized();
        return new Basis(x * width, y * height, x.Cross(y) * width);
    }

    /// Kula o średnicy 1 rozciągnięta między punktami.
    static Transform3D Between(Vector3 a, Vector3 b, float width)
    {
        var d = b - a;
        float len = Mathf.Max(d.Length(), 0.001f);
        return new Transform3D(Upright(d / len, width, len), (a + b) * 0.5f);
    }
}
