using MoveBreak.Models;

namespace MoveBreak.Services;

internal sealed class SessionController
{
    private readonly Database _db;
    private readonly AppSettings _settings;
    private readonly WorkoutScheduler _scheduler;

    private DateTimeOffset _exerciseStartedAt;
    private double[] _stepMovementSeconds = [];

    public AppPhase Phase { get; private set; }
    public DateTimeOffset CycleStartedAt { get; private set; }
    public DateTimeOffset OriginalDueAt { get; private set; }
    public DateTimeOffset DueAt { get; private set; }
    public DateTimeOffset PhaseEndsAt { get; private set; }
    public bool ReadyWasDue { get; private set; }
    public int SnoozeCount { get; private set; }
    public long? SessionId { get; private set; }
    public WorkoutPlan? Plan { get; private set; }
    public int StepIndex { get; private set; }
    public bool ReadyForNextExercise { get; private set; }
    public int ReadyPhaseSeconds { get; private set; }
    public double MovementSeconds { get; private set; }

    public WorkoutStep? CurrentStep => Plan is not null && StepIndex < Plan.Steps.Count ? Plan.Steps[StepIndex] : null;
    public bool CanGoPrevious => Phase == AppPhase.Workout && Plan is not null && SessionId.HasValue && StepIndex > 0;
    public bool CanSnooze => Phase == AppPhase.GetReady && ReadyWasDue && SnoozeCount < _settings.MaxSnoozes;

    public event Action? StateChanged;
    public event Action<bool, int>? EnteredReady;
    public event Action<WorkoutStep, bool>? ExerciseStarted;
    public event Action<int>? SessionCompleted;
    public event Action<string>? PlanBuildFailed;

    public SessionController(Database db, AppSettings settings, WorkoutScheduler scheduler)
    {
        _db = db;
        _settings = settings;
        _scheduler = scheduler;
    }

    public void StartNewCycle(DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.Now;
        Phase = AppPhase.Work;
        CycleStartedAt = current;
        OriginalDueAt = current.AddMinutes(_settings.WorkMinutes);
        DueAt = OriginalDueAt;
        PhaseEndsAt = DueAt;
        ReadyWasDue = false;
        SnoozeCount = 0;
        SessionId = null;
        Plan = null;
        StepIndex = 0;
        ReadyForNextExercise = false;
        MovementSeconds = 0;
        _stepMovementSeconds = [];

        StateChanged?.Invoke();
    }

    public void Tick(DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.Now;

        if (Phase == AppPhase.Work && current >= DueAt)
            EnterReady(fromDue: true, current);
        else if (Phase == AppPhase.GetReady && current >= PhaseEndsAt)
            BeginWorkout(current);
        else if (Phase == AppPhase.Complete && current >= PhaseEndsAt)
            StartNewCycle(current);
    }

    public void PrimaryAction(DateTimeOffset? now = null)
    {
        if (Phase == AppPhase.Work)
            EnterReady(fromDue: false, now);
        else if (Phase == AppPhase.GetReady)
            BeginWorkout(now);
        else if (Phase == AppPhase.Complete)
            StartNewCycle(now);
    }

    public void EnterReady(bool fromDue, DateTimeOffset? now = null)
    {
        if (Phase == AppPhase.Workout) return;

        var current = now ?? DateTimeOffset.Now;
        if (Plan is null)
        {
            try { Plan = _scheduler.Build(_settings, current); }
            catch (InvalidOperationException ex)
            {
                PlanBuildFailed?.Invoke(ex.Message);
                StartNewCycle(current);
                return;
            }
        }

        EnsureSession();
        Phase = AppPhase.GetReady;
        ReadyWasDue = fromDue;
        ReadyPhaseSeconds = _settings.ReadyPhaseSeconds(ReadyForNextExercise);
        PhaseEndsAt = current.AddSeconds(ReadyPhaseSeconds);

        EnteredReady?.Invoke(fromDue, ReadyPhaseSeconds);
        StateChanged?.Invoke();
    }

    public void Snooze(DateTimeOffset? now = null)
    {
        if (!CanSnooze) return;

        var current = now ?? DateTimeOffset.Now;
        EnsureSession();
        SnoozeCount++;
        DueAt = current.AddMinutes(_settings.SnoozeMinutes);
        PhaseEndsAt = DueAt;
        Phase = AppPhase.Work;
        ReadyWasDue = false;

        if (SessionId.HasValue)
            _db.UpdateSnooze(SessionId.Value, DueAt, SnoozeCount);

        StateChanged?.Invoke();
    }

