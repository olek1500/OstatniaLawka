using System;
using System.Collections.Generic;
using Godot;

namespace OstatniaLawka;

/// W co uderzyła rzucona książka.
public enum BookHit { Floor, Shelf, Table, Wall, Student, Boss }

/// Policzony lot książki: gdzie i kiedy uderzy, a potem gdzie spadnie.
public struct BookFlight
{
    public Vector3 Hit, Normal, Rest;
    public BookHit Kind;
    public float Time;
}

/// Rozkład czytelni: meble jako bryły (zasłaniają wzrok i zatrzymują książki) i ścieżki, po których chodzi bibliotekarka.
/// Te same liczby bierze obraz (ReadingRoom), więc mebel stoi dokładnie tam, gdzie się o niego zawadza.
public static class LibraryPlan
{
    public readonly record struct Block(Vector3 Min, Vector3 Max, BookHit Kind, bool Tall);

    // lada na środku, bibliotekarka stoi za nią przodem do sali
    public const float CounterX = 1.0f, CounterY = 1.0f, CounterZ0 = -3.55f, CounterZ1 = -2.95f;
    public static readonly Vector3 Post = new(0f, 0f, -3.98f);
    // regały wolnostojące po prawej: książki z obu stron, między nimi alejki
    public const float ShelfX0 = 1.75f, ShelfX1 = 3.95f, ShelfH = 2.05f, ShelfHalf = 0.23f;
    public static readonly float[] ShelfZ = { -1.75f, 0.1f, 1.95f };
    // regał na całą ścianę za ladą
    public const float WallX0 = -3.6f, WallX1 = 2.7f, WallH = 2.3f, WallZ = -4.68f;
    // regalik przy ławce gracza: stąd bierze się książki
    public static readonly Vector3 Rack = new(-3.44f, 0f, 3.02f);
    public const float RackYaw = 43f, RackH = 0.92f;
    // ksero w rogu za regałem na całą ścianę i szafka z katalogiem w pierwszym rzędzie
    public static readonly Vector3 Copier = new(3.2f, 0f, -4.6f);
    public static readonly Vector3 Catalog = new(Layout.DeskX[0], 0f, Layout.DeskZ[0]);

    public const float Gravity = 9.8f, BookR = 0.07f;
    static Vector3 V(float x, float y, float z) => new(x, y, z);

    public static readonly Block[] Blocks = Make();

    static Block[] Make()
    {
        var b = new List<Block>
        {
            new(V(-CounterX, 0f, CounterZ0), V(CounterX, CounterY, CounterZ1), BookHit.Table, false),
            new(V(WallX0, 0f, -5f), V(WallX1, WallH, WallZ), BookHit.Shelf, true),
            new(V(Copier.X - 0.36f, 0f, Copier.Z - 0.32f), V(Copier.X + 0.36f, 1.05f, Copier.Z + 0.32f), BookHit.Table, false),
            new(V(Catalog.X - 0.6f, 0f, Catalog.Z - 0.24f), V(Catalog.X + 0.6f, 1.02f, Catalog.Z + 0.24f), BookHit.Table, false),
        };
        foreach (float z in ShelfZ) b.Add(new(V(ShelfX0, 0f, z - ShelfHalf), V(ShelfX1, ShelfH, z + ShelfHalf), BookHit.Shelf, true));
        for (int c = 0; c < 2; c++)
            for (int r = c == 0 ? 1 : 0; r < Layout.DeskZ.Length; r++)
            {
                float x = Layout.DeskX[c], z = Layout.DeskZ[r];
                b.Add(new(V(x - 0.65f, 0.66f, z - 0.25f), V(x + 0.65f, Layout.DeskSize.Y, z + 0.25f), BookHit.Table, false));
            }
        return b.ToArray();
    }

    /// Kto siedzi w czytelni: (kolumna, rząd). Prawa kolumna ławek ustąpiła miejsca regałom.
    public static readonly (int Col, int Row)[] Seats = { (0, 1), (0, 2), (1, 1), (1, 2), (1, 3) };

    // ---------- wzrok ----------

    /// Czy między dwoma punktami stoi regał.
    public static bool Hidden(Vector3 a, Vector3 b)
    {
        foreach (var k in Blocks) if (k.Tall && Cuts(a, b, k)) return true;
        return false;
    }

