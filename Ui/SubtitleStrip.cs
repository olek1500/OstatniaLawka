using Godot;

namespace OstatniaLawka;

/// Kwestie prowadzącego i sali na paskach papieru, każda przez 3 sekundy.
public partial class SubtitleStrip : VBoxContainer
{
    const float Hold = 3f, MaxTextWidth = 900f;
    PanelContainer _teacherBox = null!, _studentBox = null!;
    Label _teacherName = null!, _teacherText = null!, _studentName = null!, _studentText = null!;
    float _teacherLeft, _studentLeft;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        AddThemeConstantOverride("separation", 6);
        (_studentBox, _studentName, _studentText) = MakeRow(UiKit.InkSoft, UiKit.PaperWhite);
        (_teacherBox, _teacherName, _teacherText) = MakeRow(UiKit.RedPen, UiKit.Paper);
        _studentName.Text = "Z sali:";
        Clear();
    }

    (PanelContainer, Label, Label) MakeRow(Color nameColor, Color paper)
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        box.AddThemeStyleboxOverride("panel", UiKit.PaperBox(paper, 18f, 6f));
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 10);
        var name = UiKit.Lbl("", 22, nameColor, UiKit.PlainBold);
        name.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var text = UiKit.Lbl("", 22, UiKit.Ink, UiKit.Plain);
        line.AddChild(name);
        line.AddChild(text);
        box.AddChild(line);
        AddChild(box);
        return (box, name, text);
    }

    public void Teacher(string who, string what)
    {
        _teacherName.Text = who + ":";
        SetText(_teacherText, what);
        _teacherLeft = Hold;
        _teacherBox.Visible = true;
    }

    public void Student(string what)
    {
        SetText(_studentText, what);
        _studentLeft = Hold;
        _studentBox.Visible = true;
    }

    static void SetText(Label l, string text)
    {
        bool wide = UiKit.TextWidth(UiKit.Plain, text, 22) > MaxTextWidth;
        l.AutowrapMode = wide ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        l.CustomMinimumSize = new Vector2(wide ? MaxTextWidth : 0f, 0f);
        l.Text = text;
    }

    public void Clear()
    {
        _teacherLeft = _studentLeft = 0f;
        _teacherBox.Visible = _studentBox.Visible = false;
    }

    public void Tick(float dt)
    {
        if (_teacherLeft > 0f && (_teacherLeft -= dt) <= 0f) _teacherBox.Visible = false;
        if (_studentLeft > 0f && (_studentLeft -= dt) <= 0f) _studentBox.Visible = false;
    }
}
