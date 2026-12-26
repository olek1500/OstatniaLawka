using System;
using static OstatniaLawka.Synth;
using static OstatniaLawka.SynthEvents;

namespace OstatniaLawka;

/// Próbki Wigilii, szatni i sceny otwarcia: termos, kubeczki, kolęda, zapasy z blondynem i Kukirin na śniegu. Czysta matematyka, liczona w tle razem z resztą.
public static class SynthParty
{
    static readonly float[] A = { 780f, 1300f, 2600f }, E = { 600f, 1800f, 2600f }, I = { 330f, 2150f, 2850f }, O = { 560f, 950f, 2500f }, U = { 380f, 790f, 2350f }, M = { 280f, 1060f, 2300f };

    // ---------- termos i kubeczki ----------

    /// Wódka leci z termosu do kubeczka, w pętli: bulgot szyjki i plusk pod spodem. Wysokość rośnie z poziomem w kubeczku.
    public static float[] Pour()
    {
        var r = new Rnd(5200);
        int n = 2 * SR, fade = 6000;
        float[] x = new float[n + fade];
        var body = new Svf(760f, 3.2f); var top = new Svf(2100f, 1.4f); var air = new Svf(4300f, 0.8f);
        float am = 1f, goal = 1f;
        for (int i = 0; i < x.Length; i++)
        {
            if (i % 700 == 0) goal = r.R(0.65f, 1.15f);
            am += (goal - am) * 0.006f;
            if ((i & 63) == 0) body.Set(760f * (0.92f + 0.12f * am), 3.2f);
            float w = r.N();
            body.Step(w); top.Step(w); air.Step(w);
            x[i] = (body.Bd * 0.9f + top.Bd * 0.28f + air.Bd * 0.04f) * am;
        }
        float[] o = Level(Seam(x, fade), 0.09f);
        for (float at = 0f; at < 2f; at += r.R(0.012f, 0.045f)) Drop(o, at, r.R(480f, 1250f), r.R(0.012f, 0.032f), 0.05f + 0.22f * r.U() * r.U(), r);
        // szyjka termosu łyka powietrze: „glug” kilka razy na sekundę
        for (int k = 0; k < 11; k++) Drop(o, (k + 0.25f * r.U()) * 2f / 11f, r.R(210f, 265f), 0.075f, 0.20f, r);
        return Level(o, 0.13f);
    }

