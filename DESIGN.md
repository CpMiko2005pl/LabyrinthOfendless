# Labyrinth of Endless: projekt gry

Ten plik opisuje, czym gra ma być i jak ją budujemy. `README.md` jest krótką wizytówką repozytorium, a tutaj są szczegóły. Jeśli oba pliki mówią co innego, obowiązuje ten.

Wersja 1 z 11 grudnia 2026. Powstała, zanim napisaliśmy pierwszą linijkę kodu gry, więc wszystkie liczby są wartościami startowymi do strojenia.

## 1. Gra w skrócie

Budzisz się na mokrym kamieniu z pistoletem w dłoni. Po obu stronach stoją mury wysokie jak kamienice, obrośnięte bluszczem, a nad nimi widać pas nieba. Labirynt nie ma końca ani wyjścia. Żyją w nim ludzie, którzy chcą cię zabić, więc uciekasz i idziesz dalej. Jedyną miarą sukcesu jest to, jak daleko zaszedłeś.

- **Gatunek:** survival horror z perspektywy pierwszej osoby, jedno życie na rozgrywkę.
- **Platforma:** PC z Windows, mysz i klawiatura.
- **Świat:** generowany z ziarna (seeda), nieskończony we wszystkich kierunkach, za każdym razem inny.
- **Jedna rozgrywka:** od kilku minut do kilku godzin, z zapisem tylko w wyznaczonych miejscach.

## 2. Filary

Każdy pomysł sprawdzamy pod kątem tych pięciu zasad. Jeśli żadnej nie wspiera, odpada.

1. **Zawsze naprzód.** Stanie w miejscu zabija: łupy za plecami są wyzbierane, łowcy idą po śladach, a labirynt zamyka drogę powrotu.
2. **Niebo nad głową, mur dookoła.** Jesteś na świeżym powietrzu, a mimo to w klatce. Świat ma być jednocześnie piękny i groźny.
3. **Każdy nabój się liczy.** Masz pistolet od pierwszej sekundy, ale naboi jest mało, a każdy strzał słychać w całej okolicy.
4. **Ludzie są gorsi niż mury.** Wrogowie to ludzie z czytelnymi zwyczajami. Można ich podejść, ominąć, zwabić albo napuścić na siebie nawzajem.
5. **Nieskończony, ale nie byle jaki.** Generator ma tworzyć miejsca z charakterem, które da się zapamiętać i opowiedzieć, a nie szum.

## 3. Świat

### 3.1 Mury i korytarze

Labirynt stoi pod gołym niebem. Mury są ze starych, spękanych bloków kamienia. Mają zwykle 7–12 m wysokości i 2 m grubości, więc nie da się ich przeskoczyć ani przebić. Korytarze nie są jednakowe, bo każdy rodzaj inaczej wpływa na walkę i ucieczkę:

| Rodzaj | Jak wygląda | Co zmienia w grze |
|---|---|---|
| Zwykły korytarz | 4 m szerokości, zakręty, rozwidlenia | podstawowa przestrzeń gry |
| Aleja | 8–12 m, pośrodku rząd kolumn albo drzew | dalekie linie strzału i osłony |
| Szczelina | pęknięcie w murze szerokie na 1–1,5 m | przeciskasz się powoli, bez biegu; wrogowie idą gęsiego, a Ono się nie mieści |
| Zawał | gruz po zwalonym murze | wspinasz się po rumowisku, zyskujesz skrót i widok ponad mury |
| Zalany korytarz | woda po kostki albo po kolana | spowalnia, a każdy krok słychać z daleka |
| Zielony tunel | pnącza splecione nad głową | półmrok w środku dnia, dobre miejsce na zasadzkę |
| Kładka | drewniane pomosty na koronie murów | wróg może stać nad tobą; później wejdzie tam też gracz |

### 3.2 Komory

Komory to większe, otwarte przestrzenie między korytarzami. Mają od kilkunastu do ponad stu metrów. To w nich widać najwięcej nieba, tam się odpoczywa, walczy i znajduje najlepszy łup. Każda komora ma od jednego do czterech wejść.

| Komora | Co w niej jest | Do czego służy w grze |
|---|---|---|
| Dziedziniec | plac z martwym drzewem, studnią albo posągiem | oddech po korytarzach; często łup i zasadzka |
| Ogród | wysoka trawa, kwiaty, świetliki | w trawie można się ukryć, wrogowie też to potrafią |
| Obozowisko | namioty, ognisko, skrzynie | zamieszkane przez łowców albo porzucone, z łupem i notatkami |
| Kaplica | krąg świec, kukły, ołtarz z kamieni | teren wyznawców |
| Cysterna | staw, trzciny, mgła nad wodą | woda spowalnia i hałasuje |
| Rumowisko | pole gruzu po zawalonych murach | osłony do strzelaniny i dużo dróg ucieczki |
| Kolumnada | las filarów | zrywanie linii wzroku w pościgu |
| Jama | zagłębienie z rampami | kto stoi na górze, ma przewagę |
| Cmentarzysko | kości i znaki po tych, którym się nie udało | notatki i resztki ekwipunku; ulubione miejsce Zagubionych |
| Wieża | kikut wieży ze schodami | z góry widać układ okolicy, ogniska i dymy |
| Kryjówka | mała izba z drzwiami, które da się zaryglować | odpoczynek i zapis gry |
| Brama | przejście w murze granicznym | zatrzaskuje się za tobą; dalej jest nowa kraina i większe zagrożenie |
| Anomalia | miejsce, które nie powinno istnieć (tylko głęboko) | na przykład komora identyczna jak ta, w której się obudziłeś |

