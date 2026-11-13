using Microsoft.Data.Sqlite;
using MoveBreak.Models;
using MoveBreak.Services;

internal static class RecentHistorySmoke
{
    public static void Run(List<string> errors)
    {
        var directory = Path.Combine(Path.GetTempPath(), "MoveBreak-recent-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "test.db");
            var db = new Database(path);
            db.Initialize();
            var now = new DateTimeOffset(2026, 1, 2, 1, 0, 0, TimeSpan.FromHours(1));
            var session = db.CreateSession(now, now, 0);
            var item = new ExerciseDefinition("x", "x", "Core", Difficulty.Medium, "x", "x", "", "", "", "", "https://example.com", Pattern: MovementPattern.Core);
            db.BeginSession(session, new WorkoutPlan("Core", Enumerable.Range(0, 7).Select(i => new WorkoutStep(item with { Key = "x" + i }, 60)).ToArray()), Difficulty.Hard);
            using (var cn = new SqliteConnection($"Data Source={path}"))
            {
                cn.Open();
                var times = new[] { now, now.AddHours(-24), now.AddHours(-24).AddSeconds(-1), now.AddSeconds(1), now.ToOffset(TimeSpan.FromHours(-5)), now.AddHours(-12), now.AddHours(-1) };
                for (var i = 0; i < times.Length; i++)
                {
                    using var cmd = cn.CreateCommand();
                    cmd.CommandText = "UPDATE workout_exercises SET completed=1, skipped=$skipped, completed_at=$time WHERE session_id=$session AND ordinal=$ordinal";
                    cmd.Parameters.AddWithValue("$skipped", i == 5 ? 1 : 0);
                    cmd.Parameters.AddWithValue("$time", times[i].ToString("O"));
                    cmd.Parameters.AddWithValue("$session", session);
                    cmd.Parameters.AddWithValue("$ordinal", i);
                    cmd.ExecuteNonQuery();
                }
                using var update = cn.CreateCommand();
                update.CommandText = "UPDATE workout_sessions SET status='interrupted' WHERE id=$id";
                update.Parameters.AddWithValue("$id", session);
                update.ExecuteNonQuery();
            }
            db.MarkExerciseStarted(session, 6);
            var rows = db.GetRecentCompletions(now, [item]);
            if (!rows.Select(x => x.Key).SequenceEqual(new[] { "x4", "x0", "x1" }) ||
                rows.Any(x => x.SessionId != session || x.Pattern != MovementPattern.Core || x.Difficulty != Difficulty.Medium) ||
                !rows.SequenceEqual(db.GetRecentCompletions(now, [item])))
                errors.Add("24-hour history boundaries, offsets, state or order failed.");
            var other = db.CreateSession(now, now, 0);
            db.BeginSession(other, new WorkoutPlan("Legs", []), Difficulty.Easy);
            var laterId = db.CreateSession(now, now, 0);
            db.BeginSession(laterId, new WorkoutPlan("Push", []), Difficulty.Easy);
            using (var cn = new SqliteConnection($"Data Source={path}"))
            {
                cn.Open();
                using var cmd = cn.CreateCommand();
                cmd.CommandText = "UPDATE workout_sessions SET status='completed', completed_at=$time WHERE id=$id";
                cmd.Parameters.AddWithValue("$time", now.ToOffset(TimeSpan.FromHours(-5)).ToString("O"));
                cmd.Parameters.AddWithValue("$id", other);
                cmd.ExecuteNonQuery();
                cmd.Parameters["$id"].Value = laterId;
                cmd.Parameters["$time"].Value = now.ToString("O");
                cmd.ExecuteNonQuery();
            }
            if (db.GetLastCompletedFocus(now) != "Push" || db.GetLastCompletedFocus(now.AddDays(2)) != null)
                errors.Add("24-hour session focus failed.");
        }
        catch (Exception ex) { errors.Add("Recent history smoke failed: " + ex.Message); }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in Directory.EnumerateFiles(directory)) File.Delete(file); Directory.Delete(directory);
        }
    }
}
