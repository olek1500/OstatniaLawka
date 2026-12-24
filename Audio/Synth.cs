using System;
using Godot;

namespace OstatniaLawka;

/// Synteza wszystkich próbek gry. Poza ToWav to czysta matematyka na float[], bezpieczna dla wątków.
/// Każda funkcja ma własne ziarno, więc brzmienie jest powtarzalne i nie rusza G.Rng.
public static class Synth
{
    public const int SR = 44100;
    public const int Vowels = 6, Onsets = 4;   // bank sylab: onset * Vowels + vowel
    public const int BeatLen = 24500;          // ćwierćnuta przy 108 BPM, równo w próbkach
    const float Tau = 6.2831853f;

    // ---------- narzędzia ----------

    public sealed class Rnd
    {
        int _s;
        public Rnd(int seed) { _s = seed * 1103515245 + 12345; if (_s == 0) _s = 1; for (int i = 0; i < 4; i++) N(); }
        /// -1..1
        public float N() { _s ^= _s << 13; _s ^= _s >>> 17; _s ^= _s << 5; return _s * 4.656612e-10f; }
        public float U() { return N() * 0.5f + 0.5f; }
        public float R(float a, float b) { return a + U() * (b - a); }
    }

    /// Filtr zmiennych stanu (TPT). Bd ma jednostkowe wzmocnienie w środku pasma.
    sealed class Svf
    {
        float _k, _a1, _a2, _a3, _z1, _z2;
        public float Lo, Bd, Hi;
        public Svf(float fc, float q) { Set(fc, q); }
        public void Set(float fc, float q)
        {
            float g = MathF.Tan(MathF.PI * MathF.Min(fc, SR * 0.45f) / SR);
            _k = 1f / q; _a1 = 1f / (1f + g * (g + _k)); _a2 = g * _a1; _a3 = g * _a2;
        }
        public void Step(float x)
        {
            float v3 = x - _z2, v1 = _a1 * _z1 + _a2 * v3, v2 = _z2 + _a2 * _z1 + _a3 * v3;
            _z1 = 2f * v1 - _z1; _z2 = 2f * v2 - _z2;
            Lo = v2; Bd = _k * v1; Hi = x - _k * v1 - v2;
        }
    }

    sealed class Pink
    {
        float _a, _b, _c;
        readonly Rnd _r;
        public Pink(Rnd r) { _r = r; }
        public float Next()
        {
            float w = _r.N();
            _a = 0.99765f * _a + w * 0.0990460f; _b = 0.963f * _b + w * 0.2965164f; _c = 0.57f * _c + w * 1.0526913f;
            return (_a + _b + _c + w * 0.1848f) * 0.22f;
        }
    }

    static float[] Buf(float seconds) { return new float[(int)(seconds * SR)]; }
    static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    static float Clamp01(float x) { return x < 0f ? 0f : x > 1f ? 1f : x; }
    static float Smooth(float x) { x = Clamp01(x); return x * x * (3f - 2f * x); }
    static float Bump(float t, float mid, float width) { float d = (t - mid) / width; return MathF.Exp(-d * d); }
    static float Freq(float midi) { return 440f * MathF.Pow(2f, (midi - 69f) / 12f); }

    /// Gasnąca sinusoida (mod drgań), rekurencyjnie, więc tania.
    static void Mode(float[] o, int at, float f, float amp, float tau, float phase)
    {
        if (f > SR * 0.45f || at >= o.Length) return;
        double w = 2.0 * Math.PI * f / SR, r = Math.Exp(-1.0 / (tau * SR)), c = 2.0 * r * Math.Cos(w), r2 = r * r;
        double y1 = amp * Math.Sin(phase - w) / r, y2 = amp * Math.Sin(phase - 2.0 * w) / r2;
        int end = Math.Min(o.Length, at + (int)(tau * SR * 7f));
        for (int i = at; i < end; i++) { double y = c * y1 - r2 * y2; y2 = y1; y1 = y; o[i] += (float)y; }
    }

    /// Stała sinusoida. W pętlach f musi dawać całkowitą liczbę okresów.
    static void Tone(float[] o, float f, float amp, float phase)
    {
        double w = 2.0 * Math.PI * f / SR, c = 2.0 * Math.Cos(w);
        double y1 = amp * Math.Sin(phase - w), y2 = amp * Math.Sin(phase - 2.0 * w);
        for (int i = 0; i < o.Length; i++) { double y = c * y1 - y2; y2 = y1; y1 = y; o[i] += (float)y; }
    }

    static void AddWrap(float[] dst, float[] src, int at, float gain)
    {
        int j = at % dst.Length;
        for (int i = 0; i < src.Length; i++) { dst[j] += src[i] * gain; if (++j == dst.Length) j = 0; }
    }

    static float Peak(float[] x)
    {
        float p = 1e-6f;
        for (int i = 0; i < x.Length; i++) p = MathF.Max(p, MathF.Abs(x[i]));
        return p;
    }

    /// Usuwa składową stałą i niesłyszalny ogon, wygładza brzegi, normalizuje szczyt.
    static float[] Shot(float[] raw, float peak, float fadeIn, float fadeOut)
    {
        float last = 0f, y = 0f;
        for (int i = 0; i < raw.Length; i++) { float v = raw[i]; y = v - last + 0.9975f * y; last = v; raw[i] = y; }
        int len = raw.Length;
        float floor = 0.0015f * Peak(raw);
        while (len > 256 && MathF.Abs(raw[len - 1]) < floor) len--;
        float[] x = new float[len];
        Array.Copy(raw, x, len);
        int a = Math.Min(x.Length, (int)(fadeIn * SR)), b = Math.Min(x.Length, (int)(fadeOut * SR));
        for (int i = 0; i < a; i++) x[i] *= (float)i / a;
        for (int i = 0; i < b; i++) x[x.Length - 1 - i] *= (float)i / b;
        float g = peak / Peak(x);
        for (int i = 0; i < x.Length; i++) x[i] *= g;
        return x;
    }

    /// Pętla: poziom RMS, ale szczyt nie wyżej niż 0.9.
    static float[] Level(float[] x, float rms)
    {
        double sum = 0, mean = 0;
        for (int i = 0; i < x.Length; i++) mean += x[i];
        mean /= x.Length;
        for (int i = 0; i < x.Length; i++) { x[i] -= (float)mean; sum += x[i] * x[i]; }
        float g = MathF.Min(rms / MathF.Sqrt((float)(sum / x.Length) + 1e-12f), 0.9f / Peak(x));
        for (int i = 0; i < x.Length; i++) x[i] *= g;
        return x;
    }

