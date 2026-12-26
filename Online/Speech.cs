using Godot;
using System;
using System.Collections.Generic;

namespace OstatniaLawka;

/// Miary głosu wspólne dla nadawcy, gospodarza i odbiorcy. Wszystko liczy się z próbek (16 kHz, ramka 40 ms), nic z deklaracji klienta.
internal static class Speech
{
    public const float Silent = -62f;           // dBFS: ciszej to nie mowa
    public const float Aloud = 0.4f;            // od takiej głośności rozmowę słychać w całej sali
    const float Whisper = 0.2f, Normal = 0.55f;
    const float WhisperReach = 7f, NormalReach = 18f, ShoutReach = 34f;     // metry; sąsiednie ławki dzieli 1,6–5 m

    public static float Db(float rms) => 20f * MathF.Log10(MathF.Max(rms, 1e-6f));

    /// Poziom ramki w dBFS, bez składowej stałej.
    public static float Level(ReadOnlySpan<short> pcm)
    {
        double sum = 0, sq = 0;
        foreach (short s in pcm) { sum += s; sq += (double)s * s; }
        double mean = sum / pcm.Length;
        return Db((float)(Math.Sqrt(Math.Max(0, sq / pcm.Length - mean * mean)) / 32768.0));
    }

    /// Dźwięczność 0..1: mowa na głos drga z częstotliwością krtani (80–400 Hz), szept to sam szum.
    public static float Voiced(ReadOnlySpan<short> pcm)
    {
        const int from = 20, to = 100;          // okres w próbkach przy 8 kHz
        int n = pcm.Length / 2;
        Span<float> x = stackalloc float[n];
        float slow = 0f;
        for (int i = 0; i < n; i++)
        {
            float v = (pcm[2 * i] + pcm[2 * i + 1]) * 0.5f;
            slow += (v - slow) * 0.11f;         // odcina przydźwięk sieci
            x[i] = v - slow;
        }
        int len = n - to - 1;
        float e0 = 1f;
        for (int i = 0; i < len; i++) e0 += x[i] * x[i];
        float best = 0f, before = 1f, last = 1f;
        for (int lag = from - 1; lag <= to + 1; lag++)
        {
            float dot = 0f, e1 = 1f;
            for (int i = 0; i < len; i++) { dot += x[i] * x[i + lag]; e1 += x[i + lag] * x[i + lag]; }
            float r = dot / MathF.Sqrt(e0 * e1);
            if (last > before && last >= r) best = MathF.Max(best, last);       // tylko prawdziwy szczyt, nie brzeg
            before = last;
            last = r;
        }
        return Math.Clamp((best - 0.35f) / 0.3f, 0f, 1f);
    }

    /// Jak daleko niesie się głos o danej głośności, w metrach.
    public static float Reach(float loud) => loud <= Whisper ? WhisperReach
        : loud < Normal ? Mathf.Lerp(WhisperReach, NormalReach, (loud - Whisper) / (Normal - Whisper))
        : Mathf.Lerp(NormalReach, ShoutReach, Math.Clamp((loud - Normal) / (1f - Normal), 0f, 1f));

    /// Wzmocnienie u słuchacza, nigdy powyżej 1: szept może tylko cichnąć.
    public static float Gain(float loud, float distance) => MathF.Pow(Math.Clamp(1f - distance / Reach(loud), 0f, 1f), 1.25f);
}

/// Głośność jednego mówcy względem jego własnego poziomu, więc czułość mikrofonu się skraca. Szept rozpoznaje po braku dźwięczności.
/// Ściszenie mikrofonu w trakcie rundy przez kilkanaście sekund uchodzi za cichą mowę, potem miernik się dostraja.
internal sealed class VoiceMeter
{
    public float Level = -90f, Loud, Own = -30f;    // Own: zwykła mowa tej osoby w dBFS
    float _voice, _smooth = -90f;
    int _heard, _run;

    public bool Known => _heard >= 25;              // ok. sekundy mowy na głos
    public bool Fresh => _run < 5;                  // początek wypowiedzi, jeszcze nie wiadomo, szept czy głos

