using Godot;

namespace OstatniaLawka;

/// Karteczka przed lekcją: przedmiot, prowadzący, ostrzeżenie i ściąga ze sterowaniem.
/// Bez przycisków: kursor jest już przechwycony, a przejście do gry (czas, Spacja, Enter) prowadzi Game.
public partial class IntroScreen : UiScreen
{
    const float W = 900f, H = 540f;
    SheetCard _card = null!;
    Label _subject = null!, _teacher = null!, _tagline = null!, _skip = null!;
    ControlsSheet _controls = null!;

    public override void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddDim(0.28f).MouseFilter = MouseFilterEnum.Ignore;
        _card = UiKit.Place(new SheetCard { MarginX = 38f }, 0.5f, 0.5f, -W * 0.5f, -H * 0.5f, W, H);
        AddChild(_card);

        _subject = UiKit.Place(UiKit.Lbl("", 42, UiKit.Ink, UiKit.HandBold), 0f, 0f, 60f, 26f, W - 100f, 76f);
        _teacher = UiKit.Place(UiKit.Lbl("", 24, UiKit.InkSoft), 0f, 0f, 62f, 106f, W - 100f, 34f);
        _tagline = UiKit.Place(UiKit.Lbl("", 27, UiKit.RedPen, UiKit.Hand), 0f, 0f, 60f, 146f, W - 100f, 52f);
        _card.AddChild(_subject);
        _card.AddChild(_teacher);
        _card.AddChild(_tagline);
        _controls = UiKit.Place(new ControlsSheet(), 0f, 0f, 62f, 228f, ControlsSheet.W, ControlsSheet.H);
        _skip = UiKit.Place(UiKit.Lbl("Spacja albo Enter, żeby zacząć od razu.", 22, UiKit.InkSoft), 0f, 0f, 62f, 474f, W - 100f, 34f);
        _card.AddChild(_controls);
        _card.AddChild(_skip);
    }

    public void Fill(LevelConfig cfg)
    {
        UiKit.SetFit(_subject, $"{cfg.Index + 1}. {cfg.Subject}", UiKit.HandBold, 42, W - 104f);
        _teacher.Text = $"prowadzi {cfg.Look.Name}";
        UiKit.SetFit(_tagline, cfg.Tagline, UiKit.Hand, 27, W - 104f);

        // kartka rośnie o jeden wiersz tylko wtedy, gdy są dodatkowe klawisze
        _controls.Fill(cfg);
        float extra = _controls.HasExtras ? ControlsSheet.ExtraH : 0f, h = H + extra;
        UiKit.Place(_card, 0.5f, 0.5f, -W * 0.5f, -h * 0.5f, W, h);
        UiKit.Place(_controls, 0f, 0f, 62f, 228f, ControlsSheet.W, ControlsSheet.H + extra);
        UiKit.Place(_skip, 0f, 0f, 62f, 474f + extra, W - 100f, 34f);
        _card.QueueRedraw();
    }

    protected override void OnOpen()
    {
        Fill(G.Level);
        DropIn(Anim(), _card, 5f, 0f);
    }
}
