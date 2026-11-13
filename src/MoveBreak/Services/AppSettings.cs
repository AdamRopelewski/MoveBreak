using MoveBreak.Models;

namespace MoveBreak.Services;

internal sealed class AppSettings
{
    public const int MinWorkMinutes = 20, MaxWorkMinutes = 90;
    public const int MinSnoozeMinutes = 5, MaxSnoozeMinutes = 30;
    public const int MinMaxSnoozes = 0, MaxMaxSnoozes = 2;
    public const int MinReadySeconds = 15, MaxReadySeconds = 180;
    public const int MinTransitionSeconds = 5, MaxTransitionSeconds = 60;
    public const int MinWorkoutMinutes = 3, MaxWorkoutMinutes = 6;
    public const int ExerciseSeconds = 60;
    public const int MinMasterVolume = 0, MaxMasterVolume = 100;
    public int WorkMinutes { get; set; } = 30;
    public int SnoozeMinutes { get; set; } = 10;
    public int MaxSnoozes { get; set; } = 2;
    public int ReadySeconds { get; set; } = 60;
    public int TransitionSeconds { get; set; } = 15;
    public int ReadyPhaseSeconds(bool nextExercise) => nextExercise ? TransitionSeconds : ReadySeconds;
    public int WorkoutMinutes { get; set; } = 4;
    public Difficulty MaxDifficulty { get; set; } = Difficulty.Medium;
    public int MasterVolume { get; set; } = 70;
    public bool SoundsEnabled { get; set; } = true;
    public bool NotificationsEnabled { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool AllowFloorExercises { get; set; } = false;
    public bool AllowWallExercises { get; set; } = false;
    public DayOfWeek WeekStart { get; set; } = DayOfWeek.Monday;

    public static AppSettings Load(Database db)
    {
        var s = new AppSettings();
        s.WorkMinutes = Math.Clamp(db.GetIntSetting("work_minutes", s.WorkMinutes), MinWorkMinutes, MaxWorkMinutes);
        s.SnoozeMinutes = Math.Clamp(db.GetIntSetting("snooze_minutes", s.SnoozeMinutes), MinSnoozeMinutes, MaxSnoozeMinutes);
        s.MaxSnoozes = Math.Clamp(db.GetIntSetting("max_snoozes", s.MaxSnoozes), MinMaxSnoozes, MaxMaxSnoozes);
        s.ReadySeconds = Math.Clamp(db.GetIntSetting("ready_seconds", s.ReadySeconds), MinReadySeconds, MaxReadySeconds);
        s.TransitionSeconds = Math.Clamp(db.GetIntSetting("transition_seconds", s.TransitionSeconds), MinTransitionSeconds, MaxTransitionSeconds);
        s.WorkoutMinutes = Math.Clamp(db.GetIntSetting("workout_minutes", s.WorkoutMinutes), MinWorkoutMinutes, MaxWorkoutMinutes);
        s.MaxDifficulty = (Difficulty)Math.Clamp(db.GetIntSetting("max_difficulty", (int)s.MaxDifficulty), (int)Difficulty.Easy, (int)Difficulty.Hard);
        s.MasterVolume = Math.Clamp(db.GetIntSetting("master_volume", s.MasterVolume), MinMasterVolume, MaxMasterVolume);
        s.SoundsEnabled = db.GetBoolSetting("sounds_enabled", s.SoundsEnabled);
        s.NotificationsEnabled = db.GetBoolSetting("notifications_enabled", s.NotificationsEnabled);
        s.StartWithWindows = db.GetBoolSetting("start_with_windows", s.StartWithWindows);
        s.AllowFloorExercises = db.GetBoolSetting("allow_floor", s.AllowFloorExercises);
        s.AllowWallExercises = db.GetBoolSetting("allow_wall", s.AllowWallExercises);
        s.WeekStart = (DayOfWeek)Math.Clamp(db.GetIntSetting("week_start", (int)s.WeekStart), 0, 6);
        return s;
    }

    public void Save(Database db)
    {
        db.SetSetting("work_minutes", WorkMinutes.ToString());
        db.SetSetting("snooze_minutes", SnoozeMinutes.ToString());
        db.SetSetting("max_snoozes", MaxSnoozes.ToString());
        db.SetSetting("ready_seconds", ReadySeconds.ToString());
        db.SetSetting("transition_seconds", TransitionSeconds.ToString());
        db.SetSetting("workout_minutes", WorkoutMinutes.ToString());
        db.SetSetting("max_difficulty", ((int)MaxDifficulty).ToString());
        db.SetSetting("master_volume", MasterVolume.ToString());
        db.SetSetting("sounds_enabled", SoundsEnabled ? "1" : "0");
        db.SetSetting("notifications_enabled", NotificationsEnabled ? "1" : "0");
        db.SetSetting("start_with_windows", StartWithWindows ? "1" : "0");
        db.SetSetting("allow_floor", AllowFloorExercises ? "1" : "0");
        db.SetSetting("allow_wall", AllowWallExercises ? "1" : "0");
        db.SetSetting("week_start", ((int)WeekStart).ToString());
    }
}
