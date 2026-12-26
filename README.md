# Ostatnia Ławka

Pierwszoosobowa gra o tym, jak przetrwać semestr w ostatniej ławce. Prowadzący odwraca się do tablicy, więc masz chwilę na bucha. Zdążysz rozwiać dym, zanim się obejrzy? Uważaj na Kapusia. Prowadzi Excela.

**[Multiplayer – jak założyć lobby, dołączyć do znajomych i grać](MULTIPLAYER.md)**

## Jak zagrać z gałęzi `main` na Windowsie

1. Zainstaluj **Godot 4.8 w wersji .NET** oraz **.NET SDK 10**. Gra korzysta z C#, więc potrzebujesz edycji Godota z obsługą .NET.
2. [Pobierz kod z gałęzi `main` jako ZIP](https://github.com/olek1500/OstatniaLawka/archive/refs/heads/main.zip) i rozpakuj całe archiwum. Jeśli korzystasz z Gita, możesz też sklonować repozytorium.
3. W folderze z plikiem `project.godot` uruchom [`graj.bat`](graj.bat). Przed startem skrypt kompiluje grę i w razie potrzeby importuje nagrania. Pierwszy start może potrwać dłużej.

Jeśli skrypt nie znajduje Godota, otwórz **Godot 4.8 .NET**, zaimportuj [`project.godot`](project.godot) i naciśnij **F5**. Skrypt szuka `godot_console` w `PATH` oraz wersji konsolowej Godota w katalogu pakietów WinGet.

**Chcesz od razu sprawdzić konkretny etap?** Uruchom [`testuj.bat`](testuj.bat). Tryb testowy odblokowuje wszystkie lekcje, daje pełny plecak i nie nadpisuje zapisu kampanii. Skróty zobaczysz na ekranie.

## Kampania

| Etap | Co cię czeka |
|---|---|
| Analiza matematyczna | Obserwuj, kiedy prowadzący odwraca się od tablicy. |
| Mechanika | W snopie światła z rzutnika widać dym. |
| Biblioteka | Bibliotekarka nasłuchuje. Rzuć książką, żeby odwrócić jej uwagę. |
| WF | Stoisz na bramce. Wybierz dobry moment, bo do obrony potrzebujesz wolnych rąk. |
| Termodynamika | Na parapecie gotuje się woda, a w sali pojawia się Kapuś. |
| Automatyka | Pilnuj czujnika dymu i wypatruj hospitacji. |
| Wigilia klasowa | Przy wspólnym stole dolewaj z termosu, gdy opiekun nie patrzy. |
| Egzamin komisyjny | Odpowiedzi są w telefonie. Powodzenia. |

## Gra ze znajomymi

Wszyscy pobierzcie tę samą wersję gry. Gospodarz wybiera w menu **Multiplayer → Utwórz lobby** i przesyła znajomym kod prywatnie. Pozostali wklejają cały kod razem ze znakiem `#` i wybierają **Dołącz kodem**.

**Gospodarz potrzebuje `cloudflared.exe`** do utworzenia pokoju przez internet. Przy uruchamianiu ze źródeł umieść go obok pliku wykonywalnego Godota, a w gotowej paczce obok `OstatniaLawka.exe`.

W [instrukcji multiplayera](MULTIPLAYER.md) znajdziesz link do pobrania `cloudflared`, zasady poszczególnych trybów, sterowanie, opis czatu głosowego i instrukcję eksportu na Windows x64.

## Gdy gra się nie uruchamia

Po użyciu `graj.bat` sprawdź w folderze projektu `kompilacja.log` (budowanie gry), `import.log` (wczytywanie zasobów) lub `gra.log` (uruchomienie). Polecenie `dotnet --list-sdks` pozwala sprawdzić, czy system widzi SDK w wersji 10.