### 3.3 Co leży w labiryncie

- **Roślinność:** bluszcz i pnącza na murach, mech w cieniu, trawa i paprocie u podstawy murów, korzenie rozsadzające bloki, martwe i żywe drzewa w komorach, zwisające liany, grzyby (głęboko w labiryncie świecące).
- **Kamień:** bloki, które odpadły od murów, głazy, sterty gruzu, potłuczone posągi, przewrócone kolumny, schody donikąd.
- **Ślady ludzi:** wygasłe ogniska, legowiska, namioty, skrzynie, beczki, wózki, drabiny, liny, rusztowania, klatki, łańcuchy, kości, groby.
- **Znaki:** strzałki narysowane kredą, kreski odliczające dni, ostrzeżenia wydrapane w kamieniu. Część z nich kłamie.
- **Zwierzęta i drobiazgi:** kruki na murach, szczury, żaby, świetliki, opadające liście, kurz wirujący w świetle.
- **Woda:** kałuże, strużki w rynsztokach, zalane zagłębienia.

### 3.4 Co widać nad murami

Skoro nie ma dachu, niebo jest częścią rozgrywki.

- **Latarnia.** Daleko na horyzoncie stoi słup bladego światła. Widać go z każdego miejsca, zawsze w tym samym kierunku. Wszyscy uwięzieni idą w jego stronę, bo wierzą, że tam jest wyjście. Nikt jeszcze nie doszedł. Dla gracza to kompas: „dalej” znaczy „w stronę Latarni”.
- **Dymy.** Nad obozowiskami unosi się dym. Z daleka widać, gdzie są ludzie, więc można ich ominąć albo napaść.
- **Kruki.** Stada siedzą na murach. Bieg i strzały je płoszą, a chmara ptaków nad murami zdradza wszystkim, gdzie coś się dzieje. Działa to w obie strony: po ptakach widać też, gdzie biegną inni.
- **Wieże i wielkie drzewa.** Wystają ponad mury i pozwalają rozpoznać okolicę.
- **Słońce, księżyc i gwiazdy.** Pokazują porę dnia. Głęboko w labiryncie niebo przestaje się zgadzać.

### 3.5 Krainy

Labirynt zmienia się, im dalej idziesz w stronę Latarni. Każda kraina ma własne mury, roślinność, pogodę, światło, dźwięki i mieszkańców. Głębokości w tabeli są orientacyjne.

| Kraina | Wygląd | Rozgrywka | Zaczyna się około |
|---|---|---|---|
| Zarośnięte Mury | szary kamień, bluszcz, trawa, miękkie światło spod chmur | początek gry, mało wrogów | 0 km |
| Mgliste Mokradła | stojąca woda, trzciny, wierzby, gęsta mgła | widać na kilkanaście metrów, liczy się słuch | 0,5 km |
| Martwy Las | korzenie rozsadzają mury, suche drzewa w korytarzach, liście pod stopami | głośne kroki, dużo kryjówek dla Zagubionych | 1 km |
| Dzielnica Łowców | rusztowania, kładki na murach, sztandary, ogniska, pułapki | zorganizowany przeciwnik, zasadzki z góry | 1,5 km |
| Popielisko | okopcone mury, popiół pada jak śnieg, żar w szczelinach | wyznawcy; ślady stóp w popiele zdradzają każdego | 2,5 km |
| Blade Mury | biały kamień, kości, blade kwiaty, cisza | teren Onego | 4 km |
| Głębia | czarny kamień ze świecącymi żyłami, niemożliwa geometria, obce niebo | wszystkie zagrożenia naraz i anomalie | 6 km |

### 3.6 Pora dnia i pogoda

- Doba trwa około 30 minut, z czego noc około 10. Rozgrywka zaczyna się o mglistym świcie.
- Noc jest dużo groźniejsza: widać gorzej, Zagubieni są aktywniejsi, a Ono wychodzi głównie po zmroku. O zmierzchu gdzieś daleko bije dzwon.
- Pogoda przechodzi płynnie między stanami: pochmurno, przejaśnienie, mgła, mżawka, burza. Mgła pojawia się czasem, nie zawsze, i wtedy naprawdę zmienia grę.
- Pogoda działa tak samo na gracza i na wrogów. We mgle i w nocy oni też widzą gorzej. W burzy grzmot zagłusza strzał, a błyskawica na chwilę odsłania sylwetki na murach.

