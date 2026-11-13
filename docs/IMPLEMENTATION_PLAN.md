# MoveBreak: plan wdrożenia doboru ćwiczeń

Status: plan zatwierdzonego zakresu. Kod aplikacji pozostaje bez zmian na etapie pisania tego dokumentu.

## Prompt do przekazania modelowi

```text
Wykonaj plan z docs/IMPLEMENTATION_PLAN.md w repozytorium MoveBreak.
Przeczytaj cały dokument. Wdrażaj kroki po kolei. Każdy krok ma bramkę
ukończenia: spełnij ją przed rozpoczęciem następnego kroku.
Traktuj sekcję „Kontrakt” jako decyzje produktowe. Rozwiązuj wybory
implementacyjne w ramach tego kontraktu. Przy sprzeczności z kodem sprawdź
wywołania i testy. Jeśli kontrakt wymaga zmiany, opisz problem użytkownikowi.
Zachowaj zastane zmiany użytkownika. Pracuj na bazach testowych w katalogu
tymczasowym. Zachowaj historię i ustawienia z poprzedniej wersji.
Po każdym kroku dopisz w dzienniku na końcu dokumentu wynik weryfikacji.
Po wznowieniu pracy sprawdź kod i wyniki, zanim uznasz wpis za wykonany.
Wykonaj implementację, testy i publikację lokalną. Instalację i uruchamianie
na danych użytkownika pozostaw poza tą pracą. Bez generowania GIF-ów.
Bez commitowania, pushowania i tworzenia PR. Na końcu podaj wynik,
ograniczenia weryfikacji oraz osobno polecenia git add i git commit -m
z wiadomością po angielsku. Polecenia mają obejmować wyłącznie pliki zadania.
```

## Kontrakt

- Cel: przerwy od siedzenia, różnicowanie wzorców ruchu i ograniczenie powtórzeń. To reguły doboru, bez deklaracji leczenia i wykrywania przeciążenia.
- Zakres: przejścia, metadane ćwiczeń, cztery pozycje katalogu, historia dla schedulera, scheduler, statystyki wzorców, dokumentacja i testy.
- Poza zakresem: GIF-y, kalorie, ankieta wysiłku, automatyczna progresja, sprzęt treningowy, konta, chmura i przebudowa interfejsu.
- Trudność zostaje intensywnością umowną: `Easy=1`, `Medium=2`, `Hard=3`. Waga służy rankingowi. Interfejs nadal mówi „trudność”.
- `MaxDifficulty` pozostaje limitem. Wybranie Hard dopuszcza Easy i Medium.
- Przygotowanie przed sesją: domyślnie 60 s, zakres 15–180 s. Przejście między ćwiczeniami: domyślnie 15 s, zakres 5–60 s. Obie fazy mają przycisk „Zacznij teraz”.
- Czas ćwiczenia pozostaje równy 60 s. `WorkoutMinutes` nadal oznacza 3–6 ćwiczeń. Potwierdzenie przed końcem minuty zalicza ćwiczenie. Cofnięcie resetuje poprzednie ćwiczenie.
- Scheduler działa deterministycznie. Zachowuje filtry podłogi i ściany oraz zakaz powtarzania klucza w jednej sesji.
- Historia schedulera obejmuje ukończone ćwiczenia z ostatnich 24 godzin, także z sesji aktywnych, pominiętych i przerwanych. Decyduje stan rekordu ćwiczenia.
- Statystyki liczą ukończone ćwiczenia według wzorca. Czas ruchu nadal pochodzi z metryki sesji. Wzorzec to kategoria aplikacji, a nie pomiar pracy mięśnia.
- `focus` pozostaje w planie, historii i interfejsie. Nowy ranking korzysta z wzorców. Dotychczasowa reguła zmiany głównego focusu zostaje zachowana tam, gdzie istnieje alternatywa.
- Każde rozszerzenie bazy zachowuje rekordy, klucze, ustawienia i historię. Migracja działa przy kolejnym uruchomieniu.

## 0. Ustal punkt startu

Przeczytaj instrukcje repozytorium i sprawdź `git status --short`. Zapisz zastane zmiany w dzienniku. Część plików projektu może być poza indeksem Git; to stan użytkownika.

