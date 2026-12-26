using System;
using Godot;

namespace OstatniaLawka;

public enum GamePhase { Menu, Intro, Playing, Paused, Caught, TimeUp, Won, Shop, Ending }

/// Writing/Pausing: tyłem do sali. Turning/TurningBack: obrót. Scanning/Walking/Investigating: patrzy na salę.
/// Distracted: coś odwróciło jego uwagę (patrzy na wskazany punkt). Asking: stoi i odpytuje gracza.
public enum TeacherState { Writing, Pausing, Turning, Scanning, TurningBack, Walking, Investigating, Catching, Distracted, Asking }

public static class Phases
{
    /// Fazy, w których gracz nie siedzi w swojej ławce: kamerą rządzi ktoś inny niż PlayerRig.
    public static bool Away(GamePhase p) => p is GamePhase.Shop or GamePhase.Ending;
}

/// Zakończenia. Wartość to numer bitu w SaveData.Endings.
public enum EndingKind { Zastepstwo = 0, Rzucilem = 1, Piwo = 3, Wytrzezwialka = 4 }   // bit 2 był kiedyś innym zakończeniem, w zapisach może być zajęty
/// Jak prowadzący gra w scenach końcowych (Teacher.Stage). None = zwykła AI.
public enum TeacherStage { None, Off, Linger, Vape }
/// Gdzie toczy się lekcja: w sali, na boisku (WF), w czytelni albo przy wigilijnym stole.
public enum Place { Room, Pitch, Library, Party }

/// Co robi student z ostatniej ławki, gdy to gracz prowadzi zajęcia.
public enum RookieAct { Write, Inhale, Hold, Exhale, Innocent, Caught, Relief }

/// Obraz i dźwięk scen końcowych. Zapisuje tylko Finale; czytają FinaleOverlay i AudioDirector.
public sealed class FinaleState
{
    public float Fade;               // 0..1 czarny ekran
    public float Bars;               // 0..1 kinowe pasy
    public string Big = "", Small = "";
    public float BigA;               // 0..1 widoczność napisu na środku
    public string Hint = "";
    public float Music;              // 0..1 kontrabas i miotełki
    public float RookIn, RookOut;    // 0..1 głośność wdechu i wydechu studenta za plecami
    public Vector3 RookAt = Layout.PlayerEye;
    public float Ride;               // 0..1 prędkość hulajnogi w scenie otwarcia (wysokość i głośność silnika)
    public string Marks = "";        // omijanie dziur: v ominięta, x zaliczona, kropka jeszcze przed graczem; puste = nie gramy
    public void Reset() { Fade = Bars = BigA = Music = RookIn = RookOut = Ride = 0f; Big = Small = Hint = Marks = ""; }
}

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

/// Chwilowe zmiany zasad. Zeruje je EventDirector na początku klatki, ustawia je tylko trwające zdarzenie. Reszta czyta.
public sealed class Mods
{
    public float Sight = 1f;         // mnożnik wzroku prowadzącego
    public float SmokeVisible = 1f;  // jak bardzo dym rzuca się w oczy (para z czajnika < 1, snop rzutnika > 1)
    public float SmokeDecay = 1f;    // mnożnik znikania dymu
    public float NoiseMask;          // 0..1, zagłuszanie hałasów gracza (radiowęzeł)
    public float Dark;               // 0..1, ciemność w sali
    public float Crowd;              // 0..1, wzrok całej sali na graczu niezależnie od prowadzącego
    public bool Sensor;              // czujnik dymu mierzy
    public void Reset() { Sight = SmokeVisible = SmokeDecay = 1f; NoiseMask = Dark = Crowd = 0f; Sensor = false; }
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
    public string CaughtLine = "";    // co prowadzący mówi przy tej wpadce
    public bool GoalReached;          // cel zrobiony, zostało pozbyć się dymu
    public float Watch;               // 0..1 jak bardzo gracz jest REALNIE obserwowany (Gaze po zmianach ze zdarzeń)
    public float SensorHeat;          // 0..1 ile brakuje do alarmu czujnika
    public readonly Mods Mod = new(); // (EventDirector)

