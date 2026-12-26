using System;
using static OstatniaLawka.Synth;
using static OstatniaLawka.SynthEvents;

namespace OstatniaLawka;

/// Próbki nocy z Guferem: disco z imprezy, kapiący kran w wytrzeźwiałce, pozytywka z tęczowej krainy i zły vape. Czysta matematyka, liczona w tle razem z resztą.
public static class SynthNight
{
    const int Beat = SR * 60 / 122;                                                             // 122 na minutę, w tym samym rytmie tańczy AfterParty
    const int Waltz = SR * 60 / 104;

    // ---------- impreza ----------

    /// Osiem taktów wesołego disco w C-dur, w pętli: stopa na każdą ćwiartkę, bas skacze o oktawę, a nad nim krótki refren.
    public static float[] Disco()
    {
        var r = new Rnd(6100);
        float[] o = new float[32 * Beat], kick = Buf(0.30f), clap = Buf(0.22f), hat = Buf(0.07f), shut = Buf(0.03f);
        float ph = 0f;
        for (int i = 0; i < kick.Length; i++)
        {
            float t = (float)i / SR;
            ph += Tau * (49f + 90f * MathF.Exp(-t / 0.028f)) / SR;
            kick[i] = MathF.Sin(ph) * MathF.Exp(-t / 0.085f) * MathF.Min(1f, i / 40f);
        }
        for (int k = 0; k < 3; k++) Puff(clap, 0.011f * k, 0.001f, k == 2 ? 0.045f : 0.006f, 1500f, 0.9f, 1f, r);
        Puff(hat, 0f, 0.001f, 0.012f, 7600f, 0.9f, 1f, r);
        Puff(shut, 0f, 0.0006f, 0.004f, 8200f, 0.9f, 1f, r);

        int[] root = { 36, 43, 45, 41, 36, 43, 41, 43 };
        float[][] chord = { new[] { 60f, 64f, 67f }, new[] { 59f, 62f, 67f }, new[] { 60f, 64f, 69f }, new[] { 60f, 65f, 69f }, new[] { 60f, 64f, 67f }, new[] { 59f, 62f, 67f }, new[] { 60f, 65f, 69f }, new[] { 62f, 65f, 71f } };
        // refren: ósemka w takcie, nuta
        int[][] tune =
        {
            new[] { 0, 79, 2, 76, 3, 79, 5, 81, 6, 79 }, new[] { 0, 74, 3, 74, 4, 76, 6, 74 }, new[] { 0, 72, 2, 76, 3, 72, 5, 76, 6, 81 }, new[] { 0, 79, 2, 77, 4, 76, 6, 72 },
            new[] { 0, 79, 2, 76, 3, 79, 5, 81, 6, 84 }, new[] { 0, 83, 3, 79, 4, 81, 6, 79 }, new[] { 0, 77, 2, 76, 3, 77, 5, 81 }, new[] { 0, 79, 1, 79, 3, 79, 4, 77, 6, 74 },
        };
        for (int b = 0; b < 32; b++)
        {
            AddWrap(o, kick, b * Beat, 0.70f);
            if (b % 2 == 1) AddWrap(o, clap, b * Beat, 0.60f);
            AddWrap(o, hat, b * Beat + Beat / 2, 0.45f);
            AddWrap(o, shut, b * Beat + Beat / 4, 0.22f);
            AddWrap(o, shut, b * Beat + Beat * 3 / 4, 0.25f);
        }
        for (int bar = 0; bar < 8; bar++)
        {
            int at = bar * 4 * Beat;
            float[] low = Pluck(root[bar], 0.20f, 0.66f, 0.26f, 1), high = Pluck(root[bar] + 12, 0.15f, 0.62f, 0.22f, 2), stab = Buf(0.30f);
            Chord(stab, chord[bar], 1f, 0.006f, 0.075f, 0f);
            for (int e = 0; e < 8; e++)
            {
                AddWrap(o, e % 2 == 0 ? low : high, at + e * Beat / 2, e % 2 == 0 ? 0.30f : 0.27f);
                if (e % 2 == 1) AddWrap(o, stab, at + e * Beat / 2, 0.11f);
            }
            for (int k = 0; k < tune[bar].Length; k += 2) AddWrap(o, Pluck(tune[bar][k + 1], 0.20f, 0.55f, 0.42f, 5), at + tune[bar][k] * Beat / 2, 0.32f);
        }
        var air = new Svf(6200f, 0.6f);
        for (int k = 0; k < 2; k++) for (int i = 0; i < o.Length; i++) { air.Step(o[i]); if (k == 1) o[i] = air.Lo; }
        return Level(o, 0.13f);
    }

