using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Check a product" on the shopping list (ADR 0032): the scan sheet posts a barcode
/// here (antiforgery via <c>UseAntiforgery()</c>, form parameter). A stored product answers at
/// once; an unknown one starts the product job in the import queue and the sheet shows its
/// progress. A product fetched more than <see cref="RefreshAfter"/> ago answers from the stored
/// row and is refreshed once in the background. Everything ends back on the list with the sheet
/// open (<see cref="ScanParam"/>).
/// </summary>
public static partial class ProductEndpoints
{
    /// <summary>Where the sheet posts.</summary>
    public const string Path = "/shopping/check-product";

    /// <summary>Query key that opens the sheet: <c>1</c> = camera and number field, digits = that product.</summary>
    public const string ScanParam = "scan";

    /// <summary>Query key of the running product job.</summary>
    public const string JobParam = "job";

    /// <summary>Query key of a number that is not a barcode (shown back with a hint).</summary>
    public const string InvalidParam = "invalid";

    /// <summary>Query key set when the per-minute limit was reached.</summary>
    public const string BusyParam = "wait";

    /// <summary>Where a scanned product ticks its list line off.</summary>
    public const string TickPath = "/shopping/tick-product";

    /// <summary>Query key of the line just ticked off from the scan answer (its merge key).</summary>
    public const string TickedParam = "ticked";

    /// <summary>Stored products older than this are fetched again in the background (ADR 0032, item 7).</summary>
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(30);

    /// <summary>Product jobs per minute for the household: protects Open Food Facts' read limit.</summary>
    public const int MaxLookupsPerMinute = 30;

    /// <summary>Longest number accepted from the form (digits plus spaces or dashes).</summary>
    public const int MaxCodeLength = 20;

    /// <summary>The list with the sheet open on its first step.</summary>
    public static string StartAddress => $"{ShoppingEndpoints.PagePath}?{ScanParam}=1";

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, ([FromForm] string? code, IProductQuery products, IImportJobScheduler jobs,
            CheckedProductStore history, TimeProvider time, ILoggerFactory logs) =>
            Results.LocalRedirect(Check(code, products, jobs, history, time, logs)));
        _ = app.MapPost(TickPath, (IFormCollection form, IProductQuery products, ShoppingListStore list, ShoppingProductStore kept,
            MarketStore markets, TimeProvider time, TripLearning learning) =>
            Results.LocalRedirect(Tick(form, products, list, kept, markets, time, learning)));
        _ = app.MapProductLabelEndpoints();
        return app;
    }

    /// <summary>
    /// Ticks the line <c>key</c> off for the scanned <c>code</c> and, with <c>keep=1</c>, keeps the
    /// product as the household's product for that item at the trip's market (the household's product
    /// store, with the barcode). The product name comes from the stored product, never from the
    /// form. The trip learns from it (<see cref="TripLearning"/>). Returns the scan answer again, with the ticked line confirmed.
    /// </summary>
    public static string Tick(IFormCollection form, IProductQuery products, ShoppingListStore list, ShoppingProductStore kept,
        MarketStore markets, TimeProvider time, TripLearning learning)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(markets);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(learning);
        var key = form["key"].ToString();
        if (Gtin.Normalise(form["code"].ToString()) is not { } barcode
            || products.Find(barcode) is not { } product
            || ShoppingList.Merge(list.GetAll()).FirstOrDefault(l => l.Key == key) is not { } line)
        {
            return ShoppingEndpoints.PagePath;
        }

        // The market first: the tick stores on the line where it was bought.
        var now = time.GetUtcNow();
        learning.SettleMarket(products, now);
        list.SetDone([(line.Key, true)]);
        if (!line.Done)
        {
            learning.Ticked(line.Key, now);
        }

        if (product.Name.Length > 0)
        {
            var name = ShoppingProductStore.Shorten(product.Name);
            var market = MarketTrip.Chosen(markets.Favourites(), list.TripMarketId())?.Name;
            if (form["keep"] == "1")
            {
                kept.Keep(line.Name, name, market, now, barcode);
            }

            learning.Bought(line.Name, name, market, now, barcode);
        }

        return $"{ShoppingEndpoints.PagePath}?{ScanParam}={barcode}&{TickedParam}={Uri.EscapeDataString(line.Key)}";
    }

    /// <summary>Looks the barcode up, remembers the check, starts the job where needed and returns where the sheet goes next.</summary>
    public static string Check(
        string? code, IProductQuery products, IImportJobScheduler jobs, CheckedProductStore history, TimeProvider time, ILoggerFactory logs)
    {
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(time);

        var typed = (code ?? "").Trim();
        if (Gtin.Normalise(typed) is not { } barcode)
        {
            var shown = typed.Length > MaxCodeLength ? typed[..MaxCodeLength] : typed;
            return $"{StartAddress}&{InvalidParam}={Uri.EscapeDataString(shown)}";
        }

        var address = $"{ShoppingEndpoints.PagePath}?{ScanParam}={barcode}";
        var (product, job) = LookUp(barcode, products, jobs, history, time, logs);
        return (product, job) switch
        {
            (not null, _) => address,
            (null, { } running) => $"{address}&{JobParam}={running.Id}",
            (null, null) => $"{address}&{BusyParam}=1",
        };
    }

    /// <summary>
    /// The stored product, however old, and the job that fetches it when it is missing or older than
    /// <see cref="RefreshAfter"/>. Neither means that <see cref="MaxLookupsPerMinute"/> is reached;
    /// anything else counts as a check of the household.
    /// </summary>
    /// <param name="barcode">Normalised barcode (<see cref="Gtin.Normalise"/>).</param>
    /// <param name="products">The stored products.</param>
    /// <param name="jobs">The import queue.</param>
    /// <param name="history">The household's products checked last.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logs">Where a check that could not be remembered is logged.</param>
    public static (ProductReadModel? Product, ImportJob? Job) LookUp(
        string barcode, IProductQuery products, IImportJobScheduler jobs, CheckedProductStore history, TimeProvider time, ILoggerFactory logs)
    {
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logs);
        var product = products.Find(barcode);
        var fresh = product is not null && time.GetUtcNow() - product.FetchedAt <= RefreshAfter;
        // Nobody else knows a number the app made up itself.
        var job = fresh || Gtin.IsOwn(barcode) || LookupsInLastMinute(jobs, time) >= MaxLookupsPerMinute ? null : jobs.EnqueueProduct(barcode);
        if (product is not null || job is not null)
        {
            Remember(barcode, history, time, logs);
        }

        return (product, job);
    }

    /// <summary>The list of checked products is a convenience: a full or read-only disk must not cost the answer.</summary>
    internal static void Remember(string barcode, CheckedProductStore history, TimeProvider time, ILoggerFactory logs)
    {
        try
        {
            history.Remember(barcode, time.GetUtcNow());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotRemembered(logs.CreateLogger(typeof(ProductEndpoints)), ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Saving the recently checked products failed")]
    private static partial void LogNotRemembered(ILogger logger, Exception ex);

    private static int LookupsInLastMinute(IImportJobScheduler jobs, TimeProvider time)
    {
        var since = time.GetUtcNow() - TimeSpan.FromMinutes(1);
        return jobs.Recent(int.MaxValue).Count(j => j.Kind == ImportJobKind.Product && j.EnqueuedAt >= since);
    }
}