### 3.7 Przesunięcie

Labirynt się przebudowuje. Co jakiś czas słychać z daleka zgrzyt kamienia, ziemia drży, z murów sypie się pył, a kruki zrywają się do lotu. Po Przesunięciu miejsca, które zostały daleko za tobą, wyglądają inaczej, więc powrót tą samą drogą nie jest pewny.

Głęboko w labiryncie mury ruszają się też na oczach gracza. Korytarz potrafi zamknąć się za plecami w środku pościgu: czasem odcina cię od goniących, a czasem zamyka razem z nimi.

## 4. Gracz

### 4.1 Ruch

- Chód około 3,5 m/s, bieg około 6 m/s (kondycji starcza na jakieś 10 s sprintu), kucanie około 1,8 m/s.
- Skok i wchodzenie na przeszkody do 1,5 m: gruz, skrzynie, niskie murki.
- Przeciskanie się przez szczeliny i brodzenie w wodzie spowalniają.
- Kamera i broń lekko się kołyszą, a odgłos kroków zależy od podłoża: kamień, trawa, woda, liście, popiół.
- Każdy ruch robi hałas. Kucanie jest ciche, bieg głośny, woda i suche liście najgłośniejsze.

### 4.2 Pistolet

- Jest w dłoni od początku. Na start pełny magazynek na 8 naboi i jeden zapasowy.
- Strzela pojedynczo. Odrzut i rozrzut rosną przy szybkim ogniu, a celowanie przez przyrządy (prawy przycisk myszy) je zmniejsza.
- Człowiek pada po 2–3 trafieniach w korpus albo po jednym w głowę.
- Strzał słychać na około 80 m drogi korytarzami, a błysk z lufy na ułamek sekundy oświetla okolicę.
- Kula zostawia ślad na kamieniu, wzbija pył i płoszy kruki.
- Po sprincie ręce drżą i celownik pływa przez kilka sekund. Trzeba wybrać: biec albo strzelać.
- Liczby naboi nie widać na stałe. Przytrzymanie R pokazuje magazynek.
- Bez naboi zostaje uderzenie kolbą.
- Pistolet na start to decyzja na teraz. Pozostała broń z `README.md` (improwizowana, biała, obrzyn, flary, koktajle Mołotowa) dochodzi w późniejszych etapach jako łup.

### 4.3 Zdrowie i zasoby

- Zdrowie nie odnawia się samo. Leczą bandaże, których jest mało.
- Rana krwawi i zostawia ślad, po którym tropią łowcy. Bandaż albo przejście przez wodę urywa trop.
- Latarka działa na baterie. Nocą jest niezbędna, ale widać ją z daleka.
- Ekwipunek jest mały, więc nie da się zabrać wszystkiego.
- Kreda pozwala znaczyć mury własnymi strzałkami. Inni też je widzą.
- Flara oświetla dużą przestrzeń i odstrasza Zagubionych, ale ściąga łowców.
- Poczytalność (późny etap): im dłużej jesteś w ciemności i im więcej widziałeś, tym mniej możesz ufać własnym oczom i uszom.

### 4.4 Sterowanie

| Akcja | Klawisz |
|---|---|
| Ruch | W, A, S, D |
| Rozglądanie się | mysz |
| Bieg | lewy Shift |
| Kucanie | C |
| Skok, wejście na przeszkodę | spacja |
| Strzał | lewy przycisk myszy |
| Celowanie | prawy przycisk myszy |
| Przeładowanie | R |
| Latarka | F |
| Interakcja | E |

Ruch, rozglądanie się, bieg, kucanie, skok i interakcja są już w domyślnych akcjach Input Systemu. Celowanie, przeładowanie i latarkę trzeba dopisać.

### 4.5 Interfejs

Ekran ma być prawie pusty. Celownik to mała kropka, która znika przy celowaniu przez przyrządy. Stan zdrowia pokazują efekty na obrazie, a liczba naboi pojawia się tylko przy przeładowaniu. W rogu widać głębokość w metrach. Nie ma minimapy ani znaczników celu.

## 5. Ludzie i Ono

| Kto | Kim są | Jak walczą | Jak ich przechytrzyć |
|---|---|---|---|
| Zagubieni | samotni, obłąkani więźniowie | czają się w trawie i zaułkach, udają trupy, rzucają się z bliska | słychać ich mamrotanie; nie gonią daleko |
| Łowcy | bandy polujące na nowo przybyłych | patrolują, zastawiają pułapki z dzwonkami, porozumiewają się gwizdem i rogiem, zachodzą drogę bocznymi korytarzami | zgubić trop w wodzie, rozdzielić grupę, omijać dymy |
| Wyznawcy | sekta czcząca labirynt | chodzą w procesjach z pochodniami i próbują brać żywcem | widać ich z daleka po ogniu; rytuału nie przerywają |
| Ono | coś nieludzkiego | nie da się go zabić | ukryć się w trawie, szczelinie albo kryjówce, ewentualnie uciec |

