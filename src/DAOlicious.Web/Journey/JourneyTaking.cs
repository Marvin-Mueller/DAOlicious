using DAOlicious.Web.Household;
using Microsoft.AspNetCore.Antiforgery;

namespace DAOlicious.Web.Journey;

/// <summary>
/// Takes a journey recipe into the household's own recipes as soon as someone does something
/// with it: plans it, puts it on the list, saves it, edits it, answers "How was it?". One place for
/// every form, so no endpoint has to know the journey.
/// </summary>
public static class JourneyTaking
{
    private const string RecipeField = "recipeId";

    private const string RecipeRouteKey = "id";

    private static readonly PathString RecipePages = "/recipe";

    private static readonly PathString[] Areas = ["/recipes", "/week", "/shopping", "/diary", "/today"];

    /// <summary>Runs after the antiforgery check: a form it refused takes nothing.</summary>
    public static IApplicationBuilder UseJourneyTaking(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Use(async (context, next) =>
        {
            if (HttpMethods.IsPost(context.Request.Method)
                // Before anything asks for the form: a refused one throws on the first look.
                && context.Features.Get<IAntiforgeryValidationFeature>() is { IsValid: true }
                && context.Request.HasFormContentType)
            {
                // A form of a recipe's own page (editing it) names the recipe in the address only.
                if (context.Request.Path.StartsWithSegments(RecipePages, StringComparison.Ordinal))
                {
                    Take(context.RequestServices, context.GetRouteValue(RecipeRouteKey) as string);
                }
                else if (Areas.Any(a => context.Request.Path.StartsWithSegments(a, StringComparison.Ordinal)))
                {
                    var form = await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false);
                    Take(context.RequestServices, form[RecipeField].ToString());
                }
            }

            await next(context).ConfigureAwait(false);
        });
    }

    /// <summary>Makes a journey recipe one of the request's household's own; does nothing for any other id.</summary>
    public static void Take(IServiceProvider services, string? recipeId)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Asked first: a write makes every household's reader load its rows again.
        if (recipeId is not null
            && JourneyRecipes.Is(recipeId)
            && services.CurrentJourney() is { } journey
            && services.CurrentRecipes().Query.GetById(recipeId) is null)
        {
            _ = journey.Commands.Share(recipeId, services.CurrentHousehold().Id, services.GetRequiredService<TimeProvider>().GetUtcNow());
        }
    }
}
