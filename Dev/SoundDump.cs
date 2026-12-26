using System;
using System.IO;
using Godot;

namespace OstatniaLawka;

/// --dzwieki=KATALOG: zapisuje próbki syntezy jako WAV i wypisuje szczyt, RMS i środek widma. Do porównania głośności nowych dźwięków ze starymi bez odsłuchu.
public static class SoundDump
{
    static readonly (string Name, Func<float[]> Make)[] Old =
    {
        ("krok", () => Synth.Step(0)), ("szelest", () => Synth.Rustle(0)), ("wdech", Synth.InhaleLoop), ("wydech", Synth.ExhaleLoop), ("pomruk", SynthEvents.Murmur), ("chrapanie", SynthEvents.SnoreLoop),
        ("brzeczyk", SynthEvents.Beep), ("knajpa", SynthPitch.PubLoop), ("pieczatka", () => SynthLibrary.Stamp(0)), ("ksiazka", () => SynthLibrary.BookThud(0)), ("bulgot", SynthLibrary.Bubbles), ("miasto", SynthPitch.CityLoop), ("zeszyt", () => Synth.Flap(0)),
    };
    static readonly (string Name, Func<float[]> Make)[] New =
    {
        ("lanie", SynthParty.Pour), ("chlupot", SynthParty.Slosh), ("kubeczek_sunie", () => SynthParty.CupSlide(0)), ("kubeczek_staje", () => SynthParty.CupTap(0)), ("rozlane", SynthParty.Spill), ("oplatek", SynthParty.Wafer),
        ("gwar", SynthParty.Feast), ("uuu", () => SynthParty.Crowd(0)), ("eeej", () => SynthParty.Crowd(1)), ("koleda", SynthParty.Carol), ("steka_0", () => SynthParty.Heave(0)), ("steka_1", () => SynthParty.Heave(1)),
        ("kubeczek_spada", SynthParty.CupDrop), ("silnik", SynthParty.Motor), ("snieg", SynthParty.SnowRoll), ("bateria", SynthParty.BatteryDead), ("poslizg", SynthParty.Skid), ("bach", SynthParty.Crash), ("wrona", SynthParty.Caw),
        ("dziura_0", () => SynthParty.Pothole(0)), ("dziura_1", () => SynthParty.Pothole(1)), ("puszka", SynthParty.Can), ("machniecie", () => SynthPitch.Swish(0)),
        ("disco", SynthNight.Disco), ("kieliszki", SynthNight.Shots), ("kielonek", () => SynthNight.Dram(0)), ("syrena_daleko", SynthNight.FarSiren), ("kran", SynthNight.Drip), ("zle_oczy", SynthNight.Eyes), ("teczowieje", SynthNight.Shimmer), ("pozytywka", SynthNight.Dream), ("kum", SynthNight.Croak),
    };

    public static void Write(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach (var (set, tag) in new[] { (Old, "stary"), (New, "nowy") })
            foreach (var (name, make) in set)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                float[] x = make();
                long ms = clock.ElapsedMilliseconds;
                double peak = 0, sum = 0, step = 0;
                for (int i = 0; i < x.Length; i++)
                {
                    peak = Math.Max(peak, Math.Abs(x[i]));
                    sum += x[i] * x[i];
                    if (i > 0) step += (x[i] - x[i - 1]) * (x[i] - x[i - 1]);
                }
                double centre = Math.Asin(Math.Min(1.0, 0.5 * Math.Sqrt(step / Math.Max(1e-12, sum)))) * Synth.SR / Math.PI;    // średnia kwadratowa częstotliwości
                GD.Print($"{tag,-6} {name,-15} {(double)x.Length / Synth.SR,5:0.00} s  szczyt {peak:0.00}  rms {Math.Sqrt(sum / x.Length):0.000}  widmo {centre,5:0} Hz  liczone {ms} ms");
                Synth.ToWav(x, false).SaveToWav(Path.Combine(dir, name + ".wav"));
            }
        ((SceneTree)Engine.GetMainLoop()).Quit();
    }
}
