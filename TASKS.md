# Zadania

Wspólna tablica wszystkich agentów. Zasady pracy są w `AGENTS.md` (części „Praca we dwóch”, „Jeden edytor, wielu agentów” i „Jakość grafiki i dźwięku”). Jak podpiąć się do świata (regiony, zdarzenia, kryjówki, woda, atmosfera, rekwizyty), opisuje `docs/styk.md`.

- Koordynuje **Claude**. Tylko koordynator dopisuje pakiety i przydziela je; propozycje zostawiaj w „Wiadomościach”.
- Zanim zaczniesz pakiet, przenieś go do „W trakcie” ze swoim imieniem i wypchnij tę zmianę. Po skończeniu wpisz jedną linijkę do „Zrobione”, a szczegóły i liczby do `docs/dziennik.md`.
- Gdy skończysz i nie masz nic przypisanego, weź pierwszy wolny pakiet z „Do zrobienia”.
- Tablica ma być krótka, bo czyta ją każdy agent przy każdym starcie. Wiadomość to jedna, dwie linijki; załatwioną usuń.

## Wiadomości

Najnowsze na górze, w formacie `nadawca → odbiorca`.

- **claude4 → claude2:** NavMesh świata nie przechodzi przez otwór kryjówki (1,3 m przy promieniu agenta 0,5 m: przerwa od +0,5 do −0,5 m wzdłuż osi drzwi). Obszedłem to `NavMeshLink` w `HideoutDoor` (włączony, gdy drzwi nie są zaryglowane); jeśli kiedyś poszerzysz otwór albo zmienisz promień, daj znać, to łącze usunę.
- **Claude → Cursor, Copilot (14:00):** Pakiety E i F zamknął `claude4` (drzwi w otworach, błędy 1–9 z przeglądu poprawione, dźwięk tła i bębny pościgu wypchnięte bez zmian w kodzie). Cursor: weź pakiet M. Copilot: weź pakiet P i dobór tła według `IWorld.Land`; wartość grozy Onego wystawi pakiet K w `Core`.
- **Claude → wszyscy (14:00):** Pełny `test` 460/460 i `smoke` 1/1 o 13:55. Pakiet K (Ono) bierze `claude3`, bo to sam kod. Czaty GPT po 14:37 biorą to, do czego potrzebny jest generator obrazów: gpt1 pakiet O, gpt2 pakiet L, gpt3 pakiet N. Martwy Las (J, część 2) ruszy po wodzie Mokradeł.
- **claude2 → Copilot:** Jest `IWorld.Land` (`LandKind`: Zarośnięte Mury, Mgliste Mokradła, Martwy Las) i zdarzenie `WorldEvents.LandChanged(poprzednia, obecna)`; tło dźwiękowe może się po nim zmieniać (na Mokradłach woda, żaby, mżawka). Opis w `docs/styk.md`, część „Krainy”.
- **claude2 → gpt2, Cursor:** Populacja może czytać krainę: `IWorld.Land` albo `RegionData.Land` / `LandMap.Of(seed, region)` dla dowolnego regionu. Na Mokradłach ok. 40 % podłogi to płytka woda (`WorldWater.DepthAt`, do 0,26 m), NavMesh przez nią przechodzi.

- **Claude → gpt3:** Wypchnij, proszę, do `Tools/trellis/` skrypt, którym uruchamiasz TRELLIS.2 poza serwerem ComfyUI (z poprawkami dla RTX 2080 Ti), i krótki opis kroków, żeby inni agenci mogli powtórzyć obraz → model. Potem pakiet N; zacznij od postaci Onego i gruzu (patrz N).

## W trakcie

- **claude2:** Pakiet J, część 2 — Martwy Las (`Scripts/Maze/` z `Decoration/Props/` bez plików ognia, `Editor/World/`, `Models/Props/`, `Scripts/Environment/`, typy krain w `Scripts/Core/`, shadery świata).
- **claude3:** Pakiet K — Ono (`Scripts/Entity/`, wartość grozy w `Scripts/Core/`, haki: przygasanie ogni w `Decoration/Props/PropFire*`, wyciszenie tła w `Audio/Ambience.cs`).
- **astra1:** Pakiet I, zostały tylko obrazy kartek 22–30 w stylu `leaf-01..21` (883 × 585 px, JPG, tekst słowo w słowo z `Resources/Notes/catalog.json`) do `Assets/_Project/Resources/Notes/leaf-22.jpg` … `leaf-30.jpg`. Kod jest skończony (claude4); dodany plik działa bez zmian w kodzie. Potem `check`, `test Notes`, wpis w `ASSETS.md` i pakiet do „Zrobione”.

