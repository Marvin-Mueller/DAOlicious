using System.IO.Compression;
using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Operations;

/// <summary>
/// "Restore from the ZIP": puts the household files of a <see cref="DataExport"/> ZIP back in
/// place, for example on a fresh instance. Only the files the export writes are taken, and
/// never the ones it leaves out (sign-in data, the shared-link token, the diary). Everything
/// is checked before anything is written, and the files it replaces are copied into
/// <c>restore-backup/&lt;time&gt;/</c> first, so a restore can be undone by hand.
/// Recipes are not written here: the ZIP holds them only as text, so the caller queues the
/// ones with a source link for a normal import (<see cref="RestoreResult.RecipeLinks"/>) and
/// stores own recipes again from their text through the ingest.
/// The diary is not written here either: it is health data, so the caller adds only the
/// entries of people the restoring account may see (<see cref="RestoreResult.Diary"/>).
/// </summary>
public static class DataRestore
{
    /// <summary>Largest single file accepted from the ZIP (protects memory against ZIP bombs).</summary>
    public const long MaxEntryBytes = 10 * 1024 * 1024;

    /// <summary>Largest ZIP accepted as an upload.</summary>
    public const long MaxZipBytes = 30 * 1024 * 1024;

    /// <summary>Folder (next to the data files) that keeps the replaced files.</summary>
    public const string BackupFolder = "restore-backup";

    private const string InfoEntry = "export.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The data files a restore may write, by name (same set the export writes).</summary>
    public static IReadOnlyList<string> Restorable { get; } =
        [.. new[] { HouseholdFiles.ProfilesEntry, Household.HouseholdStores.GroupsFileName }
            .Concat(DataFiles.NextToProfiles.Except(DataExport.Excluded, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)];

    /// <summary>Checks the ZIP and, if it is a DAOlicious export, replaces the household files.</summary>
    /// <param name="household">The restoring account's household: only its files are written (ADR 0036, decision 9).</param>
    /// <param name="zip">The uploaded ZIP.</param>
    /// <param name="now">Time of the restore (names the backup folder).</param>
    public static RestoreResult Restore(HouseholdFiles household, Stream zip, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(zip);

        Dictionary<string, byte[]> files;
        IReadOnlyList<RestoreRecipe> recipes;
        IReadOnlyList<DiaryEntry> diary;
        try
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
            // export.json is always written by DataExport; the data files only when they exist
            // (a fresh instance has no profiles.json yet), so it alone marks an export.
            if (archive.GetEntry(InfoEntry) is not { } info || ReadJson(info) is null)
            {
                return RestoreResult.Failed(RestoreProblem.NotAnExport);
            }

            files = [with(StringComparer.Ordinal)];
            foreach (var name in Restorable)
            {
                if (archive.GetEntry(name) is not { } entry)
                {
                    continue;
                }

                if (ReadJson(entry) is not { } content)
                {
                    return RestoreResult.Failed(RestoreProblem.TooLarge);
                }

                files[name] = content;
            }

            recipes = [];
            if (archive.GetEntry(DataExport.RecipesEntry) is { } list)
            {
                if (ReadJson(list) is not { } content)
                {
                    return RestoreResult.Failed(RestoreProblem.TooLarge);
                }

                recipes = JsonSerializer.Deserialize<List<RestoreRecipe>>(content, Json) ?? [];
            }

            diary = [];
            if (archive.GetEntry(DiaryStore.FileName) is { } diaryEntry)
            {
                if (ReadJson(diaryEntry) is not { } content)
                {
                    return RestoreResult.Failed(RestoreProblem.TooLarge);
                }

                diary = [.. (JsonSerializer.Deserialize<List<DiaryEntry?>>(content, DataExport.DiaryJson) ?? []).OfType<DiaryEntry>()];
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or NotSupportedException or ArgumentOutOfRangeException)
        {
            return RestoreResult.Failed(RestoreProblem.Unreadable);
        }

        var extrasPath = household.PathOf(Recipes.RecipeExtrasStore.FileName);
        var extrasBefore = new Recipes.RecipeExtrasStore(extrasPath).GetAll();
        var backup = Path.Combine(household.Directory, BackupFolder, now.UtcDateTime.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture));
        foreach (var name in Restorable)
        {
            var target = household.PathOf(name);
            if (File.Exists(target))
            {
                _ = Directory.CreateDirectory(backup);
                File.Copy(target, Path.Combine(backup, name), overwrite: true);
            }
        }

        // A restore is a snapshot: files the export did not have are moved away (they are in the backup).
        foreach (var name in Restorable)
        {
            var target = household.PathOf(name);
            if (files.TryGetValue(name, out var content))
            {
                var tmp = target + ".restore.tmp";
                File.WriteAllBytes(tmp, content);
                // Atomic replace: the stores notice the new write time and read the file again.
                File.Move(tmp, target, overwrite: true);
            }
            else if (File.Exists(target))
            {
                File.Delete(target);
            }
        }

        new Recipes.RecipeVoiceStore(new Household.HouseholdFolder(household.Directory))
            .KeepAfterRestore(extrasBefore, new Recipes.RecipeExtrasStore(extrasPath));
        return new RestoreResult(null, files.Count, [.. recipes.Where(r => !string.IsNullOrWhiteSpace(r.Id))], diary);
    }

