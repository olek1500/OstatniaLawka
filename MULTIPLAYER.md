# Multiplayer • wersja testowa

1. Każdy rozpakowuje cały ZIP do osobnego folderu na swoim komputerze. Uruchom OstatniaLawka.exe. Zostaw cloudflared.exe i folder data obok gry.
2. Gospodarz wybiera Multiplayer → Utwórz lobby. Gdy zaproszenie będzie gotowe, klika Kopiuj zaproszenie i wysyła kod na prywatnym czacie.
3. Znajomi wybierają Multiplayer, wklejają cały kod (razem z #) i klikają Dołącz kodem. Nie otwieraj kodu w przeglądarce.
4. Wybierz wolną ławkę lub prowadzącego. Gospodarz może kliknąć zajętą rolę, żeby zamienić się z graczem. Potrzeba jednego prowadzącego i 1–4 studentów. Tylko gospodarz uruchamia rundę i rewanż.

## Lobby i wynik

Wszyscy potrzebują tej samej wersji v4 (protokół 8). Gracz z inną wersją nie zajmie miejsca. Gospodarz wybiera tryb Palenie lub Ściąganie i mapę Sala lub Aula. Aula ma siedem poziomów i dwa przejścia ze schodami. Gracze siedzą w trzecim i czwartym rzędzie. Wolne miejsca uzupełniają statyści.

Lekcja trwa do 5 minut. Studenci wygrywają, gdy zaliczy co najmniej połowa graczy po ich stronie. Jeżeli to już niemożliwe, wygrywa prowadzący. Przy dzwonku prowadzący wygrywa, jeśli zapisał całą tablicę. W przeciwnym razie wygrywają studenci. Esc opuszcza pokój, a wyjście gospodarza kończy sesję.

## Prowadzący

- WASD i mysz służą do chodzenia i rozglądania się. Przy tablicy przytrzymaj LPM, żeby pisać. Puść, żeby się odwrócić. W sumie potrzeba 60 sekund pisania.
- Żółty znacznik prowadzi do kolejnych zadań. Podejdź i naciśnij E. Przynieś kredę z tyłu sali, porozmawiaj z kolegą przy drzwiach, zabierz materiały z biurka i otwórz laptop. Każdy etap pozwala zapisać kolejną część tablicy.
- Laptop pokazuje hasło na karteczce. Strzałki w bok wybierają pole, góra i dół zmieniają cyfrę. Zatwierdź Enterem. Powtórz sekwencję strzałek i uruchom rzutnik Enterem. E pozwala odejść. Gdy zgaśnie światło, użyj E przy włączniku obok drzwi.
- Wyceluj w studenta i użyj PPM, aby go przyłapać. Szukaj telefonu albo urządzenia i dymu. Spod ławki widać więcej z bliska. Pomyłka blokuje wskazywanie na 4 sekundy.
- Q odpytuje gracza pod celownikiem raz na 30 sekund. Ma 7 sekund na odpowiedź Z albo X. Jeśli ma dym w płucach, musi go wypuścić. Błąd lub brak odpowiedzi daje do 5 sekund postępu na tablicy w ramach bieżącego etapu.

## Palenie

- LPM wdech, PPM wydech, Ctrl chowanie się, F wachlowanie zeszytem. Zrób równowartość 15 pełnych buchów, opróżnij płuca i pozbądź się dymu. Kaszel psuje bucha.
- Przytrzymaj 1, wyceluj spluwką i puść. Masz 3 kulki. Trafienie kapusia usypia go na 10 sekund.
- W otwiera okno i przyspiesza usuwanie dymu do trzech razy. Prowadzący może spojrzeć na otwarte okno i nacisnąć F. Okno zamknie się na co najmniej 15 sekund.

## Ściąganie

- Przytrzymaj PPM, żeby odczytać podpowiedź z telefonu. Puść PPM i kliknij LPM, aby ją przepisać. Klawisze 1–4 pozwalają samodzielnie zaznaczyć A–D.
- Uzupełnij 10 odpowiedzi, schowaj telefon i uzyskaj co najmniej 6 poprawnych. Pytania odsłaniają się z postępem na tablicy lub co 22 sekundy, zależnie od tego, co nastąpi wcześniej. Kapuś może donieść o telefonie.

## Sieć

Testowa wersja korzysta z Cloudflare Quick Tunnel. Komputer gospodarza uruchamia dołączony program cloudflared na czas działania pokoju. Łączy się on z lokalnym serwerem gry. Kod pozwala wejść do pokoju, więc nie publikuj go. Nie trzeba zakładać konta ani zmieniać ustawień routera. Połączenie internetowe wymaga dostępności usługi Cloudflare. Gra nie ma migracji gospodarza ani wznawiania przerwanej rundy.

Jeśli pokój nie działa, sprawdź, czy każdy ma tę samą wersję i czy host rozpakował całe archiwum. Kod pojawia się dopiero wtedy, gdy adres pokoju odpowiada z internetu, zwykle po 15–40 sekundach. Gra sama ponawia nieudane połączenie do 6 razy. Jeśli host ponownie utworzył pokój, potrzebujesz nowego kodu. Sieć blokująca tunele lub WebSocket może uniemożliwić połączenie.

## Eksport na Windows x64

Wymagane są Godot 4.8 .NET, szablony eksportu .NET dla Windows i SDK .NET 10. Użyj profilu Windows Desktop w edytorze lub polecenia `godot --headless --path . --export-release "Windows Desktop" bin/OstatniaLawka.exe` po utworzeniu folderu bin. Do folderu wynikowego obok EXE dodaj [cloudflared dla Windows x64](https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/cloudflared-windows-amd64.exe) jako `cloudflared.exe` oraz [licencję](https://github.com/cloudflare/cloudflared/blob/2026.12.2/LICENSE). Testowana wersja 2026.12.2 ma SHA-256 `6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264`. Podczas uruchamiania z edytora program pomocniczy musi leżeć obok pliku wykonywalnego Godota.
