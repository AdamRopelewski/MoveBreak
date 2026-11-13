namespace MoveBreak.Models;

internal enum MovementPattern { Unknown, Locomotion, CalfRaise, Squat, Lunge, Hinge, Push, Pull, Core, Scapular, Mobility, ArmMovement }
internal enum MobilityRegion { None, Shoulder, Thoracic, Hip }

internal enum Difficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3
}

internal sealed record ExerciseDefinition(
    string Key,
    string Name,
    string Focus,
    Difficulty Difficulty,
    string Suggested,
    string Instruction,
    string MediaFile,
    string MediaSourceUrl,
    string MediaAuthor,
    string MediaLicense,
    string TechniqueSourceUrl,
    bool RequiresFloor = false,
    bool IsCirculation = false,
    bool IsPosture = false,
    string? MediaSha256 = null,
    bool RequiresWall = false,
    MovementPattern Pattern = MovementPattern.Unknown,
    MobilityRegion MobilityRegion = MobilityRegion.None);

internal sealed record WorkoutStep(ExerciseDefinition Exercise, int Seconds);

internal sealed record WorkoutPlan(string Focus, IReadOnlyList<WorkoutStep> Steps)
{
    public int TotalSeconds => Steps.Sum(x => x.Seconds);
}

internal sealed record ExerciseCompletion(long Id, long SessionId, string Key, DateTimeOffset CompletedAt, MovementPattern Pattern, Difficulty? Difficulty);

internal sealed record DayStat(DateTime Day, int Planned, int Completed, int Snoozes, double MovementMinutes);

internal sealed record HistoryMetrics(int Planned, int Completed, int Skipped, int Snoozes, double AverageDelayMinutes, double MovementMinutes)
{
    public double CompletionRate => Planned <= 0 ? 0 : (double)Completed / Planned;
}

internal sealed record SessionSummary(
    long Id,
    DateTime DueAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    string Status,
    string Focus,
    int SnoozeCount,
    int DurationSec);

internal sealed record SessionExerciseSummary(
    string ExerciseKey,
    int Ordinal,
    int SecondsPlanned,
    bool Completed,
    bool Skipped,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    MovementPattern Pattern = MovementPattern.Unknown,
    Difficulty? Difficulty = null);
