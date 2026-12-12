# Głębia: niemożliwa geometria — trzy mechanizmy

Dokument projektowy (bez kodu). Kraina Głębia (od 6 km, DESIGN 3.5) ma mieć
„niemożliwą geometrię”. Niżej trzy konkretne mechanizmy dopasowane do tego,
jak gra już działa: świat jest strumieniowany regionami 384 × 384 m
(8 × 8 fragmentów), każdy region ma wersję wchodzącą do ziarna
(Przesunięcie, pakiet AD), bramy między regionami nie zmieniają się między
wersjami, pozycje w świecie są korygowane zdarzeniem
`WorldEvents.OriginShifted` przy przesunięciu początku układu, anomalie
(pakiet AL) już budują komory bliźniacze, nietknięte i odwrócone poza trasą,
a szkicownik po Przesunięciu celowo kłamie. Każdy mechanizm opisuję tak samo:
jak działa dla gracza, jak go zbudować na istniejących systemach, koszt,
ryzyka dla nawigacji i zapisu oraz werdykt. Na końcu rekomendacja kolejności.

Wspólna zasada dla wszystkich trzech: niemożliwość ma być lokalna i rzadka
(jedno miejsce na region, nigdy w regionie startowym ani przy kryjówce
zapisu), a szkicownik nigdy nie pokazuje prawdy — to nie błąd, tylko część
horroru, spójna z tym, że po Przesunięciu stare kartki zostają.

## 1. Korytarz, który wraca do własnego początku

### Dla gracza

Idziesz prostym korytarzem. Po ok. 60–80 m korytarz kończy się ślepą ścianą
albo zakrętem, który wyprowadza cię z powrotem na początek tego samego
odcinka — mijasz własny znak kredą z drugiej strony. Szkicownik rysuje
jednak prostą linię: na kartce poszedłeś prosto i jesteś daleko od startu
odcinka, w świecie jesteś w kółku. Ściany po drodze są identyczne, więc nie
ma momentu, w którym widać „szew”.

### Budowa na istniejących systemach

- Generator regionu (ziarno regionu + wersja) oznacza jeden prosty odcinek
  korytarza jako „pętlę”: odcinek buduje się dwa razy, w dwóch równoległych
  kopiach oddalonych o stały wektor przesunięcia w obrębie regionu
  (np. 96 m w bok, poza widocznym fragmentem pod drugim murem). Obie kopie
  mają identyczne fragmenty, rekwizyty i znaki — to ta sama funkcja budowy
  wywołana z tym samym ziarnem lokalnym, więc identyczność jest z konstrukcji,
  nie z ręcznego kopiowania.
- Na końcu pierwszej kopii stoi niewidzialny próg (trigger w warstwie świata).
  Po jego przekroczeniu system — w jednej klatce, gdy gracz patrzy wzdłuż
  korytarza — przesuwa gracza o dokładnie ten sam wektor do drugiej kopii
  i obraca go o 180°. To jest ten sam rodzaj korekty pozycji, który wszyscy
  właściciele systemów już obsługują przy przesunięciu początku układu
  (`WorldEvents.OriginShifted` niesie `offset`; tu offset jest lokalny
  i dotyczy tylko gracza). Ponieważ korytarz jest prosty, symetryczny
  i identyczny w obie strony, skok jest niewidoczny.
- Wrogowie przez próg nie przechodzą: ich punkty nawigacyjne kończą się
  przed progiem (patrz ryzyka), więc pościg „gubi” gracza na szwie —
  to zamierzony efekt ucieczki, nie błąd.
- Szkicownik: odcinek zapisuje się normalnie jako prosty (kartka powstaje
  z ruchu gracza w jego własnym układzie, a skok o wektor pętli nie jest
  ruchem na kartce). Kłamstwo szkicownika jest tu darmowe.

### Koszt

Średni. Jeden odcinek budowany podwójnie (kilka fragmentów więcej na region,
tylko w Głębi), jeden trigger i jedna korekta pozycji gracza. Bez nowych
systemów zapisu ani nawigacji globalnej. Szacunkowo 2–3 dni z testami.

