# Multiplayer • wersja testowa

1. Każdy rozpakowuje cały ZIP do osobnego folderu na swoim komputerze. Uruchom OstatniaLawka.exe. Zostaw cloudflared.exe i folder data obok gry.
2. Gospodarz wybiera Multiplayer → Utwórz lobby. Gdy zaproszenie będzie gotowe, klika Kopiuj zaproszenie i wysyła kod na prywatnym czacie.
3. Znajomi wybierają Multiplayer, wklejają cały kod (razem z #) i klikają Dołącz kodem. Nie otwieraj kodu w przeglądarce.
4. Wybierz wolną ławkę lub prowadzącego. Gospodarz może kliknąć zajętą rolę, żeby zamienić się z graczem. Potrzeba jednego prowadzącego i 1–4 studentów. Tylko gospodarz uruchamia rundę i rewanż.

## Zasady

Runda to pierwsza lekcja z gry solo (analiza matematyczna) w tej samej sali, tylko prowadzącym jest gracz. Trwa 2 minuty. Wszyscy grają tym samym sprzętem: ulepszenia i przedmioty ze sklepiku nie działają, a postęp i zapis gry solo nie są ruszane.

### Student

Siedzisz w jednej z czterech ławek z tyłu sali i grasz tak jak w grze solo, z tymi samymi rękami, urządzeniem i dymem.

| Sterowanie | Co robi |
| --- | --- |
| Mysz | rozglądanie się |
| LPM albo spacja (trzymaj) | urządzenie do ust i wdech |
| PPM albo E (trzymaj) | wydech |
| Ctrl albo S (trzymaj) | schowanie się pod ławkę |
| F (trzymaj) | wachlowanie zeszytem |

- Cel to pięć pełnych buchów. Za długi wdech albo za długie trzymanie dymu kończy się kaszlem i buch przepada.
- Zaliczasz, gdy cel jest pełny, płuca puste, a chmura wokół Ciebie zniknęła. Od tej chwili nic Ci nie grozi.
- Okna w multiplayerze się nie otwiera. Zostaje wachlowanie i wydech pod ławką.
- Oczy na górze ekranu pokazują, czy prowadzący patrzy w Twoją stronę. Słychać też jego kroki i to, że przestał pisać.
- Kapuś AI siedzi w środku sali. Gdy się odwraca, patrzy na jedną ławkę. Jeśli przez 0,7 s zobaczy urządzenie albo dym, donosi.

### Prowadzący

Chodzisz po sali i patrzysz własnymi oczami. Nie ma podpisów nad głowami ani wskaźników winy: widzisz tylko to, co widać w sali.

| Sterowanie | Co robi |
| --- | --- |
| Mysz | rozglądanie się |
| WASD albo strzałki | chodzenie: przód sali, dwa przejścia między ławkami, pas przy drzwiach i tył za ostatnim rzędem |
| LPM albo spacja (trzymaj, z przodu sali) | podejście do tablicy i pisanie |
| PPM albo E | wskazanie studenta, w którego celujesz |

- Tablicę zapełnia 50 sekund pisania. Gdy piszesz, stoisz tyłem i nie widzisz sali. Po puszczeniu przycisku odwrót trwa 0,7 s.
- Wskazanie jest trafne, jeśli w tej chwili widać u studenta dowód: urządzenie w ręce, wydech, chmurę dymu albo wachlowanie dymu. To, co dzieje się pod ławką, widać dopiero z około 2 metrów.
- Po donosie kapusia masz około 3 sekund, żeby wskazać tego, kogo kapuś pokazuje ręką. Donos działa, dopóki student ma dym w płucach albo wokół siebie.
- Fałszywy alarm blokuje wskazywanie na 4 sekundy.

### Kto wygrywa

- Studenci wygrywają od razu, gdy zaliczy połowa z nich (zaokrąglając w górę), albo przy dzwonku, jeśli tablica nie jest zapisana do końca.
- Prowadzący wygrywa od razu, gdy złapie tylu studentów, że połowa nie może już zaliczyć, albo przy dzwonku, jeśli tablica jest pełna.
- Złapany student odpada do końca rundy i może tylko patrzeć.
- O wpadkach, celu, dymie i kapusiu rozstrzyga komputer gospodarza. Klienci wysyłają tylko swoje gesty, wzrok i pozycję prowadzącego; prędkość i teren chodzenia są sprawdzane.
- Esc oznacza wyjście z pokoju. Gdy gospodarz wychodzi, zamyka pokój. Po rozpoczęciu rundy dołączanie jest zablokowane.

## Sieć

Testowa wersja korzysta z Cloudflare Quick Tunnel. Komputer gospodarza uruchamia dołączony program cloudflared na czas działania pokoju. Łączy się on z lokalnym serwerem gry. Kod pozwala wejść do pokoju, więc nie publikuj go. Nie trzeba zakładać konta ani zmieniać ustawień routera. Połączenie internetowe wymaga dostępności usługi Cloudflare. Gra nie ma migracji gospodarza ani wznawiania przerwanej rundy.

Jeśli pokój nie działa, sprawdź, czy każdy ma tę samą wersję i czy host rozpakował całe archiwum. Odczekaj kilkanaście sekund i ponów próbę z tym samym kodem. Jeśli host ponownie utworzył pokój, potrzebujesz nowego kodu. Sieć blokująca tunele lub WebSocket może uniemożliwić połączenie.

## Eksport na Windows x64

Wymagane są Godot 4.8 .NET, szablony eksportu .NET dla Windows i SDK .NET 10. Użyj profilu Windows Desktop w edytorze lub polecenia `godot --headless --path . --export-release "Windows Desktop" bin/OstatniaLawka.exe` po utworzeniu folderu bin. Do folderu wynikowego obok EXE dodaj [cloudflared dla Windows x64](https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/cloudflared-windows-amd64.exe) jako `cloudflared.exe` oraz [licencję](https://github.com/cloudflare/cloudflared/blob/2026.12.2/LICENSE). Testowana wersja 2026.12.2 ma SHA-256 `6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264`. Podczas uruchamiania z edytora program pomocniczy musi leżeć obok pliku wykonywalnego Godota.

## Test z dwoma komputerami

- Załóż pokój i sprawdź, czy kod z błędną końcówką jest odrzucany. Następnie dołącz prawidłowym kodem, wybierz trzecią ławkę i zacznij grę.
- Jako student weź bucha i wypuść dym nad ławką. Prowadzący powinien zobaczyć urządzenie przy ustach i kłęby dymu w tym samym miejscu, a student sylwetkę prowadzącego chodzącą po sali i piszącą na tablicy.
- Jako prowadzący wyceluj w studenta z chmurą i kliknij PPM. Obie strony powinny zobaczyć wpadkę: student podnosi ręce, runda kończy się wygraną prowadzącego.
- Wskaż studenta, który nic nie robi. Powinien pojawić się fałszywy alarm i 4 sekundy blokady.
- Zamień się rolą z drugą osobą, zagraj rewanż i tym razem zrób cel, gdy prowadzący pisze, a dym rozwiej zeszytem. Obie strony powinny zobaczyć wygraną studentów.
- Poczekaj jako student z urządzeniem przy ustach, aż kapuś się odwróci. Prowadzący powinien usłyszeć donos i zobaczyć, kogo kapuś pokazuje.
- Opuść pokój jako host. Sprawdź powrót drugiego gracza do ekranu dołączania i możliwość uruchomienia gry solo.
