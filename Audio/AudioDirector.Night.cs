using System;
using Godot;

namespace OstatniaLawka;

/// Dźwięk nocy z Guferem: impreza, wytrzeźwiałka, zły vape, tęczowa kraina i pobudka pod Grompem. Kwestie czekają na nagrania, dlatego słychać tylko świat i śmiech kapusia.
public partial class AudioDirector
{
    const float DiscoGain = 0.55f, DreamGain = 0.55f;

    enum NightPlace { None, Party, PartyFar, Sober, Rainbow, Frost }

    AudioStreamWav[] _dram = null!;
    AudioStreamWav _shots = null!, _farSiren = null!, _eyes = null!, _shimmer = null!, _croak = null!;
    Loop _disco = null!, _discoFar = null!, _drip = null!, _dream = null!;
    NightPlace _place;
    bool _darkDream;                                // nad krainą wstał zły vape: pozytywka zwalnia
    float _nightT, _dreamPitch = 1f;

    void NightLoops()
    {
        _disco = NewLoop(null, NewFlat(MusicBus), 9f, 7f);
        _discoFar = NewLoop(null, NewFlat(MuffBus), 5f, 1.6f);                                  // ta sama muzyka zza waty
        _drip = NewLoop(null, NewFlat(SfxBus), 6f, 6f);
        _dream = NewLoop(null, NewFlat(MusicBus), 1.6f, 6f);
    }

    void RenderNight(Action<Func<float[]>, Loop> loop, Action<Func<float[]>, Action<AudioStreamWav>> one, Func<int, Func<int, float[]>, AudioStreamWav[]> bank)
    {
        loop(SynthNight.Disco, _disco);
        loop(SynthNight.Disco, _discoFar);
        loop(SynthNight.Drip, _drip);
        loop(SynthNight.Dream, _dream);
        _dram = bank(3, SynthNight.Dram);
        one(SynthNight.Shots, w => _shots = w);
        one(SynthNight.FarSiren, w => _farSiren = w);
        one(SynthNight.Eyes, w => _eyes = w);
        one(SynthNight.Shimmer, w => _shimmer = w);
        one(SynthNight.Croak, w => _croak = w);
    }

    void OnNightCue(string id)
    {
        if (_burst > BurstLimit) return;
        if (id == "noc_stop") { CutNight(); return; }
        if (G.S.Phase != GamePhase.Ending) return;
        switch (id)
        {
            // przy stole
            case "nalewa": for (int i = 0; i < 5; i++) Later(0.25f + 0.62f * i, _dram[i % 3], null, -13f, 0.94f + 0.05f * i, 1f, false); break;
            case "nalane": Flat(_shots, -17f, 0.92f); break;
            case "rechot": Laugh(); break;
            case "sami": At(_door[1], Layout.DoorPos, -9f, 0.94f, 6f); break;
            case "oczy": Flat(_eyes, _place == NightPlace.Rainbow ? -7f : -13f, _place == NightPlace.Rainbow ? 0.75f : R(0.98f, 1.02f)); _darkDream |= _place == NightPlace.Rainbow; break;
            case "teczowieje": Flat(_shimmer, -8f); break;
            // impreza
            case "impreza_start": Go(NightPlace.Party); break;
            case "kieliszki": Flat(_shots, -7f); break;
            case "impreza_dalej": Go(NightPlace.PartyFar); break;
            case "syrena": Flat(_farSiren, -13f); break;
            case "impreza_stop": Go(NightPlace.Sober); break;
            // wytrzeźwiałka
            case "izba_start": Go(NightPlace.Sober); break;
            case "klepie": Flat(Pick(_cloth), -8f, 0.9f); Later(0.22f, _cupTap[0], null, -13f, 0.7f, 1f, false); break;
            case "kubek": Flat(_cupDrop, -11f); break;
            case "saszetki": Flat(_tin, -9f); break;
            case "saszetka": Flat(_rustle[0], -14f, 1.35f); break;
            // tęczowa kraina
            case "teczowa_start": Go(NightPlace.Rainbow); break;
            case "kum": Flat(_croak, -5f); break;
            case "teczowa_stop": Go(NightPlace.None); _dream.Target = 0f; break;
            // pod Grompem
            case "mroz_start": Go(NightPlace.Frost); Outdoors(true); break;
            case "wstaje": Flat(_rustle[1], -7f, 0.9f); Later(0.7f, _turf[0], null, -9f, 0.8f, 1f, false); break;
            case "kieszenie": for (int i = 0; i < 4; i++) Later(0.36f * i, Pick(_cloth), null, -8f, R(0.92f, 1.1f), 1f, false); break;
        }
    }

    void Go(NightPlace to)
    {
        _place = to;
        _nightT = 0f;
        _darkDream = false;
        if (to == NightPlace.Rainbow) _dreamPitch = 1f;
        if (to == NightPlace.Sober) _snore.Position = SoberRoom.GuferAt;
    }

    /// Kapuś rechocze: krótkie „he he he”, coraz niżej i ciszej.
    void Laugh()
    {
        const int Vowel = 1;                                                                    // e
        for (int i = 0; i < 9; i++)
        {
            float gap = i < 5 ? 0f : 0.22f;                                                     // w środku łapie oddech
            int k = i % 5;
            Later(0.17f * i + gap, _syl[2 * Synth.Vowels + Vowel], null, -11f - 0.9f * k, 1.78f - 0.055f * k + R(-0.02f, 0.02f), 1f, false);
        }
    }

    void CutNight()
    {
        _snore.Position = SnitchDesk;
        if (_place == NightPlace.Frost) Outdoors(Field);
        _place = NightPlace.None;
        _darkDream = false;
        foreach (var l in new[] { _disco, _discoFar, _drip, _dream }) { l.Target = 0f; l.Cut(); }
    }

    void TickNight(float dt)
    {
        _nightT += dt;
        float quiet = 1f - 0.75f * Mathf.Clamp(G.F.Music, 0f, 1f);                              // napisy końcowe mają własną muzykę
        _disco.Target = _place == NightPlace.Party ? DiscoGain : 0f;
        _discoFar.Target = _place == NightPlace.PartyFar ? 0.9f : 0f;
        _drip.Target = _place == NightPlace.Sober ? 0.16f * quiet : 0f;
        _dream.Target = _place == NightPlace.Rainbow ? DreamGain : 0f;
        switch (_place)
        {
            case NightPlace.Sober:
                _hum.Target = 0.05f * quiet;
                _room.Target = 0.16f * quiet;
                _snore.Target = _nightT < 1.5f ? 0f : 0.75f * quiet;
                break;
            case NightPlace.Rainbow:
                _dreamPitch = MeshKit.Damp(_dreamPitch, _darkDream ? 0.72f : 1f, 0.9f, dt);
                _dream.Pitch = _dreamPitch * (1f + 0.016f * Mathf.Sin(_nightT * 2.1f));          // płynie, jakby taśma była z gumy
                break;
            case NightPlace.Frost:
                _city.Target = 0.13f * quiet;
                _windOut.Target = (0.08f + 0.05f * _gust) * quiet;
                _windOut.Pitch = 0.60f + 0.10f * _gust;
                break;
        }
    }
}