### Ryzyka: nawigacja i zapis

- Nawigacja: NavMesh drugiej kopii musi istnieć osobno (jest, bo fragmenty
  budują własny NavMesh), ale żaden wróg nie może dostać celu za progiem;
  najprościej: graf regionu dla wrogów traktuje próg jak ślepą ścianę.
  Ryzyko, że wróg podążający za graczem „przeskoczy” wizualnie, znika,
  bo wrogowie progu nie przekraczają.
- Zapis: zapisuje się region i pozycję, więc gracz zapisany w drugiej kopii
  po wczytaniu stoi w drugiej kopii — spójne, bo obie kopie istnieją cały
  czas, póki region jest wygenerowany. Jedyna pułapka: Przesunięcie nie może
  przebudować regionu z pętlą, gdy gracz jest w środku (i tak nie przebudowuje
  regionu gracza).
- Krawędź regionu: pętla musi leżeć w całości w jednym regionie, inaczej
  wektor skoku przecina bramę i łamie zasadę niezmienności bram.

## 2. Komora większa w środku niż z zewnątrz

### Dla gracza

Do małej izby (np. 6 × 6 m w siatce murów) wchodzisz wąskim otworem,
a w środku jest hala 20 × 14 m z własnymi filarami i odłamkami. Z zewnątrz
sąsiednie korytarze biegną tam, gdzie „powinna” być hala. Wyjście jest jedno
i prowadzi z powrotem do tej samej małej izby. Szkicownik rysuje tylko małą
izbę; hali na kartce nie ma.

### Budowa na istniejących systemach

- Hala nie powstaje w siatce regionu. Buduje się ją jako osobny, dodatkowy
  fragment w zarezerwowanym miejscu poza światem — najprościej w pionie,
  ok. 300 m pod regionem (świat nie ma piwnic, więc kolizji z niczym nie ma),
  przy generowaniu regionu, który ma taką komorę (ziarno decyduje, ok. 15%
  regionów Głębi).
- Wejście i hala łączą się progiem jak w mechanizmie 1: przekroczenie otworu
  w izbie przesuwa gracza w dół do identycznego otworu hali, powrót działa
  odwrotnie. Otwór i 1 m korytarza po obu stronach muszą być identyczne.
- Anomalie (AL) są tu najbliższym krewnym: komora anomalii już powstaje poza
  trasą i znika po Przesunięciu. Różnica: hala Głębi jest trwała w obrębie
  wersji regionu i większa od swojego „pojemnika”.
- Oświetlenie i mgła: hala dziedziczy atmosferę regionu (te same globalne
  wartości shadera), więc przejście nie zmienia światła.

### Koszt

Duży. Osobny fragment: budowa, NavMesh, rekwizyty, doczytywanie i czyszczenie
razem z regionem, własny identyfikator miejsca dla łupu i znaków kredy
(`WorldLayout.VersionedId` liczony od regionu i indeksu hali, nie od pozycji).
Szacunkowo 4–6 dni z testami, najwięcej ze wszystkich trzech.

### Ryzyka: nawigacja i zapis

- Nawigacja: wrogowie nie mogą wejść do hali (brak połączenia NavMesh
  z regionem; hala ma własną wyspę NavMesh tylko dla efektu, albo wcale).
  Polujący wróg pod otworem „czeka” — trzeba zdecydować, czy to zaleta
  (kryjówka bez drzwi, OP), i ewentualnie zablokować halę jako schronienie,
  np. hala jest miejscem anomalii z własnym zagrożeniem.
- Zapis: najsłabszy punkt. Zapis przechowuje pozycję w świecie; pozycja
  300 m pod regionem po wczytaniu musi odtworzyć halę przed postawieniem
  gracza, inaczej gracz spadnie w pustkę. Trzeba wersji w zapisie:
  „region, hala nr k” zamiast surowej pozycji, albo zapisu pozycji względem
  kotwicy hali. To dotyka `Scripts/Save/`, więc wymaga uzgodnienia
  z właścicielem zapisu i podbicia wersji formatu.
