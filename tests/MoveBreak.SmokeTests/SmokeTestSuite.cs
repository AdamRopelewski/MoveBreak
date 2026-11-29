using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MoveBreak.Models;
using MoveBreak.Services;
using Xunit;

public sealed class SmokeTestSuite
{
    private static void AssertNoErrors(Action<List<string>> run)
    {
        var errors = new List<string>();
        run(errors);
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public void History_Smoke() => AssertNoErrors(HistorySmoke.Run);

    [Fact]
    public void RecentHistory_Smoke() => AssertNoErrors(RecentHistorySmoke.Run);

    [Fact]
    public void Scheduler_Smoke() => AssertNoErrors(SchedulerSmoke.Run);

    [Fact]
    public void PatternStats_Smoke() => AssertNoErrors(PatternStatsSmoke.Run);

    [Fact]
    public void SessionFlow_Smoke() => AssertNoErrors(FlowSmoke.Run);

    [Fact]
    public void Catalog_Smoke() => AssertNoErrors(CatalogSmoke.Run);

    [Fact]
    public void BackupIfNeeded_CapturesUncheckpointedWalWrites()
    {
        var dir = Path.Combine(Path.GetTempPath(), "MoveBreak-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var dbPath = Path.Combine(dir, "movebreak.db");
            var db = new Database(dbPath);
            db.Initialize();

            // Write inside WAL mode while keeping a connection open so SQLite holds the data in -wal
            using (var keepWal = new SqliteConnection($"Data Source={dbPath}"))
            {
                keepWal.Open();
                using (var cmd = keepWal.CreateCommand())
                {
                    cmd.CommandText = "PRAGMA wal_autocheckpoint=0;";
                    cmd.ExecuteNonQuery();
                }

                db.SetSetting("backup_wal_marker", "preserved");
                Assert.True(File.Exists(dbPath + "-wal") && new FileInfo(dbPath + "-wal").Length > 0,
                    "Expected uncheckpointed data in WAL file.");

                db.BackupIfNeeded();
            }

            var backupFile = Path.Combine(dir, "backups", $"movebreak-{DateTime.Today:yyyy-MM-dd}.db");
            Assert.True(File.Exists(backupFile), "Expected daily backup file to be created.");

            var restored = new Database(backupFile);
            Assert.Equal("preserved", restored.GetSetting("backup_wal_marker"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void MediaAndCatalogIntegrity_Smoke()
    {
        var errors = new List<string>();
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "Data", "exercises.json");
        var all = ExerciseCatalog.Load(catalogPath, errors);

        if (all.Select(x => x.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != all.Count)
            errors.Add("Exercise keys are not unique.");
        if (!all.Any(x => x.Difficulty == Difficulty.Easy && !x.RequiresFloor && !x.RequiresWall))
            errors.Add("At least one easy standing exercise is required for default scheduling.");
        if (!all.Any(x => !x.IsCirculation))
            errors.Add("At least one main focus exercise is required.");

        var monday = Database.HistoryStartDate(new DateTime(2026, 9, 27), 7, DayOfWeek.Monday);
        var sunday = Database.HistoryStartDate(new DateTime(2026, 9, 28), 7, DayOfWeek.Sunday);
        if (new AppSettings().WeekStart != DayOfWeek.Monday ||
            monday != new DateTime(2026, 9, 21) || sunday != new DateTime(2026, 9, 27))
            errors.Add("History week start is incorrect across a week boundary.");

        using (var document = JsonDocument.Parse(File.ReadAllText(catalogPath)))
        {
            var entries = document.RootElement.EnumerateArray().ToArray();
            if (all.Count != entries.Length)
                errors.Add($"Expected every JSON exercise to load: {all.Count}/{entries.Length}.");
            if (entries.Any(entry => !entry.GetProperty("enabled").GetBoolean()))
                errors.Add("All exercises must be enabled.");
            if (all.Count(exercise => exercise.MediaFile.Length > 0) != entries.Count(entry => entry.TryGetProperty("mediaFile", out _)))
                errors.Add("A referenced exercise GIF is missing.");
            foreach (var entry in entries)
            {
                var key = entry.GetProperty("key").GetString()!;
                var name = entry.GetProperty("name").GetString()!;
                if (!System.Text.RegularExpressions.Regex.IsMatch(key, @"(^|_)wall($|_)", System.Text.RegularExpressions.RegexOptions.IgnoreCase) &&
                    !System.Text.RegularExpressions.Regex.IsMatch(name, @"\b(wall|ścian\w*)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    continue;
                if (!entry.TryGetProperty("requiresWall", out var wall) || wall.ValueKind != JsonValueKind.True)
                    errors.Add($"Missing wall requirement: {key}");
            }
        }

        foreach (var exercise in all)
        {
            if (!Uri.TryCreate(exercise.TechniqueSourceUrl, UriKind.Absolute, out var techniqueUrl) || techniqueUrl.Scheme != "https")
                errors.Add($"Invalid source URL: {exercise.Key}");
            if (exercise.MediaFile.Length == 0) continue;
            if ((exercise.MediaSourceUrl.Length > 0 || exercise.MediaAuthor.Length > 0 || exercise.MediaLicense.Length > 0) &&
                (!Uri.TryCreate(exercise.MediaSourceUrl, UriKind.Absolute, out var mediaUrl) || mediaUrl.Scheme != "https" ||
                 exercise.MediaAuthor.Length == 0 || exercise.MediaLicense.Length == 0))
                errors.Add($"Invalid media attribution: {exercise.Key}");

            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Exercises", exercise.MediaFile);
            try
            {
                using var image = Image.FromFile(path);
                if (new[] { "bird_dog", "seated_thoracic_rotation", "seated_hip_march", "kneeling_hip_flexor_stretch" }.Contains(exercise.Key))
                {
                    if (image.Width != 480 || image.Height != 480)
                        errors.Add($"Unexpected dimensions for {exercise.MediaFile}: {image.Width}x{image.Height}.");
                    for (var frame = 0; frame < image.GetFrameCount(FrameDimension.Time); frame++)
                    {
                        image.SelectActiveFrame(FrameDimension.Time, frame);
                        if (((Bitmap)image).GetPixel(0, 0).A != 0)
                            errors.Add($"Opaque background in {exercise.MediaFile}, frame {frame}.");
                    }
                }
                if (image.RawFormat.Guid != ImageFormat.Gif.Guid ||
                    !image.FrameDimensionsList.Contains(FrameDimension.Time.Guid) ||
                    image.GetFrameCount(FrameDimension.Time) < 2)
                    errors.Add($"GIF has no animation: {exercise.MediaFile}");
                if (exercise.MediaSha256 is not null)
                {
                    var actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
                    if (!actual.Equals(exercise.MediaSha256, StringComparison.OrdinalIgnoreCase))
                        errors.Add($"SHA-256 mismatch: {exercise.MediaFile}");
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Invalid media {exercise.MediaFile}: {ex.Message}");
            }
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }
}
