using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Form posts of "Zu Hause" (docs/features/pantry.md): put the ticked-off lines away, add by hand,
/// change amount and opened date, use up. Antiforgery-validated like every form post.
/// </summary>
public static class PantryEndpoints
{
    /// <summary>Page of what is at home, inside the Shopping tab.</summary>
    public const string PagePath = "/shopping/pantry";

    /// <summary>Address of the page with the message about what a walk just brought home.</summary>
    public static string AddedHref(string entryId) => $"{PagePath}?{Import.ScanEndpoints.AddedParam}={entryId}";

    /// <summary>Moves the ticked-off lines of the list into the pantry ("Einräumen").</summary>
    public const string PutAwayPath = "/shopping/stock";

    /// <summary>Adds an item by hand.</summary>
    public const string AddPath = "/shopping/pantry/new";

    /// <summary>Sets what is left and the opened date (item sheet).</summary>
    public const string UpdatePath = "/shopping/pantry/edit";

    /// <summary>Removes a used-up item (item sheet).</summary>
    public const string UseUpPath = "/shopping/pantry/used-up";

    /// <summary>Puts a scanned product away, from the scan sheet's answer.</summary>
    public const string ScanPath = "/shopping/pantry/scan";

    /// <summary>Query key set on the scan answer after the product was put away.</summary>
    public const string StockedParam = "stocked";

    /// <summary>Maps the pantry routes.</summary>
    public static IEndpointRouteBuilder MapPantryEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PutAwayPath, (IFormCollection _, HttpContext ctx, ShoppingListStore list, PantryStore pantry, AudienceResolver audiences, TimeProvider time) =>
        {
            Record(ctx, HistorySource.PutAway, time, () => pantry.PutAway(list.TakeDone(), audiences.Today()));

            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(AddPath, (IFormCollection form, PantryStore pantry, OwnEntryDepartment departments, AudienceResolver audiences) =>
        {
            var name = form["name"].ToString();
            _ = pantry.Add(name, departments.For(form["department"].ToString(), name), audiences.Today());
            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(ScanPath, (IFormCollection form, HttpContext ctx, IProductQuery products, PantryStore pantry, OwnEntryDepartment departments, AudienceResolver audiences, TimeProvider time) =>
        {
            var answer = ProductEndpoints.StartAddress;
            Record(ctx, HistorySource.Scan, time, () => answer = PutAwayScanned(
                form["code"].ToString(), products, pantry, name => departments.For(ShoppingDepartments.Automatic, name), audiences.Today()));
            return Results.LocalRedirect(answer);
        });

        _ = app.MapPost(UpdatePath, (IFormCollection form, HttpContext ctx, PantryStore pantry, StapleStore staples, TimeProvider time) =>
        {
            SetStaple(form, pantry, staples);
            var amount = ParseAmount(form["amount"].ToString());
            var opened = DateOnly.TryParseExact(form["opened"].ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day
                : (DateOnly?)null;
            if (amount is not double.NaN)
            {
                RecordRestock(ctx, time, () => pantry.Update(form["key"].ToString(), amount, form["unit"].ToString(), opened));
            }

            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(UseUpPath, (IFormCollection form, HttpContext ctx, PantryStore pantry, TimeProvider time) =>
        {
            RecordRestock(ctx, time, () => pantry.UseUp(form["key"].ToString()));
            return Results.LocalRedirect(PagePath);
        });

        return app.MapStapleEndpoints();
    }

    private static void Record(HttpContext ctx, HistorySource source, TimeProvider time, Action write) =>
        _ = ctx.RequestServices.CurrentHousehold().Record(source, time.GetUtcNow(), write, Accounts.SignedIn.Account(ctx)?.Name);

    /// <summary>A change by hand is no history; the line it puts on the list by itself is.</summary>
    private static void RecordRestock(HttpContext ctx, TimeProvider time, Func<bool> write) =>
        _ = ctx.RequestServices.CurrentHousehold().Record(HistorySource.Restock, time.GetUtcNow(), () => _ = write(), only: "list");

    /// <summary>
    /// Puts the stored product of <paramref name="code"/> away under its own name and package
    /// size (only what was looked up on the server, never a name from the form) and returns the
    /// scan answer with a confirmation. An unknown or unnamed product changes nothing.
    /// </summary>
    internal static string PutAwayScanned(string? code, IProductQuery products, PantryStore pantry, Func<string, string> departmentOf, DateOnly today)
    {
        if (Gtin.Normalise(code) is not { } barcode)
        {
            return ProductEndpoints.StartAddress;
        }

        var address = $"{ShoppingEndpoints.PagePath}?{ProductEndpoints.ScanParam}={barcode}";
        if (products.Find(barcode) is not { Name.Length: > 0, State: not ProductState.NotFound } product)
        {
            return address;
        }

        _ = pantry.PutAwayProduct(product.Name, product.Quantity, departmentOf(product.Name), today);
        return $"{address}&{StockedParam}=1";
    }

    /// <summary>
    /// The item sheet's "Immer im Haus" switch and threshold: set first, so a lower
    /// amount saved in the same form already counts as a crossing. Only when the sheet showed the
    /// switch; an unreadable threshold keeps the staple without one.
    /// </summary>
    private static void SetStaple(IFormCollection form, PantryStore pantry, StapleStore staples)
    {
        if (form["staple-shown"].ToString() != "1"
            || pantry.All().FirstOrDefault(p => p.Key == form["key"].ToString()) is not { } item)
        {
            return;
        }

        var below = ParseAmount(form["below"].ToString());
        _ = staples.Set(item.Name, item.Department, form["staple"].ToString() == "1",
            below is double.NaN ? null : below, form["unit"].ToString());
    }

    /// <summary>Empty = unknown (null); a comma works as decimal point too; anything else is NaN (ignored).</summary>
    internal static double? ParseAmount(string text)
    {
        var clean = text.Trim().Replace(',', '.');
        return clean.Length == 0 ? null : Number(clean);
    }

    private static double Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : double.NaN;
}