    // (PlayerRig)
    public float VapeRaise;           // 0 = schowany, 1 = przy ustach
    public bool Inhaling;
    public float Lung;                // 0..1 ile dymu w płucach
    public float BreathHeld;          // sekundy wstrzymywania oddechu
    public bool Exhaling;
    public float Duck;                // 0 = siedzi, 1 = pod ławką
    public bool Fanning;              // macha zeszytem, na WF rękami
    public bool Coughing;
    public Vector3 MouthPos = Layout.PlayerEye + new Vector3(0, -0.12f, -0.12f);
    public Vector3 CameraPos = Layout.PlayerEye;
    public Vector3 CameraForward = Vector3.Forward;
    public float TubeRaise;           // 0 = schowana, 1 = spluwka przy ustach, można celować
    public float KeeperX;             // WF: gdzie na linii bramki stoi gracz, -2.1..2.1
    public bool KeeperJump;           // WF: skacze, leży albo wstaje po skoku
    public float KeeperLeft = PitchState.Reach, KeeperRight = PitchState.Reach;   // WF: jak daleko od KeeperX sięga teraz w lewo i w prawo
    public float KeeperTop = PitchState.TopStand;   // WF: jak wysoko sięga teraz
    public Vector3 KeeperHold = new(0f, 1.05f, PitchState.KeeperZ - 0.42f);       // WF: gdzie są dłonie ze złapaną piłką
    public float PhoneRaise;          // egzamin: 0 = telefon schowany, 1 = na kolanach i widać ekran
    public float BoostLeft;           // sekundy działania saszetki
    public int PouchesUsed;           // saszetki zużyte na tej lekcji
    public bool Hiccups;              // za dużo saszetek: czkawka do końca lekcji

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
    public float SnitchStunned;       // sekundy, przez które kapuś leży ogłuszony
}

public enum PelletTarget { Wall, Student, Snitch, Teacher }
public enum AnswerResult { Right, Wrong, Late, Smoke }