Przeczytaj:

- `src/MoveBreak/Services/{AppSettings,ExerciseCatalog,WorkoutScheduler,Database}.cs`;
- `src/MoveBreak/Models/ExerciseDefinition.cs`;
- `src/MoveBreak/Forms/MainForm.cs`, zwłaszcza `EnterReady`, `BeginWorkout`, `AdvanceExercise`, `PreviousExercise`, `UpdateUi`, `SaveSettings`, historię i eksport;
- `tests/MoveBreak.SmokeTests/{Program,HistorySmoke}.cs`;
- `scripts/publish.ps1`, `README.md`, `docs/{SPEC,ASSUMPTIONS,EXERCISE_SOURCES}.md`.

Uruchom z katalogu repozytorium:

```powershell
dotnet build MoveBreak.sln -c Release
dotnet run --project tests/MoveBreak.SmokeTests/MoveBreak.SmokeTests.csproj -c Release
```

Projekt testowy jest programem konsolowym. `dotnet test` nie zastępuje jego uruchomienia. Każdy nowy zestaw smoke testów wywołaj z `Program.cs`, zanim program zdecyduje o kodzie wyjścia.

**Bramka:** zapisane wyniki obu poleceń oraz lista zastanych zmian. Błąd środowiska opisany z treścią polecenia i komunikatu. Błąd istniejący przed pracą odróżniony od regresji.

## 1. Rozdziel przygotowanie i przejście

Pliki: `AppSettings.cs`, `MainForm.cs`, testy ustawień/faz.

1. Zachowaj `ReadySeconds` oraz klucz `ready_seconds` dla przygotowania przed sesją. To usuwa potrzebę przepisywania ustawienia użytkownika.
2. Dodaj `TransitionSeconds`, domyślnie 15, zakres 5–60, klucz `transition_seconds`. Brak klucza przy wczytaniu daje 15. Zastosuj `Math.Clamp`, jak przy innych ustawieniach.
3. Dodaj pole w ustawieniach: „Przerwa między ćwiczeniami”. Opis dotychczasowego pola ogranicz do przygotowania przed sesją. Podłącz odczyt i zapis obu pól.
4. W `EnterReady` wybieraj czas na podstawie `_readyForNextExercise`: true oznacza przejście; false oznacza przygotowanie przed sesją.
5. Zapisz długość rozpoczętej fazy w polu, np. `_readyPhaseSeconds`. Używaj jej przy ustawianiu `_phaseEndsAt` oraz obliczaniu postępu w `UpdateUi`. Zmiana ustawień w trakcie fazy zachowuje rozpoczęte odliczanie.
6. Dźwięk przypomnienia odtwarzaj przy przygotowaniu przed sesją. Przejście między ćwiczeniami korzysta z timera bez kolejnego dźwięku „czas na przerwę”. Zachowaj snooze wyłącznie dla przypomnienia wynikającego z terminu.
7. Sprawdź tekst powiadomienia. Obecne „za minutę” zastąp tekstem wynikającym z ustawienia.

Weryfikacja: nowa baza daje 60/15; stara z `ready_seconds=90` daje 90/15; zapis 75/20 wraca jako 75/20; wartości spoza zakresu są ograniczane. Przejście korzysta z 20 s, start sesji z 75 s. Postęp obu faz dochodzi do końca. Start ręczny i po snooze używają przygotowania przed sesją.

**Bramka:** build i smoke testy przechodzą. Reguła wyboru czasu ma test bez czekania na timer. Kontrola wywołań potwierdza użycie tej reguły w timerze i pasku postępu.

## 2. Dodaj metadane wzorców

Pliki: `ExerciseDefinition.cs`, `ExerciseCatalog.cs`, `Data/exercises.json`, testy katalogu.

Dodaj enum `MovementPattern`: `Unknown`, `Locomotion`, `CalfRaise`, `Squat`, `Lunge`, `Hinge`, `Push`, `Pull`, `Core`, `Scapular`, `Mobility`, `ArmMovement`.

Dodaj enum `MobilityRegion`: `None`, `Shoulder`, `Thoracic`, `Hip`.