    static bool Cuts(Vector3 a, Vector3 b, in Block k)
    {
        Vector3 d = b - a;
        float t0 = 0f, t1 = 1f;
        for (int i = 0; i < 3; i++)
        {
            if (MathF.Abs(d[i]) < 1e-5f) { if (a[i] < k.Min[i] || a[i] > k.Max[i]) return false; continue; }
            float p = (k.Min[i] - a[i]) / d[i], q = (k.Max[i] - a[i]) / d[i];
            if (p > q) (p, q) = (q, p);
            t0 = MathF.Max(t0, p);
            t1 = MathF.Min(t1, q);
            if (t0 > t1) return false;
        }
        return true;
    }

    // ---------- lot książki ----------

    public static Vector3 At(Vector3 from, Vector3 vel, float t) => from + vel * t + new Vector3(0f, -0.5f * Gravity * t * t, 0f);

    /// Leci po łuku do pierwszej przeszkody. boss to stopy bibliotekarki.
    public static BookFlight Fly(Vector3 from, Vector3 vel, Vector3 boss)
    {
        const float step = 0.01f;
        var f = new BookFlight { Hit = from, Normal = Vector3.Up, Kind = BookHit.Floor };
        for (int i = 1; i < 400; i++)
        {
            float t = i * step;
            var p = At(from, vel, t);
            if (!Touch(p, boss, t, ref f)) continue;
            f.Time = t;
            f.Hit = p;
            break;
        }
        f.Rest = Settle(f, vel);
        return f;
    }

    static bool Touch(Vector3 p, Vector3 boss, float t, ref BookFlight f)
    {
        if (p.Y < 0.03f) { f.Kind = BookHit.Floor; f.Normal = Vector3.Up; return true; }
        Vector3 wall = p.X < -Layout.HalfW + BookR ? Vector3.Right : p.X > Layout.HalfW - BookR ? Vector3.Left
            : p.Z < -Layout.HalfL + BookR ? Vector3.Back : p.Z > Layout.HalfL - BookR ? Vector3.Forward
            : p.Y > Layout.Height - BookR ? Vector3.Down : Vector3.Zero;
        if (wall != Vector3.Zero) { f.Kind = BookHit.Wall; f.Normal = wall; return true; }
        foreach (var k in Blocks)
        {
            Vector3 lo = p - (k.Min - Vector3.One * BookR), hi = k.Max + Vector3.One * BookR - p;
            if (lo.X < 0f || lo.Y < 0f || lo.Z < 0f || hi.X < 0f || hi.Y < 0f || hi.Z < 0f) continue;
            if (t < 0.12f) continue;                          // dopiero wylatuje znad ławki gracza
            f.Kind = k.Kind;
            float m = MathF.Min(MathF.Min(MathF.Min(lo.X, hi.X), MathF.Min(lo.Z, hi.Z)), hi.Y);
            f.Normal = m == hi.Y ? Vector3.Up : m == lo.X ? Vector3.Left : m == hi.X ? Vector3.Right : m == lo.Z ? Vector3.Forward : Vector3.Back;
            return true;
        }
        if (Near(p, boss, 0.24f, 1.62f)) { f.Kind = BookHit.Boss; f.Normal = Away(p, boss); return true; }
        foreach (var (c, r) in Seats)
        {
            var s = V(Layout.DeskX[c], 0f, Layout.DeskZ[r] + Layout.SeatBehindDesk);
            if (!Near(p, s, 0.22f, 1.34f)) continue;
            f.Kind = BookHit.Student;
            f.Normal = Away(p, s);
            return true;
        }
        return false;
    }

    static bool Near(Vector3 p, Vector3 foot, float r, float h)
    {
        float x = p.X - foot.X, z = p.Z - foot.Z;
        return p.Y < h && x * x + z * z < r * r;
    }

    static Vector3 Away(Vector3 p, Vector3 foot)
    {
        var d = new Vector3(p.X - foot.X, 0f, p.Z - foot.Z);
        return d.LengthSquared() > 1e-4f ? d.Normalized() : Vector3.Back;
    }

    /// Po uderzeniu: z blatu i podłogi już się nie rusza, od ściany i regału odbija się i spada.
    static Vector3 Settle(in BookFlight f, Vector3 vel)
    {
        Vector3 run = new(vel.X, 0f, vel.Z);
        Vector3 p = f.Normal.Y > 0.5f ? f.Hit + (f.Kind == BookHit.Floor ? run.LimitLength(0.35f) : run.LimitLength(0.06f)) : f.Hit + f.Normal * 0.26f;
        p.X = Mathf.Clamp(p.X, -3.6f, 3.8f);
        p.Z = Mathf.Clamp(p.Z, -4.5f, 4.7f);
        float top = 0f;
        foreach (var k in Blocks)
        {
            if (p.X < k.Min.X || p.X > k.Max.X || p.Z < k.Min.Z || p.Z > k.Max.Z) continue;
            if (k.Max.Y <= f.Hit.Y + 0.05f) top = MathF.Max(top, k.Max.Y);
            else if (k.Tall || k.Max.Y > 0.9f) p.Z = k.Max.Z + 0.12f;   // wsunęłaby się w mebel: zostaje przed nim
        }
        p.Y = top + 0.018f;
        return p;
    }

