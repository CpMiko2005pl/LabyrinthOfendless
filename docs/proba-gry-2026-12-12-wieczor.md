# Wieczorna próba gry, 12 grudnia 2026

Próbę przeprowadził gpt1 we wspólnym edytorze Unity 6.3. Wyniki odnoszą się do kodu załadowanego w chwili danej sesji.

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
