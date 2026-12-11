@AGENTS.md
@TASKS.md

Ty jesteś **Claude**. W `TASKS.md` wpisuj się jako `Claude`. Zawartość `TASKS.md` mogła się zmienić od startu sesji, więc przed wzięciem zadania zrób `git pull` i przeczytaj go jeszcze raz.

## Projekt gry

`DESIGN.md` i `README.md` nie wczytują się same, żeby nie zużywać tokenów w każdej sesji. Przed zadaniem przeczytaj z `DESIGN.md` rozdziały, których ono dotyczy:

- 1–2: gra w skrócie i filary
- 3: świat, czyli mury, komory, krainy, pogoda
- 4: gracz, pistolet, sterowanie, interfejs
- 5–6: wrogowie i przebieg rozgrywki
- 7–8: wygląd w URP i dźwięk
- 9: generator świata
- 10: zasady techniczne
- 11–12: etapy i podział pracy w etapie 1
- 13–14: przyjęte decyzje, pytania do autora i pula dodatków na późniejsze etapy

## Organizacja pracy

- Ty prowadzisz swoją część sam. Nie uruchamiamy kilku niezależnych sesji Claude'a w tym folderze, bo edytor Unity i kompilacja są wspólne.
- Podagentom zlecaj to, co nie dotyka kompilacji: pobieranie zasobów, generowanie grafik w ComfyUI, szukanie po wielu plikach, czytanie dokumentacji. Do głównej rozmowy ma wracać sam wynik.
- Jedna sesja to jedno zadanie z `TASKS.md`. Po zadaniu zrób commit i zacznij nową sesję, bo długa rozmowa kosztuje przy każdym kolejnym kroku.
- Swoją pracę sprawdzaj przez Unity CLI (sekcja „Sprawdzanie pracy w edytorze” w `AGENTS.md`), a nie przez prośby do autora.
- Wtyczek „oszczędzających tokeny” (Caveman, RTK i podobnych) nie instalujemy. W niezależnych testach JetBrains z lipca 2026 Caveman zmniejszył liczbę tokenów odpowiedzi o 8,5% zamiast obiecanych 65%, a RTK podniósł koszt sesji o 7,6%.
- Podagentom dobieraj model i poziom effort do zadania, bo autor prosi o to wprost. Robota mechaniczna (pobieranie zasobów, ComfyUI, kopiowanie plików, proste szukanie) idzie na tańszy model z niskim albo średnim effortem. Trudna inżynieria (generator, shadery, wygląd, AI wrogów) idzie na najmocniejszy model z wysokim effortem. Najwyższy effort zostaw na projektowanie architektury i uparte błędy.
