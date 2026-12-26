using Godot;

namespace OstatniaLawka;

/// Mini gierka z dziurami, na górnym pasie: klawisze, a obok znaczek za każdą dziurę. Ptaszek = ominięta, krzyżyk = zaliczona.
public partial class HoleMarks : Control
{
    const float Step = 38f, Lead = 226f, Mid = 46f;
    static readonly Color Good = new("8ed08a"), Bad = new("ff7a5c");
    string _marks = "";

    public HoleMarks() => MouseFilter = MouseFilterEnum.Ignore;

    public void Tick(string marks)
    {
        if (marks == _marks) return;
        _marks = marks;
        Visible = marks != "";
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_marks == "") return;
        float x = -0.5f * (Lead + Step * _marks.Length);
        UiKit.KeyCap(this, new Rect2(x, Mid - 23f, 44f, 46f), "A");
        UiKit.KeyCap(this, new Rect2(x + 50f, Mid - 23f, 44f, 46f), "D");
        UiKit.Write(this, UiKit.HandBold, "Dziury", x + 112f, Mid + 10f, 30, UiKit.Paper);
        x += Lead + 0.5f * Step;
        for (int i = 0; i < _marks.Length; i++, x += Step)
        {
            var c = new Vector2(x, Mid);
            if (_marks[i] == 'v') UiKit.Tick(this, c, 11f, Good);
            else if (_marks[i] == 'x') UiKit.Cross(this, c, 11f, Bad);
            else UiKit.PenEllipse(this, c, 9f, 6.5f, new Color(UiKit.Paper, 0.5f), 2f, i);
        }
    }
}
