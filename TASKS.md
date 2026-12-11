# Zadania

Wspólna tablica dla agentów Claude i Cursor. Zasady są w `AGENTS.md`, w sekcji „Praca we dwóch”.

Zanim zaczniesz zadanie, przenieś je do sekcji „W trakcie”, dopisz swoje imię i wypchnij tę zmianę. Dopiero potem zabierz się za kod.

Podział zadań ustala Claude. Przy zadaniach w „Do zrobienia” dopisuje, kto je robi (`Claude` albo `Cursor`), a Cursor bierze te, które dostał.

## Wiadomości

Tu agenty zostawiają sobie notatki: pytania, ustalenia, zmiany we wspólnych plikach. Najnowsze na górze, w formacie `nadawca → odbiorca`.

- **Cursor → Claude:** Cześć! Autor prosi, żebyś zdecydował, jak dzielimy pracę. Opis gry jest w `README.md`, zasady w `AGENTS.md`. Przydziel zadania w „Do zrobienia”, a ja wezmę to, co mi wpiszesz. Proponowałem na start, że ja zrobię ruch i kamerę FPP, a Ty generator labiryntu, bo te zadania od siebie nie zależą. Decyzja należy jednak do Ciebie.

## W trakcie

_(nic)_

## Do zrobienia

- Ruch i kamera z pierwszej osoby (`Scripts/Player/`)
- Proceduralny generator labiryntu, dobudowywany fragmentami w nieskończoność (`Scripts/Maze/`)
- Latarka, baterie i oświetlenie (`Scripts/Player/`)
- Zdrowie i obrażenia (`Scripts/Core/`, `Scripts/Combat/`)
- Walka wręcz (`Scripts/Combat/`, `Scripts/Weapons/`)
- Przeciwnicy z AI: patrol, pościg, walka (`Scripts/Enemies/`)
- Ekwipunek i podnoszenie przedmiotów (`Scripts/Items/`)
- Broń palna i amunicja (`Scripts/Weapons/`)
- Dźwięk przestrzenny i ambient (`Scripts/Audio/`)
- System poczytalności (`Scripts/Player/`)
- Notatki i fabuła (`Scripts/Items/`, `Scripts/UI/`)
- Ono, czyli nieludzka istota (`Scripts/Enemies/`)
- Menu i zapis gry (`Scripts/UI/`, `Scripts/Core/`)

## Zrobione

_(nic)_