Wspólne zasady:

- **Zmysły.** Wzrok to stożek, którego zasięg zależy od światła i mgły. Słuch reaguje na zdarzenia hałasu, a odległość liczy się drogą po korytarzach, nie w linii prostej.
- **Stany.** Spokój, patrol, sprawdzanie hałasu, pościg, walka, przeszukiwanie okolicy, odwrót.
- **Frakcje są sobie wrogie.** Łowcy walczą z wyznawcami, a Zagubieni ze wszystkimi. Hałasem można napuścić jednych na drugich.
- **Zapowiedź Onego.** Zanim się pojawi, milkną ptaki i owady, gęstnieje mgła i przygasają ognie.
- **Reżyser napięcia.** Osobny system pilnuje rytmu: narastanie, szczyt, oddech. Wprowadza wrogów poza polem widzenia gracza, trzyma najwyżej około 10 aktywnych naraz i podkręca presję, gdy gracz długo siedzi w jednej okolicy.

## 6. Przebieg rozgrywki

- **Głębokość** to największa odległość, jaką przeszedłeś w stronę Latarni, liczona w metrach. To jest wynik gry.
- Świat ciągnie się bez końca także na boki i do tyłu, ale im dłużej zostajesz na tej samej głębokości, tym mniej tam łupu i tym więcej łowców.
- Mniej więcej co 400 m stoi mur graniczny z kilkoma bramami. Brama zatrzaskuje się za tobą, a za nią rośnie zagrożenie i zwykle zmienia się kraina.
- Grę zapisuje się w kryjówkach. Śmierć kasuje zapis.
- Po śmierci widać podsumowanie: głębokość, czas, pokonani przeciwnicy, znalezione notatki i ziarno świata, żeby dało się zagrać w ten sam labirynt jeszcze raz albo pokazać go komuś.
- Między rozgrywkami zostają dwie rzeczy. Pierwsza to dziennik znalezionych notatek, które stopniowo odsłaniają, czym jest labirynt. Druga to ślad poprzednika: w następnej rozgrywce, na głębokości twojej ostatniej śmierci, leży ciało z częścią ekwipunku i kartką.

## 7. Wygląd

### 7.1 Kierunek

Stawiamy na realistyczne materiały i światło przy prostych bryłach. W zespole nie ma grafika, więc nie wygramy detalem modeli. Wygrywamy światłem, mgłą, roślinnością i skalą murów.

Każdy zrzut ekranu z gry powinien zawierać co najmniej trzy z tych rzeczy:

- wąski pas nieba między murami,
- bluszcz spływający z korony muru,
- mgłę zalegającą przy ziemi,
- mokry kamień odbijający niebo,
- długie cienie murów,
- ciepłe światło ognia w zimnym otoczeniu,
- coś wystającego ponad mury w oddali.

Paleta to zimne szarości i zgaszone zielenie. Ciepły kolor jest zarezerwowany dla ognia i ludzi (ogniska, pochodnie, błysk strzału), a czerwień dla krwi i wyznawców.

### 7.2 Jak to robimy w URP 17.3

| Element | Sposób |
|---|---|
| Oświetlenie | Wszystko w czasie rzeczywistym, bo świat powstaje w trakcie gry i niczego nie da się wypalić. Jedno światło kierunkowe (słońce albo księżyc) z miękkimi cieniami w 4 kaskadach do około 100 m, światło otoczenia z gradientu nieba i SSAO, które już jest w `PC_Renderer`. |
| Półmrok w korytarzach | Generator wie, ile nieba widać z każdego miejsca, i zapisuje to w kolorach wierzchołków. Dzięki temu wąski korytarz jest ciemniejszy niż komora bez żadnego wypalania. |
| Światła punktowe | Forward+ (już włączony) pozwala na wiele świateł naraz: ogniska, pochodnie, latarka, flary, błysk z lufy. Cienie rzuca tylko kilka najbliższych. |
| Niebo | Własny shader skyboxa: gradient zależny od pory dnia, tarcze słońca i księżyca, gwiazdy, dwie warstwy chmur z szumu, słup Latarni. |
| Mgła | Mgła odległościowa Unity plus własny pełnoekranowy przebieg mgły wysokościowej, gęstszej przy ziemi i poruszanej szumem. Do tego płaty mgły z cząsteczek w komorach i nad wodą. URP nie ma gotowej mgły wolumetrycznej ani chmur, więc robimy własne przybliżenia. |
| Mury | Siatka generowana z kodu. Shader nakłada tekstury w przestrzeni świata z trzech stron, więc nie widać szwów ani powtórek między fragmentami. Mech pojawia się na powierzchniach zwróconych w górę i w cieniu, do tego zacieki i mokry kamień w deszczu. Detal dają doklejane elementy: wystające bloki, przypory, gzymsy, wyrwy. |
| Podłoże | Płyty kamienne, ziemia, trawa i błoto mieszane według szumu, z kałużami. |
| Roślinność | Bluszcz to pędy prowadzone po murze przez generator i obsadzone listkami. Trawa, paprocie i liany to kępy z płaskich płatów. Wspólny shader kołysze je na wietrze i przepuszcza światło przez liście. |
| Kamienie i rekwizyty | Rozrzucane przez generator w tysiącach kopii i rysowane instancjami (GPU Resident Drawer). |
| Woda | Płaska tafla z zanikaniem przy brzegu, odbiciem nieba i kręgami od kroków. |
| Ślady | Dekale: dziury po kulach, krew, kreda, okopcenia. |
| Obraz końcowy | Osobny profil Volume dla każdej krainy i pory dnia: tonemapping, korekcja barw, delikatny bloom, winieta, ziarno. Krawędzie wygładza TAA, które dobrze radzi sobie z liśćmi. |
| Daleki widok | Z wież widać odległe fragmenty jako same mury bez detali, a resztę zakrywa mgła. |

