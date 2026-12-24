using System;
using Godot;

namespace OstatniaLawka;

public enum GamePhase { Menu, Intro, Playing, Paused, Caught, TimeUp, Won }

/// Writing/Pausing: tyłem do sali. Turning/TurningBack: obrót. Scanning/Walking/Investigating: patrzy na salę.
public enum TeacherState { Writing, Pausing, Turning, Scanning, TurningBack, Walking, Investigating, Catching }

/// Każdy moduł gry (węzeł) implementuje ten interfejs. Kolejność wywołań pilnuje Game.cs.
public interface IModule
{
    /// Raz, po dodaniu do drzewa. Tu buduj geometrię i podpinaj zdarzenia Bus.
    void Build();
    /// Na starcie każdego poziomu (także restart). Musi w pełni przywrócić stan początkowy.
    void ResetForLevel(LevelConfig cfg);
    /// Co klatkę, we wszystkich fazach oprócz Paused. dt jest już przycięte do <= 0.05 s.
    void Tick(float dt);
}

/// Wspólny stan. W nawiasie WŁAŚCICIEL: tylko on zapisuje pole, reszta czyta.
public sealed class GameState
{
    // (Game)
    public GamePhase Phase = GamePhase.Menu;
    public float TimeLeft;            // sekundy do dzwonka
    public float Suspicion;           // 0..1, 1 = złapany
    public float Goal;                // 0..1, postęp celu lekcji
    public int Score;
    public int Combo;                 // liczba udanych buchów z rzędu bez wzrostu podejrzeń
    public int Puffs;
    public string CaughtReason = "";  // krótki powód porażki po polsku
    public bool GoalReached;          // cel zrobiony, zostało pozbyć się dymu

    // (PlayerRig)
    public float VapeRaise;           // 0 = schowany, 1 = przy ustach
    public bool Inhaling;
    public float Lung;                // 0..1 ile dymu w płucach
    public float BreathHeld;          // sekundy wstrzymywania oddechu
    public bool Exhaling;
    public float Duck;                // 0 = siedzi, 1 = pod ławką
    public bool Fanning;              // macha zeszytem
    public bool Coughing;
    public Vector3 MouthPos = Layout.PlayerEye + new Vector3(0, -0.12f, -0.12f);
    public Vector3 CameraPos = Layout.PlayerEye;
    public Vector3 CameraForward = Vector3.Forward;

    // (Smoke)
    public float Smoke;               // 0..1 widoczna chmura wokół gracza
    public float Smell;               // 0..1 zapach w całej sali, wolno rośnie i opada

    // (Teacher)
    public TeacherState Teacher = TeacherState.Writing;
    public float Gaze;                // 0..1 jak bardzo patrzy TERAZ na gracza (0 gdy tyłem)
    public Vector3 TeacherPos;
    public Vector3 TeacherHead = new(0, 1.7f, -4.3f);
    public float BoardProgress;       // 0..1 ile tekstu już na tablicy

    // (Classroom)
    public float WindowOpen;          // 0..1 uchylenie okna
    public float WindowCooldown;      // sekundy do ponownego użycia, 0 = gotowe

    // (Students)
    public bool SnitchWatching;       // kapuś jest odwrócony w stronę gracza
}

/// Zdarzenia. Wywołuj przez metody Raise..., subskrybuj w Build().
public static class Bus
{
    public static event Action<GamePhase, GamePhase>? PhaseChanged;        // (z, do)
    public static event Action<TeacherState, TeacherState>? TeacherChanged; // (z, do)
    /// Hałas 0..1, który nauczyciel może usłyszeć. cause: "cough","window","snitch","student"
    public static event Action<float, string>? Noise;
    public static event Action? InhaleStarted;
    public static event Action<float>? InhaleEnded;                        // ile w płucach
    public static event Action? ExhaleStarted;
    /// Koniec buchu. mass = ile było wciągnięte (0..1), cloud = ile dymu realnie wyszło (0..1)
    public static event Action<float, float>? Puffed;
    /// Porcja dymu wypuszczona w tej klatce: (masa, pozycja, kierunek, pod ławką)
    public static event Action<float, Vector3, Vector3, bool>? SmokeEmitted;
    public static event Action<bool>? Coughed;                             // true = gracz, false = ktoś z sali
    public static event Action<string>? TeacherSaid;                       // napis + mamrotanie
    public static event Action<string>? StudentSaid;
    public static event Action? WindowRequested;                           // gracz nacisnął "okno"
    public static event Action<bool>? WindowToggled;                       // true = otwarte
    public static event Action<string>? Toast;                             // krótki komunikat na HUD, np. "Czysto! x3"
    // UI -> Game
    public static event Action<int>? UiStartLevel;
    public static event Action? UiResume;
    public static event Action? UiRestart;
    public static event Action? UiNext;
    public static event Action? UiMenu;
    public static event Action? UiQuit;
    public static event Action? UiClick;                                   // dźwięk kliknięcia

