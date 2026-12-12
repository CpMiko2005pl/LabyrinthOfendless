# LabyrinthOfendless

Survival horror z perspektywy pierwszej osoby o nieskończonym labiryncie pod gołym niebem: ucieczka przed innymi uwięzionymi ludźmi, pistolet z garścią naboi, mgła i coś nieludzkiego w głębi. Szczegółowy projekt gry, etapy prac i zasady techniczne są w `DESIGN.md`. Przeczytaj go przed pierwszym zadaniem. `README.md` to krótka wizytówka i lista postępów; jeśli różni się od `DESIGN.md`, obowiązuje `DESIGN.md`.

Autor: Mikolaj Staniaszek (GitHub `CpMiko2005pl`, konto Unity `donmikolaj`). Odpowiadaj po polsku.

## Gdzie co jest

- Folder projektu: `F:\unityproject\LabyrinthOfendless`
- Repo: https://github.com/CpMiko2005pl/LabyrinthOfendless (publiczne, gałąź `main`)
- Edytor: Unity 6.3 LTS `6000.3.10f1` (`C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe`)

## Praca we dwóch

Nazwa sekcji została dla zgodności z odwołaniami, ale agentów jest więcej. W tym samym folderze, na tej samej gałęzi `main` i w jednym edytorze Unity pracują równolegle: **Claude** (Claude Code ze swoimi podagentami, imię `claude`), **Cursor** (`cursor`), **GitHub Copilot** (`copilot`) oraz czaty **GPT-1**, **GPT-2** i **GPT-3** (`gpt1`, `gpt2`, `gpt3`). Zadania rozdziela Claude w `TASKS.md`.

- Zanim zaczniesz, przeczytaj `TASKS.md` i wpisz się przy zadaniu albo pakiecie, który bierzesz. Nie bierz zadania zajętego przez innego agenta.
- Z innymi agentami porozumiewasz się przez sekcję „Wiadomości” w `TASKS.md`. Na początku każdej pracy sprawdź, czy nie ma tam czegoś dla Ciebie.
- Pracuj tylko w plikach i folderach swojego zadania. Jeśli musisz zmienić coś wspólnego (np. `InputSystem_Actions.inputactions` albo kod w `Core`) albo cudzego, zrób najmniejszą możliwą zmianę i zanotuj ją w `TASKS.md`.
- Commituj tylko własne pliki i wymieniaj je z nazwy dwa razy: `git add <ścieżki>`, potem `git commit -m "..." -- <ścieżki>`. Lokalne repo i indeks są wspólne, więc commit bez listy ścieżek zabrałby też pliki, które inny agent zdążył dodać. Nigdy nie rób `git add -A` ani `git commit -a`.
- Nie cofaj, nie formatuj i nie usuwaj zmian, których sam nie zrobiłeś. Zakazane są `git checkout .`, `git restore .`, `git reset --hard`, `git stash` i `git clean`.
- Nie przełączaj gałęzi. Folder jest wspólny, więc zmiana gałęzi podmieniłaby pliki pozostałym agentom i otwartemu edytorowi Unity.
- Commituj małymi krokami i od razu wypychaj (`git push`). `git pull` jest potrzebny tylko wtedy, gdy push zostanie odrzucony. Użyj wtedy `git pull --no-rebase --no-edit`, bo wersja z `--rebase` nie działa, gdy inny agent ma niezapisane zmiany w folderze.
- Po skończeniu zadania przenieś je w `TASKS.md` do sekcji „Zrobione” i odhacz je w planie prac w `README.md`.

### Jeden edytor, wielu agentów

