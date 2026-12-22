using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Api;

/// <summary>
/// What the household keeps with a recipe, changed from the app: favourite, portions and note
/// (docs/plans/native-app.md, 18c-4f). The same store and rules as the web's recipe page.
/// </summary>
internal static class AppApiRecipeSync
{
    /// <summary>Most changes one sync may carry.</summary>
    public const int MaxChanges = 200;

    /// <summary>Maps <c>/recipes/sync</c>.</summary>
    public static RouteGroupBuilder MapAppRecipeSync(this RouteGroupBuilder signedIn)
    {
        _ = signedIn.MapPost("/recipes/sync", (HttpContext ctx, AppRecipeSyncRequest? request) =>
        {
            if (request?.Changes is not { Count: <= MaxChanges } changes)
            {
                return AppApi.BadRequest();
            }

            // Taken from the request only now: the token check has just said whose household it is.
            var recipes = ctx.RequestServices.GetRequiredService<IRecipeQuery>();
            var extras = ctx.RequestServices.GetRequiredService<RecipeExtrasStore>();
            var today = ctx.RequestServices.GetRequiredService<AudienceResolver>().Today();
            // Still readable until it is purged, but its note goes with it: the app has to say so while it has the text.
            var deleted = extras.DeletedIds();
            List<string> touched = [];
            List<int> rejected = [];
            foreach (var (index, change) in changes.Index())
            {
                if (change is { RecipeId: { Length: > 0 and <= 100 } id } && !deleted.Contains(id) && recipes.GetById(id) is { } recipe && Apply(change, recipe, extras, today))
                {
                    touched.Add(id);
                }
                else
                {
                    rejected.Add(index);
                }
            }

            return Results.Ok(new AppRecipeSyncResponse(
                [.. touched.Distinct(StringComparer.Ordinal).Select(id => new AppRecipeKept(id, Kept(extras.Get(id))))], rejected));
        });

        return signedIn;
    }

    /// <summary>What the app shows of a recipe's additions; null when there is none of it.</summary>
    /// <param name="extras">Everything stored with the recipe.</param>
    public static AppRecipeExtras? Kept(RecipeExtras extras) =>
        extras is { Favorite: false, Servings: null, Note: null or "" } ? null : new(extras.Favorite, extras.Servings, extras.Note);

    private static bool Apply(AppRecipeChange change, RecipeDetail recipe, RecipeExtrasStore extras, DateOnly today)
    {
        switch (change.Kind)
        {
            case AppRecipeChangeKind.Favorite:
                extras.SetFavorite(recipe.Id, change.Favorite, today);
                return true;
            case AppRecipeChangeKind.Servings:
                if (change.Servings is < 1 or > Portions.MaxServings)
                {
                    return false;
                }

                extras.SetServings(recipe.Id, Portions.Correction(change.Servings, recipe.Servings));
                return true;
            case AppRecipeChangeKind.Note:
                extras.SetNote(recipe.Id, change.Note);
                return true;
            default:
                return false;
        }
    }
}
