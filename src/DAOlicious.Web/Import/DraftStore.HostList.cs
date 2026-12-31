using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Data;

namespace DAOlicious.Web.Import;

/// <summary>A whole recipe a host had checked: it can be given to the household.</summary>
/// <param name="Link">Its web page; null when it was read from a photo or text.</param>
/// <param name="IsShared">The host has given it already.</param>
public sealed record HostRecipe(string? Link, bool IsShared);

/// <summary>
/// What a host checks on the page without sign-in (docs/features/host-guide.md): the same draft
/// folders as the recipe import, marked <c>kind.txt</c> = <c>host-list</c>. They never show as an
/// open draft (no <c>draft.json</c>); only <see cref="ShareHostRecipe"/> makes one of a recipe.
/// </summary>
public sealed partial class DraftStore
{
    private const string HostListKind = "host-list";

    /// <summary>How long a host's list is kept: as long as its answer can be shown.</summary>
    public static readonly TimeSpan HostListLifetime = ImportJobScheduler.FinishedJobRetention;

    /// <summary>At most this many readings (photo, link, whole recipe) by hosts per household within a day, over all its links.</summary>
    public const int MaxHostReadingsPerDay = 40;

    private const string HostReadingLog = "host-readings.log";
    private const string HostRecipeFile = "recipe.json";
    private const string HostSharedMark = "shared";
    private const string ReadyMark = "ready";
    private static readonly string[] HostTextFiles = ["text.txt", "url.txt"];
    private static readonly string[] HostReadingFiles = [HostRecipeFile, "url.txt", "whole"];

    /// <summary>Counts one more reading by a host; false when today's cap is reached. The household's own scans are counted apart.</summary>
    public bool CountHostReading() => CountToday(HostReadingLog, MaxHostReadingsPerDay);

    /// <summary>Creates a folder for the typed list and returns its id; lists past their time go first.</summary>
    public Task<string> CreateHostListAsync(string text, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        return CreateHostPlanAsync([], text, url: null, isWhole: false, ct);
    }

    /// <summary>Creates a folder for what a host wants checked: photos, a link, or a text, which can be a list or a whole recipe.</summary>
    public async Task<string> CreateHostPlanAsync(IReadOnlyList<DraftFile> files, string? text, string? url, bool isWhole, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(files);
        SweepHostLists();
        var id = await CreateAsync([], text, url, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(FolderOf(id), "kind.txt"), HostListKind, ct).ConfigureAwait(false);
        if (isWhole)
        {
            await File.WriteAllTextAsync(Path.Combine(FolderOf(id), "whole"), string.Empty, ct).ConfigureAwait(false);
        }

        // Last: a request broken off on the way leaves only a folder that the sweep knows.
        await SaveInputsAsync(FolderOf(id), files, ct).ConfigureAwait(false);

        return id;
    }

    /// <summary>The recipe that was read, or null when the id names none or it was only a list of ingredients.</summary>
    public HostRecipe? HostRecipeOf(string? id)
    {
        if (!IsValidId(id) || !IsHostList(FolderOf(id!)) || (Path.Combine(FolderOf(id!), HostRecipeFile) is var file && !File.Exists(file)))
        {
            return null;
        }

        try
        {
            var json = JsonNode.Parse(File.ReadAllText(file));
            return TextOf(json?["title"]) is { Length: > 0 } && Lines(json?["instructions"]).Count > 0
                ? new HostRecipe(TextOf(json?["source_kind"]) == "web" ? TextOf(json?["source_url"]) : null, File.Exists(Path.Combine(FolderOf(id!), HostSharedMark)))
                : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// The host gives the recipe to the household: marks it as shared, once. What was read from a photo or
    /// text becomes a new draft for the household to check, whose id is returned; a web page has its link
    /// and needs none. False when there is no recipe or it was shared before.
    /// </summary>
    public bool ShareHostRecipe(string? id, out string? draftId)
    {
        draftId = null;
        if (HostRecipeOf(id) is not { IsShared: false } recipe)
        {
            return false;
        }

        try
        {
            using var mark = new FileStream(Path.Combine(FolderOf(id!), HostSharedMark), FileMode.CreateNew);
        }
        catch (IOException)
        {
            return false; // two taps: the other one was faster
        }

        if (recipe.Link is null)
        {
            draftId = Guid.NewGuid().ToString("N");
            _ = Directory.CreateDirectory(FolderOf(draftId));
            File.Copy(Path.Combine(FolderOf(id!), HostRecipeFile), DraftFileOf(draftId));
            File.WriteAllText(Path.Combine(FolderOf(draftId), ReadyMark), string.Empty);
        }

        return true;
    }

    /// <summary>
    /// True once for a draft that came ready from a host: there is nothing to read any more. The mark can
    /// outlive a restart; then the next job is the household's wish to convert the measures.
    /// </summary>
    public bool TakeReady(string id)
    {
        var mark = Path.Combine(FolderOf(id), ReadyMark);
        if (!File.Exists(mark))
        {
            return false;
        }

        File.Delete(mark);
        return !File.Exists(Path.Combine(FolderOf(id), UnitsFile));
    }

    /// <summary>The rated list, or null while it is not rated or when the id names none.</summary>
    public RatedList? HostListOf(string? id)
    {
        if (!IsValidId(id) || !IsHostList(FolderOf(id!)))
        {
            return null;
        }

        var file = Path.Combine(FolderOf(id!), "rated.json");
        return File.Exists(file) ? RatedList.Read(File.ReadAllText(file)) : null;
    }

    /// <summary>The list as typed or read, so the host can correct it, or the link that is not read yet; null when the id names none.</summary>
    public string? HostTextOf(string? id) =>
        IsValidId(id) && IsHostList(FolderOf(id!))
            ? HostTextFiles.Select(name => Path.Combine(FolderOf(id!), name)).Where(File.Exists).Select(File.ReadAllText).FirstOrDefault()
            : null;

    /// <summary>Whether it is or was read from a photo, link or whole recipe, so its text comes only with the answer.</summary>
    public bool IsHostReading(string? id) =>
        IsValidId(id) && FolderOf(id!) is var folder && IsHostList(folder)
        && (Directory.Exists(Path.Combine(folder, "input")) || HostReadingFiles.Any(name => File.Exists(Path.Combine(folder, name))));

    /// <summary>Deletes the lists older than <see cref="HostListLifetime"/>.</summary>
    public void SweepHostLists()
    {
        if (!Directory.Exists(Root))
        {
            return;
        }

        var cutoff = time.GetUtcNow().UtcDateTime - HostListLifetime;
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            if (IsValidId(Path.GetFileName(dir)) && Directory.GetLastWriteTimeUtc(dir) < cutoff && IsHostList(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    private static bool IsHostList(string folder) =>
        File.Exists(Path.Combine(folder, "kind.txt")) && File.ReadAllText(Path.Combine(folder, "kind.txt")).Trim() == HostListKind;
}
