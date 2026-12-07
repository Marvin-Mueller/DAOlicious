using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Operations;

/// <summary>
/// "Download everything" for the household: a ZIP with the people, groups, lists, plans,
/// markets, notes and per-recipe extras exactly as stored (JSON), plus every recipe as
/// readable JSON (<c>recipes.json</c>). Unlike the ops backup (<see cref="BackupArchive"/>)
/// it is meant for people, not for a restore: no SQLite file, no caches, no images, and
/// nothing that signs anyone in or opens a shared link.
/// </summary>
public static class DataExport
{
    /// <summary>Name of the recipe file inside the ZIP.</summary>
    public const string RecipesEntry = "recipes.json";

    /// <summary>
    /// Data files left out: the passkey accounts (sign-in data) and the token of the
    /// public Bring! link (whoever has it can read the list).
    /// </summary>
    public static IReadOnlyList<string> Excluded { get; } = [AccountStore.FileName, ShoppingShareStore.FileName];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        // Umlauts and °C as written, so the file reads like the recipe (HTML-sensitive characters stay escaped).
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    /// <summary>Writes the ZIP and returns the number of recipes in it.</summary>
    public static int Write(OpsPaths paths, IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras, Stream output, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(paths);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);

        var all = Recipes(recipes, extras);
        AddJson(zip, RecipesEntry, all);
        AddFile(zip, paths.ProfilesPath, "profiles.json", now);
        AddFile(zip, paths.GroupsPath, "groups.json", now);
        var configDir = Path.GetDirectoryName(Path.GetFullPath(paths.ProfilesPath))!;
        foreach (var name in DataFiles.NextToProfiles.Except(Excluded, StringComparer.Ordinal))
        {
            AddFile(zip, Path.Combine(configDir, name), name, now);
        }

        AddJson(zip, "export.json", new ExportInfo(now, paths.Version, all.Count));
        return all.Count;
    }

    /// <summary>
    /// Every recipe (red ones too) in its German original, as people read it. Recipes in the
    /// trash (deleted, still restorable) are left out, as on the list.
    /// </summary>
    public static IReadOnlyList<RecipeExport> Recipes(IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        return [.. recipes.Query(new RecipeFilter(HideRed: false))
            .Where(r => !(extras.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))
            .Select(r => recipes.GetById(r.Id))
            .OfType<RecipeDetail>()
            .OrderBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Id, StringComparer.Ordinal)
            .Select(RecipeExport.From)];
    }

    private static void AddJson<T>(ZipArchive zip, string name, T value)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        JsonSerializer.Serialize(stream, value, Json);
    }

    /// <summary>Copies a data file as it is; stores replace files atomically, so this sees the old or the new one.</summary>
    private static void AddFile(ZipArchive zip, string path, string name, DateTimeOffset now)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = now;
        using var target = entry.Open();
        using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        source.CopyTo(target);
    }
}

/// <summary>What the ZIP is: when, from which app version, how many recipes.</summary>
public sealed record ExportInfo(DateTimeOffset ExportedAt, string AppVersion, int Recipes);

/// <summary>One recipe in the export: what a person needs to cook it again elsewhere.</summary>
public sealed record RecipeExport(
    string Id,
    string Title,
    string? SourceUrl,
    string? Origin,
    int? Servings,
    int? PrepTimeMinutes,
    int? CookTimeMinutes,
    int? TotalTimeMinutes,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Instructions,
    string Verdict)
{
    /// <summary>Maps the stored recipe; the verdict is the stored default one (green/yellow/red).</summary>
    public static RecipeExport From(RecipeDetail r)
    {
        ArgumentNullException.ThrowIfNull(r);
        return new(
            r.Id,
            r.Title,
            string.IsNullOrWhiteSpace(r.SourceUrl) || r.SourceUrl == "manual" ? null : r.SourceUrl,
            r.Origin,
            r.Servings,
            r.PrepTimeMinutes,
            r.CookTimeMinutes,
            r.TotalTimeMinutes,
            r.Tags ?? [],
            [.. r.Ingredients.Select(i => i.RawText)],
            r.Instructions,
            r.Verdict switch
            {
                Domain.Verdict.Green => "green",
                Domain.Verdict.Yellow => "yellow",
                Domain.Verdict.Red => "red",
                _ => "unknown",
            });
    }
}
