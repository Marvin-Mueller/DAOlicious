using DAOlicious.Web.News;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Authorization;

namespace DAOlicious.Web.Household;

/// <summary>Notes which area of the app a request uses, for the household it belongs to.</summary>
public static class AreaUseNotes
{
    /// <summary>
    /// After the access gate, so it is the household's own. A page opened or something saved counts,
    /// from everybody; what a script asks for by itself, a page stored ahead and the automated checks do
    /// not. The native app counts when it syncs: that may be too often, but never hides what somebody uses.
    /// </summary>
    public static IApplicationBuilder UseAreaUse(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Use(async (context, next) =>
        {
            await next(context).ConfigureAwait(false);
            var request = context.Request;
            // Pages for people without an account (sign-in, invitations) say nothing about the household.
            if (context.Response.StatusCode >= StatusCodes.Status400BadRequest
                || context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null
                || UsageCounting.IsPrefetch(request)
                || AgentAccessMiddleware.IsAgent(context))
            {
                return;
            }

            if (IsByHand(request))
            {
                context.RequestServices.GetRequiredService<FeatureAreaStore>().NoteUse(AreaOf(request.Path));
            }
        });
    }

    /// <summary>
    /// A page somebody opened asks for HTML; pictures and what a script looks up (the saved markets, a fresh form key) do not.
    /// What is saved, and the native app's sync, always counts.
    /// </summary>
    public static bool IsByHand(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            || request.Path.StartsWithSegments(Api.AppApi.Prefix, StringComparison.Ordinal)
            || request.Headers.Accept.Any(a => a?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true);
    }

    /// <summary>The area a page or action belongs to, or null.</summary>
    public static FeatureArea? AreaOf(PathString path)
    {
        if (path.StartsWithSegments(Api.AppApi.Prefix, StringComparison.Ordinal, out var api))
        {
            return api.Value?.Split('/') is [_, var part, ..]
                ? part switch
                {
                    "diary" => FeatureArea.Diary,
                    "week-plan" => FeatureArea.WeekPlan,
                    "shopping-list" => FeatureArea.Shopping,
                    _ => null,
                }
                : null;
        }

        // "What do we eat?" fills the week without opening it.
        return path.StartsWithSegments("/today/vote", StringComparison.Ordinal)
            ? FeatureArea.WeekPlan
            : NewsAreas.Of(path.Value, null);
    }
}
