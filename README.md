# Labyrinth of Endless

> Nie ma wyjścia. Jest tylko kolejny korytarz.

Mroczny survival horror z perspektywy pierwszej osoby o labiryncie pod gołym niebem, który nie ma końca ani wyjścia.

Szczegółowy projekt gry jest w [DESIGN.md](DESIGN.md).

## O grze

Budzisz się na mokrym kamieniu z pistoletem w dłoni. Nie pamiętasz, jak się tu znalazłeś. Po obu stronach stoją mury wysokie jak kamienice, obrośnięte bluszczem, a nad nimi widać wąski pas nieba. Przed tobą ciągnie się korytarz, a za tobą stoi ściana, której przed chwilą jeszcze nie było.

Labirynt nie ma końca. Korytarze przebudowują się, kiedy nikt na nie nie patrzy, a brama, przez którą przed chwilą przeszedłeś, może już prowadzić gdzie indziej. Nie jesteś tu sam. Między murami żyją inni uwięzieni ludzie: jedni dawno postradali zmysły, inni zbili się w bandy, które polują na nowo przybyłych. Nikomu nie można ufać.

A gdzieś w głębi labiryntu jest coś, co nie jest człowiekiem. Zwykle słychać to wcześniej, niż widać.

Daleko na horyzoncie stoi słup bladego światła. Wszyscy idą w jego stronę, bo wierzą, że tam jest wyjście. Nikt jeszcze nie doszedł. Masz jeden cel: przetrwać i zajść dalej niż ci, których kości mijasz po drodze.

## Klimat

- Otwarte niebo nad głową i mury, których nie da się przejść: zarośnięte korytarze, komory z martwymi drzewami, zalane dziedzińce i opuszczone obozowiska po tych, którym się nie udało.
- Mgła, deszcz i zmierzch zmieniają to samo miejsce nie do poznania.
- Latarka jest twoim najlepszym przyjacielem, dopóki nie skończą się baterie.
- Strach budzi przede wszystkim dźwięk: kroki za murem, szepty, kruki, które nagle milkną.
- Nigdy nie masz pewności, czy postać w oddali to człowiek.
- Mniej tanich jump scare'ów, więcej narastającego niepokoju.

## Rozgrywka

### Nieskończony labirynt

Labirynt jest generowany proceduralnie i rozbudowuje się wokół gracza bez końca. Każda rozgrywka wygląda inaczej. Korytarze prowadzą do komór: dziedzińców, ogrodów, rumowisk, cystern i obozowisk. Im dalej zajdziesz, tym robi się groźniej, wrogów jest więcej, a miejsca stają się coraz dziwniejsze: komory, które nie powinny istnieć, i korytarze zapętlone same w siebie.

### Walka z ludźmi

Walka jest ciężka i zawsze ryzykowna. Czasem lepiej się przekraść albo ominąć wroga, niż wdawać się w bójkę.

- **Zagubieni** to samotni, obłąkani więźniowie labiryntu. Są nieprzewidywalni i atakują z zaskoczenia.
- **Łowcy** to zorganizowane bandy, które zastawiają pułapki i polują na nowo przybyłych dla ich ekwipunku.
- **Wyznawcy** to sekta przekonana, że labirynt jest żywy i domaga się ofiar.
- **Ono** jest czymś nieludzkim. Z tym się nie walczy, przed tym można się tylko schować albo uciec.

### Broń

Zaczynasz z pistoletem i garścią naboi. Resztę zdobywa się w labiryncie: znajduje się ją, odbiera pokonanym albo składa z tego, co wpadnie w ręce.

- **Improwizowana:** metalowa rurka, cegła, deska z gwoździami.
- **Biała:** nóż, siekiera, maczeta.
- **Palna:** rewolwer, obrzyn. Jest rzadka, a amunicji jest jeszcze mniej.
- **Przydatne drobiazgi:** flary, które oświetlają drogę i odstraszają, oraz koktajle Mołotowa.

### Przetrwanie

