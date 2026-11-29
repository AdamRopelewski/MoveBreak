using System.Text.Json;
using MoveBreak.Models;

namespace MoveBreak.Services;

internal static class ExerciseCatalog
{
    private static readonly HashSet<string> Focuses = ["Legs", "Push", "Core", "Posterior", "Posture", "Circulation"];
    private static readonly Lazy<IReadOnlyList<ExerciseDefinition>> Catalog = new(() =>
        Load(ResolveCatalogPath()));

    public static IReadOnlyList<ExerciseDefinition> All => Catalog.Value;

    public static string ResolveCatalogPath()
    {
        var userCatalog = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MoveBreak", "exercises.json");
        if (File.Exists(userCatalog))
            return userCatalog;
        return Path.Combine(AppContext.BaseDirectory, "Data", "exercises.json");
    }

    public static string? ResolveMediaPath(string mediaFile)
    {
        if (string.IsNullOrEmpty(mediaFile)) return null;
        var userMedia = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MoveBreak", "Assets", "Exercises", mediaFile);
        if (File.Exists(userMedia))
            return userMedia;
        var bundled = Path.Combine(AppContext.BaseDirectory, "Assets", "Exercises", mediaFile);
        return File.Exists(bundled) ? bundled : null;
    }

    public static IReadOnlyList<ExerciseDefinition> Load(string path, IList<string>? errors = null, bool logErrors = true)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("Root must be an array.");

            var result = new List<ExerciseDefinition>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var index = 0;
            foreach (var item in document.RootElement.EnumerateArray())
            {
                index++;
                try
                {
                    if (item.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Entry must be an object.");
                    var key = RequiredString(item, "key");
                    var focus = RequiredString(item, "focus");
                    if (!Focuses.Contains(focus)) throw new InvalidDataException($"Invalid focus '{focus}'.");
                    var difficultyText = RequiredString(item, "difficulty");
                    if (!Enum.TryParse<Difficulty>(difficultyText, false, out var difficulty) || !Enum.IsDefined(difficulty))
                        throw new InvalidDataException($"Invalid difficulty '{difficultyText}'.");
                    var patternText = RequiredString(item, "pattern");
                    if (!Enum.TryParse<MovementPattern>(patternText, false, out var pattern) || !Enum.IsDefined(pattern) || pattern == MovementPattern.Unknown || patternText != pattern.ToString())
                        throw new InvalidDataException($"Invalid pattern '{patternText}'.");
                    var regionText = OptionalString(item, "mobilityRegion") ?? "None";
                    if (!Enum.TryParse<MobilityRegion>(regionText, false, out var region) || !Enum.IsDefined(region) || regionText != region.ToString() || (pattern == MovementPattern.Mobility) != (region != MobilityRegion.None))
                        throw new InvalidDataException($"Invalid mobilityRegion '{regionText}'.");
                    var enabled = OptionalBool(item, "enabled", true);
                    var mediaFile = OptionalString(item, "mediaFile");
                    if (mediaFile is not null)
                    {
                        if (!mediaFile.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) ||
                            Path.GetFileName(mediaFile) != mediaFile || mediaFile.Contains('\\') || mediaFile.Contains('/'))
                            throw new InvalidDataException($"Invalid mediaFile '{mediaFile}'.");
                    }
                    var mediaSource = OptionalUrl(item, "mediaSourceUrl");
                    var sha = OptionalString(item, "mediaSha256");
                    if (sha is not null && (sha.Length != 64 || !sha.All(Uri.IsHexDigit)))
                        throw new InvalidDataException("mediaSha256 must contain 64 hexadecimal digits.");

                    var name = RequiredString(item, "name");
                    var suggested = RequiredString(item, "suggested");
                    var instruction = RequiredString(item, "instruction");
                    var mediaAuthor = OptionalString(item, "mediaAuthor");
                    var mediaLicense = OptionalString(item, "mediaLicense");
                    var techniqueSource = RequiredUrl(item, "techniqueSourceUrl");
                    var requiresFloor = RequiredBool(item, "requiresFloor");
                    var requiresWall = OptionalBool(item, "requiresWall", false);
                    var isCirculation = RequiredBool(item, "isCirculation");
                    var isPosture = RequiredBool(item, "isPosture");
                    if (!keys.Add(key)) throw new InvalidDataException($"Duplicate key '{key}'.");
                    if (!enabled) continue;
                    if (mediaFile is not null)
                    {
                        var mediaPath = ResolveMediaPath(mediaFile);
                        if (mediaPath is null)
                        {
                            var expectedPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Exercises", mediaFile);
                            if (logErrors) ErrorLog.Write(new FileNotFoundException("Exercise GIF is missing; using no visualization.", expectedPath));
                            mediaFile = null;
                        }
                    }
                    result.Add(new ExerciseDefinition(key, name, focus, difficulty, suggested, instruction,
                        mediaFile ?? "", mediaSource ?? "", mediaAuthor ?? "", mediaLicense ?? "", techniqueSource,
                        requiresFloor, isCirculation, isPosture, sha, requiresWall, pattern, region));
                }
                catch (Exception ex)
                {
                    var message = $"{path}: entry {index}: {ex.Message}";
                    errors?.Add(message);
                    if (logErrors) ErrorLog.Write(new InvalidDataException(message, ex));
                }
            }

            if (result.Count == 0) throw new InvalidDataException("No valid exercises found.");
            return result;
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            if (logErrors) ErrorLog.Write(ex);
            throw new InvalidDataException($"Nie można wczytać katalogu ćwiczeń: {path}. Sprawdź plik i log MoveBreak.", ex);
        }
    }

    private static string RequiredString(JsonElement item, string name) =>
        OptionalString(item, name) ?? throw new InvalidDataException($"{name} must be a nonempty string.");

    private static string? OptionalString(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidDataException($"{name} must be a nonempty string.");
        return value.GetString()!.Trim();
    }

    private static string RequiredUrl(JsonElement item, string name) =>
        OptionalUrl(item, name) ?? throw new InvalidDataException($"{name} is required.");

    private static string? OptionalUrl(JsonElement item, string name)
    {
        var value = OptionalString(item, name);
        if (value is null) return null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException($"{name} must be an HTTPS URL.");
        return value;
    }

    private static bool RequiredBool(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value) ||
            (value.ValueKind != JsonValueKind.True && value.ValueKind != JsonValueKind.False))
            throw new InvalidDataException($"{name} must be a boolean.");
        return value.GetBoolean();
    }

    private static bool OptionalBool(JsonElement item, string name, bool fallback) =>
        item.TryGetProperty(name, out _) ? RequiredBool(item, name) : fallback;

    public static ExerciseDefinition ByKey(string key) =>
        All.First(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
}
