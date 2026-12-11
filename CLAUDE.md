# LabyrinthOfendless

Survival horror z perspektywy pierwszej osoby o ucieczce z nieskończonego labiryntu: walka z innymi uwięzionymi ludźmi, zdobywanie broni, ciemność i coś nieludzkiego w głębi. Pełna koncepcja gry i plan prac (checklista) są w `README.md`.

Autor: Mikolaj Staniaszek (GitHub `CpMiko2005pl`, konto Unity `donmikolaj`). Odpowiadaj po polsku.

## Gdzie co jest

- Folder projektu: `F:\unityproject\LabyrinthOfendless`
- Repo: https://github.com/CpMiko2005pl/LabyrinthOfendless (publiczne, gałąź `main`)
- Edytor: Unity 6.3 LTS `6000.3.10f1` (`C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe`)

## Stan projektu

Bardzo wczesny etap. Jest tylko szablon URP i nie ma jeszcze własnych skryptów.

- `Assets/Scenes/SampleScene.unity` to jedyna scena w buildzie.
- `Assets/Settings/`: ustawienia URP, osobne dla PC (`PC_RPAsset`, `PC_Renderer`) i Mobile.
- `Assets/InputSystem_Actions.inputactions`: domyślne akcje Input Systemu.
- `Assets/TutorialInfo/` i `Assets/Readme.asset` pochodzą z szablonu i można je usunąć.

## Technologia

- URP 17.3
- Input System 1.18. Projekt ma włączony tylko nowy Input System (`activeInputHandler: 1`), więc nie używaj `UnityEngine.Input`.
- AI Navigation 2.0.10 (NavMesh), dla przeciwników
- Timeline, Test Framework, Visual Scripting, Unity AI Assistant (wersja `pre`)
- C#

## Zasady pracy

- Każdy plik i folder w `Assets` ma swój `.meta` z GUID-em. Nie twórz `.meta` ręcznie, generuje je Unity. Przy przenoszeniu lub zmianie nazwy przenoś `.meta` razem z plikiem, inaczej zerwą się referencje.
- Sceny i prefaby (`.unity`, `.prefab`) to YAML zarządzany przez Unity. Edytuj je ręcznie tylko wtedy, gdy nie da się inaczej.
- Edytor Unity jest zwykle otwarty podczas pracy i sam rekompiluje skrypty po zmianach. Nie uruchamiaj Unity z wiersza poleceń na tym projekcie, gdy edytor jest otwarty, bo projekt jest wtedy zablokowany.
- `Library/`, `Temp/`, `Logs/` i `UserSettings/` są w `.gitignore` i nie trafiają do repo.
- Grafiki, modele, dźwięki i inne binaria idą przez Git LFS (reguły są w `.gitattributes`).
- Gdy jakaś funkcja z planu prac jest gotowa, odhacz ją w `README.md`.
