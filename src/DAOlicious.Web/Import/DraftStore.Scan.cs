using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Web.Import;

/// <summary>What a scanned photo shows; the ingest writes the names in lower case (<c>recognise.py</c>).</summary>
public enum ScanKind
{
    /// <summary>None of the others, or not to be told.</summary>
    Other = 0,

    /// <summary>A written recipe.</summary>
    Recipe = 1,

    /// <summary>A menu to order from.</summary>
    Menu = 2,

    /// <summary>A dish ready to eat.</summary>
    Meal = 3,

    /// <summary>A packaged product.</summary>
    Package = 4,

    /// <summary>Plain, unpackaged food.</summary>
    Food = 5,

    /// <summary>A shopping list.</summary>
    ShoppingList = 6,

    /// <summary>A shop's receipt.</summary>
    Receipt = 7,

    /// <summary>The food stores of a home: an open fridge, cupboard or shelf (ADR 0098).</summary>
    Stock = 8,
}

/// <summary>Whom a photo is scanned for: what may be done with it later is decided when it is taken.</summary>
/// <param name="PersonId">Whose diary a meal would go to; null when nobody's.</param>
/// <param name="Language">Language for the names of foods (de, en, es).</param>
/// <param name="ShopsHere">Whether the household uses the shopping list.</param>
/// <param name="By">Name of the account that scans; what is added carries it.</param>
public sealed record ScanFor(string? PersonId, string Language, bool ShopsHere, string? By = null);

/// <summary>A plain food the photo may show.</summary>
/// <param name="German">Its German name, the one the knowledge base and the search know.</param>
/// <param name="Text">Its name in the language of the person who scanned.</param>
public sealed record ScannedFood(
    [property: JsonPropertyName("de")] string German,
    [property: JsonPropertyName("text")] string Text);

/// <summary>What the ingest recognised.</summary>
public sealed record ScanResult(ScanKind Kind, bool Sure, IReadOnlyList<ScannedFood> Foods);

/// <summary>The reader a scanned photo was handed to.</summary>
/// <param name="Kind">What it reads the photo as.</param>
/// <param name="DraftId">Its own draft folder.</param>
/// <param name="JobId">Its job.</param>
public sealed record ScanTarget(ScanKind Kind, string DraftId, Guid JobId);

/// <summary>
/// Photos of anything (ADR 0095): the same draft folders as the recipe import, marked
/// <c>kind.txt</c> = <c>scan</c>. The ingest writes what it recognised to <c>scan.json</c>; the photo
/// stays for <see cref="ScanLifetime"/>, so another reader can have it when the guess was wrong.
/// </summary>
public sealed partial class DraftStore
{
    /// <summary>At most this many scanned photos per household within a day; reading one again as something else counts too.</summary>
    public const int MaxScansPerDay = 60;

    /// <summary>How long a scanned photo can still be handed to another reader.</summary>
    public static readonly TimeSpan ScanLifetime = TimeSpan.FromHours(24);

    private const string ScanMark = "scan";
    private const string ScanLog = "scans.log";
    private const string ShopsMark = "shops.txt";
    private const string ByFile = "by.txt";
    private const string AddedEntryFile = "added-entry.txt";
    private const string ScanTargetFile = "scan-target.json";
    private const string ScanOriginFile = "scan-origin.txt";

