using System.Reflection;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using MoveBreak.Models;
using MoveBreak.Services;
using MoveBreak.Windows;

internal static class FlowSmoke
{
    public static void Run(List<string> errors)
    {
        var thread = new Thread(() => Test(errors));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    private static void Test(List<string> errors)
    {
        var dir = Path.Combine(Path.GetTempPath(), "MoveBreak-flow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        MainWindow? window = null;
        try
        {
            var db = new Database(Path.Combine(dir, "test.db")); db.Initialize();
            var settings = new AppSettings { SoundsEnabled = false, NotificationsEnabled = false, ReadySeconds = 75, TransitionSeconds = 20 };
            window = new MainWindow(db, settings, new WorkoutScheduler(db));
            var type = typeof(MainWindow);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object? Get(string name) => type.GetField(name, flags)!.GetValue(window);
            void Set(string name, object value) => type.GetField(name, flags)!.SetValue(window, value);
            void Call(string name, params object[] args) => type.GetMethod(name, flags)!.Invoke(window, args);
            void Check(bool condition, string message) { if (!condition) errors.Add("Flow: " + message); }

            Call("PrimaryAction");
            Check((AppPhase)Get("_phase")! == AppPhase.GetReady && (int)Get("_readyPhaseSeconds")! == 75, "manual preparation");
            settings.ReadySeconds = 90;
            Call("UpdateUi");
            Check((int)Get("_readyPhaseSeconds")! == 75, "active preparation duration changed");
            settings.ReadySeconds = 75;
            var plan = (WorkoutPlan)Get("_plan")!;
            var session = (long)Get("_sessionId")!;
            Call("PrimaryAction");
            Set("_phaseEndsAt", DateTimeOffset.Now.AddSeconds(-1));
            Call("Tick");
            Check((AppPhase)Get("_phase")! == AppPhase.Workout && ((TextBlock)Get("_exerciseTimer")!).Text == "00:00", "timer waits for confirmation");
            Call("AdvanceExercise", false);
            Check((AppPhase)Get("_phase")! == AppPhase.GetReady && (int)Get("_readyPhaseSeconds")! == 20, "transition");
            Call("Snooze");
            Check((AppPhase)Get("_phase")! == AppPhase.GetReady, "snooze during transition");
            Call("PrimaryAction");
            Call("PreviousExercise");
            Check(!db.GetSessionExercises(session)[0].Completed && (int)Get("_stepIndex")! == 0, "previous resets completion");
            Call("AdvanceExercise", false);
            Call("PrimaryAction");
            Call("SkipRemainingWorkout");
            Check(db.GetRecentCompletions(DateTimeOffset.Now).Any(x => x.SessionId == session), "interrupted completion history");
            Call("EnterReady", true);
            var snoozePlan = Get("_plan");
            Call("Snooze");
            Check((AppPhase)Get("_phase")! == AppPhase.Work, "due snooze");
            Call("EnterReady", true);
            Check(ReferenceEquals(snoozePlan, Get("_plan")) && (int)Get("_readyPhaseSeconds")! == 75, "plan and preparation after snooze");
            Call("PrimaryAction");
            for (var i = 0; i < ((WorkoutPlan)Get("_plan")!).Steps.Count; i++)
            {
                Call("AdvanceExercise", false);
                if ((AppPhase)Get("_phase")! == AppPhase.GetReady) Call("PrimaryAction");
            }
            Check((AppPhase)Get("_phase")! == AppPhase.Complete, "completion");
            Call("StartNewCycle");
            Check((AppPhase)Get("_phase")! == AppPhase.Work && plan.Steps.Count > 1, "next cycle");
        }
        catch (Exception ex) { errors.Add("Flow smoke failed: " + (ex.InnerException?.Message ?? ex.Message)); }
        finally
        {
            if (window is not null)
            {
                window.AllowShutdown();
                window.Close();
            }
            SqliteConnection.ClearAllPools();
            foreach (var file in Directory.EnumerateFiles(dir)) File.Delete(file);
            Directory.Delete(dir);
        }
    }
}
