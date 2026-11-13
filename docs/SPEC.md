
# SPEC — MoveBreak 0.1

## Główny przepływ

### Start aplikacji
Program od razu zaczyna cykl `Work` z domyślnym czasem 30:00. Nie ma ekranu startowego.

### Work
Po odliczeniu programu następuje faza `GetReady`.

Użytkownik może:
- nacisnąć `Trening teraz` i rozpocząć 60-sekundowe przygotowanie,
- po nadejściu przerwy użyć snooze,
- zminimalizować program do traya.

### GetReady
Przed sesją domyślnie 60 sekund (15–180 s). Między ćwiczeniami domyślnie 15 sekund (5–60 s).

Dostępne:
- `Zacznij teraz` — pomija resztę timera,
- `+10 min` — wraca do Work po przypomnieniu z terminu, maksymalnie dwa razy domyślnie,
- `Pomiń sesję` — zapisuje przerwę jako pominiętą.

### Workout
Domyślnie 4 ćwiczenia po 60 sekund.

Każdy ekran pokazuje:
- nazwę,
- poziom,
- główny focus,
- sugerowaną liczbę powtórzeń / czas,
- krótki cue techniczny,
- lokalny GIF lub komunikat o braku wizualizacji,
- link do źródła techniki.

Po 60 sekundach licznik zatrzymuje się na `00:00`. `Gotowe / następne` zalicza ćwiczenie także przed końcem czasu. Przed następnym ćwiczeniem uruchamia przejście. `Zacznij teraz` pomija pozostały czas przejścia. `Poprzednie` wraca do poprzedniego ćwiczenia i uruchamia jego minutę od początku. Po ostatnim ćwiczeniu sesja kończy się bez kolejnego przejścia. Karta `Teraz` otwiera aktywny ekran treningu.
`Zakończ sesję` zapisuje sesję jako pominiętą/przerwaną.

### Complete
Krótki dźwięk + lekkie konfetti. Po 4 sekundach zaczyna się nowy cykl Work.

## Scheduler

Scheduler filtruje katalog według maksymalnej trudności i ustawień podłogi oraz ściany. Preferuje łatwy rozruch i zakończenie posturalne lub circulation. Pierwszy krok główny zmienia focus względem ostatniej ukończonej sesji z 24 godzin, gdy jest alternatywa. Ranking preferuje różne wzorce w planie, następnie mniejszą sumę wag wzorca i klucza w ostatnich 24 godzinach, dawniej wykonany klucz, niższą trudność i klucz w porządku ordinalnym. Wagi Easy, Medium i Hard wynoszą 1, 2 i 3. Historia obejmuje ukończone ćwiczenia także z sesji przerwanych. Wzorzec jest kategorią doboru, a nie pomiarem pracy mięśni. Katalog zawiera 36 ćwiczeń i 36 GIF-ów.

Fokusy:
- Legs
- Push
- Core
- Posterior
- Posture
- Circulation

Circulation nie jest traktowane jako ciężki focus i może wracać częściej.

## Historia

Dla każdej sesji zapisywane są:
- pierwotny termin,
- termin po snooze,
- liczba snooze,
- rozpoczęcie,
- zakończenie,
- status,
- focus,
- poziom,
- długość,
- ćwiczenia i ich kolejność.

Nowe rekordy przechowują kopię wzorca i trudności ćwiczenia. Starsze rekordy korzystają z katalogu; brak definicji daje wzorzec Unknown i nieznaną trudność. Migracja zachowuje historię i ustawienia.

Metryki:
- planowane sesje,
- ukończone,
- completion rate,
- snooze,
- średnie opóźnienie względem efektywnego terminu,
- minuty ruchu.
- ukończone ćwiczenia według wzorca, również z przerwanych sesji.

Tydzień oznacza tydzień kalendarzowy od ustawionego dnia. Zakres 30 dni obejmuje dzisiejszą datę. Minuty ruchu pochodzą z ukończonych sesji, a nie z długości zaplanowanych ćwiczeń.

## UI

Dark mode only.

Zasady:
- płaskie powierzchnie,
- małe promienie narożników,
- ciemne neutralne tła,
- zielony akcent,
- wysoki kontrast pól i tekstu,
- brak gradientów,
- brak neonowego glow,
- brak ozdobnych animacji poza krótkim konfetti.

## Przechowywanie danych

SQLite w `%LOCALAPPDATA%\MoveBreak`.
`profile_id` istnieje od pierwszej migracji, ale 0.1 używa jednego profilu `Default`.

## Brak funkcji w 0.1

Świadomie nie ma:
- logowania,
- synchronizacji chmurowej,
- kont internetowych,
- telemetryki,
- zdalnego API,
- automatycznej aktualizacji,
- AI do układania ćwiczeń.