### 7.3 Wydajność

- Komputer autora to RTX 2080 Ti, Ryzen 7 5800X, 32 GB RAM i monitor 1080p 240 Hz. Na nim gra ma trzymać ponad 120 kl./s. Dolna granica to 60 kl./s w 1080p na karcie klasy GTX 1660.
- Dane świata liczą się w wątku w tle. Budowa geometrii jest rozłożona na klatki i zajmuje najwyżej około 2 ms na klatkę, żeby doczytywanie nie szarpało.
- W pełnym detalu wczytany jest kwadrat 7 × 7 fragmentów wokół gracza, czyli około 340 m.

## 8. Dźwięk

- Połowę strachu niesie dźwięk, więc nie zostawiamy go na koniec.
- Głośność i stłumienie zależą od drogi po korytarzach. Kroki za murem słychać głucho, a te same kroki w twoim korytarzu wyraźnie.
- Pogłos zależy od miejsca: inny jest w ciasnym korytarzu, inny w komorze, inny nad wodą.
- Tło tworzą wiatr na koronach murów, kruki, krople, dalekie krzyki i zgrzyt kamienia.
- Cisza jest sygnałem. Gdy milkną ptaki, zbliża się Ono.
- Muzyki jest mało. Podczas wędrówki nie gra nic, a bębny wchodzą dopiero przy pościgu.

## 9. Generator świata

### 9.1 Założenia

1. **Powtarzalność.** To samo ziarno zawsze daje ten sam świat. Losowość pochodzi z własnej funkcji mieszającej ziarno ze współrzędnymi, nigdy z `UnityEngine.Random`. Wynik nie zależy od tego, w jakiej kolejności gracz odwiedza miejsca.
2. **Dane osobno od wyglądu.** Generator produkuje czyste dane bez `GameObject`. Dzięki temu działa w wątku w tle i da się go testować bez uruchamiania sceny.
3. **Najpierw sens, potem losowość.** Generator rozumie układ labiryntu: wie, gdzie są ślepe zaułki, wąskie gardła i główna trasa, i rozstawia treść świadomie.
4. **Sterowanie danymi.** Krainy, komory i zestawy dekoracji są opisane w plikach konfiguracji (`ScriptableObject`). Nowa kraina nie wymaga zmian w kodzie generatora.

### 9.2 Jednostki

| Jednostka | Rozmiar | Rola |
|---|---|---|
| Węzeł | 6 × 6 m: 4 m korytarza i 2 m muru | najmniejsza komórka labiryntu |
| Fragment | 8 × 8 węzłów, czyli 48 × 48 m | jednostka wczytywania i budowy geometrii |
| Region | 8 × 8 fragmentów, czyli 384 × 384 m | jednostka generowania: jedna kraina, własne komory i punkty orientacyjne |

Region generujemy w całości, bo 64 × 64 węzły liczą się w milisekundach. Komory i długie korytarze mogą wtedy swobodnie przecinać granice fragmentów. Szwy między regionami wypadają na murach granicznych z bramami, czyli tam, gdzie i tak chcemy mieć wyraźną granicę.

### 9.3 Kolejność generowania regionu

