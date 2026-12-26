# Multiplayer • wersja testowa

1. Każdy rozpakowuje cały ZIP do osobnego folderu na swoim komputerze. Uruchom OstatniaLawka.exe. Zostaw cloudflared.exe i folder data obok gry.
2. Gospodarz wybiera Multiplayer → Utwórz lobby. Gdy zaproszenie będzie gotowe, klika Kopiuj zaproszenie i wysyła kod na prywatnym czacie.
3. Znajomi wybierają Multiplayer, wklejają cały kod (razem z #) i klikają Dołącz kodem. Nie otwieraj kodu w przeglądarce.
4. Wybierz wolne miejsce. Gospodarz może kliknąć zajętą rolę, żeby zamienić się z graczem. Tylko gospodarz wybiera mapę i ustawienia oraz uruchamia rundę i rewanż. Pozostali widzą jego wybór na bieżąco.

## Lobby i wynik

Wszyscy potrzebują tej samej wersji gry. Gracz z inną wersją nie zajmie miejsca. W lobby jest krótki opis celu i sterowania dla wybranej mapy, ustawień i Twojej roli.

| Mapa | Gracze | Kto prowadzi |
| --- | --- | --- |
| Sala | 1–4 studentów | gracz albo AI |
| Biblioteka | 1–4 studentów | zawsze gracz |
| WF | 1–2 bramkarzy | zawsze trener AI |
| Wigilia | 1–4 uczniów | gracz albo AI |

Ustawienia sali:

- **Zadanie:** palenie albo test.
- **Układ:** sala albo aula. Aula ma siedem poziomów i dwa przejścia ze schodami.
- **Prowadzi:** gracz albo AI. AI zajmuje miejsce prowadzącego, więc w pokoju mogą być wtedy najwyżej cztery osoby.
- **Więcej ustawień:** urządzenie (brak, rzutnik, czajnik albo detektor, przy teście zawsze brak), rywalizacja, kapuś, częstość wydarzeń i cztery wydarzenia włączane osobno.

Domyślnie jest palenie w sali z żywym prowadzącym, kapusiem i wszystkimi wydarzeniami, bez urządzenia i rywalizacji. Zmiana mapy i rewanż nie kasują ustawień. Gdy ustawienia nie da się wybrać, lobby podaje powód. Wolne miejsca uzupełniają statyści.

Runda trwa do 6 minut, a na wigilii niecałe 3,5 minuty. W sali studenci wygrywają, gdy zaliczy co najmniej połowa z nich. Gdy prowadzi AI, muszą zaliczyć wszyscy. Przy rywalizacji potrzeba co najmniej dwóch studentów i wygrywa pierwszy, który zaliczy. Prowadzący wygrywa, gdy studenci nie mogą już zaliczyć albo gdy przed dzwonkiem zapisze całą tablicę. Jeśli nie zdąży, wygrywają studenci.

Po rundzie gospodarz wybiera Rewanż albo Rewanż z zamianą ról, który oddaje prowadzenie kolejnej osobie. W lobby to samo robi przycisk Zamień role. Gdy AI zastąpi gracza, a potem gospodarz wróci do żywego prowadzącego, rolę odzyskuje ta sama osoba.

Esc w trakcie rundy trzeba nacisnąć dwa razy. Wyjście gospodarza kończy sesję wszystkim.

## Czat głosowy

Mikrofon jest otwarty przez całą rundę. V wycisza Cię i włącza z powrotem, a wybór zostaje na kolejne rundy. Lobby uprzedza o tym przed pierwszą rundą i pozwala wyciszyć się od razu. Poza rundą i pół sekundy po przejściu do innego okna mikrofon się wyłącza. F1–F4 wyciszają studentów, a F5 prowadzącego.

Głos dobiega z miejsca gracza. Szept słychać na sąsiednich ławkach, mowę na głos w całej sali. Prowadzący widzi przy celowniku, z której strony ktoś gada na głos, ale samo gadanie nie jest dowodem. Prowadzący AI reaguje na nie jak na kaszel, a w bibliotece robi hałas. Grajcie w słuchawkach: gra tłumi echo z głośników tylko częściowo.

## Prowadzący w sali

- WASD i mysz służą do chodzenia i rozglądania się. Przy tablicy przytrzymaj LPM i prowadź kredę myszą po śladzie. Puść, żeby się odwrócić. Cała tablica to około 90 sekund pisania.
- Zaczynasz z losowym kawałkiem kredy (50–100%), a tablica wymaga półtorej. Gdy kreda się skończy, weź nową z szuflady biurka klawiszem E.
- W trakcie lekcji pojawiają się wybrane w lobby zadania w losowej kolejności: gość przy drzwiach, lista obecności, awaria rzutnika na laptopie i zgaszone światło. Przy zwykłej częstości pierwsze przychodzi po 45–60 sekundach, a następne 50–90 sekund po zakończeniu poprzedniego. Podejdź do znacznika i naciśnij E. Pominięte zadanie samo mija.
- Laptop obsługuje się myszą, a hasło wpisuje z klawiatury. Esc pozwala odejść od niego bez utraty postępu.
- Wyceluj w studenta i użyj PPM, aby go przyłapać. Potrzebujesz dowodu: telefonu albo urządzenia i dymu. Pod ławkę widać dopiero z bliska. Pomyłka blokuje wskazywanie na 4 sekundy.
- Q odpytuje gracza pod celownikiem raz na 30 sekund. Ma 7 sekund na odpowiedź Z albo X. Błąd lub brak odpowiedzi przyspiesza pisanie na tablicy.
- F każe zamknąć otwarte okno, na które patrzysz. Okno zostaje zamknięte przez co najmniej 15 sekund.

## Palenie

- LPM wdech, PPM wydech, Ctrl chowanie się, F wachlowanie zeszytem. Zrób równowartość 15 pełnych buchów, opróżnij płuca i pozbądź się dymu. Kaszel psuje bucha.
- Przytrzymaj 1, wyceluj spluwką i puść. Masz 3 kulki. Trafienie kapusia usypia go na 10 sekund.
- W otwiera okno i przyspiesza usuwanie dymu do trzech razy.

Urządzenie wybrane w lobby obsługuje klawisz R:

- **Rzutnik:** prowadzący przy biurku kieruje snop rzutnika na rząd ławek. Widać w nim każdy dym, ale ekran zasłania tablicę. Student w snopie może oślepić prowadzącego lusterkiem, a spoza niego krzyknąć „Nieostre!”.
- **Czajnik:** student nastawia czajnik, którego para zasłania ławki przy oknie. Wachlowanie pcha ją dalej. Prowadzący wyciąga wtyczkę przy czajniku.
- **Detektor:** prowadzący przy biurku uzbraja detektor hałasu, który podejrzewa najgłośniejszą ławkę. Może ją potem skontrolować. Student stuka długopisem, żeby ściągnąć podejrzenie na siebie.

## Test

- Klucz jest wspólny, ale telefon każdego studenta ma tylko część odpowiedzi. Resztę trzeba sobie wyszeptać. Gdy ktoś wpadnie, wyjdzie albo odda arkusz, jego pytania przechodzą na pozostałych. Jedyny student ma w telefonie wszystko.
- Bez mikrofonu: T wybiera osobę, a przytrzymane G i 1–4 pokazuje jej literę na palcach. Trwa to 2,5 sekundy i prowadzący może Cię za to złapać. Nikt nie sprawdza, czy litera jest prawdziwa.
- Przytrzymaj PPM, żeby odczytać podpowiedź z telefonu. Puść PPM i kliknij LPM, aby ją przepisać. Klawisze 1–4 pozwalają samodzielnie zaznaczyć A–D.
- Uzupełnij 10 odpowiedzi, schowaj telefon i uzyskaj co najmniej 6 poprawnych. Pytania odsłaniają się z postępem na tablicy lub co 22 sekundy, zależnie od tego, co nastąpi wcześniej. Kapuś może donieść o telefonie.

## Współpraca i donosy

- **Palenie bez rywalizacji:** T wybiera kolegę, G pomaga mu przez 3 sekundy. Pomagającego można w tym czasie przyłapać.
- **Test:** szept albo litera na palcach, opisane wyżej. Gest widzi cała sala.
- **Rywalizacja:** T wybiera rywala, N donosi na niego prowadzącemu. Sam donos nie wystarcza, prowadzący nadal potrzebuje dowodu. Trafny donos daje premię. AI po donosie spogląda na wskazaną ławkę.
- **Gra z AI:** H zagaduje prowadzącego, Y ucisza kapusia, zanim doniesie na kolegę.

## Biblioteka

- Studenci zbierają wspólny cel z buchów: LPM wdech, PPM wydech, Ctrl pod ławkę, F wachlowanie. Bulgotanie i kaszel słychać. Przytrzymaj 1 i puść, żeby rzucić książką. Dopóki leży na podłodze, bibliotekarz nie może stemplować.
- Bibliotekarz porusza się WASD, za ladą stempluje karty LPM, podnosi książki E i przyłapuje z bliska PPM. Fałszywy alarm blokuje wskazywanie na 6 sekund.
- Sala ma po dwa upomnienia na każdego studenta. Bibliotekarz wygrywa, gdy wykorzysta wszystkie albo podstempluje komplet kart do dzwonka.

## WF

- To mecz z gry solo: grają dwie drużyny AI po czterech zawodników, a trener AI chodzi przy linii i pilnuje. Lekcja trwa 100 sekund.
- Sam stoisz w tej samej bramce co w solo, a drugiej broni AI. We dwóch każdy ma swoją bramkę, a akcje idą na obie równie często. Gdy ktoś wyjdzie, jego bramkę przejmuje AI.
- **Cel:** każdy robi swoje osiem pełnych buchów i pozbywa się dymu przed dzwonkiem. Wpadka jednego kończy grę obu.
- Zaciągaj się, gdy piłka jest pod drugą bramką. Gdy akcja idzie na Ciebie, schowaj urządzenie i broń, bo z zajętymi rękami nie złapiesz. Gol podnosi podejrzenia, obrona je obniża, ale wpadka jest dopiero wtedy, gdy trener coś zobaczy.
- Trener patrzy na jedną bramkę naraz. Kolega jest ponad 30 metrów dalej i usłyszy tylko krzyk, a krzyk może ściągnąć wzrok trenera. Mikrofon nie jest potrzebny do wygranej.
- **Sterowanie:** A i D ruch, Spacja skok w stronę ruchu (bez ruchu sam rzuca się za piłką), LPM wdech, PPM albo E wydech, F machanie rękami na dym. Kto macha, ten nie łapie.

## Wigilia

- Uczniowie przed dzwonkiem napełniają kubeczki i robią wspólny cel z buchów, a na koniec pozbywają się dymu i odstawiają termos. Termos jest jeden na cały stół, a kubeczki stają przed różnymi osobami.
- Przytrzymaj 1 i puść przy kresce, żeby nalać. Niedolany kubeczek można dolać, przelany trzeba napełnić od nowa. T podaje termos koledze, na którego patrzysz, R o niego prosi (bez odpowiedzi termos sam przyjedzie po 4 sekundach), H zagaduje opiekuna. LPM wdech, PPM wydech, Ctrl pod stół, F wachlowanie.
- Wpadka zabiera klasie jedno upomnienie, a złapany przez 10 sekund trzyma ręce na stole. Dowodem jest termos w ręce, świeżo rozlana herbata, urządzenie albo dym. Głośna rozmowa ściąga uwagę AI, ale dowodem nie jest.
- Opiekun wygrywa, gdy przed dzwonkiem rozda komplet opłatków albo wyczerpie zapas upomnień klasy. Przytrzymane LPM to rozmowa albo opłatek, a w czasie kolędy dyrygowanie z zamkniętymi oczami za dwa opłatki. PPM wskazuje ucznia. Pomyłka kosztuje opłatek i 5 sekund. Gdy prowadzi AI, dzwonek przed zrobieniem celu oznacza przegraną uczniów.

## Sieć

Testowa wersja korzysta z Cloudflare Quick Tunnel. Komputer gospodarza uruchamia dołączony program cloudflared na czas działania pokoju. Łączy się on z lokalnym serwerem gry. Kod pozwala wejść do pokoju, więc nie publikuj go. Nie trzeba zakładać konta ani zmieniać ustawień routera. Połączenie internetowe wymaga dostępności usługi Cloudflare. Gra nie ma migracji gospodarza ani wznawiania przerwanej rundy.

Jeśli pokój nie działa, sprawdź, czy każdy ma tę samą wersję i czy host rozpakował całe archiwum. Kod pojawia się dopiero wtedy, gdy adres pokoju odpowiada z internetu, zwykle po 15–40 sekundach. Gra sama ponawia nieudane połączenie do 6 razy. Jeśli host ponownie utworzył pokój, potrzebujesz nowego kodu. Sieć blokująca tunele lub WebSocket może uniemożliwić połączenie.

## Eksport na Windows x64

Wymagane są Godot 4.8 .NET, szablony eksportu .NET dla Windows i SDK .NET 10. Użyj profilu Windows Desktop w edytorze lub polecenia `godot --headless --path . --export-release "Windows Desktop" bin/OstatniaLawka.exe` po utworzeniu folderu bin. Do folderu wynikowego obok EXE dodaj [cloudflared dla Windows x64](https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/cloudflared-windows-amd64.exe) jako `cloudflared.exe` oraz [licencję](https://github.com/cloudflare/cloudflared/blob/2026.12.2/LICENSE). Testowana wersja 2026.12.2 ma SHA-256 `6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264`. Podczas uruchamiania z edytora program pomocniczy musi leżeć obok pliku wykonywalnego Godota.
