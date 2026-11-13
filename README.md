
# MoveBreak

WinFormsowy przypominacz o ruchu dla osób spędzających dużo czasu przy komputerze.

## Co jest w tej wersji

- dark mode only, paleta zgodna z Słówkuj
- domyślny cykl 30 min
- `+10 min` snooze, domyślnie maks. 2 razy na cykl
- 60 s przygotowania przed sesją (15–180 s) i 15 s przejścia między ćwiczeniami (5–60 s); `Zacznij teraz` pomija obie fazy
- ręczne `Trening teraz` uruchamia przygotowanie
- domyślnie 4 ćwiczenia po około minutę ruchu; czas przygotowania wydłuża całą sesję
- po 60 s licznik ćwiczenia zatrzymuje się na `00:00`; `Gotowe / następne` potwierdza zakończenie, a `Poprzednie` uruchamia poprzednie ćwiczenie od początku
- karta `Teraz` wraca do aktywnego ćwiczenia
- scheduler różnicuje wzorce ruchu, uwzględnia ukończenia z ostatnich 24 godzin i zmienia główny focus, gdy jest alternatywa
- 36 ćwiczeń w 3 poziomach trudności i 36 GIF-ów; ćwiczenia bez GIF-a pokazują komunikat o braku wizualizacji
- opcjonalne ćwiczenia na podłodze
- opcjonalne ćwiczenia przy ścianie
- lokalne animacje GIF działające offline; katalog w `Data/exercises.json`
- historia w SQLite: kliknięcie dnia na wykresie, tabela ćwiczeń w sesji i eksport JSON z zakresu wpisanego na stronie historii (obie daty włącznie)
- galeria 36 ćwiczeń z trudnością, typem, opisem i animacją, gdy jest dostępna; kliknięcie ćwiczenia w historii otwiera te same szczegóły
- statystyki tygodnia kalendarzowego i 30 dni, w tym ukończone ćwiczenia według wzorca
- zapis snooze, opóźnienia, ukończeń i minut ruchu
- średnie opóźnienie to średni czas od planowanej przerwy do startu rozpoczętych sesji; wcześniejszy start liczy się jako zero
- tray, powiadomienia i autostart
- dwa krótkie dźwięki oraz master volume 0–100%
- proste konfetti po ukończeniu
- automatyczny backup bazy, 7 ostatnich dni
- przygotowana kolumna `profile_id`, bez implementowania logowania/chmury

## Instalacja

Uruchom:

`setup.bat`

Skrypt:

1. sprawdza .NET 9 SDK,
2. jeśli go nie ma, instaluje `Microsoft.DotNet.SDK.9` przez WinGet,
3. przywraca pakiety NuGet,
4. publikuje aplikację jako `win-x64`, self-contained, single-file,
5. instaluje ją do `%LOCALAPPDATA%\Programs\MoveBreak`,
6. tworzy skrót w Menu Start,
7. uruchamia aplikację.

Po publikacji końcowy użytkownik nie potrzebuje osobnego runtime .NET.

## Dane

Baza:
`%LOCALAPPDATA%\MoveBreak\movebreak.db`

Backupy:
`%LOCALAPPDATA%\MoveBreak\backups`

Log błędów:
`%LOCALAPPDATA%\MoveBreak\logs`

Odinstalowanie aplikacji nie usuwa historii.

## Development

- `run-dev.bat` – uruchomienie z kodu
- `test.bat` – smoke testy katalogu, historii, schedulera, statystyk i przepływu sesji
- `build-release.bat` – self-contained publish do `out\publish`
- `uninstall.bat` – usuwa aplikację, zostawia dane

## Motyw

Najważniejsze tokeny:

- tło: `#0D0E0E`
- panel: `#181918`
- raised: `#1F2120`
- pole: `#141615`
- tekst: `#ECEDF4`
- accent: `#99E2B4`
- accent 2: `#88D4AB`
- good: `#88C58C`
- bad: `#E0787F`
- warm: `#DDB166`

Nie ma light mode, gradientów ani glow.

## Katalog ćwiczeń i animacje

`src/MoveBreak/Data/exercises.json` zawiera opisy ćwiczeń, źródła techniki i nazwy lokalnych GIF-ów. Plik trafia do katalogu aplikacji. Aby dodać ćwiczenie, dodaj wpis do JSON-a i uruchom aplikację ponownie. Animację umieść w `Assets/Exercises` i podaj `mediaFile` oraz `mediaSha256`. Pola `mediaSourceUrl`, `mediaAuthor` i `mediaLicense` opisują grafiki z zewnętrznych źródeł. Wpisy z `enabled: false` pozostają poza planami treningu. Pola `requiresFloor` i `requiresWall` podlegają ustawieniom sesji.

Każdy wpis ma wzorzec ruchu `pattern`; dla `Mobility` podaje także `mobilityRegion`. To kategorie doboru, nie pomiar pracy mięśni. W rankingu ukończenia mają wagę trudności 1, 2 lub 3. Uwzględniane są ukończone ćwiczenia z każdego statusu sesji. Starsza historia korzysta z katalogu, gdy brak w niej zapisanej kopii metadanych; nieznany klucz pozostaje w historii i eksporcie. Statystyki wzorców obejmują także przerwane sesje, a minuty ruchu dotyczą ukończonych sesji.

32 GIF-y powstały z dostarczonych klatek PNG, a cztery kolejne zostały dostarczone jako gotowe animacje. Dawne GIF-y zachowano w `src/MoveBreak/Assets/ExercisesLegacy`. Źródła opisuje [docs/EXERCISE_SOURCES.md](docs/EXERCISE_SOURCES.md).

`scripts/fetch-exercise-media.ps1` odtwarza GIF-y z Workout Guide z ImageMagick 7 w `PATH`. `scripts/publish.ps1` sprawdza aktywne pliki i ich SHA-256 przed publikacją. Instalacja działa bez pobierania grafik.

## Uwaga

To aplikacja do organizowania przerw ruchowych, nie narzędzie medyczne. Jeśli ćwiczenie powoduje ból, należy je przerwać.