- Przesunięcie początku układu: hala jedzie razem z regionem przez to samo
  `OriginShifted`, o ile buduje się ją jako dziecko regionu, nie jako
  niezależny obiekt w stałej pozycji.

## 3. Brama, która otwiera się na inną wersję tego samego regionu

### Dla gracza

Przechodzisz bramę w murze granicznym i trafiasz do regionu, który już znasz
— ten sam zarys bram i wielkich murów — ale urządzonego inaczej: inne komory,
inne odłamki, monolit stoi gdzie indziej, a żyły ścian układają się w inny
wzór. Szkicownik pokazuje starą kartkę tego regionu. Powrót tą samą bramą
nie gwarantuje powrotu do wersji, z której przyszedłeś.

### Budowa na istniejących systemach

- To wprost istniejące Przesunięcie, tylko wywołane bramą zamiast zegarem:
  każdy region ma już numer wersji wchodzący do ziarna, a ziarna wspólnych
  krawędzi (bram) są między wersjami niezmienne, więc przejścia się zgadzają.
  Dziś wersję podbija tylko harmonogram Przesunięcia dla regionów odległych
  od gracza. Tu: brama w Głębi (oznaczona z ziarna, np. co trzecia brama
  regionu Głębi) przy przejściu podbija wersję regionu docelowego o 1
  przed jego wygenerowaniem.
- Region docelowy buduje się normalnie z nowym ziarnem wersji; gracz wchodzi
  przez tę samą bramę, bo bramy są niezmienne między wersjami. Nie potrzeba
  teleportu ani drugiej kopii czegokolwiek.
- Szkicownik zachowuje się dokładnie tak, jak po Przesunięciu: stare kartki
  zostają i kłamią. Łup, znaki kredy i miejsca z `VersionedId` w nowej wersji
  liczą się od nowej wersji — spójnie z podpięciami Przesunięcia, które już
  istnieją (kreda znika z przebudowanych regionów, handlarze i notatki mają
  identyfikatory z wersją).

### Koszt

Mały. Podbicie wersji na bramie to zmiana w jednym miejscu wyboru wersji
regionu plus oznaczenie bram z ziarna. Determinizm, spójność bram i zapis
wersji są już przetestowane w pakiecie AD. Szacunkowo 1 dzień z testami.

### Ryzyka: nawigacja i zapis

- Nawigacja: brak nowych ryzyk — region buduje własny NavMesh jak zawsze,
  a bramy są te same. Wrogowie nie przechodzą między wersjami, bo wersja
  zmienia się tylko, gdy region docelowy nie jest wczytany z graczem w środku.
- Zapis: liczniki wersji regionów już idą do zapisu (wersja formatu z pakietu
  AD). Trzeba tylko dopilnować, by podbicie z bramy szło tą samą ścieżką
  co podbicie z harmonogramu, inaczej zapis i świat się rozejdą.
- Rozgrywka: gracz może „farmić” wersje, przechodząc bramą w tę i z powrotem.
  Leczenie: brama podbija wersję tylko raz na próbę dla danej pary regionów
  (zapisywany znacznik, jak „Bramy pamiętają” z pakietu AJ).

## Rekomendacja: kolejność budowy

1. **Najpierw mechanizm 3 (inna wersja regionu za bramą).** Jest prawie
   darmowy, bo stoi na gotowym i przetestowanym Przesunięciu, nie dotyka
   zapisu ani nawigacji i od razu daje Głębi jej znak: miejsca się powtarzają,
   ale nie są te same. Daje też integratorowi czas na zmianę shadera żył.
2. **Potem mechanizm 1 (korytarz wracający do początku).** Średni koszt,
   najsilniejszy efekt „na piechotę” i naturalne rozszerzenie progu, który
   i tak trzeba zbudować dla mechanizmu 2. Wymaga decyzji o wrogach przy
   progu, ale nie dotyka zapisu.
3. **Na końcu mechanizm 2 (większa komora).** Najdroższy i jedyny, który
   zmienia format zapisu. Warto go robić dopiero, gdy progi z mechanizmu 1
   działają, a właściciel zapisu uzgodni zapis pozycji względem kotwicy.
