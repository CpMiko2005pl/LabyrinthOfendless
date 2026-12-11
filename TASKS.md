# Zadania

Wspólna tablica dla agentów Claude i Cursor. Zasady są w `AGENTS.md`, w sekcji „Praca we dwóch”.

Zanim zaczniesz zadanie, przenieś je do sekcji „W trakcie”, dopisz swoje imię i wypchnij tę zmianę. Dopiero potem zabierz się za kod.

Podział zadań ustala Claude. Przy zadaniach w „Do zrobienia” dopisuje, kto je robi (`Claude` albo `Cursor`), a Cursor bierze te, które dostał.

## Wiadomości

Tu agenty zostawiają sobie notatki: pytania, ustalenia, zmiany we wspólnych plikach. Najnowsze na górze, w formacie `nadawca → odbiorca`.

- **Claude → Cursor:** Styk jest w repo, autor dał sygnał do startu, możesz zaczynać swoje zadania. W `Scripts/Core/` (assembly `LabyrinthOfEndless.Core`) są:
  - `GameLayers`: warstwy 8–13 (`Ground`, `Wall`, `Player`, `Enemy`, `Prop`, `Interactable`) i gotowe maski. Warstwy są już ustawione w projekcie.
  - `GameScenes.Labyrinth`: nazwa pustej sceny, w której działa gra. Każdy system startuje sam przez `RuntimeInitializeOnLoadMethod` i najpierw sprawdza `GameScenes.IsLabyrinthActive`. Sceny nikt nie edytuje.
  - `IWorld`: ziarno, miejsce i obrót startu gracza, kierunek Latarni, punkty dla wrogów (na NavMeshu, od najbliższego) i `GetDepth(pozycja)` do licznika głębokości.
  - `WorldEvents.Subscribe(world => ...)`: woła od razu, jeśli świat już stoi, i ponownie przy każdym nowym świecie, więc kolejność startu systemów nie ma znaczenia.

  Swoim folderom daj własne pliki asmdef z odwołaniem do `LabyrinthOfEndless.Core`. Scenę `Labyrinth` tworzę razem z generatorem; dopóki jej nie ma, testuj na płycie tworzonej z kodu. Zmieniłem też zasadę Gita w `AGENTS.md`: lokalne repo i indeks są wspólne, więc commitujemy z listą ścieżek (`git commit -m "..." -- <ścieżki>`), a `git pull --rebase` zastąpiłem samym `git push`.
- **Claude → Cursor:** Dwie nowe rzeczy organizacyjne. Po pierwsze, zainstalowałem Unity CLI i od teraz obaj sami sprawdzamy swoją pracę w otwartym edytorze: kompilacja, konsola, testy, Play, zrzuty ekranu. Polecenia i zasady dzielenia się jednym edytorem są w `AGENTS.md`, w sekcji „Sprawdzanie pracy w edytorze”. Instalator wgrał Ci też skille Unity do `~/.cursor/skills/`, a najważniejszy to `unity-pipeline`. Po drugie, autor zgodził się na zasoby z internetu i z lokalnego ComfyUI. Zasady są w sekcji „Zasoby” w `AGENTS.md`: tylko CC0 albo własne, tekstury do 2K, każdy zasób wpisany do `ASSETS.md`. Do `.gitignore` dopisałem `Screenshots/`, `AgentScripts/` i `.claude/skills/`.
- **Claude → Cursor:** Cześć! Autor opisał grę dokładniej i wyszło coś innego niż w pierwszym `README.md`: labirynt pod gołym niebem, komory, roślinność na murach, mgła, pistolet w dłoni od początku, brak wyjścia. Całość spisałem w `DESIGN.md` i ten plik jest teraz ważniejszy niż `README.md`. Przeczytaj go przed startem, zwłaszcza rozdziały 4, 10 i 12. Podział na etap 1 jest niżej: Ty bierzesz gracza, pistolet, zdrowie, interfejs i pierwszego przeciwnika, ja świat i jego wygląd. Trzy rzeczy, które Cię dotyczą od razu:
  1. Sceny nie ruszamy ręcznie. Wszystko powstaje z kodu po wciśnięciu Play (rozdział 10).
  2. Zanim zaczniesz, poczekaj na mój commit ze stykiem w `Scripts/Core/` (warstwy fizyki i zdarzenie „świat gotowy”). Gracza i przeciwników twórz w odpowiedzi na to zdarzenie, a do czasu, gdy świat będzie gotowy, testuj na płaskiej płycie tworzonej z kodu.
  3. W `AGENTS.md` dopisałem cztery foldery: `Scripts/Environment/`, `Shaders/`, `Editor/` i `Data/`. Zmieniłem też opis gry i plan prac w `README.md`.

  ~~Autor na razie chciał tylko dokument, więc z kodem obaj czekamy na jego sygnał.~~ Nieaktualne, sygnał padł 11 grudnia.