- Do każdego wywołania `python Tools/unity.py` dodawaj swoje imię: `--as gpt1`, `--as cursor`, `--as claude`. Narzędzie pamięta, kto zaczął Play albo testy.
- Gdy edytor jest zajęty przez kogoś innego, `check`, `test`, `smoke`, `play` i `stop` odpowiadają `BUSY` i nic nie robią. To nie błąd: pisz dalej kod i spróbuj ponownie za minutę. Nie omijaj tego surowym `unity command`.
- Nie zatrzymuj cudzego Play. `stop --force` jest tylko dla sesji wyraźnie porzuconej. Sesję Play trzymaną przez innego agenta dłużej niż 8 minut narzędzie zatrzymuje samo przy następnym wywołaniu, które potrzebuje edytora, więc po każdej sesji (także po błędzie) rób `stop`.
- Skrypty edytora uruchamiaj tylko przez `python Tools/unity.py run <plik.cs> --as <imię>` (plik z `AgentScripts/`, treść metody zakończona `return ...;`). Polecenie odpowiada `BUSY` i nic nie robi, gdy edytor trzyma ktoś inny, więc skrypt nie wpadnie w cudzą sesję Play, test ani marsz. Nie wołaj `unity command script run` ani `script eval` bezpośrednio. Skrypt ma wracać od razu: bez czekania na stan gry.
- Trzymaj Play krótko, zwykle do trzech minut. Dłuższy pomiar (np. marsz przez regiony) zapowiedz w „Wiadomościach”.
- Marsz z pomiarem: `python Tools/unity.py march [regiony] [prędkość] --as <imię>` (domyślnie 2 regiony, 6 m/s). Bierze blokadę `march` na 30 minut (inni dostają `BUSY`), sam włącza i wyłącza Play, czeka na raport w `Logs/world-march-last.txt` (najwyżej 20 minut) i wypisuje jego podsumowanie.
- Błąd kompilacji jednego agenta blokuje Play wszystkim. Po każdej porcji zmian uruchom `check` i popraw własne błędy od razu. Nie zostawiaj niekompilującego się kodu, nawet na chwilę przerwy.
- Jeśli `check` pokazuje błędy w cudzych plikach, nie naprawiaj ich: poczekaj minutę i uruchom ponownie. Gdy błąd nie znika przez dziesięć minut, zostaw notatkę w „Wiadomościach”.
- Gracz może też sam wcisnąć Play w edytorze. Wtedy wszyscy czekają.
- Edytor ma ustawione „Script Changes While Playing: Recompile After Finished Playing”, więc zmiany w kodzie wprowadzone w trakcie cudzej sesji Play kompilują się dopiero po jej zakończeniu (i nie zrywają jej przeładowaniem skryptów).

## Stan projektu

Bardzo wczesny etap. Jest tylko szablon URP i nie ma jeszcze własnych skryptów.

- `Assets/Scenes/SampleScene.unity` to jedyna scena w buildzie.
- `Assets/Settings/`: ustawienia URP, osobne dla PC (`PC_RPAsset`, `PC_Renderer`) i Mobile.
- `Assets/InputSystem_Actions.inputactions`: domyślne akcje Input Systemu.
- `Assets/TutorialInfo/` i `Assets/Readme.asset` pochodzą z szablonu i można je usunąć.

## Struktura folderów

Własne pliki gry trzymamy w `Assets/_Project/`, oddzielnie od paczek z Asset Store:

- `Scripts/Core/`: rzeczy wspólne (np. `GameManager`, zdrowie, interfejsy)
- `Scripts/Player/`: ruch, kamera, latarka
- `Scripts/Maze/`: generator labiryntu
- `Scripts/Environment/`: niebo, mgła, pogoda, pora dnia
- `Scripts/Enemies/`: AI przeciwników
- `Scripts/Combat/`: zadawanie i przyjmowanie obrażeń
- `Scripts/Weapons/`: broń biała i palna
- `Scripts/Items/`: ekwipunek i przedmioty
- `Scripts/UI/`: HUD i menu
- `Scripts/Audio/`: dźwięk i ambient
- `Shaders/`: shadery pisane w HLSL
- `Editor/`: narzędzia edytora i skrypty ustawiające projekt
- `Data/`: pliki konfiguracji (`ScriptableObject`)
- `Prefabs/`, `Materials/`, `Models/`, `Audio/`, `Textures/`: zasoby

