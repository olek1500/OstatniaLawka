using System;
using static OstatniaLawka.Synth;
using static OstatniaLawka.SynthEvents;

namespace OstatniaLawka;

/// Próbki boiska (WF), hospitanta, skupienia na egzaminie i knajpy z zakończenia. Czysta matematyka, liczona w tle razem z SynthEvents.
/// Dźwięki z boiska są bez pogłosu sali: mają najwyżej jedno echo od szkolnej ściany.
public static class SynthPitch
{
    // ---------- klocki ----------

    // Formanty krzyczanych głosek: usta otwarte szerzej niż w bełkocie, więc pierwszy formant jest wyżej.
    static readonly float[] A = new float[] { 790f, 1320f, 2600f };
    static readonly float[] O = new float[] { 590f, 980f, 2500f };
    static readonly float[] E = new float[] { 640f, 1780f, 2600f };
    static readonly float[] I = new float[] { 350f, 2150f, 2850f };
    static readonly float[] U = new float[] { 410f, 830f, 2400f };
    static readonly float[] M = new float[] { 290f, 1080f, 2300f };

    /// Głoska z całego gardła: wysokość wspina się z p0 do pm i opada do p1, barwa przechodzi z fa w fb pod koniec.
    static void Yell(float[] o, float from, float dur, float p0, float pm, float p1, float[] fa, float[] fb, float amp, Rnd r)
    {
        var f1 = new Svf(fa[0], 4f); var f2 = new Svf(fa[1], 7f); var f3 = new Svf(fa[2], 9f);
        int at = (int)(from * SR), n = (int)(dur * SR);
        float ph = 0f, jit = 1f;
        for (int i = 0; i < n && at + i < o.Length; i++)
        {
            float u = (float)i / n;
            if ((i & 31) == 0)
            {
                float k = Smooth((u - 0.40f) / 0.55f);
                f1.Set(Lerp(fa[0], fb[0], k), 4f); f2.Set(Lerp(fa[1], fb[1], k), 7f); f3.Set(Lerp(fa[2], fb[2], k), 9f);
            }
            float p = u < 0.38f ? Lerp(p0, pm, Smooth(u / 0.38f)) : Lerp(pm, p1, Smooth((u - 0.38f) / 0.62f));
            ph += p * jit / SR;
            if (ph >= 1f) { ph -= 1f; jit = 1f + 0.018f * r.N(); }
            float g = MathF.Tanh(2.4f * Glottis(ph)) + 0.05f * r.N();        // napięta krtań: ostre zbocza
            f1.Step(g); f2.Step(g); f3.Step(g);
            o[at + i] += (f1.Bd * 1.3f + f2.Bd * 1.4f + f3.Bd * 0.8f) * amp * MathF.Min(1f, i / (0.012f * SR)) * MathF.Min(1f, (n - i) / (0.05f * SR));
        }
    }

