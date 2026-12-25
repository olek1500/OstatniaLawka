using Godot;
using System;
using S = OstatniaLawka.StudentModel.Ch;
using T = OstatniaLawka.TeacherModel.Ch;

namespace OstatniaLawka;

public partial class OnlineRoom
{
    static readonly Vector3[] Desks =
    {
        new(2.5f, 0, 0.85f), new(0, 0, 2.45f), new(-2.5f, 0, 0.85f),
        new(0, 0, -0.75f), new(2.5f, 0, 2.45f)
    };

    void BuildClass()
    {
        AddChild(_teacher);
        _teacher.Construct(Levels.All[^1].Look);
        _teacher.Settle();
        for (int i = 0; i < _students.Length; i++)
        {
            var model = _students[i] = new StudentModel { Position = Desks[i] };
            AddChild(model);
            model.Build(new StudentLook {
                Skin = Palette.Skin[i % 4], Hair = Palette.Hair[i], Top = Palette.Clothes[i],
                Style = (StudentHair)i, Glasses = i == 4, Cut = (StudentTop)i
            });
            model.ResetPose(i + 1);
            var label = _names[i] = new Label3D {
                Text = i == 4 ? "KAPUŚ • AI" : (i + 1).ToString(),
                Position = Vector3.Up * 1.56f, Font = UiKit.PlainBold, FontSize = 54,
                PixelSize = 0.004f, OutlineSize = 14, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true
            };
            model.AddChild(label);
        }
    }

    void DrawClass(ClassLink link, float dt)
    {
        var m = link.Match;
        G.S.BoardProgress = m.Board / LessonMatch.BoardSeconds;
        G.S.TimeLeft = m.Left;
        _game.Room.Tick(dt);
        var tip = _game.Room.ChalkTip();
        _teacher.Visible = !link.Teacher;
        if (link.Teacher)
        {
            _cam.Position = m.Writing ? new Vector3(0, 1.62f, -2.65f) : new Vector3(0, 1.88f, -4.5f);
            _cam.LookAt(m.Writing ? Layout.BoardCenter : new Vector3(0, 1.05f, 1));
        }
        else
        {
            _cam.Position = Desks[link.Seat] + new Vector3(-0.15f, 1.64f, 1.05f);
            _cam.LookAt(new Vector3(0, 1.25f, -3.4f));
            var t = _teacher;
            t.Position = new Vector3(tip.X - 0.25f, 0f, Layout.TeacherWriteZ);
            t.Rotation = new Vector3(0, m.Writing ? 0 : Mathf.Pi * (1f - m.Turn / 0.32f), 0);
            t.Neutral();
            t.LookAtPoint = m.Writing ? tip : Desks[m.LastCall >= 0 && m.CallTime > 0 ? m.LastCall : link.Seat] + Vector3.Up;
            if (m.Writing) { t.HandR = tip; t.Goal(T.IkR, 1); }
            else if (m.CallTime > 0)
            {
                t.Goal(T.ArmRX, 80); t.Goal(T.PointR, 1);
                t.Goal(T.Glare, m.Correct ? 1 : 0); t.Goal(T.BrowTilt, 16);
            }
            t.Apply(dt);
        }

        for (int i = 0; i < _students.Length; i++)
        {
            var model = _students[i];
            bool ai = i == LessonMatch.Seats;
            var p = ai ? null : m.Class[i];
            model.Visible = ai || p!.Peer != 0;
            if (!model.Visible) continue;
            model.Neutral();
            model.AddPitch = 2 * Mathf.Sin(_time * 2 + i);
            var label = _names[i];
            label.Visible = ai || link.Seat != i;
            label.Modulate = ai ? UiKit.Note : Colors.White;
            if (ai)
            {
                int target = m.ReportTime > 0 ? m.Report : m.Watching;
                if (target >= 0)
                {
                    var v = Desks[target] - Desks[i];
                    model.Put(S.LookYaw, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(-v.X, -v.Z)), -75, 75));
                    model.Put(S.Twist, 30f);
                }
                if (m.ReportTime > 0)
                {
                    model.HandL(new Vector3(-0.32f, 1.38f, -0.17f), Vector3.Zero);
                    model.Put(S.LIndex, 1);
                    model.Face(0.7f, 0.5f);
                }
            }
            else
            {
                int action = p!.Active && (link.Host ? p.Held == p.Task : p.Held != 0) ? p.Held : 0;
                string state = p.Caught ? "Wpadka" : p.Done ? "Gotowe" : action != 0 ? Tasks[action] : p.Evidence > 0 ? "!" : "";
                label.Text = $"{i + 1}  {state}".Trim();
                if (action > 0 || p.Evidence > 0) label.Modulate = UiKit.NotePink;
                if (p.Caught) { model.Put(S.Sink, 0.1f); model.Face(-1f); }
                if (action == 1)
                {
                    model.Phone = true; model.Pen = false; model.Glow = 1;
                    model.HandR(new Vector3(0.11f, 1.04f, -0.32f), new Vector3(-35, 18, 0));
                    model.Put(S.LookPitch, 28);
                }
                if (action == 2) { model.Put(S.Lean, 46); model.Put(S.LookPitch, 56); model.Put(S.Lid, 0); }
                if (action == 3)
                {
                    model.Notebook = StudentModel.Book.Held;
                    model.HandL(new Vector3(-0.15f, 1.03f, -0.32f), new Vector3(-50, 0, 0));
                    model.Put(S.LookYaw, 23);
                }
            }
            model.Animate(dt);
        }
    }
}
