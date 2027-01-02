using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The filter sheet's live counts (docs/features/filter-counts.md): the sheet sends its
/// fields as they are while the person taps, and gets back how many recipes each choice leaves.
/// Read-only, from stored fields; the page itself renders the same counts without JavaScript.
/// </summary>
public static class RecipeFilterCountEndpoints
{
    /// <summary>Path the sheet asks (same query string as the recipe list).</summary>
    public const string Path = "/recipes/count";

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static IEndpointRouteBuilder MapRecipeFilterCounts(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet(Path, (HttpContext ctx, IRecipeQuery recipes, RecipeExtrasStore extras, AudienceResolver audiences,
            SeasonMonth month, PantryStore pantry, WishReader wishes) =>
        {
            var language = LanguagePreference.Resolve(ctx);
            var view = wishes.Read(RecipeListView.From(ctx.Request.Query), language);
            var audience = audiences.Resolve(ctx);
            var list = RecipeListSource.Load(recipes, extras, audience, view.ShowRed, language.Content);
            var counts = RecipeFilterCounts.Of(view, list.Recipes, RecipeTags.InUse(list.Recipes, list.Extras), list.Extras,
                audience.People, month.Current, pantry.All());
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.Json(new { total = counts.Total, options = counts.Options });
        });
        return app;
    }
}
