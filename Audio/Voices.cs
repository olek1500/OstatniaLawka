using System.Collections.Generic;
using System.Text;
using Godot;

namespace OstatniaLawka;

/// Nagrane kwestie: Audio/Nagrania/glos_{kto}_{początek kwestii bez ogonków}.ogg, np. glos_calka_to_jest_trywialne.ogg.
/// Plik szuka się po treści napisu, więc nową kwestię wystarczy dograć pod dobrą nazwą, a po zmianie tekstu stare nagranie samo milknie.
/// Kwestia bez nagrania leci bełkotem z sylab.
public static class Voices
{
    const int MaxName = 48;
    static readonly string[] Pupils = { "student", "studentka", "kapus", "kumpela", "sawi", "portier" };
    static readonly Dictionary<string, AudioStream?> Clips = new();

    public static void Unload() => Clips.Clear();

    /// Do szatni po Wigilii przychodzi też prof. Komisja, a lekcja jest tam dr. Barszcza.
    public static AudioStream? Teacher(string line) => G.Level.Voice.Length == 0 ? null : Find(G.Level.Voice, line) ?? (G.P.On ? Find("komisja", line) : null);
    public static AudioStream? Shop(string line) => Find("krysia", line);
    public static AudioStream? Radio(string line) => Find("radio", line);

    /// Szept kumpla z ławki obok.
    public static AudioStream? Buddy(string line) => Find("kumpel", line);
    /// Gracz. Odzywa się tylko w scenkach: przyjazd, szatnia i zakończenia.
    public static AudioStream? You(string line) => Find("ty", line);

    /// Kwestia nagrana głosem kapusia: napis podpisuje się wtedy "Kapuś".
    public static bool IsSnitch(string line) => Find("kapus", line) != null;

    public static AudioStream? Student(string line)
    {
        foreach (var who in Pupils) if (Find(who, line) is { } w) return w;
        return null;
    }

    /// Sekundy nagrania albo 0, gdy go nie ma. Tyle ruszają się usta i wisi napis.
    public static float Length(AudioStream? clip) => clip != null ? (float)clip.GetLength() : 0f;

    static AudioStream? Find(string who, string line)
    {
        string file = FileName(who, line);
        if (Clips.TryGetValue(file, out var w)) return w;
        string path = $"res://Audio/Nagrania/{file}.ogg";
        return Clips[file] = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
    }

    public static string FileName(string who, string line)
    {
        const string from = "ąćęłńóśźż", to = "acelnoszz";
        var s = new StringBuilder();
        foreach (char raw in line.ToLowerInvariant())
        {
            int i = from.IndexOf(raw);
            char c = i >= 0 ? to[i] : raw;
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') s.Append(c);
            else if (s.Length > 0 && s[^1] != '_') s.Append('_');
        }
        if (s.Length > MaxName) s.Length = MaxName;
        return $"glos_{who}_{s.ToString().TrimEnd('_')}";
    }
}
