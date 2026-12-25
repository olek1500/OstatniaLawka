using Godot;

namespace OstatniaLawka;

/// Ściąga ze sterowaniem: narysowane klawisze i myszka z podpisami. Czwarty wiersz tylko dla tego, co gracz ma i co go spotka.
public partial class ControlsSheet : Control
{
    public const float W = 800f, H = 222f, ExtraH = 70f;
    const float Row = 76f, ColB = 462f;
    bool _tube, _pouch, _answer;

    public bool HasExtras => _tube || _pouch || _answer;

    public ControlsSheet() => MouseFilter = MouseFilterEnum.Ignore;

    public void Fill(LevelConfig cfg)
    {
        _tube = Inventory.Has(ItemId.Tube) > 0;
        _pouch = Inventory.Has(ItemId.Pouches) > 0;
        _answer = cfg.Index >= 1;
        QueueRedraw();
    }

    public override void _Draw()
    {
        MouseRow(0f, 0, "LPM", "Spacja", 92f, "wdech");
        MouseRow(Row, 1, "PPM", "E", 44f, "wydech");
        UiKit.KeyCap(this, new Rect2(0f, Row * 2f + 10f, 62f, 46f), "Ctrl");
        Or(68f, Row * 2f + 40f);
        UiKit.KeyCap(this, new Rect2(108f, Row * 2f + 10f, 44f, 46f), "S");
        Caption(216f, Row * 2f, 230f, "pod ławkę");

        KeyRow(0f, "F", 44f, "machaj zeszytem");
        KeyRow(Row, "Q", 44f, "okno");
        KeyRow(Row * 2f, "Esc", 62f, "pauza");
        UiKit.Pen(this, new Vector2(ColB - 26f, 6f), new Vector2(ColB - 26f, H - 14f), UiKit.InkFaint, 2f, 7);
        if (HasExtras) DrawExtras();
    }

    void DrawExtras()
    {
        const float y = Row * 3f;
        UiKit.Pen(this, new Vector2(0f, y - 1f), new Vector2(W - 20f, y - 1f), UiKit.InkFaint, 2f, 11);
        float x = 0f;
        if (_tube) x = Extra(x, y, "1", "", "spluwka");
        if (_pouch) x = Extra(x, y, "2", "", "saszetka");
        if (_answer) Extra(x, y, "A", "D", "odpowiedź");
    }

    /// Klawisz (albo para) z podpisem; zwraca x następnego.
    float Extra(float x, float y, string key, string other, string action)
    {
        UiKit.KeyCap(this, new Rect2(x, y + 12f, 44f, 46f), key);
        x += 52f;
        if (other.Length > 0)
        {
            Or(x, y + 42f);
            UiKit.KeyCap(this, new Rect2(x + 40f, y + 12f, 44f, 46f), other);
            x += 92f;
        }
        Caption(x + 4f, y + 2f, 160f, action);
        return x + 4f + Mathf.Min(UiKit.TextWidth(UiKit.Hand, action, 25), 160f) + 36f;
    }

    void MouseRow(float y, int button, string name, string key, float keyWidth, string action)
    {
        UiKit.MouseCap(this, new Rect2(2f, y + 4f, 40f, 58f), button);
        UiKit.Write(this, UiKit.PlainBold, name, 48f, y + 40f, 20, UiKit.Ink);
        UiKit.KeyCap(this, new Rect2(108f, y + 10f, keyWidth, 46f), key);
        Caption(216f, y, 212f, action);
    }

    void KeyRow(float y, string key, float keyWidth, string action)
    {
        UiKit.KeyCap(this, new Rect2(ColB, y + 10f, keyWidth, 46f), key);
        Caption(ColB + 80f, y, W - ColB - 80f, action);
    }

    void Or(float x, float baseline) => UiKit.Write(this, UiKit.Plain, "lub", x, baseline, 20, UiKit.InkSoft);

    void Caption(float x, float y, float width, string text)
        => UiKit.WriteIn(this, UiKit.Hand, text, x, y + 42f, width, 25, UiKit.RedPen);
}