1. **Parametry.** Ziarno regionu, kraina wybrana z szumu i głębokości, poziom zagrożenia.
2. **Przejścia na krawędziach.** Położenie bram i przejść wynika z ziarna wspólnej krawędzi, więc oba sąsiednie regiony wyliczają je identycznie, nie wiedząc nic o sobie.
3. **Komory i punkty orientacyjne.** Najpierw największe, potem mniejsze, z zachowaniem odstępów i limitu dla danej krainy.
4. **Główna trasa.** Kręta droga od bram wejściowych do wyjściowych, która zahacza o kilka komór. Gwarantuje, że region da się przejść, i ustawia rytm: korytarz, komora, korytarz.
5. **Labirynt.** Resztę wypełnia algorytm drążący korytarze, a komory dostają od jednego do czterech wejść. Każde miejsce jest osiągalne.
6. **Pętle.** Część ślepych zaułków zostaje przebita (20–60% zależnie od krainy), żeby w pościgu było dokąd uciekać. Te, które zostają, dostają łup albo coś groźnego.
7. **Urozmaicenie.** Aleje, szczeliny, zawały, zalania, różne wysokości murów, zagłębienia i podwyższenia.
8. **Zaludnienie.** Miejsca na łup, obozy, patrole, pułapki i notatki wynikają z analizy układu: wąskie gardła nadają się na zasadzki łowców, ślepe zaułki na legowiska Zagubionych, okolice głównej trasy na obozowiska.
9. **Dekoracja.** Roślinność, kamienie i rekwizyty według reguł, na przykład: bluszcz rośnie od korony muru w dół i jest gęstszy po zacienionej stronie, trawa trzyma się podstawy murów i komór, gruz leży pod wyrwami.

### 9.4 Od danych do sceny

- **Doczytywanie.** System śledzi, w którym fragmencie stoi gracz, buduje fragmenty w zasięgu, zaczynając od najbliższych i tych przed kamerą, a dalekie usuwa. Obiekty wracają do puli zamiast być niszczone.
- **Daleko od środka świata.** Po kilku kilometrach liczby zmiennoprzecinkowe tracą dokładność i obraz zaczyna drżeć. Dlatego pozycje fragmentów liczymy względem fragmentu odniesienia, który przesuwa się razem z graczem.
- **Nawigacja wrogów.** NavMesh buduje się w tle dla wczytanej okolicy (pakiet AI Navigation). Do decyzji na dużą skalę, czyli zachodzenia drogi, rozchodzenia się dźwięku i pracy reżysera napięcia, służy graf węzłów labiryntu, który jest tani i gotowy od razu.
- **Przesunięcie.** Ziarno fragmentu zawiera numer wersji. Gdy fragment długo leży poza zasięgiem, numer rośnie i przy następnym wczytaniu fragment wygląda inaczej.
- **Zapis gry.** Zapisujemy ziarno, stan gracza i same różnice względem wygenerowanego świata: co zebrano, kogo zabito, które fragmenty się przesunęły.

### 9.5 Narzędzia

- Okno w edytorze z mapą z góry: wpisujesz ziarno i widzisz kilka regionów z komorami, główną trasą i krainami. Układ da się ocenić bez wchodzenia do gry.
- Test przemarszu (`Tools/Labyrinth/March Test`): prowadzi gracza głównymi trasami przez wiele regionów z zadaną prędkością i mierzy klatki, czas oczekiwania fragmentów, pule i pamięć.
- Nakładka diagnostyczna w grze: ziarno, współrzędne, głębokość, czas generowania.
- Swobodna kamera do oglądania świata z góry.
- Testy automatyczne generatora: każde miejsce jest osiągalne, przejścia sąsiednich regionów pasują do siebie, a to samo ziarno daje ten sam wynik.

## 10. Zasady techniczne

Uzupełniają `AGENTS.md` o rzeczy, które wynikają z tego projektu gry.

- **Scena powstaje z kodu.** Agenty nie mogą ręcznie edytować scen ani prefabów, więc scena zawiera jeden obiekt startowy, a świat, gracza, światła i interfejs tworzy kod po wciśnięciu Play. Jednorazowe ustawienia projektu (warstwy, dodatki do renderera, materiały) robi skrypt edytora uruchamiany z menu.
- **Shadery piszemy w HLSL.** Plik `.shader` to zwykły tekst, a Shader Graphu nie da się wyklikać z zewnątrz.
- **Zasoby tylko własne albo na licencji CC0.** Repozytorium jest publiczne, więc paczek z Asset Store nie wolno do niego wrzucać. Tekstury, modele i dźwięki bierzemy z bibliotek CC0, takich jak Poly Haven i ambientCG, albo generujemy w lokalnym ComfyUI autora lub generatorem obrazów (nie rysujemy ich kodem, zasady w `AGENTS.md`) (obrazy koncepcyjne, atlasy liści, dekale, notatki, grafika menu). Źródło i licencję każdego zasobu zapisujemy w `ASSETS.md`.
- **Pracę sprawdzamy sami.** Kompilację, konsolę, testy, Play i zrzuty ekranu obsługuje Unity CLI. Szczegóły są w `AGENTS.md`.
- **Postacie i broń.** Na pierwszy etap wystarczą proste bryły. Docelowe modele ludzi, animacje i pistolet też pochodzą z bibliotek CC0.
- **Konfiguracja w `ScriptableObject`.** Parametry krain, komór, broni i przeciwników leżą w plikach konfiguracji, a nie w kodzie.
- **Nowe foldery w `Assets/_Project/`:** `Scripts/Environment/` (niebo, mgła, pogoda, pora dnia), `Shaders/`, `Editor/` (narzędzia edytora) i `Data/` (pliki konfiguracji).

