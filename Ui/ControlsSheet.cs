using Godot;

namespace OstatniaLawka;

/// Ściąga ze sterowaniem: narysowane klawisze i myszka z podpisami. Czwarty wiersz tylko dla tego, co gracz ma i co go spotka.
/// Egzamin i WF mają własne, zawsze z czwartym wierszem: telefon, litery i próg zdania albo ruch na bramce, skok, machanie rękami i jedna rada.
/// W bibliotece w czwartym wierszu są książki, a na Wigilii termos.
public partial class ControlsSheet : Control
{
    public const float W = 800f, H = 222f, ExtraH = 70f;
    const float Row = 76f, ColB = 462f;
    bool _tube, _pouch, _answer, _exam, _pitch, _library, _party;

    /// Czy potrzebny jest czwarty wiersz. Egzamin, WF, biblioteka i Wigilia mają go zawsze.
    public bool HasExtras => _exam || _pitch || _library || _party || _tube || _pouch || _answer;

    public ControlsSheet() => MouseFilter = MouseFilterEnum.Ignore;

    public void Fill(LevelConfig cfg)
    {
        _exam = cfg.Exam;
        _pitch = cfg.Where == Place.Pitch;
        _library = cfg.Where == Place.Library;
        _party = cfg.Where == Place.Party;
        _tube = Inventory.Has(ItemId.Tube) > 0;
        _pouch = Inventory.Has(ItemId.Pouches) > 0;
        _answer = cfg.Index >= 1;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_exam) { DrawExam(); return; }
        if (_pitch) { DrawPitch(); return; }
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

    void DrawExam()
    {
        // lewa kolumna jak na zwykłej lekcji, środkowa to test i telefon
        const float mid = 238f;
        MouseShort(0f, 0, "LPM", "wdech");
        MouseShort(Row, 1, "PPM", "wydech");
        KeyShort(0f, Row * 2f, "Ctrl", 62f, "pod ławkę", 134f);
        KeyShort(0f, Row * 3f, "Esc", 62f, "pauza", 134f);
        UiKit.Pen(this, new Vector2(mid - 20f, 6f), new Vector2(mid - 20f, H + ExtraH - 14f), UiKit.InkFaint, 2f, 7);

        KeyShort(mid, 0f, "Spacja", 92f, "telefon pod ławką", 262f);
        for (int i = 0; i < 4; i++) UiKit.KeyCap(this, new Rect2(mid + i * 50f, Row + 10f, 44f, 46f), ExamState.Letter(i + 1));
        Caption(mid + 210f, Row, 150f, "zaznacz");
        KeyShort(mid, Row * 2f, "F", 44f, "arkusz", 100f);
        KeyShort(mid + 186f, Row * 2f, "Q", 44f, "okno", 100f);
        if (_tube) KeyShort(mid, Row * 3f, "1", 44f, "spluwka", 116f);
        if (_pouch) KeyShort(mid + (_tube ? 186f : 0f), Row * 3f, "2", 44f, "saszetka", 130f);

        DrawSetTransform(new Vector2(714f, 126f), 0.04f, Vector2.One);
        UiKit.Sheet(this, new Rect2(-84f, -72f, 168f, 144f), UiKit.Note, 0f);
        UiKit.WriteIn(this, UiKit.HandBold, "Zdaje się", -76f, -18f, 152f, 27, UiKit.Ink, HorizontalAlignment.Center);
        UiKit.WriteIn(this, UiKit.HandBold, $"od {ExamState.Pass} z {ExamState.Count}", -76f, 32f, 152f, 30, UiKit.RedPen, HorizontalAlignment.Center);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        UiKit.Tape(this, new Vector2(716f, 54f), 84f, 26f, -0.05f);
    }