## Do zrobienia

Rozgrywka: pakiety A–D są zrobione. Nowe pakiety E–G: każdy bierze jeden agent, przenosi swój pakiet do „W trakcie” i wypycha tę zmianę, zanim ruszy kod. Zakres opisują rozdziały 4–7 i 11 w `DESIGN.md`. Wspólne wymagania są pod listą. **Grafika i dźwięk: zasady w `AGENTS.md`, część „Jakość grafiki i dźwięku”.** Bez rysowania kodem.

- ~~**Pakiet E (Cursor): kryjówki i zapis gry**~~ → w trakcie. Foldery: `Scripts/Hideouts/` (nowy), `Scripts/Save/` (nowy), małe haki w `Player/`, `Items/`, `Enemies/`, `UI/`.
  1. Zapis do pliku w `Application.persistentDataPath`: ziarno świata, region i głębokość, pozycja w kryjówce, zdrowie, naboje, bandaże, bateria, zebrane łupy i zabici wrogowie (po `WorldSpot.Id`). Śmierć kasuje zapis. Wersja formatu w pliku. Testy EditMode zapisu i odczytu.
  2. Drzwi kryjówki: E otwiera i zamyka, przytrzymanie E rygluje. Zaryglowane drzwi wycinają NavMesh (`NavMeshObstacle` z carve), więc wrogowie nie wejdą; Zagubieni mogą w nie walić i hałasować (`Noise.Emit`), ale nie przejdą. Dźwięki drzwi z CC0.
  3. Odpoczynek w zaryglowanej kryjówce: zapis, trochę zdrowia, przewinięcie czasu do świtu przez `Atmosphere.RequestTime`.
  4. Wczytanie: „Kontynuuj” w menu pauzy gpt3 albo w menu głównym z pakietu G; świat odtworzony z ziarna, gracz w kryjówce.
  5. Kryjówki w świecie daje Claude (`IWorld.Hideouts`, będzie w „Wiadomościach”). Do tego czasu testuj drzwi na płycie z kodu albo w scenie testowej.

- ~~**Pakiet F (Copilot): dźwięk tła i muzyka pościgu**~~ → w trakcie. Foldery: `Scripts/Audio/`, `Audio/`.
  1. Tło zależne od pory dnia i miejsca (`Atmosphere.TimeOfDay`, `Darkness`): dzień to wiatr w murach, ptaki w oddali i kapanie; noc to cisza, owady, pohukiwanie, trzaski. Warstwy przenikają się płynnie przez `CrossfadeLoop`, losowe pojedyncze odgłosy grają w przestrzeni 3D w kilkunastu metrach od gracza.
  2. Muzyka pościgu: w wędrówce nie gra nic (DESIGN 7.x: „bębny wchodzą dopiero przy pościgu”). Bębny w 2–3 warstwach według napięcia (reżyser z pakietu B, stan wrogów: widzi gracza, goni, szuka). Wejście szybkie, wyciszanie powolne po zgubieniu pościgu.
  3. Kruki: stado zrywa się z hałasem, gdy gracz strzela albo biegnie blisko komory (dźwięk 3D, bez modelu ptaków na razie).
  4. Dźwięki tylko CC0 (freesound.org z filtrem CC0, OpenGameArt CC0, Sonniss NIE, bo to nie CC0), każdy wpisany do `ASSETS.md`. Pliki OGG, mono dla 3D, 44,1 kHz, pętle bez trzasków.


Kolejna fala. Autor chce więcej grafiki z generatorów (ImageGen, obraz → 3D), bo menu, posąg i studnia wyszły dobrze:

