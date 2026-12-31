using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Operations;

/// <summary>
/// "Download everything" for the downloader's household: a ZIP with the people, groups, lists, plans,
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
    /// Data files left out: the passkey accounts (sign-in data), the token of the public
    /// Bring! link (whoever has it can read the list) and the food diary as a whole (health
    /// data per person: only the diaries the downloader may see go in, ADR 0025), the reminders
    /// (each belongs to one device and account, a restore keeps them, ADR 0049), the guest
    /// invitations and the links for hosts (short-lived links for one meal, docs/features/guests.md
    /// and docs/features/host-guide.md), and the history (it names whose meals were added when, and is
    /// only good for an undo, docs/features/history.md).
    /// </summary>
    public static IReadOnlyList<string> Excluded { get; } =
        [AccountStore.FileName, ShoppingShareStore.FileName, DiaryStore.FileName, Reminders.ReminderStore.FileName,
            Guests.GuestInviteStore.FileName, EatingOut.HostGuideStore.FileName, History.HistoryStore.FileName];

    /// <summary>How the diary is written into the ZIP (enums as names); the restore reads it the same way.</summary>
    internal static readonly JsonSerializerOptions DiaryJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        // Umlauts and °C as written, so the file reads like the recipe (HTML-sensitive characters stay escaped).
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    /// <summary>Writes the ZIP and returns the number of recipes in it.</summary>
    /// <param name="household">The downloader's household: only its files go in (ADR 0036, decision 9).</param>
    /// <param name="version">App version, recorded in <c>export.json</c>.</param>
    /// <param name="recipes">Recipe read path.</param>
    /// <param name="extras">Per-recipe extras.</param>
    /// <param name="output">Stream the ZIP goes to.</param>
    /// <param name="now">Time of the export.</param>
    /// <param name="diary">Diary entries the downloader may see (<see cref="DiaryAccess"/>); none = no diary file.</param>
    public static int Write(HouseholdFiles household, string version, IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras,
        Stream output, DateTimeOffset now, IReadOnlyList<DiaryEntry>? diary = null)
    {
        ArgumentNullException.ThrowIfNull(household);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);

        var all = Recipes(recipes, extras);
        AddJson(zip, RecipesEntry, all);
        foreach (var (name, path) in household.All().Where(f => !Excluded.Contains(f.Name, StringComparer.Ordinal)))
        {
            AddFile(zip, path, name, now);
        }

        if (diary is { Count: > 0 })
        {
            AddJson(zip, DiaryStore.FileName, diary, DiaryJson);
        }

        AddJson(zip, "export.json", new ExportInfo(now, version, all.Count));
        return all.Count;
    }

    /// <summary>
    /// Every recipe (red ones too) in its German original, as people read it, with the household's
    /// own version next to it where it keeps one (<see cref="RecipeExport.Ours"/>).
    /// Recipes in the trash (deleted, still restorable) are left out, as on the list.
    /// </summary>
    public static IReadOnlyList<RecipeExport> Recipes(IRecipeQuery recipes, IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        return [.. recipes.Query(new RecipeFilter(HideRed: false))
            .Where(r => !(extras.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))
            .Select(r => (Original: recipes.GetOriginal(r.Id), Shown: recipes.GetById(r.Id)))
            .Where(r => r.Original is not null)
            .OrderBy(r => r.Original!.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Original!.Id, StringComparer.Ordinal)
            .Select(r => RecipeExport.From(r.Original!) with { Ours = r.Shown is { Own: not null } own ? OwnVersionExport.From(own) : null })];
    }

    private static void AddJson<T>(ZipArchive zip, string name, T value, JsonSerializerOptions? options = null)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        JsonSerializer.Serialize(stream, value, options ?? Json);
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
    /// <summary>The household's own version of the recipe; null when it keeps none.</summary>
    public OwnVersionExport? Ours { get; init; }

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

/// <summary>A household's own version in the export: its text as the household cooks it.</summary>
public sealed record OwnVersionExport(
    string Title,
    int? Servings,
    int? PrepTimeMinutes,
    int? CookTimeMinutes,
    int? TotalTimeMinutes,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Instructions,
    int? RestTimeMinutes = null)
{
    /// <summary>Maps our version as read (<see cref="IRecipeQuery.GetById"/> with an own version).</summary>
    public static OwnVersionExport From(RecipeDetail ours)
    {
        ArgumentNullException.ThrowIfNull(ours);
        return new(
            ours.Title, ours.Servings, ours.PrepTimeMinutes, ours.CookTimeMinutes, ours.TotalTimeMinutes,
            [.. ours.Ingredients.Select(i => i.RawText)], ours.Instructions, ours.RestTimeMinutes);
    }
}
