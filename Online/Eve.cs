using Godot;

namespace OstatniaLawka;

// Wigilia klasowa online. Szkielet: treść dopisuje moduł wigilii.
internal sealed partial class LessonMatch
{
    void EveStart() { }
    void EveStep(float dt) { if (Left <= 0f) Finish(Ending.Bell, false); }
    public void EveAct(int seat, byte code, byte value) { }
    public void EveFeed(int seat, ClassPad pad) { }
    public void EvePack(byte[] b, int at) { }
    public void EveRead(byte[] b, int at) { }
    public string EveResult() => "";
}

public partial class OnlineRoom
{
    void EveBegin(ClassLink link) { }
    void EveView(ClassLink link, float dt) { }
    void EveClear() { }
    ClassPad EvePad() => default;
    bool EveInput(InputEvent e) => false;
    Vector3 EveVoice(int seat) => Layout.PlayerEye;
}