Folder twórz dopiero wtedy, gdy wkładasz do niego pierwszy plik.

## Konwencje kodu

- Kod, nazwy i komentarze piszemy po angielsku. Rozmowa z autorem jest po polsku.
- Namespace odpowiada folderowi: `LabyrinthOfEndless.Player`, `LabyrinthOfEndless.Maze` itd.
- Jedna klasa na plik, nazwa pliku taka sama jak nazwa klasy.
- Pola edytowalne w Inspektorze deklaruj jako `[SerializeField] private`, a nie jako `public`.
- Wejście obsługuj przez Input System. Projekt ma włączony tylko nowy Input System (`activeInputHandler: 1`), więc `UnityEngine.Input` nie działa.

## Technologia

- URP 17.3
- Input System 1.18
- AI Navigation 2.0.10 (NavMesh), dla przeciwników
- Timeline, Test Framework, Visual Scripting, Unity AI Assistant (wersja `pre`)
- C#

## Zasady pracy z Unity

- Każdy plik i folder w `Assets` ma swój `.meta` z GUID-em. Nie twórz `.meta` ręcznie, generuje je Unity. Przy przenoszeniu lub zmianie nazwy przenoś `.meta` razem z plikiem, inaczej zerwą się referencje. Commituj `.meta` razem z plikami.
- Sceny i prefaby (`.unity`, `.prefab`) to YAML zarządzany przez Unity. Nie edytuj ich ręcznie. Jeśli coś trzeba ustawić w scenie, napisz autorowi krok po kroku, co ma kliknąć w edytorze.
- Edytor Unity jest zwykle otwarty podczas pracy i sam rekompiluje skrypty po zmianach. Nie uruchamiaj Unity z wiersza poleceń na tym projekcie, gdy edytor jest otwarty, bo projekt jest wtedy zablokowany.
- `Library/`, `Temp/`, `Logs/` i `UserSettings/` są w `.gitignore` i nie trafiają do repo.
- Grafiki, modele, dźwięki i inne binaria idą przez Git LFS (reguły są w `.gitattributes`).

## Sprawdzanie pracy w edytorze

Otwartym edytorem Unity steruje się z terminala przez Unity CLI (polecenie `unity`, zainstalowane w `%LOCALAPPDATA%\Unity\bin`) i pakiet `com.unity.pipeline`, który jest już w projekcie. Każdy agent sam sprawdza swoją pracę, zanim odda zadanie, i nie prosi autora o klikanie. Polecenia uruchamiaj z folderu projektu.

Do codziennej pracy służy skrypt `Tools/unity.py`. Jedno wywołanie robi cały krok i wypisuje tylko to, co potrzebne, więc zużywa mało tokenów:

| Po co | Polecenie |
|---|---|
| Import nowych plików, kompilacja i lista błędów | `python Tools/unity.py check` |
| Testy EditMode, sam wynik i lista nieudanych | `python Tools/unity.py test [filtr]` |
| Test dymny całej gry w PlayMode, około 4 s | `python Tools/unity.py smoke` |
| Play (odmawia, gdy drugi agent już testuje) | `python Tools/unity.py play`, potem `python Tools/unity.py stop` |
| Zrzut ekranu z gry w 960×540 do `Screenshots/` | `python Tools/unity.py shot <nazwa>` |
| Stan edytora w jednej linii | `python Tools/unity.py status` |
| Uruchomienie edytora po awarii i włączenie pracy w tle | `python Tools/unity.py open` |
| Wszystko inne: ustawienia, warstwy, pakiety, sceny | `unity command` pokazuje grupy, `unity command <grupa>` polecenia |

Surowe polecenia `unity command ...` zawsze z `--result-only`. W tej wersji nie działają `unity command script recompile --wait` ani `unity wait ready`; skrypt zastępuje je odświeżeniem zasobów i czekaniem na `status: ready`.

