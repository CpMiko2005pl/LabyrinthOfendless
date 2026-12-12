# Wieczorna próba gry, 12 grudnia 2026

Próbę przeprowadził gpt1 we wspólnym edytorze Unity 6.3. Wyniki odnoszą się do kodu załadowanego w chwili danej sesji.

| Co | Wynik | Uwaga |
|---|---|---|
| 1. Pełne EditMode | nie przeszło | 782/786. Cztery niepowodzenia w AudioConfigTests. |
| 2. Kraty i zawał | przeszło | Trafienie w podporę, podniesienie przez gracza i podważenie przez Łowcę po 20 s. |
| 3. Przesunięcie i zapis | przeszło | Drżenie i pył z 10 m, przebudowa (0, 2), ochrona regionu gracza, 9/9 wersji i zamknięta krata po powrocie. |
| 4. Poczytalność | przeszło | Kroki i postać przy 0,08. Po śmierci i ponowieniu wartość 1 i puste liczniki. |
| 5. Podpowiedzi i menu | nie przeszło | Podpowiedzi, ostrzeżenie, powroty i „Kontynuuj” po pauzie działają. Przyciski nachodzą na siebie na obu ekranach. |
| 6. Winiety i pułapki | przeszło | W przebudowanym regionie jedna winieta i siedem pułapek, bez wyjątków. |
| 7. Noc z latarką | przeszło | 180,02 s czasu gry, 619,29 m, bez błędów gry. |
| 8. Marsz dwóch regionów | nie przeszło | Trasa ukończona, bez wyjątków C#, ale dwa błędy NavMesh Łowcy. Mediana 4,82 ms, p99,9 13,68 ms, ponad 8 ms w 1,38% klatek. |

## Testy EditMode

Pełny przebieg od 21:01 do 21:02 dał 782 zaliczone testy i 4 niepowodzenia na 786. Wszystkie cztery dotyczą pliku `Assets/_Project/Tests/Editor/Audio/AudioConfigTests.cs`. Właścicielem według `git log -1 --format=%s -- <plik>` był **claude4** (ostatni tytuł „claude4: Leaf noise band only where the land is leaf litter”). Zgłoszenie otrzymał też Copilot, który pracował nad dźwiękami AB.

| Test | Zasób | Właściciel |
|---|---|---|
| `BuiltAsset_HasInteractionAndCultistSounds` | konfiguracja dźwięków interakcji i Wyznawców | claude4 |
| `SpatialAudioImports_AreMono` | `Assets/_Project/Audio/Interactions/trader_wall_knock_01.ogg` | claude4 |
| `SpatialAudioImports_AreMono` | `Assets/_Project/Audio/Cultists/cultist_ritual_chant_loop_01.ogg` | claude4 |
| `SpatialAudioImports_AreMono` | `Assets/_Project/Resources/Hideouts/door_open.ogg` | claude4 |

## Obserwacje z Play

- **Pakiet Z, ziarno 12345.** Gra wygenerowała sześć miejsc z przeszkodami. Zdarzenie `Fired` wskazało `Collapse(Clone)`, po czym `Fallen` zmieniło się na prawdę. Po zamknięciu kraty gra wyświetliła podpowiedź o podnoszeniu. Przytrzymanie E przez 3,2 s otworzyło przejście. Po ponownym zamknięciu ustawiłem żywego Łowcę na NavMesh 1,35 m od kraty. Wyłączyłem jego sterowanie, żeby pozostał na miejscu. Po 15 s krata nadal była zamknięta, po 20 s była otwarta. Próba nie obejmowała samodzielnego dojścia AI.
- **Poczytalność, ziarno 1977.** Wymusiłem wartość 0,08 i wywołałem efekty przez `SanityDirector`. Liczniki pokazały jedną sekwencję kroków, jeden szept i jedną postać. Na `g1evefigure.png` widać sylwetkę po prawej. Po śmierci kliknąłem „Nowa próba”. Zmieniła się instancja gracza, poczytalność wyniosła 1, wymuszenie zniknęło i wszystkie trzy liczniki wróciły do zera. Dźwięki sprawdziłem licznikami, bez odsłuchu.
- **Stan plików.** Przy pierwszym uruchomieniu scenariusza poczytalności funkcja startowa wykryła jeden lub oba pliki (zapis, szkic). Skrypt kontynuował na graczu obecnym w scenie. Po śmierci obu plików brakowało. Nie ustaliłem, który plik istniał przed próbą, i nie miałem jego kopii. Dodałem do skryptu przerwanie scenariusza w takim przypadku.
- **Interfejs.** Po tymczasowym wyzerowaniu flag podpowiedzi zobaczyłem „W A S D: ruch / Mysz: rozglądanie się” (`g1evehint.png`). Po drugiej śmierci „Menu główne” otworzyło menu z aktywną „Nową grą”. Zgodnie z zasadą jednego życia po śmierci brak aktywnego „Kontynuuj”. Na `g1evedeath.png` tekst „Menu główne” styka się z ramką „Nowa próba”. Obszary kliknięć w `RunMenu.cs` mają 5 jednostek wspólnych (−262 ±24 oraz −330 ±49). Przyciski wywoływałem przez `Button.onClick`.
- **Przesunięcie, ziarno 12345.** Wygenerowałem odległy region (0, 2), wymusiłem spokój i ustawiłem `DueIn(0)`. Podczas zapowiedzi `WorldTremor.Strength` osiągnęło 0,999. W chwili zrzutu `g1evedust.png` było 75 cząstek, w tym 15 w kadrze w odległości 9–11 m bez przeszkody na linii widzenia. Wersja (0, 2) wzrosła z 0 do 1, ziarno zmieniło się z 2146828096 na 1403426056. Gracz pozostał w tym samym obiekcie regionu o wersji 0 i ziarnie 1055938006.
- **Odpoczynek i powrót.** Zamknąłem kratę w (319, 0, 142) i odpocząłem przez E w zaryglowanej kryjówce. Po Esc i pierwszym kliknięciu „Menu główne” ostrzeżenie było w osobnym wierszu. Na `g1evepause.png` dolna część „Dziennika” i „Na pewno?” zachodzi na „Wznów grę”. Drugie kliknięcie otworzyło menu. „Kontynuuj” przywróciło 9 z 9 wersji, licznik 1 i zamkniętą kratę we właściwym miejscu. Zegar następnego Przesunięcia miał w zapisie 1048,294 s, po wczytaniu 1046,894 s.
- **Winiety i pułapki.** Po wczytaniu przeniosłem gracza na środek głównej trasy w (0, 2). Pięć odczytów co 3,2 s potwierdziło wersję 1, jedną winietę AJ i siedem pułapek przypisanych do tego regionu. Przy doczytywaniu nie pojawił się wyjątek.
- **Drżenie i podpowiedzi w kolejnej próbie.** Pierwszy pomiar dotyczył lokalnej pozycji kamery, a grą porusza jej rodzic `CameraOffset`. Powtórzyłem zapowiedź na stojąco i zmierzyłem na nim maksymalnie 1,57 cm przesunięcia i 0,296° obrotu przy sile 0,9997. Widziałem po kolei podpowiedzi ruchu i biegu. Po śmierci i ponownym starcie znacznik obejrzenia ruchu pozostał ustawiony, a po 4,2 s podpowiedź nie wróciła.
- **Noc.** Z menu uruchomiłem „Nową grę” z ziarnem 12345, ustawiłem północ i zatrzymałem zegar dobowy. Włączyłem latarkę i podałem graczowi ruch oraz obrót przez `IPlayerInputSource`. Przeszedł 619,29 m po głównej trasie bez sprintu i bez teleportacji. Latarka świeciła we wszystkich odczytach, gracz przeżył. Aby zachować limit Play, symulacja działała w tempie 1,25× przez 144 s rzeczywiste (180,02 s gry). Ten przebieg nie służył do pomiaru wydajności.

