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