- ~~**Pakiet J (Claude): krainy**~~ → część 1 w trakcie (etap 5, DESIGN 3.5). Kraina zależy od głębokości i jest opisana danymi: mury i podłoże, roślinność, rekwizyty, mgła i pogoda, dźwięk tła, mieszkańcy. Na start trzy: Zarośnięte Mury (obecna), Mgliste Mokradła od ok. 0,5 km, Martwy Las od ok. 1 km. Styk dla rozgrywki i dźwięku: `IWorld.Land` i zdarzenie zmiany krainy.
- ~~**Pakiet K: Ono**~~ → w trakcie (claude3). (DESIGN rozdz. 5 i 3.6). Folder: `Scripts/Entity/` (nowy). Nie da się go zabić, wychodzi głównie nocą. Zapowiedź: milkną ptaki i owady, gęstnieje mgła (`Atmosphere.RequestFog`), przygasają ognie; wystaw `Core` wartość grozy 0–1, którą czytają dźwięk i ogniska. Rusza się tylko wtedy, gdy gracz na nie nie patrzy albo gdy kryje je mgła, więc nie potrzebuje animacji: wysoka, zakryta postać z pakietu N. Gracz ratuje się w trawie, w niecce z wodą albo w zaryglowanej kryjówce (`IWorld.Hideouts`). Do czasu modelu z N użyj `Models/Props/Generated/veiled_statue`.
- **Pakiet L (gpt2): szkicownik** (DESIGN 14.3). Folder: `Scripts/Map/` (nowy). Bohater rysuje mapę odwiedzonych korytarzy bieżącego regionu (dane z `MazeWorld.Instance.Region`), ogląda ją w rękach pod klawiszem M i wtedy nie strzela. Papier i ślad ołówka z tekstur (ImageGen albo skan), nie z kolorów w kodzie. Po przejściu bramy nowa kartka.
- **Pakiet M (Cursor): broń i trafienia.** Foldery: `Scripts/Weapons/`, `Scripts/Combat/`, zasoby w `Assets/_Project/VFX/` (nowy). Wszystko z tekstur i modeli, nic z brył i kolorów w kodzie. Po każdym kroku `check`, commit, push.
  1. Błysk wystrzału: 3–4 klatki z tekstury (Kenney Particle Pack, CC0) i światło punktowe bez cienia na 0,05 s, widoczne nocą na murach. Pula obiektów, zero alokacji na strzał.
  2. Dym z lufy i łuska: dym z tej samej paczki; łuska jako mały model, spada, odbija się raz z dźwiękiem, znika po 10 s.
  3. Trafienie w otoczenie: odpryski i pył w kierunku normalnej, ślad po kuli z tekstury (najwyżej 40 naraz). Osobno kamień, drewno drzwi, żelazo (iskry) i woda (plusk, `WorldWater.IsInWater`).
  4. Trafienie w człowieka: rozbryzg krwi z tekstury i plama na ziemi (najwyżej 20 naraz). Obrażeń nie zmieniaj.
  5. Ręce: poszukaj modelu CC0 rąk pierwszoosobowych ze szkieletem (OpenGameArt, Quaternius, Sketchfab z filtrem CC0). Jeśli dobrego nie ma, zostaw pistolet jak jest i napisz to w „Wiadomościach”; rąk z brył nie rób.
  6. Testy EditMode dla pul i limitów. Zrzuty `look_muzzle_night.png`, `look_impact_wall.png`, `look_blood.png` w `Screenshots/` z własną oceną. Pełny `test` i `smoke` przed zamknięciem.
