using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// The ways in and out of a staple for items that are not at home (wish 47b part 2,
/// docs/features/restock.md points 2 and 4): the "Immer im Haus" switch in the list's item sheet
/// and on a muted "Nicht da" row, and "Auf die Liste" on that row. Explicit state, never a
/// toggle, so a repeated post never flips it back. Antiforgery-validated like every form post.
/// </summary>
public static class StapleEndpoints
{
    /// <summary>Sets "Immer im Haus" on or off by item name.</summary>
    public const string StaplePath = "/einkauf/immer-im-haus";

    /// <summary>Puts an absent staple on the list as a restock line.</summary>
    public const string ToListPath = "/einkauf/zuhause/auf-die-liste";

    /// <summary>Form value of <c>back</c> that returns to "Zu Hause" instead of the list.</summary>
    public const string BackHome = "zuhause";

    /// <summary>Maps the staple routes.</summary>
    public static IEndpointRouteBuilder MapStapleEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(StaplePath, (IFormCollection form, StapleStore staples) =>
        {
            _ = Set(form["name"].ToString(), form["department"].ToString(), form["staple"].ToString() == "1", staples);
            return Results.LocalRedirect(form["back"].ToString() == BackHome ? PantryEndpoints.PagePath : ShoppingEndpoints.PagePath);
        });

        _ = app.MapPost(ToListPath, (IFormCollection form, StapleStore staples, ShoppingListStore list) =>
        {
            var key = form["key"].ToString();
            if (staples.All().FirstOrDefault(s => s.Key == key) is { } staple)
            {
                _ = list.AddRestock([staple]);
            }

            return Results.LocalRedirect(PantryEndpoints.PagePath);
        });

        return app;
    }

    /// <summary>
    /// Switches a staple on or off. Switching on keeps a threshold set earlier in the pantry
    /// sheet; the department comes from the line, so the restock line lands in the same aisle.
    /// </summary>
    internal static bool Set(string name, string department, bool on, StapleStore staples)
    {
        var known = staples.All().FirstOrDefault(s => s.Key == ShoppingList.KeyOf(name.Trim()));
        return (!on || known is null)
            && staples.Set(name, department.Length > 0 ? department : known?.Department, on);
    }
}
