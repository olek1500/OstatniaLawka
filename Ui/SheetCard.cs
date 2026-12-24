using Godot;

namespace OstatniaLawka;

/// Pojedyncza kartka papieru jako tło dla innych kontrolek.
public partial class SheetCard : Control
{
    public Color Tint = UiKit.Paper;
    public float Grid = 24f;
    public float MarginX = -1f;
    public bool Taped = true;

    public SheetCard() => MouseFilter = MouseFilterEnum.Pass;

    public override void _Draw()
    {
        UiKit.Sheet(this, new Rect2(Vector2.Zero, Size), Tint, Grid, MarginX);
        if (Taped) UiKit.Tape(this, new Vector2(Size.X * 0.5f, 1f), 132f, 34f, -0.05f);
    }
}
