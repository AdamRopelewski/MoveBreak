
using MoveBreak.Models;

namespace MoveBreak.Services;

internal sealed class WorkoutScheduler
{
    private readonly Database _db;
    private static readonly string[] FocusOrder = ["Legs", "Push", "Core", "Posterior", "Posture"];

    public WorkoutScheduler(Database db) => _db = db;

    public WorkoutPlan Build(AppSettings settings)
    {
        var maxDifficulty = settings.MaxDifficulty;
        var pool = ExerciseCatalog.All
            .Where(x => x.Difficulty <= maxDifficulty)
            .Where(x => settings.AllowFloorExercises || !x.RequiresFloor)
            .Where(x => settings.AllowWallExercises || !x.RequiresWall)
            .ToList();
        if (pool.Count == 0)
            throw new InvalidOperationException("Brak ćwiczeń dla wybranej trudności i ustawień podłogi lub ściany. Zmień ustawienia sesji.");

        var lastFocus = _db.GetLastCompletedFocusToday();
        var counts = _db.GetFocusCountsToday();
        var recent = _db.GetRecentExerciseKeysToday(12).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var possibleFocuses = FocusOrder
            .Where(f => pool.Any(x => x.Focus == f && !x.IsCirculation))
            .ToList();

        var focus = possibleFocuses
            .Where(f => !string.Equals(f, lastFocus, StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => counts.TryGetValue(f, out var n) ? n : 0)
            .ThenBy(f => Array.IndexOf(FocusOrder, f))
            .FirstOrDefault()
            ?? possibleFocuses.FirstOrDefault()
            ?? "Posture";

        var result = new List<WorkoutStep>();
        var stepCount = Math.Clamp(settings.WorkoutMinutes, AppSettings.MinWorkoutMinutes, AppSettings.MaxWorkoutMinutes);

        AddBest(result,
            pool.Where(x => x.IsCirculation),
            recent,
            AppSettings.ExerciseSeconds);

        var focusCandidates = pool
            .Where(x => x.Focus == focus && !x.IsCirculation)
            .OrderBy(x => recent.Contains(x.Key))
            .ThenBy(x => x.Difficulty)
            .ThenBy(x => x.Key)
            .ToList();

        foreach (var exercise in focusCandidates)
        {
            if (result.Count >= Math.Max(2, stepCount - 1)) break;
            if (result.Any(x => x.Exercise.Key == exercise.Key)) continue;
            result.Add(new WorkoutStep(exercise, AppSettings.ExerciseSeconds));
        }

        if (result.Count < stepCount - 1)
        {
            var complementary = pool
                .Where(x => !x.IsCirculation && x.Focus != focus)
                .OrderBy(x => counts.TryGetValue(x.Focus, out var n) ? n : 0)
                .ThenBy(x => recent.Contains(x.Key))
                .ThenBy(x => x.Difficulty);

            foreach (var exercise in complementary)
            {
                if (result.Count >= stepCount - 1) break;
                if (result.Any(x => x.Exercise.Key == exercise.Key)) continue;
                result.Add(new WorkoutStep(exercise, AppSettings.ExerciseSeconds));
            }
        }

        var finisherPool = focus == "Posture"
            ? pool.Where(x => x.IsCirculation)
            : pool.Where(x => x.IsPosture || x.IsCirculation);

        AddBest(result, finisherPool, recent, AppSettings.ExerciseSeconds);

        while (result.Count > stepCount)
            result.RemoveAt(result.Count - 2);

        while (result.Count < stepCount)
        {
            var fallback = pool
                .Where(x => result.All(r => r.Exercise.Key != x.Key))
                .OrderBy(x => recent.Contains(x.Key))
                .ThenBy(x => x.Difficulty)
                .FirstOrDefault();
            if (fallback is null) break;
            result.Insert(Math.Max(1, result.Count - 1), new WorkoutStep(fallback, AppSettings.ExerciseSeconds));
        }

        return new WorkoutPlan(focus, result);
    }

    private static void AddBest(
        List<WorkoutStep> result,
        IEnumerable<ExerciseDefinition> source,
        HashSet<string> recent,
        int seconds)
    {
        var best = source
            .Where(x => result.All(r => r.Exercise.Key != x.Key))
            .OrderBy(x => recent.Contains(x.Key))
            .ThenBy(x => x.Difficulty)
            .ThenBy(x => x.Key)
            .FirstOrDefault();

        if (best is not null)
            result.Add(new WorkoutStep(best, seconds));
    }
}