    void DrawPitch()
    {
        const float cap = 250f, x = 492f;
        UiKit.KeyCap(this, new Rect2(0f, 10f, 44f, 46f), "A");
        UiKit.KeyCap(this, new Rect2(50f, 10f, 44f, 46f), "D");
        Or(102f, 40f);
        UiKit.ArrowCap(this, new Rect2(140f, 10f, 44f, 46f), -1f);
        UiKit.ArrowCap(this, new Rect2(190f, 10f, 44f, 46f), 1f);
        Caption(cap, 0f, 212f, "ruch na bramce");
        UiKit.KeyCap(this, new Rect2(0f, Row + 10f, 184f, 46f), "Spacja");
        Caption(cap, Row, 212f, "rzuć się po piłkę");
        MouseShort(Row * 2f, 0, "LPM", "wdech", cap);
        MouseRow(Row * 3f, 1, "PPM", "E", 44f, "wydech", cap);

        // prawa kolumna: machanie, pauza, saszetka (jeśli jest w plecaku) i rada na dole
        UiKit.Pen(this, new Vector2(x - 20f, 6f), new Vector2(x - 20f, H + ExtraH - 14f), UiKit.InkFaint, 2f, 7);
        KeyShort(x, 0f, "F", 62f, "machaj rękami", 226f);
        KeyShort(x, Row, "Esc", 62f, "pauza", 72f);
        if (_pouch) KeyShort(x + 162f, Row, "2", 44f, "saszetka", 94f);
        const float note = 220f;
        DrawSetTransform(new Vector2(x + 142f, note), 0.018f, Vector2.One);
        UiKit.Sheet(this, new Rect2(-148f, -62f, 296f, 124f), UiKit.Note, 0f);
        for (int i = 0; i < PitchTip.Length; i++)
            UiKit.WriteIn(this, UiKit.Hand, PitchTip[i], -136f, -31f + i * 27f, 272f, 21, i < 2 ? UiKit.Ink : UiKit.RedPen, HorizontalAlignment.Center);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        UiKit.Tape(this, new Vector2(x + 144f, note - 62f), 84f, 26f, -0.05f);
    }

    static readonly string[] PitchTip = { "Zaciągaj się i machaj,", "gdy piłka jest daleko.", "Z zajętymi rękami", "nic nie złapiesz." };

    void DrawExtras()
    {
        const float y = Row * 3f;
        UiKit.Pen(this, new Vector2(0f, y - 1f), new Vector2(W - 20f, y - 1f), UiKit.InkFaint, 2f, 11);
        float x = 0f;
        if (_library || _party)
        {
            UiKit.KeyCap(this, new Rect2(0f, y + 12f, 44f, 46f), "1");
            Caption(56f, y + 2f, _pouch ? 440f : W - 80f, _party ? _pouch ? "trzymaj: lejesz z termosu, puść przy kresce" : "trzymaj: lejesz z termosu do kubeczka, puść przy kresce"
                : _pouch ? "trzymaj: książka i celowanie, puść: rzut" : "trzymaj: bierzesz książkę i celujesz, puść: rzut");
            if (_pouch) Extra(520f, y, "2", "", "saszetka");
            return;
        }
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

    void MouseRow(float y, int button, string name, string key, float keyWidth, string action, float x = 216f)
    {
        UiKit.MouseCap(this, new Rect2(2f, y + 4f, 40f, 58f), button);
        UiKit.Write(this, UiKit.PlainBold, name, 48f, y + 40f, 20, UiKit.Ink);
        UiKit.KeyCap(this, new Rect2(108f, y + 10f, keyWidth, 46f), key);
        Caption(x, y, 212f, action);
    }

    /// Mysz bez drugiego klawisza i sam klawisz, oba z podpisem tuż obok: ciasne wiersze egzaminu i WF.
    void MouseShort(float y, int button, string name, string action, float x = 102f)
    {
        UiKit.MouseCap(this, new Rect2(2f, y + 4f, 40f, 58f), button);
        UiKit.Write(this, UiKit.PlainBold, name, 48f, y + 40f, 20, UiKit.Ink);
        Caption(x, y, 110f, action);
    }

    void KeyShort(float x, float y, string key, float keyWidth, string action, float width)
    {
        UiKit.KeyCap(this, new Rect2(x, y + 10f, keyWidth, 46f), key);
        Caption(x + keyWidth + 12f, y, width, action);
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
