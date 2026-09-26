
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
Domyślnie 60 sekund.

Dostępne:
- `Zacznij teraz` — pomija resztę timera,
- `+10 min` — wraca do Work, maksymalnie dwa razy domyślnie,
- `Pomiń sesję` — zapisuje przerwę jako pominiętą.

### Workout
Domyślnie 4 ćwiczenia po 60 sekund.

Każdy ekran pokazuje:
- nazwę,
- poziom,
- główny focus,
- sugerowaną liczbę powtórzeń / czas,
- krótki cue techniczny,
- lokalny GIF,
- link do źródła techniki.

Po 60 sekundach licznik zatrzymuje się na `00:00`. `Gotowe / następne` zalicza ćwiczenie także przed końcem czasu. Przed następnym ćwiczeniem uruchamia przygotowanie. `Zacznij teraz` pomija pozostały czas przygotowania. `Poprzednie` wraca do poprzedniego ćwiczenia i uruchamia jego minutę od początku. Po ostatnim ćwiczeniu sesja kończy się bez kolejnego przygotowania. Karta `Teraz` otwiera aktywny ekran treningu.
`Zakończ sesję` zapisuje sesję jako pominiętą/przerwaną.

### Complete
Krótki dźwięk + lekkie konfetti. Po 4 sekundach zaczyna się nowy cykl Work.

## Scheduler

Cele:
1. zawsze rozpocząć od lekkiego ruchu/circulation,
2. nie powtarzać tej samej głównej grupy w dwóch kolejnych ukończonych sesjach,
3. preferować focus, który był dziś używany rzadziej,
4. unikać ostatnio wykonywanych konkretnych ćwiczeń,
5. respektować maksymalny poziom trudności,
6. respektować ustawienia dotyczące ćwiczeń na podłodze i przy ścianie,
7. kończyć lżejszym ruchem albo elementem posturalnym.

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

Metryki:
- planowane sesje,
- ukończone,
- completion rate,
- snooze,
- średnie opóźnienie względem efektywnego terminu,
- minuty ruchu.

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