    /// Pęcherzyk: krótka sinusoida z wysokością w górę, zawinięta w pętlę.
    static void Drop(float[] o, float from, float f, float dur, float amp, Rnd r)
    {
        int s = (int)(from * SR), n = (int)(dur * SR);
        float ph = 0f, up = r.R(0.35f, 0.8f);
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n;
            ph += Tau * f * (1f + up * u * u) / SR;
            o[(s + i) % o.Length] += MathF.Sin(ph) * amp * MathF.Min(1f, u * 8f) * (1f - u) * (1f - u);
        }
    }

    /// Uniesiony termos: chlupot w środku i puknięcie zakrętki.
    public static float[] Slosh()
    {
        var r = new Rnd(5210);
        float[] o = Buf(0.75f);
        Click(o, 0f, 820f, 0.35f, r);
        Mode(o, 0, 1480f, 0.10f, 0.05f, 0f);
        for (int k = 0; k < 9; k++) Drop(o, 0.06f + 0.055f * k + r.R(0f, 0.02f), r.R(300f, 620f), r.R(0.03f, 0.07f), 0.5f * MathF.Exp(-0.22f * k), r);
        Puff(o, 0.05f, 0.09f, 0.11f, 900f, 1.1f, 0.30f, r);
        return Shot(o, 0.7f, 0.002f, 0.1f);
    }

    /// Plastikowy kubeczek sunie po papierowym obrusie i staje. v: trochę inna droga.
    public static float[] CupSlide(int v)
    {
        var r = new Rnd(5220 + v);
        float dur = 0.52f + 0.06f * v;
        float[] o = Buf(dur + 0.18f);
        var a = new Svf(720f, 1.1f); var b = new Svf(1650f, 1.6f);
        int n = (int)(dur * SR);
        float rough = 1f, goal = 1f;
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n, e = MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.7f)), 0.8f);
            if (i % 260 == 0) goal = r.R(0.4f, 1.2f);
            rough += (goal - rough) * 0.02f;
            if ((i & 63) == 0) { a.Set(620f + 260f * e, 1.1f); b.Set(1350f + 500f * e, 1.6f); }
            float w = r.N();
            a.Step(w); b.Step(w);
            o[i] = (a.Bd * 0.8f + b.Bd * 0.42f) * e * rough;
        }
        // staje: cienki plastik i odrobina płynu
        int at = n;
        Mode(o, at, 318f, 0.42f, 0.016f, 0f); Mode(o, at, 690f, 0.34f, 0.010f, 0f); Mode(o, at, 1240f, 0.18f, 0.006f, 0f);
        return Shot(o, 0.7f, 0.006f, 0.05f);
    }

    /// Kubeczek odstawiony na stół po toaście.
    public static float[] CupTap(int v)
    {
        var r = new Rnd(5230 + v);
        float d = 1f + 0.12f * v;
        float[] o = Buf(0.22f);
        Mode(o, 0, 205f * d, 0.6f, 0.022f, 0f); Mode(o, 0, 462f * d, 0.6f, 0.015f, 0f); Mode(o, 0, 980f * d, 0.35f, 0.009f, 0f); Mode(o, 0, 1710f * d, 0.16f, 0.005f, 0f);
        Puff(o, 0f, 0.0008f, 0.006f, 900f, 0.8f, 0.5f, r);
        Mode(o, (int)(0.052f * SR), 470f * d, 0.18f, 0.010f, 0f);
        return Shot(o, 0.75f, 0.0006f, 0.04f);
    }

    /// Przelane: chlust na obrus, a potem kapie na podłogę.
    public static float[] Spill()
    {
        var r = new Rnd(5240);
        float[] o = Buf(1.5f);
        Puff(o, 0f, 0.012f, 0.055f, 640f, 0.8f, 1.2f, r);
        Puff(o, 0.01f, 0.015f, 0.09f, 1700f, 0.9f, 0.6f, r);
        for (int k = 0; k < 16; k++) Drop(o, 0.02f + 0.022f * k + r.R(0f, 0.012f), r.R(420f, 1100f), r.R(0.015f, 0.035f), 0.45f * MathF.Exp(-0.13f * k), r);
        for (int k = 0; k < 6; k++)
        {
            float at = 0.52f + 0.135f * k + r.R(0f, 0.03f), g = 0.42f * MathF.Exp(-0.24f * k);
            Drop(o, at, r.R(780f, 1050f), 0.028f, g, r);
            Puff(o, at, 0.001f, 0.006f, 1500f, 0.9f, 0.5f * g, r);
        }
        return Shot(o, 0.82f, 0.001f, 0.1f);
    }

    /// Opłatek pęka: suchy, cienki trzask i okruszki.
    public static float[] Wafer()
    {
        var r = new Rnd(5250);
        float[] o = Buf(0.42f);
        Puff(o, 0f, 0.0006f, 0.004f, 1900f, 1.1f, 1f, r);
        Mode(o, 0, 1180f, 0.35f, 0.006f, 0f); Mode(o, 0, 2050f, 0.25f, 0.004f, 0f);
        for (int k = 0; k < 7; k++) Puff(o, 0.018f + r.R(0f, 0.20f), 0.0006f, r.R(0.0015f, 0.004f), r.R(1500f, 2500f), 1.3f, r.R(0.12f, 0.45f), r);
        return Shot(o, 0.6f, 0.0004f, 0.04f);
    }

    // ---------- goście ----------

    /// Rozmowy przy stole, w pętli: siedem osób, sztućce na talerzach i jeden dobry żart.
    public static float[] Feast()
    {
        int n = 7 * SR, fade = 11025;
        float[] x = new float[n + fade];
        for (int v = 0; v < 7; v++)
        {
            var r = new Rnd(5260 + v);
            var f1 = new Svf(480f, 4f); var f2 = new Svf(1300f, 6f);
            float lo = v % 2 == 0 ? 96f : 168f, hi = v % 2 == 0 ? 158f : 262f;
            float ph = r.U(), f0 = r.R(lo, hi), beat = 0f, am = 0f, goal = 0f, a = 480f, b = 1300f, ga = 480f, gb = 1300f, own = r.R(0.4f, 1f), rest = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                if (beat <= 0f)
                {
                    beat = r.R(0.11f, 0.23f) * SR;
                    if (rest <= 0f && r.U() < 0.07f) rest = r.R(3f, 9f);     // słucha, zamiast mówić
                    rest--;
                    goal = rest > 0f || r.U() < 0.15f ? 0f : r.R(0.35f, 1f);
                    ga = r.R(320f, 760f); gb = r.R(850f, 2000f);
                    f0 = Math.Clamp(f0 * r.R(0.93f, 1.075f), lo, hi);
                }
                beat--;
                if ((i & 63) == 0) { am += (goal - am) * 0.05f; a += (ga - a) * 0.055f; b += (gb - b) * 0.055f; f1.Set(a, 4f); f2.Set(b, 6f); }
                ph += f0 / SR; if (ph >= 1f) ph -= 1f;
                float g = Glottis(ph) * am;
                f1.Step(g); f2.Step(g);
                x[i] += (f1.Bd + f2.Bd * 0.8f) * own;
            }
        }
        var lp = new Svf(1500f, 0.6f);
        for (int i = 0; i < x.Length; i++) { lp.Step(x[i]); x[i] = lp.Lo; }
        float[] o = Level(Seam(x, fade), 0.12f);
        var q = new Rnd(5270);
        float[] ha = Buf(0.9f);
        float t = 0f;
        for (int h = 0; h < 5; h++) { Voice(ha, t, 0.085f, 232f * (1.1f - 0.05f * h), 205f * (1f - 0.05f * h), A, A, 0.2f, 1f - 0.13f * h, q); t += q.R(0.125f, 0.15f); }
        AddWrap(o, ha, (int)(4.7f * SR), 0.13f / Peak(ha));
        for (int k = 0; k < 10; k++)
        {
            float[] g = Buf(0.3f);
            float f = q.R(1250f, 2300f);
            Mode(g, 0, f, 1f, q.R(0.02f, 0.05f), 0f); Mode(g, 0, f * 1.61f, 0.4f, 0.02f, 0f); Mode(g, 0, f * 0.3f, 0.5f, 0.012f, 0f);
            AddWrap(o, g, (int)(q.U() * (n - 1)), 0.10f * q.R(0.4f, 1f) / Peak(g));
        }
        return Level(o, 0.12f);
    }

    /// Cała grupa naraz. 0: „uuu”, gdy gaśnie światło, 1: „eeej!”, gdy wraca.
    public static float[] Crowd(int v)
    {
        var r = new Rnd(5280 + v);
        float dur = v == 0 ? 1.35f : 0.95f;
        float[] o = Buf(dur + 0.25f);
        for (int k = 0; k < 7; k++)
        {
            float p = (k % 2 == 0 ? 142f : 246f) * r.R(0.90f, 1.12f), at = r.R(0f, 0.16f), d = dur * r.R(0.72f, 1f);
            if (v == 0) { Voice(o, at, d * 0.35f, p * 0.94f, p * 1.13f, U, U, 0.06f, 1f, r); Voice(o, at + d * 0.33f, d * 0.6f, p * 1.13f, p * 0.84f, U, O, 0.08f, 0.9f, r); }
            else Voice(o, at, d, p * 1.18f, p * 1.02f, E, E, 0.09f, 1f, r);
        }
        if (v == 1) for (int k = 0; k < 9; k++) Puff(o, 0.18f + 0.085f * k + r.R(0f, 0.04f), 0.001f, 0.012f, r.R(950f, 1500f), 0.9f, r.R(0.8f, 1.6f), r);   // ktoś klaszcze
        return Shot(Room(o, 0.7f), 0.8f, 0.02f, 0.2f);
    }

    // ---------- kolęda ----------

    const float CarolBeat = 0.37f;           // na trzy; osiem taktów mieści się w kolędowaniu (9 s)
    /// „Lulajże, Jezuniu”, melodia tradycyjna, F-dur: (półtony od F, ćwierćnuty).
    static readonly (int Tone, float Beats)[] Carol8 =
    {
        (7, 1), (4, 1), (5, 1), (7, 1), (9, 1), (7, 1), (7, 1), (5, 1), (2, 1), (5, 2), (4, 1),
        (7, 1), (4, 1), (5, 1), (7, 1), (9, 1), (7, 1), (7, 1), (5, 1), (2, 1), (2, 1), (0, 2),
    };
    static readonly float[][] CarolVowel = { U, A, E, E, U, U, O, A, E, E, O, U, A, U, U, O, E, E, E, I, E, O };

    /// Tercja niżej w F-dur.
    static int Third(int tone) => tone switch { 0 => -3, 2 => -1, 4 => 0, 5 => 2, 7 => 4, _ => 5 };

    /// Cały stół śpiewa: dwóch basem, dwie oktawę wyżej, jeden drugim głosem i blondyn, który wchodzi po swojemu.
    public static float[] Carol()
    {
        float[] o = Buf(24.5f * CarolBeat);
        Sing(o, 53, false, -9f, 0.000f, 0.16f, 1.00f, 5300);
        Sing(o, 53, false, 11f, 0.030f, 0.10f, 0.85f, 5301);
        Sing(o, 65, false, 5f, 0.014f, 0.22f, 0.62f, 5302);
        Sing(o, 65, false, -13f, 0.036f, 0.30f, 0.50f, 5303);
        Sing(o, 53, true, 4f, 0.018f, 0.14f, 0.70f, 5304);
        Sing(o, 53, false, -52f, 0.095f, 0.55f, 0.60f, 5305);
        // kubeczki stukają na raz
        var r = new Rnd(5310);
        for (int bar = 0; bar < 8; bar++) { float[] tap = CupTap(bar % 2); AddWrap(o, tap, (int)((bar * 3 * CarolBeat + r.R(0f, 0.012f)) * SR), 0.10f * Peak(o)); }
        o = Room(o, 0.6f);
        int f = (int)(0.25f * SR);
        for (int i = 0; i < f; i++) o[o.Length - 1 - i] *= (float)i / f;
        return Level(o, 0.13f);
    }

    /// Jeden głos przez całą melodię: płynna wysokość z podjazdem, wibrato i samogłoski z tekstu, a na granicy sylab usta się przymykają.
    static void Sing(float[] o, float root, bool second, float cents, float late, float wobble, float amp, int seed)
    {
        var r = new Rnd(seed);
        var f1 = new Svf(400f, 5f); var f2 = new Svf(900f, 8f); var f3 = new Svf(2400f, 9f); var lp = new Svf(3000f, 0.7f);
        float ph = r.U(), jit = 1f, midi = root + 5f, off = cents / 100f, at = late, vib = r.R(4.8f, 5.6f);
        float a = U[0], b = U[1], c = U[2];
        for (int k = 0; k < Carol8.Length; k++)
        {
            var (tone, beats) = Carol8[k];
            float goal = root + (second ? Third(tone) : tone), len = beats * CarolBeat, own = off + wobble * 0.5f * r.N();
            float[] v = CarolVowel[k];
            bool last = k is 10 or 21;
            int from = (int)(at * SR), n = (int)(len * SR);
            for (int i = 0; i < n && from + i < o.Length; i++)
            {
                float t = (float)i / SR, left = len - t;
                midi += (goal + own - midi) * 0.0011f;
                float mouth = Smooth(t / 0.055f) * Smooth(left / (last ? 0.16f : 0.035f));                       // spółgłoska między sylabami
                if ((i & 31) == 0)
                {
                    float open = 0.35f + 0.65f * mouth;
                    a += (Lerp(M[0], v[0], open) - a) * 0.05f; b += (Lerp(M[1], v[1], open) - b) * 0.05f; c += (v[2] - c) * 0.05f;
                    f1.Set(a, 5f); f2.Set(b, 8f); f3.Set(c, 9f);
                }
                ph += Freq(midi + 0.16f * Smooth((t - 0.15f) / 0.2f) * MathF.Sin(Tau * vib * (at + t))) * jit / SR;
                if (ph >= 1f) { ph -= 1f; jit = 1f + 0.009f * r.N(); }
                float g = Glottis(ph) + 0.03f * r.N();
                f1.Step(g); f2.Step(g); f3.Step(g);
                lp.Step(f1.Bd * 1.3f + f2.Bd * 1.0f + f3.Bd * 0.45f);
                o[from + i] += lp.Lo * amp * (last ? mouth : 0.30f + 0.70f * mouth) * (k % 3 == 0 ? 1.08f : 0.95f);
            }
            at += len;
        }
    }

    // ---------- szatnia ----------

    /// Podnoszą blondyna. 0: prof. Komisja stęka krótko, 1: dr Barszcz ciągnie dłużej.
    public static float[] Heave(int v)
    {
        var r = new Rnd(5320 + v);
        float p = v == 0 ? 104f : 122f, d = v == 0 ? 0.34f : 0.52f;
        float[] o = Buf(d + 0.42f);
        Voice(o, 0f, d, p * 1.05f, p * 1.32f, M, U, 0.10f, 1f, r);
        Puff(o, d + 0.02f, 0.05f, 0.075f, 900f, 0.9f, 0.55f, r);          // i wypuszczone powietrze
        return Shot(o, 0.75f, 0.01f, 0.08f);
    }

    /// Pusty plastikowy kubeczek spada na kafelki i się turla.
    public static float[] CupDrop()
    {
        var r = new Rnd(5330);
        float[] o = Buf(1.25f);
        float at = 0f, gap = 0.17f, g = 1f;
        for (int k = 0; k < 6; k++)
        {
            int s = (int)(at * SR);
            float d = r.R(0.94f, 1.08f);
            Mode(o, s, 540f * d, 0.7f * g, 0.018f, 0f); Mode(o, s, 1130f * d, 0.55f * g, 0.012f, 0f); Mode(o, s, 1870f * d, 0.30f * g, 0.007f, 0f);
            Puff(o, at, 0.0006f, 0.004f, 1600f, 0.9f, 0.5f * g, r);
            at += gap; gap *= 0.66f; g *= 0.68f;
        }
        for (float t = at; t < 1.15f; t += 0.052f) { g = 0.16f * (1.2f - t); Mode(o, (int)(t * SR), 610f * r.R(0.95f, 1.05f), g, 0.012f, 0f); Mode(o, (int)(t * SR), 1290f, 0.6f * g, 0.008f, 0f); }
        return Shot(o, 0.7f, 0.0005f, 0.1f);
    }

    // ---------- przyjazd Kukirinem ----------

    /// Silnik w piaście na pełnym gazie, w pętli. Niżej gra przez wolniejsze odtwarzanie, więc wszystko jest liczone na najwyższe obroty.
    public static float[] Motor()
    {
        var r = new Rnd(5340);
        int n = 2 * SR, fade = 8000;
        float[] x = new float[n + fade];
        var gear = new Svf(1180f, 5f); var hub = new Svf(240f, 1.2f);
        float am = 1f, goal = 1f;
        for (int i = 0; i < x.Length; i++)
        {
            if (i % 1500 == 0) goal = r.R(0.75f, 1.2f);
            am += (goal - am) * 0.003f;
            float w = r.N();
            gear.Step(w); hub.Step(w);
            x[i] = (gear.Bd * 0.16f + hub.Bd * 0.55f) * am;
        }
        float[] o = Seam(x, fade);
        float peak = Peak(o);
        // pisk faz i jego harmoniczne, całkowita liczba okresów na dwie sekundy
        float[] tone = new float[n];
        Tone(tone, 372f, 0.50f, 0f); Tone(tone, 744f, 0.34f, 0.7f); Tone(tone, 1116f, 0.30f, 1.9f); Tone(tone, 1488f, 0.10f, 0.4f); Tone(tone, 2232f, 0.09f, 2.2f); Tone(tone, 93f, 0.42f, 0f); Tone(tone, 186f, 0.30f, 1f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            o[i] = o[i] / peak * 0.55f + tone[i] * (0.86f + 0.10f * MathF.Sin(Tau * 11.5f * t) + 0.06f * MathF.Sin(Tau * 3f * t + 1f));
        }
        return Level(o, 0.13f);
    }

    /// Opony po ubitym śniegu, w pętli: chrzęst z drobnych, nierównych pęknięć i szum pod spodem.
    public static float[] SnowRoll()
    {
        var r = new Rnd(5350);
        int n = 2 * SR + SR / 2, fade = 8000;
        float[] x = new float[n + fade];
        var p = new Pink(r); var lo = new Svf(340f, 0.8f); var hi = new Svf(1900f, 0.9f);
        for (int i = 0; i < x.Length; i++) { float w = p.Next(); lo.Step(w); hi.Step(w); x[i] = lo.Bd * 0.8f + hi.Bd * 0.35f; }
        float[] o = Level(Seam(x, fade), 0.07f);
        for (int k = 0; k < 210; k++)
        {
            float[] g = Buf(0.05f);
            Puff(g, 0f, 0.0015f, r.R(0.003f, 0.008f), r.R(700f, 2300f), 1.5f, r.R(0.15f, 1f), r);
            AddWrap(o, g, (int)(r.U() * (n - 1)), 0.55f);
        }
        return Level(o, 0.13f);
    }

    /// Koło wpada w dziurę: głuche łupnięcie o krawędź, chrupnięcie lodu i cała hulajnoga dzwoni luźnymi śrubami. Za każdym razem ciut inaczej.
    public static float[] Pothole(int v)
    {
        var r = new Rnd(5390 + v);
        float[] o = Buf(0.75f);
        float d = 1f + 0.05f * (v - 1);
        Mode(o, 0, 74f * d, 0.95f, 0.050f, 0f); Mode(o, 0, 148f * d, 0.70f, 0.034f, 0f); Mode(o, 0, 233f * d, 0.40f, 0.022f, 0f);
        Puff(o, 0f, 0.0015f, 0.022f, 420f, 0.8f, 2.4f, r);
        for (int k = 0; k < 7; k++) Puff(o, 0.006f + 0.07f * r.U(), 0.0008f, r.R(0.003f, 0.009f), r.R(1800f, 3600f), 1.6f, r.R(0.15f, 0.5f), r);        // lód
        int back = (int)(0.105f * SR);                                                                                                               // tylne koło
        Mode(o, back, 82f * d, 0.55f, 0.040f, 0f); Mode(o, back, 171f * d, 0.35f, 0.026f, 0f);
        Puff(o, 0.105f, 0.0015f, 0.018f, 480f, 0.8f, 1.2f, r);
        for (float t = 0.02f; t < 0.5f; t += r.R(0.026f, 0.052f))
        {
            int s = (int)(t * SR);
            float g = 0.30f * MathF.Exp(-6f * t) * r.R(0.6f, 1f);
            Mode(o, s, 940f * r.R(0.97f, 1.03f), g, 0.014f, 0f); Mode(o, s, 1730f * r.R(0.97f, 1.03f), 0.7f * g, 0.010f, 0f); Mode(o, s, 2870f, 0.35f * g, 0.007f, 0f);
        }
        return Shot(o, 0.85f, 0.0005f, 0.12f);
    }

    /// Energol: pstryk zawleczki, blaszka zapada się do środka i ucieka gaz.
    public static float[] Can()
    {
        var r = new Rnd(5410);
        float[] o = Buf(1.05f);
        int tab = (int)(0.004f * SR), give = (int)(0.075f * SR);
        Click(o, 0.004f, 2100f, 0.8f, r);
        Mode(o, tab, 2650f, 0.30f, 0.010f, 0f); Mode(o, tab, 4310f, 0.22f, 0.007f, 0f);
        Click(o, 0.075f, 900f, 1f, r);
        Mode(o, give, 610f, 0.55f, 0.016f, 0f); Mode(o, give, 1480f, 0.35f, 0.011f, 0f); Mode(o, give, 3350f, 0.20f, 0.008f, 0f);
        Puff(o, 0.012f, 0.003f, 0.030f, 6400f, 0.8f, 0.9f, r);                       // pierwsze „ps”
        Puff(o, 0.078f, 0.004f, 0.075f, 5200f, 0.7f, 1.2f, r);                       // „tss”
        Puff(o, 0.090f, 0.020f, 0.230f, 7600f, 0.8f, 0.30f, r);                      // bąbelki dosyczą
        for (int k = 0; k < 26; k++) Mode(o, (int)((0.16f + 0.8f * r.U() * r.U()) * SR), r.R(3800f, 8200f), 0.05f * r.R(0.3f, 1f), 0.0025f, 0f);
        return Shot(o, 0.72f, 0.0004f, 0.2f);
    }

    /// Bateria pada: trzy coraz niższe piknięcia i wycie, z którego schodzi powietrze.
    public static float[] BatteryDead()
    {
        float[] o = Buf(1.9f);
        float[] f = { 1568f, 1245f, 932f };
        for (int k = 0; k < 3; k++)
        {
            int at = (int)(0.20f * k * SR), n = (int)((k == 2 ? 0.30f : 0.11f) * SR);
            for (int i = 0; i < n; i++)
            {
                float e = MathF.Min(1f, i / 90f) * MathF.Min(1f, (n - i) / 400f), w = MathF.Sin(Tau * f[k] * i / SR);
                o[at + i] += 0.50f * e * (w + 0.22f * MathF.Sin(3f * Tau * f[k] * i / SR));
            }
        }
        float ph = 0f;
        for (int i = (int)(0.55f * SR); i < o.Length; i++)
        {
            float u = ((float)i / SR - 0.55f) / 1.35f, e = Smooth(u * 12f) * (1f - u) * (1f - u);
            ph += Tau * (330f * MathF.Exp(-2.3f * u) + 24f) / SR;
            o[i] += e * (0.50f * MathF.Sin(ph) + 0.28f * MathF.Sin(2f * ph + 0.6f) + 0.24f * MathF.Sin(3f * ph + 1.7f)) * (0.8f + 0.2f * MathF.Sin(ph * 0.09f));
        }
        return Shot(o, 0.75f, 0.001f, 0.12f);
    }

    /// Poślizg na lodzie: koło stoi, hulajnoga jedzie. Szum schodzi w dół i podskakuje na grudach.
    public static float[] Skid()
    {
        var r = new Rnd(5360);
        float[] o = Buf(1.25f);
        var a = new Svf(1500f, 2.2f); var b = new Svf(620f, 1.1f); var c = new Svf(2700f, 1.2f);
        float chat = 0f, ph = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, u = t / 1.2f, e = Smooth(t / 0.05f) * MathF.Pow(MathF.Max(0f, 1f - u), 0.8f), w = r.N();
            ph += Lerp(34f, 15f, u) / SR; if (ph >= 1f) { ph -= 1f + 0.3f * r.N(); chat = r.R(0.4f, 1f); }
            chat *= 0.9988f;
            if ((i & 63) == 0) { a.Set(Lerp(1750f, 820f, Smooth(u)), 2.2f); b.Set(Lerp(720f, 420f, u), 1.1f); }
            a.Step(w); b.Step(w); c.Step(w);
            o[i] = (a.Bd * (0.55f + 0.7f * chat) + b.Bd * 0.8f + c.Bd * 0.22f) * e;
        }
        return Shot(o, 0.8f, 0.006f, 0.15f);
    }

    /// Hulajnoga wjeżdża w zaspę i kładzie się na bok: miękkie „puf”, rura o rurę, dzwonek z kierownicy i osypujący się śnieg.
    public static float[] Crash()
    {
        var r = new Rnd(5370);
        float[] o = Buf(2.3f);
        Mode(o, 0, 58f, 0.9f, 0.075f, 0f); Mode(o, 0, 104f, 0.6f, 0.05f, 0f);
        Puff(o, 0f, 0.006f, 0.075f, 330f, 0.7f, 2.2f, r);
        Puff(o, 0.01f, 0.02f, 0.12f, 1100f, 0.7f, 0.55f, r);
        foreach (var (at, g, d) in new[] { (0.16f, 0.65f, 1f), (0.34f, 0.40f, 1.13f), (0.47f, 0.22f, 0.93f) })
        {
            int s = (int)(at * SR);
            Mode(o, s, 312f * d, 0.55f * g, 0.060f, 0f); Mode(o, s, 803f * d, 0.60f * g, 0.045f, 0f); Mode(o, s, 1517f * d, 0.42f * g, 0.030f, 0f); Mode(o, s, 2290f * d, 0.22f * g, 0.018f, 0f);
            Puff(o, at, 0.001f, 0.010f, 1300f, 0.8f, 0.7f * g, r);
        }
        int ding = (int)(0.55f * SR);
        Mode(o, ding, 2093f, 0.17f, 0.34f, 0f); Mode(o, ding, 2101f, 0.12f, 0.30f, 1f); Mode(o, ding, 4710f, 0.05f, 0.10f, 0f);
        for (int k = 0; k < 26; k++) Puff(o, 0.45f + 1.5f * MathF.Pow(r.U(), 1.5f), 0.004f, r.R(0.008f, 0.03f), r.R(500f, 1500f), 0.9f, r.R(0.05f, 0.22f), r);
        return Shot(o, 0.88f, 0.0008f, 0.2f);
    }

    /// Wrona ocenia parkowanie: jedno długie, zdarte „kraaa” i krótsze na dobitkę.
    public static float[] Caw()
    {
        var r = new Rnd(5380);
        float[] o = Buf(1.15f);
        foreach (var (at, d, p, g) in new[] { (0f, 0.42f, 505f, 1f), (0.56f, 0.24f, 470f, 0.62f) })
        {
            var f1 = new Svf(1180f, 4.5f); var f2 = new Svf(1820f, 6f); var f3 = new Svf(3050f, 6f);
            int s = (int)(at * SR), n = (int)(d * SR);
            float ph = 0f, rasp = 0f, jit = 1f;
            for (int i = 0; i < n && s + i < o.Length; i++)
            {
                float u = (float)i / n;
                ph += p * jit * (1f + 0.10f * MathF.Sin(MathF.PI * MathF.Min(1f, u * 1.6f)) - 0.16f * u * u) / SR;
                if (ph >= 1f) { ph -= 1f; jit = 1f + 0.05f * r.N(); }
                rasp += 74f / SR;                                         // syrinks trzepoce, stąd chrypa
                float buzz = 0.45f + 0.55f * MathF.Abs(MathF.Sin(MathF.PI * rasp));
                float x = (MathF.Tanh(3f * Glottis(ph)) + 0.32f * r.N()) * buzz;
                f1.Step(x); f2.Step(x); f3.Step(x);
                float env = MathF.Min(1f, i / (0.018f * SR)) * MathF.Min(1f, (n - i) / (0.09f * SR));
                o[s + i] += (f1.Bd + 0.85f * f2.Bd + 0.35f * f3.Bd) * env * g;
            }
        }
        return Shot(o, 0.7f, 0.002f, 0.08f);
    }
}
