using System;
using static OstatniaLawka.Synth;
using static OstatniaLawka.SynthEvents;

namespace OstatniaLawka;

/// Próbki biblioteki: pieczątka, książka w locie i na podłodze, ksero, bulgotanie i „ciii”. Czysta matematyka, liczona w tle razem z resztą.
public static class SynthLibrary
{
    /// Drewniana pieczątka w kartę na ladzie. v: trochę inny docisk.
    public static float[] Stamp(int v)
    {
        var r = new Rnd(5100 + v);
        float d = 1f + 0.05f * v;
        float[] o = Buf(0.26f);
        Mode(o, 0, 96f * d, 0.7f, 0.040f, 0f); Mode(o, 0, 214f * d, 0.6f, 0.022f, 0f); Mode(o, 0, 447f * d, 0.4f, 0.012f, 0f); Mode(o, 0, 930f * d, 0.18f, 0.007f, 0f);
        Puff(o, 0f, 0.0012f, 0.012f, 620f, 0.8f, 1.1f, r);
        Puff(o, 0.075f, 0.008f, 0.012f, 1900f, 1.2f, 0.14f, r);             // guma odkleja się od papieru
        return Shot(o, 0.8f, 0.0006f, 0.05f);
    }

    /// Książka spada płasko: huk okładki, a za nim klaśnięcie kartek. v = 1: w regał, więc z półką w środku.
    public static float[] BookThud(int v)
    {
        var r = new Rnd(5110 + v);
        float[] o = Buf(0.62f);
        Mode(o, 0, 74f, 0.9f, 0.055f, 0f); Mode(o, 0, 131f, 0.8f, 0.040f, 0f); Mode(o, 0, 262f, 0.5f, 0.022f, 0f);
        Puff(o, 0f, 0.0015f, 0.022f, 420f, 0.7f, 1.9f, r);
        Puff(o, 0.001f, 0.001f, 0.009f, 1500f, 0.7f, 1.2f, r);
        for (int k = 0; k < 5; k++) Puff(o, 0.05f + 0.026f * k, 0.004f, 0.011f, 1700f - 160f * k, 1f, 0.34f - 0.05f * k, r);
        if (v == 1)
        {
            Mode(o, 0, 186f, 0.8f, 0.050f, 0f); Mode(o, 0, 402f, 0.5f, 0.028f, 0f); Mode(o, 0, 715f, 0.25f, 0.016f, 0f);
            for (int k = 0; k < 3; k++) Click(o, 0.08f + 0.07f * k, 380f + 70f * k, 0.30f - 0.07f * k, r);      // sąsiednie tomy się przewracają
        }
        return Shot(o, 0.9f, 0.0006f, 0.08f);
    }

    /// Tom wysuwa się z półki i puka o deskę.
    public static float[] BookPull()
    {
        var r = new Rnd(5120);
        float[] o = Buf(0.42f);
        Puff(o, 0f, 0.10f, 0.05f, 1150f, 0.8f, 0.55f, r);
        Puff(o, 0.05f, 0.09f, 0.05f, 2300f, 0.9f, 0.22f, r);
        Mode(o, (int)(0.17f * SR), 240f, 0.55f, 0.022f, 0f); Mode(o, (int)(0.17f * SR), 505f, 0.3f, 0.012f, 0f);
        return Shot(o, 0.7f, 0.004f, 0.08f);
    }

    /// Rękaw i trzepot okładki tuż przy uchu.
    public static float[] BookThrow()
    {
        var r = new Rnd(5130);
        float[] o = Buf(0.5f);
        var bp = new Svf(500f, 1.4f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = Bump(t, 0.09f, 0.06f);
            if ((i & 31) == 0) bp.Set(420f + 900f * e, 1.4f);
            bp.Step(r.N());
            o[i] = bp.Bd * e * 1.3f;
        }
        for (int k = 0; k < 6; k++) Puff(o, 0.10f + 0.042f * k, 0.006f, 0.010f, 1500f + 120f * (k % 2), 1.1f, 0.42f * MathF.Exp(-0.35f * k), r);
        return Shot(o, 0.75f, 0.004f, 0.1f);
    }

    /// Bulgotanie przy pełnych płucach, w pętli: pęcherzyki pękają nierówno, każdy z krótkim gwizdem w górę.
    public static float[] Bubbles()
    {
        var r = new Rnd(5140);
        float[] o = Buf(1.8f);
        float at = 0f;
        while (at < 1.8f)
        {
            float f0 = r.R(210f, 420f), f1 = f0 * r.R(1.5f, 2.3f), dur = r.R(0.022f, 0.05f), amp = r.R(0.4f, 1f), ph = 0f;
            int n = (int)(dur * SR), s = (int)(at * SR);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                ph += Tau * Lerp(f0, f1, u * u) / SR;
                o[(s + i) % o.Length] += MathF.Sin(ph) * amp * MathF.Sin(MathF.PI * MathF.Sqrt(u)) * (1f - 0.4f * u);
            }
            at += r.R(0.030f, 0.085f);
        }
        return Level(o, 0.13f);
    }

    /// Ksero: silnik mruczy, wózek z lampą jeździ tam i z powrotem, co obieg wypada kartka.
    public static float[] CopierLoop()
    {
        var r = new Rnd(5150);
        int n = 3 * SR, fade = 9000;
        float[] x = new float[n + fade];
        var p = new Pink(r); var lp = new Svf(520f, 0.8f); var bp = new Svf(900f, 2.2f);
        for (int i = 0; i < x.Length; i++)
        {
            float u = (float)(i % (n / 2)) / (n / 2);                         // dwa obiegi na pętlę
            if ((i & 63) == 0) bp.Set(700f + 620f * MathF.Sin(MathF.PI * u), 2.2f);
            float w = p.Next();
            lp.Step(w); bp.Step(w);
            x[i] = lp.Lo * 0.9f + bp.Bd * (0.45f + 0.5f * MathF.Sin(MathF.PI * u));
        }
        float[] o = Level(Seam(x, fade), 0.12f);
        Tone(o, 100f, 0.050f, 0.3f); Tone(o, 200f, 0.036f, 1.1f); Tone(o, 300f, 0.016f, 2f); Tone(o, 500f, 0.008f, 0f);
        for (int k = 0; k < 2; k++)
        {
            float[] sheet = Buf(0.4f);
            Click(sheet, 0f, 300f, 0.5f, r);
            Puff(sheet, 0.03f, 0.09f, 0.05f, 1900f, 0.9f, 0.30f, r);
            Click(sheet, 0.23f, 210f, 0.4f, r);
            AddWrap(o, sheet, k * n / 2 + (int)(0.05f * SR), 0.6f);
        }
        return Level(o, 0.14f);
    }

    /// „Ciii”: samo powietrze przez zęby, bez głosu.
    public static float[] Hush()
    {
        var r = new Rnd(5160);
        float[] o = Buf(1.05f);
        var a = new Svf(3100f, 1.6f); var b = new Svf(5200f, 1.2f);
        for (int i = 0; i < o.Length; i++)
        {
            float t = (float)i / SR, e = Smooth(t / 0.07f) * (1f - Smooth((t - 0.45f) / 0.55f)), w = r.N();
            if ((i & 63) == 0) a.Set(3300f - 500f * t, 1.6f);
            a.Step(w); b.Step(w);
            o[i] = (a.Bd + 0.45f * b.Bd) * e;
        }
        return Shot(o, 0.7f, 0.004f, 0.1f);
    }
}