    /// Otwarta przestrzeń: powietrze zjada górę, po 0,15 s cicho wraca ściana szkoły.
    static float[] Open(float[] x, float cut, float echo)
    {
        int d = (int)(0.153f * SR);
        float[] o = new float[x.Length + d];
        var lp = new Svf(cut, 0.7f);
        float back = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            lp.Step(i < x.Length ? x[i] : 0f);
            back += 0.13f * ((i >= d ? x[i - d] : 0f) - back);
            o[i] = lp.Lo + back * echo;
        }
        return o;
    }

    // ---------- tło boiska ----------

    /// Miasto za płotem: niski pomruk i trzy samochody, które przejeżdżają gdzieś dalej.
    public static float[] CityLoop()
    {
        var r = new Rnd(4000);
        int n = 9 * SR, fade = 22050;
        float[] x = new float[n + fade], at = new float[] { 1.4f, 4.2f, 7.3f }, amp = new float[] { 0.7f, 1f, 0.55f };
        var p = new Pink(r); var lo = new Svf(210f, 0.6f); var hum = new Svf(430f, 0.9f); var tyre = new Svf(860f, 0.8f);
        float car = 0f;
        for (int i = 0; i < x.Length; i++)
        {
            if ((i & 63) == 0)
            {
                float t = (float)(i % n) / SR;
                car = 0f;
                for (int k = 0; k < at.Length; k++)
                {
                    float d = MathF.Abs(t - at[k]);
                    car += amp[k] * Bump(MathF.Min(d, 9f - d), 0f, 1.1f);     // obwiednia zawija się razem z pętlą
                }
            }
            float w = p.Next();
            lo.Step(w); hum.Step(w); tyre.Step(w);
            x[i] = lo.Lo * 0.42f + hum.Bd * (0.45f + 0.8f * car) + tyre.Bd * (0.10f + 0.45f * car);
        }
        return Level(Seam(x, fade), 0.12f);
    }

    /// Jedno stąpnięcie po sztucznej trawie: miękkie podłoże i chrzęst granulatu. Bez obcasa.
    static void Turf(float[] o, float from, float amp, Rnd r)
    {
        int at = (int)(from * SR);
        Mode(o, at, r.R(88f, 112f), 0.26f * amp, 0.018f, 0f); Mode(o, at, r.R(215f, 275f), 0.30f * amp, 0.014f, 0f);
        Puff(o, from, 0.005f, 0.018f, r.R(480f, 680f), 0.7f, 1.1f * amp, r);
        Puff(o, from + 0.012f, 0.012f, 0.016f, r.R(1500f, 2300f), 0.8f, 0.75f * amp, r);
    }

    /// Bieg gromady: ośmiu ludzi, każdy z własnym tempem. Głośność i tempo prowadzi dyrektor.
    public static float[] RunLoop()
    {
        var r = new Rnd(4010);
        int n = (int)(3.2f * SR);
        float[] o = new float[n];
        for (int k = 0; k < 8; k++)
        {
            int steps = 8 + k % 3;                                          // 2,5-3,1 kroku na sekundę, równo w pętli
            float off = r.U(), own = r.R(0.55f, 1f);
            for (int s = 0; s < steps; s++)
            {
                float[] g = Buf(0.17f);
                Turf(g, 0f, 1f, r);
                float t = (s + off + 0.07f * r.N()) / steps;
                AddWrap(o, g, (int)((t - MathF.Floor(t)) * (n - 1)), own * r.R(0.7f, 1f));
            }
        }
        return Level(o, 0.13f);
    }

    /// Krok trenera na murawie.
    public static float[] TurfStep(int v)
    {
        var r = new Rnd(4020 + v);
        float[] o = Buf(0.22f);
        Turf(o, 0f, 1f, r);
        Puff(o, 0.075f, 0.02f, 0.014f, 1700f, 0.9f, 0.2f, r);              // korki wychodzą z trawy
        return Shot(o, 0.8f, 0.001f, 0.05f);
    }

    // ---------- piłka ----------

    /// Kopnięcie. v 0-1: podanie wewnętrzną częścią stopy, 2: strzał z całej siły.
    public static float[] Kick(int v)
    {
        var r = new Rnd(4100 + v);
        bool hard = v == 2;
        float[] o = Buf(hard ? 0.45f : 0.24f);
        float ph = 0f, tau = hard ? 0.055f : 0.024f, f0 = hard ? 88f : 125f, f1 = hard ? 150f : 60f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR;
            ph += Tau * (f0 + f1 * MathF.Exp(-t / 0.016f)) / SR;            // skóra ugina się i oddaje
            o[i] = MathF.Tanh((hard ? 2.4f : 1.2f) * MathF.Sin(ph)) * MathF.Exp(-t / tau) * (hard ? 0.55f : 0.42f);
        }
        float ring = hard ? 1f : 0.6f;
        Mode(o, 0, hard ? 262f : 298f, 0.55f * ring, 0.034f, 0f); Mode(o, 0, hard ? 455f : 510f, 0.26f * ring, 0.020f, 0f); Mode(o, 0, 815f, 0.14f * ring, 0.010f, 0f);
        Puff(o, 0f, 0.0015f, hard ? 0.011f : 0.007f, hard ? 1150f : 640f, 0.8f, hard ? 2.2f : 0.9f, r);
        Puff(o, 0.008f, 0.012f, 0.02f, 1900f, 0.8f, hard ? 0.28f : 0.10f, r);
        return Shot(hard ? Open(o, 5200f, 0.30f) : o, 0.88f, 0.0006f, 0.05f);
    }

    /// Świst lecącej piłki. Pętla, bo leci tam, gdzie leci: głośność, wysokość i miejsce prowadzi dyrektor.
    public static float[] Whiz()
    {
        var r = new Rnd(4110);
        int n = SR, fade = 6000;
        float[] x = new float[n + fade];
        var a = new Svf(760f, 3.2f); var b = new Svf(1520f, 4f); var c = new Svf(2700f, 1.2f);
        for (int i = 0; i < x.Length; i++)
        {
            float t = (float)i / SR, spin = 0.72f + 0.28f * MathF.Sin(Tau * 17f * t), w = r.N();
            a.Step(w); b.Step(w); c.Step(w);
            x[i] = (a.Bd * 1.1f + b.Bd * 0.7f + c.Bd * 0.22f) * spin;
        }
        return Level(Seam(x, fade), 0.15f);
    }

    /// Piłka w rękawicach: głuche klapnięcie i ściśnięcie palców.
    public static float[] Gloves()
    {
        var r = new Rnd(4120);
        float[] o = Buf(0.36f);
        Mode(o, 0, 112f, 0.55f, 0.038f, 0f); Mode(o, 0, 226f, 0.85f, 0.034f, 0f); Mode(o, 0, 372f, 0.75f, 0.026f, 0f);
        Puff(o, 0f, 0.0015f, 0.026f, 560f, 0.8f, 2.8f, r);
        Puff(o, 0f, 0.001f, 0.007f, 1450f, 0.9f, 1.1f, r);
        Puff(o, 0.085f, 0.022f, 0.03f, 760f, 0.8f, 0.32f, r);
        return Shot(o, 0.88f, 0.0006f, 0.06f);
    }

    // ---------- skok bramkarza (tuż przy uchu, więc bez echa) ----------

    /// Wybicie: korki szurają po murawie, a zaraz potem krótki świst powietrza koło głowy.
    public static float[] Leap()
    {
        var r = new Rnd(4160);
        float[] o = Buf(0.52f);
        Turf(o, 0f, 0.9f, r);
        Puff(o, 0.015f, 0.03f, 0.045f, 1150f, 0.7f, 1.0f, r);
        Puff(o, 0.05f, 0.035f, 0.035f, 2300f, 0.8f, 0.55f, r);
        var air = new Svf(500f, 1.6f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = Bump(t, 0.19f, 0.085f);
            if ((i & 31) == 0) air.Set(480f + 950f * e, 1.6f);              // najszybciej w połowie lotu, więc tam najwyżej
            air.Step(r.N());
            o[i] += air.Bd * e * 1.1f;
        }
        return Shot(o, 0.8f, 0.002f, 0.08f);
    }

    /// Lądowanie na trawie. v 0: na nogi po wyskoku w górę, 1: całym bokiem po rzucie, ciężej, niżej i z poślizgiem.
    public static float[] Flop(int v)
    {
        var r = new Rnd(4170 + v);
        float[] o = Buf(v == 0 ? 0.3f : 0.62f);
        if (v == 0)
        {
            Mode(o, 0, 84f, 0.55f, 0.026f, 0f);
            Turf(o, 0f, 0.8f, r);
            Turf(o, 0.034f, 0.6f, r);                                       // druga noga chwilę później
            return Shot(o, 0.8f, 0.001f, 0.05f);
        }
        Mode(o, 0, 72f, 0.42f, 0.050f, 0f); Mode(o, 0, 122f, 0.42f, 0.036f, 0f); Mode(o, (int)(0.045f * SR), 96f, 0.24f, 0.040f, 0f);   // biodro, potem bark
        Mode(o, 0, 232f, 0.40f, 0.024f, 0f);                                // tyle środka, żeby upadek było słychać i z głośnika laptopa
        Puff(o, 0f, 0.004f, 0.034f, 330f, 0.7f, 2.9f, r);
        Puff(o, 0.045f, 0.006f, 0.03f, 430f, 0.7f, 1.7f, r);
        Puff(o, 0.01f, 0.012f, 0.05f, 950f, 0.7f, 0.55f, r);
        Puff(o, 0.10f, 0.05f, 0.085f, 1500f, 0.7f, 0.26f, r);               // poślizg po granulacie
        return Shot(o, 0.88f, 0.0015f, 0.1f);
    }

    /// Kilka osób klaszcze po obronie, każda swoim tempem, coraz rzadziej.
    public static float[] Applause()
    {
        var r = new Rnd(4130);
        float[] o = Buf(2.1f);
        for (int k = 0; k < 5; k++)
        {
            float t = r.R(0f, 0.22f), gap = r.R(0.19f, 0.27f), f = r.R(820f, 1350f), own = r.R(0.55f, 1f);
            for (int c = 0; c < 9 && t < 1.95f; c++)
            {
                float a = own * r.R(0.75f, 1f) * (1f - 0.075f * c);
                Puff(o, t, 0.0012f, 0.0075f, f * r.R(0.94f, 1.06f), 0.9f, 1.3f * a, r);
                Puff(o, t, 0.001f, 0.004f, 2.3f * f, 1f, 0.45f * a, r);
                Mode(o, (int)(t * SR), 0.42f * f, 0.16f * a, 0.009f, 0f);
                t += gap * (1f + 0.035f * c) * r.R(0.94f, 1.06f);
            }
        }
        return Shot(Open(o, 4200f, 0.30f), 0.8f, 0.0008f, 0.2f);
    }

    /// Piłka w siatce: sznurki napinają się, szeleszczą i opadają.
    public static float[] Net()
    {
        var r = new Rnd(4140);
        float[] o = Buf(0.95f);
        var a = new Svf(1300f, 0.9f); var b = new Svf(2500f, 1.1f); var c = new Svf(560f, 0.9f);
        float grain = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = Bump(t, 0.07f, 0.055f) + 0.55f * Bump(t, 0.26f, 0.09f) + 0.28f * Bump(t, 0.52f, 0.14f);
            if (r.U() < 0.004f + 0.02f * e) grain = r.R(0.3f, 1.1f);         // oczka ślizgają się po piłce
            grain *= 0.988f;
            float w = r.N() * (0.35f + grain);
            a.Step(w); b.Step(w); c.Step(w);
            o[i] = (a.Bd + b.Bd * 0.55f + c.Bd * 0.8f) * e;
        }
        Mode(o, (int)(0.05f * SR), 92f, 0.35f, 0.04f, 0f);
        return Shot(o, 0.8f, 0.004f, 0.12f);
    }

    /// Pudło: piłka w siatkę płotu. Druty dzwonią i drgają jeszcze chwilę.
    public static float[] Fence()
    {
        var r = new Rnd(4150);
        float[] o = Buf(1.25f);
        Mode(o, 0, 118f, 0.6f, 0.035f, 0f); Mode(o, 0, 236f, 0.4f, 0.022f, 0f);
        Puff(o, 0f, 0.001f, 0.012f, 700f, 0.8f, 0.9f, r);
        for (int k = 0; k < 46; k++)
        {
            float t = 0.62f * r.U() * r.U(), f = r.R(780f, 3300f);
            float swing = 0.45f + 0.55f * MathF.Abs(MathF.Cos(MathF.PI * 6.5f * t));   // płot faluje, druty stukają falami
            Mode(o, (int)(t * SR), f, 0.26f * r.R(0.3f, 1f) * swing * (1f - 1.25f * t), r.R(0.012f, 0.05f), 0f);
        }
        return Shot(Open(o, 5000f, 0.25f), 0.82f, 0.0005f, 0.2f);
    }

    // ---------- ludzie na boisku ----------

    public const int Shouts = 10;

    /// Okrzyk z boiska, celowo niewyraźny. 0 "podaj!", 1 "sam!", 2 "dawaj!", 3 "do mnie!", 4 "wracaj!", 5 "kryj go!", 6 "jeest!", 7 "brawo!",
    /// 8 "jaazda!" (nasi ruszają, długie i samo jedno), 9 "strzelaj!".
    public static float[] Shout(int v)
    {
        var r = new Rnd(4200 + v);
        float[] o = Buf(0.72f);
        switch (v)
        {
            case 0:
                Puff(o, 0f, 0.002f, 0.007f, 900f, 0.9f, 0.5f, r);
                Yell(o, 0.012f, 0.125f, 205f, 232f, 222f, O, O, 0.8f, r);
                Puff(o, 0.155f, 0.002f, 0.006f, 1900f, 1f, 0.3f, r);
                Yell(o, 0.162f, 0.31f, 238f, 296f, 214f, A, I, 1f, r);
                break;
            case 1:
                Puff(o, 0f, 0.045f, 0.018f, 3600f, 0.9f, 0.45f, r);
                Yell(o, 0.07f, 0.27f, 236f, 292f, 246f, A, A, 1f, r);
                Yell(o, 0.315f, 0.14f, 244f, 236f, 205f, M, M, 0.5f, r);
                break;
            case 2:
                Yell(o, 0f, 0.13f, 214f, 238f, 226f, A, U, 0.8f, r);
                Yell(o, 0.135f, 0.35f, 232f, 312f, 218f, A, I, 1f, r);
                break;
            case 3:
                Puff(o, 0f, 0.002f, 0.006f, 1500f, 1f, 0.35f, r);
                Yell(o, 0.01f, 0.13f, 226f, 246f, 238f, O, O, 0.85f, r);
                Yell(o, 0.13f, 0.09f, 236f, 232f, 230f, M, M, 0.5f, r);
                Yell(o, 0.21f, 0.30f, 240f, 286f, 200f, E, E, 1f, r);
                break;
            case 4:
                Yell(o, 0f, 0.17f, 204f, 240f, 228f, U, A, 0.8f, r);
                Puff(o, 0.165f, 0.018f, 0.012f, 3300f, 0.9f, 0.4f, r);
                Yell(o, 0.205f, 0.33f, 236f, 288f, 196f, A, I, 1f, r);
                break;
            case 5:
                Puff(o, 0f, 0.002f, 0.007f, 1700f, 1f, 0.45f, r);
                Yell(o, 0.014f, 0.19f, 226f, 268f, 250f, E, I, 0.9f, r);
                Puff(o, 0.215f, 0.002f, 0.007f, 1100f, 1f, 0.35f, r);
                Yell(o, 0.222f, 0.24f, 246f, 254f, 190f, O, O, 1f, r);
                break;
            case 6:
                Yell(o, 0f, 0.47f, 246f, 326f, 268f, I, E, 1f, r);
                Puff(o, 0.47f, 0.03f, 0.022f, 3500f, 0.9f, 0.4f, r);
                break;
            case 8:
                Yell(o, 0f, 0.09f, 206f, 226f, 232f, I, A, 0.6f, r);
                Yell(o, 0.075f, 0.36f, 230f, 312f, 276f, A, A, 1f, r);
                Puff(o, 0.42f, 0.02f, 0.016f, 3000f, 0.9f, 0.35f, r);
                Yell(o, 0.465f, 0.24f, 262f, 256f, 188f, A, A, 0.85f, r);
                break;
            case 9:
                Puff(o, 0f, 0.05f, 0.022f, 3300f, 0.9f, 0.5f, r);
                Yell(o, 0.105f, 0.15f, 224f, 248f, 240f, E, E, 0.85f, r);
                Yell(o, 0.265f, 0.34f, 244f, 306f, 206f, A, I, 1f, r);
                break;
            default:
                Yell(o, 0f, 0.20f, 214f, 250f, 240f, A, A, 0.9f, r);
                Yell(o, 0.205f, 0.36f, 232f, 262f, 184f, U, O, 1f, r);
                break;
        }
        return Shot(Open(o, 2900f, 0.34f), 0.82f, 0.003f, 0.12f);
    }

    /// Jęk zawodu naszych po golu: czterech naraz, każdy trochę później, wszyscy w dół.
    public static float[] Groan()
    {
        var r = new Rnd(4220);
        float[] o = Buf(1.35f);
        for (int k = 0; k < 4; k++)
        {
            float p = r.R(150f, 225f);
            Voice(o, 0.05f * k + r.R(0f, 0.05f), r.R(0.85f, 1.1f), p, p * r.R(0.62f, 0.70f), k % 2 == 0 ? O : A, U, 0.05f, r.R(0.6f, 1f), r);
        }
        for (int i = 0; i < o.Length; i++) o[i] *= 1f - 0.62f * Smooth((float)i / o.Length);
        return Shot(Open(o, 2400f, 0.30f), 0.8f, 0.004f, 0.2f);
    }

    /// Gwizdek z kulką w środku. v 0: krótkie "fit" (zaraz spojrzy), 1: długi (mam cię), 2: średni (gol).
    public static float[] Whistle(int v)
    {
        var r = new Rnd(4300 + v);
        float dur = v == 0 ? 0.19f : v == 1 ? 1.2f : 0.55f;
        float[] o = Buf(dur + 0.02f);
        var air = new Svf(2500f, 2.5f);
        float ph = 0f, pea = 0f, wob = 0f;
        int n = (int)(dur * SR);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR, w = r.N(), left = dur - t;
            float blow = Smooth(t / 0.016f) * Smooth(left / 0.05f);
            wob += (w - wob) * 0.004f;
            pea += Lerp(22f, 38f, Smooth(t / 0.14f)) * (1f + 6f * wob) / SR;
            float flap = 0.5f - 0.5f * MathF.Cos(Tau * pea);                // kulka zasłania i odsłania szczelinę
            float f = 2380f * (0.90f + 0.10f * Smooth(t / 0.03f)) * (0.985f + 0.03f * flap) * (1f - 0.07f * Smooth((0.05f - left) / 0.05f));
            ph += Tau * f / SR;
            air.Step(w);
            o[i] = ((MathF.Sin(ph) + 0.15f * MathF.Sin(2f * ph) + 0.05f * MathF.Sin(3f * ph)) * (0.40f + 0.60f * flap) + air.Bd * 0.16f) * blow;
        }
        return Shot(Open(o, 7000f, 0.24f), 0.8f, 0.001f, 0.08f);
    }

    // ---------- hospitant ----------

    /// Krok hospitanta: twarda skóra z blaszką na obcasie. Niżej, ciężej i metalicznie, żeby nie pomylić z prowadzącym.
    public static float[] Heel(int v)
    {
        var r = new Rnd(4400 + v);
        float[] o = Buf(0.36f);
        float d = v == 0 ? 1f : 0.93f;
        Mode(o, 0, 68f * d, 0.40f, 0.052f, 0f); Mode(o, 0, 121f * d, 0.45f, 0.040f, 0f); Mode(o, 0, 236f * d, 0.60f, 0.030f, 0f); Mode(o, 0, 398f * d, 0.45f, 0.019f, 0f);
        Mode(o, 0, 1240f * d, 0.30f, 0.024f, 0f); Mode(o, 0, 1985f * d, 0.17f, 0.017f, 0f);     // blaszka
        Puff(o, 0f, 0.001f, 0.009f, 620f, 0.8f, 1.4f, r);
        float toe = r.R(0.105f, 0.125f);                                    // stopa kładzie się powoli
        Mode(o, (int)(toe * SR), 205f * d, 0.3f, 0.03f, 0f); Mode(o, (int)(toe * SR), 330f * d, 0.2f, 0.018f, 0f);
        Puff(o, toe, 0.006f, 0.02f, 480f, 0.8f, 0.4f, r);
        return Shot(o, 0.86f, 0.0007f, 0.06f);
    }

    /// Hospitant siada: krzesło jedzie po parkiecie, potem przyjmuje ciężar.
    public static float[] ChairSit()
    {
        var r = new Rnd(4410);
        float[] o = Buf(1.15f);
        Friction(o, 0f, 0.40f, 55f, 120f, 290f, 7f, 0.22f, 5f, r);
        Puff(o, 0f, 0.10f, 0.09f, 420f, 0.8f, 0.35f, r);
        int at = (int)(0.43f * SR);
        Mode(o, at, 132f, 0.4f, 0.03f, 0f); Mode(o, at, 285f, 0.3f, 0.02f, 0f);
        Puff(o, 0.58f, 0.05f, 0.05f, 380f, 0.8f, 0.6f, r);                 // płaszcz
        int sit = (int)(0.66f * SR);
        Mode(o, sit, 92f, 0.30f, 0.045f, 0f); Mode(o, sit, 178f, 0.30f, 0.03f, 0f);
        Friction(o, 0.68f, 0.30f, 26f, 58f, 520f, 10f, -0.2f, 3f, r);
        return Shot(o, 0.82f, 0.003f, 0.08f);
    }

    /// Hospitant notuje: kilka krótkich ruchów długopisu. Tak jak PenCross trzymane nisko, żeby nie przypominało kredy.
    public static float[] Scribble(int v)
    {
        var r = new Rnd(4420 + v);
        int words = 5 + 2 * v;
        float[] o = Buf(0.16f * words + 0.15f), at = new float[words], wide = new float[words], amp = new float[words];
        float t0 = 0.05f;
        for (int k = 0; k < words; k++) { at[k] = t0; wide[k] = r.R(0.022f, 0.042f); amp[k] = r.R(0.5f, 1f); t0 += r.R(0.09f, 0.17f); }
        var a = new Svf(470f, 0.9f); var b = new Svf(930f, 1f); var l1 = new Svf(1350f, 0.7f); var l2 = new Svf(1350f, 0.7f);
        float grain = 0.8f, goal = 0.8f, e = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            if ((i & 31) == 0)
            {
                float t = (float)i / SR;
                e = 0f;
                for (int k = 0; k < words; k++) e += amp[k] * Bump(t, at[k], wide[k]);
            }
            if (i % 240 == 0) goal = r.R(0.45f, 1.15f);
            grain += (goal - grain) * 0.02f;
            float w = r.N() * grain;
            a.Step(w); b.Step(w);
            l1.Step(a.Bd + b.Bd * 0.8f); l2.Step(l1.Lo);
            o[i] = l2.Lo * e;
        }
        return Shot(o, 0.7f, 0.006f, 0.05f);
    }

    /// Ostrzeżenie: długopis odłożony na blat, dwa twarde stuknięcia i toczenie.
    public static float[] PenDown()
    {
        var r = new Rnd(4430);
        float[] o = Buf(0.42f);
        float[] at = new float[] { 0f, 0.082f }, amp = new float[] { 1f, 0.6f };
        for (int k = 0; k < at.Length; k++)
        {
            int s = (int)(at[k] * SR);
            Mode(o, s, 176f, 0.7f * amp[k], 0.030f, 0f); Mode(o, s, 452f, 0.75f * amp[k], 0.020f, 0f); Mode(o, s, 985f, 0.42f * amp[k], 0.011f, 0f); Mode(o, s, 1720f, 0.18f * amp[k], 0.006f, 0f);
            Puff(o, at[k], 0.001f, 0.005f, 900f, 0.9f, 0.6f * amp[k], r);
        }
        for (int k = 0; k < 6; k++) Mode(o, (int)((0.13f + 0.026f * k + 0.002f * k * k) * SR), 640f + 25f * k, 0.11f * (1f - 0.14f * k), 0.008f, 0f);
        return Shot(o, 0.85f, 0.0006f, 0.05f);
    }

    // ---------- egzamin ----------

    /// Skupienie po buchu: dwa miękkie tony w górę i oddech, który się prostuje. Bez ataku, żeby nie udawał powiadomienia.
    public static float[] Focus()
    {
        var r = new Rnd(4500);
        float[] o = Buf(1.05f);
        var air = new Svf(900f, 1.2f);
        float a = 0f, b = 0f, c = 0f, fa = Freq(74f), fb = Freq(81f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, u = t - 0.13f;
            float ea = MathF.Min(1f, t / 0.05f) * MathF.Exp(-t / 0.26f), eb = u < 0f ? 0f : MathF.Min(1f, u / 0.05f) * MathF.Exp(-u / 0.34f);
            a += Tau * fa / SR; b += Tau * fb / SR; c += Tau * fb * 1.004f / SR;
            if ((i & 63) == 0) air.Set(700f + 1500f * Smooth(t / 0.4f), 1.2f);
            air.Step(r.N());
            o[i] = (MathF.Sin(a) + 0.22f * MathF.Sin(2f * a)) * 0.55f * ea + (0.6f * MathF.Sin(b) + 0.35f * MathF.Sin(c) + 0.14f * MathF.Sin(3f * b)) * 0.7f * eb
                + air.Bd * 0.10f * Bump(t, 0.2f, 0.13f);
        }
        return Shot(o, 0.72f, 0.004f, 0.25f);
    }

    // ---------- knajpa ----------

    /// Stuknięcie kufli: cztery grube szkła prawie naraz, trochę piany.
    public static float[] Mugs()
    {
        var r = new Rnd(4600);
        float[] o = Buf(0.95f);
        float[] at = new float[] { 0f, 0.034f, 0.061f, 0.125f }, amp = new float[] { 1f, 0.7f, 0.8f, 0.45f }, f = new float[] { 1130f, 1310f, 1015f, 1420f };
        for (int k = 0; k < at.Length; k++)
        {
            int s = (int)(at[k] * SR);
            Mode(o, s, f[k], 0.55f * amp[k], 0.085f, 0f); Mode(o, s, f[k] * 1.71f, 0.40f * amp[k], 0.060f, 0f); Mode(o, s, f[k] * 2.63f, 0.24f * amp[k], 0.036f, 0f); Mode(o, s, f[k] * 3.72f, 0.12f * amp[k], 0.020f, 0f);
            Mode(o, s, 232f, 0.40f * amp[k], 0.026f, 0f);                   // pełny kufel dzwoni krótko i nisko
            Puff(o, at[k], 0.0008f, 0.004f, 2200f, 0.9f, 0.5f * amp[k], r);
        }
        Puff(o, 0.10f, 0.05f, 0.09f, 640f, 0.8f, 0.30f, r);
        return Shot(o, 0.8f, 0.0005f, 0.2f);
    }

    /// Gwar knajpy: dziesięć rozmów, dwa śmiechy i szkło. Jaśniejszy i gęstszy niż pomruk sali po ciemku.
    public static float[] PubLoop()
    {
        int n = 6 * SR, fade = 11025;
        float[] x = new float[n + fade];
        for (int v = 0; v < 10; v++)
        {
            var r = new Rnd(4610 + v);
            var f1 = new Svf(500f, 4f); var f2 = new Svf(1300f, 6f);
            float ph = r.U(), f0 = r.R(100f, 235f), beat = 0f, am = 0f, goal = 0f, a = 500f, b = 1300f, ga = 500f, gb = 1300f, own = r.R(0.45f, 1f), hiss = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                if (beat <= 0f)
                {
                    beat = r.R(0.10f, 0.22f) * SR; goal = r.U() < 0.2f ? 0f : r.R(0.35f, 1f);
                    ga = r.R(320f, 780f); gb = r.R(850f, 2100f); f0 *= r.R(0.92f, 1.09f);
                    if (f0 < 92f) f0 = 118f; else if (f0 > 260f) f0 = 205f;
                    if (r.U() < 0.3f) hiss = 0.10f;                          // tu i tam przebija się "s"
                }
                beat--;
                if ((i & 63) == 0) { am += (goal - am) * 0.05f; a += (ga - a) * 0.06f; b += (gb - b) * 0.06f; f1.Set(a, 4f); f2.Set(b, 6f); hiss *= 0.965f; }
                ph += f0 / SR; if (ph >= 1f) ph -= 1f;
                float g = Glottis(ph) * am + (hiss > 0.004f ? hiss * r.N() : 0f);
                f1.Step(g); f2.Step(g);
                x[i] += (f1.Bd + f2.Bd * 0.9f) * own;
            }
        }
        var lp = new Svf(1900f, 0.6f);
        for (int i = 0; i < x.Length; i++) { lp.Step(x[i]); x[i] = lp.Lo; }
        float[] o = Level(Seam(x, fade), 0.12f);
        var q = new Rnd(4630);
        for (int k = 0; k < 2; k++)
        {
            // śmiech przy sąsiednim stoliku: sześć krótkich "ha", coraz niżej
            float p = k == 0 ? 205f : 268f, t = 0f;
            float[] g = Buf(1.1f);
            for (int h = 0; h < 6; h++) { Voice(g, t, 0.09f, p * (1.12f - 0.05f * h), p * (1f - 0.05f * h), A, A, 0.22f, 1f - 0.11f * h, q); t += q.R(0.125f, 0.15f); }
            AddWrap(o, g, (int)((k == 0 ? 1.2f : 4.3f) * SR), 0.14f / Peak(g));
        }
        for (int k = 0; k < 9; k++)
        {
            float[] g = Buf(0.35f);
            float f = q.R(1500f, 2900f);
            Mode(g, 0, f, 1f, q.R(0.02f, 0.06f), 0f); Mode(g, 0, f * 1.83f, 0.5f, 0.02f, 0f); Mode(g, 0, f * 0.21f, 0.4f, 0.02f, 0f);
            AddWrap(o, g, (int)(q.U() * (n - 1)), q.R(0.02f, 0.075f));
        }
        return Level(o, 0.13f);
    }

    const int PubBeat = 20000;                                              // ćwierćnuta przy 132 BPM, równo w próbkach

    /// Walczyk z głośnika w rogu knajpy: własna melodia, 8 taktów w G-dur, bas, gitara i harmonia. Stłumiony, bo gra zza ludzi.
    public static float[] PubTune()
    {
        int n = 24 * PubBeat;
        float[] o = new float[n];
        float[] root = new float[] { 43, 40, 45, 38, 43, 48, 38, 43 };
        float[] ch = new float[] { 59, 62, 67,  59, 64, 67,  57, 60, 64,  57, 60, 66,  59, 62, 67,  60, 64, 67,  57, 60, 66,  59, 62, 67 };
        // takt, ćwierćnuta, nuta, długość w ćwierćnutach
        float[] tune = new float[] {
            0, 0f, 71, 2f,    0, 2f, 74, 1f,    1, 0f, 71, 1.5f,  1, 1.5f, 69, 0.5f,  1, 2f, 67, 1f,
            2, 0f, 72, 2f,    2, 2f, 76, 1f,    3, 0f, 74, 1f,    3, 1f, 72, 1f,      3, 2f, 69, 1f,
            4, 0f, 71, 2f,    4, 2f, 67, 1f,    5, 0f, 76, 1.5f,  5, 1.5f, 74, 0.5f,  5, 2f, 72, 1f,
            6, 0f, 69, 1f,    6, 1f, 66, 1f,    6, 2f, 69, 1f,    7, 0f, 67, 2.6f };
        float[][] bass = new float[128][], gtr = new float[128][];
        for (int b = 0; b < 8; b++)
        {
            int m = (int)root[b];
            if (bass[m] == null) bass[m] = Pluck(m, 0.36f, 0.6f, 0.8f, 41);
            AddWrap(o, bass[m], b * 3 * PubBeat, 0.8f);
            for (int q = 1; q < 3; q++)
                for (int v = 0; v < 3; v++)
                {
                    int c = (int)ch[b * 3 + v];
                    if (gtr[c] == null) gtr[c] = Pluck(c, 0.16f, 0.5f, 0.4f, 42);
                    AddWrap(o, gtr[c], (b * 3 + q) * PubBeat + v * 200, 0.22f);
                }
        }
        for (int k = 0; k < tune.Length; k += 4)
        {
            float f = Freq(tune[k + 2]), a = 0f, b = 0f;
            float[] g = Buf(tune[k + 3] * PubBeat / SR * 0.96f);
            for (int i = 0; i < g.Length; i++)
            {
                // dwa stroiki harmonii rozstrojone o włos
                a += f / SR; if (a >= 1f) a -= 1f;
                b += f * 1.007f / SR; if (b >= 1f) b -= 1f;
                g[i] = ((a < 0.3f ? 0.7f : -0.3f) + (b < 0.3f ? 0.7f : -0.3f)) * 0.5f * MathF.Min(1f, i / 1300f) * MathF.Min(1f, (g.Length - i) / 2600f);
            }
            AddWrap(o, g, (int)((tune[k] * 3f + tune[k + 1]) * PubBeat), 0.24f);
        }
        // Pierwszy obieg tylko rozpędza filtry, więc koniec pętli trafia w początek.
        var hp = new Svf(150f, 0.7f); var lp = new Svf(1500f, 0.7f); var l2 = new Svf(1900f, 0.7f);
        for (int i = n - 6000; i < n; i++) { hp.Step(o[i]); lp.Step(hp.Hi); l2.Step(lp.Lo); }
        for (int i = 0; i < n; i++) { hp.Step(o[i]); lp.Step(hp.Hi); l2.Step(lp.Lo); o[i] = l2.Lo; }
        return Level(o, 0.12f);
    }
}