    /// Sześć kieliszków naraz, każdy trochę inny.
    public static float[] Shots()
    {
        var r = new Rnd(6110);
        float[] o = Buf(0.9f);
        for (int k = 0; k < 6; k++)
        {
            float at = k == 0 ? 0f : r.R(0.01f, 0.13f), f = r.R(2350f, 3500f), g = r.R(0.4f, 1f);
            Chime(o, (int)(at * SR), f, 0.5f * g, r.R(0.07f, 0.16f));
            Puff(o, at, 0.0004f, 0.003f, 3800f, 1f, 0.5f * g, r);
        }
        return Shot(o, 0.6f, 0.0004f, 0.15f);
    }

    /// Kreska wódki do kieliszka: krótkie, coraz wyższe „tiu”.
    public static float[] Dram(int v)
    {
        var r = new Rnd(6120 + v);
        float[] o = Buf(0.55f);
        float ph = 0f;
        var w = new Svf(1500f, 1.6f);
        for (int i = 0; i < o.Length; i++)
        {
            float u = (float)i / o.Length, e = MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.8f)), 1.5f);
            ph += Tau * (620f + 60f * v + 620f * u * u) * (1f + 0.05f * MathF.Sin(Tau * 23f * u)) / SR;
            if ((i & 63) == 0) w.Set(1300f + 900f * u, 1.6f);
            w.Step(r.N());
            o[i] = (0.35f * MathF.Sin(ph) * (0.6f + 0.4f * MathF.Sin(Tau * 17f * u)) + 0.5f * w.Bd) * e;
        }
        return Shot(o, 0.5f, 0.01f, 0.05f);
    }

    /// Radiowóz gdzieś daleko za oknem: „eee-ooo”, miękko, bez świdrowania.
    public static float[] FarSiren()
    {
        float[] o = Buf(4.4f);
        var lp = new Svf(1300f, 0.7f);
        float ph = 0f, f = 440f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, u = t / 4.4f, goal = (int)(t / 0.55f) % 2 == 0 ? 494f : 392f;
            f += (goal - f) * 0.0011f;
            ph += Tau * f / SR;
            lp.Step(MathF.Sin(ph) + 0.35f * MathF.Sin(2f * ph) + 0.18f * MathF.Sin(3f * ph));
            o[i] = lp.Lo * Smooth(u * 2.2f) * Smooth((1f - u) * 4f);
        }
        return Shot(Room(o, 0.7f), 0.55f, 0.05f, 0.5f);
    }

    // ---------- wytrzeźwiałka ----------

    /// Kran kapie do umywalki, w pętli i nie całkiem równo.
    public static float[] Drip()
    {
        var r = new Rnd(6200);
        float[] o = Buf(7f);
        foreach (float at in new[] { 0.3f, 1.72f, 3.05f, 4.55f, 5.9f })
        {
            float[] d = Buf(0.5f);
            float f = r.R(860f, 1040f), ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / SR;
                ph += Tau * f * (1f + 1.6f * t) / SR;
                d[i] = MathF.Sin(ph) * MathF.Exp(-t / 0.028f) * MathF.Min(1f, t / 0.002f);
            }
            Mode(d, 0, 2140f, 0.10f, 0.05f, 0f); Mode(d, 0, 610f, 0.18f, 0.09f, 0f);              // blacha umywalki
            AddWrap(o, Room(d, 0.9f), (int)(at * SR), r.R(0.6f, 1f));
        }
        float p = 0.6f / Peak(o);
        for (int i = 0; i < o.Length; i++) o[i] *= p;
        return o;
    }

    // ---------- zły vape i tęczowa kraina ----------

    /// Oczy się otwierają: dwa niskie szarpnięcia w trytonie i cichy, elektroniczny chichot.
    public static float[] Eyes()
    {
        float[] o = Buf(1.2f);
        AddWrap(o, Pluck(45f, 0.30f, 0.7f, 0.7f, 1), 0, 0.8f);
        AddWrap(o, Pluck(51f, 0.34f, 0.7f, 0.8f, 2), (int)(0.14f * SR), 0.8f);
        for (int k = 0; k < 4; k++) Chime(o, (int)((0.34f + 0.075f * k) * SR), Freq(k % 2 == 0 ? 87f : 81f), 0.13f, 0.045f);
        return Shot(o, 0.6f, 0.001f, 0.3f);
    }

    /// Świat robi się kolorowy: harfa biegnie w górę i zostają po niej dzwonki.
    public static float[] Shimmer()
    {
        var r = new Rnd(6310);
        float[] o = Buf(3.6f);
        int[] scale = { 0, 2, 4, 6, 7, 9, 11 };
        for (int k = 0; k < 24; k++)
        {
            float midi = 53f + 12 * (k / 7) + scale[k % 7], at = 1.35f * MathF.Pow(k / 24f, 0.85f);
            AddWrap(o, Pluck(midi, 0.40f, 0.5f, 0.9f, 7), (int)(at * SR), 0.20f + 0.010f * k);
        }
        for (int k = 0; k < 12; k++) Chime(o, (int)((1.2f + 0.11f * k + r.R(0f, 0.05f)) * SR), Freq(89f + scale[(int)(r.U() * 6.99f)]), 0.12f * MathF.Exp(-0.12f * k), 0.30f);
        return Shot(o, 0.6f, 0.002f, 0.6f);
    }

    /// Pozytywka z tęczowej krainy, w pętli: osiem taktów walca w F lidyjskim, pod spodem miękki organowy akord.
    public static float[] Dream()
    {
        float[] o = new float[24 * Waltz], pad = new float[24 * Waltz];
        float[][] chord = { new[] { 53f, 60f, 65f, 69f }, new[] { 55f, 59f, 65f, 67f }, new[] { 52f, 60f, 64f, 67f }, new[] { 57f, 60f, 64f, 69f } };
        int[] melody =
        {
            84, 81, 83,  84, 88, 86,  83, 79, 81,  83, 86, 84,
            84, 83, 79,  76, 79, 84,  81, 84, 88,  91, 89, 86,
        };
        for (int c = 0; c < 4; c++)
        {
            float[] g = Buf(4.4f);
            foreach (float m in chord[c]) for (int d = -1; d <= 1; d++) Tone(g, Freq(m) * (1f + 0.0022f * d), 0.33f, m + d);
            foreach (float m in chord[c]) Tone(g, 2f * Freq(m), 0.16f, m);
            for (int i = 0; i < g.Length; i++) { float t = (float)i / SR; g[i] *= Smooth(t / 0.8f) * Smooth((4.4f - t) / 0.9f); }
            AddWrap(pad, g, c * 6 * Waltz, 0.09f);
            for (int bar = 0; bar < 2; bar++)
            {
                int at = (c * 6 + bar * 3) * Waltz;
                AddWrap(o, Pluck(chord[c][0] - (bar == 0 ? 12f : 5f), 0.35f, 0.5f, 0.8f, 3), at, 0.30f);
                for (int k = 1; k < 3; k++) AddWrap(o, Pluck(chord[c][k + bar % 2] + 12f, 0.16f, 0.4f, 0.4f, 4), at + k * Waltz, 0.11f);
            }
        }
        for (int k = 0; k < melody.Length; k++)
        {
            float[] n = Buf(1.3f);
            Chime(n, 0, Freq(melody[k]), 0.30f, 0.38f);
            if (k % 3 != 0) Chime(n, Waltz / 2, Freq(melody[k] + 12f), 0.07f, 0.20f);
            AddWrap(o, n, k * Waltz, k % 3 == 0 ? 1f : 0.75f);
        }
        for (int i = 0; i < o.Length; i++) o[i] += pad[i];
        return Level(o, 0.12f);
    }

    /// Ropucha wielkości bloku mówi „kum”: dwa głębokie, bulgoczące odbicia.
    public static float[] Croak()
    {
        var r = new Rnd(6330);
        float[] o = Buf(1.3f);
        foreach (var (at, d, p, g) in new[] { (0f, 0.26f, 88f, 0.75f), (0.33f, 0.52f, 72f, 1f) })
        {
            var f1 = new Svf(320f, 4f); var f2 = new Svf(760f, 5f);
            int s = (int)(at * SR), n = (int)(d * SR);
            float ph = 0f, flap = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                ph += p * (1f + 0.25f * MathF.Sin(MathF.PI * u)) / SR; ph %= 1f;
                flap += Lerp(34f, 24f, u) / SR;
                float x = (Glottis(ph) * 2f + 0.05f * r.N()) * (0.35f + 0.65f * MathF.Pow(MathF.Abs(MathF.Sin(MathF.PI * flap)), 0.7f));
                if ((i & 63) == 0) { f1.Set(300f + 190f * MathF.Sin(MathF.PI * u), 4f); f2.Set(700f + 330f * u, 5f); }
                f1.Step(x); f2.Step(x);
                o[s + i] += (f1.Bd + 0.6f * f2.Bd) * g * MathF.Pow(MathF.Max(0f, MathF.Sin(MathF.PI * u)), 0.6f);
            }
        }
        return Shot(Room(o, 0.5f), 0.75f, 0.004f, 0.15f);
    }
}
