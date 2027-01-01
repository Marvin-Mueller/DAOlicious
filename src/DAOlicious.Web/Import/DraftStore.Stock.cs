using System.Globalization;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Import;

/// <summary>A food the walk found.</summary>
/// <param name="German">Its German name, the one the pantry and the recipes know.</param>
/// <param name="Text">Its name in the language of the person who scanned.</param>
/// <param name="Amount">Package size or number of pieces, empty when not readable.</param>
/// <param name="Sure">False for a guess from shape or colour.</param>
public sealed record StockFood(
    [property: JsonPropertyName("de")] string German,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("amount")] string Amount,
    [property: JsonPropertyName("sure")] bool Sure);

/// <summary>What became of a photo or barcode of the walk.</summary>
public enum StockAdd
{
    /// <summary>The scan is gone or no walk.</summary>
    Gone = 0,

    /// <summary>Taken.</summary>
    Taken = 1,

    /// <summary>The walk or the day has as many photos as it may.</summary>
    Full = 2,
}

/// <summary>
/// A walk along fridge and cupboards (ADR 0098): a scan that showed food stores and goes on
/// collecting stills and barcodes. The ingest names the foods (<c>stocktake.py</c>) and deletes the
/// photos it has read; the person checks the list once.
/// </summary>
public sealed partial class DraftStore
{
    /// <summary>At most this many stills per walk; each also counts towards <see cref="MaxScansPerDay"/>.</summary>
    public const int MaxStockPhotos = 30;

    private const int MaxStockCodes = 200;
    private const string StockMark = "stock";
    private const string StockJobFile = "stock-job.txt";
    private const string StockCodesFile = "codes.txt";
    private const string StockProductsFile = "products.txt";
    private const string StockTakenFile = "taken.txt";
    private const string ScanAfterFile = "after.txt";
    private const string ScanJoinedFile = "joined.txt";

    private static readonly Lock StockLock = new();