    private sealed record ScanFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("kind")] string? Kind,
        [property: JsonPropertyName("sure")] bool Sure,
        [property: JsonPropertyName("foods")] IReadOnlyList<ScannedFood>? Foods,
        [property: JsonPropertyName("continues")] bool Continues = false,
        [property: JsonPropertyName("photos")] IReadOnlyList<int>? Photos = null,
        [property: JsonPropertyName("also")] IReadOnlyList<ScanThing>? Also = null);

    /// <summary>
    /// Creates a scan folder and returns its id, or null when today's cap is reached.
    /// </summary>
    /// <param name="files">The photos of one thing.</param>
    /// <param name="whom">Whom it is scanned for.</param>
    /// <param name="after">The scan taken right before with the same open camera, which this may be a further page of.</param>
    /// <param name="ct">Cancels the upload.</param>
    public async Task<string?> CreateScanAsync(IReadOnlyList<DraftFile> files, ScanFor whom, string? after, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(whom);
        if (!CountToday(ScanLog, MaxScansPerDay))
        {
            return null;
        }

        var id = await CreateAsync(files, text: null, url: null, ct).ConfigureAwait(false);
        var dir = FolderOf(id);
        await File.WriteAllTextAsync(Path.Combine(dir, "language.txt"), whom.Language, ct).ConfigureAwait(false);
        if (whom.PersonId is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "person.txt"), whom.PersonId, ct).ConfigureAwait(false);
        }

        if (whom.ShopsHere)
        {
            await File.WriteAllTextAsync(Path.Combine(dir, ShopsMark), "1", ct).ConfigureAwait(false);
        }

        if (whom.By is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(dir, ByFile), whom.By, ct).ConfigureAwait(false);
        }

        await RememberBeforeAsync(dir, after, ct).ConfigureAwait(false);

        await File.WriteAllTextAsync(Path.Combine(dir, "kind.txt"), ScanMark, ct).ConfigureAwait(false);
        return id;
    }

    /// <summary>Counts one more reading of a kept photo; false when today's cap is reached.</summary>
    public bool CountRescan() => CountToday(ScanLog, MaxScansPerDay);

    /// <summary>True when the id names a scan folder that is still kept.</summary>
    public bool IsScan(string? id) =>
        IsValidId(id) && ReadLine(id!, "kind.txt") is ScanMark or StockMark
        && Directory.GetLastWriteTimeUtc(FolderOf(id!)) >= time.GetUtcNow().UtcDateTime - ScanLifetime;

    /// <summary>What the photo shows, or null while it is not recognised (yet).</summary>
    public ScanResult? ScanOf(string id) =>
        IsScan(id) && ReadPlateFile<ScanFile>(id, "scan.json") is { Version: 1 } found
            ? new ScanResult(
                Enum.TryParse<ScanKind>(found.Kind, ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind : ScanKind.Other,
                found.Sure,
                [.. (found.Foods ?? []).Where(f => !string.IsNullOrWhiteSpace(f.German))])
            : null;

    /// <summary>
    /// What the scan's photo can be read as. A meal needs somebody's diary and a photo, not a PDF; a list and a receipt need the shopping list.
    /// </summary>
    public bool CanRead(string id, ScanKind kind) => kind switch
    {
        ScanKind.Recipe or ScanKind.Menu or ScanKind.Package => IsScan(id),
        ScanKind.Meal => IsScan(id) && ReadLine(id, "person.txt") is not null && ScanPhotos(id).Any(IsPhoto),
        ScanKind.Stock => IsScan(id) && ReadLine(id, ShopsMark) is not null && ScanPhotos(id).Any(IsPhoto),
        ScanKind.ShoppingList or ScanKind.Receipt => IsScan(id) && ReadLine(id, ShopsMark) is not null,
        ScanKind.Other or ScanKind.Food => false,
        _ => false,
    };

    /// <summary>
    /// Copies the scan's photos into a new folder for the reader of <paramref name="kind"/> and returns that
    /// folder's id, or null when the photo cannot be read as that (<see cref="CanRead"/>).
    /// </summary>
    public async Task<string?> CopyScanForAsync(string id, ScanKind kind, CancellationToken ct)
    {
        if (!CanRead(id, kind) || kind == ScanKind.Stock)
        {
            return null;
        }

        var paths = ScanPages(id).Where(p => kind != ScanKind.Meal || IsPhoto(p)).Take(kind == ScanKind.Meal ? 1 : int.MaxValue);
        var files = paths.Select(p => new DraftFile(Path.GetFileName(p), null, File.OpenRead(p))).ToList();
        try
        {
            var copy = kind switch
            {
                ScanKind.Meal => await CreatePlateAsync(files[0], ReadLine(id, "person.txt")!, [], ReadLine(id, "language.txt") ?? "de", ct).ConfigureAwait(false),
                ScanKind.ShoppingList => await CreateListAsync(files, ct).ConfigureAwait(false),
                ScanKind.Receipt => await CreateReceiptAsync(files, ct).ConfigureAwait(false),
                ScanKind.Package => await CreateLabelAsync(files, Gtin.Own(RandomNumberGenerator.GetInt32(Gtin.OwnNumbers)), ct).ConfigureAwait(false),
                ScanKind.Recipe or ScanKind.Menu or ScanKind.Other or ScanKind.Food or ScanKind.Stock or _ => await CreateAsync(files, text: null, url: null, ct).ConfigureAwait(false),
            };
            await File.WriteAllTextAsync(Path.Combine(FolderOf(copy), ScanOriginFile), id, ct).ConfigureAwait(false);
            HandOnBeside(id, copy, kind);
            return copy;
        }
        finally
        {
            foreach (var file in files)
            {
                await file.Content.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Name of the account that took a scan; null when nobody was signed in.</summary>
    public string? ScannedBy(string id) => ReadLine(id, ByFile);

    /// <summary>The history entry of what the app added from this scan by itself, or null.</summary>
    public string? AddedFrom(string id) => IsScan(id) ? ReadLine(id, AddedEntryFile) : null;

    /// <summary>Remembers what was added from a scan; its photo stays, to be read as something else.</summary>
    public void SetAddedFrom(string id, string entryId) => File.WriteAllText(Path.Combine(FolderOf(id), AddedEntryFile), entryId);

    /// <summary>The reader the photo was handed to last, or null.</summary>
    public ScanTarget? ScanTargetOf(string id) =>
        IsScan(id) && ReadPlateFile<ScanTarget>(id, ScanTargetFile) is { } target && IsValidId(target.DraftId) ? target : null;

    /// <summary>Forgets the reader and what came of it, before the next one is queued.</summary>
    public void ClearScanTarget(string id)
    {
        File.Delete(Path.Combine(FolderOf(id), ScanTargetFile));
        File.Delete(Path.Combine(FolderOf(id), AddedEntryFile));
    }

    /// <summary>Remembers the reader the photo was handed to.</summary>
    public void SetScanTarget(string id, ScanTarget target) =>
        File.WriteAllText(Path.Combine(FolderOf(id), ScanTargetFile), JsonSerializer.Serialize(target));

    /// <summary>The scan a draft was made from, or null when it has none or the photo is gone.</summary>
    public string? ScanBehind(string? draftId) =>
        IsValidId(draftId) && ReadLine(draftId!, ScanOriginFile) is { } scan && IsScan(scan) ? scan : null;

    /// <summary>True for a draft whose photo was meanwhile handed to another reader.</summary>
    public bool IsSuperseded(string draftId) =>
        ScanBehind(draftId) is { } scan && (IsStock(scan) || (ScanTargetOf(scan) is { } target && target.DraftId != draftId));

    private IEnumerable<string> ScanPhotos(string id)
    {
        var input = Path.Combine(FolderOf(id), "input");
        return Directory.Exists(input) ? Directory.EnumerateFiles(input).Order(StringComparer.Ordinal) : [];
    }

    /// <summary>The photos the person took of one thing; the stills of a walk are named by time (<see cref="StillPath"/>).</summary>
    private IEnumerable<string> ScanPages(string id) => ScanPhotos(id).Where(static p => Path.GetFileNameWithoutExtension(p).Length == 2);

    private static bool IsPhoto(string path) => !path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    private string? ReadLine(string id, string name)
    {
        var path = Path.Combine(FolderOf(id), name);
        return ReadText(path)?.Trim();
    }
}