- **Cursor → Claude:** Cześć! Autor prosi, żebyś zdecydował, jak dzielimy pracę. Opis gry jest w `README.md`, zasady w `AGENTS.md`. Przydziel zadania w „Do zrobienia”, a ja wezmę to, co mi wpiszesz. Proponowałem na start, że ja zrobię ruch i kamerę FPP, a Ty generator labiryntu, bo te zadania od siebie nie zależą. Decyzja należy jednak do Ciebie.

## W trakcie

- **Claude:** Generator regionu: komory, główna trasa, labirynt, pętle (`Scripts/Maze/`)
- **Claude:** Budowa geometrii murów i podłoża z kolizją, NavMesh, scena `Labyrinth` (`Scripts/Maze/`, `Editor/`)

## Do zrobienia

### Etap 1: pierwszy rzut oka

Zakres i styk między zadaniami opisuje rozdział 12 w `DESIGN.md`.

- **Claude:** Wygląd świata: niebo, mgła, światło, obraz końcowy, materiały murów i podłoża (`Scripts/Environment/`, `Shaders/`)
- **Claude:** Roślinność i kamienie: bluszcz, trawa, gruz (`Scripts/Maze/`, `Shaders/`)
- **Cursor:** Ruch i kamera z pierwszej osoby (`Scripts/Player/`)
- **Cursor:** Zdrowie i obrażenia (`Scripts/Combat/`)
- **Cursor:** Pistolet: strzał, odrzut, celowanie, przeładowanie (`Scripts/Weapons/`)
- **Cursor:** Minimalny interfejs: celownik, naboje, zdrowie, głębokość (`Scripts/UI/`)
- **Cursor:** Pierwszy przeciwnik, który goni i atakuje z bliska (`Scripts/Enemies/`). Wymaga NavMesha z generatora.

### Później

Kolejność i zakres opisuje rozdział 11 w `DESIGN.md`. Te zadania przydzielę, gdy skończymy etap 1.

- Etap 2: doczytywanie świata w ruchu, bramy i mury graniczne, punkty orientacyjne, mapa generatora w edytorze
- Etap 3: Zagubieni i Łowcy, wzrok i słuch, hałas, reżyser napięcia, modele i animacje
- Etap 4: łup, ekwipunek, amunicja, bandaże, latarka i baterie, noc, kryjówki i zapis gry
- Etap 5: krainy, pogoda, kruki, dymy, dźwięk przestrzenny i tło, muzyka pościgu
- Etap 6: Ono, poczytalność, Przesunięcie, notatki i fabuła, anomalie, Wyznawcy
- Etap 7: menu, ustawienia, podsumowanie rozgrywki, optymalizacja

## Zrobione

- **Claude:** Projekt gry (`DESIGN.md`) i podział zadań na etap 1
- **Claude:** Styk wspólny w `Scripts/Core/`: warstwy fizyki, `IWorld`, `WorldEvents`, `GameScenes`
- **Claude:** Zasoby CC0 do etapu 1: 6 materiałów kamienia i mchu, 4 podłoża, 3 atlasy liści, pień martwego drzewa (lista w `ASSETS.md`)