Do definicji ćwiczenia dodaj `Pattern` i `MobilityRegion`. Umieść argumenty na końcu konstruktora rekordu z wartościami domyślnymi `Unknown` i `None`, żeby zachować kompilację istniejących wywołań. JSON dostaje pola `pattern` i `mobilityRegion`. Czytnik wymaga `pattern` z wartością inną niż `Unknown`. Region jest opcjonalny i domyślnie równy `None`.

`Unknown` służy historii i danym testowym. Błędny wzorzec w katalogu jest błędem wpisu. Stosuj dotychczasowy mechanizm logowania i zbierania błędów. Dla `Mobility` wymagaj regionu innego niż `None`; dla pozostałych wzorców wymagaj `None`.

Przypisz wszystkie 32 istniejące klucze według tabeli. Zachowaj pozostałe pola i pliki mediów.

| Klucze | Pattern | MobilityRegion |
|---|---|---|
| march_in_place, side_steps, high_knees_low_impact, step_back | Locomotion | None |
| calf_raise, single_leg_calf_raise | CalfRaise | None |
| sit_to_stand, bodyweight_squat, wall_sit, squat_calf_raise, squat_knee_drive | Squat | None |
| reverse_lunge, split_squat, walking_lunge, forward_lunge, lateral_lunge | Lunge | None |
| hip_hinge, good_morning | Hinge | None |
| wall_pushup, desk_pushup, pushup, pike_pushup, scapular_pushup | Push | None |
| desk_plank, standing_knee_drive, plank, mountain_climber, plank_shoulder_tap | Core | None |
| shoulder_blade_squeeze | Scapular | None |
| wall_slides, shoulder_stretch | Mobility | Shoulder |
| arm_circles | ArmMovement | None |

To klasyfikacja doboru. Ruch złożony ma jeden wzorzec główny. Zachowaj `IsCirculation` i `IsPosture`: określają rolę w planie niezależnie od wzorca. `Pull` pozostaje dostępny w modelu; obecny katalog może mieć zero takich ćwiczeń. Ściąganie łopatek pozostaje `Scapular`.

**Bramka:** wszystkie dotychczasowe wpisy wczytują się; każdy ma wzorzec; test odrzuca brak/błędny wzorzec oraz niespójny region. Istniejące GIF-y nadal przechodzą kontrolę klatek i SHA-256.

## 3. Dodaj cztery ćwiczenia bez animacji

Pliki: `exercises.json`, `docs/EXERCISE_SOURCES.md`, testy katalogu.

Źródła techniki sprawdzone przy pisaniu planu 2026-11-13. Otwórz je przed pisaniem instrukcji. To źródła ruchu; poziom i przypisanie do focusu są decyzjami aplikacji.

