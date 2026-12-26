using Godot;
using Ch = OstatniaLawka.StudentModel.Ch;

namespace OstatniaLawka;

/// Dogadywanie kapusia: słowo po donosie i prośba o lepsze miejsce, gdy nic nie wypatrzył.
/// Samo gadanie: nie robi hałasu, nie rusza podejrzeń ani G.Rand, więc trudność zostaje ta sama.
public partial class Students
{
    const int RemarksPerLevel = 3;          // tyle razy dogaduje po donosie na jednej lekcji
    const int BlankLooks = 2;               // po tylu pustych spojrzeniach prosi o przesiadkę
    const float RemarkWait = 7f;            // tyle sekund czeka na ciszę, potem odpuszcza
    const string Closer = "Mogę usiąść bliżej? Stąd lepiej widać.";
    static readonly string[] Remarks =
    {
        "Ja tylko mówię. Z troski o poziom zajęć.",
        "Panie profesorze, ja wszystko zapisałem. Z godzinami.",
        "Ja na jego miejscu bym się przyznał.",
    };
    static int _nextRemark;                 // idzie dalej między lekcjami, żeby nie zaczynał zawsze od tego samego

    string? _remark;
    float _remarkIn, _remarkFor, _remarkT, _quietIn;
    int _remarksLeft, _blanks;

    void ResetRemarks()
    {
        _remark = null;
        _remarkIn = _remarkFor = _remarkT = _quietIn = 0f;
        _remarksLeft = RemarksPerLevel;
        _blanks = 0;
    }

    /// Po donosie. Mówi dopiero, gdy prowadzący i on sam skończą poprzednią kwestię.
    void RemarkAfterReport()
    {
        if (_remarksLeft-- > 0) Queue(Remarks[_nextRemark++ % Remarks.Length], ReportTime + 0.2f);
    }

    /// Popatrzył i nic nie zobaczył.
    void RemarkAfterBlank()
    {
        if (++_blanks == BlankLooks) Queue(Closer, 0.5f);
    }

    void Queue(string line, float delay)
    {
        _remark = line;
        _remarkIn = delay;
        _remarkFor = RemarkWait;
    }

    void HearTeacher(string line) => Hear(Voices.Length(Voices.Teacher(line)));
    void HearStudent(string line) => Hear(Voices.Length(Voices.Student(line)));
    void HearBuddy(string line) => Hear(Voices.Length(Voices.Buddy(line)));
    void HearRadio(string line) => Hear(Voices.Length(Voices.Radio(line)) + 1.5f);   // przed komunikatem jest gong

    void Hear(float length) => _quietIn = Mathf.Max(_quietIn, Mathf.Max(length, 1.8f) + 0.4f);

    void TickRemarks(float dt)
    {
        _quietIn = Mathf.Max(0f, _quietIn - dt);
        _remarkT = Mathf.Max(0f, _remarkT - dt);
        if (!_snitchOn || _phase != GamePhase.Playing || _step is SnitchStep.Stunned or SnitchStep.Dazed) { _remark = null; _remarkT = 0f; return; }
        if (_remark == null || (_remarkIn -= dt) > 0f) return;
        if ((_remarkFor -= dt) <= 0f || _step is SnitchStep.Tell or SnitchStep.Watch) { _remark = null; return; }
        bool talkative = G.Event is { Id: "pytanie" or "odpowiedz" or "radiowezel" };
        if (_quietIn > 0f || talkative || _step != SnitchStep.Idle || G.S.Teacher == TeacherState.Catching) return;
        string line = _remark;
        _remark = null;
        _remarkT = Mathf.Max(Voices.Length(Voices.Student(line)), 1.8f);
        Bus.RaiseStudentSaid(line);
    }

    /// Mówi do prowadzącego. Do gracza się nie odwraca, bo to by wyglądało jak patrzenie.
    void RemarkPose(Actor a)
    {
        var m = a.M;
        Spring(m, 13f, 0.6f);
        Turn(m, TeacherYaw(a), -5f, 0.18f);
        m.Put(Ch.Lean, -2f);
        m.Put(Ch.Sink, -0.02f);
        m.Pen = false;
        m.AddPitch = 3f * Mathf.Sin(a.Clock * 7f);
        m.Face(0.7f, 0.15f + 0.35f * Mathf.Abs(Mathf.Sin(a.Clock * 12f)), 0.8f, 0.2f, 0.9f);
    }
}
