using Godot;

namespace OstatniaLawka;

/// Kwestie prowadzącego i sali na paskach papieru, każda przez 3 sekundy. Komunikat z radiowęzła wisi dłużej, bo jest dłuższy.
public partial class SubtitleStrip : VBoxContainer
{
    public const float Hold = 3f;
    const float MaxTextWidth = 900f, SideTextWidth = 330f;
    PanelContainer _teacherBox = null!, _studentBox = null!, _radioBox = null!;
    Label _teacherName = null!, _teacherText = null!, _studentName = null!, _studentText = null!, _radioName = null!, _radioText = null!;
    float _teacherLeft, _studentLeft, _radioLeft;
    bool _column;

    /// Wąska kolumna przy lewej krawędzi, rosnąca w dół (egzamin z telefonem w ręce), zamiast pasków na środku, rosnących w górę.
    public bool Column
    {
        get => _column;
        set
        {
            if (value == _column) return;
            _column = value;
            GrowHorizontal = value ? GrowDirection.End : GrowDirection.Both;
            GrowVertical = value ? GrowDirection.End : GrowDirection.Begin;
            foreach (var box in new[] { _radioBox, _studentBox, _teacherBox }) box.SizeFlagsHorizontal = value ? SizeFlags.ShrinkBegin : SizeFlags.ShrinkCenter;
            foreach (var l in new[] { _radioText, _studentText, _teacherText }) SetText(l, l.Text);
        }
    }

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        AddThemeConstantOverride("separation", 6);
        (_radioBox, _radioName, _radioText) = MakeRow(UiKit.StampInk, UiKit.Note);
        (_studentBox, _studentName, _studentText) = MakeRow(UiKit.InkSoft, UiKit.PaperWhite);
        (_teacherBox, _teacherName, _teacherText) = MakeRow(UiKit.RedPen, UiKit.Paper);
        _radioName.Text = "Radiowęzeł:";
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

    public void Teacher(string who, string what, float hold = Hold)
    {
        _teacherName.Text = who + ":";
        SetText(_teacherText, what);
        _teacherLeft = hold;
        _teacherBox.Visible = true;
    }

    public void Student(string what, float hold = Hold, string? who = null)
    {
        _studentName.Text = who ?? (G.B.On ? "Z boiska:" : "Z sali:");
        SetText(_studentText, what);
        _studentLeft = hold;
        _studentBox.Visible = true;
    }

    public void Radio(string what, float hold)
    {
        SetText(_radioText, what);
        _radioLeft = hold;
        _radioBox.Visible = true;
    }

    /// Zdejmuje kwestię prowadzącego, jeśli to dokładnie ten tekst (pytanie ma już własną kartę).
    public void DropTeacher(string what)
    {
        if (_teacherLeft <= 0f || _teacherText.Text != what) return;
        _teacherLeft = 0f;
        _teacherBox.Visible = false;
    }

    void SetText(Label l, string text)
    {
        float max = _column ? SideTextWidth : MaxTextWidth;
        bool wide = UiKit.TextWidth(UiKit.Plain, text, 22) > max;
        l.AutowrapMode = wide ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        l.CustomMinimumSize = new Vector2(wide ? max : 0f, 0f);
        l.Text = text;
    }

    public void Clear()
    {
        _teacherLeft = _studentLeft = _radioLeft = 0f;
        _teacherBox.Visible = _studentBox.Visible = _radioBox.Visible = false;
    }

    public void Tick(float dt)
    {
        if (_teacherLeft > 0f && (_teacherLeft -= dt) <= 0f) _teacherBox.Visible = false;
        if (_radioLeft > 0f && (_radioLeft -= dt) <= 0f) _radioBox.Visible = false;
        if (_studentLeft > 0f && (_studentLeft -= dt) <= 0f) _studentBox.Visible = false;
    }
}
