
using Microsoft.Data.Sqlite;
using MoveBreak.Models;
using System.Globalization;

namespace MoveBreak.Services;

internal sealed class Database
{
    private readonly string _dataDir;
    private readonly string _dbPath;
    private readonly string _connectionString;

    public Database() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoveBreak", "movebreak.db"))
    {
    }

    internal Database(string databasePath)
    {
        _dbPath = Path.GetFullPath(databasePath);
        _dataDir = Path.GetDirectoryName(_dbPath)!;
        Directory.CreateDirectory(_dataDir);
        _connectionString = $"Data Source={_dbPath};Cache=Shared";
    }

    public string DatabasePath => _dbPath;

    public void BackupIfNeeded()
    {
        try
        {
            if (!File.Exists(_dbPath)) return;
            var backupDir = Path.Combine(_dataDir, "backups");
            Directory.CreateDirectory(backupDir);
            var today = DateTime.Today.ToString("yyyy-MM-dd");
            var target = Path.Combine(backupDir, $"movebreak-{today}.db");
            if (!File.Exists(target))
                File.Copy(_dbPath, target, false);

            var backups = new DirectoryInfo(backupDir)
                .GetFiles("movebreak-*.db")
                .OrderByDescending(x => x.Name)
                .Skip(7)
                .ToList();
            foreach (var file in backups)
            {
                try { file.Delete(); } catch { }
            }
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
    }

    public void Initialize()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        PRAGMA journal_mode=WAL;
        PRAGMA foreign_keys=ON;

        CREATE TABLE IF NOT EXISTS profiles (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL,
            created_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS settings (
            profile_id INTEGER NOT NULL,
            key TEXT NOT NULL,
            value TEXT NOT NULL,
            PRIMARY KEY(profile_id, key),
            FOREIGN KEY(profile_id) REFERENCES profiles(id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS workout_sessions (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            profile_id INTEGER NOT NULL,
            original_due_at TEXT NOT NULL,
            due_at TEXT NOT NULL,
            started_at TEXT NULL,
            completed_at TEXT NULL,
            status TEXT NOT NULL,
            snooze_count INTEGER NOT NULL DEFAULT 0,
            focus TEXT NOT NULL DEFAULT '',
            difficulty INTEGER NOT NULL DEFAULT 1,
            duration_sec INTEGER NOT NULL DEFAULT 0,
            created_at TEXT NOT NULL,
            FOREIGN KEY(profile_id) REFERENCES profiles(id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS workout_exercises (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            session_id INTEGER NOT NULL,
            exercise_key TEXT NOT NULL,
            ordinal INTEGER NOT NULL,
            seconds_planned INTEGER NOT NULL,
            completed INTEGER NOT NULL DEFAULT 0,
            skipped INTEGER NOT NULL DEFAULT 0,
            started_at TEXT NULL,
            completed_at TEXT NULL,
            FOREIGN KEY(session_id) REFERENCES workout_sessions(id) ON DELETE CASCADE
        );

        CREATE INDEX IF NOT EXISTS ix_sessions_due ON workout_sessions(profile_id, due_at);
        CREATE INDEX IF NOT EXISTS ix_sessions_status ON workout_sessions(profile_id, status);
        CREATE INDEX IF NOT EXISTS ix_exercises_session ON workout_exercises(session_id, ordinal);
        """;
        cmd.ExecuteNonQuery();

        using var count = cn.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM profiles;";
        var n = Convert.ToInt32(count.ExecuteScalar());
        if (n == 0)
        {
            using var insert = cn.CreateCommand();
            insert.CommandText = "INSERT INTO profiles(name, created_at) VALUES ('Default', $now);";
            insert.Parameters.AddWithValue("$now", Now());
            insert.ExecuteNonQuery();
        }
    }

    public void MarkInterruptedSessions()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        UPDATE workout_sessions
        SET status = 'interrupted'
        WHERE profile_id = 1 AND status IN ('ready','active','planned');
        """;
        cmd.ExecuteNonQuery();
    }

    public long CreateSession(DateTimeOffset originalDue, DateTimeOffset due, int snoozeCount)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        INSERT INTO workout_sessions(profile_id, original_due_at, due_at, status, snooze_count, created_at)
        VALUES (1, $original, $due, 'ready', $snoozes, $now);
        SELECT last_insert_rowid();
        """;
        cmd.Parameters.AddWithValue("$original", Iso(originalDue));
        cmd.Parameters.AddWithValue("$due", Iso(due));
        cmd.Parameters.AddWithValue("$snoozes", snoozeCount);
        cmd.Parameters.AddWithValue("$now", Now());
        return (long)(cmd.ExecuteScalar() ?? 0L);
    }

    public void UpdateSnooze(long sessionId, DateTimeOffset due, int snoozeCount)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "UPDATE workout_sessions SET due_at=$due, snooze_count=$count, status='planned' WHERE id=$id;";
        cmd.Parameters.AddWithValue("$due", Iso(due));
        cmd.Parameters.AddWithValue("$count", snoozeCount);
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.ExecuteNonQuery();
    }

    public void BeginSession(long sessionId, WorkoutPlan plan, Difficulty difficulty)
    {
        using var cn = Open();
        using var tx = cn.BeginTransaction();

        using (var cmd = cn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
            UPDATE workout_sessions
            SET started_at=$started, status='active', focus=$focus, difficulty=$difficulty
            WHERE id=$id;
            """;
            cmd.Parameters.AddWithValue("$started", Now());
            cmd.Parameters.AddWithValue("$focus", plan.Focus);
            cmd.Parameters.AddWithValue("$difficulty", (int)difficulty);
            cmd.Parameters.AddWithValue("$id", sessionId);
            cmd.ExecuteNonQuery();
        }

        for (var i = 0; i < plan.Steps.Count; i++)
        {
            using var cmd = cn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
            INSERT INTO workout_exercises(session_id, exercise_key, ordinal, seconds_planned)
            VALUES ($session, $key, $ordinal, $seconds);
            """;
            cmd.Parameters.AddWithValue("$session", sessionId);
            cmd.Parameters.AddWithValue("$key", plan.Steps[i].Exercise.Key);
            cmd.Parameters.AddWithValue("$ordinal", i);
            cmd.Parameters.AddWithValue("$seconds", plan.Steps[i].Seconds);
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public void MarkExerciseStarted(long sessionId, int ordinal)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        UPDATE workout_exercises
        SET started_at=$now, completed=0, skipped=0, completed_at=NULL
        WHERE session_id=$session AND ordinal=$ordinal;
        """;
        cmd.Parameters.AddWithValue("$now", Now());
        cmd.Parameters.AddWithValue("$session", sessionId);
        cmd.Parameters.AddWithValue("$ordinal", ordinal);
        cmd.ExecuteNonQuery();
    }

    public void CompleteExercise(long sessionId, int ordinal, bool skipped)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        UPDATE workout_exercises
        SET completed=$completed, skipped=$skipped, completed_at=$now
        WHERE session_id=$session AND ordinal=$ordinal;
        """;
        cmd.Parameters.AddWithValue("$completed", skipped ? 0 : 1);
        cmd.Parameters.AddWithValue("$skipped", skipped ? 1 : 0);
        cmd.Parameters.AddWithValue("$now", Now());
        cmd.Parameters.AddWithValue("$session", sessionId);
        cmd.Parameters.AddWithValue("$ordinal", ordinal);
        cmd.ExecuteNonQuery();
    }

    public void CompleteSession(long sessionId, int durationSec)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        UPDATE workout_sessions
        SET completed_at=$done, status='completed', duration_sec=$duration
        WHERE id=$id;
        """;
        cmd.Parameters.AddWithValue("$done", Now());
        cmd.Parameters.AddWithValue("$duration", durationSec);
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.ExecuteNonQuery();
    }

    public void SkipSession(long sessionId)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "UPDATE workout_sessions SET status='skipped', completed_at=$now WHERE id=$id;";
        cmd.Parameters.AddWithValue("$now", Now());
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.ExecuteNonQuery();
    }

    public string? GetLastCompletedFocusToday()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT focus
        FROM workout_sessions
        WHERE profile_id=1
          AND status='completed'
          AND substr(due_at,1,10)=$date
          AND focus <> ''
        ORDER BY completed_at DESC
        LIMIT 1;
        """;
        cmd.Parameters.AddWithValue("$date", DateTime.Today.ToString("yyyy-MM-dd"));
        return cmd.ExecuteScalar() as string;
    }

    public Dictionary<string, int> GetFocusCountsToday()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT focus, COUNT(*)
        FROM workout_sessions
        WHERE profile_id=1
          AND status='completed'
          AND substr(due_at,1,10)=$date
          AND focus <> ''
        GROUP BY focus;
        """;
        cmd.Parameters.AddWithValue("$date", DateTime.Today.ToString("yyyy-MM-dd"));
        using var reader = cmd.ExecuteReader();
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            result[reader.GetString(0)] = Convert.ToInt32(reader.GetInt64(1));
        return result;
    }

    public IReadOnlyList<string> GetRecentExerciseKeysToday(int limit = 10)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT e.exercise_key
        FROM workout_exercises e
        JOIN workout_sessions s ON s.id=e.session_id
        WHERE s.profile_id=1
          AND s.status='completed'
          AND substr(s.due_at,1,10)=$date
        ORDER BY e.id DESC
        LIMIT $limit;
        """;
        cmd.Parameters.AddWithValue("$date", DateTime.Today.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$limit", limit);
        using var reader = cmd.ExecuteReader();
        var result = new List<string>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result;
    }

    public HistoryMetrics GetMetrics(int days, DayOfWeek weekStart = DayOfWeek.Monday)
    {
        var start = HistoryStartDate(DateTime.Today, days, weekStart).ToString("yyyy-MM-dd");
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT
            COUNT(*) AS planned,
            SUM(CASE WHEN status='completed' THEN 1 ELSE 0 END) AS completed,
            SUM(CASE WHEN status IN ('skipped','interrupted') THEN 1 ELSE 0 END) AS skipped,
            COALESCE(SUM(snooze_count),0) AS snoozes,
            COALESCE(AVG(
                CASE WHEN started_at IS NOT NULL
                     THEN MAX(0, (julianday(started_at) - julianday(due_at)) * 24 * 60)
                     ELSE NULL END
            ),0) AS avg_delay,
            COALESCE(SUM(CASE WHEN status='completed' THEN duration_sec ELSE 0 END),0) / 60.0 AS movement_minutes
        FROM workout_sessions
        WHERE profile_id=1 AND substr(due_at,1,10) >= $start;
        """;
        cmd.Parameters.AddWithValue("$start", start);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return new HistoryMetrics(0, 0, 0, 0, 0, 0);
        return new HistoryMetrics(
            r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetInt64(0)),
            r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetInt64(1)),
            r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetInt64(2)),
            r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetInt64(3)),
            r.IsDBNull(4) ? 0 : r.GetDouble(4),
            r.IsDBNull(5) ? 0 : r.GetDouble(5));
    }

    public IReadOnlyList<DayStat> GetDailyStats(int days, DayOfWeek weekStart = DayOfWeek.Monday)
    {
        var startDate = HistoryStartDate(DateTime.Today, days, weekStart);
        var start = startDate.ToString("yyyy-MM-dd");

        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT substr(due_at,1,10) AS day,
               COUNT(*) AS planned,
               SUM(CASE WHEN status='completed' THEN 1 ELSE 0 END) AS completed,
               COALESCE(SUM(snooze_count),0) AS snoozes,
               COALESCE(SUM(CASE WHEN status='completed' THEN duration_sec ELSE 0 END),0) / 60.0 AS minutes
        FROM workout_sessions
        WHERE profile_id=1 AND substr(due_at,1,10) >= $start
        GROUP BY day
        ORDER BY day;
        """;
        cmd.Parameters.AddWithValue("$start", start);

        var map = new Dictionary<DateTime, DayStat>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            if (!DateTime.TryParseExact(r.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var day))
                continue;
            map[day] = new DayStat(day, Convert.ToInt32(r.GetInt64(1)), Convert.ToInt32(r.GetInt64(2)), Convert.ToInt32(r.GetInt64(3)), r.GetDouble(4));
        }

        var result = new List<DayStat>();
        for (var d = startDate; d <= DateTime.Today; d = d.AddDays(1))
            result.Add(map.TryGetValue(d, out var stat) ? stat : new DayStat(d, 0, 0, 0, 0));
        return result;
    }

    internal static DateTime HistoryStartDate(DateTime today, int days, DayOfWeek weekStart)
    {
        if (days == 7)
            return today.Date.AddDays(-((7 + (int)today.DayOfWeek - (int)weekStart) % 7));
        return today.Date.AddDays(-(Math.Max(1, days) - 1));
    }

    public IReadOnlyList<SessionSummary> GetRecentSessions(int limit = 12)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT id, due_at, started_at, completed_at, status, focus, snooze_count, duration_sec
        FROM workout_sessions
        WHERE profile_id=1
        ORDER BY id DESC
        LIMIT $limit;
        """;
        cmd.Parameters.AddWithValue("$limit", limit);
        using var r = cmd.ExecuteReader();
        return ReadSessions(r);
    }

    public IReadOnlyList<SessionSummary> GetSessionsInDateRange(DateTime from, DateTime through)
    {
        if (from.Date > through.Date) throw new ArgumentException("Start date must precede end date.", nameof(from));
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT id, due_at, started_at, completed_at, status, focus, snooze_count, duration_sec
        FROM workout_sessions
        WHERE profile_id=1 AND substr(due_at,1,10) BETWEEN $from AND $through
        ORDER BY due_at DESC, id DESC;
        """;
        cmd.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var r = cmd.ExecuteReader();
        return ReadSessions(r);
    }

    public IReadOnlyList<SessionExerciseSummary> GetSessionExercises(long sessionId)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        SELECT e.exercise_key, e.ordinal, e.seconds_planned, e.completed, e.skipped,
               e.started_at, e.completed_at
        FROM workout_exercises e
        JOIN workout_sessions s ON s.id=e.session_id
        WHERE s.profile_id=1 AND e.session_id=$session
        ORDER BY e.ordinal, e.id;
        """;
        cmd.Parameters.AddWithValue("$session", sessionId);
        using var r = cmd.ExecuteReader();
        var list = new List<SessionExerciseSummary>();
        while (r.Read())
            list.Add(new SessionExerciseSummary(
                r.GetString(0), r.GetInt32(1), r.GetInt32(2),
                r.GetInt64(3) != 0, r.GetInt64(4) != 0,
                r.IsDBNull(5) ? null : Parse(r.GetString(5)).LocalDateTime,
                r.IsDBNull(6) ? null : Parse(r.GetString(6)).LocalDateTime));
        return list;
    }

    public int GetIntSetting(string key, int fallback)
        => int.TryParse(GetSetting(key), out var value) ? value : fallback;

    public bool GetBoolSetting(string key, bool fallback)
    {
        var value = GetSetting(key);
        if (value is null) return fallback;
        return value is "1" or "true" or "True";
    }

    public string? GetSetting(string key)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE profile_id=1 AND key=$key;";
        cmd.Parameters.AddWithValue("$key", key);
        return cmd.ExecuteScalar() as string;
    }

    public void SetSetting(string key, string value)
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
        INSERT INTO settings(profile_id,key,value) VALUES(1,$key,$value)
        ON CONFLICT(profile_id,key) DO UPDATE SET value=excluded.value;
        """;
        cmd.Parameters.AddWithValue("$key", key);
        cmd.Parameters.AddWithValue("$value", value);
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var cn = new SqliteConnection(_connectionString);
        cn.Open();
        using var pragma = cn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys=ON;";
        pragma.ExecuteNonQuery();
        return cn;
    }

    private static string Now() => DateTimeOffset.Now.ToString("O");
    private static string Iso(DateTimeOffset value) => value.ToString("O");
    private static DateTimeOffset Parse(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);

    private static IReadOnlyList<SessionSummary> ReadSessions(SqliteDataReader r)
    {
        var list = new List<SessionSummary>();
        while (r.Read())
            list.Add(new SessionSummary(
                r.GetInt64(0), Parse(r.GetString(1)).LocalDateTime,
                r.IsDBNull(2) ? null : Parse(r.GetString(2)).LocalDateTime,
                r.IsDBNull(3) ? null : Parse(r.GetString(3)).LocalDateTime,
                r.GetString(4), r.GetString(5), r.GetInt32(6), r.GetInt32(7)));
        return list;
    }
}