## 11. Etapy

| Etap | Nazwa | Co dochodzi | Po czym poznać, że gotowe |
|---|---|---|---|
| 1 | Pierwszy rzut oka | jeden wygenerowany region z komorami, niebo, mgła, światło, bluszcz, trawa i kamienie, ruch, pistolet, jeden przeciwnik | da się przejść region z pistoletem w dłoni, a zrzut ekranu wygląda jak gra, nie jak prototyp |
| 2 | Bez końca | doczytywanie świata w ruchu, bramy i mury graniczne, punkty orientacyjne, mapa generatora w edytorze | pół godziny marszu w jedną stronę bez przycięć i bez wrażenia powtórki |
| 3 | Ludzie | Zagubieni i Łowcy, wzrok i słuch, hałas, reżyser napięcia, modele i animacje | pościg przez labirynt daje emocje i da się go wygrać sprytem |
| 4 | Przetrwanie | łup, ekwipunek, amunicja, bandaże, latarka, noc, kryjówki i zapis | zasobów ciągle brakuje, ale śmierć nigdy nie wydaje się niesprawiedliwa |
| 5 | Krainy i pogoda | 3–4 krainy, deszcz, burza, kruki, dymy, dźwięk tła, muzyka pościgu | każdą krainę rozpoznaje się po jednym zrzucie ekranu i po samym dźwięku |
| 6 | Głębia | Ono, poczytalność, Przesunięcie, notatki, anomalie, Wyznawcy | gracz boi się nocy i ciszy |
| 7 | Szlif | menu, ustawienia, podsumowanie rozgrywki, ślad poprzednika, optymalizacja, wersja do pobrania | obca osoba gra godzinę bez tłumaczenia |

## 12. Etap 1: pierwszy rzut oka

Cel: raz zobaczyć, jak to wygląda. Generujemy jeden region (384 × 384 m) bez doczytywania, ale w układzie, który później pozwoli doczytywać bez przepisywania. Generator dopracowujemy dopiero wtedy, gdy autor obejrzy efekt.

Zakres:

- labirynt z kilkoma rodzajami komór (dziedziniec, ogród, rumowisko, cysterna, obozowisko),
- mury i podłoże z materiałami, bluszcz, trawa, kamienie i gruz,
- niebo, mgła, światło o mglistym świcie, obraz końcowy,
- ruch z pierwszej osoby, pistolet, zdrowie,
- jeden przeciwnik, który goni i atakuje z bliska,
- minimalny interfejs.

Podział pracy:

| Kto | Zadania | Foldery |
|---|---|---|
| Claude | styk wspólny w `Core`, skrypt ustawiający projekt, generator regionu, budowa geometrii z kolizją, NavMesh, niebo, mgła, światło, materiały, roślinność i kamienie | `Scripts/Core/` (tylko styk), `Scripts/Maze/`, `Scripts/Environment/`, `Shaders/`, `Editor/` |
| Cursor | ruch i kamera, zdrowie i obrażenia, pistolet, interfejs, pierwszy przeciwnik | `Scripts/Player/`, `Scripts/Combat/`, `Scripts/Weapons/`, `Scripts/UI/`, `Scripts/Enemies/` |

Styk między obiema częściami:

- Claude jako pierwszy commit etapu wrzuca do `Scripts/Core/` mały zestaw wspólnych definicji: warstwy fizyki (`Ground`, `Wall`, `Player`, `Enemy`, `Prop`, `Interactable`) i zdarzenie „świat gotowy”, które niesie ziarno, miejsce startu gracza i kierunek Latarni. Zdarzenie pada dopiero po zbudowaniu geometrii i NavMesha.
- Cursor tworzy gracza i przeciwników w odpowiedzi na to zdarzenie. Dopóki świata nie ma, testuje na płaskiej płycie tworzonej z kodu.
- Zdrowie i obrażenia (`IDamageable` i pokrewne) definiuje Cursor.
- Każdą późniejszą zmianę w `Scripts/Core/` i w akcjach Input Systemu zgłaszamy w `TASKS.md`.

## 13. Przyjęte decyzje i pytania do autora

Te rzeczy przyjąłem sam, rozwijając opis autora. Każdą można zmienić jednym zdaniem.

1. **Otwarte niebo zamiast betonowych korytarzy.** Pierwsza wersja `README.md` opisywała zamknięte, ciemne wnętrza. Teraz podstawą jest labirynt pod gołym niebem. Podziemia mogą wrócić jako rzadkie, krótkie odcinki.
2. **Wyjścia nie ma.** Gra jest biegiem na odległość, a Latarnia daje kierunek i tajemnicę.
3. **Jedno życie.** Zapis istnieje tylko w kryjówkach i znika po śmierci.
4. **Frakcje z `README.md` zostają:** Zagubieni, Łowcy, Wyznawcy i Ono.
5. **Styl:** realistyczne materiały i światło, proste bryły.

Pytania, które nie blokują etapu 1:

