using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Check a product" on the shopping list (wish 13c, ADR 0032): the scan sheet posts a barcode
/// here (antiforgery via <c>UseAntiforgery()</c>, form parameter). A stored product answers at
/// once; an unknown one starts the product job in the import queue and the sheet shows its
/// progress. A product fetched more than <see cref="RefreshAfter"/> ago answers from the stored
/// row and is refreshed once in the background. Everything ends back on the list with the sheet
/// open (<see cref="ScanParam"/>).
/// </summary>
public static class ProductEndpoints
{
    /// <summary>Where the sheet posts.</summary>
    public const string Path = "/einkauf/produkt-pruefen";

    /// <summary>Query key that opens the sheet: <c>1</c> = camera and number field, digits = that product.</summary>
    public const string ScanParam = "scan";

    /// <summary>Query key of the running product job.</summary>
    public const string JobParam = "job";

    /// <summary>Query key of a number that is not a barcode (shown back with a hint).</summary>
    public const string InvalidParam = "falsch";

    /// <summary>Query key set when the per-minute limit was reached.</summary>
    public const string BusyParam = "warte";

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
        _ = app.MapPost(Path, ([FromForm] string? code, IProductQuery products, IImportJobScheduler jobs, TimeProvider time) =>
            Results.LocalRedirect(Check(code, products, jobs, time)));
        return app;
    }

    /// <summary>Looks the barcode up, starts the job where needed and returns where the sheet goes next.</summary>
    public static string Check(string? code, IProductQuery products, IImportJobScheduler jobs, TimeProvider time)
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
        var product = products.Find(barcode);
        if (product is not null && time.GetUtcNow() - product.FetchedAt <= RefreshAfter)
        {
            return address;
        }

        if (LookupsInLastMinute(jobs, time) >= MaxLookupsPerMinute)
        {
            // A stored (old) answer still shows; only a new lookup has to wait.
            return product is null ? $"{address}&{BusyParam}=1" : address;
        }

        var job = jobs.EnqueueProduct(barcode);
        return product is null ? $"{address}&{JobParam}={job.Id}" : address;
    }

    private static int LookupsInLastMinute(IImportJobScheduler jobs, TimeProvider time)
    {
        var since = time.GetUtcNow() - TimeSpan.FromMinutes(1);
        return jobs.Recent(int.MaxValue).Count(j => j.Kind == ImportJobKind.Product && j.EnqueuedAt >= since);
    }
}
