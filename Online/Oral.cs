using Godot;
using System;

namespace OstatniaLawka;

internal sealed partial class LessonMatch
{
    public bool ExamMode, Aula;
    public int Asked = -1;
    public float AnswerTime, AskWait;
    public byte QuestionId, Verdict;

    public void Action(int seat, byte code, byte value)
    {
        if (Over || Stage != Phase.Playing || (uint)seat > Seats) return;
        if (Level==2) { if (code is >=90 and <120) StacksAct(seat,code,value); return; }
        if (Level==Eve) { if (code is >=90 and <120) EveAct(seat,code,value); return; }
        if (Level==3) { if (code is >=90 and <120) FieldAct(seat,code,value); return; }
        if (seat < Seats && !Class[seat].Active) return;
        if (code is >=120 and <=121) { SocialAct(seat,code,value); return; }
        if (Coop && code is >=70 and <80) { CoopAct(seat,code,value); return; }
        if (Course!=0 && code is >=80 and <90) { CoursesAct(seat,code,value); return; }
        if (code is >= 10 and < 30) JobsAct(seat, code, value);
        else if (ExamMode && code is >= 30 and < 50) ExamAct(seat, code, value);
        else if (!ExamMode && code is >= 50 and < 70) ToolsAct(seat, code, value);
        else if (code == 1 && seat == Seats && value < Seats && AskWait <= 0 && !Busy &&
            State is Pose.Stand or Pose.Walk && Class[value].Active && Miss(value, Head, LookDir(Yaw, Pitch)) < 0.6f)
        {
            if (RollCall) FinishJob();
            Asked = value;
            QuestionId = (byte)_rng.Next(256);
            AnswerTime = 7f;
            AskWait = 30f;
            Verdict = 0;
        }
        else if (code == 2 && seat == Asked && Verdict == 0 && value <= 1 && CanSpeak)
            Resolve(value == (QuestionId & 1));
    }

    public bool CanSpeak => Asked >= 0 && (ExamMode || Class[Asked].Lung < 0.02f && !Class[Asked].Has(Inhaling | Coughing));
    public string Question
    {
        get
        {
            int a = 3 + (QuestionId >> 1) % 10, b = 2 + (QuestionId >> 5);
            int good = a * b, bad = good + ((QuestionId & 2) == 0 ? b : -a);
            return $"{a} × {b} = ?     [Z]  {((QuestionId & 1) == 0 ? good : bad)}       [X]  {((QuestionId & 1) == 1 ? good : bad)}";
        }
    }

    void Resolve(bool ok)
    {
        Verdict = (byte)(ok ? 1 : 2);
        AnswerTime = 2.5f;
        if (!ok) Bonus = 5f;
    }

    void OralStep(float dt)
    {
        AskWait = Math.Max(0, AskWait - dt);
        if (Asked < 0) return;
        if (!Class[Asked].Active) { Asked = -1; return; }
        AnswerTime -= dt;
        if (AnswerTime > 0) return;
        if (Verdict == 0) Resolve(false);
        else Asked = -1;
    }
}

public partial class OnlineRoom
{
    Label _oral = null!;
    void OralView(ClassLink link)
    {
        var m = link.Match;
        bool mine = m.Asked == link.Seat;
        _oral.Visible = !m.Over && m.Asked >= 0 && (mine || link.Teacher);
        if (!_oral.Visible) return;
        _oral.Text = m.Verdict switch
        {
            1 => "Dobrze. Możesz siadać.",
            2 => "Do powtórki. Prowadzący pisze szybciej.",
            _ => (mine ? (m.CanSpeak ? "Odpowiedz" : "Najpierw wypuść dym!") : $"Ławka {m.Asked + 1}") +
                 $"   ·   {m.AnswerTime:0.0} s\n{m.Question}"
        };
    }
}
