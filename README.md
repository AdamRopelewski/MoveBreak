# MoveBreak

[English](#english) | [Polski](#polski)

---

## English

A lightweight Windows desktop app (WPF, .NET 10) that reminds you to take short movement breaks while working at a computer.

### Install

MoveBreak is packaged as a self-contained **MSIX** application for Windows 10/11 (x64) — includes the .NET 10 runtime and requires no separate .NET installation.

- **Microsoft Store:** search for **Move Break** in Microsoft Store for one-click install and automatic updates.
- **Data safety:** uninstalling or updating never deletes your history in `%LOCALAPPDATA%\MoveBreak`.

### Features

- **Dark-mode desktop UI** with system tray integration, notifications, autostart (`StartupTask`), audio cues (master volume 0–100%), and completion confetti.
- **Flexible break cycles:** default 30-minute interval, `+10 min` snooze (default max 2 per cycle), configurable prep countdown (default 60 s, 15–180 s) and between-exercise transitions (default 15 s, 5–60 s), plus instant skip (`Zacznij teraz`).
- **Guided sessions:** default 4 exercises (~1 minute each) with manual completion (`Gotowe / następne`) and `Poprzednie` to restart the previous exercise.
- **Smart exercise scheduler:** balances movement patterns, accounts for exercises completed in the last 24 hours, varies primary focus, and respects optional floor/wall toggles.
- **36 built-in exercises** across 3 difficulty levels with local offline GIF animations and a browsable exercise gallery.
- **Local SQLite history & stats:** clickable daily chart, per-session exercise breakdown, calendar-week and 30-day stats (including pattern distribution, completions, snoozes, average delay, and movement minutes), JSON export for custom date ranges, and automatic rolling 7-day database backups.

### Data Location

- Database: `%LOCALAPPDATA%\MoveBreak\movebreak.db`
- Automatic backups: `%LOCALAPPDATA%\MoveBreak\backups`
- Error logs: `%LOCALAPPDATA%\MoveBreak\logs`
- Optional custom catalog: `%LOCALAPPDATA%\MoveBreak\exercises.json` (and optional custom GIFs in `%LOCALAPPDATA%\MoveBreak\Assets\Exercises`)

### Building from Source

Requires Windows 10/11 x64, [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), and Windows SDK (`makeappx.exe`) for MSIX packaging:

- `run-dev.bat` — run directly from source
- `test.bat` — run smoke tests (catalog, history, scheduler, stats, session flow)
- `build-msix.bat` — build self-contained MSIX package into `out\msix`

### Privacy & Disclaimer

MoveBreak is 100% offline and collects no data — see [PRIVACY.md](PRIVACY.md).
MoveBreak is a movement-break organizer, not a medical tool. Stop any exercise immediately if it causes pain.

---

## Polski

Lekka aplikacja desktopowa na Windows (WPF, .NET 10), która przypomina o krótkich przerwach na ruch podczas pracy przy komputerze.

### Instalacja

MoveBreak jest dystrybuowany jako samodzielna paczka **MSIX** dla Windows 10/11 (x64) — zawiera wbudowane środowisko .NET 10 i nie wymaga osobnej instalacji .NET.

- **Microsoft Store:** wyszukaj **Move Break** w Microsoft Store, aby zainstalować aplikację jednym kliknięciem z automatycznymi aktualizacjami.
- **Bezpieczeństwo danych:** aktualizacja ani odinstalowanie nie usuwa historii z `%LOCALAPPDATA%\MoveBreak`.

### Funkcje

- **Ciemny interfejs** z ikoną w trayu, powiadomieniami, autostartem (`StartupTask`), krótkimi dźwiękami (głośność 0–100%) i konfetti po ukończeniu sesji.
- **Elastyczny cykl przerw:** domyślnie co 30 min, drzemka `+10 min` (domyślnie maks. 2 razy na cykl), konfigurowalne przygotowanie (domyślnie 60 s, zakres 15–180 s) oraz przejścia między ćwiczeniami (domyślnie 15 s, zakres 5–60 s), z opcją pominięcia (`Zacznij teraz`).
- **Prowadzone sesje:** domyślnie 4 ćwiczenia po ok. minutę ruchu, ręczne potwierdzanie ukończenia (`Gotowe / następne`) oraz `Poprzednie` uruchamiające poprzednie ćwiczenie od początku.
- **Inteligentny dobór ćwiczeń:** różnicuje wzorce ruchu, uwzględnia ukończenia z ostatnich 24 godzin, zmienia główny focus i respektuje opcjonalne ćwiczenia na podłodze oraz przy ścianie.
- **36 wbudowanych ćwiczeń** w 3 poziomach trudności z lokalnymi animacjami GIF (działają offline) i galerią podglądu.
- **Lokalna historia w SQLite i statystyki:** klikalny wykres dzienny, tabela ćwiczeń w sesji, statystyki tygodnia kalendarzowego i 30 dni (w tym wzorce ruchu, ukończenia, snooze, średnie opóźnienie i minuty ruchu), eksport JSON dla wybranego zakresu dat oraz automatyczny backup bazy z ostatnich 7 dni.

### Dane aplikacji

- Baza danych: `%LOCALAPPDATA%\MoveBreak\movebreak.db`
- Backupy: `%LOCALAPPDATA%\MoveBreak\backups`
- Logi błędów: `%LOCALAPPDATA%\MoveBreak\logs`
- Opcjonalny własny katalog ćwiczeń: `%LOCALAPPDATA%\MoveBreak\exercises.json` (oraz własne GIF-y w `%LOCALAPPDATA%\MoveBreak\Assets\Exercises`)

### Budowanie ze źródeł

Wymaga Windows 10/11 x64, [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) oraz Windows SDK (`makeappx.exe`) do budowania paczki MSIX:

- `run-dev.bat` — uruchomienie z kodu
- `test.bat` — smoke testy katalogu, historii, schedulera, statystyk i przepływu sesji
- `build-msix.bat` — budowa paczki MSIX do `out\msix`

### Prywatność i uwaga

MoveBreak działa w 100% offline i nie zbiera żadnych danych — szczegóły w [PRIVACY.md](PRIVACY.md).
To aplikacja do organizowania przerw ruchowych, nie narzędzie medyczne. Jeśli ćwiczenie powoduje ból, należy je przerwać.
