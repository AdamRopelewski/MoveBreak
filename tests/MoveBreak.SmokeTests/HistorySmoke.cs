using MoveBreak.Models;
using MoveBreak.Services;
using Microsoft.Data.Sqlite;

internal static class HistorySmoke
{
    public static void Run(List<string> errors)
    {
        var directory = Path.Combine(Path.GetTempPath(), "MoveBreak-history-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var db = new Database(Path.Combine(directory, "history.db"));
            db.Initialize();
            var settings = AppSettings.Load(db);
            if (settings.ReadyPhaseSeconds(false) != 60 || settings.ReadyPhaseSeconds(true) != 15)
                errors.Add("Default phase durations are incorrect.");
            db.SetSetting("ready_seconds", "90");
            settings = AppSettings.Load(db);
            if (settings.ReadySeconds != 90 || settings.TransitionSeconds != 15)
                errors.Add("Legacy phase settings are incorrect.");
            settings.ReadySeconds = 75;
            settings.TransitionSeconds = 20;
            settings.Save(db);
            settings = AppSettings.Load(db);
            if (settings.ReadyPhaseSeconds(false) != 75 || settings.ReadyPhaseSeconds(true) != 20)
                errors.Add("Phase durations did not round-trip.");
            db.SetSetting("ready_seconds", "999");
            db.SetSetting("transition_seconds", "1");
            settings = AppSettings.Load(db);
            if (settings.ReadySeconds != 180 || settings.TransitionSeconds != 5)
                errors.Add("Phase durations were not clamped.");
            var day1 = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(1));
            var day2 = day1.AddDays(1);
            var day3 = day2.AddDays(1);
            var first = db.CreateSession(day1, day1, 0);
            var second = db.CreateSession(day2, day2, 0);
            db.CreateSession(day3, day3, 0);
            db.SkipSession(first);

            var exercise = new ExerciseDefinition("test", "Test", "Core", Difficulty.Easy,
                "60 s", "Move", "", "", "", "", "https://example.com", Pattern: MovementPattern.Core);
            db.BeginSession(second, new WorkoutPlan("Core", [
                new WorkoutStep(exercise, 60), new WorkoutStep(exercise with { Key = "test_two" }, 45)
            ]), Difficulty.Easy);
            db.MarkExerciseStarted(second, 0);
            db.CompleteExercise(second, 0, skipped: false);

            var sessions = db.GetSessionsInDateRange(day1.Date, day2.Date);
            if (sessions.Count != 2 || sessions[0].Id != second || sessions[1].Id != first ||
                sessions[1].Status != "skipped")
                errors.Add("History date range did not include both boundary dates and all statuses.");
            var rows = db.GetSessionExercises(second);
            if (rows.Count != 2 || rows[0].Ordinal != 0 || rows[0].ExerciseKey != "test" ||
                !rows[0].Completed || rows[0].CompletedAt is null || rows[1].Ordinal != 1 ||
                rows[1].ExerciseKey != "test_two" || rows[1].SecondsPlanned != 45 || rows[1].Completed)
                errors.Add("History exercises are missing or out of order.");
            var snapshot = Database.ResolveMetadata("test", "Push", 3, [exercise]);
            var fallback = Database.ResolveMetadata("test", null, null, [exercise]);
            var unknown = Database.ResolveMetadata("missing", null, null, [exercise]);
            if (snapshot.Pattern != MovementPattern.Push || snapshot.Difficulty != Difficulty.Hard ||
                fallback.Difficulty != Difficulty.Easy || unknown.Pattern != MovementPattern.Unknown || unknown.Difficulty != null)
                errors.Add("History metadata resolution failed.");
            var saved = db.GetSessionExercises(second, [exercise with { Pattern = MovementPattern.Push, Difficulty = Difficulty.Hard }]);
            var removed = db.GetSessionExercises(second, []);
            if (saved[0].Pattern != MovementPattern.Core || saved[0].Difficulty != Difficulty.Easy ||
                removed[0].Pattern != MovementPattern.Core || removed[0].Difficulty != Difficulty.Easy)
                errors.Add("Exercise metadata snapshot did not survive catalog changes.");

            var legacyPath = Path.Combine(directory, "legacy.db");
            using (var connection = new SqliteConnection($"Data Source={legacyPath}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                CREATE TABLE profiles (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, created_at TEXT NOT NULL);
                CREATE TABLE settings (profile_id INTEGER NOT NULL, key TEXT NOT NULL, value TEXT NOT NULL, PRIMARY KEY(profile_id,key));
                CREATE TABLE workout_sessions (id INTEGER PRIMARY KEY AUTOINCREMENT, profile_id INTEGER NOT NULL, original_due_at TEXT NOT NULL, due_at TEXT NOT NULL, started_at TEXT NULL, completed_at TEXT NULL, status TEXT NOT NULL, snooze_count INTEGER NOT NULL DEFAULT 0, focus TEXT NOT NULL DEFAULT '', difficulty INTEGER NOT NULL DEFAULT 1, duration_sec INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL);
                CREATE TABLE workout_exercises (id INTEGER PRIMARY KEY, session_id INTEGER NOT NULL, exercise_key TEXT NOT NULL, ordinal INTEGER NOT NULL, seconds_planned INTEGER NOT NULL, completed INTEGER NOT NULL DEFAULT 0, skipped INTEGER NOT NULL DEFAULT 0, started_at TEXT NULL, completed_at TEXT NULL);
                INSERT INTO profiles VALUES (1,'Default','2026-01-01T00:00:00+00:00');
                INSERT INTO settings VALUES (1,'ready_seconds','90');
                INSERT INTO workout_sessions(id,profile_id,original_due_at,due_at,status,created_at) VALUES (5,1,'2026-01-01T00:00:00+00:00','2026-01-01T00:00:00+00:00','completed','2026-01-01T00:00:00+00:00');
                INSERT INTO workout_exercises(id,session_id,exercise_key,ordinal,seconds_planned,completed) VALUES (7,5,'test',0,60,1),(8,5,'missing',1,60,1);
                """;
                command.ExecuteNonQuery();
            }
            var legacy = new Database(legacyPath);
            legacy.Initialize();
            legacy.Initialize();
            using (var connection = new SqliteConnection($"Data Source={legacyPath}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT id, exercise_key, movement_pattern, exercise_difficulty FROM workout_exercises ORDER BY id";
                using var reader = command.ExecuteReader();
                if (!reader.Read() || reader.GetInt32(0) != 7 || reader.GetString(1) != "test" || !reader.IsDBNull(2) || !reader.IsDBNull(3) ||
                    !reader.Read() || reader.GetInt32(0) != 8 || reader.GetString(1) != "missing" || !reader.IsDBNull(2) || !reader.IsDBNull(3) || reader.Read() ||
                    legacy.GetIntSetting("ready_seconds", 0) != 90 || legacy.GetSessionsInDateRange(day1.Date, day1.Date).Single().Id != 5)
                    errors.Add("Legacy migration changed existing data.");
            }
            var legacyRows = legacy.GetSessionExercises(5, [exercise]);
            if (legacyRows.Count != 2 || legacyRows[0].Pattern != MovementPattern.Core || legacyRows[0].Difficulty != Difficulty.Easy ||
                legacyRows[1].ExerciseKey != "missing" || legacyRows[1].Pattern != MovementPattern.Unknown || legacyRows[1].Difficulty != null)
                errors.Add("Legacy history fallback failed.");
        }
        catch (Exception ex)
        {
            errors.Add("History database smoke failed: " + ex.Message);
        }
        finally
        {
            try
            {
                SqliteConnection.ClearAllPools();
                foreach (var file in Directory.EnumerateFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
            catch (Exception ex)
            {
                errors.Add("History smoke cleanup failed: " + ex.Message);
            }
        }
    }
}
