namespace OstatniaLawka;

/// Pytanie do gracza. Right: 1 = lewa odpowiedź, 2 = prawa.
public sealed record Question(string Text, string Left, string Right_, int Right);

public static class Questions
{
    // (pytanie, dobra, zła)
    static readonly (string, string, string)[][] Pool =
    {
        new[] { ("Pochodna sin x?", "cos x", "−cos x"), ("Całka z 1/x?", "ln|x| + C", "−1/x² + C"), ("Granica sin x / x w zerze?", "1", "0") },
        new[] { ("Jednostka momentu siły?", "N·m", "N/m"), ("Moment bezwładności pełnego walca względem osi?", "½·m·R²", "m·R²"), ("Środek masy jednorodnej półkuli, licząc od podstawy?", "3R/8", "R/2") },
        new[] { ("Sprawność Carnota między 600 K a 300 K?", "50%", "30%"), ("Co jest stałe w przemianie izochorycznej?", "objętość", "ciśnienie"), ("Cp − Cv gazu doskonałego, molowo?", "R", "R/2") },
        new[] { ("Który człon usuwa uchyb ustalony po skoku?", "I", "D"), ("Biegun w s = +2. Układ jest...", "niestabilny", "stabilny"), ("Na co reaguje człon D?", "na szybkość zmian uchybu", "na sumę uchybów") },
        new[] { ("Czym pachnie w tej sali?", "kredą", "mango"), ("Gdzie ma pan notatki?", "w zeszycie", "w chmurze"), ("Pochodna e do x?", "eˣ", "x·eˣ⁻¹"), ("Druga zasada termodynamiki: entropia układu izolowanego...", "nie maleje", "nie rośnie") },
    };

    static int _last = -1;

    public static Question Draw(int level)
    {
        var set = Pool[level];
        int i = G.Rng.Next(set.Length);
        if (i == _last) i = (i + 1) % set.Length;
        _last = i;
        var (q, ok, bad) = set[i];
        return G.Chance(0.5f) ? new Question(q, ok, bad, 1) : new Question(q, bad, ok, 2);
    }
}