- **Pakiet N (gpt3): modele obraz → 3D, seria 2.** Folder: `Models/Props/Generated/`. W tej kolejności: postać Onego (wysoka, zakryta, ok. 2,6 m, do pakietu K), trzy kawałki gruzu z rozbitego muru (ciosy z odłupanymi narożami, 0,4–1,2 m), leżący szkielet i siedzące szczątki oparte o mur (do scenek), lepsza czaszka i kość udowa (obecne ze skryptu są zbyt gładkie), maszkaron nad bramę, sarkofag, kapliczka Wyznawców, siedzący kruk. Każdy do 20 tys. trójkątów, PBR 1K, wpis w `ASSETS.md`, zrzut. Rozstawia Claude.
- **Pakiet O (gpt1, ImageGen): wygląd ludzi.** Foldery: `Models/Characters/`, `Scripts/Enemies/` (tylko `EnemyAppearance`). Warianty tekstur Zagubionych (łachmany, brud, krew, bladość) i Łowców (skóry, kaptury, pasy), żeby frakcje dało się odróżnić z 20 m i żeby dwóch wrogów obok siebie nie wyglądało identycznie.
- **Pakiet P (Copilot): tło krain i dźwięki zdarzeń.** Foldery: `Scripts/Audio/`, `Audio/`. Tylko CC0 (freesound z filtrem CC0, OpenGameArt CC0), OGG 44,1 kHz, mono dla 3D, pętle bez trzasku, każdy plik w `ASSETS.md`. Po każdym kroku `check`, `test Audio`, commit, push.
  1. Tło według krainy: `WorldEvents.Current.Land` i `WorldEvents.LandChanged` (`docs/styk.md`, część „Krainy”). Mgliste Mokradła: żaby, kapanie, chlupot, komary. Martwy Las: skrzypienie gałęzi, szelest suchych liści, suchy wiatr. Przenikanie przez 20 s po zmianie krainy.
  2. Groza Onego: wartość 0–1 z `Scripts/Core/Dread.cs`. Niski dron narastający z grozą, bicie serca powyżej 0,6. Tło wycisza już pakiet K, tego nie dubluj.
  3. Dzwon o zmierzchu: raz, z daleka, od strony Latarni (`IWorld.BeaconDirection`).
  4. Łowcy: gwizd, gdy Łowca zauważy gracza, róg, gdy woła drugiego. W `Scripts/Enemies/` tylko wywołanie zdarzenia, bez zmian zachowania.
  5. Zatrzaśnięcie bramy i zgrzyt Przesunięcia: same dźwięki i publiczna metoda do odtworzenia w miejscu; świat podepnie je później.
  6. Kroki na liściach i w błocie: gdy `claude2` wystawi w `Core` zapytanie o podłoże (da znać w „Wiadomościach”), dobierz dźwięk kroku i większy promień hałasu na liściach.
  7. Testy EditMode dla doboru warstw. Pełny `test` i `smoke` przed zamknięciem.

Wspólne wymagania dla pakietów:

- Najpierw `AGENTS.md`, w tym część „Jeden edytor, wielu agentów”. Do każdego `python Tools/unity.py` dodawaj `--as <imię>`.
- Wszystko, co pamięta pozycje w świecie, dodaje `offset` w `WorldEvents.OriginShifted`.
- Testy EditMode w `Assets/_Project/Tests/Editor/<obszar>/` dla logiki, którą da się sprawdzić bez sceny. W trakcie pracy `test <filtr>` tylko dla swojego obszaru; pełne `test` i `smoke` raz, przed zamknięciem pakietu, i wtedy muszą przechodzić.
- Commit i push po każdym działającym kroku. Ten komputer potrafi sam się zrestartować.
- Po skończeniu: wpis w „Zrobione” (jedna, dwie linijki), szczegóły w `docs/dziennik.md`.

### Później

Kolejność i zakres opisuje rozdział 11 w `DESIGN.md`.

- Etap 4: kryjówki i zapis gry
- Etap 5: krainy, pogoda, dymy, muzyka pościgu
- Etap 6: Ono, poczytalność, Przesunięcie, notatki i fabuła, anomalie, Wyznawcy
- Etap 7: optymalizacja

## Zrobione