    public static void RaisePhase(GamePhase a, GamePhase b) => PhaseChanged?.Invoke(a, b);
    public static void RaiseTeacher(TeacherState a, TeacherState b) => TeacherChanged?.Invoke(a, b);
    public static void RaiseNoise(float s, string cause) => Noise?.Invoke(s, cause);
    public static void RaiseInhaleStarted() => InhaleStarted?.Invoke();
    public static void RaiseInhaleEnded(float lung) => InhaleEnded?.Invoke(lung);
    public static void RaiseExhaleStarted() => ExhaleStarted?.Invoke();
    public static void RaisePuffed(float mass, float cloud) => Puffed?.Invoke(mass, cloud);
    public static void RaiseSmoke(float m, Vector3 p, Vector3 d, bool low) => SmokeEmitted?.Invoke(m, p, d, low);
    public static void RaiseCoughed(bool player) => Coughed?.Invoke(player);
    public static void RaiseTeacherSaid(string s) => TeacherSaid?.Invoke(s);
    public static void RaiseStudentSaid(string s) => StudentSaid?.Invoke(s);
    public static void RaiseWindowRequested() => WindowRequested?.Invoke();
    public static void RaiseWindowToggled(bool open) => WindowToggled?.Invoke(open);
    public static void RaiseToast(string s) => Toast?.Invoke(s);
    public static void RaiseUiStartLevel(int i) => UiStartLevel?.Invoke(i);
    public static void RaiseUiResume() => UiResume?.Invoke();
    public static void RaiseUiRestart() => UiRestart?.Invoke();
    public static void RaiseUiNext() => UiNext?.Invoke();
    public static void RaiseUiMenu() => UiMenu?.Invoke();
    public static void RaiseUiQuit() => UiQuit?.Invoke();
    public static void RaiseUiClick() => UiClick?.Invoke();
}

/// Wejście gracza na tę klatkę. Wypełnia je Game (klawiatura/mysz) albo bot testowy. PlayerRig tylko czyta.
public sealed class PlayerInput
{
    public bool Inhale;        // LPM / spacja, trzymane
    public bool Exhale;        // PPM / E, trzymane
    public bool Duck;          // Ctrl / S, trzymane
    public bool Fan;           // F, trzymane
    public bool WindowPressed; // Q, tylko w klatce wciśnięcia
    public Vector2 Look;       // ruch myszy w pikselach od poprzedniej klatki
}

/// Globalny punkt dostępu.
public static class G
{
    public static GameState S = new();
    public static LevelConfig Level = Levels.All[0];
    public static readonly PlayerInput In = new();
    public static Random Rng = new(1);
    public static float Rand(float a, float b) => a + (float)G.Rng.NextDouble() * (b - a);
    public static bool Chance(float p) => G.Rng.NextDouble() < p;
}

/// Wymiary sali w metrach. Y w górę, tablica na ścianie -Z, gracz patrzy w -Z.
public static class Layout
{
    public const float HalfW = 4f;        // ściany x = -4 (okna) i x = +4 (drzwi)
    public const float HalfL = 5f;        // ściany z = -5 (tablica) i z = +5 (tył)
    public const float Height = 3.2f;
    public static readonly float[] DeskX = { -2.5f, 0f, 2.5f };
    public static readonly float[] DeskZ = { -1.3f, 0.3f, 1.9f, 3.5f }; // środek blatu, rzędy od przodu
    public static readonly Vector3 DeskSize = new(1.3f, 0.74f, 0.5f);    // szer., wys. blatu, głęb.
    public const float SeatBehindDesk = 0.55f;                           // krzesło: z = DeskZ + 0.55
    public const int PlayerCol = 0, PlayerRow = 3;                       // ławka gracza: przy oknie, ostatnia
    public static readonly Vector3 PlayerEye = new(-2.5f, 1.22f, 4.05f);
    public static readonly Vector3 PlayerDesk = new(-2.5f, 0.74f, 3.5f);
    public const float AisleX = -1.25f;                                  // przejście obok ławki gracza
    public static readonly Vector3 BoardCenter = new(0f, 1.6f, -4.95f);
    public static readonly Vector2 BoardSize = new(4.4f, 1.3f);
    public static readonly Vector3 TeacherDesk = new(2.7f, 0.76f, -3.3f); // biurko 1.5 x 0.7
    public const float TeacherWriteZ = -4.35f;                            // stoi tu, pisząc po tablicy
    public const float TeacherHeight = 1.82f;
    public const float WindowSillY = 0.95f, WindowTopY = 2.75f;
    public static readonly float[] WindowZ = { -3.2f, -0.6f, 2.0f, 4.0f }; // środki okien, x = -4, szer. 1.7 (ostatnie 1.3)
    public static readonly Vector3 PlayerWindow = new(-4f, 1.85f, 4.0f);   // to okno otwiera gracz
}
