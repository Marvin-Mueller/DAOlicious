using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Was ist aufgebraucht?" after cooking (wish 20b part 2, ADR 0040 point 4): the last screen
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
    /// The pantry rows a recipe uses when cooked for "Today for": the same lines "Add to
    /// shopping list" would add (substitutes applied, scaled to the party), against the pantry.
    /// </summary>
    public static IReadOnlyList<PantryUse> Uses(RecipeDetail recipe, ActiveAudience audience, int? servings, PantryStore pantry)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(pantry);
        var stock = pantry.All();
        return stock.Count == 0
            ? []
            : Pantry.Used(stock, ShoppingList.FromRecipe(recipe, ShoppingCost.Party(audience), ShoppingCost.NoId, audience.PortionsToBuy, servings));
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
            var id = form["recipeId"].ToString();
            var recipe = string.IsNullOrWhiteSpace(id) ? null : recipes.GetById(id, LanguagePreference.Resolve(ctx).Content);
            if (recipe is null)
            {
                return Results.LocalRedirect(PantryEndpoints.PagePath);
            }

            var uses = Uses(recipe, audiences.Resolve(ctx), extras.Get(recipe.Id).Servings, pantry);
            var changed = pantry.TakeOut(uses, [.. form["leer"].Select(k => k ?? "")], audiences.Today());
            _ = int.TryParse(form["schritt"].ToString(), out var step);
            return Results.LocalRedirect(CookAddress(recipe.Id, form["original"].ToString(), form["fassung"].ToString(), step, changed));
        });

        return app;
    }
}
