# MoveBreak

[English](#english) | [Polski](#polski)

---

## English

A lightweight Windows desktop app (WinForms, .NET 9) that reminds you to take short movement breaks while working at a computer.

### Download & Install

1. Download the latest `MoveBreak-Setup-<version>.exe` from [GitHub Releases](https://github.com/AdamRopelewski/MoveBreak/releases/latest).
2. Run the installer.

- **Self-contained (Windows x64):** includes the .NET 9 runtime — no separate .NET installation required.
- **Per-user install:** installs to `%LOCALAPPDATA%\Programs\MoveBreak` without administrator privileges.
- **Safe upgrades & uninstall:** preserves a customized `Data/exercises.json` during updates and never deletes your history in `%LOCALAPPDATA%\MoveBreak`.
- **Windows SmartScreen:** the installer is not code-signed, so Windows may show a warning on first launch (*More info* → *Run anyway*).

### Features

- **Dark-mode desktop UI** with system tray integration, notifications, autostart, audio cues (master volume 0–100%), and completion confetti.
- **Flexible break cycles:** default 30-minute interval, `+10 min` snooze (default max 2 per cycle), configurable prep countdown (default 60 s, 15–180 s) and between-exercise transitions (default 15 s, 5–60 s), plus instant skip (`Zacznij teraz`).
- **Guided sessions:** default 4 exercises (~1 minute each) with manual completion (`Gotowe / następne`) and `Poprzednie` to restart the previous exercise.
- **Smart exercise scheduler:** balances movement patterns, accounts for exercises completed in the last 24 hours, varies primary focus, and respects optional floor/wall toggles.
- **36 built-in exercises** across 3 difficulty levels with local offline GIF animations and a browsable exercise gallery.
- **Local SQLite history & stats:** clickable daily chart, per-session exercise breakdown, calendar-week and 30-day stats (including pattern distribution, completions, snoozes, average delay, and movement minutes), JSON export for custom date ranges, and automatic rolling 7-day database backups.

### Data Location

- Database: `%LOCALAPPDATA%\MoveBreak\movebreak.db`
- Automatic backups: `%LOCALAPPDATA%\MoveBreak\backups`
- Error logs: `%LOCALAPPDATA%\MoveBreak\logs`

### Customizing Exercises

`Data/exercises.json` (in the install directory) defines exercise descriptions, tags (`pattern`, `mobilityRegion`, `requiresFloor`, `requiresWall`, `enabled`), and local GIF references (`mediaFile`, `mediaSha256` inside `Assets/Exercises`). Edit the file and restart MoveBreak to apply changes.

### Building from Source

Requires Windows x64 and the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0):

- `run-dev.bat` — run directly from source
- `test.bat` — run smoke tests (catalog, history, scheduler, stats, session flow)
- `build-release.bat` — build self-contained publish into `out\publish`
- `setup.bat` — install .NET 9 SDK via WinGet (if missing), publish, and install locally
- `uninstall.bat` — remove local installation while keeping history data

### Disclaimer

MoveBreak is a movement-break organizer, not a medical tool. Stop any exercise immediately if it causes pain.

---

## Polski

Lekka aplikacja desktopowa na Windows (WinForms, .NET 9), która przypomina o krótkich przerwach na ruch podczas pracy przy komputerze.

### Pobieranie i instalacja

1. Pobierz najnowszy plik `MoveBreak-Setup-<wersja>.exe` z zakładki [GitHub Releases](https://github.com/AdamRopelewski/MoveBreak/releases/latest).
2. Uruchom instalator.

- **Self-contained (Windows x64):** zawiera wbudowane środowisko .NET 9 — nie wymaga osobnej instalacji .NET.
- **Instalacja per-user:** instaluje się w `%LOCALAPPDATA%\Programs\MoveBreak` bez uprawnień administratora.
- **Bezpieczne aktualizacje i deinstalacja:** przy aktualizacji zachowuje ręcznie edytowany plik `Data/exercises.json`, a przy odinstalowaniu nie usuwa historii z `%LOCALAPPDATA%\MoveBreak`.
- **Windows SmartScreen:** instalator nie jest podpisany certyfikatem, więc przy pierwszym uruchomieniu Windows może wyświetlić ostrzeżenie (*Więcej informacji* → *Uruchom mimo to*).

### Funkcje

- **Ciemny interfejs** z ikoną w trayu, powiadomieniami, autostartem, krótkimi dźwiękami (głośność 0–100%) i konfetti po ukończeniu sesji.
- **Elastyczny cykl przerw:** domyślnie co 30 min, drzemka `+10 min` (domyślnie maks. 2 razy na cykl), konfigurowalne przygotowanie (domyślnie 60 s, zakres 15–180 s) oraz przejścia między ćwiczeniami (domyślnie 15 s, zakres 5–60 s), z opcją pominięcia (`Zacznij teraz`).
- **Prowadzone sesje:** domyślnie 4 ćwiczenia po ok. minutę ruchu, ręczne potwierdzanie ukończenia (`Gotowe / następne`) oraz `Poprzednie` uruchamiające poprzednie ćwiczenie od początku.
- **Inteligentny dobór ćwiczeń:** różnicuje wzorce ruchu, uwzględnia ukończenia z ostatnich 24 godzin, zmienia główny focus i respektuje opcjonalne ćwiczenia na podłodze oraz przy ścianie.
- **36 wbudowanych ćwiczeń** w 3 poziomach trudności z lokalnymi animacjami GIF (działają offline) i galerią podglądu.
- **Lokalna historia w SQLite i statystyki:** klikalny wykres dzienny, tabela ćwiczeń w sesji, statystyki tygodnia kalendarzowego i 30 dni (w tym wzorce ruchu, ukończenia, snooze, średnie opóźnienie i minuty ruchu), eksport JSON dla wybranego zakresu dat oraz automatyczny backup bazy z ostatnich 7 dni.

### Dane aplikacji

- Baza danych: `%LOCALAPPDATA%\MoveBreak\movebreak.db`
- Backupy: `%LOCALAPPDATA%\MoveBreak\backups`
- Logi błędów: `%LOCALAPPDATA%\MoveBreak\logs`

### Własne ćwiczenia

Plik `Data/exercises.json` w katalogu aplikacji zawiera opisy ćwiczeń, metadane (`pattern`, `mobilityRegion`, `requiresFloor`, `requiresWall`, `enabled`) oraz nazwy lokalnych GIF-ów z `Assets/Exercises` (`mediaFile`, `mediaSha256`). Po edycji uruchom aplikację ponownie.

### Budowanie ze źródeł

Wymaga Windows x64 oraz [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0):

- `run-dev.bat` — uruchomienie z kodu
- `test.bat` — smoke testy katalogu, historii, schedulera, statystyk i przepływu sesji
- `build-release.bat` — publikacja self-contained do `out\publish`
- `setup.bat` — instaluje .NET 9 SDK przez WinGet (jeśli brak), publikuje i instaluje lokalnie
- `uninstall.bat` — usuwa aplikację, zostawia dane

### Uwaga

To aplikacja do organizowania przerw ruchowych, nie narzędzie medyczne. Jeśli ćwiczenie powoduje ból, należy je przerwać.