    /// gap: przed tą ramką była przerwa.
    public void Feed(ReadOnlySpan<short> pcm, bool gap)
    {
        Level = Speech.Level(pcm);
        if (gap) _run = 0;
        if (Level < Speech.Silent) { Loud *= 0.85f; return; }
        float v = Speech.Voiced(pcm);
        _voice = _run == 0 ? v : _voice + (v - _voice) * 0.25f;
        _smooth = _run == 0 ? Level : _smooth + (Level - _smooth) * 0.3f;
        if (_run < 100) _run++;
        if (v > 0.6f)
        {
            if (_heard < 1000) _heard++;
            Own += (_smooth - Own) * MathF.Max(1f / _heard, _smooth > Own ? 0.01f : 0.0025f);
        }
        float over = _smooth - Own;
        float whisper = Math.Clamp(0.18f + over / 200f, 0.1f, 0.3f), spoken = Math.Clamp(0.58f + over / 28f, 0.25f, 1f);
        float t = Math.Clamp((_voice - 0.2f) / 0.25f, 0f, 1f), now = Mathf.Lerp(whisper, spoken, t);
        Loud = _run == 1 ? now : Loud + (now - Loud) * (now > Loud ? 0.4f : 0.15f);
    }
}

/// Bramka szumów: tło to najcichsza chwila z ostatnich 4 s, więc sama uczy się wentylatora, a pauzy w mowie jej nie psują.
internal sealed class VoiceGate
{
    const int Hold = 7, Slot = 12, Slots = 8;       // podtrzymanie 280 ms; 8 okien po ok. pół sekundy
    const float Over = 8f, Lowest = -60f;
    readonly float[] _mins = new float[Slots];
    float _low = 99f, _avg = -99f;
    int _n, _above, _hold;
    public float Floor { get; private set; } = -70f;
    public bool Open => _hold > 0;

    public VoiceGate() => Array.Fill(_mins, 99f);

    /// need: dodatkowy próg, np. przewidziane echo z głośników.
    public bool Feed(float level, float need = -99f)
    {
        _avg = _avg < -98f ? level : _avg + (level - _avg) * 0.5f;
        _low = MathF.Min(_low, _avg);
        float floor = _low;
        foreach (float m in _mins) floor = MathF.Min(floor, m);
        Floor = Math.Clamp(floor, -80f, _n < Slot ? -48f : -20f);       // na starcie nie bierz mowy za tło
        if (++_n % Slot == 0) { _mins[_n / Slot % Slots] = _low; _low = 99f; }

        float open = MathF.Max(MathF.Max(Floor + Over, Lowest), need);
        _above = level >= open ? _above + 1 : 0;
        if (_above >= 2) _hold = Hold;                                  // pojedynczy trzask klawisza nie otwiera
        else if (_hold > 0 && level >= open - 4f && need < -98f) _hold = Hold;
        else if (_hold > 0) _hold--;
        return Open;
    }
}

/// Echo z głośników bez bibliotek: gdy obwiednia mikrofonu powtarza to, co właśnie gramy, próg bramki rośnie ponad to echo.
/// Nie usuwa echa spod mowy i nie zna dźwięków samej gry. Pełne usunięcie wymaga słuchawek albo AEC.
internal sealed class EchoGuard
{
    const int Ring = 64, Lags = 11;
    readonly float[] _play = new float[Ring], _mic = new float[Ring];
    int _n, _lag, _keep;
    float _gain;
    public bool Heard => _keep > 0;

    public EchoGuard() { Array.Fill(_play, -70f); Array.Fill(_mic, -70f); }

    /// played: poziom głosów wysłanych do głośnika w tej ramce, mic: poziom mikrofonu. Zwraca próg w dBFS (-99 = brak echa).
    public float Feed(float played, float mic)
    {
        int now = _n++ % Ring;
        _play[now] = MathF.Max(played, -70f);
        _mic[now] = MathF.Max(mic, -70f);
        if (_n >= Ring) Compare();
        if (_keep <= 0) return -99f;
        _keep--;
        float top = -70f;
        for (int k = _lag - 2; k <= _lag + 2; k++) if (k >= 0) top = MathF.Max(top, At(_play, k));
        return top <= -60f ? -99f : top + _gain + 9f;
    }

    float At(float[] ring, int ago) => ring[((_n - 1 - ago) % Ring + Ring) % Ring];