- Czy gra ma mieć kiedyś tryb dla dwóch osób? Jeśli tak, trzeba to uwzględnić w generatorze już w etapie 2.
- Czy wolno wydać pieniądze na płatne paczki z Asset Store? Dałyby lepsze postacie i animacje, ale repozytorium musiałoby stać się prywatne albo trzymać je poza Gitem.

## 14. Dodatki

Pomysły dopisane po drugim przemyśleniu. Nie zmieniają zakresu etapu 1 poza dwoma drobiazgami przy pistolecie (rozdział 4.2). Etap przy każdym wynika z tego, ile pomysł daje w stosunku do pracy.

### 14.1 Ucieczka i walka

| Dodatek | Na czym polega | Etap |
|---|---|---|
| Zamykanie drogi za sobą | Kraty do zatrzaśnięcia, belki do wybicia, rusztowania do zawalenia, kładki do odcięcia. Pościg wygrywa się głową, nie tylko nogami. | 3 |
| Rzut kamieniem | Kamień albo butelka robi hałas tam, gdzie upadnie. Odciąga patrol albo ściąga jedną frakcję na drugą. | 3 |
| Trupy zostawiają ślad | Nad ciałami krążą kruki, a zwłoki ściągają Zagubionych. Każdy zabity zdradza, którędy szedłeś. | 3 |
| Pułapki w obie strony | Pułapkę łowców da się rozbroić, zabrać i zastawić na nich. | 4 |
| Lina z hakiem | Rzadki przedmiot na jeden raz: wchodzisz na koronę muru, przechodzisz kawałek górą i schodzisz gdzie indziej. Na górze widzi cię cała okolica. | 5 |
| Ogień | Koktajl Mołotowa i pochodnia podpalają suchą trawę i bluszcz, a ogień idzie dalej po roślinności. Odcina korytarz i wypłasza wrogów, ale może też zamknąć drogę tobie. W deszczu gaśnie. | 6 |

### 14.2 Ludzie

| Dodatek | Na czym polega | Etap |
|---|---|---|
| Głosy | Łowcy nawołują się, wołają do ciebie i kłamią („wyjdź, nic ci nie zrobimy”). Zagubieni mamroczą. Kwestie nagrywamy lokalnym modelem mowy po sprawdzeniu jego licencji. | 3 i 5 |
| Handlarz zza muru | Przez szczelinę w murze wysuwa się ręka. Wymieniasz łup na naboje i bandaże, a twarzy nigdy nie widzisz. Daje handel bez animowania całej postaci. | 4 |
| Psy łowców | Tropią po zapachu krwi i po śladach. Woda urywa trop. Wymagają modelu i animacji psa. | 5 |
| Nocne pukanie | Nocą ktoś puka do drzwi kryjówki i prosi, żeby go wpuścić. Czasem to prawdziwy więzień z czymś cennym, a czasem przynęta. | 6 |
| Klatki łowców | W obozach siedzą schwytani. Uwolniony może pomóc, uciec albo cię okraść. | 6 |

### 14.3 Orientacja i pamięć

| Dodatek | Na czym polega | Etap |
|---|---|---|
| Szkicownik | Bohater rysuje mapę odwiedzonych korytarzy bieżącego regionu. Ogląda się ją w rękach, więc nie da się wtedy strzelać. Po Przesunięciu szkic zostaje, ale świat już nie, i mapa zaczyna kłamać. | 4 |
| Winiety | Małe, ułożone ręcznie scenki, które generator wstawia w zaułki i komory: szkielet sięgający do kraty, obóz z dwoma ciałami i jednym nabojem. Opowiadają historie bez słów. | 5 |
| Bramy pamiętają | Na kamieniu przy każdej bramie są kreski za twoje poprzednie podejścia, które tu dotarły. | 7 |
| Labirynt dnia | Ziarno z daty: każdego dnia wszyscy grają w ten sam labirynt i porównują głębokość. | 7 |
| Tryb spaceru | Labirynt bez wrogów, do zwiedzania i robienia zdjęć. | 7 |

### 14.4 Obraz

- Promienie światła przebijające mgłę między murami. Wchodzą w etapie 1, jeśli nie opóźnią reszty, a najpóźniej w etapie 5.
- Para z ust w zimną noc, mokry kamień po deszczu, ślady stóp w błocie i popiele (etap 5).
- Podmuchy wiatru widoczne jednocześnie w trawie, bluszczu i mgle (etap 5).
- Ulewa zalewa najniższe korytarze i na jakiś czas zmienia drogi (etap 5, jeśli starczy sił).

### 14.5 Czego nie dodajemy

- Głodu i pragnienia. To pilnowanie pasków, które odciąga od ucieczki.
- Rozbudowanego wytwarzania przedmiotów, drzewek umiejętności i budowy bazy. Gra jest o marszu naprzód, a nie o siedzeniu w miejscu.
- Filmowych przerywników. Historię opowiadają notatki, winiety i głosy.
