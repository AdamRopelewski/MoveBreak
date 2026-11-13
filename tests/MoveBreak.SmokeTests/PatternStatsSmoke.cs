using Microsoft.Data.Sqlite;
using MoveBreak.Models;
using MoveBreak.Services;
using System.Text.Json;

internal static class PatternStatsSmoke
{
    public static void Run(List<string> errors)
    {
        var dir = Path.Combine(Path.GetTempPath(), "MoveBreak-patterns-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "test.db");
            var db = new Database(path); db.Initialize();
            var today = new DateTime(2026, 1, 7);
            var exercise = new ExerciseDefinition("known", "Known", "Core", Difficulty.Medium, "", "", "", "", "", "", "https://example.com", Pattern: MovementPattern.Core);
            var day = new DateTimeOffset(today, TimeSpan.Zero);
            var current = db.CreateSession(day, day, 0);
            db.BeginSession(current, new WorkoutPlan("Core", [new(exercise, 60), new(exercise with { Key = "missing", Pattern = MovementPattern.Unknown }, 60), new(exercise, 60)]), Difficulty.Hard);
            db.CompleteExercise(current, 0, false); db.CompleteExercise(current, 1, false); db.CompleteExercise(current, 2, true);
            db.SkipSession(current);
            var old = db.CreateSession(day.AddDays(-10), day.AddDays(-10), 0);
            db.BeginSession(old, new WorkoutPlan("Core", [new(exercise, 60)]), Difficulty.Hard);
            db.CompleteExercise(old, 0, false);
            using (var cn = new SqliteConnection($"Data Source={path}"))
            {
                cn.Open(); using var command = cn.CreateCommand();
                command.CommandText = "UPDATE workout_exercises SET movement_pattern=NULL, exercise_difficulty=NULL WHERE session_id=$id";
                command.Parameters.AddWithValue("$id", current); command.ExecuteNonQuery();
            }
            var week = db.GetPatternCounts(7, DayOfWeek.Monday, today, [exercise]);
            var month = db.GetPatternCounts(30, DayOfWeek.Monday, today, [exercise]);
            if (week.GetValueOrDefault(MovementPattern.Core) != 1 || week.GetValueOrDefault(MovementPattern.Unknown) != 1 || week.Values.Sum() != 2 ||
                month.GetValueOrDefault(MovementPattern.Core) != 2 || month.Values.Sum() != 3 ||
                db.GetPatternCounts(7, DayOfWeek.Monday, today.AddDays(-40), [exercise]).Count != 0)
                errors.Add("Pattern statistics period, fallback or status failed.");
            using var json = JsonDocument.Parse(db.ExportHistory(DateOnly.FromDateTime(today), DateOnly.FromDateTime(today), [exercise]));
            var rows = json.RootElement.GetProperty("sessions")[0].GetProperty("exercises");
            if (rows[0].GetProperty("pattern").GetString() != "Core" || rows[0].GetProperty("difficulty").GetInt32() != 2 ||
                rows[1].GetProperty("pattern").GetString() != "Unknown" || rows[1].GetProperty("difficulty").ValueKind != JsonValueKind.Null ||
                rows[1].GetProperty("name").GetString() != "missing")
                errors.Add("History export metadata fallback failed.");
        }
        catch (Exception ex) { errors.Add("Pattern statistics smoke failed: " + ex.Message); }
        finally { SqliteConnection.ClearAllPools(); foreach (var file in Directory.EnumerateFiles(dir)) File.Delete(file); Directory.Delete(dir); }
    }
}