## Marsz

Jedyny `march 2` trwał od 21:21 do 21:27. Raport `Logs/world-march-last.txt` podaje ziarno 1977, 2560×1440, 1794 m w 299 s przy 6 m/s. Wśród 59 467 klatek mediana wyniosła 4,82 ms, p99 8,57 ms, p99,9 13,68 ms, maksimum 373,83 ms. Powyżej 8 ms było 821 klatek (1,38%), powyżej 16 ms było 21. Gracz miał grunt we wszystkich klatkach i NavMesh w 1983/1983 kontrolach. Na bramach nie było przerw trasy.

Claude15 zgłosił w TASKS.md obce wywołanie skryptu z przestawieniem gracza w sesji gpt1. Podana godzina nie pasuje do okien pomiaru, więc nie dało się przypisać ingerencji do konkretnej sesji ani wykluczyć wpływu na maksymalną klatkę. Marszu nie powtarzałem.

## Wyjątki i błędy z Editor.log

Przed każdym wejściem zapisałem liczbę wierszy i sprawdzałem wyłącznie przyrost do wyjścia. Zakresy włącznie obejmują EditMode 124577–124897, przerwany start Play 137720–138511, poczytalność 138512–140026, Z 142312–145334, Przesunięcie 147061–148443, noc 149253–152689, kamerę 152690–154234 i marsz 154235–158681. Pierwsze wejście zakończyłem bez uruchamiania scenariusza, bo po równoległym zakończeniu testów zniknęła blokada.

**Wyjątki C# w grze — 0.** Błędy natywne i kompilacji podaję osobno. Dwa komunikaty NavMesh dotyczą tej samej próby utworzenia Łowcy. Właściciela wskazuje ostatni commit w HunterBootstrap.cs, ponieważ tytuł ostatniej zmiany EnemyCharacter.cs nie zawiera imienia.

| Miejsce lub komunikat | Liczba | Właściciel |
|---|---:|---|
| Marsz, wiersz 156052, „Failed to create agent…”, `Enemies/HunterBootstrap.FinishPair:330` → `EnemyCharacter.Spawn:78`, dodawanie NavMeshAgent | 1 | claude6 |
| Marsz, wiersz 156065, ten sam komunikat i wywołujący → `EnemyCharacter.Spawn:88`, Warp | 1 | claude6 |
| Po raporcie z marszu, CS0012 w `Tests/Editor/UI/RunMenuPagesTests.cs:38`, brak odwołania do zestawu Player | 1 błąd, 3 wpisy | claude16 według przydziału UI, plik poza gitem |
| Licencjonowanie, kod 404 | 18 | usługa Unity |
| NoSubscription | 41 | Unity AI Assistant |

Dodatkowo w oknach Play odnotowałem 655 ostrzeżeń o braku AudioListener, w tym 430 po powrocie z ekranu śmierci do menu (zgłoszone Copilotowi i claude4). URP 30 razy obniżyło rozdzielczość cieni w atlasie. Przy ładowaniu edytor informował o braku natywnych rozszerzeń WindowsStandalone i WebGL. Komunikat parsera JSON w EditMode pochodził z celowo uszkodzonego pliku testowego winiet.

Po sesjach w roboczej wersji RunMenu.cs pozycja wiersza zmieni?a si? z ?262 na ?256. Przy podanych wysoko?ciach pozostawia to jednostk? odst?pu. Nowego uk?adu nie ocenia?em w Play.
Po dodaniu referencji Player przez innego agenta końcowy `check` o 21:32 przeszedł. Pełny wynik EditMode powyżej pochodzi z pierwszego przebiegu.