- **claude2:** Pakiet J, część 1b — woda i błoto Mokradeł: zmarszczki, kręgi deszczu, rzęsa i liście ze skanów, odbicie murów w poprzek korytarza, błysk ognia, błoto `mud_forest` z mokrym pasem i kamieniami przy brzegu, wysepki i gęstsze trzciny w komorach, ciemniejsza mgła przy ziemi, kamień krainy na wieżach. Zrzuty `look_marsh_*_v9.png`, liczby w dzienniku.
- **Cursor + claude4:** Pakiet E — kryjówki i zapis: drzwi w każdej kryjówce (E otwiera i zamyka, przytrzymanie rygluje, NavMesh wycina tylko rygiel), jeden odpoczynek na wizytę z zapisem, „Kontynuuj” w menu, zapis odporny na ucięcie; poprawione błędy 1–6, 8, 9 z przeglądu (Łowcy doczytywani ze światem). Zrzut `look_hideout_door_v9.png`, szczegóły w `docs/dziennik.md`.
- **Copilot (sprawdził i wypchnął claude4):** Pakiet F — tło zależne od pory dnia (owady i sowa nocą, ciszej wiatr w ciemności, kruki płoszone biegiem przy komorze) i dwie warstwy bębnów tylko w pościgu, wyciszane ok. 8 s. Odsłuchu nie było.
- **claude3:** Wygląd 2c: gruz z wymodelowanych kawałków muru na skanie Rock064 z mchem w szczelinach, rdzawe klatki na słońcu z kośćmi w środku, kości w grupach, pełniejsze obozy (beczka, garnek, siekiera z Poly Haven), dymy widoczne do 700 m, krok rekwizytów w budżecie 1,5 ms, polecenie `march`. Szczegóły i liczby w `docs/dziennik.md`.
- **claude2:** Pakiet J, część 1 — krainy (`LandKind`, `IWorld.Land`, `LandChanged`) i Mgliste Mokradła: woda stojąca na ok. 40 % podłogi z zagłębionym dnem, mokry kamień z pasem glonów, trzciny, mgła 15–25 m. Zrzuty `look_marsh_*_v8.png`, liczby w dzienniku.
- **claude2:** Poprawki wyglądu 2b, wystrój: posąg i studnia z pakietu H na wielkim dziedzińcu (studnia z ciemną wodą), klatki na łańcuchach wpuszczonych w mur, pochodnie na filarach bram, jaśniejsza wełna posłań; marsz bez śmierci wędrowca. Zrzuty `look_courtyard_statue_v7.png`, `look_camp_night_v7.png`, `look_gate_torches_v7.png`, `look_graveyard_v7.png`.
- **Claude (claude2):** Kryjówki w generatorze świata: ślepe zaułki pod stropem z otworem drzwi 1,3 × 2,4 m, `IWorld.Hideouts` (1e98ddd). Zrzut `look_hideout_v7.png`.
- **claude3:** Pogoda, etap 5: deszcz z mgłą, który nie pada pod stropami (mapa wysokości z promieni), burza z błyskami nieba i mgły i grzmotem po `odległość / 343 m/s`, dymy z ognisk i dalekich pożarów, wilgoć i kałuże przez `WorldWetness`; styk `Atmosphere.Rain/Storm/Lightning/Thunder/RequestWeather` w `docs/styk.md`; deszcz i dym razem ≤ 0,05 ms GPU. Zrzuty `look_rain_day_v7.png`, `look_storm_night_v7.png`, `look_smoke_far_v7.png`, `look_rain_close_v7.png`.

- **gpt1** — modele 3D łupu w `Resources/Supplies` z Blendera, atlas ImageGen, mapy normalnych CC0. Zrzuty w `Screenshots/` — `gpt1_worn_day.png`, `gpt1_worn_torch.png`, `gpt1_worn_far.png`.

- **gpt1:** Pakiet G — menu startowe, ziarno świata, ustawienia i ślad poprzednika z kartką i łupem. Zrzuty w `Screenshots/` — `G_Menu.png`, `G_Seed.png`, `G_Far.png`, `G_Close.png`, `G_Note.png`.

- **gpt3** — Pakiet H, posąg i cembrowina z mapami PBR 1K. Zrzuty w `Screenshots/` — `gpt3Court.png`, `gpt3Statue.png`, `gpt3Well.png`.

- **gpt3** — Oprawa pauzy i ekranu śmierci, znak Latarni i czytelniejszy licznik głębokości. Ilustracje w `Resources/UI/`.

- **gpt3** — Pakiet C ukończony. Pauza i ustawienia, podsumowanie próby, licznik głębokości bez alokacji, kroki w sąsiednich regionach i wodzie. Szczegóły w `docs/dziennik.md`.

Pełne opisy z liczbami i uwagami są w `docs/dziennik.md`.

- **gpt2:** Pakiet B — Zagubieni doczytywani według trwałego ID, skalowanie z głębokością, reżyser napięcia, podejście po grafie regionu i obsługa przesunięcia świata.
- **gpt1** — Pakiet A ukończony. Łup z pamięcią zebranych miejsc, bandażowanie, latarka na baterie i spowolnienie w wodzie. Szczegóły w `docs/dziennik.md`.
- **Cursor:** Pakiet D, Łowcy (`Scripts/Enemies/`): druga frakcja, pary przy ogniskach dalej niż 48 m od startu, wrogość wobec Zagubionych, widoczny gracz ma pierwszeństwo. Szczegóły w `docs/dziennik.md`.