| Key / nazwa | Focus / trudność | Pattern / region | Podłoga / ściana | Rola i źródło |
|---|---|---|---|---|
| bird_dog / Bird dog | Posterior / Medium | Core / None | tak / nie | IsCirculation=false, IsPosture=false; [ACE Bird-dog](https://www.acefitness.org/resources/everyone/exercise-library/14/bird-dog/) |
| seated_thoracic_rotation / Rotacja tułowia na krześle | Posture / Easy | Mobility / Thoracic | nie / nie | IsCirculation=false, IsPosture=true; [NHS Sitting exercises, Upper-body twist](https://www.nhs.uk/live-well/exercise/sitting-exercises/) |
| seated_hip_march / Unoszenie kolan na krześle | Core / Easy | Core / None | nie / nie | IsCirculation=false, IsPosture=false; [NHS Sitting exercises, Hip marching](https://www.nhs.uk/live-well/exercise/sitting-exercises/) |
| kneeling_hip_flexor_stretch / Rozciąganie przodu biodra w klęku | Posture / Easy | Mobility / Hip | tak / nie | IsCirculation=false, IsPosture=true; [Kent NHS Stretching exercises, Hip flexors](https://www.kentcht.nhs.uk/leaflet/stretching-exercises/) |

Napisz własne instrukcje po polsku. Bird dog: podpór na dłoniach i kolanach, unoszenie przeciwnej ręki i nogi, utrzymanie pozycji tułowia, zmiana stron. Rotacja: stopy na podłodze, biodra w miejscu, obrót tułowia w obie strony. Marsz na krześle: naprzemienne unoszenie kolan. Rozciąganie biodra: klęk wykroczny, przesunięcie bioder, zmiana strony. Dla ruchów na krześle wskaż krzesło bez kółek. Szczegóły sprawdź w źródłach.

Pole `suggested`: opis ruchu lub zmiany stron w czasie minuty, bez wymogu realizacji całej serii ze źródła w 60 s. Zegar pozostaje wskazówką aplikacji. Instrukcja ma być wystarczająca bez obrazka.

Nowe wpisy mają `enabled=true`. Pomiń pola mediów i SHA; obecny czytnik odrzuca pusty string w polu opcjonalnym. Dodaj źródła do dokumentacji. Zachowaj obsługę komunikatu o braku wizualizacji w treningu i galerii.

Testy i `publish.ps1` już pomijają wpis bez `mediaFile`. Zachowaj to zachowanie. Dodaj regresję: wpis bez mediów wczytuje się; wpis wskazujący brakujący GIF nadal powoduje wykrycie błędu przez testy/publikację. Usuń założenia o stałej liczbie ćwiczeń, jeśli występują. Docelowo: 36 ćwiczeń i 32 istniejące GIF-y.

**Bramka:** 36 wpisów ładuje się bez błędów. Cztery nowe mają źródło i instrukcję. Wszystkie istniejące hashe mediów pozostają zgodne. Brak nowych plików graficznych i bibliotek mediów.

## 4. Zapisz metadane ćwiczenia w historii

Pliki: `Database.cs`, modele historii, testy migracji i historii.

1. Dodaj do `workout_exercises` kolumny nullable: `movement_pattern TEXT`, `exercise_difficulty INTEGER`. To kopia metadanych z momentu utworzenia planu w bazie.
2. Dla nowej bazy uwzględnij je w `CREATE TABLE`. Dla istniejącej odczytaj `PRAGMA table_info(workout_exercises)` i wykonaj `ALTER TABLE ... ADD COLUMN` tylko dla brakujących kolumn. Użyj transakcji dla migracji. Nazwy kolumn są stałymi kodu.
3. W `BeginSession` zapisuj `step.Exercise.Pattern` i `step.Exercise.Difficulty` przy każdym ćwiczeniu. Trudność sesji przechowuje limit użytkownika, więc źródłem trudności ćwiczenia jest katalog.
4. Odczyty rozszerz o nowe pola. Utwórz jedną funkcję rozstrzygania metadanych: poprawna kopia w rekordzie, potem katalog po kluczu, potem `Unknown` i trudność nieznana. Każde pole rozstrzygaj osobno. Ten sam mechanizm wykorzystaj w schedulerze i statystykach.
5. Starą historię pozostaw w bazie. Odczyt może użyć katalogu, ale nie zapisuje przypuszczonych metadanych do starych rekordów. Dla nieznanego klucza zachowaj rekord w historii i eksporcie.

Test migracji utwórz na bazie z dawnym schematem, a nie na bazie utworzonej przez nowe `Initialize`. Wstaw ustawienie, sesję i ćwiczenie, uruchom migrację dwukrotnie, sprawdź zachowanie identyfikatorów, wartości i liczby rekordów. Osobno sprawdź nową bazę.

**Bramka:** oba warianty bazy działają. Nowy rekord zachowuje metadane po zmianie/usunięciu definicji z puli testowej. Stary znany klucz ma fallback, nieznany ma `Unknown` i nadal wyświetla historię.

## 5. Zbuduj odczyt historii ostatnich 24 godzin

Pliki: `Database.cs`, model wpisu historii doboru, testy bazy.

Dodaj metodę przyjmującą `DateTimeOffset now`. Zwracaj rekordy ćwiczeń wraz z metadanymi, kluczem, identyfikatorem sesji i czasem ukończenia.

Warunki:

- `profile_id=1`, `completed=1`, `skipped=0`, `completed_at` ma wartość;
- czas ukończenia należy do `[now.AddHours(-24), now]`, obie granice włącznie;
- status sesji pozostaje dowolny;
- porządek: czas ukończenia malejąco, potem ID ćwiczenia malejąco.

Daty w bazie to tekst ISO z offsetem. Porównanie tekstów ani `substr(...,1,10)` nie ustala okna 24 h. Użyj `julianday` z parametrami ISO albo parsowania do `DateTimeOffset` i porównania momentów. Przy sortowaniu także porównuj momenty. Przy testach granic uwzględnij precyzję wybranego mechanizmu.

Oddzielnie odczytaj focus ostatniej ukończonej sesji w tym samym oknie, według `completed_at`, z ID jako rozstrzygnięciem remisu. Ten odczyt służy zachowaniu rotacji głównego focusu. Ćwiczenia do rankingu nadal pochodzą z wszystkich statusów sesji.

Waga ukończenia = liczbowa wartość trudności ćwiczenia. Zsumuj ją według wzorca i klucza. Znany wzorzec bez znanej trudności dostaje wagę 1; `Unknown` pomiń w bilansie wzorców. Klucz i jego ostatnie wykonanie zachowaj również dla `Unknown`.

Testy: rekord dokładnie na obu granicach, 1 s przed oknem, przyszłość, przejście przez północ, dwa offsety dla tego samego momentu, ukończone ćwiczenie w przerwanej sesji, pominięte ćwiczenie, reset przez `MarkExerciseStarted`. Dwa odczyty z tym samym `now` dają ten sam wynik.

**Bramka:** wszystkie przypadki przechodzą na bazie tymczasowej. Metoda nie korzysta z zegara systemowego ukrytego w środku. Odczyt rankingu nie wywołuje metod `*Today`.

## 6. Zastąp reguły doboru schedulera

Pliki: `WorkoutScheduler.cs`, testy schedulera. Zachowaj klasę zamiast wprowadzać framework reguł.

Dodaj ścieżkę testową przyjmującą katalog, historię i `now`. Produkcyjne `Build(settings)` pobiera czas raz, historię z kroku 5 i deleguje dobór do tej ścieżki. Dobór nie zapisuje bazy. `UpdateNowStats` wywołuje `Build` do podglądu, więc wywołanie musi pozostać bez skutków ubocznych.

### Ranking kandydatów

Sortowanie rosnące, leksykograficzne. Każdy punkt rozstrzyga remis poprzedniego:

1. Liczba już wybranych ćwiczeń tego wzorca w bieżącym planie.
2. Suma wag ukończeń tego wzorca w oknie 24 h.
3. Suma wag ukończeń tego klucza w oknie 24 h.
4. Czas ostatniego wykonania tego klucza: brak wykonania przed każdym wykonanym; wcześniejsze przed późniejszym.
5. Trudność ćwiczenia.
6. Klucz porównywany przez `StringComparer.Ordinal`.

Różne regiony mobilności nadal należą do jednego wzorca `Mobility`. W tym wdrożeniu nie buduj osobnego rankingu regionów. Waga 1/2/3 wpływa na sumy historyczne, a nie zmienia limitu użytkownika.

### Budowa planu

1. Przefiltruj pulę według trudności, podłogi i ściany. Pusta pula zgłasza dotychczasowy błąd. Docelowa liczba kroków to `min(ustawiona liczba, liczba unikalnych kluczy w puli)`.
2. Wybierz rozruch z `IsCirculation=true` i `Difficulty=Easy`. Gdy brak, wybierz inne ćwiczenie Easy. Gdy cała pula jest trudniejsza, wybierz według rankingu. Dodaj je na początek.
3. Zarezerwuj jedno miejsce na zakończenie, jeśli po rozruchu zostaje co najmniej dwóch kandydatów. Preferuj niewykorzystane `IsPosture=true` lub `IsCirculation=true`, o trudności Easy. Jeśli brak Easy w tej grupie, wybierz najniższą dostępną trudność w tej grupie. Remisy rozstrzyga ranking. Jeśli grupa jest pusta, pozostaw zakończenie do wyboru z całej puli po części głównej.
4. Część główną wypełniaj ćwiczeniami bez `IsCirculation`, z `Pattern` innym niż `Mobility`. Zarezerwowane zakończenie jest wyłączone z tej puli. Wybierz pierwszy krok główny z focusem innym niż ostatnia ukończona sesja, jeśli taka alternatywa istnieje. W tej podgrupie stosuj ranking.
5. Każdy następny krok główny wybieraj przez ranking, aktualizując liczbę wybranych wzorców. Jeśli brakuje kandydatów głównych, wypełniaj miejsca pozostałymi ćwiczeniami z puli. Zachowaj rezerwację zakończenia.
6. Dodaj konkretne ćwiczenie zarezerwowane w punkcie 3. Jeśli rezerwacji brak, dobierz zakończenie z niewykorzystanej puli przez ranking. Przy obliczaniu liczby wolnych miejsc uwzględnij rezerwację: część główna ma zostawić jej jedno miejsce.
7. Gdy pula nie pozwala rozdzielić ról, wykonuj pozostałe wybory z wszystkich niewykorzystanych kluczy. Każda iteracja dodaje jeden krok albo kończy dobór. Powtórzenie wzorca jest dozwolone. Klucze pozostają unikalne.
8. `WorkoutPlan.Focus` ustaw na focus pierwszego kroku głównego. Gdy go brak, użyj pierwszego kroku bez circulation; przy samym circulation ustaw `Circulation`. Wszystkie kroki mają 60 s.

Rezerwację zakończenia uwzględniaj przy liczeniu wybranych wzorców także podczas wyboru części głównej. Dzięki temu wzorzec kończący sesję nie jest traktowany jako nieobecny w planie. Przy puli 1–2 ćwiczeń priorytetem jest zbudowanie planu bez duplikatów i wyjątków.

Aktualizuj tekst podglądu w `UpdateNowStats`: poprzedni focus i następny plan mają korzystać z tej samej definicji okna. W UI podgląd jest zapowiedzią; gotowy `_plan` utworzony w `EnterReady` zostaje do końca sesji, także po snooze.

Testy na katalogach z pamięci:

- powtarzalny wynik i wynik niezależny od kolejności wejściowej puli;
- każda kombinacja trudności × podłoga × ściana dla katalogu aplikacji;
- trzy warianty przysiadu i alternatywa hinge/core: różnicowanie wygrywa z kolejnym przysiadem;
- po ukończeniu pompki przy biurku trudniejsza pompka tego samego wzorca nie staje się automatyczną alternatywą dla świeżego wzorca;
- większa suma wag wzorca obniża jego preferencję przy jednakowych pozostałych kryteriach;
- zmiana focusu pierwszego kroku głównego, jeśli alternatywa istnieje;
- pusty katalog, jeden klucz, dwa klucze, sam circulation, brak circulation, brak zakończenia, jeden focus;
- zachowanie rozruchu Easy i zakończenia Easy, gdy pula je zawiera;
- brak powtórzeń kluczy, plan najwyżej długości żądanej, wyłącznie ćwiczenia zgodne z filtrami;
- wykonanie z poprzedniego dnia w oknie 24 h wpływa na wybór; rekord starszy wypada.

**Bramka:** testy przechodzą. Powtórzenie `Build` nie zmienia liczby rekordów bazy. Scheduler nie używa losowania ani dziennych liczników sesji do rankingu.

## 7. Dodaj statystyki wzorców

Pliki: odczyt statystyk, modele, `MainForm.cs`, testy historii.

1. Grupuj ukończone, niepominięte ćwiczenia według wzorca. Włącz ćwiczenia z wszystkich statusów sesji.
2. Zakres statystyk zachowuje obecną semantykę historii: „Ten tydzień” od ustawionego początku tygodnia, „30 dni” jako 30 dat z dzisiejszą. Rekord należy do zakresu po dacie `due_at` sesji, jak pozostałe metryki tego ekranu. To osobna reguła od kroczących 24 h schedulera.
3. Użyj kopii metadanych lub fallbacku z kroku 4. Nieznany wzorzec pokaż jako „Brak klasyfikacji”. Taki rekord uczestniczy w liczbie ukończeń.
4. Pokaż „Wzorce ruchu: ukończone ćwiczenia” oraz liczbę przy każdym wzorcu. Użyj listy w przewijanej karcie. Zachowaj wykres regularności, wybór dnia i eksport. Przesuń elementy historii oraz popraw ich obliczenia w obsłudze Resize; obecny układ używa współrzędnych.
5. Podaj nazwy po polsku. Zero danych daje komunikat „Brak ukończonych ćwiczeń w tym okresie”. Wiersze mają kolejność enuma, niezależną od liczby ukończeń.
6. Rozszerz eksport ćwiczenia o wzorzec i trudność ustalone tym samym resolverem. Zachowaj dotychczasowe pola. Nieznana trudność jest `null`, wzorzec `Unknown`. Nazwy i klucze zachowują dotychczasowy fallback.

Zachowaj istniejącą metrykę minut sesji. Nie rozdzielaj `duration_sec` między ćwiczenia i nie traktuj `seconds_planned` jako wykonanego czasu. Suma ukończeń wzorców może obejmować ćwiczenia z przerwanych sesji, choć metryka minut obejmuje ukończone sesje; opis statystyk ma to wyjaśniać.

**Bramka:** suma wierszy równa liczbie kwalifikujących się ćwiczeń, włącznie z „Brak klasyfikacji”. Filtry okresu, pusta historia, stary klucz oraz eksport mają test. Układ mieści się przy minimalnym rozmiarze okna i po powiększeniu.

## 8. Weryfikacja integracji i publikacji

Testy zapisują wyłącznie do katalogów tymczasowych. Bazy użytkownika pozostają poza testami. Uruchom:

```powershell
dotnet build MoveBreak.sln -c Release
dotnet run --project tests/MoveBreak.SmokeTests/MoveBreak.SmokeTests.csproj -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

Skrypt publikuje lokalnie do `out/publish` i zachowuje poprzednią publikację. Zachowaj ten mechanizm. Sprawdź obecność EXE, JSON-a z 36 pozycjami i 32 istniejących GIF-ów. Cztery wpisy bez mediów mają przejść publikację. Testy kontrolują też błąd wpisu odwołującego się do brakującego pliku.

Kontrola przepływu, na izolowanym profilu lub z bazą testową:

- start ręczny → przygotowanie → ćwiczenie → przejście → kolejne ćwiczenie → zakończenie → nowy cykl;
- start z terminu i snooze; snooze poza przejściami;
- „Zacznij teraz” działa w obu fazach odliczania;
- licznik ćwiczenia czeka na potwierdzenie przy 00:00;
- „Poprzednie” resetuje zaliczenie i timer zgodnie z dotychczasowym zachowaniem;
- przerwanie sesji zachowuje wcześniej ukończone ćwiczenia dla doboru i statystyk;
- galeria i trening wyświetlają ćwiczenia bez GIF-ów;
- historia, eksport, tray i zapis ustawień działają po zmianach.

Przy braku narzędzia do kontroli okna oznacz sprawdzenie UI jako niewykonane i podaj scenariusze do sprawdzenia przez użytkownika. Wynik builda nie zastępuje kontroli układu. Zachowaj rozróżnienie między testem, inspekcją kodu i kontrolą okna.

**Bramka:** build, smoke testy i publikacja mają kod wyjścia 0. Każdy scenariusz ma wynik lub opis ograniczenia. Błędy w zakresie zadania są usunięte przed raportem.

## 9. Zaktualizuj dokumentację i oddaj wynik

Zmień `README.md`, `docs/SPEC.md`, `docs/ASSUMPTIONS.md` i `docs/EXERCISE_SOURCES.md` tam, gdzie opisują zmienione zachowanie. Uwzględnij 36 ćwiczeń/32 GIF-y, dwa czasy przygotowania, definicję wzorców, okno 24 h, wagę trudności, fallback historii i statystyki. Usuń sprzeczne opisy starego schedulera. Zachowaj fakt, że tydzień historii oznacza tydzień kalendarzowy.

Sprawdź `git diff --check`, diff plików zadania oraz `git status --short`. Nowe pliki poza indeksem sprawdź przez ich odczyt, bo zwykły `git diff` ich nie pokaże. Zastane zmiany użytkownika zachowaj.

**Bramka:** raport zawiera wykonany zakres, wyniki poleceń, migrację, ograniczenia UI oraz listę plików zadania. Podaj polecenie `git add` z ich ścieżkami i w osobnym bloku `git commit -m "Improve exercise scheduling and break transitions"`. Commit pozostaje do wykonania przez użytkownika.

## Dziennik wykonania

Wykonawca uzupełnia po spełnieniu bramki. Przy niepowodzeniu wpisuje polecenie, błąd i stan naprawy. Pole „dowód” zawiera wynik testu, kod wyjścia albo opis inspekcji.

| Krok | Stan | Dowód / ograniczenie |
|---|---|---|
| 0. Punkt startu | wykonano | Build Release i smoke: kod 0; 32 ćwiczenia, 32 GIF-y. Równoległy restore zgłosił konflikt pliku; kolejne uruchomienia przeszły. Zastane nieśledzone: .gitignore, .serena/, .vscode/, MoveBreak-win-x64.zip, MoveBreak.sln, build-release.bat, docs/ASSUMPTIONS.md, docs/BUILD_NOTES.md, docs/IMPLEMENTATION_PLAN.md, docs/THEME.md, run-dev.bat, scripts/uninstall-installed.ps1, scripts/uninstall.ps1, setup.bat, test.bat, uninstall.bat. |
| 1. Czasy | wykonano | Build Release i smoke: kod 0. Test ustawień obejmuje wartości domyślne, stare dane, zapis, limity i wybór fazy. Inspekcja: timer i postęp korzystają z czasu zapisanego przy rozpoczęciu fazy. |
| 2. Metadane | wykonano | Build i smoke: kod 0; 32 wpisy i 32 GIF-y z kontrolą klatek i SHA-256. Test odrzuca brak wzorca, błędny wzorzec i niespójny region. |
| 3. Katalog | wykonano | Build i smoke: kod 0; 36 wpisów, 32 GIF-y. Test obejmuje brak mediów i wykrycie brakującego pliku. Źródła ACE i NHS sprawdzone. |
| 4. Migracja historii | wykonano | Build i smoke: kod 0. Test starego schematu zachowuje ustawienie, sesję, identyfikatory i dwa ćwiczenia po dwóch migracjach. Test nowej bazy sprawdza kopię po zmianie i usunięciu katalogu oraz fallback znanego i nieznanego klucza. |
| 5. Okno 24 h | wykonano | Build i smoke: kod 0. Test obejmuje granice, północ, offsety, przerwaną sesję, pominięcie, reset oraz powtarzalność. Odczyt porównuje DateTimeOffset i nie używa metod dziennych. |
| 6. Scheduler | wykonano | Build i smoke: kod 0. Testy obejmują ranking wzorców i historię, różnicowanie, rotację focusu, role, filtry, małe pule, powtarzalność i brak zapisu podglądu. |
| 7. Statystyki | wykonano z ograniczeniem UI | Build i smoke: kod 0; testy sum, okresów, sesji przerwanej, pustego okresu, fallbacku i eksportu. Układ karty wymaga kontroli okna: computer-use zwraca „native pipe is unavailable” po ponowieniu i resecie. |
| 8. Integracja i publikacja | wykonano z ograniczeniem UI | Build, smoke i publish: kod 0. EXE, JSON 36 wpisów i 32 GIF-y obecne; poprzednia publikacja zachowana. Test przepływu na bazie tymczasowej obejmuje start, obie fazy, snooze, 00:00, cofnięcie, przerwanie i zakończenie. Kontrola okna, galerii, eksportu przez dialog, traya i zapisu ustawień w UI niewykonana: computer-use zwraca „native pipe is unavailable”. Galerię i obsługę braku mediów sprawdzono przez inspekcję kodu. |
| 9. Dokumentacja i raport | wykonano z ograniczeniem UI | README, SPEC, ASSUMPTIONS i źródła zaktualizowane. git diff --check: kod 0; pliki zadania poza indeksem odczytane. Kontrola okna pozostaje do wykonania z powodu błędu computer-use. |