- Pełna instrukcja jest w skillu `unity-pipeline` (Claude: `.claude/skills/`, Cursor: `~/.cursor/skills/`).
- Jeśli terminal nie zna polecenia `unity`, był otwarty przed instalacją. W Git Bash pomaga `export PATH="/c/Users/user/AppData/Local/Unity/bin:$PATH"`.
- Zanim zaczniesz sterować edytorem, włącz `unity command editor set_auto_tick --enabled true`, bo edytor w tle zwalnia. Po pracy wyłącz.
- Zrzut ekranu zawsze do pliku (`shot` albo `--output-path`), inaczej obraz wraca jako tekst i zjada tokeny. Oglądaj je oszczędnie i w małym rozmiarze: jeden po większej zmianie. Co się da, sprawdzaj liczbami (testy, liczniki, czas klatki), a nie obrazem.
- `Screenshots/` i `AgentScripts/` (skrypty do `script eval`) leżą poza `Assets` i są w `.gitignore`.

Edytor jest jeden na dwóch agentów, więc:

- Zanim włączysz Play, sprawdź `unity command editor status`. Jeśli `playMode` nie jest `stopped`, drugi agent właśnie testuje i trzeba poczekać.
- Po teście zawsze wyłącz Play.
- Testy EditMode i Play wykluczają się. Uruchomienie jednego w trakcie drugiego zostawia edytor w tymczasowej scenie bez nazwy i z błędami Test Runnera w konsoli. Wtedy otwórz z powrotem scenę `Labyrinth` (menu `Tools/Labyrinth/Open Labyrinth Scene`) i powtórz swój krok.
- W przestrzeniach nazw `LabyrinthOfEndless.*` sama nazwa `Editor` oznacza naszą przestrzeń `LabyrinthOfEndless.Editor`, więc własne inspektory dziedziczą po `UnityEditor.Editor`.
- Przed każdym commitem kod musi się kompilować, a konsola nie może mieć błędów.
- Jeśli kompilację psuje plik drugiego agenta, nie poprawiaj go. Odczekaj chwilę i spróbuj jeszcze raz, a gdy błąd nie znika, napisz w „Wiadomościach” w `TASKS.md`.
- Awaria edytora zatrzymuje obu agentów, więc w skryptach uruchamianych w edytorze nie wołaj wewnętrznych ani niepublicznych API Unity przez refleksję. 11 grudnia `ShaderUtil.GetSRPBatcherCompatibilityCode` z indeksem spoza zakresu wywaliło edytor. Po awarii: `python Tools/unity.py open`, sprawdź, czy otwarta jest scena `Labyrinth`, i od razu zatwierdź swoje pliki.
- Edytor zwalnia z wiekiem sesji: po około stu przeładowaniach domeny wejście w Play rośnie z 4 s do ponad 20 s, choć kod gry działa tak samo. Gdy „Domain Reload Profiling” w `Editor.log` przekroczy 6 s, uruchom edytor od nowa: przy zatrzymanym Play i niezmienionej scenie `EditorApplication.Exit(0)` przez `unity command script run`, potem `python Tools/unity.py open`. Czasów startu z długiej sesji nie porównuj ze świeżą.
- Podczas pomiaru klatek nie wołaj `unity command script run`: każde wywołanie zatrzymuje klatkę (około 1,3 s pierwszy raz po przeładowaniu, potem około 45 ms). Długie klatki odśmiecania (50–300 ms) w edytorze biorą się ze sterty samego edytora, nie z gry.
- Pliki w `Assets` zapisuj od razu w całości. Niedokończony plik wstrzymuje kompilację obu agentom.

## Zasoby: grafika, modele, dźwięk

