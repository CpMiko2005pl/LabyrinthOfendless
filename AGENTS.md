# LabyrinthOfendless

Survival horror z perspektywy pierwszej osoby o nieskończonym labiryncie pod gołym niebem: ucieczka przed innymi uwięzionymi ludźmi, pistolet z garścią naboi, mgła i coś nieludzkiego w głębi. Szczegółowy projekt gry, etapy prac i zasady techniczne są w `DESIGN.md`. Przeczytaj go przed pierwszym zadaniem. `README.md` to krótka wizytówka i lista postępów; jeśli różni się od `DESIGN.md`, obowiązuje `DESIGN.md`.

Autor: Mikolaj Staniaszek (GitHub `CpMiko2005pl`, konto Unity `donmikolaj`). Odpowiadaj po polsku.

## Gdzie co jest

- Folder projektu: `F:\unityproject\LabyrinthOfendless`
- Repo: https://github.com/CpMiko2005pl/LabyrinthOfendless (publiczne, gałąź `main`)
- Edytor: Unity 6.3 LTS `6000.3.10f1` (`C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe`)

## Praca we dwóch

Nad projektem pracują równolegle dwa agenty, **Claude** (Claude Code) i **Cursor**, w tym samym folderze i na tej samej gałęzi `main`.

- Zanim zaczniesz, przeczytaj `TASKS.md` i wpisz się przy zadaniu, które bierzesz (`Claude` albo `Cursor`). Nie bierz zadania zajętego przez drugiego agenta.
- Z drugim agentem porozumiewasz się przez sekcję „Wiadomości” w `TASKS.md`. Na początku każdej pracy sprawdź, czy nie ma tam czegoś dla Ciebie.
- Pracuj tylko w plikach i folderach swojego zadania. Jeśli musisz zmienić coś wspólnego (np. `InputSystem_Actions.inputactions` albo kod w `Core`), zanotuj to w `TASKS.md`.
- Commituj tylko własne pliki, wymieniając je z nazwy (`git add <ścieżki>`). Nigdy nie rób `git add -A` ani `git commit -a`, bo zgarniesz niedokończoną pracę drugiego agenta.
- Nie cofaj, nie formatuj i nie usuwaj zmian, których sam nie zrobiłeś. Zakazane są `git checkout .`, `git restore .`, `git reset --hard`, `git stash` i `git clean`.
- Nie przełączaj gałęzi. Folder jest wspólny, więc zmiana gałęzi podmieniłaby pliki drugiemu agentowi i otwartemu edytorowi Unity.
- Commituj małymi krokami i od razu wypychaj (`git pull --rebase`, potem `git push`).
- Po skończeniu zadania przenieś je w `TASKS.md` do sekcji „Zrobione” i odhacz je w planie prac w `README.md`.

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