    /// Skraca szum o "fade" próbek, przenikając nadmiar z początkiem: złącze pętli jest ciągłe.
    static float[] Seam(float[] x, int fade)
    {
        int n = x.Length - fade;
        float[] o = new float[n];
        Array.Copy(x, o, n);
        for (int i = 0; i < fade; i++)
        {
            float t = (float)i / fade * MathF.PI * 0.5f;
            o[i] = x[i] * MathF.Sin(t) + x[n + i] * MathF.Cos(t);
        }
        return o;
    }

    /// Wczesne odbicia sali wypalone w próbce. Milkną razem z nią, inaczej niż pogłos szyny.
    static float[] Room(float[] x, float amount)
    {
        float[] ms = new float[] { 6.1f, 11.7f, 17.3f, 24.9f, 33.1f, 41.7f };
        float[] g = new float[] { 0.42f, -0.34f, 0.28f, 0.22f, -0.16f, 0.11f };
        float[] o = new float[x.Length + (int)(0.043f * SR)];
        Array.Copy(x, o, x.Length);
        for (int k = 0; k < ms.Length; k++)
        {
            int d = (int)(ms[k] * 0.001f * SR);
            float lp = 0f, a = 0.55f - 0.06f * k;
            for (int i = 0; i < x.Length && i + d < o.Length; i++) { lp += a * (x[i] - lp); o[i + d] += lp * g[k] * amount; }
        }
        return o;
    }

    /// Pochodna przepływu głośni (KLGLOTT): brzęczące źródło głosu. p = faza 0..1.
    static float Glottis(float p) { return p < 0.62f ? 2f * p - 3f * p * p / 0.62f : 0f; }

    // ---------- 1. kreda ----------

    static void TapInto(float[] o, int at, float amp, Rnd r)
    {
        float[] f = new float[] { 188f, 415f, 770f, 1540f, 3850f, 5700f };
        float[] a = new float[] { 0.55f, 0.6f, 0.42f, 0.34f, 0.4f, 0.26f };
        float[] t = new float[] { 0.034f, 0.026f, 0.016f, 0.010f, 0.005f, 0.0035f };
        float det = r.R(0.94f, 1.07f);
        for (int k = 0; k < f.Length; k++) Mode(o, at, f[k] * det * r.R(0.98f, 1.02f), amp * a[k] * r.R(0.8f, 1.2f), t[k], 0f);
        int n = Math.Min(o.Length - at, (int)(0.004f * SR));
        float last = 0f;
        for (int i = 0; i < n; i++) { float w = r.N(); o[at + i] += (w - last) * 0.5f * amp * (1f - (float)i / n); last = w; }
    }

    /// Samo stuknięcie kredą (kropka, powrót do pisania).
    public static float[] ChalkTap(int seed)
    {
        var r = new Rnd(100 + seed);
        float[] o = Buf(0.16f);
        TapInto(o, 0, 1f, r);
        if (seed == 2) TapInto(o, (int)(0.075f * SR), 0.7f, r);
        return Shot(Room(o, 0.8f), 0.85f, 0f, 0.02f);
    }

    /// Czas samego pociągnięcia w sekundach: dyrektor planuje z niego rytm.
    public static float StrokeTime(int v)
    {
        float[] t = new float[] { 0.09f, 0.12f, 0.15f, 0.19f, 0.24f, 0.30f, 0.21f, 0.27f, 0.17f };
        return t[v];
    }
    public const int Strokes = 9;

    /// Pociągnięcie: stuk przyłożenia i skrobanie z mikropoślizgami. v wybiera długość i kształt.
    public static float[] ChalkStroke(int v)
    {
        var r = new Rnd(200 + v * 7);
        float dur = StrokeTime(v);
        int lobes = v >= 6 && v < 8 ? 2 : 1;                 // litery typu S, n: dwa przyspieszenia
        float[] o = Buf(dur + 0.09f);
        TapInto(o, 0, v % 3 == 1 ? 0.75f : 0.5f, r);
        int start = (int)(0.012f * SR), n = (int)(dur * SR);
        var hi = new Svf(3300f, 1.1f); var air = new Svf(6400f, 0.9f);
        var b1 = new Svf(250f, 5f); var b2 = new Svf(560f, 5f);
        float slip = 0f, slipPh = 0f, rate = r.R(120f, 210f), press = r.R(0.8f, 1.1f), sq = 0f;
        float dir = r.N() > 0f ? 1f : -1f;
        for (int i = 0; i < n && start + i < o.Length; i++)
        {
            float u = (float)i / n;
            float speed = MathF.Pow(MathF.Abs(MathF.Sin(MathF.PI * lobes * u)), 0.55f);
            if ((i & 31) == 0)
            {
                hi.Set(3300f * (0.72f + 0.45f * speed) * (1f + 0.12f * dir * (u - 0.5f)), 1.1f);
                air.Set(6400f * (0.8f + 0.3f * speed), 0.9f);
            }
            slipPh += rate * (0.35f + speed) / SR;
            if (slipPh >= 1f) { slipPh -= 1f + 0.35f * r.N(); slip = r.R(0.3f, 1.3f); }
            slip *= 0.9865f;
            float w = r.N() * (0.38f + slip);
            hi.Step(w); air.Step(w); b1.Step(w); b2.Step(w);
            float env = speed * press * MathF.Min(1f, i / (0.006f * SR)) * MathF.Min(1f, (n - i) / (0.012f * SR));
            float s = hi.Bd * 0.95f + air.Bd * 0.5f + b1.Bd * 0.9f + b2.Bd * 0.8f;
            if (v == 8) { sq += Tau * (2050f + 420f * u) / SR; s += MathF.Sin(sq) * 0.16f * (0.4f + slip); }  // rzadki pisk
            o[start + i] += s * env;
        }
        return Shot(Room(o, 0.75f), 0.85f, 0f, 0.02f);
    }

    /// Ciągłe tło pisania: rękaw i pył. Dzięki niemu przerwa między literami nie brzmi jak cisza.
    public static float[] ChalkBed()
    {
        var r = new Rnd(31);
        int n = (int)(2.4f * SR), fade = 6000;
        float[] x = new float[n + fade];
        var bp = new Svf(1250f, 0.7f); var hp = new Svf(4200f, 0.8f);
        for (int i = 0; i < x.Length; i++)
        {
            float t = (float)(i % n) / n * Tau;
            float w = r.N();
            bp.Step(w); hp.Step(w);
            x[i] = (bp.Bd + hp.Bd * 0.7f) * (0.7f + 0.22f * MathF.Sin(t * 5f) + 0.14f * MathF.Sin(t * 13f + 1f));
        }
        return Level(Seam(x, fade), 0.12f);
    }

