# Labyrinth of Endless

> Nie ma wyjścia. Jest tylko kolejny korytarz.

Mroczny survival horror z perspektywy pierwszej osoby o ucieczce z labiryntu, który nie ma końca.

## O grze

Budzisz się na zimnej, betonowej posadzce w świetle migoczącej jarzeniówki. Nie pamiętasz, jak się tu znalazłeś. Przed tobą ciągnie się korytarz, a za tobą stoi ściana, której przed chwilą jeszcze nie było.

Labirynt nie ma końca. Korytarze przebudowują się, kiedy nikt na nie nie patrzy, a drzwi, przez które przed chwilą przeszedłeś, mogą już prowadzić gdzie indziej. Nie jesteś tu sam. W ciemności żyją inni uwięzieni ludzie: jedni dawno postradali zmysły, inni zbili się w bandy, które polują na nowo przybyłych. Nikomu nie można ufać.

A gdzieś w głębi labiryntu jest coś, co nie jest człowiekiem. Zwykle słychać to wcześniej, niż widać.

Masz jeden cel: przetrwać i znaleźć wyjście, o ile ono w ogóle istnieje.

## Klimat

- Ciasne, ciemne korytarze, zalane piwnice i opuszczone obozowiska po tych, którym się nie udało.
- Latarka jest twoim najlepszym przyjacielem, dopóki nie skończą się baterie.
- Strach budzi przede wszystkim dźwięk: kroki za ścianą, szepty, brzęczenie świetlówek, które nagle cichnie.
- Nigdy nie masz pewności, czy postać w oddali to człowiek.
- Mniej tanich jump scare'ów, więcej narastającego niepokoju.

## Rozgrywka

### Nieskończony labirynt

Labirynt jest generowany proceduralnie i rozbudowuje się wokół gracza bez końca. Każda rozgrywka wygląda inaczej. Im dalej zajdziesz, tym robi się ciemniej, wrogów jest więcej, a miejsca stają się coraz dziwniejsze: pokoje, które nie powinny istnieć, i korytarze zapętlone same w siebie.

### Walka z ludźmi

Walka jest ciężka i zawsze ryzykowna. Czasem lepiej się przekraść albo ominąć wroga, niż wdawać się w bójkę.

- **Zagubieni** to samotni, obłąkani więźniowie labiryntu. Są nieprzewidywalni i atakują z zaskoczenia.
- **Łowcy** to zorganizowane bandy, które zastawiają pułapki i polują na nowo przybyłych dla ich ekwipunku.
- **Wyznawcy** to sekta przekonana, że labirynt jest żywy i domaga się ofiar.
- **Ono** jest czymś nieludzkim. Z tym się nie walczy, przed tym można się tylko schować albo uciec.

### Broń

Broń zdobywa się w labiryncie: znajduje się ją, odbiera pokonanym albo składa z tego, co wpadnie w ręce.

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

- [ ] Ruch i kamera z pierwszej osoby
- [ ] Proceduralny generator labiryntu, dobudowywany fragmentami w nieskończoność
- [ ] Latarka, baterie i oświetlenie
- [ ] Walka wręcz
- [ ] Przeciwnicy z AI: patrol, pościg, walka
- [ ] Ekwipunek i podnoszenie przedmiotów
- [ ] Broń palna i amunicja
- [ ] Dźwięk przestrzenny i ambient
- [ ] System poczytalności
- [ ] Notatki i fabuła
- [ ] Ono
- [ ] Menu i zapis gry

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

Projekt jest na bardzo wczesnym etapie. Na razie powstaje fundament.
