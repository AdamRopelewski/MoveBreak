using System.Drawing;
using System.Drawing.Imaging;
using MoveBreak.Models;
using MoveBreak.Services;

var errors = new List<string>();
var catalogPath = Path.Combine(AppContext.BaseDirectory, "Data", "exercises.json");
IReadOnlyList<ExerciseDefinition> all;
try { all = ExerciseCatalog.Load(catalogPath, errors); }
catch (InvalidDataException ex)
{
    errors.Add(ex.Message);
    all = [];
}

if (all.Select(x => x.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != all.Count)
    errors.Add("Exercise keys are not unique.");
if (!all.Any(x => x.Difficulty == Difficulty.Easy && !x.RequiresFloor))
    errors.Add("At least one easy standing exercise is required for default scheduling.");
if (!all.Any(x => !x.IsCirculation))
    errors.Add("At least one main focus exercise is required.");
if (all.Any(x => System.Text.RegularExpressions.Regex.IsMatch(x.Key, @"(^|_)wall($|_)", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                 System.Text.RegularExpressions.Regex.IsMatch(x.Name, @"\b(wall|ścian\w*)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
    errors.Add("Wall exercises must be disabled.");

foreach (var exercise in all)
{
    if (!Uri.TryCreate(exercise.MediaSourceUrl, UriKind.Absolute, out var mediaUrl) || mediaUrl.Scheme != "https" ||
        !Uri.TryCreate(exercise.TechniqueSourceUrl, UriKind.Absolute, out var techniqueUrl) || techniqueUrl.Scheme != "https")
        errors.Add($"Invalid source URL: {exercise.Key}");

    var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Exercises", exercise.MediaFile);
    try
    {
        using var image = Image.FromFile(path);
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

if (errors.Count == 0)
{
    Console.WriteLine($"PASS: {all.Count} enabled exercises, JSON, sources and animated GIFs.");
    return 0;
}

foreach (var error in errors) Console.WriteLine("FAIL: " + error);
return 1;