    // ---------- 2. kroki i skrzypienie ----------

    public static float[] Step(int seed)
    {
        var r = new Rnd(300 + seed);
        float[] o = Buf(0.30f);
        float d = r.R(0.93f, 1.08f);
        // obcas
        Mode(o, 0, 82f * d, 0.5f, 0.040f, 0f); Mode(o, 0, 146f * d, 0.5f, 0.032f, 0f);
        Mode(o, 0, 262f * d, 0.6f, 0.028f, 0f); Mode(o, 0, 505f * d, 0.6f, 0.020f, 0f); Mode(o, 0, 890f * d, 0.42f, 0.013f, 0f); Mode(o, 0, 1720f * d, 0.3f, 0.007f, 0f);
        // podeszwa chwilę później
        int toe = (int)(r.R(0.062f, 0.088f) * SR);
        Mode(o, toe, 190f * d, 0.2f, 0.03f, 0f); Mode(o, toe, 430f * d, 0.26f, 0.02f, 0f); Mode(o, toe, 1050f * d, 0.14f, 0.01f, 0f);
        var lp = new Svf(1500f, 0.7f); var bp = new Svf(1900f, 0.9f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, w = r.N(), tt = (float)(i - toe) / SR;
            lp.Step(w); bp.Step(w);
            float e = MathF.Exp(-t / 0.011f) * 0.75f + (tt > 0f ? MathF.Exp(-tt / 0.03f) * MathF.Min(1f, tt / 0.006f) * 0.3f : 0f);
            o[i] += lp.Lo * e + bp.Bd * e * 0.35f;
        }
        return Shot(o, 0.85f, 0.0007f, 0.05f);
    }

    /// Skrzypienie cierne: nieregularne zerwania pobudzają rezonanse. kind: 0 parkiet, 1 krzesło, 2 zawias okna.
    public static float[] Creak(int kind, int seed)
    {
        var r = new Rnd(400 + kind * 50 + seed);
        float dur = kind == 0 ? r.R(0.26f, 0.42f) : kind == 1 ? r.R(0.38f, 0.6f) : 0.72f;
        float baseF = kind == 0 ? 430f : kind == 1 ? 610f : 980f;
        float q = kind == 2 ? 16f : 9f;
        float[] o = Buf(dur + 0.08f);
        float shift = r.R(0.88f, 1.15f);
        var f1 = new Svf(baseF * shift, q); var f2 = new Svf(baseF * 1.93f * shift, q); var f3 = new Svf(baseF * 3.37f * shift, q);
        float r0 = kind == 2 ? 70f : r.R(28f, 46f), r1 = kind == 2 ? 165f : r.R(70f, 120f);
        float ph = 0f, hit = 0f, gate = 1f, mid = r.R(0.35f, 0.7f);
        int n = (int)(dur * SR);
        for (int i = 0; i < o.Length; i++)
        {
            float u = (float)i / n, x = 0f;
            if (i < n)
            {
                float rate = r0 + (r1 - r0) * Bump(u, mid, 0.33f);
                ph += rate / SR;
                if (ph >= 1f) { ph -= 1f + 0.22f * r.N(); hit = 1f; gate = r.R(0.45f, 1f); }
                x = hit * gate; hit *= 0.82f;
                x += r.N() * 0.03f;
            }
            if ((i & 63) == 0)
            {
                float bend = shift * (1f + 0.10f * Bump(u, mid, 0.35f));
                f1.Set(baseF * bend, q); f2.Set(baseF * 1.93f * bend, q); f3.Set(baseF * 3.37f * bend, q);
            }
            f1.Step(x); f2.Step(x); f3.Step(x);
            float env = MathF.Min(1f, u * 9f) * MathF.Min(1f, MathF.Max(0f, 1.15f - u) * 5f);
            o[i] = (f1.Bd + f2.Bd * 0.8f + f3.Bd * 0.5f) * env;
        }
        return Shot(o, 0.8f, 0.004f, 0.04f);
    }

