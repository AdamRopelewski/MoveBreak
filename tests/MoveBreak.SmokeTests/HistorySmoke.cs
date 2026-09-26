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
            var day1 = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(1));
            var day2 = day1.AddDays(1);
            var day3 = day2.AddDays(1);
            var first = db.CreateSession(day1, day1, 0);
            var second = db.CreateSession(day2, day2, 0);
            db.CreateSession(day3, day3, 0);
            db.SkipSession(first);

            var exercise = new ExerciseDefinition("test", "Test", "Core", Difficulty.Easy,
                "60 s", "Move", "", "", "", "", "https://example.com");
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