- Ograniczony ekwipunek: nie da się zabrać wszystkiego.
- Baterie do latarki, bandaże i jedzenie trzeba zdobywać na bieżąco.
- **Poczytalność:** im dłużej przebywasz w ciemności, tym mniej możesz ufać własnym oczom i uszom.
- Notatki zostawione przez wcześniejszych więźniów stopniowo odsłaniają, czym naprawdę jest labirynt.

## Plan prac

Etapy są opisane w rozdziale 11 pliku [DESIGN.md](DESIGN.md).

- [x] Projekt gry i podział zadań

**Etap 1: pierwszy rzut oka**

- [x] Generator regionu: komory, główna trasa, labirynt, pętle
- [x] Geometria murów i podłoża z kolizją, NavMesh
- [ ] Wygląd świata: niebo, mgła, światło, materiały
- [ ] Roślinność i kamienie
- [x] Ruch i kamera z pierwszej osoby
- [x] Zdrowie i obrażenia
- [x] Pistolet
- [x] Błysk, dym, łuski, ślady trafień i krew
- [x] Minimalny interfejs
- [x] Pierwszy przeciwnik

**Później**

- [x] Ostatni etap — nauka bez tłumaczenia: podpowiedzi przy pierwszym użyciu, strona „Sterowanie”, ustawienia obrazu (pakiet AH)
- [x] Etap 2: doczytywanie świata w ruchu, bramy, punkty orientacyjne
- [x] Modele na dziedziniec — posąg i kamienna cembrowina studni (pakiet H)
- [x] Etap 3: Zagubieni i Łowcy, wzrok i słuch, reżyser napięcia
- [x] Pakiet Z — E zatrzaskuje kratę, przytrzymanie od swojej strony ją podnosi. Łowcy potrzebują 20 s. Wybitą podporę zastępuje trwały zawał.
- [x] Pakiet O — po cztery znoszone stroje Zagubionych i Łowców, zabrudzone twarze, opaska, worek i szal. Łowcy w parze mają różne stroje i wełniane kaptury. Po powrocie do miejsca spotkania przeciwnik zachowuje wygląd.
- [x] Etap 4 — łup i zasoby. E podnosi przedmiot, przytrzymanie H przez 2 s zużywa bandaż, F przełącza latarkę. Woda w cysternie spowalnia ruch.
- [x] Etap 4 — szkicownik pod M, do ośmiu kartek odwiedzonych korytarzy i komór, przeglądanie strzałkami, zapis w kryjówce
- [x] Etap 4 — kryjówki i zapis gry: drzwi z ryglem, odpoczynek z zapisem w zaryglowanej kryjówce, „Kontynuuj” w menu głównym
- [x] Etap 4 — krwawienie i trop: rana po ciosie albo kuli zostawia krople krwi, które z czasem wysychają, a w deszczu szybciej. Bandaż tamuje krew, głęboka woda urywa trop, a Łowcy, którzy zgubili gracza, idą po kroplach.
- [x] Etap 5 — pogoda: deszcz, który nie pada pod dachem, burza z błyskawicami i grzmotem spóźnionym o odległość, dymy z ognisk i dalekich pożarów, mokry kamień i kałuże
- [x] Etap 6 — Model Onego w mokrej tkaninie z trzema poziomami szczegółowości
- [x] Etap 6 — Ono: przychodzi nocą po zapowiedzi (milkną ptaki, gęstnieje mgła, przygasają ognie), rusza się tylko wtedy, gdy nikt na nie nie patrzy; ratują woda, wysoka trawa i zaryglowana kryjówka
- [x] Etap 6 — Wyznawcy: nocne procesje w czerwonych kapturach z pochodniami, rytuały w komorach; kto wejdzie w ich światło, budzi się dalej bez światła latarki i bez połowy naboi
- [x] Etap 5 — modele Martwego Lasu. Dąb i jesion mają po dwa warianty i trzy poziomy szczegółowości.
- [x] Etap 5 — Dzielnica Łowców od 1,5 km. Rusztowania, kładki, sztandary, czatownie i obozy z dzwonkami.
- [ ] Etap 5: krainy
- [x] Modele do winiet — leżący szkielet i siedzące szczątki w strzępach tkaniny
- [x] Etap 5: dźwięk przestrzenny krain i zdarzeń, tło oraz muzyka pościgu
- [x] Dźwięki nowych krain, kładek i klatek oraz kroki postaci zdalnych (gpt1)
- [ ] [Pomiar miksu siedmiu krain w Play](docs/audio-pomiar.md)
- [x] Pakiet AI — [wyrównanie głośności i pomiary](docs/audio-pomiar.md), dźwięki bohatera i menu, wyciszanie tła w pościgu
- [x] Pakiet AK — klatki Łowców przy ogniskach: kłódka wyrywana przytrzymaniem E (hałas wabi Łowców), a uwolniony więzień pomaga i raz odciąga Łowców, ucieka albo okrada gracza; stan klatek trafia do zapisu
- [ ] Etap 6: Ono, poczytalność, Przesunięcie, notatki i fabuła
- [x] Etap 6 — 46 ilustrowanych kartek w dzienniku, w tym po cztery z Dzielnicy Łowców, Popieliska, Bladych Murów i Głębi.
- [x] Etap 7 — menu główne z losowym lub wpisanym ziarnem, kontynuacją zapisu i ustawieniami. W następnej próbie na głębokości osiągniętej przez poprzednika można znaleźć jego ciało, zapasy i kartkę. Klawisz E przeszukuje ciało.
- [x] Etap 7 — Esc otwiera pauzę z ustawieniami myszy, głośności i pola widzenia. Po śmierci można sprawdzić wynik i rozpocząć nową próbę.
- [x] Etap 7 — labirynt dnia ze wspólnym ziarnem UTC i rekordem głębokości oraz tryb spaceru bez wrogów i bez zmian zapisu lub dziennika.
- [x] Etap 7 — [wieczorna próba całej gry](docs/proba-gry-2026-12-12-wieczor.md) z pomiarem marszu przez dwa regiony.
- [x] Etap 7 — [trzecia próba całej gry, 13 grudnia](docs/proba-gry-2026-12-13.md). Klatki, kładki, Wyznawcy, dźwięk, noc i marsz przez dwa regiony.
- [x] Etap 7 — [czwarta próba, 13 grudnia](docs/proba-gry-2026-12-13.md). Głębokie krainy, limit przeciwników i walka przy kładce.
- [x] Ikona aplikacji Standalone i logo Latarni na ekranie powitalnym.
- [ ] Etap 7 — optymalizacja

