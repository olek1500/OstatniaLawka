using System;
using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Multiplayer: statyści na pustych ławkach (obie mapy) i wspólny idle dla widowni auli. W grze solo nic z tego nie działa.
public partial class Students
{
    sealed class HallSeat
    {
        public StudentModel M = null!;
        public Vector3 Pos;
        public bool On, Mine;
        public int Seed;
    }

    readonly HallSeat?[] _hallSeats = new HallSeat?[Layout.DeskX.Length * Layout.DeskZ.Length];
    float _hallT;

    /// Losowy wygląd z palety gry. Ten sam generator u wszystkich graczy daje tę samą obsadę.
    public static StudentLook HallLook(Random r)
    {
        var c = Palette.Clothes;
        var h = Palette.Hair;
        var k = Palette.Skin;
        return new StudentLook
        {
            Style = (StudentHair)r.Next(7), Cut = (StudentTop)r.Next(5),
            Skin = k[r.Next(k.Length)], Hair = h[r.Next(h.Length)],
            Top = c[r.Next(c.Length)], Accent = c[r.Next(c.Length)], Trousers = c[r.Next(2) == 0 ? 1 : 6], Bag = c[r.Next(c.Length)],
            Wide = 0.92f + 0.2f * (float)r.NextDouble(), Tall = 0.94f + 0.1f * (float)r.NextDouble(),
            Glasses = r.Next(5) == 0, Beard = r.Next(7) == 0, BagSide = r.Next(2) == 0 ? 1f : -1f,
        };
    }

    /// Spokojny idle siedzącego: notuje, słucha prowadzącego albo odchyla się na oparcie. pos = krzesło w świecie.
    public static void HallIdle(StudentModel m, int seed, float t, Vector3 pos, float dt, bool props = true)
    {
        m.Neutral();
        m.Props = props;
        var d = pos - G.S.TeacherPos;
        float yaw = Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z)), -55f, 55f);
        float ph = t * (0.8f + seed % 5 * 0.07f) + seed * 1.7f;
        float down = 3f + 7f * pos.Y;                           // z galerii patrzy się w dół
        switch ((int)(ph / 7f) % 3)
        {
            case 0:                                             // notuje
                m.Put(Ch.Lean, 13f);
                m.Put(Ch.LookPitch, 26f);
                m.AddR = new Vector3(0.005f * Mathf.Sin(ph * 21f), 0.004f * Mathf.Abs(Mathf.Sin(ph * 10f)), 0.005f * Mathf.Cos(ph * 16f));
                m.Face(-0.05f, 0f, -0.1f, 0.1f, 0.8f);
                break;
            case 1:                                             // słucha
                m.Put(Ch.Lean, 5f);
                m.Put(Ch.Twist, yaw * 0.25f);
                m.Put(Ch.LookYaw, yaw);
                m.Put(Ch.LookPitch, down);
                m.Face(0.15f, 0f, 0.25f);
                break;
            default:                                            // odchylony, rozgląda się
                m.Put(Ch.Lean, -3f);
                m.Put(Ch.LookYaw, yaw * 0.6f + 14f * Mathf.Sin(ph * 0.6f));
                m.Put(Ch.LookPitch, down + 4f);
                m.Put(Ch.Side, 3f * Mathf.Sin(ph * 0.4f));
                m.Face(0f, 0f, 0f, 0f, 0.75f);
                break;
        }
        m.Animate(dt);
    }

    bool HallBusy(Vector3 p)
    {
        foreach (var a in _all)
            if (a.M.Visible && Mathf.Abs(a.Pos.X - p.X) < 0.4f && Mathf.Abs(a.Pos.Z - p.Z) < 0.3f) return true;
        return false;
    }

    /// Po OnlineCast: każda ławka bez gracza i bez statysty dostaje siedzącego studenta.
    internal void HallFill(Vector3[] taken, LessonMatch match)
    {
        foreach (var a in _all)
            if (a.M.Visible) a.M.Position = a.Pos + Vector3.Up * match.FloorY(a.Pos.Z);
        var r = new Random(912);
        _hallT = 0f;
        for (int c = 0, n = 0; c < Layout.DeskX.Length; c++)
            for (int k = 0; k < Layout.DeskZ.Length; k++, n++)
            {
                var pos = new Vector3(Layout.DeskX[c], 0f, Layout.DeskZ[k] + Layout.SeatBehindDesk);
                var look = HallLook(r);                         // zawsze losowane, żeby obsada nie zależała od zajętych miejsc
                bool free = !HallBusy(pos);
                foreach (var t in taken) if (Mathf.Abs(t.X - pos.X) < 0.4f && Mathf.Abs(t.Z - pos.Z) < 0.3f) free = false;
                var s = _hallSeats[n];
                if (s == null)
                {
                    if (!free) continue;
                    s = _hallSeats[n] = new HallSeat { M = new StudentModel { Name = $"Dosiadka_{c}_{k}", Position = pos }, Pos = pos, Seed = 60 + n * 5,
                        Mine = c == Layout.PlayerCol && k == Layout.PlayerRow };
                    AddChild(s.M);
                    s.M.Build(look);
                }
                s.M.Position = pos + Vector3.Up * match.FloorY(pos.Z);
                s.On = s.M.Visible = free;
                if (free) s.M.ResetPose(s.Seed);
            }
    }

    /// Co klatkę rundy. Gdy na miejsce dosiada się ktoś z obsady (np. spóźniony), dosiadka znika, więc nikt się nie nakłada.
    public void HallTick(float dt)
    {
        _hallT += dt;
        foreach (var s in _hallSeats)
        {
            if (s == null || !s.On) continue;
            bool show = !HallBusy(s.Pos);
            s.M.Visible = show;
            if (show) HallIdle(s.M, s.Seed, _hallT, s.Pos, dt, !s.Mine);
        }
    }

    public void HallOff()
    {
        foreach (var a in _all) a.M.Position = a.Pos;
        foreach (var s in _hallSeats)
            if (s != null) s.On = s.M.Visible = false;
    }
}
