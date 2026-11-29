using Microsoft.Data.Sqlite;
using MoveBreak.Models;
using MoveBreak.Services;

internal static class FlowSmoke
{
    public static void Run(List<string> errors)
    {
        var dir = Path.Combine(Path.GetTempPath(), "MoveBreak-flow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var db = new Database(Path.Combine(dir, "test.db"));
            db.Initialize();
            var settings = new AppSettings
            {
                SoundsEnabled = false,
                NotificationsEnabled = false,
                ReadySeconds = 75,
                TransitionSeconds = 20
            };
            var controller = new SessionController(db, settings, new WorkoutScheduler(db));
            void Check(bool condition, string message) { if (!condition) errors.Add("Flow: " + message); }

            var t0 = DateTimeOffset.Now;
            controller.StartNewCycle(t0);

            controller.PrimaryAction(t0);
            Check(controller.Phase == AppPhase.GetReady && controller.ReadyPhaseSeconds == 75, "manual preparation");

            settings.ReadySeconds = 90;
            Check(controller.ReadyPhaseSeconds == 75, "active preparation duration changed");
            settings.ReadySeconds = 75;

            var plan = controller.Plan!;
            var session = controller.SessionId!.Value;

            controller.PrimaryAction(t0);
            var afterStep = controller.PhaseEndsAt.AddSeconds(1);
            controller.Tick(afterStep);
            Check(controller.Phase == AppPhase.Workout && controller.RemainingSeconds(afterStep) == 0, "timer waits for confirmation");

            controller.AdvanceExercise(false, afterStep);
            Check(controller.Phase == AppPhase.GetReady && controller.ReadyPhaseSeconds == 20, "transition");

            controller.Snooze(afterStep);
            Check(controller.Phase == AppPhase.GetReady, "snooze during transition");

            controller.PrimaryAction(afterStep);
            controller.PreviousExercise(afterStep);
            Check(!db.GetSessionExercises(session)[0].Completed && controller.StepIndex == 0, "previous resets completion");

            controller.AdvanceExercise(false, afterStep);
            controller.PrimaryAction(afterStep);
            controller.SkipRemainingWorkout(afterStep);
            Check(db.GetRecentCompletions(DateTimeOffset.Now).Any(x => x.SessionId == session), "interrupted completion history");

            controller.EnterReady(fromDue: true, afterStep);
            var snoozePlan = controller.Plan;
            controller.Snooze(afterStep);
            Check(controller.Phase == AppPhase.Work, "due snooze");

            controller.EnterReady(fromDue: true, afterStep);
            Check(ReferenceEquals(snoozePlan, controller.Plan) && controller.ReadyPhaseSeconds == 75, "plan and preparation after snooze");

            controller.PrimaryAction(afterStep);
            for (var i = 0; i < controller.Plan!.Steps.Count; i++)
            {
                controller.AdvanceExercise(false, afterStep);
                if (controller.Phase == AppPhase.GetReady)
                    controller.PrimaryAction(afterStep);
            }
            Check(controller.Phase == AppPhase.Complete, "completion");

            controller.StartNewCycle(afterStep);
            Check(controller.Phase == AppPhase.Work && plan.Steps.Count > 1, "next cycle");
        }
        catch (Exception ex)
        {
            errors.Add("Flow smoke failed: " + ex.Message);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in Directory.EnumerateFiles(dir)) File.Delete(file);
            Directory.Delete(dir);
        }
    }
}
