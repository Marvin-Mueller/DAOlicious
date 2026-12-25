using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Antiforgery;

namespace DAOlicious.Web.Journey;

/// <summary>
/// Takes a journey recipe into the household's own recipes as soon as someone does something
/// with it: plans it, puts it on the list, saves it, edits it, answers "How was it?". One place for
/// every form, so no endpoint has to know the journey.
/// </summary>
public static partial class JourneyTaking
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

    /// <summary>
    /// Makes a journey recipe one of the request's household's own; does nothing for any other id.
    /// While the recipe DB cannot be read the recipe stays untaken and the form still goes through:
    /// a meal noted from the plan must not get lost over it.
    /// </summary>
    public static void Take(IServiceProvider services, string? recipeId)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (recipeId is null || !JourneyRecipes.Is(recipeId))
        {
            return;
        }

        try
        {
            // Asked first: a write makes every household's reader load its rows again.
            if (services.CurrentJourney() is { } journey
                && services.CurrentRecipes().Query is var own
                && own.GetById(recipeId) is null
                && journey.Commands.Share(recipeId, services.CurrentHousehold().Id, services.GetRequiredService<TimeProvider>().GetUtcNow())
                && own.HomemadeLinks().Count > 0)
            {
                // Homemade parts are only rated into recipes the household has: from now on this is one.
                _ = services.GetRequiredService<IImportJobScheduler>().EnqueueHomemadeRefresh();
            }
        }
        catch (Exception ex) when (FailSafeRecipeQuery.IsOutage(ex))
        {
            LogNotTaken(services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(JourneyTaking)), ex, recipeId);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Taking the journey recipe {RecipeId} failed; the request goes on without it")]
    private static partial void LogNotTaken(ILogger logger, Exception exception, string recipeId);
}