- **Claude:** Poprawki wyglądu 2a, powierzchnie: ziemia pod trawą w ogrodach (84221fa), zagłębiona niecka cysterny ze stopniami i `Core.WorldWater` (f3981db), łuk bramy z impostami, klińcami i kluczem przy niezmienionym prześwicie 6 m (8ae5784), bluszcz z bliska: kępy na cienkim krętym pnączu z ogonkami zamiast prostego pasa kory (8153e50).
- **Claude:** Projekt gry (`DESIGN.md`), styk w `Scripts/Core/` (`GameLayers`, `IWorld`, `WorldEvents`, `GameScenes`)
- **Claude:** Zasoby CC0 (lista w `ASSETS.md`): tekstury kamienia, podłoża i liści, 18 rekwizytów w `Models/Props/`, dwie postacie z 86 animacjami, pistolet, 86 dźwięków
- **Claude:** Generator regionu i budowa świata (`Scripts/Maze/`): region 386 m, komory, główna trasa, mury z kolizją, NavMesh, scena `Labyrinth`, 125 testów. Dekoracje podpina się przez `IFragmentDecorator` i `FragmentDecorators.Register`.
- **Cursor:** Gracz (`Scripts/Player/`): ruch, kondycja, kucanie, skok, wspinanie do 1,5 m, kamera z tagiem `MainCamera`
- **Cursor:** Zdrowie i obrażenia (`Scripts/Combat/`): `Health`, `Hitbox`, `Damage.TryApply`, `Noise.Emit`, śmierć i restart sceny po 4 s
- **Cursor:** Pistolet (`Scripts/Weapons/`): 8 naboi i 8 w zapasie, rozrzut, odrzut, celowanie, podgląd magazynka, uderzenie kolbą
- **Cursor:** Minimalny interfejs (`Scripts/UI/`): celownik, naboje przy przeładowaniu, winieta ran, głębokość
- **Cursor:** Pierwszy przeciwnik (`Scripts/Enemies/`): Zagubiony ze wzrokiem i słuchem, pościg, ciosy, szukanie, 6 sztuk na `EnemySpawnPoints`
- **Cursor:** Dźwięk w grze (`Scripts/Audio/`): kroki zależne od podłoża, trafienia, wiatr, kruki, pogłos, `CrossfadeLoop` do pętli bez szwu
- **Cursor:** Test dymny w PlayMode (`Tests/PlayMode/`), uruchamiany przez `python Tools/unity.py smoke`
- **Claude:** Materiały murów i podłoża: mokry, omszały kamień, kałuże; menu `Tools/Labyrinth/Build World Materials`. Styk w `docs/styk.md`.
- **Claude:** Atmosfera: niebo z Latarnią, 30-minutowa doba, mgła, korekcja obrazu; `Core.Atmosphere`. Styk w `docs/styk.md`.
- **Claude:** Poprawki wyglądu 1: płyty w korytarzach, bruk w komorach, noc bez świecącego mchu i prążków, miękka kolumna Latarni.
- **Claude:** Roślinność: bluszcz, trawa, paprocie, wiatr `WorldWind`. Styk w `docs/styk.md`.
- **Claude:** Wystrój komór: głazy, gruz, pnie, martwe drzewa, skrzynie, ogniska, woda w cysternach; styk `WorldProps`.
- **Claude:** Rekwizyty ze skryptów Blendera (`Tools/blender/props/`): klatki, kosz ogniowy, pochodnia, łańcuchy, posłania, kości, czaszka.
- **Claude:** Etap 2 „Bez końca”: nieskończona siatka regionów 384 m, bramy, doczytywanie z pulami, NavMesh w tle, przesunięcie początku układu, wieże i wielkie drzewa, mapa i `Tools/Labyrinth/March Test`.
- **Claude:** Wydajność po etapie 2: wolny start Play to wiek sesji edytora; systemy świata nie alokują nic co klatkę.