## Technologia

- Unity 6.3 LTS (`6000.3.10f1`)
- Universal Render Pipeline (URP)
- Input System
- AI Navigation (NavMesh) dla przeciwników
- C#

## Uruchomienie projektu

Repozytorium trzyma grafiki, modele i dźwięki w Git LFS, więc przed sklonowaniem zainstaluj [Git LFS](https://git-lfs.com/):

```bash
git lfs install
git clone https://github.com/CpMiko2005pl/LabyrinthOfendless.git
```

Następnie w Unity Hub wybierz **Add → Add project from disk**, wskaż sklonowany folder i otwórz go w Unity `6000.3.10f1`.

## Status

Etap 2 jest gotowy: labirynt nie ma końca. Świat to siatka regionów po 384 m z jednego ziarna, połączonych bramami w wysokich murach granicznych, i doczytuje się wokół gracza w wątku roboczym, a to, co zostało daleko w tyle, wraca do puli. Nad murami widać wieże i wielkie martwe drzewa, inne w każdym regionie, a Latarnia zawsze stoi w tym samym kierunku. Mapę kilku regionów rysuje okno `Tools/Labyrinth/Region Map`, a przemarsz z pomiarem puszcza `Tools/Labyrinth/March Test`. Z etapu 1 działają gracz z pistoletem, pierwszy przeciwnik, dźwięk i minimalny interfejs. Łowcy polują w parach i biją się z Zagubionymi. Zagubieni pojawiają się poza polem widzenia, a reżyser przeplata okresy wzmożonej presji z chwilami oddechu. Łup doczytuje się wraz ze światem i znika po zebraniu.