/// Zdarzenia. Wywołuj przez metody Raise..., subskrybuj w Build().
public static class Bus
{
    public static event Action<GamePhase, GamePhase>? PhaseChanged;        // (z, do)
    public static event Action<TeacherState, TeacherState>? TeacherChanged; // (z, do)
    /// Hałas 0..1, który nauczyciel może usłyszeć. cause: "cough","window","snitch","student","hiccup"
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
    public static event Action<string>? BuddySaid;                         // szept kumpla z ławki obok
    public static event Action<string>? StudentSaid;
    public static event Action<string>? ShopSaid;                          // pani Krysia, napis rysuje Hud z ShopRoom.Line
    public static event Action? WindowRequested;                           // gracz nacisnął "okno"
    public static event Action<bool>? WindowToggled;                       // true = otwarte
    public static event Action<string>? Toast;                             // krótki komunikat na HUD, np. "Czysto! x3"
    public static event Action<string>? Announced;                         // komunikat z radiowęzła (napis)
    public static event Action<GameEvent>? EventWarned;                    // zapowiedź zdarzenia losowego (Warn sekund wcześniej)
    public static event Action<GameEvent>? EventStarted;
    public static event Action<GameEvent>? EventEnded;
    public static event Action<Question, float>? QuestionAsked;            // pytanie do gracza i czas na odpowiedź
    public static event Action<AnswerResult>? QuestionAnswered;
    public static event Action? SensorAlarm;
    public static event Action<Vector3, Vector3>? TubeFired;               // (skąd, kierunek)
    public static event Action<PelletTarget, int, Vector3>? PelletHit;     // (w co, numer studenta albo -1, gdzie)
    public static event Action<float>? SnitchStunned;                      // na ile sekund
    public static event Action? PouchTaken;
    public static event Action? Hiccup;
    public static event Action<int>? MoneyChanged;                         // nowy stan portfela
    public static event Action<ItemId, bool>? BuyResult;                   // czy zakup się udał
    public static event Action<int>? ExamAnswer;                           // odpowiedź na pytanie nr (0..9) doszła na telefon
    public static event Action<int, int>? ExamWriting;                     // (nr pytania, litera 1..4) gracz zaczyna stawiać krzyżyk
    public static event Action<int, int>? ExamMarked;                      // (nr pytania, litera 1..4) krzyżyk postawiony
    public static event Action<PitchPhase>? Pitch;                         // WF: zaczęła się nowa faza akcji
    public static event Action<Vector3, float>? BallKicked;                // WF: (skąd, siła 0..1)
    public static event Action<int, bool>? KeeperJumped;                   // WF: (-1 w lewo, 0 w górę, 1 w prawo; false = wybicie, true = lądowanie)
    public static event Action<InspectStep, InspectStep>? Inspector;       // hospitant: (z, do)
    public static event Action? BookTaken;                                 // biblioteka: ręka zdjęła książkę z półki
    public static event Action<Vector3, Vector3>? BookThrown;              // biblioteka: (skąd, prędkość)
    public static event Action<Vector3, BookHit>? BookLanded;              // biblioteka: (gdzie uderzyła, w co)
    public static event Action<bool>? CupPassed;                           // Wigilia: kubeczek ruszył po stole (true = pełny do kogoś, false = pusty do gracza)
    public static event Action? CupSpilled;                                // Wigilia: przelane
    public static event Action? Stamped;                                   // biblioteka: pieczątka uderzyła w kartę
    public static event Action<string, string>? FinaleSaid;                // (kto, co) napis w scenie końcowej
    public static event Action<Question?, float>? FinaleChoice;            // wybór A/D w scenie końcowej; null = schowaj
    public static event Action<string>? FinaleCue;                         // efekt dźwiękowy: "kosz", "dzwonek", "akord", "wpadka", "krok"
    // UI -> Game
    public static event Action? UiShop;                                    // wejście do sklepiku z menu lub ekranu wyniku
    public static event Action<ItemId>? UiBuy;
    public static event Action<ItemId?>? UiShopHover;                      // podświetlony towar (null = żaden)
    public static event Action? UiLeaveShop;
    public static event Action? UiContinue, UiNewGame;                    // menu: dalej od miejsca, w którym stoi semestr, albo od przyjazdu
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
    public static void RaiseShopSaid(string s) => ShopSaid?.Invoke(s);
    public static void RaiseBuddySaid(string s) => BuddySaid?.Invoke(s);
    public static void RaiseStudentSaid(string s) => StudentSaid?.Invoke(s);
    public static void RaiseWindowRequested() => WindowRequested?.Invoke();
    public static void RaiseWindowToggled(bool open) => WindowToggled?.Invoke(open);
    public static void RaiseToast(string s) => Toast?.Invoke(s);
    public static void RaiseExamAnswer(int at) => ExamAnswer?.Invoke(at);
    public static void RaiseExamWriting(int at, int mark) => ExamWriting?.Invoke(at, mark);
    public static void RaiseExamMarked(int at, int mark) => ExamMarked?.Invoke(at, mark);
    public static void RaisePitch(PitchPhase p) => Pitch?.Invoke(p);
    public static void RaiseBallKicked(Vector3 at, float power) => BallKicked?.Invoke(at, power);
    public static void RaiseKeeperJumped(int side, bool landed) => KeeperJumped?.Invoke(side, landed);
    public static void RaiseInspector(InspectStep a, InspectStep b) => Inspector?.Invoke(a, b);
    public static void RaiseBookTaken() => BookTaken?.Invoke();
    public static void RaiseBookThrown(Vector3 from, Vector3 vel) => BookThrown?.Invoke(from, vel);
    public static void RaiseBookLanded(Vector3 at, BookHit what) => BookLanded?.Invoke(at, what);
    public static void RaiseCupPassed(bool full) => CupPassed?.Invoke(full);
    public static void RaiseCupSpilled() => CupSpilled?.Invoke();
    public static void RaiseStamped() => Stamped?.Invoke();
    public static void RaiseFinaleSaid(string who, string what) => FinaleSaid?.Invoke(who, what);
    public static void RaiseFinaleChoice(Question? q, float time) => FinaleChoice?.Invoke(q, time);
    public static void RaiseFinaleCue(string id) => FinaleCue?.Invoke(id);
    public static void RaiseAnnounced(string s) => Announced?.Invoke(s);
    public static void RaiseEventWarned(GameEvent e) => EventWarned?.Invoke(e);
    public static void RaiseEventStarted(GameEvent e) => EventStarted?.Invoke(e);
    public static void RaiseEventEnded(GameEvent e) => EventEnded?.Invoke(e);
    public static void RaiseQuestionAsked(Question q, float time) => QuestionAsked?.Invoke(q, time);
    public static void RaiseQuestionAnswered(AnswerResult r) => QuestionAnswered?.Invoke(r);
    public static void RaiseSensorAlarm() => SensorAlarm?.Invoke();
    public static void RaiseTubeFired(Vector3 from, Vector3 dir) => TubeFired?.Invoke(from, dir);
    public static void RaisePelletHit(PelletTarget t, int who, Vector3 at) => PelletHit?.Invoke(t, who, at);
    public static void RaiseSnitchStunned(float s) => SnitchStunned?.Invoke(s);
    public static void RaisePouchTaken() => PouchTaken?.Invoke();
    public static void RaiseHiccup() => Hiccup?.Invoke();
    public static void RaiseMoney(int zl) => MoneyChanged?.Invoke(zl);
    public static void RaiseBuyResult(ItemId id, bool ok) => BuyResult?.Invoke(id, ok);
    public static void RaiseUiShop() => UiShop?.Invoke();
    public static void RaiseUiBuy(ItemId id) => UiBuy?.Invoke(id);
    public static void RaiseUiShopHover(ItemId? id) => UiShopHover?.Invoke(id);
    public static void RaiseUiLeaveShop() => UiLeaveShop?.Invoke();
    public static void RaiseUiContinue() => UiContinue?.Invoke();
    public static void RaiseUiNewGame() => UiNewGame?.Invoke();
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
    public bool Inhale;        // LPM / spacja, trzymane (spacja nie na egzaminie i nie na WF)
    public bool Exhale;        // PPM / E, trzymane
    public bool Duck;          // Ctrl / S, trzymane
    public bool Fan;           // F, trzymane
    public bool WindowPressed; // Q, tylko w klatce wciśnięcia
    public bool Tube;          // 1 / środkowy przycisk: trzymasz = celujesz spluwką, puszczasz = strzał. W bibliotece to samo z książką, na Wigilii lanie z termosu
    public bool PouchPressed;  // 2, tylko w klatce wciśnięcia
    public int Answer;         // odpowiedź na pytanie: 0 brak, 1 lewa (A / strzałka), 2 prawa (D / strzałka), tylko w klatce wciśnięcia
    public int Mark;           // egzamin: 0 brak, 1..4 = klawisze A, B, C, D, tylko w klatce wciśnięcia
    public bool Phone;         // egzamin: spacja, trzymana = telefon pod ławką (na egzaminie wdech jest tylko pod LPM)
    public float Move;         // WF: -1 w lewo (A / strzałka), 1 w prawo (D / strzałka), trzymane
    public bool JumpPressed;   // WF: spacja, tylko w klatce wciśnięcia. Kierunek skoku daje Move, a bez niego sama piłka
    public Vector2 Look;       // ruch myszy w pikselach od poprzedniej klatki
}

