using System;
using Godot;

namespace OstatniaLawka;

/// Dźwięk biblioteki. Pieczątka stuka cały czas, więc gdy milknie, gracz wie, że bibliotekarka przestała pracować, i to bez patrzenia.
public partial class AudioDirector
{
    const float LibrarianVoice = 1.27f, LibrarianDb = -7f;     // mówi półgłosem

    AudioStreamWav[] _stampSnd = null!, _bookThud = null!;
    AudioStreamWav _bookPull = null!, _bookThrow = null!, _hushSnd = null!;
    Loop _bubbles = null!, _copier = null!;

    static bool Reading => G.L.On && G.S.Phase != GamePhase.Shop;

    void HookLibrary()
    {
        Bus.Stamped += OnStamped;
        Bus.BookTaken += OnBookTaken;
        Bus.BookThrown += OnBookThrown;
        Bus.BookLanded += OnBookLanded;
    }

    void UnhookLibrary()
    {
        Bus.Stamped -= OnStamped;
        Bus.BookTaken -= OnBookTaken;
        Bus.BookThrown -= OnBookThrown;
        Bus.BookLanded -= OnBookLanded;
    }

    void LibraryLoops()
    {
        _bubbles = NewLoop(null, NewFlat(SfxBus), 10f, 16f);
        _copier = NewLoop(null, NewSpace(AmbientBus, 5f), 2.2f, 3f);
        _copier.Position = LibraryPlan.Copier + new Vector3(0f, 0.8f, 0f);
    }

    void RenderLibrary(Action<Func<float[]>, Loop> loop, Action<Func<float[]>, Action<AudioStreamWav>> one, Func<int, Func<int, float[]>, AudioStreamWav[]> bank)
    {
        loop(SynthLibrary.Bubbles, _bubbles);
        loop(SynthLibrary.CopierLoop, _copier);
        _stampSnd = bank(3, SynthLibrary.Stamp);
        _bookThud = bank(2, SynthLibrary.BookThud);
        one(SynthLibrary.BookPull, w => _bookPull = w);
        one(SynthLibrary.BookThrow, w => _bookThrow = w);
        one(SynthLibrary.Hush, w => _hushSnd = w);
    }

    void OnStamped()
    {
        if (_burst > BurstLimit || !Reading) return;
        At(Pick(_stampSnd), LibraryPlan.Post + new Vector3(0f, 1f, 0.5f), G.S.Phase == GamePhase.Playing ? -6f : -11f, R(0.95f, 1.05f), 5f);
    }

    void OnBookTaken() => Flat(_bookPull, -9f, R(0.95f, 1.05f));
    void OnBookThrown(Vector3 from, Vector3 vel) => Flat(_bookThrow, -7f, R(0.96f, 1.05f));

    void OnBookLanded(Vector3 at, BookHit what)
    {
        if (_burst > BurstLimit) return;
        switch (what)
        {
            case BookHit.Boss:
                At(_pac, at, 0f, 0.8f, 7f);
                Later(0.07f, _busted, null, -4f, 1f, 5f, false);
                Later(0.30f, _bookThud[0], new Vector3(at.X, 0f, at.Z), -4f, R(1f, 1.1f), 5f, false);
                break;
            case BookHit.Student:
                _hurtAt = _now;                                // „Ała!” jest już tutaj
                At(_pac, at, -2f, R(0.8f, 0.88f), 5f);
                Later(0.1f, Pick(_ow), at, -6f, R(0.8f, 1.15f), 4.5f, false);
                Later(0.32f, _bookThud[0], new Vector3(at.X, 0f, at.Z), -5f, R(1f, 1.1f), 5f, false);
                break;
            case BookHit.Shelf:
                At(_bookThud[1], at, 1f, R(0.95f, 1.06f), 7f);
                Later(0.42f, _bookThud[0], new Vector3(at.X, 0f, at.Z), -8f, R(1.02f, 1.12f), 5f, false);
                break;
            default:
                At(_bookThud[0], at, 1f, R(0.92f, 1.04f) * (what == BookHit.Table ? 1.14f : 1f), 7f);
                break;
        }
    }

    /// Bulgotanie słychać tylko tam, gdzie coś znaczy. Pod wyciem ksera prawie znika.
    void TickLibrary(GameState s)
    {
        float k = Reading && s.Phase == GamePhase.Playing && s.Inhaling ? Mathf.Clamp((s.Lung - LibraryState.BubblesFrom + 0.05f) / 0.3f, 0f, 1f) : 0f;
        _bubbles.Target = 0.55f * k * (1f - 0.7f * s.Mod.NoiseMask);
        if (k > 0f) _bubbles.Pitch = 0.9f + 0.4f * s.Lung;
    }

    /// Miejsca, w których ktoś siedzi: w czytelni nie ma prawej kolumny.
    Vector3 ReaderSeat()
    {
        var (c, r) = LibraryPlan.Seats[_rng.Next(LibraryPlan.Seats.Length)];
        return new Vector3(Layout.DeskX[c], 1f, Layout.DeskZ[r] + Layout.SeatBehindDesk);
    }

    bool Hushed(string text)
    {
        if (!Reading || text != Library.Hush) return false;
        At(_hushSnd, G.S.TeacherHead, 1f, R(0.96f, 1.04f), 7f);
        return true;
    }
}