    /// <summary>Reads one entry with a hard size limit (null when too large) and checks that it is JSON.</summary>
    private static byte[]? ReadJson(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxEntryBytes)
        {
            return null;
        }

        using var source = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            // The header size can lie; count what really comes out.
            if (buffer.Length + read > MaxEntryBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        var bytes = buffer.ToArray();
        using var _ = JsonDocument.Parse(bytes);
        return bytes;
    }
}

/// <summary>Why a ZIP was not restored.</summary>
public enum RestoreProblem
{
    /// <summary>Not a ZIP from "Download everything".</summary>
    NotAnExport = 0,

    /// <summary>Broken ZIP or a file in it is not valid JSON.</summary>
    Unreadable = 1,

    /// <summary>A file in the ZIP is larger than <see cref="DataRestore.MaxEntryBytes"/>.</summary>
    TooLarge = 2,
}

/// <summary>
/// One recipe from <c>recipes.json</c> (<see cref="RecipeExport"/>), as far as a restore
/// needs it: the link for a new import, else the text to store an own recipe again, and the
/// household's own version of it (<see cref="Ours"/>) to save on top again.
/// </summary>
public sealed record RestoreRecipe(
    string Id,
    string? SourceUrl,
    string? Title = null,
    IReadOnlyList<string>? Ingredients = null,
    IReadOnlyList<string>? Instructions = null,
    int? Servings = null,
    int? PrepTimeMinutes = null,
    int? CookTimeMinutes = null,
    int? TotalTimeMinutes = null,
    OwnVersionExport? Ours = null)
{
    /// <summary>Largest id the ingest accepts for a given recipe id.</summary>
    private const int MaxIdLength = 80;

    /// <summary>
    /// True when the text is enough to store the recipe again (a title, at least one
    /// ingredient) under its old id, which the ingest accepts (letters, digits, - and _).
    /// </summary>
    public bool CanBeStoredFromText =>
        !string.IsNullOrWhiteSpace(Title)
        && Ingredients?.Any(i => !string.IsNullOrWhiteSpace(i)) == true
        && HasStorableId;

    /// <summary>True when <see cref="Ours"/> is enough to save our version again: a title and at least one ingredient.</summary>
    public bool CanRestoreOurs =>
        Ours is { } ours
        && !string.IsNullOrWhiteSpace(ours.Title)
        && ours.Ingredients?.Any(i => !string.IsNullOrWhiteSpace(i)) == true
        && HasStorableId;

    /// <summary>
    /// True for the household's own recipes (<c>eigen-…</c>): their link only names where they
    /// come from, so they are stored again from their text, never imported from the link.
    /// </summary>
    public bool IsOwnText => Id.StartsWith("eigen-", StringComparison.Ordinal);

    private bool HasStorableId =>
        Id is { Length: > 0 and <= MaxIdLength }
        && Id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>
    /// Our version as a ready draft for the same recipe id (saved as our version again, not as the
    /// recipe). ZIPs from before the rest time was exported carry none: then the original's
    /// <paramref name="originalRestTime"/> keeps it, so the restore invents no change.
    /// </summary>
    public RecipeEdit OursDraft(int? originalRestTime = null)
    {
        var ours = Ours ?? throw new InvalidOperationException("No own version to restore.");
        return new(
            Id, ours.Title.Trim(), ours.Ingredients ?? [], ours.Instructions ?? [],
            ours.PrepTimeMinutes, ours.CookTimeMinutes, ours.RestTimeMinutes ?? originalRestTime, ours.TotalTimeMinutes, SourceUrl, ours.Servings);
    }

    /// <summary>The recipe as a ready draft that keeps its id (so its favourite mark, note and categories from <c>recipe-extras.json</c> still belong to it).</summary>
    public RecipeEdit ToDraft() => new(
        Id, Title?.Trim() ?? string.Empty, Ingredients ?? [], Instructions ?? [],
        PrepTimeMinutes, CookTimeMinutes, null, TotalTimeMinutes, SourceUrl, Servings);
}

/// <summary>Outcome of a restore.</summary>
/// <param name="Problem">Null when the files were restored.</param>
/// <param name="Files">Number of data files written.</param>
/// <param name="Recipes">Recipes listed in the ZIP.</param>
/// <param name="Diary">Diary entries in the ZIP (not written yet; see <see cref="DiaryStore.Restore"/>).</param>
public sealed record RestoreResult(
    RestoreProblem? Problem, int Files, IReadOnlyList<RestoreRecipe> Recipes, IReadOnlyList<DiaryEntry>? Diary = null)
{
    /// <summary>A failed restore; nothing was written.</summary>
    public static RestoreResult Failed(RestoreProblem problem) => new(problem, 0, []);

    /// <summary>Source links of the listed recipes (own recipes have none).</summary>
    public IEnumerable<RestoreRecipe> RecipeLinks => Recipes.Where(r => r.SourceUrl is { Length: > 0 });
}
