using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Import;

/// <summary>How far a scan is.</summary>
public enum ScanPhase
{
    /// <summary>The photo is no longer kept.</summary>
    Gone = 0,

    /// <summary>Being recognised.</summary>
    Working = 1,

    /// <summary>Recognised, its reader is at work.</summary>
    Reading = 2,

    /// <summary>Read: there is a page to check.</summary>
    Ready = 3,

    /// <summary>Not certain or not readable: the scan's own page asks.</summary>
    Ask = 4,

    /// <summary>A walk along the shelves that goes on collecting.</summary>
    Stock = 5,

    /// <summary>Became a further page of the scan before it.</summary>
    Joined = 6,

    /// <summary>Certain, and added already: the message says so, the history undoes it.</summary>
    Added = 7,
}

/// <summary>Where a scan stands, for its page and for the open camera (ADR 0098).</summary>
/// <param name="Phase">How far it is.</param>
/// <param name="Kind">What the photo shows, when that is known.</param>
/// <param name="Href">Where the person goes on; null while there is nothing to see.</param>
public sealed record ScanProgress(ScanPhase Phase, ScanKind? Kind, string? Href)
{
    /// <summary>Reads the state of a scan; <paramref name="recognising"/> is the job that recognises it.</summary>
    public static ScanProgress Of(string? id, Guid? recognising, DraftStore drafts, IImportJobScheduler jobs)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(jobs);
        return id switch
        {
            null => new(ScanPhase.Gone, null, null),
            _ when !drafts.IsScan(id) => new(ScanPhase.Gone, null, null),
            _ when drafts.IsStock(id) => new(ScanPhase.Stock, ScanKind.Stock, ScanEndpoints.PageHref(id)),
            _ when drafts.ScanJoined(id) is { } first => new(ScanPhase.Joined, null, ScanEndpoints.PageHref(first)),
            _ => OfOne(id, recognising, drafts, jobs),
        };
    }

    private static ScanProgress OfOne(string id, Guid? recognising, DraftStore drafts, IImportJobScheduler jobs)
    {
        var target = drafts.ScanTargetOf(id);
        var kind = target?.Kind ?? drafts.ScanOf(id)?.Kind;
        // The old reading is about to go: nobody may open it any more.
        if (IsGettingAPage(id, drafts, jobs))
        {
            return new(ScanPhase.Working, kind, null);
        }

        var waiting = ((target?.JobId ?? recognising) is { } job && jobs.Find(job) is { IsFinished: false })
            || (target is null && IsBeingRecognised(id, drafts, jobs));
        return (waiting, target) switch
        {
            (true, null) => new(ScanPhase.Working, kind, null),
            (true, _) => new(ScanPhase.Reading, kind, null),
            (_, not null) when drafts.AddedFrom(id) is { } entry => new(ScanPhase.Added, kind, ScanEndpoints.AddedHref(entry)),
            (_, { } read) when ScanHandover.CheckPage(drafts, read) is { } page => new(ScanPhase.Ready, kind, page),
            _ => new(ScanPhase.Ask, kind, ScanEndpoints.PageHref(id)),
        };
    }

    /// <summary>True until the photo, or the one it came with, is recognised and everything on it has its reader.</summary>
    private static bool IsBeingRecognised(string id, DraftStore drafts, IImportJobScheduler jobs)
    {
        var first = drafts.ThingsBehind(id) ?? id;
        return jobs.Recent(int.MaxValue).Any(j => j is { Kind: ImportJobKind.Recognise, IsFinished: false } && (j.DraftId == id || j.DraftId == first));
    }

    /// <summary>True from the moment a further page joined the scan until its new reading is queued.</summary>
    private static bool IsGettingAPage(string id, DraftStore drafts, IImportJobScheduler jobs) =>
        jobs.Recent(int.MaxValue).Any(j => j is { Kind: ImportJobKind.Recognise, IsFinished: false } && drafts.ScanJoined(j.DraftId) == id);
}

/// <summary>One line of the list a walk is checked with.</summary>
/// <param name="Id">What the form sends for it.</param>
/// <param name="Text">What the person reads.</param>
/// <param name="Food">What goes into the pantry.</param>
/// <param name="Sure">Certain, so it goes home without a question.</param>
/// <param name="AtHome">Already in the pantry, so taking it over changes nothing.</param>
/// <param name="Taken">The app put it into the pantry by itself, or it was there when the walk saw it; when it is not any more, somebody took it back or used it up.</param>
public sealed record StockLine(string Id, string Text, SeenFood Food, bool Sure, bool AtHome, bool Taken)
{
    /// <summary>The person still has to say whether it is there.</summary>
    public bool IsOpen => !AtHome && !Taken;
}

/// <summary>What a walk along fridge and cupboards found: foods from the photos, products from the barcodes.</summary>
public sealed class StockList(IProductQuery products, PantryStore pantry, OwnEntryDepartment departments)
{
    /// <summary>The lines of the walk, products first; the same food is listed once.</summary>
    public IReadOnlyList<StockLine> Of(string id, DraftStore drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        var known = pantry.All().Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        var taken = drafts.StockTaken(id);
        var listed = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<StockLine>();
        void Add(string lineId, string text, string name, string? quantity, bool sure)
        {
            var key = ShoppingList.KeyOf(name);
            if (listed.Add(key))
            {
                var food = new SeenFood(name, quantity, departments.For(ShoppingDepartments.Automatic, name));
                lines.Add(new StockLine(lineId, text, food, sure, known.Contains(key), taken.Contains(key)));
            }
        }

        foreach (var product in ProductsOf(id, drafts))
        {
            Add(product.Barcode, product.Name, product.Name, product.Quantity, sure: true);
        }

        foreach (var food in drafts.StockFoods(id))
        {
            Add(food.German, food.Text, food.German, food.Amount, food.Sure);
        }

        return lines;
    }

    /// <summary>The products behind the walk's barcodes that are known by name.</summary>
    public IEnumerable<ProductReadModel> ProductsOf(string id, DraftStore drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        return drafts.StockCodes(id).Select(Named).OfType<ProductReadModel>();
    }

    /// <summary>The walk's barcodes nobody can name (yet): not found, or not looked up.</summary>
    public IReadOnlyList<string> UnknownCodes(string id, DraftStore drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        return [.. drafts.StockCodes(id).Where(c => Named(c) is null)];
    }

    /// <summary>True while one of the walk's barcodes waits for its product.</summary>
    public bool IsLookingUp(string id, DraftStore drafts, IImportJobScheduler jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        return UnknownCodes(id, drafts) is { Count: > 0 } codes
            && jobs.Recent(int.MaxValue).Any(j => j is { Kind: ImportJobKind.Product, IsFinished: false, Barcode: { } code } && codes.Contains(code));
    }

    private ProductReadModel? Named(string barcode) =>
        products.Find(barcode) is { Name.Length: > 0, State: not ProductState.NotFound } product ? product : null;
}