    void Compare()
    {
        float best = 0f;
        int count = Ring - Lags;
        for (int lag = 0; lag < Lags; lag++)
        {
            float mp = 0f, mm = 0f;
            for (int k = 0; k < count; k++) { mp += At(_play, k + lag); mm += At(_mic, k); }
            mp /= count; mm /= count;
            float pp = 0f, qq = 0f, pq = 0f;
            for (int k = 0; k < count; k++)
            {
                float p = At(_play, k + lag) - mp, q = At(_mic, k) - mm;
                pp += p * p; qq += q * q; pq += p * q;
            }
            if (pp < 16f * count || qq < 4f * count) continue;      // równy dźwięk niczego nie dowodzi
            float r = pq / MathF.Sqrt(pp * qq);
            if (r <= best || r < 0.65f) continue;
            best = r;
            _lag = lag;
            float sum = 0f;
            int n = 0;
            for (int k = 0; k < count; k++) if (At(_play, k + lag) > mp) { sum += At(_mic, k) - At(_play, k + lag); n++; }
            _gain = n == 0 ? 0f : sum / n;
        }
        if (best > 0f) _keep = 75;                                  // 3 s
    }
}

/// Droga ramki od mikrofonu do wysłania: echo, bramka i dwie ramki zapasu, żeby nie ucinać początku słowa.
internal sealed class VoiceSender
{
    public readonly VoiceGate Gate = new();
    public readonly EchoGuard Echo = new();
    readonly Queue<short[]> _before = new();

    public void Feed(ReadOnlySpan<short> pcm, float played, Action<short[]> send)
    {
        float level = Speech.Level(pcm);
        bool open = Gate.Feed(level, Echo.Feed(played, level));
        _before.Enqueue(pcm.ToArray());
        if (open) while (_before.Count > 0) send(_before.Dequeue());
        while (_before.Count > 2) _before.Dequeue();
    }
}

internal sealed partial class LessonMatch
{
    // Kto mówi: liczy tylko gospodarz, z ramek. Miejsce 4 to prowadzący.
    public readonly float[] Talk = new float[Seats + 1];        // głośność teraz, 0 = cisza
    readonly float[] _talkGap = new float[Seats + 1], _talkFor = new float[Seats + 1];
    public byte AloudMask;                                      // w migawce prowadzącego: które ławki gadają na głos
    public bool AloudNow(int i) => (AloudMask >> i & 1) != 0;

    void SpeechStart()
    {
        Array.Clear(Talk); Array.Clear(_talkGap); Array.Clear(_talkFor);
        AloudMask = 0;
    }

    public void SpeechHear(int seat, float loud)
    {
        Talk[seat] = loud;
        _talkGap[seat] = 0.25f;
        _talkFor[seat] = loud >= Speech.Aloud ? MathF.Min(0.8f, _talkFor[seat] + 0.04f) : MathF.Max(0f, _talkFor[seat] - 0.02f);
    }

    void SpeechStep(float dt)
    {
        for (int i = 0; i <= Seats; i++)
        {
            if ((_talkGap[i] -= dt) <= 0f) { Talk[i] = 0f; _talkFor[i] = MathF.Max(0f, _talkFor[i] - dt); }
            // Krótkie słowo uchodzi. Kto właśnie odpowiada prowadzącemu, ma prawo mówić na głos.
            bool on = _talkFor[i] > (AloudNow(i) ? 0.1f : 0.35f) && i < Seats && Class[i].Peer != 0 && !(i == Asked && Verdict == 0);
            AloudMask = (byte)(on ? AloudMask | 1 << i : AloudMask & ~(1 << i));
        }
    }

    /// Skąd słychać i gdzie słucha dane miejsce. null = mapa bez własnych miejsc, głos dostają wszyscy, a ścisza go odbiorca.
    Vector3? EarAt(int seat) => Level == Reading ? seat < Seats ? SEye(seat) : SHead
        : Special ? null : seat < Seats ? Eye(seat) : Head;

    public bool InEarshot(int from, int to, float loud) =>
        EarAt(from) is not { } a || EarAt(to) is not { } b || a.DistanceTo(b) < Speech.Reach(loud) * 1.1f;
}
