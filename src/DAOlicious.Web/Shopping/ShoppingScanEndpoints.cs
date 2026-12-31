using System.Globalization;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// A scanned or pasted shopping list (ADR 0095): checked on its own page, and only what stays ticked
/// goes on the household's list.
/// </summary>
public static class ShoppingScanEndpoints
{
    /// <summary>Where the check page of a list lives and posts to.</summary>
    public const string PagePath = "/shopping/add";

    /// <summary>Form field with the numbers of the ticked rows.</summary>
    public const string TakeField = "take";

    /// <summary>Address of the check page of one list.</summary>
    public static string PageHref(string draftId) => $"{PagePath}/{draftId}";

    /// <summary>Form field with the text of a row.</summary>
    public static string NameField(int row) => $"name-{row}";

    /// <summary>Maps the route (antiforgery checked by the form binding).</summary>
    public static IEndpointRouteBuilder MapShoppingScan(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PagePath + "/{id}", (string id, IFormCollection form, HttpContext ctx, DraftStore drafts, ShoppingListStore list, OwnEntryDepartment departments, TimeProvider time) =>
        {
            var names = ListText.Names(form[TakeField].Select(static row => int.TryParse(row, CultureInfo.InvariantCulture, out var number) ? number : -1).Select(row => form[NameField(row)].ToString()));
            var by = Accounts.SignedIn.Account(ctx)?.Name;
            drafts.TakeList(id, () => ctx.RequestServices.CurrentHousehold().Record(
                HistorySource.Scan, time.GetUtcNow(), () => list.AddOwn([.. names.Select(n => (n, departments.For(chosen: null, n)))], by), by));
            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });
        return app;
    }
}
