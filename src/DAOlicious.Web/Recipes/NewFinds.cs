using System.Data.Common;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>A find of the nightly search that suits the party.</summary>
/// <param name="Find">What was found.</param>
/// <param name="Verdict">Green or Yellow for the chosen people, never Red.</param>
public sealed record NewFind(Discovery Find, Verdict Verdict);

/// <summary>
/// "New finds" on the recipe list (ADR 0094): which finds suit the party. Compares stored flags
/// with the people's settings only, like every recipe. A find that is unchecked, holds something
/// somebody dislikes, or is a recipe of the household already is left out. What is probably to the
/// party's taste comes before the rest (docs/plans/learned-taste.md).
/// </summary>
public sealed partial class NewFinds(
    IDiscoveries discoveries, IRecipeQuery recipes, HouseholdOnlyPortals householdOnly, ILogger<NewFinds> logger,
    HouseholdTaste? taste = null)
{
    /// <summary>Rows on the list: a glance, not a second recipe list.</summary>
    internal const int Shown = 3;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the found recipes failed")]
    private static partial void LogUnreadable(ILogger logger, Exception exception);

    /// <summary>The finds to show, what fits as it is first, then what they probably like, then the newest; empty when they cannot be read.</summary>
    public IReadOnlyList<NewFind> For(ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        try
        {
            IReadOnlyList<Discovery> finds = [.. Allowed()];
            var liking = finds.Count == 0 ? null : taste?.For(audience);
            return [.. Fitting(finds, audience, liking).Where(f => recipes.GetById(f.Find.Id) is null).Take(Shown)];
        }
        catch (DbException ex)
        {
            LogUnreadable(logger, ex);
            return [];
        }
    }

    /// <summary>The find with <paramref name="id"/>; null when it has left the list meanwhile.</summary>
    public Discovery? Find(string? id)
    {
        try
        {
            return Allowed().FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.Ordinal));
        }
        catch (DbException ex)
        {
            LogUnreadable(logger, ex);
            return null;
        }
    }

    private IEnumerable<Discovery> Allowed() => discoveries.All().Where(d => householdOnly.MayShow(d.Portal));

    internal static IEnumerable<NewFind> Fitting(IReadOnlyList<Discovery> finds, ActiveAudience audience, LearnedTaste? taste = null)
    {
        var dislikes = audience.People.SelectMany(p => p.Dislikes ?? []).ToList();
        return finds
            .Where(find => !dislikes.Any(word => find.Lines.Any(line => TasteRule.Matches(word, line.CanonicalName))))
            .Select(find => (Find: find, Rating: RecipeEvaluation.Evaluate(find.Flags, find.Lines, audience.Settings)))
            .Where(x => x.Rating is { Verdict: not Verdict.Red, Uncertain: false })
            .OrderBy(x => x.Rating.Verdict == Verdict.Green ? 0 : 1)
            .ThenBy(x => taste?.For(TasteDish.Of(x.Find.Id, x.Find.Lines)) ?? TasteStep.Open)
            .ThenByDescending(x => x.Find.FoundOn)
            .Select(x => new NewFind(x.Find, x.Rating.Verdict));
    }
}

/// <summary>Taking over a find or a recipe searched by name: the usual import of its page.</summary>
public static class NewFindEndpoints
{
    /// <summary>Imports the find or web recipe whose id the form names.</summary>
    public const string ImportPath = "/recipes/found/import";

    /// <summary>
    /// Maps the post (antiforgery-validated, it binds the form). The address comes from the
    /// stored row, never from the form.
    /// </summary>
    public static IEndpointRouteBuilder MapNewFinds(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(ImportPath, (IFormCollection form, NewFinds finds, WebRecipeSearch web, IImportJobScheduler jobs) =>
        {
            var id = form["id"].ToString();
            return Results.LocalRedirect((finds.Find(id)?.SourceUrl ?? web.AddressOf(id)) is { } address
                ? ImportActivity.StatusHref(jobs.RunInBackground(jobs.EnqueueRecipe(address)))
                : RecipeListView.Page);
        });
        return app;
    }
}
