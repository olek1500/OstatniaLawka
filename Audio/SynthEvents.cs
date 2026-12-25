using System;
using static OstatniaLawka.Synth;

namespace OstatniaLawka;

/// Próbki zdarzeń losowych, przedmiotów i sklepiku. Czysta matematyka, liczona w tle po starcie menu.
/// Zasada: nic tu nie brzmi jak kreda, czyli żadnych suchych stuków i skrobania w paśmie 2.5-8 kHz z przodu sali.
public static class SynthEvents
{
    // ---------- klocki ----------

    /// Szum przez jedno pasmo z obwiednią atak/zanik, dodany do bufora.
    internal static void Puff(float[] o, float from, float attack, float tau, float fc, float q, float amp, Rnd r)
    {
        var bp = new Svf(fc, q);
        int at = (int)(from * SR), n = Math.Min(o.Length - at, (int)((attack + tau * 7f) * SR));
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR, e = t < attack ? t / attack : MathF.Exp(-(t - attack) / tau);
            bp.Step(r.N());
            o[at + i] += bp.Bd * e * amp;
        }
    }

    /// Skrzypienie cierne wpisane w bufor: zrywy o zmiennym tempie pobudzają trzy rezonanse.
    internal static void Friction(float[] o, float from, float dur, float r0, float r1, float baseF, float q, float bend, float amp, Rnd r)
    {
        var f1 = new Svf(baseF, q); var f2 = new Svf(baseF * 1.93f, q); var f3 = new Svf(baseF * 3.1f, q);
        int at = (int)(from * SR), n = (int)(dur * SR);
        float ph = 0f, hit = 0f, gate = 1f;
        for (int i = 0; i < n && at + i < o.Length; i++)
        {
            float u = (float)i / n;
            ph += Lerp(r0, r1, MathF.Sin(MathF.PI * u)) / SR;
            if (ph >= 1f) { ph -= 1f + 0.2f * r.N(); hit = 1f; gate = r.R(0.5f, 1f); }
            float x = hit * gate + r.N() * 0.02f;
            hit *= 0.82f;
            if ((i & 63) == 0)
            {
                float b = baseF * (1f + bend * u);
                f1.Set(b, q); f2.Set(b * 1.93f, q); f3.Set(b * 3.1f, q);
            }
            f1.Step(x); f2.Step(x); f3.Step(x);
            o[at + i] += (f1.Bd + f2.Bd * 0.8f + f3.Bd * 0.4f) * amp * MathF.Min(1f, u * 12f) * MathF.Min(1f, (1f - u) * 6f);
        }
    }

    /// Kawałek głosu: krtań i trzy formanty, wysokość p0->p1 i barwa fa->fb prowadzone przez całą głoskę.
    internal static void Voice(float[] o, float from, float dur, float p0, float p1, float[] fa, float[] fb, float breath, float amp, Rnd r)
    {
        var f1 = new Svf(fa[0], 5f); var f2 = new Svf(fa[1], 8f); var f3 = new Svf(fa[2], 10f); var lp = new Svf(3400f, 0.7f);
        int at = (int)(from * SR), n = (int)(dur * SR);
        float ph = 0f, jit = 1f;
        for (int i = 0; i < n && at + i < o.Length; i++)
        {
            float u = (float)i / n, k = Smooth(u);
            if ((i & 31) == 0) { f1.Set(Lerp(fa[0], fb[0], k), 5f); f2.Set(Lerp(fa[1], fb[1], k), 8f); f3.Set(Lerp(fa[2], fb[2], k), 10f); }
            ph += Lerp(p0, p1, u) * jit / SR;
            if (ph >= 1f) { ph -= 1f; jit = 1f + 0.014f * r.N(); }
            float g = Glottis(ph) + breath * r.N();
            f1.Step(g); f2.Step(g); f3.Step(g);
            lp.Step(f1.Bd * 1.35f + f2.Bd * 1.4f + f3.Bd * 0.8f);
            o[at + i] += lp.Lo * amp * MathF.Min(1f, i / (0.018f * SR)) * MathF.Min(1f, (n - i) / (0.05f * SR));
        }
    }

    internal static void Click(float[] o, float from, float f, float amp, Rnd r)
    {
        int at = (int)(from * SR);
        Mode(o, at, f, 0.5f * amp, 0.010f, 0f); Mode(o, at, f * 2.3f, 0.55f * amp, 0.006f, 0f); Mode(o, at, f * 3.9f, 0.3f * amp, 0.004f, 0f);
        for (int i = 0; i < 50 && at + i < o.Length; i++) o[at + i] += r.N() * 0.28f * amp * (1f - i / 50f);
    }

    // ---------- zapowiedzi ----------

    /// Okazja: ołówek stuka w blat trzy razy, coraz wyżej. Ciepłe drewno z wybrzmieniem, nie sucha kreda.
    public static float[] HintGood()
    {
        float[] o = Buf(0.6f);
        float[] f = new float[] { 392f, 494f, 659f };
        for (int k = 0; k < 3; k++)
        {
            int at = (int)(k * 0.1f * SR);
            float a = 0.7f + 0.15f * k;
            Mode(o, at, f[k], 0.8f * a, 0.06f + 0.02f * k, 0f); Mode(o, at, f[k] * 0.5f, 0.35f * a, 0.03f, 0f); Mode(o, at, f[k] * 2.74f, 0.2f * a, 0.018f, 0f);
        }
        return Shot(o, 0.7f, 0.001f, 0.08f);
    }

    /// Zagrożenie: linijka puszczona z krawędzi ławki, brzęczy coraz niżej.
    public static float[] HintBad()
    {
        var r = new Rnd(2002);
        float[] o = Buf(0.95f);
        var b1 = new Svf(430f, 3f); var b2 = new Svf(980f, 4f); var lp = new Svf(2100f, 0.7f);
        float ph = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = MathF.Min(1f, t / 0.003f) * MathF.Exp(-t / 0.22f);
            ph += Tau * (72f + 58f * MathF.Exp(-t / 0.18f)) / SR;
            float s = MathF.Tanh(6f * e * (MathF.Sin(ph) - 0.25f)) * MathF.Min(1f, 1.6f * e);   // odbija się od blatu raz na okres
            b1.Step(s); b2.Step(s);
            lp.Step(s * 0.35f + b1.Bd * 0.9f + b2.Bd * 0.8f);
            o[i] = lp.Lo;
        }
        Puff(o, 0f, 0.001f, 0.008f, 900f, 1f, 0.7f, r);
        return Shot(o, 0.75f, 0.001f, 0.15f);
    }

    // ---------- telefon ----------

    /// Dzwonek: własna melodyjka na dwóch falach prostokątnych z głośniczka wielkości guzika, pod spodem wibracja na blacie.
    public static float[] PhoneLoop()
    {
        var r = new Rnd(2010);
        const float step = 0.105f;
        float[] tune = new float[] { 79, 83, 86, 83, 81, 84, 88, 84, 83, 86, 91, 91, 0, 90, 91, 0 };
        float[] low = new float[] { 67, 0, 67, 0, 69, 0, 69, 0, 71, 0, 67, 0, 62, 0, 67, 0 };
        float[] o = Buf(2.58f), v = Buf(2.58f);                // trzy pełne okresy wibracji
        for (int k = 0; k < tune.Length; k++)
        {
            int at = (int)(k * step * SR), n = (int)(step * 0.92f * SR);
            float a = 0f, b = 0f, fa = tune[k] > 0f ? Freq(tune[k]) / SR : 0f, fb = low[k] > 0f ? Freq(low[k]) / SR : 0f;
            for (int i = 0; i < n; i++)
            {
                float e = MathF.Min(1f, i / 60f) * MathF.Min(1f, (n - i) / 200f) * (1f - 0.35f * i / n);
                a += fa; if (a >= 1f) a -= 1f;
                b += fb; if (b >= 1f) b -= 1f;
                if (fa > 0f) o[at + i] += (a < 0.25f ? 0.75f : -0.25f) * e;
                if (fb > 0f) o[at + i] += (b < 0.5f ? 0.3f : -0.3f) * e;
            }
        }
        var hp = new Svf(620f, 0.8f); var lp = new Svf(3600f, 0.9f); var horn = new Svf(1700f, 1.5f);
        for (int i = 0; i < o.Length; i++) { hp.Step(o[i]); horn.Step(hp.Hi); lp.Step(hp.Hi * 0.7f + horn.Bd * 0.6f); o[i] = lp.Lo; }
        // silniczek 152 Hz i blat, który klekocze w połowie obrotów
        var d1 = new Svf(236f, 4f); var d2 = new Svf(610f, 3f);
        float ph = 0f, hit = 0f;
        for (int i = 0; i < v.Length; i++)
        {
            float t = (float)i / SR, u = t % 0.86f, g = Smooth(u / 0.03f) * Smooth((0.52f - u) / 0.04f);
            if (g <= 0f && hit < 0.001f) continue;
            ph += 152f / SR;
            if (ph >= 1f) { ph -= 1f; hit = r.U() < 0.6f ? r.R(0.5f, 1f) : 0.25f; }
            float x = (hit + 0.5f * MathF.Sin(Tau * ph)) * g;
            hit *= 0.93f;
            d1.Step(x); d2.Step(x);
            v[i] = d1.Bd * 1.3f + d2.Bd * 1.1f;
        }
        float ga = 0.62f / Peak(o), gv = 0.5f / Peak(v);
        for (int i = 0; i < o.Length; i++) o[i] = o[i] * ga + v[i] * gv;
        return Level(o, 0.15f);
    }

    // ---------- głosy ----------

    /// Mruknięcie z zamkniętymi ustami. 0: potakujące "yhm" (w górę), 1: zniecierpliwione (w dół).
    public static float[] Mhm(int v)
    {
        var r = new Rnd(2020 + v);
        float[] nose = new float[] { 270f, 1050f, 2250f }, hum = new float[] { 330f, 1180f, 2300f };
        float[] o = Buf(0.5f);
        Voice(o, 0f, 0.15f, 116f, 106f, hum, nose, 0.02f, 0.8f, r);
        Puff(o, 0.14f, 0.02f, 0.012f, 1100f, 1f, 0.05f, r);
        Voice(o, 0.185f, 0.27f, v == 0 ? 108f : 122f, v == 0 ? 142f : 94f, nose, nose, 0.03f, 1f, r);
        var lp = new Svf(1500f, 0.7f);
        for (int i = 0; i < o.Length; i++) { lp.Step(o[i]); o[i] = lp.Lo; }
        return Shot(o, 0.8f, 0.003f, 0.05f);
    }

    /// "Ał": samogłoska a przechodząca w u, wysokość opada.
    public static float[] Ow(int v)
    {
        var r = new Rnd(2030 + v);
        float[] a = new float[] { 760f, 1280f, 2550f }, u = new float[] { 390f, 800f, 2350f };
        float[] o = Buf(0.36f);
        Voice(o, 0f, v == 0 ? 0.3f : 0.23f, v == 0 ? 205f : 238f, v == 0 ? 138f : 160f, a, u, 0.05f, 1f, r);
        return Shot(o, 0.8f, 0.003f, 0.05f);
    }

    /// Czkawka: krótkie "hik" w górę, ucięte zwarciem krtani.
    public static float[] Hic()
    {
        var r = new Rnd(2040);
        float[] a = new float[] { 420f, 1900f, 2700f }, b = new float[] { 300f, 2250f, 2950f };
        float[] o = Buf(0.24f);
        Puff(o, 0f, 0.012f, 0.012f, 1500f, 1f, 0.5f, r);
        Voice(o, 0.015f, 0.085f, 210f, 400f, a, b, 0.12f, 1f, r);
        Mode(o, (int)(0.098f * SR), 160f, 0.12f, 0.02f, 0f); Mode(o, (int)(0.098f * SR), 420f, 0.12f, 0.01f, 0f);
        return Shot(o, 0.8f, 0.002f, 0.04f);
    }

    /// Pomruk sali po ciemku: dziewięć niezależnych bełkotów stłumionych do jednej masy.
    public static float[] Murmur()
    {
        int n = 4 * SR, fade = 11025;
        float[] x = new float[n + fade];
        for (int v = 0; v < 9; v++)
        {
            var r = new Rnd(2050 + v);
            var f1 = new Svf(450f, 4f); var f2 = new Svf(1100f, 6f);
            float ph = r.U(), f0 = r.R(98f, 215f), beat = 0f, am = 0f, goal = 0f, a = 450f, b = 1100f, ga = 450f, gb = 1100f;
            for (int i = 0; i < x.Length; i++)
            {
                if (beat <= 0f)
                {
                    // następna sylaba albo oddech
                    beat = r.R(0.11f, 0.24f) * SR; goal = r.U() < 0.22f ? 0f : r.R(0.35f, 1f);
                    ga = r.R(300f, 720f); gb = r.R(800f, 1900f); f0 *= r.R(0.94f, 1.065f);
                    if (f0 < 90f) f0 = 112f; else if (f0 > 230f) f0 = 196f;
                }
                beat--;
                if ((i & 63) == 0) { am += (goal - am) * 0.045f; a += (ga - a) * 0.05f; b += (gb - b) * 0.05f; f1.Set(a, 4f); f2.Set(b, 6f); }
                ph += f0 / SR; if (ph >= 1f) ph -= 1f;
                float g = Glottis(ph) * am;
                f1.Step(g); f2.Step(g);
                x[i] += f1.Bd + f2.Bd * 0.7f;
            }
        }
        var lp = new Svf(950f, 0.6f);
        for (int i = 0; i < x.Length; i++) { lp.Step(x[i]); x[i] = lp.Lo; }
        return Level(Seam(x, fade), 0.12f);
    }

    // ---------- drzwi, spóźniony, przeciąg ----------

    /// Drzwi, których nikt nie oliwił od otwarcia wydziału. v 0: długie otwieranie z klamką, 1: krótkie domykanie i zatrzask.
    public static float[] DoorCreak(int v)
    {
        var r = new Rnd(2100 + v);
        float[] o = Buf(v == 0 ? 1.45f : 0.95f);
        if (v == 0)
        {
            Click(o, 0f, 620f, 0.3f, r);
            Friction(o, 0.1f, 0.85f, 16f, 92f, 340f, 13f, 0.32f, 5f, r);
            Friction(o, 0.98f, 0.38f, 30f, 60f, 455f, 13f, -0.18f, 3f, r);
        }
        else
        {
            Friction(o, 0f, 0.5f, 22f, 70f, 430f, 13f, -0.25f, 6f, r);
            int at = (int)(0.56f * SR);
            Mode(o, at, 92f, 0.5f, 0.05f, 0f); Mode(o, at, 168f, 0.4f, 0.035f, 0f); Mode(o, at, 335f, 0.3f, 0.02f, 0f);
            Click(o, 0.575f, 780f, 0.3f, r);
        }
        return Shot(Room(o, 0.6f), 0.8f, 0.001f, 0.06f);
    }

    /// Trzask drzwi w przeciągu: skrzydło, futryna, echo korytarza.
    public static float[] DoorSlam()
    {
        var r = new Rnd(2110);
        float[] o = Buf(1.1f);
        float[] f = new float[] { 58f, 97f, 171f, 318f, 640f };
        float[] a = new float[] { 0.7f, 0.8f, 0.8f, 0.75f, 0.55f };
        float[] t = new float[] { 0.10f, 0.08f, 0.055f, 0.04f, 0.022f };
        for (int k = 0; k < 5; k++) { Mode(o, 0, f[k], a[k], t[k], 0f); Mode(o, (int)(0.064f * SR), f[k] * 1.06f, a[k] * 0.3f, t[k], 0f); }
        Puff(o, 0f, 0.001f, 0.026f, 760f, 0.6f, 2.6f, r);
        Puff(o, 0.03f, 0.03f, 0.19f, 330f, 0.8f, 0.5f, r);
        for (int k = 0; k < 9; k++) Mode(o, (int)((0.01f + 0.16f * r.U()) * SR), r.R(700f, 1900f), 0.09f * r.R(0.3f, 1f), 0.02f, 0f);
        return Shot(Room(o, 1f), 0.92f, 0.0004f, 0.2f);
    }

    /// Krok na palcach: miękka podeszwa, prawie bez obcasa.
    public static float[] Sneak(int v)
    {
        var r = new Rnd(2120 + v);
        float[] o = Buf(0.2f);
        Mode(o, 0, r.R(105f, 125f), 0.5f, 0.022f, 0f); Mode(o, 0, r.R(230f, 270f), 0.3f, 0.015f, 0f);
        Puff(o, 0f, 0.012f, 0.02f, 520f, 0.8f, 1f, r);
        Puff(o, 0.055f, 0.02f, 0.018f, 1150f, 1f, 0.3f, r);
        return Shot(o, 0.75f, 0.002f, 0.04f);
    }

    /// Pisk gumowej podeszwy na parkiecie.
    public static float[] Squeak(int v)
    {
        var r = new Rnd(2130 + v);
        float dur = v == 0 ? 0.15f : 0.1f, ph = 0f, wob = 0f;
        float[] o = Buf(dur + 0.03f);
        int n = (int)(dur * SR);
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n, e = MathF.Pow(MathF.Sin(MathF.PI * u), 0.6f);
            wob += (r.N() - wob) * 0.02f;
            ph += Tau * ((v == 0 ? 1080f : 1320f) * (1f + 0.42f * MathF.Sin(MathF.PI * u * 0.8f)) * (1f + wob)) / SR;
            o[i] = (MathF.Sin(ph) + 0.45f * MathF.Sin(2f * ph + 0.6f) + 0.2f * MathF.Sin(3f * ph)) * e * (0.75f + 0.25f * MathF.Sin(Tau * 95f * i / SR));
        }
        return Shot(o, 0.7f, 0.003f, 0.02f);
    }

    /// Szelest kartek porwanych przez wiatr.
    public static float[] PaperFlutter(int v)
    {
        var r = new Rnd(2140 + v);
        float[] o = Buf(1.05f);
        var p1 = new Svf(1250f, 1.1f); var p2 = new Svf(2100f, 1.4f); var lo = new Svf(620f, 0.9f); var lp = new Svf(2300f, 0.7f);
        float grain = 0f, beat = 0f, rate = 11f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, env = Smooth(t / 0.12f) * MathF.Exp(-MathF.Max(0f, t - 0.3f) / 0.24f);
            if ((i & 511) == 0) rate = r.R(8f, 17f);
            beat += rate / SR; if (beat >= 1f) beat -= 1f;
            float flap = MathF.Exp(-beat * 5f);
            if (r.U() < 0.002f + 0.012f * flap) grain = r.R(0.3f, 1.1f);
            grain *= 0.988f;
            float w = r.N() * (grain + 0.12f * flap);
            p1.Step(w); p2.Step(w); lo.Step(w);
            lp.Step(p1.Bd + p2.Bd * 0.5f + lo.Bd * 0.9f);
            o[i] = lp.Lo * env;
        }
        return Shot(o, 0.8f, 0.004f, 0.1f);
    }

    // ---------- radiowęzeł ----------

    /// Gong przed komunikatem: trzy blaszane tony, środkowy zawsze trochę nie stroi.
    public static float[] Gong()
    {
        float[] o = Buf(1.9f);
        float[] f = new float[] { 440f, 352f, 523f };
        for (int k = 0; k < 3; k++)
        {
            int at = (int)(k * 0.36f * SR);
            float t = k == 2 ? 0.42f : 0.26f;
            Mode(o, at, f[k], 0.7f, t, 0f); Mode(o, at, f[k] * 2.01f, 0.35f, t * 0.6f, 0f); Mode(o, at, f[k] * 2.98f, 0.25f, t * 0.4f, 0f); Mode(o, at, f[k] * 4.2f, 0.12f, t * 0.2f, 0f);
        }
        return Shot(o, 0.8f, 0.001f, 0.3f);
    }

    /// Szum starego wzmacniacza: przydźwięk sieci, syk i trzaski na kablu.
    public static float[] RadioCrackle()
    {
        var r = new Rnd(2210);
        int n = 3 * SR, fade = 8000;
        float[] x = new float[n + fade];
        var bp = new Svf(1300f, 0.7f);
        for (int i = 0; i < x.Length; i++) { bp.Step(r.N()); x[i] = bp.Bd * 0.10f; }
        float[] o = Seam(x, fade);
        for (int h = 2; h <= 9; h++) Tone(o, 50f * h, 0.02f / MathF.Sqrt(h), r.U() * Tau);
        for (int k = 0; k < 34; k++)
        {
            float[] g = Buf(0.012f);
            float f = r.R(500f, 1700f), a = r.U();
            Mode(g, 0, f, 1f, r.R(0.0008f, 0.002f), r.U());
            for (int i = 0; i < 24; i++) g[i] += r.N() * 0.6f * (1f - i / 24f);
            AddWrap(o, g, (int)(r.U() * (n - 1)), 0.15f + 0.6f * a * a * a);
        }
        return Level(o, 0.07f);
    }

    // ---------- prąd ----------

    /// Bezpiecznik: buczenie świetlówek zjeżdża w dół, na końcu przekaźnik i pustka.
    public static float[] PowerDown()
    {
        var r = new Rnd(2300);
        float[] o = Buf(0.95f);
        float ph = 0f, flick = 1f;
        var bz = new Svf(1900f, 2f);
        for (int i = 0; i < (int)(0.62f * SR); i++)
        {
            float t = (float)i / SR, k = Clamp01(t / 0.6f);
            if (i % 1764 == 0) flick = t > 0.05f && t < 0.24f && r.U() < 0.4f ? 0.25f : 1.2f;
            ph += Lerp(100f, 26f, k * k) / SR; if (ph >= 1f) ph -= 1f;
            float saw = 1f - 2f * ph, s = MathF.Tanh(1.5f * saw) * 0.5f + 0.5f * MathF.Sin(Tau * ph);
            bz.Step(saw);
            o[i] += (s * 1.1f + bz.Bd * 0.8f) * flick * (1f - k) * MathF.Min(1f, t / 0.01f);
        }
        int at = (int)(0.6f * SR);
        Mode(o, at, 128f, 0.7f, 0.05f, 0f); Mode(o, at, 296f, 0.6f, 0.025f, 0f); Mode(o, at, 710f, 0.4f, 0.012f, 0f);
        Click(o, 0.6f, 900f, 0.35f, r);
        return Shot(Room(o, 0.7f), 0.85f, 0.002f, 0.08f);
    }

    /// Powrót prądu: startery pstrykają, rury dzwonią i łapią jedna po drugiej.
    public static float[] PowerUp()
    {
        var r = new Rnd(2310);
        float[] o = Buf(1.5f);
        float[] at = new float[] { 0f, 0.17f, 0.26f, 0.52f, 0.60f, 0.86f };
        float[] len = new float[] { 0.05f, 0.03f, 0.12f, 0.04f, 0.15f, 0.62f };
        Mode(o, 0, 118f, 0.45f, 0.04f, 0f); Mode(o, 0, 270f, 0.35f, 0.02f, 0f);
        for (int k = 0; k < at.Length; k++)
        {
            int s = (int)(at[k] * SR), n = (int)(len[k] * SR);
            float f = r.R(1500f, 2100f);
            Mode(o, s, f, 0.2f, 0.05f, 0f); Mode(o, s, f * 1.52f, 0.11f, 0.03f, 0f);
            Puff(o, at[k], 0.001f, 0.004f, 1100f, 1f, 0.5f, r);
            for (int i = 0; i < n && s + i < o.Length; i++)
            {
                float p = i * 100f / SR; p -= MathF.Floor(p);
                o[s + i] += (1f - 2f * p) * 0.22f * MathF.Min(1f, i / 80f) * MathF.Min(1f, (n - i) / (k == 5 ? 20000f : 300f));
            }
        }
        var lp = new Svf(2600f, 0.7f);
        for (int i = 0; i < o.Length; i++) { lp.Step(o[i]); o[i] = lp.Lo; }
        return Shot(Room(o, 0.4f), 0.75f, 0.001f, 0.2f);
    }

    // ---------- gołąb ----------

    /// Lądowanie albo ucieczka: dziewięć uderzeń skrzydeł, coraz gęściej.
    public static float[] Wings()
    {
        var r = new Rnd(2400);
        float[] o = Buf(1.05f);
        float t = 0f;
        for (int k = 0; k < 9; k++)
        {
            float a = MathF.Sin(MathF.PI * (k + 1f) / 10.5f) * r.R(0.8f, 1.1f);
            Puff(o, t, 0.014f, 0.018f, r.R(640f, 860f), 0.8f, a, r);
            Puff(o, t + 0.01f, 0.012f, 0.012f, r.R(1700f, 2300f), 1f, a * 0.35f, r);
            Mode(o, (int)((t + 0.008f) * SR), r.R(82f, 100f), 0.35f * a, 0.018f, 0f);
            t += 0.118f - 0.005f * k + r.R(-0.008f, 0.008f);
        }
        return Shot(o, 0.8f, 0.003f, 0.08f);
    }

    /// Gruchanie: miękki ton z warkotem w gardle. v 0 trzy części, 1 dwie.
    public static float[] Coo(int v)
    {
        float[] at = v == 0 ? new float[] { 0f, 0.27f, 0.72f } : new float[] { 0f, 0.36f };
        float[] len = v == 0 ? new float[] { 0.2f, 0.42f, 0.3f } : new float[] { 0.3f, 0.5f };
        float[] f0 = v == 0 ? new float[] { 292f, 318f, 262f } : new float[] { 305f, 334f };
        float[] f1 = v == 0 ? new float[] { 330f, 272f, 232f } : new float[] { 282f, 244f };
        float[] o = Buf(1.1f);
        for (int k = 0; k < at.Length; k++)
        {
            int s = (int)(at[k] * SR), n = (int)(len[k] * SR);
            float ph = 0f, roll = 0f;
            for (int i = 0; i < n && s + i < o.Length; i++)
            {
                float u = (float)i / n, e = MathF.Pow(MathF.Sin(MathF.PI * u), 0.7f);
                ph += Tau * Lerp(f0[k], f1[k], u) / SR;
                roll += Lerp(27f, 19f, u) / SR; if (roll >= 1f) roll -= 1f;
                float am = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Cos(Tau * roll), 1.6f);
                o[s + i] += MathF.Tanh(1.5f * (MathF.Sin(ph) + 0.28f * MathF.Sin(2f * ph + 0.5f) + 0.1f * MathF.Sin(3f * ph))) * e * am;
            }
        }
        return Shot(o, 0.8f, 0.004f, 0.05f);
    }

    // ---------- kartkówka ----------

    /// Rozdarcie kartki na pół: gęstniejące pęknięcia włókien.
    public static float[] PaperTear()
    {
        var r = new Rnd(2500);
        float[] o = Buf(0.7f);
        var a = new Svf(1150f, 0.9f); var b = new Svf(2000f, 1.4f); var lp = new Svf(2500f, 0.7f);
        float hit = 0f;
        int n = (int)(0.6f * SR);
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n, e = Smooth(u / 0.08f) * Smooth((1f - u) / 0.07f) * (0.65f + 0.35f * MathF.Sin(MathF.PI * u * 3f + 0.4f));
            if (r.U() < 0.006f + 0.05f * u) hit = r.R(0.2f, 1f);
            hit *= 0.94f;
            if ((i & 63) == 0) { a.Set(850f + 750f * u, 0.9f); b.Set(1700f + 900f * u, 1.4f); }
            float w = r.N() * (0.18f + hit);
            a.Step(w); b.Step(w);
            lp.Step(a.Bd + b.Bd * 0.6f);
            o[i] = lp.Lo * e;
        }
        return Shot(o, 0.8f, 0.004f, 0.03f);
    }

    /// Kartka ląduje na ławce: krótkie szurnięcie i klepnięcie dłonią.
    public static float[] PaperDeal(int v)
    {
        var r = new Rnd(2510 + v);
        float[] o = Buf(0.32f);
        Puff(o, 0f, 0.05f, 0.022f, r.R(1300f, 1700f), 0.8f, 0.55f, r);
        float hit = r.R(0.085f, 0.11f);
        Puff(o, hit, 0.002f, 0.012f, 700f, 0.8f, 1f, r);
        Mode(o, (int)(hit * SR), r.R(150f, 185f), 0.5f, 0.022f, 0f); Mode(o, (int)(hit * SR), r.R(300f, 360f), 0.3f, 0.014f, 0f);
        return Shot(o, 0.75f, 0.004f, 0.05f);
    }

    // ---------- slajdy ----------

    /// Wentylator rzutnika: niski szum i łopatki. Nic powyżej 1.5 kHz, żeby kreda przechodziła górą.
    public static float[] FanLoop()
    {
        var r = new Rnd(2600);
        int n = 2 * SR, fade = 9000;
        float[] x = new float[n + fade];
        var p = new Pink(r); var lp = new Svf(620f, 0.7f); var bp = new Svf(980f, 1.6f);
        for (int i = 0; i < x.Length; i++) { float w = p.Next(); lp.Step(w); bp.Step(w); x[i] = lp.Lo + bp.Bd * 0.35f; }
        float[] o = Level(Seam(x, fade), 0.11f);
        Tone(o, 117f, 0.035f, 0.3f); Tone(o, 234f, 0.028f, 1f); Tone(o, 351f, 0.012f, 2f); Tone(o, 468.5f, 0.007f, 0f);
        return Level(o, 0.12f);
    }

    /// Zmiana slajdu: magazynek przeskakuje, szkiełko wpada na miejsce.
    public static float[] SlideClick()
    {
        var r = new Rnd(2610);
        float[] o = Buf(0.42f);
        Click(o, 0f, 340f, 0.7f, r);
        Puff(o, 0.02f, 0.04f, 0.03f, 760f, 1f, 0.35f, r);
        Mode(o, (int)(0.105f * SR), 210f, 0.9f, 0.026f, 0f); Mode(o, (int)(0.105f * SR), 455f, 0.6f, 0.018f, 0f);
        Click(o, 0.105f, 520f, 0.9f, r);
        Click(o, 0.19f, 430f, 0.45f, r);
        var lp = new Svf(2400f, 0.7f);
        for (int i = 0; i < o.Length; i++) { lp.Step(o[i]); o[i] = lp.Lo; }
        return Shot(o, 0.8f, 0.0005f, 0.06f);
    }

    // ---------- czajnik ----------

    /// Woda przed wrzeniem: szum z dna. Głośność i wysokość prowadzi dyrektor.
    public static float[] KettleHiss()
    {
        var r = new Rnd(2700);
        int n = 3 * SR, fade = 9000;
        float[] x = new float[n + fade];
        var p = new Pink(r); var a = new Svf(820f, 0.8f); var b = new Svf(240f, 1f); var c = new Svf(1750f, 1.2f);
        float am = 1f, goal = 1f;
        for (int i = 0; i < x.Length; i++)
        {
            if (i % 1100 == 0) goal = r.R(0.8f, 1.15f);
            am += (goal - am) * 0.003f;
            float w = p.Next();
            a.Step(w); b.Step(w); c.Step(w);
            x[i] = (a.Bd * 1.1f + b.Bd * 0.8f + c.Bd * 0.5f) * am;
        }
        return Level(Seam(x, fade), 0.13f);
    }

    /// Wrzątek: duże bąble i brzęcząca pokrywka.
    public static float[] KettleBoil()
    {
        var r = new Rnd(2710);
        int n = 3 * SR;
        float[] o = new float[n];
        for (int k = 0; k < 190; k++)
        {
            float f = r.R(150f, 520f), len = r.R(0.03f, 0.085f), a = r.U(), ph = 0f;
            float[] g = Buf(len);
            for (int i = 0; i < g.Length; i++)
            {
                float u = (float)i / g.Length;
                ph += Tau * f * (1f + 0.9f * u * u) / SR;
                g[i] = (MathF.Sin(ph) + 0.25f * MathF.Sin(2f * ph)) * MathF.Min(1f, u * 7f) * (1f - u) * (1f - u);
            }
            AddWrap(o, g, (int)(r.U() * (n - 1)), 0.15f + 0.85f * a * a);
        }
        for (int k = 0; k < 26; k++)
        {
            float[] g = Buf(0.05f);
            Mode(g, 0, r.R(1150f, 1420f), 0.10f, 0.008f, 0f); Mode(g, 0, r.R(1900f, 2300f), 0.05f, 0.005f, 0f);
            AddWrap(o, g, (int)(r.U() * (n - 1)), r.R(0.3f, 1f));
        }
        return Level(o, 0.13f);
    }

    /// Wyłącznik czajnika odskakuje.
    public static float[] KettleOff()
    {
        var r = new Rnd(2720);
        float[] o = Buf(0.3f);
        Click(o, 0f, 690f, 1f, r);
        Mode(o, 0, 235f, 0.7f, 0.03f, 0f);
        Click(o, 0.045f, 560f, 0.45f, r);
        Puff(o, 0.05f, 0.03f, 0.05f, 900f, 0.8f, 0.12f, r);
        return Shot(o, 0.85f, 0.0003f, 0.05f);
    }

    // ---------- czujnik dymu ----------

    /// Pojedyncze pik. Tempo i wysokość rosną z SensorHeat (PitchScale).
    public static float[] Beep()
    {
        float[] o = Buf(0.095f);
        int n = (int)(0.085f * SR);
        for (int i = 0; i < n; i++)
        {
            float e = MathF.Min(1f, i / 130f) * MathF.Min(1f, (n - i) / 500f), t = Tau * 1480f * i / SR;
            o[i] = (MathF.Sin(t) + 0.18f * MathF.Sin(2f * t) + 0.12f * MathF.Sin(3f * t)) * e;
        }
        return Shot(o, 0.7f, 0f, 0.004f);
    }

    /// Alarm: sekunda dwutonowej syrenki z plastikowego pudełka.
    public static float[] Siren()
    {
        float[] o = Buf(1.05f);
        float ph = 0f;
        int n = SR;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR, w = MathF.Tanh(4f * MathF.Sin(Tau * 4f * t));
            ph += Tau * (1180f + 260f * w) / SR;
            o[i] = MathF.Tanh(2.2f * MathF.Sin(ph)) * MathF.Min(1f, t / 0.004f) * MathF.Min(1f, (1f - t) / 0.06f) * (0.9f + 0.1f * w);
        }
        var lp = new Svf(5200f, 0.7f);
        for (int i = 0; i < o.Length; i++) { lp.Step(o[i]); o[i] = lp.Lo; }
        return Shot(Room(o, 0.5f), 0.85f, 0f, 0.03f);
    }

    // ---------- odpowiedź ustna ----------

    /// Napięte tik-tak: nisko, na drewnie i skórze, inaczej niż zegar nad tablicą.
    public static float[] Tock(int v)
    {
        var r = new Rnd(2800 + v);
        float d = v == 0 ? 1f : 0.79f;
        float[] o = Buf(0.22f);
        Mode(o, 0, 520f * d, 0.8f, 0.030f, 0f); Mode(o, 0, 1210f * d, 0.3f, 0.012f, 0f); Mode(o, 0, 104f * d, 0.8f, 0.045f, 0f);
        Puff(o, 0f, 0.001f, 0.005f, 900f, 1f, 0.4f, r);
        return Shot(o, 0.8f, 0.0008f, 0.05f);
    }

    /// Dobra odpowiedź: dwa dzwoneczki w górę.
    public static float[] Ding()
    {
        float[] o = Buf(1.2f);
        Chime(o, 0, Freq(83f), 0.45f, 0.18f);
        Chime(o, (int)(0.11f * SR), Freq(88f), 0.6f, 0.34f);
        AddWrap(o, Pluck(64f, 0.16f, 0.6f, 0.5f, 21), (int)(0.11f * SR), 0.35f);
        return Shot(o, 0.75f, 0.001f, 0.3f);
    }

    /// Smutny puzonik: trzy nuty w dół, ostatnia się rozpływa.
    public static float[] SadBone()
    {
        var r = new Rnd(2820);
        float[] at = new float[] { 0f, 0.27f, 0.54f }, len = new float[] { 0.23f, 0.23f, 0.75f }, m = new float[] { 58f, 56f, 53f };
        float[] o = Buf(1.4f);
        for (int k = 0; k < 3; k++)
        {
            int s = (int)(at[k] * SR), n = (int)(len[k] * SR);
            float ph = 0f, f = Freq(m[k]);
            var wah = new Svf(500f, 2.4f); var body = new Svf(1150f, 1.4f);
            for (int i = 0; i < n && s + i < o.Length; i++)
            {
                float t = (float)i / SR, u = (float)i / n;
                float slide = k == 2 ? 1f - 0.09f * Smooth((u - 0.35f) / 0.65f) : 1f - 0.012f * MathF.Exp(-t / 0.03f);
                float vib = k == 2 ? 1f + 0.018f * Smooth(u * 3f) * MathF.Sin(Tau * 5.4f * t) : 1f;
                ph += f * slide * vib / SR; if (ph >= 1f) ph -= 1f;
                float e = MathF.Min(1f, t / 0.025f) * MathF.Min(1f, (1f - u) * (k == 2 ? 2.2f : 6f));
                if ((i & 31) == 0) wah.Set(k == 2 ? 420f + 520f * MathF.Abs(MathF.Sin(MathF.PI * 2.7f * t)) : 380f + 620f * MathF.Sin(MathF.PI * u), 2.4f);
                float x = (1f - 2f * ph) * 0.6f + 0.02f * r.N();
                wah.Step(x); body.Step(x);
                o[s + i] += (wah.Lo * 0.8f + body.Bd * 0.35f) * e;
            }
        }
        return Shot(o, 0.8f, 0.002f, 0.08f);
    }

    /// Dym w ustach przy odpowiedzi: parsknięcie wargami i zdradzieckie "puff".
    public static float[] Snort()
    {
        var r = new Rnd(2830);
        float[] o = Buf(0.8f);
        var lip = new Svf(330f, 1.4f); var air = new Svf(1500f, 0.8f);
        int n = (int)(0.3f * SR);
        float ph = 0f, hit = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n, e = MathF.Min(1f, u * 14f) * (1f - u);
            ph += Lerp(44f, 25f, u) / SR; if (ph >= 1f) { ph -= 1f; hit = r.R(0.7f, 1f); }
            hit *= 0.9975f;
            float x = r.N() * (0.15f + hit) + hit * 0.5f;
            lip.Step(x); air.Step(x);
            o[i] += (lip.Bd * 2.6f + air.Bd * 1.1f) * e;
        }
        Puff(o, 0.24f, 0.05f, 0.09f, 520f, 0.8f, 1.2f, r);
        Puff(o, 0.24f, 0.04f, 0.06f, 1500f, 0.8f, 0.35f, r);
        return Shot(o, 0.85f, 0.001f, 0.08f);
    }

    // ---------- spluwka i saszetki ----------

    /// Rurka wędruje do ust.
    public static float[] TubeUp()
    {
        var r = new Rnd(2900);
        float[] o = Buf(0.24f);
        Puff(o, 0f, 0.07f, 0.02f, 780f, 0.9f, 0.5f, r);
        Click(o, 0.125f, 820f, 0.45f, r);
        Mode(o, (int)(0.125f * SR), 640f, 0.3f, 0.025f, 0f);
        return Shot(o, 0.7f, 0.004f, 0.04f);
    }

    /// "Pfft": krótkie dmuchnięcie przez rurkę, słychać jej długość.
    public static float[] Pfft()
    {
        var r = new Rnd(2910);
        float[] o = Buf(0.26f);
        var t1 = new Svf(890f, 5f); var t2 = new Svf(1760f, 6f); var t3 = new Svf(2650f, 6f); var br = new Svf(1300f, 0.6f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = MathF.Min(1f, t / 0.004f) * (t < 0.03f ? 1f : MathF.Exp(-(t - 0.03f) / 0.03f)), w = r.N();
            t1.Step(w); t2.Step(w); t3.Step(w); br.Step(w);
            o[i] = (t1.Bd * 1.3f + t2.Bd * 0.9f + t3.Bd * 0.5f + br.Bd * 0.5f) * e;
        }
        Mode(o, 0, 210f, 0.8f, 0.018f, 0f); Mode(o, 0, 445f, 0.5f, 0.012f, 0f);
        return Shot(o, 0.85f, 0.0008f, 0.04f);
    }

    /// Kulka w ścianę: 0 suche "tik", 1 mokry plask, 2 plask i odklejenie. Tłumione, żeby nie wyszła kropka kredą.
    public static float[] PelletWall(int v)
    {
        var r = new Rnd(2920 + v);
        float[] o = Buf(0.24f);
        if (v == 0) { Mode(o, 0, 610f, 0.8f, 0.012f, 0f); Mode(o, 0, 1130f, 0.4f, 0.007f, 0f); Puff(o, 0f, 0.0008f, 0.004f, 1100f, 1f, 0.8f, r); }
        else
        {
            Puff(o, 0f, 0.0012f, 0.010f, 850f, 0.8f, 1.4f, r);
            Mode(o, 0, 245f, 0.7f, 0.018f, 0f); Mode(o, 0, 520f, 0.4f, 0.010f, 0f);
            if (v == 2) Puff(o, 0.075f, 0.004f, 0.007f, 1300f, 2f, 0.4f, r);
        }
        return Shot(o, 0.8f, 0.0005f, 0.03f);
    }

    /// Kulka w człowieka: krótkie, mięsiste "pac".
    public static float[] Pac()
    {
        var r = new Rnd(2930);
        float[] o = Buf(0.18f);
        Mode(o, 0, 178f, 0.9f, 0.022f, 0f); Mode(o, 0, 372f, 0.6f, 0.014f, 0f);
        Puff(o, 0f, 0.001f, 0.011f, 1050f, 0.8f, 1.6f, r);
        return Shot(o, 0.85f, 0.0005f, 0.03f);
    }

    /// Gwiazdki wokół głowy kapusia: dzwoneczki krążą i gasną.
    public static float[] Stars()
    {
        float[] o = Buf(1.6f);
        float[] m = new float[] { 95f, 91f, 93f, 88f, 95f, 91f, 93f, 86f };
        for (int k = 0; k < m.Length; k++) Chime(o, (int)(k * 0.115f * SR), Freq(m[k]), 0.5f * (1f - 0.085f * k), 0.11f + 0.012f * k);
        for (int i = 0; i < o.Length; i++) o[i] *= 0.78f + 0.22f * MathF.Sin(Tau * 6.5f * i / SR);
        return Shot(o, 0.7f, 0.001f, 0.3f);
    }

    /// Czoło ląduje na zeszycie.
    public static float[] HeadThud()
    {
        var r = new Rnd(2950);
        float[] o = Buf(0.4f);
        Mode(o, 0, 78f, 1f, 0.05f, 0f); Mode(o, 0, 142f, 0.8f, 0.036f, 0f); Mode(o, 0, 268f, 0.5f, 0.02f, 0f);
        Puff(o, 0f, 0.002f, 0.016f, 480f, 0.8f, 1.2f, r);
        Puff(o, 0.01f, 0.02f, 0.04f, 1200f, 0.8f, 0.18f, r);
        return Shot(o, 0.88f, 0.0008f, 0.06f);
    }

    /// Chrapanie w pętli: wdech z klekotem podniebienia, przerwa, wydech z leciutkim gwizdem.
    public static float[] SnoreLoop()
    {
        var r = new Rnd(2960);
        float[] o = Buf(3.4f);
        var a = new Svf(290f, 2.5f); var b = new Svf(780f, 3f); var c = new Svf(1450f, 1.5f);
        float ph = 0f, hit = 0f, wh = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, u = t / 1.25f, w = (t - 1.75f) / 1.2f, x = 0f;
            if (u < 1f)
            {
                float e = MathF.Pow(MathF.Sin(MathF.PI * u), 0.8f);
                ph += Lerp(26f, 41f, u) / SR; if (ph >= 1f) { ph -= 1f + 0.12f * r.N(); hit = r.R(0.6f, 1f) * e; }
                hit *= 0.9955f;
                x = hit * (0.6f + 0.5f * r.N()) + 0.05f * e * r.N();
            }
            a.Step(x); b.Step(x); c.Step(w > 0f && w < 1f ? r.N() : 0f);
            float s = a.Bd * 1.4f + b.Bd * 0.8f;
            if (w > 0f && w < 1f)
            {
                float e = MathF.Sin(MathF.PI * w);
                wh += Tau * (980f - 260f * w + 14f * MathF.Sin(Tau * 6f * t)) / SR;
                s += c.Bd * 0.09f * e + MathF.Sin(wh) * 0.035f * e * e;
            }
            o[i] = s;
        }
        return Level(o, 0.12f);
    }

    /// Prowadzący dostał kulką: krótkie, zdumione cięcie orkiestry.
    public static float[] Busted()
    {
        float[] o = Buf(1.1f);
        float[] hit = Buf(1.0f);
        Chord(o, new float[] { 45f, 57f, 60f, 63f, 66f }, 1.6f, 0.008f, 0.11f, 0f);
        Chord(hit, new float[] { 44f, 56f, 59f, 62f, 68f }, 2f, 0.008f, 0.26f, 9f);
        AddWrap(o, hit, (int)(0.15f * SR), 1f);
        Mode(o, (int)(0.15f * SR), 82f, 0.7f, 0.09f, 0f);
        return Shot(o, 0.85f, 0.0008f, 0.25f);
    }

    /// Pudełko saszetek: wieczko odskakuje, zawartość szurnie, wieczko wraca.
    public static float[] Tin()
    {
        var r = new Rnd(2980);
        float[] o = Buf(0.42f);
        Click(o, 0f, 1050f, 0.8f, r);
        Mode(o, 0, 1720f, 0.25f, 0.03f, 0f); Mode(o, 0, 420f, 0.4f, 0.015f, 0f);
        Puff(o, 0.05f, 0.03f, 0.03f, 1500f, 0.9f, 0.3f, r);
        Click(o, 0.22f, 880f, 1f, r);
        Mode(o, (int)(0.22f * SR), 350f, 0.6f, 0.018f, 0f); Mode(o, (int)(0.22f * SR), 1480f, 0.2f, 0.025f, 0f);
        return Shot(o, 0.8f, 0.0004f, 0.05f);
    }

    // ---------- egzamin ----------

    /// Telefon na kolanach. v 0-1: wyjęty z kieszeni (szelest, na końcu stuk o kolano), 2-3: schowany (stuk, potem szelest).
    public static float[] PhoneCloth(int v)
    {
        var r = new Rnd(3200 + v);
        bool away = v >= 2;
        float[] o = Buf(away ? 0.30f : 0.34f);
        float lead = away ? 0.03f : 0f, knee = away ? 0.004f : r.R(0.185f, 0.21f);
        for (int k = 0; k < 4; k++)
            Puff(o, lead + k * (away ? 0.03f : 0.04f) + r.R(0f, 0.015f), r.R(0.018f, 0.036f), r.R(0.011f, 0.02f), r.R(750f, 1600f), 0.8f, r.R(0.4f, 0.85f), r);
        int at = (int)(knee * SR);
        float a = away ? 0.3f : 0.42f;
        Mode(o, at, r.R(122f, 145f), a, 0.020f, 0f); Mode(o, at, r.R(285f, 330f), 0.5f * a, 0.011f, 0f);
        Puff(o, knee, 0.002f, 0.008f, 480f, 0.8f, a, r);
        var lp = new Svf(1900f, 0.7f);                                    // dżins, nie celofan
        for (int i = 0; i < o.Length; i++) { lp.Step(o[i]); o[i] = lp.Lo; }
        return Shot(o, 0.7f, 0.004f, 0.04f);
    }

    /// Odpowiedź doszła: dwa krótkie "bzz" na udzie. Bez melodyjki i bez klekotu o blat, żeby nie pomylić z czyimś dzwonkiem.
    public static float[] Buzz()
    {
        var r = new Rnd(3210);
        float[] o = Buf(0.42f);
        var b1 = new Svf(350f, 1.6f); var b2 = new Svf(690f, 2f); var lp = new Svf(1300f, 0.7f);
        float ph = 0f, hit = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, u = t < 0.215f ? t : t - 0.215f;
            float g = Smooth(u / 0.02f) * Smooth((0.14f - u) / 0.03f);
            ph += (150f + 20f * g) / SR;                                  // silniczek rozpędza się i staje
            if (ph >= 1f) { ph -= 1f; hit = r.R(0.2f, 0.7f); }
            hit *= 0.975f;
            float x = (MathF.Tanh(4f * (MathF.Sin(Tau * ph) + 0.35f)) + hit * r.N()) * g;   // harmoniczne, żeby było słychać z głośników laptopa
            b1.Step(x); b2.Step(x);
            lp.Step(x * 0.3f + b1.Bd * 1.1f + b2.Bd * 1.3f);
            o[i] = lp.Lo;
        }
        return Shot(o, 0.8f, 0.002f, 0.02f);
    }

    /// Ktoś po drugiej stronie czatu pisze odpowiedź: opuszka na szkle, stłumiona, bez syku.
    public static float[] TypeTick(int v)
    {
        var r = new Rnd(3220 + v);
        float[] o = Buf(0.07f);
        float f = r.R(540f, 690f);
        Mode(o, 0, f, 0.7f, 0.009f, 0f); Mode(o, 0, f * 2.1f, 0.2f, 0.005f, 0f); Mode(o, 0, 195f, 0.35f, 0.011f, 0f);
        Puff(o, 0f, 0.0015f, 0.003f, 950f, 1f, 0.3f, r);
        return Shot(o, 0.7f, 0.0008f, 0.02f);
    }

    /// Krzyżyk na arkuszu: dwa suche "szur" długopisu. Celowo nisko, nic powyżej 1.5 kHz: ma nie przypominać kredy.
    public static float[] PenCross()
    {
        var r = new Rnd(3230);
        float[] o = Buf(0.30f);
        var a = new Svf(430f, 0.9f); var b = new Svf(880f, 1f); var l1 = new Svf(1200f, 0.7f); var l2 = new Svf(1200f, 0.7f);
        float grain = 0.8f, goal = 0.8f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = 0.85f * Bump(t, 0.065f, 0.027f) + Bump(t, 0.2f, 0.034f);
            if (i % 260 == 0) goal = r.R(0.5f, 1.1f);                     // włókna papieru
            grain += (goal - grain) * 0.02f;
            float w = r.N() * grain;
            a.Step(w); b.Step(w);
            l1.Step(a.Bd + b.Bd * 0.7f); l2.Step(l1.Lo);
            o[i] = l2.Lo * e;
        }
        return Shot(o, 0.7f, 0.006f, 0.03f);
    }

    /// Arkusz oddany: długopis ląduje na blacie i dobija dwa razy, kartka jedzie po ławce.
    public static float[] PaperIn()
    {
        var r = new Rnd(3240);
        float[] o = Buf(0.9f);
        float[] at = new float[] { 0f, 0.075f, 0.118f }, amp = new float[] { 1f, 0.42f, 0.22f };
        for (int k = 0; k < at.Length; k++)
        {
            int s = (int)(at[k] * SR);
            Mode(o, s, 415f + 20f * k, 0.6f * amp[k], 0.016f, 0f); Mode(o, s, 930f + 35f * k, 0.32f * amp[k], 0.009f, 0f); Mode(o, s, 148f, 0.45f * amp[k], 0.022f, 0f);
            Puff(o, at[k], 0.001f, 0.004f, 1000f, 1f, 0.4f * amp[k], r);
        }
        Puff(o, 0.21f, 0.15f, 0.055f, 780f, 0.7f, 0.75f, r);
        Puff(o, 0.23f, 0.14f, 0.045f, 1550f, 0.9f, 0.3f, r);
        return Shot(o, 0.75f, 0.0008f, 0.08f);
    }

    // ---------- sklepik ----------

    /// Dzwonek nad drzwiami: dwa mosiężne dzwoneczki na sprężynie.
    public static float[] ShopBell()
    {
        var r = new Rnd(3000);
        float[] o = Buf(1.5f);
        float[] at = new float[] { 0f, 0.075f, 0.16f, 0.27f, 0.41f, 0.58f };
        for (int k = 0; k < at.Length; k++)
        {
            float f = k % 2 == 0 ? 1865f : 2217f, a = 0.6f * MathF.Pow(0.74f, k) * r.R(0.85f, 1.1f);
            int s = (int)(at[k] * SR);
            Mode(o, s, f, a, 0.24f, 0f); Mode(o, s, f * 1.006f, a * 0.5f, 0.2f, 0f); Mode(o, s, f * 2.42f, a * 0.4f, 0.09f, 0f); Mode(o, s, f * 3.9f, a * 0.15f, 0.04f, 0f);
        }
        return Shot(o, 0.7f, 0.0008f, 0.3f);
    }

    /// Kasa: klawisz, zapadka, dzwonek, szuflada z drobnymi.
    public static float[] Cash()
    {
        var r = new Rnd(3010);
        float[] o = Buf(1.3f);
        Click(o, 0f, 480f, 0.7f, r); Click(o, 0.05f, 620f, 0.5f, r);
        for (int k = 0; k < 5; k++) Click(o, 0.085f + k * 0.017f, 900f + 60f * k, 0.25f, r);
        int b = (int)(0.18f * SR);
        Mode(o, b, 2093f, 0.8f, 0.26f, 0f); Mode(o, b, 2103f, 0.4f, 0.24f, 0f); Mode(o, b, 4980f, 0.3f, 0.08f, 0f);
        Puff(o, 0.24f, 0.09f, 0.03f, 420f, 0.9f, 0.7f, r);
        int d = (int)(0.37f * SR);
        Mode(o, d, 128f, 0.9f, 0.04f, 0f); Mode(o, d, 310f, 0.5f, 0.02f, 0f);
        for (int k = 0; k < 11; k++)
        {
            int s = (int)((0.375f + 0.24f * r.U() * r.U()) * SR);
            float f = r.R(3100f, 5600f);
            Mode(o, s, f, 0.16f * r.R(0.4f, 1f), 0.025f, 0f); Mode(o, s, f * 1.37f, 0.08f, 0.015f, 0f);
        }
        return Shot(o, 0.8f, 0.0005f, 0.25f);
    }

    /// Odmowa: pani dwa razy stuka knykciem w ladę.
    public static float[] Knock()
    {
        var r = new Rnd(3020);
        float[] o = Buf(0.42f);
        for (int k = 0; k < 2; k++)
        {
            int s = (int)(k * 0.15f * SR); float a = k == 0 ? 0.8f : 1f;
            Mode(o, s, 164f, 0.9f * a, 0.035f, 0f); Mode(o, s, 322f, 0.8f * a, 0.026f, 0f); Mode(o, s, 655f, 0.4f * a, 0.014f, 0f);
            Puff(o, k * 0.15f, 0.001f, 0.005f, 800f, 1f, 0.7f * a, r);
        }
        return Shot(o, 0.8f, 0.0006f, 0.06f);
    }

    /// Kot na ladzie. Na początku i końcu oddechu cisza, więc pętla nie trzaska.
    public static float[] PurrLoop()
    {
        var r = new Rnd(3030);
        float[] o = Buf(2.7f);
        var a = new Svf(170f, 1.6f); var b = new Svf(390f, 2f); var c = new Svf(850f, 1.5f);
        float ph = 0f, hit = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, u = t < 1.25f ? t / 1.25f : (t - 1.25f) / 1.45f, e = MathF.Pow(MathF.Sin(MathF.PI * Clamp01(u)), 0.45f) * (t < 1.25f ? 0.8f : 1f);
            ph += (t < 1.25f ? 27f : 23.5f) / SR;
            if (ph >= 1f) { ph -= 1f; hit = r.R(0.75f, 1f); }
            hit *= 0.9972f;
            float x = hit * (0.5f + 0.9f * r.N()) * e;
            a.Step(x); b.Step(x); c.Step(x);
            o[i] = (a.Bd * 1.2f + b.Bd * 0.8f + c.Bd * 0.25f) * e;
        }
        return Level(o, 0.13f);
    }

    const int LoungeBeat = 21600;                       // ćwierćnuta przy 122.5 BPM, równo w próbkach

    /// Muzyczka z radia na ladzie: własna bossa, 8 taktów w F-dur. Kontrabas, gitara, wibrafon, szmer grzechotki i szum fal średnich.
    public static float[] Lounge()
    {
        var r = new Rnd(3100);
        int n = 32 * LoungeBeat;
        float[] o = new float[n];
        float[] root = new float[] { 41, 38, 43, 48, 45, 38, 46, 48 };
        float[] fifth = new float[] { 48, 45, 50, 43, 40, 45, 41, 43 };
        float[] ch = new float[] {
            57, 60, 64, 67,   57, 60, 64, 65,   58, 62, 65, 69,   58, 62, 64, 69,
            55, 60, 64, 67,   54, 60, 63, 69,   55, 61, 65, 67,   58, 62, 65, 67 };
        float[] clave = new float[] { 0f, 1.5f, 3f, 5f, 6.5f };        // dwa takty
        // takt, ćwierćnuta, nuta, siła
        float[] tune = new float[] {
            0, 0.5f, 76, 0.6f,  0, 1f, 79, 0.8f,   0, 2.5f, 76, 0.7f,
            1, 0f, 77, 0.8f,    1, 1.5f, 76, 0.6f, 1, 2f, 72, 0.8f,
            2, 0.5f, 74, 0.6f,  2, 1f, 77, 0.8f,   2, 2.5f, 81, 0.8f,
            3, 0f, 79, 0.8f,    3, 1.5f, 76, 0.6f, 3, 2.5f, 74, 0.7f,
            4, 0.5f, 76, 0.6f,  4, 1f, 79, 0.8f,   4, 2.5f, 84, 0.8f,
            5, 0f, 81, 0.8f,    5, 1.5f, 78, 0.6f, 5, 2.5f, 75, 0.7f,
            6, 0f, 77, 0.8f,    6, 1.5f, 73, 0.6f, 6, 2f, 70, 0.8f,
            7, 0.5f, 72, 0.6f,  7, 1f, 74, 0.8f,   7, 2.5f, 67, 0.5f };
        float[][] bass = new float[128][], gtr = new float[128][], vib = new float[128][];
        for (int b = 0; b < 8; b++)
        {
            int bar = b * 4 * LoungeBeat;
            for (int k = 0; k < 4; k++)
            {
                int m = (int)(k == 1 || k == 2 ? fifth[b] : root[b]);
                if (k == 3) m = (int)root[(b + 1) % 8];                // wyprzedzenie następnego akordu
                if (bass[m] == null) bass[m] = Pluck(m, 0.34f, 0.62f, 0.8f, 31);
                float at = k == 0 ? 0f : k == 1 ? 1.5f : k == 2 ? 2f : 3.5f;
                AddWrap(o, bass[m], bar + (int)(at * LoungeBeat), k == 0 ? 0.75f : k == 2 ? 0.7f : 0.42f);
            }
        }
        for (int two = 0; two < 4; two++)
            for (int k = 0; k < clave.Length; k++)
            {
                int bar = two * 2 + (clave[k] >= 4f ? 1 : 0);
                float hit = r.R(0.8f, 1f);
                for (int v = 0; v < 4; v++)
                {
                    int m = (int)ch[bar * 4 + v];
                    if (gtr[m] == null) gtr[m] = Pluck(m, 0.26f, 0.5f, 0.55f, 32);
                    AddWrap(o, gtr[m], (int)((two * 8 + clave[k]) * LoungeBeat) + v * 260, 0.20f * hit);
                }
            }
        for (int i = 0; i < tune.Length; i += 4)
        {
            int m = (int)tune[i + 2];
            if (vib[m] == null)
            {
                vib[m] = Buf(1.5f);
                Mode(vib[m], 0, Freq(m), 1f, 0.42f, 0f); Mode(vib[m], 0, Freq(m) * 3.98f, 0.16f, 0.09f, 0f);
                for (int j = 0; j < vib[m].Length; j++)
                    vib[m][j] *= (0.82f + 0.18f * MathF.Sin(Tau * 5.6f * j / SR)) * MathF.Min(1f, j / 90f) * MathF.Min(1f, (vib[m].Length - j) / 3000f);
            }
            AddWrap(o, vib[m], (int)((tune[i] * 4f + tune[i + 1]) * LoungeBeat), tune[i + 3] * 0.36f);
        }
        for (int k = 0; k < 64; k++)
        {
            float[] g = Buf(0.075f);
            Puff(g, 0f, 0.022f, 0.012f, 3600f, 0.9f, 1f, r);
            AddWrap(o, g, k * LoungeBeat / 2, k % 2 == 0 ? 0.05f : k % 8 == 3 ? 0.10f : 0.075f);
        }
        // Głośniczek radia. Pierwszy obieg tylko rozpędza filtry, więc koniec pętli trafia w początek.
        var hp = new Svf(135f, 0.75f); var lp = new Svf(3900f, 0.75f); var box = new Svf(430f, 1.1f);
        float gain = 0.7f / Peak(o);
        for (int i = n - 6000; i < n; i++) { hp.Step(o[i] * gain); box.Step(hp.Hi); lp.Step(MathF.Tanh(1.25f * (hp.Hi + box.Bd * 0.25f))); }
        for (int i = 0; i < n; i++) { hp.Step(o[i] * gain); box.Step(hp.Hi); lp.Step(MathF.Tanh(1.25f * (hp.Hi + box.Bd * 0.25f))); o[i] = lp.Lo; }
        int fade = 4000;
        float[] air = new float[3 * LoungeBeat + fade];
        var band = new Svf(2300f, 0.6f);
        for (int i = 0; i < air.Length; i++) { band.Step(r.N()); air[i] = band.Bd; }
        air = Level(Seam(air, fade), 0.010f);
        for (int i = 0; i < n; i++) o[i] += air[i % air.Length];
        return Level(o, 0.13f);
    }
}
