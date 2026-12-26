# Multiplayer • wersja testowa

1. Każdy rozpakowuje cały ZIP do osobnego folderu na swoim komputerze. Uruchom OstatniaLawka.exe. Zostaw cloudflared.exe i folder data obok gry.
2. Gospodarz wybiera Multiplayer → Utwórz lobby. Gdy zaproszenie będzie gotowe, klika Kopiuj zaproszenie i wysyła kod na prywatnym czacie.
3. Znajomi wybierają Multiplayer, wklejają cały kod (razem z #) i klikają Dołącz kodem. Nie otwieraj kodu w przeglądarce.
4. Wybierz wolną ławkę lub prowadzącego. Gospodarz może kliknąć zajętą rolę, żeby zamienić się z graczem. Tylko gospodarz wybiera lekcję, wariant i mapę oraz uruchamia rundę i rewanż. Pozostali widzą jego wybór na bieżąco.

## Lobby i wynik

Wszyscy potrzebują tej samej wersji v4 (protokół 10). Gracz z inną wersją nie zajmie miejsca. Pod przyciskami lobby jest krótki opis celu i sterowania dla wybranej lekcji, wariantu i Twojej roli.

| Lekcja | Tryb | Warianty | Mapa |
| --- | --- | --- | --- |
| 1. Analiza | Palenie | drużyny, każdy na siebie, wspólnie kontra AI | sala lub aula |
| 2. Mechanika | Palenie z rzutnikiem | jak w Analizie | sala lub aula |
| 3. Biblioteka | czytelnia | tylko drużyny | czytelnia |
| 4. WF | bramkarze i trener | tylko drużyny | boisko |
| 5. Termodynamika | Palenie z czajnikiem | jak w Analizie | sala lub aula |
| 6. Automatyka | Palenie z detektorem | jak w Analizie | sala lub aula |
| 7. Egzamin | Ściąganie | jak w Analizie | sala lub aula |

- **Drużyny:** prowadzący i 1–4 studentów. Studenci wygrywają, gdy zaliczy co najmniej połowa z nich.
- **Każdy na siebie:** prowadzący i 2–4 studentów. Wygrywa pierwszy student, który zaliczy.
- **Wspólnie kontra AI:** 1–4 studentów, prowadzącym steruje gra. Zaliczyć muszą wszyscy, więc jedna wpadka kończy rundę. Przy pięciu osobach ten wariant jest niedostępny.

Niedostępnych ustawień nie da się wybrać, a lobby podaje powód. Aula ma siedem poziomów i dwa przejścia ze schodami. Wolne miejsca uzupełniają statyści.

Lekcja trwa do 6 minut. W sali prowadzący wygrywa, gdy studenci nie mogą już zaliczyć albo gdy przed dzwonkiem zapisze całą tablicę. Jeśli nie zdąży, wygrywają studenci. Po rundzie gospodarz wybiera Rewanż albo Rewanż z zamianą ról, który oddaje prowadzenie kolejnej osobie. W lobby to samo robi przycisk Zamień role.

Esc w trakcie rundy trzeba nacisnąć dwa razy. Wyjście gospodarza kończy sesję wszystkim.

## Czat głosowy

Mikrofon jest otwarty przez całą rundę. V wycisza Cię i włącza z powrotem, a wybór zostaje na kolejne rundy. Lobby uprzedza o tym przed pierwszą rundą i pozwala wyciszyć się od razu. Poza rundą i pół sekundy po przejściu do innego okna mikrofon się wyłącza. F1–F4 wyciszają studentów, a F5 prowadzącego.

Głos dobiega z miejsca gracza. Szept słychać na sąsiednich ławkach, mowę na głos w całej sali. Prowadzący widzi przy celowniku, z której strony ktoś gada na głos, ale samo gadanie nie jest dowodem. Prowadzący AI reaguje na nie jak na kaszel, a w bibliotece robi hałas. Grajcie w słuchawkach: gra tłumi echo z głośników tylko częściowo.

## Prowadzący w sali

- WASD i mysz służą do chodzenia i rozglądania się. Przy tablicy przytrzymaj LPM i prowadź kredę myszą po śladzie. Puść, żeby się odwrócić. Cała tablica to około 90 sekund pisania.
- Zaczynasz z losowym kawałkiem kredy (50–100%), a tablica wymaga półtorej. Gdy kreda się skończy, weź nową z szuflady biurka klawiszem E.
- W trakcie lekcji pojawiają się 3 lub 4 zadania w losowej kolejności: gość przy drzwiach, lista obecności, awaria rzutnika na laptopie i zgaszone światło. Pierwsze przychodzi po 45–60 sekundach, następne 50–90 sekund po zakończeniu poprzedniego. Podejdź do znacznika i naciśnij E. Pominięte zadanie samo mija.
- Laptop obsługuje się myszą, a hasło wpisuje z klawiatury. Esc pozwala odejść od niego bez utraty postępu.
- Wyceluj w studenta i użyj PPM, aby go przyłapać. Potrzebujesz dowodu: telefonu albo urządzenia i dymu. Pod ławkę widać dopiero z bliska. Pomyłka blokuje wskazywanie na 4 sekundy.
- Q odpytuje gracza pod celownikiem raz na 30 sekund. Ma 7 sekund na odpowiedź Z albo X. Błąd lub brak odpowiedzi przyspiesza pisanie na tablicy.
- F każe zamknąć otwarte okno, na które patrzysz. Okno zostaje zamknięte przez co najmniej 15 sekund.

## Palenie

- LPM wdech, PPM wydech, Ctrl chowanie się, F wachlowanie zeszytem. Zrób równowartość 15 pełnych buchów, opróżnij płuca i pozbądź się dymu. Kaszel psuje bucha.
- Przytrzymaj 1, wyceluj spluwką i puść. Masz 3 kulki. Trafienie kapusia usypia go na 10 sekund.
- W otwiera okno i przyspiesza usuwanie dymu do trzech razy.

Trzy lekcje mają własne urządzenie pod klawiszem R:

- **Mechanika:** prowadzący przy biurku kieruje snop rzutnika na rząd ławek. Widać w nim każdy dym, ale ekran zasłania tablicę. Student w snopie może oślepić prowadzącego lusterkiem, a spoza niego krzyknąć „Nieostre!”.
- **Termodynamika:** student nastawia czajnik, którego para zasłania ławki przy oknie. Wachlowanie pcha ją dalej. Prowadzący wyciąga wtyczkę przy czajniku.
- **Automatyka:** prowadzący przy biurku uzbraja detektor hałasu, który podejrzewa najgłośniejszą ławkę. Może ją potem skontrolować. Student stuka długopisem, żeby ściągnąć podejrzenie na siebie.

## Ściąganie

- Klucz jest wspólny, ale telefon każdego studenta ma tylko część odpowiedzi. Resztę trzeba sobie wyszeptać. Gdy ktoś wpadnie, wyjdzie albo odda arkusz, jego pytania przechodzą na pozostałych. Jedyny student ma w telefonie wszystko.
- Bez mikrofonu: T wybiera osobę, a przytrzymane G i 1–4 pokazuje jej literę na palcach. Trwa to 2,5 sekundy i prowadzący może Cię za to złapać. Nikt nie sprawdza, czy litera jest prawdziwa.
- Przytrzymaj PPM, żeby odczytać podpowiedź z telefonu. Puść PPM i kliknij LPM, aby ją przepisać. Klawisze 1–4 pozwalają samodzielnie zaznaczyć A–D.
- Uzupełnij 10 odpowiedzi, schowaj telefon i uzyskaj co najmniej 6 poprawnych. Pytania odsłaniają się z postępem na tablicy lub co 22 sekundy, zależnie od tego, co nastąpi wcześniej. Kapuś może donieść o telefonie.

## Współpraca i donosy

- **Drużyny i gra z AI:** T wybiera kolegę, G pomaga mu przez 5 sekund. Pomagającego można w tym czasie przyłapać.
- **Każdy na siebie:** T wybiera rywala, N donosi na niego prowadzącemu. Sam donos nie wystarcza, prowadzący nadal potrzebuje dowodu. Trafny donos daje premię.
- **Gra z AI:** H zagaduje prowadzącego, Y ucisza kapusia, zanim doniesie na kolegę.

## Biblioteka

- Studenci zbierają wspólny cel z buchów: LPM wdech, PPM wydech, Ctrl pod ławkę, F wachlowanie. Bulgotanie i kaszel słychać. Przytrzymaj 1 i puść, żeby rzucić książką. Dopóki leży na podłodze, bibliotekarz nie może stemplować.
- Bibliotekarz porusza się WASD, za ladą stempluje karty LPM, podnosi książki E i przyłapuje z bliska PPM. Fałszywy alarm blokuje wskazywanie na 6 sekund.
- Sala ma po dwa upomnienia na każdego studenta. Bibliotekarz wygrywa, gdy wykorzysta wszystkie albo podstempluje komplet kart do dzwonka.

## WF

- Trener porusza się WASD. Przytrzymaj LPM i puść, żeby strzelić. PPM w trakcie zamachu to zwód. Q to gwizdek na bramkarza z e-papierosem. Do wygranej potrzeba 6 goli.
- Bramkarze poruszają się A i D. LPM i PPM to rzut w lewo i w prawo, Spacja to wyskok, F to buch. Wygrywają po zebraniu 24 punktów za obrony i buchy albo gdy dotrwają do dzwonka.

## Sieć

Testowa wersja korzysta z Cloudflare Quick Tunnel. Komputer gospodarza uruchamia dołączony program cloudflared na czas działania pokoju. Łączy się on z lokalnym serwerem gry. Kod pozwala wejść do pokoju, więc nie publikuj go. Nie trzeba zakładać konta ani zmieniać ustawień routera. Połączenie internetowe wymaga dostępności usługi Cloudflare. Gra nie ma migracji gospodarza ani wznawiania przerwanej rundy.

Jeśli pokój nie działa, sprawdź, czy każdy ma tę samą wersję i czy host rozpakował całe archiwum. Kod pojawia się dopiero wtedy, gdy adres pokoju odpowiada z internetu, zwykle po 15–40 sekundach. Gra sama ponawia nieudane połączenie do 6 razy. Jeśli host ponownie utworzył pokój, potrzebujesz nowego kodu. Sieć blokująca tunele lub WebSocket może uniemożliwić połączenie.

## Eksport na Windows x64

Wymagane są Godot 4.8 .NET, szablony eksportu .NET dla Windows i SDK .NET 10. Użyj profilu Windows Desktop w edytorze lub polecenia `godot --headless --path . --export-release "Windows Desktop" bin/OstatniaLawka.exe` po utworzeniu folderu bin. Do folderu wynikowego obok EXE dodaj [cloudflared dla Windows x64](https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/cloudflared-windows-amd64.exe) jako `cloudflared.exe` oraz [licencję](https://github.com/cloudflare/cloudflared/blob/2026.12.2/LICENSE). Testowana wersja 2026.12.2 ma SHA-256 `6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264`. Podczas uruchamiania z edytora program pomocniczy musi leżeć obok pliku wykonywalnego Godota.
