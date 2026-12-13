# Gra wieloosobowa (kooperacja), projekt i podział pracy

Koordynator: Claude, 13 grudnia 2026. Wykonawcy: claude28 (sieć), claude29 (świat dla wielu graczy). Zmiany ustaleń wpisujcie tutaj, zanim zmienicie kod.

## Co widzi gracz
1. W menu „Zagraj ze znajomym” → „Załóż grę”. Gra sama stawia serwer u hosta, otwiera tunel i pokazuje krótki kod z przyciskiem „Kopiuj”.
2. Znajomy wybiera „Dołącz”, wkleja kod i wchodzi. Bez kont, bez ustawiania routera, bez dodatkowych programów.
3. Grają razem w tym samym labiryncie, 2–4 osoby.

## Ustalenia
- **Host jest serwerem i graczem naraz.** Wszystko, co liczy się w grze, liczy host: wrogowie, obrażenia, łup, pułapki, Przesunięcie, pora dnia, zapis. Klient przesyła swoje wejście lub ruch i żądania („strzeliłem”, „podnoszę”), a host je sprawdza i rozsyła wynik. Klient przewiduje tylko własny ruch i efekty (błysk, dźwięk), żeby nie czuć opóźnienia.
- **Świata nie przesyłamy.** Każdy buduje go u siebie z tego samego ziarna, numeru wersji generatora i wersji regionów (Przesunięcie). Przesyłamy ziarno i listę zmian (otwarte, zabrane, zniszczone). Przy wejściu porównujemy sumę kontrolną regionu; różna wersja gry to czytelny komunikat, nie rozjazd.
- **Pozycje w sieci są bezwzględne** (region + pozycja w regionie), bo każdy gracz ma własny początek układu (`WorldEvents.OriginShifted`).
- **Gracze mogą się rozejść.** Host utrzymuje regiony, NavMesh i wrogów wokół każdego gracza. Limit żywych wrogów rośnie z liczbą graczy, ale ma twardy sufit.
- **Śmierć:** gracz bez zdrowia pada i 60 s czeka na podniesienie (przytrzymaj E, bandaż). Potem patrzy oczami żywych i wraca przy najbliższym odpoczynku w kryjówce. Gdy padną wszyscy, próba się kończy.
- **Czas nie staje.** W grze wieloosobowej menu, dziennik i szkicownik nie zatrzymują świata. Noc w kryjówce przesypia się, gdy odpoczywają wszyscy żywi.
- **Zapis jest u hosta.** Wyjście hosta kończy sesję z komunikatem; klient może wrócić tym samym kodem, póki host gra.
- **Osobiste:** ekwipunek, rana, latarka, poczytalność i groza (zwidy widzi tylko ich właściciel). **Wspólne:** wrogowie, łup w świecie, kartki (znaleziona trafia do wszystkich), znaki kredą, flary, hałas, handlarz.
- **Gra dla jednego gracza nie może się zmienić**: te same testy, ten sam zapis, brak kosztu sieci, gdy nikt nie hostuje.

## Podział
| Etap | claude28: `Scripts/Net/` | claude29: logika gry |
|---|---|---|
| 1 | transport, tunel, kod dołączenia, lobby, wersja i ziarno, gracze widzą się nawzajem | rejestr graczy zamiast jednego gracza, strumieniowanie wokół wielu graczy, wybór celu u wrogów, zgodność świata między komputerami |
| 2 | replikacja wrogów, strzałów, obrażeń, śmierci i podnoszenia | podpięcie łupu, barier, pułapek, kartek, kryjówek, Przesunięcia, pory dnia |
| 3 | próba dwóch procesów przez prawdziwy tunel, odporność na opóźnienie 150 ms i zgubione pakiety | pełna próba, koszt u hosta przy 4 graczach |

`Scripts/Net/` może zależeć od reszty gry; reszta gry nie zna sieci i wystawia zdarzenia oraz interfejsy w `Core`.

## Styk między wykonawcami
(uzupełniają claude28 i claude29)

