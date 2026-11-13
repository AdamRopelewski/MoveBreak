using MoveBreak.Models;

namespace MoveBreak.Services;

internal sealed class WorkoutScheduler
{
    private readonly Database _db;
    public WorkoutScheduler(Database db) => _db = db;

    public WorkoutPlan Build(AppSettings settings) => Build(settings, DateTimeOffset.Now);

    public WorkoutPlan Build(AppSettings settings, DateTimeOffset now) =>
        Build(settings, ExerciseCatalog.All, _db.GetRecentCompletions(now), _db.GetLastCompletedFocus(now), now);

    internal static WorkoutPlan Build(AppSettings settings, IReadOnlyList<ExerciseDefinition> catalog,
        IReadOnlyList<ExerciseCompletion> history, string? lastFocus, DateTimeOffset now)
    {
        var pool = catalog.Where(x => x.Difficulty <= settings.MaxDifficulty &&
                (settings.AllowFloorExercises || !x.RequiresFloor) && (settings.AllowWallExercises || !x.RequiresWall))
            .OrderBy(x => x.Key, StringComparer.Ordinal)
            .DistinctBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToList();
        if (pool.Count == 0)
            throw new InvalidOperationException("Brak ćwiczeń dla wybranej trudności i ustawień podłogi lub ściany. Zmień ustawienia sesji.");
        var count = Math.Min(Math.Clamp(settings.WorkoutMinutes, AppSettings.MinWorkoutMinutes, AppSettings.MaxWorkoutMinutes), pool.Count);
        var recent = history.Where(x => x.CompletedAt >= now.AddHours(-24) && x.CompletedAt <= now).ToList();
        var patternWeight = recent.Where(x => x.Pattern != MovementPattern.Unknown).GroupBy(x => x.Pattern)
            .ToDictionary(x => x.Key, x => x.Sum(y => (int?)y.Difficulty ?? 1));
        var keyHistory = recent.GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => (Weight: x.Sum(y => (int?)y.Difficulty ?? 1), Last: x.Max(y => y.CompletedAt)), StringComparer.OrdinalIgnoreCase);
        var chosen = new List<ExerciseDefinition>();
        ExerciseDefinition? reserved = null;
        ExerciseDefinition? firstMain = null;

        ExerciseDefinition? Best(IEnumerable<ExerciseDefinition> candidates) => candidates
            .OrderBy(x => chosen.Count(y => y.Pattern == x.Pattern) + (reserved?.Pattern == x.Pattern ? 1 : 0))
            .ThenBy(x => patternWeight.GetValueOrDefault(x.Pattern))
            .ThenBy(x => keyHistory.TryGetValue(x.Key, out var h) ? h.Weight : 0)
            .ThenBy(x => keyHistory.TryGetValue(x.Key, out var h) ? (DateTimeOffset?)h.Last : null)
            .ThenBy(x => x.Difficulty)
            .ThenBy(x => x.Key, StringComparer.Ordinal).FirstOrDefault();
        IEnumerable<ExerciseDefinition> Remaining() => pool.Where(x => chosen.All(y => !string.Equals(x.Key, y.Key, StringComparison.OrdinalIgnoreCase)) &&
            (reserved is null || !string.Equals(x.Key, reserved.Key, StringComparison.OrdinalIgnoreCase)));

        var warmup = Best(pool.Where(x => x.IsCirculation && x.Difficulty == Difficulty.Easy))
            ?? Best(pool.Where(x => x.Difficulty == Difficulty.Easy)) ?? Best(pool)!;
        chosen.Add(warmup);
        if (count >= 3 && pool.Count - 1 >= 2)
        {
            var finishers = Remaining().Where(x => x.IsPosture || x.IsCirculation).ToList();
            if (finishers.Count > 0)
            {
                var min = finishers.Min(x => x.Difficulty);
                reserved = Best(finishers.Where(x => x.Difficulty == min));
            }
        }
        var mainTarget = count >= 3 ? count - 1 : count;
        while (chosen.Count < mainTarget)
        {
            var candidates = Remaining().Where(x => !x.IsCirculation && x.Pattern != MovementPattern.Mobility).ToList();
            if (firstMain is null && candidates.Any(x => !string.Equals(x.Focus, lastFocus, StringComparison.OrdinalIgnoreCase)))
                candidates = candidates.Where(x => !string.Equals(x.Focus, lastFocus, StringComparison.OrdinalIgnoreCase)).ToList();
            var next = Best(candidates);
            if (next is not null) firstMain ??= next;
            next ??= Best(Remaining());
            if (next is null) break;
            chosen.Add(next);
        }
        if (chosen.Count < count)
        {
            var finish = reserved ?? Best(Remaining());
            if (finish is not null) chosen.Add(finish);
        }
        while (chosen.Count < count)
        {
            var next = Best(Remaining());
            if (next is null) break;
            chosen.Add(next);
        }
        var focus = firstMain?.Focus ?? chosen.FirstOrDefault(x => !x.IsCirculation)?.Focus ?? "Circulation";
        return new WorkoutPlan(focus, chosen.Select(x => new WorkoutStep(x, AppSettings.ExerciseSeconds)).ToList());
    }
}