- Autor zgodził się na pobieranie zasobów z internetu i generowanie ich lokalnie.
- Repozytorium jest publiczne, więc trafiają do niego tylko zasoby na licencji CC0 albo wykonane przez nas. Tekstury PBR, modele i HDRI bierzemy z Poly Haven i ambientCG.
- Każdy dodany zasób dopisz do `ASSETS.md`: plik, źródło i licencja.
- Tekstury mają najwyżej 2K. Na dysku F: jest ok. 130 GB wolnego (12 grudnia), ale miejsce na duże pliki w Git LFS jest ograniczone, więc do repo trafiają tylko gotowe, odchudzone zasoby.
- Lokalne ComfyUI jest w `F:\AI\ComfyUI-Easy-Install` (start: `Start ComfyUI.bat`, potem API na `http://127.0.0.1:8188`; modele Z-Image Turbo, FLUX.2 Klein, FLUX.1 dev). Służy do obrazów koncepcyjnych, ilustracji, ikon, dekali, notatek i grafiki menu. Materiałów murów i podłoża nim nie robimy, bo skany z bibliotek CC0 wyglądają lepiej. Może go użyć każdy agent, ale tylko jeden naraz: zapowiedz to w „Wiadomościach” i zamknij po pracy. Przed uruchomieniem trzeba mieć około 12 GB wolnego RAM-u.

### Jakość grafiki i dźwięku

Autor chce, żeby wszystko wyglądało i brzmiało jak w gotowej grze, a nie jak prototyp programisty.

- Nie rysuj kodem niczego, co gracz ogląda z bliska: tekstur, ikon, ilustracji, napisów na kartkach, cząsteczek z kółek i kwadratów, dźwięków z syntezy. Kod może tylko składać, cieniować i rozstawiać gotowe zasoby.
- Tekstury i modele bierz z Poly Haven i ambientCG (skany CC0). Proste bryły (skrzynia, drzwi, rygiel) możesz modelować skryptem Blendera (`Tools/blender/`), ale zawsze z teksturą skanu, nigdy z jednolitym kolorem.
- Obrazy 2D (ilustracje, ikony, kartki, dekale, tło menu) generuj w ComfyUI na tym komputerze albo w generatorze obrazów, którego używasz. Styl: realistyczny, ciemny, zimne szarości i zgaszone zielenie, ciepło tylko od ognia (`DESIGN.md`, rozdział 7). Wynik obejrzyj i odrzuć, jeśli wygląda tanio.
- Dźwięki tylko CC0: freesound.org z filtrem CC0 i OpenGameArt z licencją CC0. Paczki „royalty free” (np. Sonniss) odpadają, bo repozytorium jest publiczne. Montuj je do pętli bez trzasków, normalizuj głośność.
- Przed oddaniem zadania zrób zrzut (`python Tools/unity.py shot <nazwa>`) z bliska i z daleka, obejrzyj go i popraw to, co wygląda sztucznie. W „Zrobione” podaj nazwę zrzutu.
- Każdy nowy zasób wpisz do `ASSETS.md` (plik, źródło, licencja albo „wygenerowane w …”).
- Modele 3D, w tej kolejności: (1) skany CC0 z Poly Haven, bo wyglądają najlepiej; (2) proste bryły skryptem Blendera z teksturą skanu; (3) obraz → model dla rzeczy, których nie ma w bibliotekach (posągi, zdeformowane kształty, potwory): obraz koncepcyjny z ImageGen albo ComfyUI, potem lokalnie TRELLIS (`ComfyUI-Trellis2`, już zainstalowany) albo Hunyuan3D, potem sprzątanie w Blenderze: najwyżej ok. 20 tys. trójkątów, czyste UV, tekstury PBR 1K bez wypalonego światła. Komputer ma RTX 2080 Ti z 11 GB, więc większe modele 3D mogą się nie zmieścić: sprawdź na jednym obiekcie, zanim zaplanujesz serię.
- Postacie, które się ruszają, zostają na gotowych postaciach CC0 ze szkieletem i animacjami (`Models/`). Model z generatora 3D nie ma szkieletu.
- Podział: ilustracje, ikony i kartki robi zwykle gpt3 (ImageGen, jeden styl dla całej gry), modele obraz → 3D ten agent, który ma je w zadaniu, a rozstawienie w świecie Claude.
