using DAOlicious.Data;

namespace DAOlicious.Web.Import;

/// <summary>
/// Lists a host typed on the page without sign-in (docs/features/host-guide.md): the same draft
/// folders as the recipe import, marked <c>kind.txt</c> = <c>host-list</c>. They never become a
/// recipe and never show as an open draft (no <c>draft.json</c>).
/// </summary>
public sealed partial class DraftStore
{
    private const string HostListKind = "host-list";

    /// <summary>How long a host's list is kept: as long as its answer can be shown.</summary>
    public static readonly TimeSpan HostListLifetime = ImportJobScheduler.FinishedJobRetention;

    /// <summary>Creates a folder for the typed list and returns its id; lists past their time go first.</summary>
    public async Task<string> CreateHostListAsync(string text, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        SweepHostLists();
        var id = await CreateAsync([], text, url: null, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(FolderOf(id), "kind.txt"), HostListKind, ct).ConfigureAwait(false);
        return id;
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

    /// <summary>The list as typed, so the host can correct it; null when the id names none.</summary>
    public string? HostTextOf(string? id) =>
        IsValidId(id) && IsHostList(FolderOf(id!)) && Path.Combine(FolderOf(id!), "text.txt") is var file && File.Exists(file)
            ? File.ReadAllText(file)
            : null;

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