    // ---------- ścieżki ----------

    static readonly Vector2[] Node =
    {
        new(Post.X, Post.Z),        // 0 za ladą
        new(-1.5f, -3.98f),         // 1 wyjście zza lady przy oknach
        new(1.45f, -3.98f),         // 2 wyjście zza lady przy regałach
        new(-1.25f, -2.4f),         // 3 początek przejścia między ławkami
        new(1.25f, -2.4f),          // 4 początek korytarza przy regałach
        new(-1.25f, 1.1f),          // 5
        new(-1.25f, 2.95f),         // 6 przy ławce gracza
        new(1.25f, -0.82f),         // 7 wejście w pierwszą alejkę
        new(1.25f, 1.03f),          // 8 wejście w drugą
        new(1.25f, 2.95f),          // 9 wejście w trzecią
        new(3.5f, -0.82f),          // 10 koniec pierwszej alejki
        new(3.5f, 1.03f),           // 11
        new(3.5f, 2.95f),           // 12
        new(1.25f, 4.5f),           // 13 tył sali
        new(3.5f, -2.75f),          // 14 przed drzwiami
        new(-1.25f, 4.5f),          // 15
    };
    static readonly (int A, int B)[] Edge =
    {
        (0, 1), (0, 2), (1, 3), (2, 4), (3, 4), (3, 5), (5, 6), (4, 7), (7, 8), (8, 9), (7, 10), (8, 11), (9, 12), (6, 9), (9, 13), (4, 14), (6, 15),
    };
    static readonly float[,] Dist = new float[Node.Length, Node.Length];
    static readonly int[,] Next = new int[Node.Length, Node.Length];

    static LibraryPlan()
    {
        int n = Node.Length;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) { Dist[i, j] = i == j ? 0f : 1e6f; Next[i, j] = j; }
        foreach (var (a, b) in Edge) Dist[a, b] = Dist[b, a] = Node[a].DistanceTo(Node[b]);
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (Dist[i, k] + Dist[k, j] < Dist[i, j] - 1e-4f) { Dist[i, j] = Dist[i, k] + Dist[k, j]; Next[i, j] = Next[i, k]; }
    }

    static (int Edge, Vector2 At) Snap(Vector3 p)
    {
        var q = new Vector2(p.X, p.Z);
        (int, Vector2) best = (0, Node[0]);
        float d = float.MaxValue;
        for (int i = 0; i < Edge.Length; i++)
        {
            Vector2 a = Node[Edge[i].A], b = Node[Edge[i].B], ab = b - a;
            var c = a + ab * Mathf.Clamp((q - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
            float e = c.DistanceSquaredTo(q);
            if (e >= d) continue;
            d = e;
            best = (i, c);
        }
        return best;
    }

    /// Punkt na ścieżce najbliżej p: tam bibliotekarka staje, żeby coś podnieść albo obejrzeć.
    public static Vector3 Spot(Vector3 p) { var s = Snap(p).At; return new Vector3(s.X, 0f, s.Y); }

    /// Droga od from do to po ścieżkach. Wynik trafia do path, zwraca długość w metrach.
    public static float Route(Vector3 from, Vector3 to, List<Vector3> path)
    {
        path.Clear();
        var (ea, a) = Snap(from);
        var (eb, b) = Snap(to);
        if (ea != eb)
        {
            float best = float.MaxValue;
            int s = 0, e = 0;
            foreach (int i in new[] { Edge[ea].A, Edge[ea].B })
                foreach (int j in new[] { Edge[eb].A, Edge[eb].B })
                {
                    float d = a.DistanceTo(Node[i]) + Dist[i, j] + Node[j].DistanceTo(b);
                    if (d < best) { best = d; s = i; e = j; }
                }
            for (int i = s; ; i = Next[i, e])
            {
                path.Add(new Vector3(Node[i].X, 0f, Node[i].Y));
                if (i == e) break;
            }
        }
        path.Add(new Vector3(b.X, 0f, b.Y));
        float len = 0f;
        var at = from;
        foreach (var p in path) { len += at.DistanceTo(p); at = p; }
        return len;
    }
}
