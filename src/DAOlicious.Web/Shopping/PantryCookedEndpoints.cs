using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Was ist aufgebraucht?" after cooking (wish 20b part 2, docs/features/pantry.md point 4): the last screen
/// of the cooking mode lists the pantry rows the recipe used, the post takes them out. Both
/// sides compute the rows with <see cref="Uses"/>, so the sheet shows exactly what the save
/// does. Runtime path: stored recipe, file reads and writes, no scoring.
/// </summary>
public static class PantryCookedEndpoints
{
    /// <summary>Takes out what the cooked recipe used.</summary>
    public const string CookedPath = "/einkauf/zuhause/gekocht";

    /// <summary>Query key on the cooking page after saving: how many rows changed.</summary>
    public const string DoneParam = "aufgebraucht";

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
        var adapted = version == "original" ? null : AdaptedRecipe.For(recipe, factor);
        return Pantry.Cooked(recipe, factor, adapted);
    }

    /// <summary>The pantry rows the cooked lines use, for the sheet (the save recomputes them under the lock).</summary>
    public static IReadOnlyList<PantryUse> Uses(IReadOnlyList<ShoppingEntry> cooked, PantryStore pantry)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        var stock = pantry.All();
        return stock.Count == 0 ? [] : Pantry.Used(stock, cooked);
    }

    /// <summary>Back to the cooking page's last screen, with the version the person cooked.</summary>
    public static string CookAddress(string recipeId, string? original, string? version, int step, int? changed = null)
    {
        var query = new List<string>();
        if (original == "1")
        {
            query.Add("original=1");
        }

        if (version == "original")
        {
            query.Add($"{Components.UI.RecipeAdaptSwitch.Param}=original");
        }

        if (changed is { } count)
        {
            query.Add($"{DoneParam}={count}");
        }

        var tail = query.Count == 0 ? "" : "?" + string.Join('&', query);
        return $"/recipe/{Uri.EscapeDataString(recipeId)}/kochen{tail}#schritt-{Math.Max(step, 0)}";
    }

    /// <summary>Maps the route; called from <see cref="PantryEndpoints.MapPantryEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapPantryCooked(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(CookedPath, (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences, RecipeExtrasStore extras,
            PantryStore pantry) =>
        {
            // The language the sheet was computed in, so the save matches the names it showed.
            var original = form["original"].ToString();
            if (ShoppingEndpoints.PostedRecipe(form, ctx, recipes, original == "1") is not { } recipe)
            {
                return Results.LocalRedirect(PantryEndpoints.PagePath);
            }

            var version = form["fassung"].ToString();
            var cooked = Cooked(recipe, audiences.Resolve(ctx), extras.Get(recipe.Id).Servings, version);
            var changed = pantry.TakeOut(cooked, [.. form["leer"].Select(k => k ?? "")], audiences.Today());
            _ = int.TryParse(form["schritt"].ToString(), out var step);
            // Nothing changed: no status line, the button stays.
            return Results.LocalRedirect(CookAddress(recipe.Id, original, version, step, changed > 0 ? changed : null));
        });

        return app;
    }
}
