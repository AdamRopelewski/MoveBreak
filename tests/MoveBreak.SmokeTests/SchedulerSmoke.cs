using Microsoft.Data.Sqlite;
using MoveBreak.Models;
using MoveBreak.Services;

internal static class SchedulerSmoke
{
    private static ExerciseDefinition Ex(string key, MovementPattern pattern, string focus = "Core", Difficulty difficulty = Difficulty.Easy, bool circulation = false, bool posture = false) =>
        new(key, key, focus, difficulty, "60 s", "Move", "", "", "", "", "https://example.com", IsCirculation: circulation, IsPosture: posture, Pattern: pattern);

    public static void Run(List<string> errors)
    {
        var now = new DateTimeOffset(2026, 1, 2, 1, 0, 0, TimeSpan.Zero);
        var settings = new AppSettings { MaxDifficulty = Difficulty.Hard, AllowFloorExercises = true, AllowWallExercises = true };
        var pool = new[] { Ex("warm", MovementPattern.Locomotion, "Circulation", circulation: true), Ex("finish", MovementPattern.Mobility, "Posture", posture: true),
            Ex("squat1", MovementPattern.Squat, "Legs"), Ex("squat2", MovementPattern.Squat, "Legs"), Ex("squat3", MovementPattern.Squat, "Legs"),
            Ex("hinge", MovementPattern.Hinge, "Posterior"), Ex("push", MovementPattern.Push, "Push", Difficulty.Hard), Ex("core", MovementPattern.Core) };
        WorkoutPlan Build(IEnumerable<ExerciseDefinition> items, IReadOnlyList<ExerciseCompletion>? history = null, string? focus = null) =>
            WorkoutScheduler.Build(settings, items.ToArray(), history ?? [], focus, now);
        try
        {
            var plan = Build(pool, focus: "Core");
            if (!plan.Steps.Select(x => x.Exercise.Key).SequenceEqual(Build(pool.Reverse(), focus: "Core").Steps.Select(x => x.Exercise.Key)) ||
                plan.Steps[0].Exercise.Key != "warm" || plan.Steps[^1].Exercise.Key != "finish" || plan.Focus == "Core" ||
                plan.Steps.Select(x => x.Exercise.Pattern).Distinct().Count() != plan.Steps.Count)
                errors.Add("Scheduler determinism, roles, focus rotation or pattern diversity failed.");
            var history = new[] { new ExerciseCompletion(1, 1, "desk_pushup", now.AddHours(-2), MovementPattern.Push, Difficulty.Medium),
                new ExerciseCompletion(2, 1, "squat1", now.AddHours(-2), MovementPattern.Squat, Difficulty.Hard) };
            var ranked = Build(pool, history);
            if (ranked.Steps[1].Exercise.Pattern is MovementPattern.Push or MovementPattern.Squat)
                errors.Add("Historical pattern weights did not lower preference.");
            var old = history.Select(x => x with { CompletedAt = now.AddHours(-25) }).ToArray();
            if (!Build(pool, old).Steps.SequenceEqual(Build(pool).Steps)) errors.Add("History outside 24 hours affected scheduling.");
            var comparison = new[] { Ex("warm", MovementPattern.Locomotion, "Circulation", circulation: true),
                Ex("end", MovementPattern.Mobility, "Posture", posture: true), Ex("a", MovementPattern.Push), Ex("b", MovementPattern.Hinge) };
            var previousDay = new[] { new ExerciseCompletion(3, 1, "other", now.AddHours(-2), MovementPattern.Push, Difficulty.Hard) };
            if (Build(comparison).Steps[1].Exercise.Key != "a" || Build(comparison, previousDay).Steps[1].Exercise.Key != "b" ||
                Build(comparison, [previousDay[0] with { CompletedAt = now.AddHours(-25) }]).Steps[1].Exercise.Key != "a")
                errors.Add("Previous-day weighted completion did not affect ranking correctly.");
            foreach (var difficulty in Enum.GetValues<Difficulty>())
            foreach (var floor in new[] { false, true })
            foreach (var wall in new[] { false, true })
            {
                settings.MaxDifficulty = difficulty; settings.AllowFloorExercises = floor; settings.AllowWallExercises = wall;
                var result = Build(ExerciseCatalog.All);
                if (result.Steps.Count > settings.WorkoutMinutes || result.Steps.Select(x => x.Exercise.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != result.Steps.Count ||
                    result.Steps.Any(x => x.Seconds != 60 || x.Exercise.Difficulty > difficulty || (!floor && x.Exercise.RequiresFloor) || (!wall && x.Exercise.RequiresWall)))
                    errors.Add("Scheduler filters or uniqueness failed.");
            }
            settings.MaxDifficulty = Difficulty.Hard;
            foreach (var items in new[] { pool.Take(1).ToArray(), pool.Take(2).ToArray(), pool.Where(x => x.IsCirculation).ToArray(), pool.Where(x => !x.IsCirculation).ToArray(), pool.Where(x => !x.IsCirculation && !x.IsPosture).ToArray() })
                if (Build(items).Steps.Count != Math.Min(settings.WorkoutMinutes, items.Length)) errors.Add("Scheduler small pool failed.");
            try { Build([]); errors.Add("Scheduler accepted empty pool."); } catch (InvalidOperationException) { }
            var directory = Path.Combine(Path.GetTempPath(), "MoveBreak-scheduler-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var db = new Database(Path.Combine(directory, "test.db")); db.Initialize();
                var scheduler = new WorkoutScheduler(db);
                scheduler.Build(settings); scheduler.Build(settings);
                if (db.GetRecentSessions().Count != 0) errors.Add("Scheduler preview wrote to database.");
            }
            finally { SqliteConnection.ClearAllPools(); foreach (var file in Directory.EnumerateFiles(directory)) File.Delete(file); Directory.Delete(directory); }
        }
        catch (Exception ex) { errors.Add("Scheduler smoke failed: " + ex.Message); }
    }
}