    private sealed record StockFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("read")] IReadOnlyList<string>? Read,
        [property: JsonPropertyName("foods")] IReadOnlyList<StockFood>? Foods);

    /// <summary>True when the id names a walk.</summary>
    public bool IsStock(string? id) => IsScan(id) && ReadLine(id!, "kind.txt") == StockMark;

    /// <summary>Makes a scan a walk; false when it is gone or holds no photo.</summary>
    public bool StartStock(string id)
    {
        if (!CanRead(id, ScanKind.Stock))
        {
            return false;
        }

        File.WriteAllText(Path.Combine(FolderOf(id), "kind.txt"), StockMark);
        return true;
    }

    /// <summary>
    /// Makes a walk an ordinary scan again, because its photo shows something else. What it collected
    /// stays in the folder: sorted as food stores once more, the walk goes on where it was.
    /// </summary>
    public void EndStock(string id)
    {
        if (IsStock(id))
        {
            File.WriteAllText(Path.Combine(FolderOf(id), "kind.txt"), ScanMark);
            File.Delete(Path.Combine(FolderOf(id), StockTakenFile));
        }
    }

    /// <summary>Adds a still of the walk.</summary>
    public async Task<StockAdd> AddStockPhotoAsync(string id, DraftFile photo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(photo);
        if (!IsStock(id))
        {
            return StockAdd.Gone;
        }

        if (IsStockFull(id) || !CountToday(ScanLog, MaxScansPerDay))
        {
            return StockAdd.Full;
        }

        // ".part" keeps the ingest from reading one that is still arriving.
        var target = StillPath(id, SafeExtension(photo));
        var file = File.Create(target + ".part");
        await using (file.ConfigureAwait(false))
        {
            await photo.Content.CopyToAsync(file, ct).ConfigureAwait(false);
        }

        File.Move(target + ".part", target);
        return StockAdd.Taken;
    }

    /// <summary>Where the next still goes: named by time, so the ingest reads them in the order of the walk.</summary>
    private string StillPath(string id, string extension) => Path.Combine(FolderOf(id), "input",
        time.GetUtcNow().ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture) + Guid.NewGuid().ToString("N")[..4] + extension);

    /// <summary>Adds a barcode (normalised) read on the walk.</summary>
    public StockAdd AddStockCode(string id, string barcode)
    {
        if (!IsStock(id))
        {
            return StockAdd.Gone;
        }

        lock (StockLock)
        {
            var codes = StockCodes(id);
            if (codes.Contains(barcode, StringComparer.Ordinal))
            {
                return StockAdd.Taken;
            }

            if (codes.Count >= MaxStockCodes)
            {
                return StockAdd.Full;
            }

            File.AppendAllLines(Path.Combine(FolderOf(id), StockCodesFile), [barcode]);
            return StockAdd.Taken;
        }
    }

    /// <summary>The barcodes of the walk, in the order they were read.</summary>
    public IReadOnlyList<string> StockCodes(string id)
    {
        var path = Path.Combine(FolderOf(id), StockCodesFile);
        return File.Exists(path) ? File.ReadAllLines(path) : [];
    }

    /// <summary>Forgets what a walk that was none put away, and the entry about it when no other came after it.</summary>
    public void ForgetWalk(string id, string? entryId)
    {
        if (IsScan(id) && !IsStock(id))
        {
            File.Delete(Path.Combine(FolderOf(id), StockTakenFile));
            if (entryId is not null && AddedFrom(id) == entryId)
            {
                File.Delete(Path.Combine(FolderOf(id), AddedEntryFile));
            }
        }
    }

    /// <summary>Keys of the foods that are decided: the app put them into the pantry by itself, or they were there already. Once each, so an undone one stays out.</summary>
    public IReadOnlySet<string> StockTaken(string id)
    {
        var path = Path.Combine(FolderOf(id), StockTakenFile);
        return File.Exists(path) ? File.ReadAllLines(path).ToHashSet(StringComparer.Ordinal) : [];
    }

    /// <summary>Notes foods that are decided.</summary>
    public void AddStockTaken(string id, IEnumerable<string> keys)
    {
        lock (StockLock)
        {
            File.AppendAllLines(Path.Combine(FolderOf(id), StockTakenFile), keys);
        }
    }

    /// <summary>Tells the ingest which products are on the list already, so a photo does not name them again.</summary>
    public void SetStockProducts(string id, IEnumerable<string> names)
    {
        lock (StockLock)
        {
            File.WriteAllLines(Path.Combine(FolderOf(id), StockProductsFile), names);
        }
    }

    /// <summary>The foods named so far.</summary>
    public IReadOnlyList<StockFood> StockFoods(string id) =>
        ReadStock(id)?.Foods is { } foods ? [.. foods.Where(static f => !string.IsNullOrWhiteSpace(f.German))] : [];

    /// <summary>How many photos the walk has, the read and deleted ones included.</summary>
    public int StockPhotos(string id) =>
        (ReadStock(id)?.Read ?? []).Union(ScanPhotos(id).Select(static p => Path.GetFileName(p)), StringComparer.Ordinal).Count();

    /// <summary>True when no further photo is taken: the walk or the household's day has as many as it may.</summary>
    public bool IsStockFull(string id) => StockPhotos(id) >= MaxStockPhotos || LoggedToday(ScanLog) >= MaxScansPerDay;

    /// <summary>How many photos of the walk are not read yet.</summary>
    public int StockUnread(string id) =>
        ScanPhotos(id).Select(static p => Path.GetFileName(p)).Except(ReadStock(id)?.Read ?? [], StringComparer.Ordinal).Count();

    /// <summary>The walks whose list was not taken over yet, newest first.</summary>
    public IReadOnlyList<string> OpenStocks() => !Directory.Exists(Root)
        ? []
        : [.. Directory.EnumerateDirectories(Root)
            .OrderByDescending(Directory.GetLastWriteTimeUtc)
            .Select(static dir => Path.GetFileName(dir))
            .Where(IsStock)];

    /// <summary>The job that reads the walk's photos.</summary>
    public Guid? StockJob(string id) => Guid.TryParse(ReadLine(id, StockJobFile), out var job) ? job : null;

    /// <summary>Remembers the job that reads the walk's photos.</summary>
    public void SetStockJob(string id, Guid job) => File.WriteAllText(Path.Combine(FolderOf(id), StockJobFile), job.ToString());

    /// <summary>
    /// Notes the scan taken right before with the same open camera and copies its last photo, so the
    /// ingest can say whether the new one is a further page of it.
    /// </summary>
    private async Task RememberBeforeAsync(string dir, string? after, CancellationToken ct)
    {
        var before = ScanJoined(after) ?? after;
        if (!IsScan(before) || ScanPages(before!).LastOrDefault() is not { } photo)
        {
            return;
        }

        if (!IsStock(before))
        {
            var folder = Directory.CreateDirectory(Path.Combine(dir, "before")).FullName;
            File.Copy(photo, Path.Combine(folder, "01" + Path.GetExtension(photo)));
        }

        await File.WriteAllTextAsync(Path.Combine(dir, ScanAfterFile), before, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// When the scan shows a further page of the scan taken right before it (same kind, a recipe or a
    /// menu, room for more pages), its photos move there and that scan's id is returned; else null.
    /// Another shelf goes to the walk before it, when the person took it before the walk was known.
    /// </summary>
    public string? JoinPages(string id, ScanKind kind)
    {
        if (kind == ScanKind.Stock && ReadLine(id, ScanAfterFile) is { } shelf
            && (ScanJoined(shelf) ?? shelf) is var walk && IsStock(walk) && walk != id)
        {
            foreach (var photo in ScanPhotos(id).ToList())
            {
                File.Move(photo, StillPath(walk, Path.GetExtension(photo)));
            }

            File.WriteAllText(Path.Combine(FolderOf(id), ScanJoinedFile), walk);
            HandOnThings(id, walk);
            return walk;
        }

        if (kind is not (ScanKind.Recipe or ScanKind.Menu) || ReadLine(id, ScanAfterFile) is not { } named
            || ReadPlateFile<ScanFile>(id, "scan.json") is not { Continues: true })
        {
            return null;
        }

        var before = ScanJoined(named) ?? named;
        if (before == id || !IsScan(before) || ScanTargetOf(before)?.Kind != kind
            || ScanPages(before).Count() + ScanPages(id).Count() > MaxPages)
        {
            return null;
        }

        var next = ScanPages(before).Count();
        foreach (var photo in ScanPages(id).ToList())
        {
            File.Move(photo, Path.Combine(FolderOf(before), "input", $"{++next:D2}{Path.GetExtension(photo)}"));
        }

        File.WriteAllText(Path.Combine(FolderOf(id), ScanJoinedFile), before);
        HandOnThings(id, before);
        return before;
    }

    /// <summary>The scan this one became a page of, or null.</summary>
    public string? ScanJoined(string? id) =>
        IsScan(id) && ReadLine(id!, ScanJoinedFile) is { } before && IsScan(before) ? before : null;

    /// <summary>At most this many pages of one recipe or menu (what the ingest takes in one request).</summary>
    private const int MaxPages = 6;

    private StockFile? ReadStock(string id) => ReadPlateFile<StockFile>(id, "stock.json") is { Version: 1 } stock ? stock : null;
}