    public void BeginWorkout(DateTimeOffset? now = null)
    {
        if (Phase == AppPhase.Workout) return;

        var current = now ?? DateTimeOffset.Now;
        if (ReadyForNextExercise && Plan is not null)
        {
            ReadyForNextExercise = false;
            Phase = AppPhase.Workout;
            StartExerciseStep(current, firstStepOfSession: false);
            return;
        }

        if (Plan is null) return;
        EnsureSession();
        StepIndex = 0;
        Phase = AppPhase.Workout;
        MovementSeconds = 0;
        _stepMovementSeconds = new double[Plan.Steps.Count];

        _db.BeginSession(SessionId!.Value, Plan, _settings.MaxDifficulty);
        StartExerciseStep(current, firstStepOfSession: true);
    }

    public void AdvanceExercise(bool skipped, DateTimeOffset? now = null)
    {
        if (Phase != AppPhase.Workout || Plan is null || !SessionId.HasValue) return;

        var current = now ?? DateTimeOffset.Now;
        var elapsed = Math.Min(Plan.Steps[StepIndex].Seconds, Math.Max(0, (current - _exerciseStartedAt).TotalSeconds));
        MovementSeconds += elapsed - _stepMovementSeconds[StepIndex];
        _stepMovementSeconds[StepIndex] = elapsed;
        _db.CompleteExercise(SessionId.Value, StepIndex, skipped);
        StepIndex++;

        if (StepIndex >= Plan.Steps.Count)
            CompleteWorkout(current);
        else
        {
            ReadyForNextExercise = true;
            Phase = AppPhase.GetReady;
            EnterReady(fromDue: false, current);
        }
    }

    public void PreviousExercise(DateTimeOffset? now = null)
    {
        if (!CanGoPrevious) return;

        var current = now ?? DateTimeOffset.Now;
        StepIndex--;
        MovementSeconds -= _stepMovementSeconds[StepIndex];
        _stepMovementSeconds[StepIndex] = 0;
        StartExerciseStep(current, firstStepOfSession: false);
    }

    public void SkipRemainingWorkout(DateTimeOffset? now = null)
    {
        if (Phase != AppPhase.Workout || Plan is null || !SessionId.HasValue) return;

        _db.CompleteExercise(SessionId.Value, StepIndex, skipped: true);
        for (var i = StepIndex + 1; i < Plan.Steps.Count; i++)
            _db.CompleteExercise(SessionId.Value, i, skipped: true);

        _db.SkipSession(SessionId.Value);
        StartNewCycle(now);
    }

    public void SkipSession(DateTimeOffset? now = null)
    {
        EnsureSession();
        if (ReadyForNextExercise && Plan is not null && SessionId.HasValue)
            for (var i = StepIndex; i < Plan.Steps.Count; i++)
                _db.CompleteExercise(SessionId.Value, i, skipped: true);
        if (SessionId.HasValue) _db.SkipSession(SessionId.Value);
        StartNewCycle(now);
    }

    public double RemainingSeconds(DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.Now;
        var target = Phase == AppPhase.Work ? DueAt : PhaseEndsAt;
        return Math.Max(0, (target - current).TotalSeconds);
    }

    private void StartExerciseStep(DateTimeOffset current, bool firstStepOfSession)
    {
        if (Plan is null || StepIndex >= Plan.Steps.Count)
        {
            CompleteWorkout(current);
            return;
        }

        var step = Plan.Steps[StepIndex];
        _exerciseStartedAt = current;
        PhaseEndsAt = _exerciseStartedAt.AddSeconds(step.Seconds);
        _db.MarkExerciseStarted(SessionId!.Value, StepIndex);
        ExerciseStarted?.Invoke(step, firstStepOfSession);
        StateChanged?.Invoke();
    }

    private void CompleteWorkout(DateTimeOffset current)
    {
        if (!SessionId.HasValue) return;

        var seconds = Math.Max(1, (int)Math.Round(MovementSeconds));
        _db.CompleteSession(SessionId.Value, seconds);

        Phase = AppPhase.Complete;
        PhaseEndsAt = current.AddSeconds(4);

        SessionCompleted?.Invoke(seconds);
        StateChanged?.Invoke();
    }

    private void EnsureSession()
    {
        if (SessionId.HasValue) return;
        SessionId = _db.CreateSession(OriginalDueAt, DueAt, SnoozeCount);
    }
}
