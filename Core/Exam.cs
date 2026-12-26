using System;
using Godot;

namespace OstatniaLawka;

/// Stan egzaminu: pusty test ABCD bez treści pytań, odpowiedzi są tylko w telefonie. Zapisuje go tylko Exam.
public sealed class ExamState
{
    public const int Count = 10, Pass = 6;

    public bool On;                    // ta lekcja to egzamin: oprócz vape'a jest telefon
    public readonly int[] Key = new int[Count];    // klucz: dobra litera 1..4 = A..D
    public int At;                     // numer bieżącego pytania 0..9; 10 = arkusz oddany
    public float Load;                 // 0..1 ile odpowiedzi na bieżące pytanie już przyszło; rośnie tylko z telefonem w ręce
    public readonly int[] Marks = new int[Count];  // zaznaczone odpowiedzi: 0 = brak, 1..4 = A..D
    public int Pending;                // litera do wpisania (1..4); czeka, aż telefon i vape znikną
    public float Writing;              // 0 = nie pisze, 0..1 postęp stawiania krzyżyka
    public int Right;                  // ile dobrych; gracz dowiaduje się dopiero na końcu
    public int Peeks;                  // ile razy wyjął telefon
    public float Focus;                // sekundy skupienia po buchu: odpowiedzi przychodzą szybciej
    public bool Smoked;                // choć raz się zaciągnął

    public bool Known => Load >= 1f;   // odpowiedź widać na ekranie
    public bool Done => At >= Count;
    public int Now => On && At < Count ? Key[At] : 0;   // dobra litera bieżącego pytania, 0 = brak
    public static string Letter(int mark) => mark is >= 1 and <= 4 ? "ABCD"[mark - 1].ToString() : "";
}

/// Prowadzi egzamin: odpowiedzi przychodzą na telefon po jednej, gracz przepisuje literę na pusty test.
public sealed class Exam : IModule
{
    // Do strojenia
    const float LoadMin = 1.6f, LoadMax = 3f;   // sekundy patrzenia w telefon na jedną odpowiedź
    const float FocusSpeed = 1.8f, FocusMax = 20f;
    const float MarkTime = 0.65f;                 // stawianie krzyżyka
    const int RightPoints = 100;

    float _need;
    bool _out;

    public void Build() { }

    public void ResetForLevel(LevelConfig cfg)
    {
        var x = G.X;
        x.On = cfg.Exam;
        x.At = x.Pending = x.Right = x.Peeks = 0;
        x.Load = x.Writing = x.Focus = 0f;
        x.Smoked = false;
        Array.Clear(x.Marks);
        _out = false;
        _need = LoadMin * Mode.Load;              // pierwsza przychodzi szybko, żeby było widać, o co chodzi
        if (x.On) for (int i = 0; i < ExamState.Count; i++) x.Key[i] = G.Rng.Next(1, 5);
    }

    public void OnInhale() => G.X.Smoked = true;

    /// Buch daje skupienie, tym dłuższe, im pełniejszy.
    public void OnPuffed(float mass, float cloud)
    {
        if (!G.X.On || mass < 0.06f) return;
        G.X.Focus = Mathf.Min(FocusMax, G.X.Focus + 4f + 12f * mass);
        Bus.RaiseToast("Skupienie! Odpowiedzi lecą szybciej.");
    }

    public void Tick(float dt)
    {
        var x = G.X;
        var s = G.S;
        if (!x.On || s.Phase != GamePhase.Playing || x.Done) return;
        float speed = x.Focus > 0f ? FocusSpeed : 1f;
        x.Focus = Mathf.Max(0f, x.Focus - dt);

        bool look = s.PhoneRaise > 0.85f;
        if (look && !_out) x.Peeks++;
        _out = look || _out && s.PhoneRaise > 0.1f;
        if (look && x.Load < 1f)
        {
            x.Load = Mathf.Min(1f, x.Load + speed * dt / _need);
            if (x.Known) Bus.RaiseExamAnswer(x.At);
        }

        if (G.In.Mark != 0 && x.Writing <= 0f) x.Pending = G.In.Mark;
        if (x.Pending == 0 || x.Writing <= 0f && (s.PhoneRaise > 0.1f || s.TubeRaise > 0.1f || s.VapeRaise > 0.1f || s.Fanning || s.Duck > 0.1f)) return;
        if (x.Writing <= 0f) Bus.RaiseExamWriting(x.At, x.Pending);
        x.Writing = Mathf.Min(1f, x.Writing + dt / MarkTime);
        if (x.Writing < 1f) return;

        int at = x.At, mark = x.Pending;
        x.Marks[at] = mark;
        if (mark == x.Key[at]) { x.Right++; s.Score += RightPoints; }
        x.Pending = 0;
        x.Writing = x.Load = 0f;
        x.At++;
        _need = G.Rand(LoadMin, LoadMax) * Mode.Load;
        s.Goal = (float)x.At / ExamState.Count;
        Bus.RaiseExamMarked(at, mark);
    }
}
