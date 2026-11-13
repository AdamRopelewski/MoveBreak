using System.Text.Json.Nodes;
using MoveBreak.Services;

internal static class CatalogSmoke
{
    public static void Run(List<string> errors)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Data", "exercises.json");
        var path = Path.Combine(Path.GetTempPath(), "MoveBreak-catalog-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            foreach (var variant in new[] { "missing", "invalid", "region" })
            {
                var entries = JsonNode.Parse(File.ReadAllText(source))!.AsArray();
                var entry = entries[0]!.AsObject();
                if (variant == "missing") entry.Remove("pattern");
                else if (variant == "invalid") entry["pattern"] = "Bogus";
                else entry["mobilityRegion"] = "Hip";
                File.WriteAllText(path, entries.ToJsonString());
                var failures = new List<string>();
                var result = ExerciseCatalog.Load(path, failures, logErrors: false);
                if (failures.Count != 1 || result.Count != entries.Count - 1)
                    errors.Add($"Catalog accepted invalid {variant} metadata.");
            }
            var mediaEntries = JsonNode.Parse(File.ReadAllText(source))!.AsArray();
            var noMediaEntry = mediaEntries[0]!.AsObject();
            noMediaEntry.Remove("mediaFile");
            noMediaEntry.Remove("mediaSha256");
            File.WriteAllText(path, mediaEntries.ToJsonString());
            var noMedia = ExerciseCatalog.Load(path, logErrors: false);
            if (noMedia.Count != mediaEntries.Count || noMedia[0].MediaFile.Length != 0)
                errors.Add("An exercise without media failed to load.");
            mediaEntries[0]!["mediaFile"] = "missing-smoke.gif";
            File.WriteAllText(path, mediaEntries.ToJsonString());
            var missingMedia = ExerciseCatalog.Load(path, logErrors: false);
            if (missingMedia.Count(x => x.MediaFile.Length > 0) == mediaEntries.Count(x => x!["mediaFile"] is not null))
                errors.Add("Missing referenced media was not detected.");
        }
        catch (Exception ex) { errors.Add("Catalog smoke failed: " + ex.Message); }
        finally { File.Delete(path); }
    }
}