/// Globalny punkt dostępu.
public static class G
{
    public static GameState S = new();
    public static LevelConfig Level = Levels.All[0];
    public static readonly PlayerInput In = new();
    public static readonly FinaleState F = new();
    public static readonly ExamState X = new();
    public static readonly PitchState B = new();
    public static readonly LibraryState L = new();
    public static readonly PartyState P = new();
    public static readonly InspectState H = new();
    public static readonly RegulatorState R = new();
    public static Random Rng = new(1);
    /// Trwające albo zapowiedziane zdarzenie losowe (null = nic). EventWarn > 0 oznacza, że dopiero nadchodzi.
    public static GameEvent? Event;
    public static float EventWarn, EventLeft;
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
    public static readonly Vector3 DoorPos = new(3.9f, 1.05f, -4f);
    public static readonly Vector3 SpeakerPos = new(2.6f, 2.75f, -4.9f);   // głośnik radiowęzła
    public static readonly Vector3 SensorPos = new(-1.25f, 3.17f, 3.1f);   // czujnik dymu na suficie, w kadrze gracza po spojrzeniu w górę
    public static readonly Vector3 KettlePos = new(-3.75f, 1.0f, 3.0f);    // czajnik na parapecie obok gracza
    public static readonly Vector3 PigeonPos = new(-3.8f, 1.05f, 3.75f);   // gołąb na parapecie okna gracza
    public const int LateCol = 2, LateRow = 3;                             // wolne miejsce, na którym siada spóźniony
    public static readonly Vector3 ShopOrigin = new(60f, 0f, 0f);          // sklepik stoi daleko od sali, w tej samej scenie
    public static readonly Vector3 PubOrigin = new(120f, 0f, 0f);          // knajpa z zakończenia; za sklepikiem, bo po drugiej stronie stoją bloki zza okna
    public static readonly Vector3 CloakOrigin = new(180f, 0f, 0f);        // szatnia ze scenki po Wigilii, jeszcze dalej
    public static readonly Vector3 PartyOrigin = new(240f, 0f, 0f);        // impreza u Gufera
    public static readonly Vector3 SoberOrigin = new(300f, 0f, 0f);        // izba wytrzeźwień
    public static readonly Vector3 RainbowOrigin = new(900f, 0f, 0f);      // tęczowa kraina ze złego vape'a, za placem, bo też ma własne niebo
    public static readonly Vector3 YardOrigin = new(400f, 0f, 0f);         // plac przed uczelnią ze sceny otwarcia; daleko, bo ma własne bloki i niebo
    public static readonly Vector3 PlayerWindow = new(-4f, 1.85f, 4.0f);   // to okno otwiera gracz
}
