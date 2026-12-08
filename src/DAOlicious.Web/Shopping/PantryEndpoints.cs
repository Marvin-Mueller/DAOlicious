using System.Globalization;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Form posts of "Zu Hause" (wish 20b, ADR 0040): put the ticked-off lines away, add by hand,
/// change amount and opened date, use up. Antiforgery-validated like every form post.
/// </summary>
public static class PantryEndpoints
{
    /// <summary>Page of what is at home, inside the Shopping tab.</summary>
    public const string PagePath = "/einkauf/zuhause";

    /// <summary>Moves the ticked-off lines of the list into the pantry ("Einräumen").</summary>
    public const string PutAwayPath = "/einkauf/einraeumen";

    /// <summary>Adds an item by hand.</summary>
    public const string AddPath = "/einkauf/zuhause/neu";

    /// <summary>Sets what is left and the opened date (item sheet).</summary>
    public const string UpdatePath = "/einkauf/zuhause/aendern";

    /// <summary>Removes a used-up item (item sheet).</summary>
    public const string UseUpPath = "/einkauf/zuhause/aufgebraucht";

    /// <summary>Maps the pantry routes.</summary>
    public static IEndpointRouteBuilder MapPantryEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PutAwayPath, (IFormCollection _, ShoppingListStore list, PantryStore pantry, AudienceResolver audiences) =>
        {
            var taken = list.TakeDone();
            if (taken.Count > 0)
            {
                pantry.PutAway(taken, audiences.Today());
            }

            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(AddPath, (IFormCollection form, PantryStore pantry, OwnEntryDepartment departments, AudienceResolver audiences) =>
        {
            var name = form["name"].ToString();
            _ = pantry.Add(name, departments.For(form["department"].ToString(), name), audiences.Today());
            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(UpdatePath, (IFormCollection form, PantryStore pantry) =>
        {
            var amount = ParseAmount(form["amount"].ToString());
            var opened = DateOnly.TryParseExact(form["opened"].ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day
                : (DateOnly?)null;
            if (amount is not double.NaN)
            {
                _ = pantry.Update(form["key"].ToString(), amount, form["unit"].ToString(), opened);
            }

            return Results.LocalRedirect(PagePath);
        });

        _ = app.MapPost(UseUpPath, (IFormCollection form, PantryStore pantry) =>
        {
            _ = pantry.UseUp(form["key"].ToString());
            return Results.LocalRedirect(PagePath);
        });

        return app;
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