    /// Szelest materiału: marynarka przy obrocie.
    public static float[] Rustle(int seed)
    {
        var r = new Rnd(500 + seed);
        float[] o = Buf(0.5f);
        float[] at = new float[9]; float[] wd = new float[9]; float[] am = new float[9];
        for (int k = 0; k < 9; k++) { at[k] = r.R(0.04f, 0.40f); wd[k] = r.R(0.012f, 0.045f); am[k] = r.R(0.3f, 1f); }
        var a = new Svf(2300f, 0.8f); var b = new Svf(5200f, 1f); var c = new Svf(620f, 0.8f);
        float e = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR;
            if ((i & 15) == 0)
            {
                e = 0.25f * Bump(t, 0.2f, 0.13f);
                for (int k = 0; k < 9; k++) e += am[k] * Bump(t, at[k], wd[k]);
            }
            float w = r.N();
            a.Step(w); b.Step(w); c.Step(w);
            o[i] = (a.Bd + b.Bd * 0.55f + c.Bd * 0.7f) * e;
        }
        return Shot(o, 0.8f, 0.01f, 0.06f);
    }

    // ---------- 3. urządzenie i oddech ----------

    /// Wdech: syk grzałki z bąbelkami. Wysokość ustawia PitchScale.
    public static float[] InhaleLoop()
    {
        var r = new Rnd(61);
        int n = (int)(2.2f * SR), fade = 5000;
        float[] x = new float[n + fade];
        var a = new Svf(2500f, 0.9f); var b = new Svf(6200f, 0.8f); var c = new Svf(900f, 1.2f);
        float am = 0.8f, goal = 0.8f;
        for (int i = 0; i < x.Length; i++)
        {
            if (i % 900 == 0) goal = r.R(0.55f, 1.1f);
            am += (goal - am) * 0.004f;
            float w = r.N();
            a.Step(w); b.Step(w); c.Step(w);
            x[i] = (a.Bd * 0.5f + b.Bd * 0.22f + c.Bd * 0.35f) * am;
        }
        float[] o = Seam(x, fade);
        for (int k = 0; k < 84; k++)
        {
            float f = r.R(260f, 880f), len = r.R(0.018f, 0.05f), amp = r.U(), ph = 0f;
            amp = 0.08f + 0.5f * amp * amp * amp;
            float[] g = Buf(len);
            for (int i = 0; i < g.Length; i++)
            {
                float u = (float)i / g.Length;
                ph += Tau * f * (1f + 0.7f * u) / SR;
                g[i] = MathF.Sin(ph) * MathF.Min(1f, u * 9f) * (1f - u) * (1f - u);
            }
            AddWrap(o, g, (int)(r.U() * (n - 1)), amp);
        }
        return Level(o, 0.13f);
    }

    /// Klik diody i przekaźnika. on = włączenie z krótkim piknięciem.
    public static float[] LedClick(bool on)
    {
        var r = new Rnd(on ? 71 : 72);
        float d = on ? 1f : 0.78f;
        float[] o = Buf(0.09f);
        Mode(o, 0, 1450f * d, 0.5f, 0.006f, 0f); Mode(o, 0, 3150f * d, 0.6f, 0.004f, 0f); Mode(o, 0, 5250f * d, 0.35f, 0.003f, 0f);
        for (int i = 0; i < 60; i++) o[i] += r.N() * 0.3f * (1f - i / 60f);
        if (on)
        {
            int at = (int)(0.012f * SR), n = (int)(0.05f * SR);
            for (int i = 0; i < n; i++) o[at + i] += 0.12f * MathF.Sin(Tau * 1975f * i / SR) * MathF.Sin(MathF.PI * i / n);
        }
        return Shot(o, 0.7f, 0f, 0.01f);
    }

    /// Wydech: szum przez "usta" ułożone w długie "fuu".
    public static float[] ExhaleLoop()
    {
        var r = new Rnd(62);
        int n = (int)(2.4f * SR), fade = 7000;
        float[] x = new float[n + fade];
        var p = new Pink(r);
        var a = new Svf(620f, 1.3f); var b = new Svf(1550f, 1.6f); var c = new Svf(3900f, 0.9f); var lp = new Svf(7000f, 0.7f);
        float am = 1f, goal = 1f;
        for (int i = 0; i < x.Length; i++)
        {
            if (i % 1400 == 0) goal = r.R(0.75f, 1.15f);
            am += (goal - am) * 0.0025f;
            if ((i & 63) == 0) a.Set(620f * (0.85f + 0.2f * am), 1.3f);
            float w = p.Next() + r.N() * 0.18f;
            a.Step(w); b.Step(w); c.Step(w);
            lp.Step(a.Bd * 1.1f + b.Bd * 0.7f + c.Bd * 0.8f);
            x[i] = lp.Lo * am;
        }
        return Level(Seam(x, fade), 0.15f);
    }

    /// Bicie serca. Nasycenie dodaje harmoniczne, żeby było słychać je też z głośników laptopa.
    public static float[] Heart()
    {
        float[] o = Buf(0.42f);
        float ph = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, u = t - 0.155f;
            float e = t < 0.012f ? t / 0.012f : MathF.Exp(-(t - 0.012f) / 0.05f);
            float e2 = u < 0f ? 0f : u < 0.01f ? u / 0.01f : MathF.Exp(-(u - 0.01f) / 0.042f);
            float f = u < 0f ? 58f + 44f * MathF.Exp(-t / 0.03f) : 72f + 40f * MathF.Exp(-u / 0.025f);
            ph += Tau * f / SR;
            o[i] = MathF.Tanh(4.5f * (MathF.Sin(ph) + 0.35f) * (e + 0.7f * e2)) * MathF.Min(1f, 1.2f * (e + 0.7f * e2));
        }
        var lp = new Svf(520f, 0.9f);
        for (int i = 0; i < o.Length; i++) { lp.Step(o[i]); o[i] = lp.Lo + lp.Bd * 1.1f; }
        return Shot(o, 0.85f, 0.002f, 0.05f);
    }

    /// Kaszel: wybuchowy szum, potem chrapliwy głos przez formanty krtani.
    public static float[] Cough(int v)
    {
        var r = new Rnd(700 + v * 3);
        int bursts = v == 1 ? 3 : 2;
        float[] o = Buf(0.36f * bursts + 0.22f);
        float t0 = 0f;
        for (int b = 0; b < bursts; b++)
        {
            float len = r.R(0.17f, 0.24f) * (b == bursts - 1 ? 1.35f : 1f), amp = b == 0 ? 1f : r.R(0.62f, 0.92f);
            int at = (int)(t0 * SR), n = (int)(len * SR);
            var f1 = new Svf(720f, 5f); var f2 = new Svf(1280f, 7f); var f3 = new Svf(2550f, 8f); var f4 = new Svf(3700f, 6f); var hp = new Svf(1700f, 0.8f);
            float ph = 0f, f0 = (v == 2 ? 104f : 128f) * r.R(0.93f, 1.07f), jit = 1f;
            for (int i = 0; i < n && at + i < o.Length; i++)
            {
                float t = (float)i / SR, u = (float)i / n;
                if ((i & 63) == 0)
                {
                    f1.Set(Lerp(760f, 500f, u), 5f); f2.Set(Lerp(1250f, 1480f, u), 7f);
                    f3.Set(Lerp(2550f, 2380f, u), 8f);
                }
                ph += f0 * jit * (1.25f - 0.45f * u) / SR;
                if (ph >= 1f) { ph -= 1f; jit = 1f + 0.13f * r.N(); }
                float close = MathF.Min(1f, (1f - u) * 6f), w = r.N();
                float en = MathF.Min(1f, t / 0.0015f) * (MathF.Exp(-t / 0.028f) + 0.32f * MathF.Exp(-t / 0.11f)) * close;
                float ev = Smooth((t - 0.018f) / 0.03f) * MathF.Exp(-u * 1.9f) * close * (0.7f + 0.3f * jit);
                float x = w * en + Glottis(ph) * 1.5f * ev;
                f1.Step(x); f2.Step(x); f3.Step(x); f4.Step(x); hp.Step(w * en);
                float s = f1.Bd * 1.5f + f2.Bd * 1.15f + f3.Bd * 0.65f + f4.Bd * 0.4f + hp.Hi * 0.16f;
                o[at + i] += MathF.Tanh(s * 1.7f) * amp;
            }
            t0 += len + r.R(0.045f, 0.1f);
        }
        return Shot(o, 0.88f, 0f, 0.03f);
    }

    // ---------- 4. zeszyt i okno ----------

    /// Jedno machnięcie zeszytem: podmuch i trzepot kartek.
    public static float[] Flap(int seed)
    {
        var r = new Rnd(800 + seed);
        float[] o = Buf(0.24f);
        var wh = new Svf(700f, 1f); var p1 = new Svf(2700f, 1.4f); var p2 = new Svf(5100f, 1.2f);
        float grain = 0f, mid = r.R(0.085f, 0.1f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, env = Bump(t, mid, 0.055f);
            if ((i & 31) == 0) wh.Set(450f + 1000f * env, 1f);
            if (r.U() < 0.0045f + 0.02f * env) grain = r.R(0.3f, 1.2f);
            grain *= 0.986f;
            float w = r.N();
            wh.Step(w); p1.Step(w * grain); p2.Step(w * grain);
            float snap = Bump(t, mid + 0.055f, 0.012f);
            o[i] = wh.Bd * env * 0.9f + (p1.Bd + p2.Bd * 0.7f) * (0.75f * env + 1.1f * snap);
        }
        return Shot(o, 0.8f, 0.004f, 0.04f);
    }

    public static float[] WindowSqueak()
    {
        float[] o = Creak(2, 1);
        float ph = 0f;
        int n = o.Length;
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n;
            ph += Tau * (1350f + 520f * MathF.Sin(MathF.PI * u) + 60f * MathF.Sin(u * 41f)) / SR;
            o[i] += (MathF.Sin(ph) + 0.35f * MathF.Sin(2f * ph)) * 0.13f * Bump(u, 0.45f, 0.2f);
        }
        // puszcza klamka
        Mode(o, 0, 640f, 0.45f, 0.018f, 0f); Mode(o, 0, 1720f, 0.4f, 0.01f, 0f); Mode(o, 0, 2900f, 0.25f, 0.007f, 0f);
        return Shot(o, 0.8f, 0.0005f, 0.05f);
    }

    /// Trzask okna: rama, odbicie i brzęk szyby.
    public static float[] WindowSlam()
    {
        var r = new Rnd(82);
        float[] o = Buf(0.75f);
        int again = (int)(0.082f * SR);
        for (int k = 0; k < 2; k++)
        {
            int at = k * again; float a = k == 0 ? 1f : 0.34f;
            Mode(o, at, 72f, 1.0f * a, 0.075f, 0f); Mode(o, at, 131f, 0.8f * a, 0.055f, 0f); Mode(o, at, 224f, 0.6f * a, 0.035f, 0f);
            Mode(o, at, 510f, 0.45f * a, 0.02f, 0f); Mode(o, at, 1180f, 0.3f * a, 0.012f, 0f);
        }
        for (int k = 0; k < 26; k++)
        {
            float t = 0.004f + 0.24f * r.U() * r.U();
            Mode(o, (int)(t * SR), r.R(1700f, 5200f), 0.17f * r.R(0.3f, 1f) * (1f - t * 2.4f), r.R(0.012f, 0.05f), 0f);
        }
        var lp = new Svf(1100f, 0.7f);
        for (int i = 0; i < (int)(0.2f * SR); i++) { lp.Step(r.N()); o[i] += lp.Lo * 1.6f * MathF.Exp(-i / (0.02f * SR)); }
        return Shot(o, 0.9f, 0.0004f, 0.1f);
    }

    public static float[] WindLoop()
    {
        var r = new Rnd(83);
        int n = 7 * SR, fade = 22050;
        float[] x = new float[n + fade];
        var p = new Pink(r);
        var a = new Svf(480f, 1.8f); var b = new Svf(150f, 0.7f); var c = new Svf(1000f, 14f);
        float am = 1f;
        for (int i = 0; i < x.Length; i++)
        {
            if ((i & 63) == 0)
            {
                float t = (float)(i % n) / n * Tau;                       // LFO okresowe w pętli
                float l = 0.5f * MathF.Sin(t + 0.4f) + 0.32f * MathF.Sin(2f * t + 2f) + 0.18f * MathF.Sin(5f * t + 1f);
                a.Set(470f * (1f + 0.42f * l), 1.8f); c.Set(960f * (1f + 0.22f * l), 14f);
                am = 0.72f + 0.45f * l;
            }
            float w = p.Next();
            a.Step(w); b.Step(w); c.Step(w);
            x[i] = (a.Bd * 1.4f + b.Lo * 0.7f + c.Bd * 0.8f) * am;
        }
        return Level(Seam(x, fade), 0.14f);
    }

    // ---------- 5. głos ----------

    /// Sylaba bełkotu: spółgłoska (0 nosowa, 1 zwarta, 2 szczelinowa, 3 płynna) + samogłoska (a e i o u y).
    public static float[] Syllable(int onset, int vowel)
    {
        float[] v1 = new float[] { 720f, 560f, 300f, 530f, 330f, 410f };
        float[] v2 = new float[] { 1260f, 1720f, 2180f, 960f, 780f, 1640f };
        float[] v3 = new float[] { 2500f, 2480f, 2900f, 2420f, 2300f, 2450f };
        float[] s1 = new float[] { 260f, 240f, 280f, 310f };
        float[] s2 = new float[] { 1050f, 1650f, 1550f, 1180f };
        var r = new Rnd(900 + onset * 10 + vowel);
        float[] o = Buf(0.215f);
        var f1 = new Svf(400f, 5f); var f2 = new Svf(1200f, 9f); var f3 = new Svf(2500f, 12f); var f4 = new Svf(3400f, 10f);
        var fr = new Svf(4300f, 1.3f); var bu = new Svf(onset == 1 ? 1900f : 1200f, 1.2f); var lp = new Svf(3500f, 0.7f);
        float lead = onset == 2 ? 0.055f : onset == 1 ? 0.03f : 0.045f, glide = onset == 3 ? 0.055f : 0.035f;
        float ph = 0f, jit = 1f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, k = Smooth((t - lead) / glide), u = t / 0.215f;
            if ((i & 31) == 0)
            {
                f1.Set(Lerp(s1[onset], v1[vowel], k), Lerp(3.5f, 6f, k));
                f2.Set(Lerp(s2[onset], v2[vowel], k), 9f);
                f3.Set(Lerp(2350f, v3[vowel], k), 12f);
            }
            ph += 122f * jit * (1.05f - 0.12f * u) / SR;
            if (ph >= 1f) { ph -= 1f; jit = 1f + 0.012f * r.N(); }
            float pre = onset == 0 ? 0.5f : onset == 1 ? 0.12f : onset == 2 ? 0.1f : 0.42f;
            float av = Lerp(pre, 1f, k) * MathF.Min(1f, t / 0.012f) * MathF.Min(1f, (0.215f - t) / 0.06f);
            float w = r.N(), g = (Glottis(ph) + 0.03f * w) * av;
            f1.Step(g); f2.Step(g); f3.Step(g); f4.Step(g);
            float upper = onset == 0 ? Lerp(0.25f, 1f, k) : 1f;
            float s = f1.Bd * 1.35f + upper * (f2.Bd * 1.6f + f3.Bd * 1.0f + f4.Bd * 0.5f);
            if (onset == 2) { fr.Step(w); s += fr.Bd * 0.2f * Bump(t, 0.03f, 0.022f); }
            if (onset == 1) { bu.Step(w); s += bu.Bd * 0.55f * (t > lead ? MathF.Exp(-(t - lead) / 0.007f) : 0f); }
            lp.Step(s);
            o[i] = lp.Lo;
        }
        return Shot(o, 0.8f, 0.002f, 0.012f);
    }

    // ---------- 6. tło sali ----------

    public static float[] RoomTone()
    {
        var r = new Rnd(1001);
        int n = 6 * SR, fade = 22050;
        float[] x = new float[n + fade];
        var p = new Pink(r); var lp = new Svf(420f, 0.6f); var air = new Svf(5200f, 0.6f);
        for (int i = 0; i < x.Length; i++)
        {
            float w = p.Next();
            lp.Step(w); air.Step(w);
            x[i] = lp.Lo + air.Bd * 0.16f;
        }
        return Level(Seam(x, fade), 0.12f);
    }

    /// Świetlówki: 100 Hz i harmoniczne, lekkie dudnienie między dwiema oprawami. Pętla 1 s = całe okresy.
    public static float[] LampHum()
    {
        var r = new Rnd(1002);
        float[] o = new float[SR];
        for (int h = 1; h <= 26; h++)
        {
            float a = 1f / (1f + 0.55f * h) * (h % 2 == 0 ? 0.8f : 1f) * r.R(0.6f, 1.2f);
            if (h >= 17 && h <= 21) a *= 2.2f;                            // cienkie "bzz" dławika
            Tone(o, 100f * h, a, r.U() * Tau);
            if (h < 9) Tone(o, 100f * h + 1f, a * 0.35f, r.U() * Tau);
        }
        return Level(o, 0.12f);
    }

    public static float[] ClockTick(bool tock)
    {
        var r = new Rnd(tock ? 1012 : 1011);
        float d = tock ? 0.84f : 1f;
        float[] o = Buf(0.12f);
        for (int k = 0; k < 2; k++)
        {
            int at = (int)(k * 0.011f * SR); float a = k == 0 ? 0.4f : 1f;
            Mode(o, at, 430f * d, 0.35f * a, 0.018f, 0f); Mode(o, at, 1270f * d, 0.4f * a, 0.011f, 0f);
            Mode(o, at, 2350f * d, 0.55f * a, 0.007f, 0f); Mode(o, at, 4100f * d, 0.35f * a, 0.004f, 0f);
            for (int i = 0; i < 50; i++) o[at + i] += r.N() * 0.25f * a * (1f - i / 50f);
        }
        return Shot(o, 0.8f, 0f, 0.02f);
    }

    // ---------- 7. napięcie i muzyka ----------

    /// Dron: rozstrojone smyczki nisko, z małą sekundą. 4 s, częstotliwości co 0.25 Hz.
    public static float[] Drone()
    {
        var r = new Rnd(1101);
        float[] o = new float[4 * SR];
        float[] f = new float[] { 55f, 55.5f, 58.25f, 82.5f, 110.25f, 116.5f };
        float[] a = new float[] { 1f, 0.8f, 0.55f, 0.4f, 0.45f, 0.3f };
        for (int k = 0; k < f.Length; k++)
            for (int h = 1; h <= 10; h++)
                Tone(o, f[k] * h, a[k] * (h == 1 ? 0.55f : 1f / MathF.Pow(h, 0.85f)) * MathF.Exp(-f[k] * h / 420f), r.U() * Tau);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / o.Length * Tau;
            o[i] *= 0.82f + 0.18f * MathF.Sin(t * 2f);
        }
        return Level(o, 0.16f);
    }

    /// Pojedynczy puls napięcia: stłumiony bęben z odrobiną harmonicznych.
    public static float[] Pulse()
    {
        float[] o = Buf(0.34f);
        float ph = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = MathF.Min(1f, t / 0.004f) * MathF.Exp(-t / 0.075f);
            ph += Tau * (62f + 80f * MathF.Exp(-t / 0.02f)) / SR;
            o[i] = MathF.Tanh(3f * (MathF.Sin(ph) + 0.25f)) * e * 0.7f;
        }
        Mode(o, 0, 233f, 0.38f, 0.045f, 0f); Mode(o, 0, 370f, 0.3f, 0.03f, 0f); Mode(o, 0, 620f, 0.16f, 0.016f, 0f);
        return Shot(o, 0.85f, 0.001f, 0.06f);
    }

    /// Szarpnięta struna: harmoniczne z miejscem szarpnięcia, wyższe gasną szybciej.
    static float[] Pluck(float midi, float ring, float bright, float seconds, int seed)
    {
        var r = new Rnd(1200 + seed + (int)midi);
        float[] o = Buf(seconds);
        float f = Freq(midi);
        for (int h = 1; h <= 12; h++)
        {
            float fh = f * h * MathF.Sqrt(1f + 0.00035f * h * h);
            if (fh > 6500f) break;
            float a = MathF.Abs(MathF.Sin(h * MathF.PI * 0.21f)) * MathF.Pow(bright, h - 1f) * (h == 1 && f < 130f ? 0.6f : 1f);
            Mode(o, 0, fh, a, ring / (1f + 0.42f * (h - 1f)), r.R(-0.25f, 0.25f));
        }
        var lp = new Svf(900f, 0.8f);
        int n = Math.Min(o.Length, (int)(0.03f * SR));                    // opuszka na strunie
        for (int i = 0; i < n; i++) { lp.Step(r.N()); o[i] += lp.Lo * 0.55f * MathF.Exp(-i / (0.006f * SR)); }
        return Shot(o, 1f, 0.0015f, seconds * 0.35f);
    }

    /// Skradanka: 8 taktów w d-moll, kontrabas pizzicato i dwie odpowiedzi skrzypiec pizzicato.
    public static float[] MusicBass()
    {
        // takt, miejsce w ćwierćnutach (0.667 = ósemka swingowa), nuta MIDI, siła
        float[] s = new float[] {
            0, 0f, 38, 1f,      0, 1.667f, 41, 0.6f,  0, 2.667f, 44, 0.55f, 0, 3f, 43, 0.85f,
            1, 0.667f, 41, 0.6f, 1, 1f, 38, 0.85f,    1, 3f, 33, 0.75f,     1, 3.667f, 37, 0.6f,
            2, 0f, 38, 1f,      2, 1.667f, 41, 0.6f,  2, 2.667f, 47, 0.6f,  2, 3f, 46, 0.85f,
            3, 0.667f, 45, 0.6f, 3, 1f, 41, 0.8f,     3, 2f, 40, 0.75f,     3, 2.667f, 39, 0.6f,
            4, 0f, 43, 1f,      4, 1.667f, 46, 0.6f,  4, 2.667f, 49, 0.55f, 4, 3f, 48, 0.85f,
            5, 0.667f, 46, 0.6f, 5, 1f, 43, 0.85f,    5, 3f, 38, 0.75f,     5, 3.667f, 42, 0.6f,
            6, 0f, 46, 0.95f,   6, 1f, 45, 0.6f,      6, 2f, 44, 0.9f,      6, 3f, 43, 0.6f,
            7, 0f, 33, 1f,      7, 1.667f, 33, 0.5f,  7, 2.667f, 37, 0.7f,  7, 3.333f, 40, 0.6f };
        float[] hi = new float[] {
            1, 1.667f, 74, 0.5f, 1, 2f, 77, 0.6f,     3, 3f, 73, 0.5f,      3, 3.333f, 76, 0.45f, 3, 3.667f, 73, 0.4f,
            5, 1.667f, 79, 0.5f, 5, 2f, 77, 0.6f,     7, 0.667f, 81, 0.4f,  7, 1f, 80, 0.55f };
        float[] o = new float[32 * BeatLen];
        float[][] cache = new float[128][];
        for (int i = 0; i < s.Length; i += 4) Note(o, cache, s, i, 0.42f, 0.74f, 0.95f, 0.8f);
        for (int i = 0; i < hi.Length; i += 4) Note(o, cache, hi, i, 0.09f, 0.6f, 0.35f, 0.3f);
        return Level(o, 0.13f);
    }

    static void Note(float[] o, float[][] cache, float[] s, int i, float ring, float bright, float len, float gain)
    {
        int m = (int)s[i + 2];
        if (cache[m] == null) cache[m] = Pluck(m, ring, bright, len, 0);
        AddWrap(o, cache[m], (int)((s[i] * 4f + s[i + 1]) * BeatLen), s[i + 3] * gain);
    }

    /// Miotełki: 2 takty, koliste szurnięcia i lekkie uderzenia na 2 i 4.
    public static float[] MusicBrushes()
    {
        var r = new Rnd(1301);
        float[] o = new float[8 * BeatLen];
        for (int b = 0; b < 8; b++)
        {
            Swish(o, r, b * BeatLen, 0.52f, b % 2 == 1 ? 0.5f : 0.3f, 3600f);
            if (b % 2 == 1) Swish(o, r, b * BeatLen, 0.10f, 1f, 5200f);
            if (b % 2 == 1 || b == 6) Swish(o, r, (int)((b + 0.667f) * BeatLen), 0.07f, 0.45f, 6000f);
        }
        return Level(o, 0.08f);
    }

    static void Swish(float[] o, Rnd r, int at, float len, float amp, float fc)
    {
        float[] g = Buf(len);
        var bp = new Svf(fc, 0.8f); var hp = new Svf(1800f, 0.7f);
        for (int i = 0; i < g.Length; i++)
        {
            float u = (float)i / g.Length;
            if ((i & 63) == 0) bp.Set(fc * (0.8f + 0.5f * MathF.Sin(MathF.PI * u)), 0.8f);
            bp.Step(r.N()); hp.Step(bp.Bd);
            float env = len > 0.3f ? MathF.Sin(MathF.PI * u) * MathF.Sin(MathF.PI * u) : MathF.Min(1f, u * 25f) * (1f - u) * (1f - u);
            g[i] = hp.Hi * env;
        }
        AddWrap(o, g, at, amp);
    }

    // ---------- 8. stingery i UI ----------

    /// Akord smyczkowo-dęty: suma piłopodobnych tonów z własną obwiednią.
    static void Chord(float[] o, float[] notes, float amp, float attack, float tau, float tremolo)
    {
        float[] t = new float[o.Length];
        for (int k = 0; k < notes.Length; k++)
        {
            float f = Freq(notes[k]);
            for (int h = 1; h <= 9 && f * h < 7000f; h++)
            {
                Tone(t, f * h, 1f / MathF.Pow(h, 1.25f), k + h * 0.7f);
                Tone(t, f * h * 1.004f, 0.6f / MathF.Pow(h, 1.25f), k * 2f + h);
            }
        }
        for (int i = 0; i < o.Length; i++)
        {
            float s = (float)i / SR;
            float e = MathF.Min(1f, s / attack) * MathF.Exp(-MathF.Max(0f, s - attack) / tau);
            if (tremolo > 0f) e *= 0.6f + 0.4f * MathF.Sin(Tau * tremolo * s - 1.5f);
            o[i] += t[i] * e * amp / notes.Length;
        }
    }

    /// Złapany: uderzenie i klaster małych sekund z trytonem.
    public static float[] Caught()
    {
        var r = new Rnd(1401);
        float[] o = Buf(2.1f);
        Chord(o, new float[] { 38f, 50f, 51f, 56f, 62f, 63f, 68f }, 2.2f, 0.012f, 0.55f, 0f);
        float ph = 0f;
        var lp = new Svf(2200f, 0.7f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR;
            ph += Tau * (36f + 74f * MathF.Exp(-t / 0.05f)) / SR;
            lp.Step(r.N());
            o[i] += MathF.Tanh(2f * MathF.Sin(ph)) * 0.8f * MathF.Exp(-t / 0.28f) + lp.Lo * 0.9f * MathF.Exp(-t / 0.035f);
        }
        return Shot(o, 0.92f, 0.0005f, 0.5f);
    }

    /// Wygrana: IV - V7 - I w D-dur, pizzicato z dzwonkami.
    public static float[] Won()
    {
        float[] o = Buf(2.2f);
        float[] seq = new float[] {
            0f, 43, 0.8f, 0f, 59, 0.45f, 0f, 62, 0.45f, 0f, 67, 0.5f,
            0.19f, 45, 0.8f, 0.19f, 61, 0.45f, 0.19f, 64, 0.45f, 0.19f, 67, 0.5f,
            0.44f, 38, 1f, 0.44f, 50, 0.6f, 0.45f, 62, 0.5f, 0.465f, 66, 0.55f, 0.48f, 69, 0.55f, 0.50f, 74, 0.65f };
        for (int i = 0; i < seq.Length; i += 3)
        {
            bool last = seq[i] > 0.4f;
            AddWrap(o, Pluck(seq[i + 1], last ? 0.5f : 0.16f, 0.72f, last ? 1.6f : 0.5f, 3), (int)(seq[i] * SR), seq[i + 2] * 0.5f);
        }
        float[] bt = new float[] { 0f, 0.19f, 0.50f }; float[] bn = new float[] { 83f, 85f, 86f };
        for (int k = 0; k < 3; k++) Chime(o, (int)(bt[k] * SR), Freq(bn[k]), k == 2 ? 0.34f : 0.2f, k == 2 ? 0.45f : 0.16f);
        return Shot(o, 0.85f, 0.0005f, 0.4f);
    }

    static void Chime(float[] o, int at, float f, float amp, float tau)
    {
        Mode(o, at, f, amp, tau, 0f); Mode(o, at, f * 2.76f, amp * 0.35f, tau * 0.4f, 0f); Mode(o, at, f * 5.4f, amp * 0.14f, tau * 0.18f, 0f);
    }

    /// Próg podejrzeń. hard=false: 0.5, ostrzegawcze dwie nuty; hard=true: 0.8, ostry tryton.
    public static float[] Alarm(bool hard)
    {
        float[] o = Buf(hard ? 1.0f : 0.95f);
        if (hard)
        {
            Chord(o, new float[] { 57f, 63f, 75f, 76f, 81f }, 1f, 0.01f, 0.30f, 15f);
            Mode(o, 0, 92f, 0.35f, 0.09f, 0f); Mode(o, 0, 184f, 0.3f, 0.06f, 0f);
        }
        else
        {
            AddWrap(o, Pluck(50f, 0.28f, 0.8f, 0.6f, 5), 0, 0.6f);
            AddWrap(o, Pluck(51f, 0.34f, 0.8f, 0.7f, 6), (int)(0.17f * SR), 0.8f);
            AddWrap(o, Pluck(45f, 0.34f, 0.8f, 0.7f, 7), (int)(0.17f * SR), 0.5f);
        }
        return Shot(o, 0.85f, 0.0005f, 0.2f);
    }

    /// Dzwonek szkolny: młoteczek 21 razy na sekundę w metalową czaszę, brzęk cewki, wybrzmienie.
    public static float[] SchoolBell()
    {
        var r = new Rnd(1501);
        float[] o = Buf(2.3f);
        float[] f = new float[] { 1180f, 1196f, 2460f, 3370f, 4680f, 6120f };
        float[] a = new float[] { 0.5f, 0.35f, 0.6f, 0.5f, 0.35f, 0.2f };
        float[] tau = new float[] { 0.30f, 0.28f, 0.16f, 0.11f, 0.07f, 0.04f };
        for (float t = 0f; t < 1.5f; t += 0.0476f * r.R(0.95f, 1.05f))
        {
            int at = (int)(t * SR); float hit = r.R(0.7f, 1f) * MathF.Min(1f, 0.5f + t * 6f);
            for (int k = 0; k < f.Length; k++) Mode(o, at, f[k], a[k] * hit * r.R(0.8f, 1.2f), tau[k], r.R(0f, 0.6f));
            for (int i = 0; i < 90; i++) o[at + i] += r.N() * 0.5f * hit * (1f - i / 90f);
        }
        for (int i = 0; i < (int)(1.5f * SR); i++)
        {
            float t = (float)i / SR, p = t * 100f - MathF.Floor(t * 100f);
            o[i] += (p < 0.5f ? 0.10f : -0.10f) * MathF.Min(1f, t * 40f) * MathF.Min(1f, (1.5f - t) * 40f);
        }
        return Shot(o, 0.85f, 0.001f, 0.3f);
    }

    /// Klik długopisu: wciśnięcie i sprężyna.
    public static float[] PenClick()
    {
        var r = new Rnd(1601);
        float[] o = Buf(0.13f);
        for (int k = 0; k < 2; k++)
        {
            int at = (int)(k * 0.042f * SR); float a = k == 0 ? 0.7f : 1f, d = k == 0 ? 0.86f : 1.05f;
            Mode(o, at, 1150f * d, 0.35f * a, 0.009f, 0f); Mode(o, at, 2750f * d, 0.6f * a, 0.006f, 0f);
            Mode(o, at, 4350f * d, 0.45f * a, 0.004f, 0f); Mode(o, at, 6300f * d, 0.25f * a, 0.003f, 0f);
            for (int i = 0; i < 40; i++) o[at + i] += r.N() * 0.3f * a * (1f - i / 40f);
        }
        return Shot(o, 0.75f, 0f, 0.02f);
    }

    /// Odhaczenie celu: ptaszek ołówkiem na kartce.
    public static float[] CheckMark()
    {
        var r = new Rnd(1602);
        float[] o = Buf(0.28f);
        var a = new Svf(3000f, 1.3f); var b = new Svf(6200f, 1f); var c = new Svf(480f, 2f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = 0.7f * Bump(t, 0.04f, 0.022f) + Bump(t, 0.145f, 0.045f);
            if ((i & 31) == 0) a.Set(t < 0.08f ? 2500f : 2700f + 9000f * (t - 0.08f), 1.3f);
            float w = r.N() * (0.6f + 0.4f * MathF.Sin(Tau * 170f * t));
            a.Step(w); b.Step(w); c.Step(w);
            o[i] = (a.Bd + b.Bd * 0.5f + c.Bd * 0.6f) * e;
        }
        return Shot(o, 0.75f, 0.003f, 0.04f);
    }

    /// Nagroda dźwiękowa po buchu, strojona przez PitchScale (nuta A5).
    public static float[] Plink()
    {
        float[] o = Buf(0.6f);
        AddWrap(o, Pluck(69f, 0.13f, 0.55f, 0.4f, 9), 0, 0.5f);
        Chime(o, 0, 880f, 0.5f, 0.12f);
        return Shot(o, 0.75f, 0.001f, 0.15f);
    }

    // ---------- zamiana na strumień ----------

    public static byte[] ToPcm(float[] x)
    {
        byte[] d = new byte[x.Length * 2];
        for (int i = 0; i < x.Length; i++)
        {
            int v = (int)(MathF.Max(-1f, MathF.Min(1f, x[i])) * 32767f);
            d[2 * i] = (byte)(v & 0xff);
            d[2 * i + 1] = (byte)((v >> 8) & 0xff);
        }
        return d;
    }

    /// Tylko z głównego wątku.
    public static AudioStreamWav ToWav(byte[] pcm, bool loop)
    {
        var s = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = SR, Stereo = false, Data = pcm };
        if (loop)
        {
            s.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            s.LoopBegin = 0;
            s.LoopEnd = pcm.Length / 2;
        }
        return s;
    }

    public static AudioStreamWav ToWav(float[] x, bool loop) => ToWav(ToPcm(x), loop);
}