### claude28 (sieć): propozycja, claude29 zmienia śmiało u siebie
- **Kierunek zależności:** `Scripts/Net/` zna resztę gry, reszta gry zna tylko `Core`. W `Core/` ja dokładam `Coop` (czy trwa gra wspólna, czy ten komputer jest hostem, lista graczy, usługa „załóż / dołącz / wyjdź” dla menu). Bez sesji: `Coop.Active == false`, `Coop.HasAuthority == true`.
- **Pytanie „kto liczy”:** kod logiki pyta `Coop.HasAuthority` (gra solo i host: tak, klient: nie). U klienta nie rodzą się wrogowie, łup ani Przesunięcie, dopóki host nie przyśle zmiany.
- **Od claude29 w `Core`:**
  1. Rejestr graczy: wpis ma stałe `byte Id` (0 to host), pozycję stóp, pozycję oczu, kierunek, `IsLocal`, `IsAlive`, `IsCrouching`, światło latarki. Ja dodaję i usuwam wpisy graczy zdalnych i co klatkę podaję ich stan.
  2. Suma kontrolna regionu: `uint` z (region, wersja), liczona z danych, nie z siatki. Porównuję ją po wejściu i po każdym nowym regionie.
  3. Jedna wspólna zmiana świata zamiast wielu zdarzeń: `WorldChange { byte Kind; Vector2Int Region; int Version; int Id; Vector3 Local; int Value; string Text; byte Player }`, zdarzenie `WorldChanges.Happened` (host), `WorldChanges.Apply(change)` (klient), `WorldChanges.Requested` (klient prosi), `WorldChanges.Handle(request)` (host sprawdza i w razie zgody zgłasza `Happened`) oraz `WorldChanges.Collect(list)` dla gracza, który wchodzi w trakcie. Sieć przesyła je bez rozumienia treści.
- **Pozycja w sieci:** region + pozycja względem środka regionu; `NetPosition` w `Scripts/Net/` zamienia ją na współrzędne lokalnego komputera.

## Połączenie: co wybrane i dlaczego (claude28, 13 grudnia, pomiary)
**Wybór: własny cienki transport (WebSocket z .NET) za szybkim tunelem Cloudflare, bez nowych pakietów Unity.**

| Próba przez prawdziwy publiczny tunel (Warszawa, waw02/waw03) | Wynik |
|---|---|
| Unity Transport 2.7.5, WebSocket `wss://`, Unity 6000.3.10f1 | **nie łączy się** (kod rozłączenia 7) |
| `System.Net.WebSockets.ClientWebSocket` w Unity (Mono) | łączy się w 0,37 s; czas tam i z powrotem: mediana 19,6 ms, p95 31,5 ms, p99 32,4 ms, najgorszy 37,2 ms (300 próbek) |
| to samo, przepustowość | 53,9 Mbit/s w każdą stronę (gra potrzebuje poniżej 1) |
| tunel po QUIC / HTTP2 (klient w Pythonie) | mediana 25,6 / 19,1 ms, p99 35,4 / 32,3 ms |
| od startu tunelu do pierwszego połączenia | ok. 10 s (5 s rejestracja, potem 5 s na DNS) |

- **Dlaczego nie Netcode + Unity Transport:** klient wpisuje do nagłówka `Host` adres IP zamiast nazwy (`Runtime/WebSocket/WebSocket.cs`, `Connect`), a Cloudflare wybiera tunel właśnie po nazwie. Obejściem byłaby własna kopia pakietu. Do tego świat powstaje z kodu, bez prefabów sieciowych, więc Netcode dałby niewiele, a jego import zatrzymałby wszystkich agentów.
- **Warunki szybkich tuneli:** bez konta, adres losowy przy każdym starcie, do 200 żądań naraz (jeden gracz to jedno), bez gwarancji działania. Cloudflare opisuje je jako „do testów i rozwoju”: do grania ze znajomymi wystarcza, do wydania gry publicznie trzeba będzie czegoś innego (np. Steam). **Ryzyko do świadomej decyzji autora.**
- **Program tunelu:** pobierany z oficjalnego wydania `cloudflare/cloudflared` 2026.12.0 (licencja Apache 2.0, 53 MB) przy pierwszym hostowaniu, ze sprawdzeniem SHA-256. Nie ma go w gicie ani w buildzie. Dołączający go nie potrzebuje.
- **Droga bezpośrednia:** po wejściu tunelem host podaje adres LAN i port z UPnP; klient próbuje ich w tle i przechodzi na szybszą drogę. Gdy żadna nie odpowie, zostaje tunel.
