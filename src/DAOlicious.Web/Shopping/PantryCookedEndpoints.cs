using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Was ist aufgebraucht?" after cooking (docs/features/pantry.md point 4): the last screen
/// of the cooking mode lists the pantry rows the recipe used, the post takes them out. Both
/// sides compute the rows with <see cref="Uses"/>, so the sheet shows exactly what the save
/// does. Runtime path: stored recipe, file reads and writes, no scoring.
/// </summary>
public static class PantryCookedEndpoints
{
    /// <summary>Takes out what the cooked recipe used.</summary>
    public const string CookedPath = "/shopping/pantry/cooked";

    /// <summary>Query key on the cooking page after saving: how many rows changed.</summary>
    public const string DoneParam = "used-up";

    /// <summary>
    /// The lines a recipe used when cooked for "Today for", exactly as the cooking mode shows
    /// them (<see cref="Components.Pages.CookingMode"/>): evaluated for the party, scaled by the
    /// party's portions (fractions kept), adapted unless cooked as written
    /// (<paramref name="version"/> "original"; Red recipes are never adapted).
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> Cooked(RecipeDetail stored, ActiveAudience audience, int? servings, string? version)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(audience);
        var recipe = stored.EvaluatedFor(audience.Settings);
        var factor = Portions.Factor(servings ?? recipe.Servings, audience.Portions);
        if (RecipeVersion.AsWritten(version))
        {
            return Pantry.Cooked(recipe, factor, null);
        }

        var splits = SplitLines.Picked(recipe, audience.People, audience.Guests);
        var takenOut = SplitLines.Marks(recipe, splits).Index()
            .Where(m => m.Item is not null && splits.ContainsKey(m.Item))
            .ToDictionary(m => m.Index, m => new PortionTakenOut(splits[m.Item!].Share, splits[m.Item!].Portion));
        return Pantry.Cooked(recipe, factor, AdaptedView.For(recipe, audience.People, factor, audience.Guests).Swaps, takenOut);
    }

    /// <summary>The pantry rows the cooked lines use, for the sheet (the save recomputes them under the lock).</summary>
    public static IReadOnlyList<PantryUse> Uses(IReadOnlyList<ShoppingEntry> cooked, PantryStore pantry)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        var stock = pantry.All();
        return stock.Count == 0 ? [] : Pantry.Used(stock, cooked);
    }

    /// <summary>
    /// Names of the staples and regularly bought items the cooked recipe used that have an open restock line now, for the notice after saving: "Hafercreme steht wieder auf der Liste."
    /// </summary>
    public static IReadOnlyList<string> Restocked(IReadOnlyList<ShoppingEntry> cooked, IReadOnlyList<Staple> staples, IReadOnlyList<ShoppingEntry> list)
    {
        ArgumentNullException.ThrowIfNull(cooked);
        ArgumentNullException.ThrowIfNull(staples);
        ArgumentNullException.ThrowIfNull(list);
        // The same match as taking out (Pantry.Used): equal key, or the item covers the line.
        var open = list.Where(e => !e.Done && e.Batch == Restock.Batch).Select(e => ShoppingList.KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal);
        return [.. staples
            .Where(s => open.Contains(s.Key)
                && cooked.Any(e => ShoppingList.KeyOf(e.Name) == s.Key || PantryCoverage.Covers(s.Name, e.Name.Trim())))
            .Select(s => s.Name)];
    }

    /// <summary>Back to the cooking page's last screen, with the version the person cooked.</summary>
    public static string CookAddress(string recipeId, string? original, string? version, int step, int? changed = null) =>
        CookingAddress.For(recipeId, original, version, step, changed is { } count ? (DoneParam, count.ToString(System.Globalization.CultureInfo.InvariantCulture)) : null);

    /// <summary>Maps the route; called from <see cref="PantryEndpoints.MapPantryEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapPantryCooked(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(CookedPath, (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences, RecipeExtrasStore extras,
            PantryStore pantry, TimeProvider time) =>
        {
            // The language the sheet was computed in, so the save matches the names it showed.
            var original = form["original"].ToString();
            if (ShoppingEndpoints.PostedRecipe(form, ctx, recipes, original == "1") is not { } recipe)
            {
                return Results.LocalRedirect(PantryEndpoints.PagePath);
            }

            var version = form["fassung"].ToString();
            var cooked = Cooked(recipe, audiences.Resolve(ctx), extras.Get(recipe.Id).Servings, version);
            var changed = 0;
            _ = ctx.RequestServices.CurrentHousehold().Record(
                HistorySource.Cooked,
                time.GetUtcNow(),
                () => changed = pantry.TakeOut(cooked, [.. form["leer"].Select(k => k ?? "")], audiences.Today()),
                Accounts.SignedIn.Account(ctx)?.Name, recipe.Title, recipe.Id);
            _ = int.TryParse(form["schritt"].ToString(), out var step);
            // Nothing changed: no status line, the button stays.
            return Results.LocalRedirect(CookAddress(recipe.Id, original, version, step, changed > 0 ? changed : null));
        });

        return app;
    }
}
