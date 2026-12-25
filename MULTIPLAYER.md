# Multiplayer • wersja testowa

1. Każdy rozpakowuje cały ZIP do osobnego folderu na swoim komputerze. Uruchom OstatniaLawka.exe. Zostaw cloudflared.exe i folder data obok gry.
2. Gospodarz wybiera Multiplayer → Utwórz lobby. Gdy zaproszenie będzie gotowe, klika Kopiuj zaproszenie i wysyła kod na prywatnym czacie.
3. Znajomi wybierają Multiplayer, wklejają cały kod (razem z #) i klikają Dołącz kodem. Nie otwieraj kodu w przeglądarce.
4. Wybierz wolną ławkę lub prowadzącego. Gospodarz może kliknąć zajętą rolę, żeby zamienić się z graczem. Potrzeba jednego prowadzącego i 1–4 studentów. Tylko gospodarz uruchamia rundę i rewanż.

## Zasady

Runda trwa maksymalnie 90 sekund.
- Prowadzący trzyma spację, żeby zapisywać tablicę. Po 36 sekundach pisania tablica jest pełna. Puść spację, poczekaj na obrót i wciśnij numer ławki 1–4 w górnym rzędzie klawiatury, żeby złapać studenta. Za pomyłkę czekasz 3 sekundy.
- Studenci przytrzymują klawisz wskazany na dole ekranu. F – telefon, S – drzemka, E – ściąga. Każde zadanie wymaga łącznie 7 sekund. Możesz puścić i wrócić do niego później. Przez 0,85 s po przerwaniu nadal możesz wpaść.
- Kapuś AI zmienia obserwowaną ławkę. Przy pełnym podejrzeniu zgłasza studenta i daje prowadzącemu 2,4 s na reakcję.
- Studenci wygrywają, jeśli choć jeden ukończy trzy zadania albo dzwonek zastanie niepełną tablicę. Prowadzący wygrywa, jeśli zapisze tablicę i nikt nie ukończy kompletu.
- Esc oznacza wyjście z pokoju. Gdy gospodarz wychodzi, zamyka pokój. Po rozpoczęciu rundy dołączanie jest zablokowane.

## Sieć

Testowa wersja korzysta z Cloudflare Quick Tunnel. Komputer gospodarza uruchamia dołączony program cloudflared na czas działania pokoju. Łączy się on z lokalnym serwerem gry. Kod pozwala wejść do pokoju, więc nie publikuj go. Nie trzeba zakładać konta ani zmieniać ustawień routera. Połączenie internetowe wymaga dostępności usługi Cloudflare. Gra nie ma migracji gospodarza ani wznawiania przerwanej rundy.

Jeśli pokój nie działa, sprawdź, czy każdy ma tę samą wersję i czy host rozpakował całe archiwum. Odczekaj kilkanaście sekund i ponów próbę z tym samym kodem. Jeśli host ponownie utworzył pokój, potrzebujesz nowego kodu. Sieć blokująca tunele lub WebSocket może uniemożliwić połączenie.

## Eksport na Windows x64

Wymagane są Godot 4.8 .NET, szablony eksportu .NET dla Windows i SDK .NET 10. Użyj profilu Windows Desktop w edytorze lub polecenia `godot --headless --path . --export-release "Windows Desktop" bin/OstatniaLawka.exe` po utworzeniu folderu bin. Do folderu wynikowego obok EXE dodaj [cloudflared dla Windows x64](https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/cloudflared-windows-amd64.exe) jako `cloudflared.exe` oraz [licencję](https://github.com/cloudflare/cloudflared/blob/2026.12.2/LICENSE). Testowana wersja 2026.12.2 ma SHA-256 `6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264`. Podczas uruchamiania z edytora program pomocniczy musi leżeć obok pliku wykonywalnego Godota.

## Test z dwoma komputerami

- Załóż pokój i sprawdź, czy kod z błędną końcówką jest odrzucany. Następnie dołącz prawidłowym kodem, wybierz trzecią ławkę i zacznij grę.
- Przytrzymaj wskazany klawisz do zgłoszenia przez AI, wskaż 3 jako prowadzący i dokończ tablicę. Obie strony powinny zobaczyć wygraną prowadzącego.
- Zamień się rolą z drugą osobą, zagraj rewanż i tym razem wykonaj trzy zadania bez złapania. Obie strony powinny zobaczyć wygraną studentów.
- Opuść pokój jako host. Sprawdź powrót drugiego gracza do ekranu dołączania i możliwość uruchomienia gry solo.
