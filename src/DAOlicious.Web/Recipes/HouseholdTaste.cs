using System.Data.Common;
using DAOlicious.Data;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Gathers what the household stored about its dishes and learns the party's taste from it
/// (<see cref="LearnedTaste"/>, docs/plans/learned-taste.md). Stored rows only (ADR 0001).
/// </summary>
public sealed partial class HouseholdTaste(
    IRecipeQuery recipes, RecipeExtrasStore extras, MealPlanStore plan, DishVoteStore votes, AudienceResolver audiences, ILogger<HouseholdTaste> logger)
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the recipes for the learned taste failed")]
    private static partial void LogUnreadable(ILogger logger, Exception exception);

    /// <summary>The taste of the chosen people; <see cref="LearnedTaste.Nothing"/> while there is nothing to learn from.</summary>
    public LearnedTaste For(ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        var today = audiences.Today();
        var all = extras.GetAll();
        var past = plan.GetAll().Where(m => m.Day < today).ToList();
        var ballots = votes.Past(today)
            .SelectMany(v => v.Ballots.Select(b => new TasteBallot(b.Key, b.Value, v.Candidates)))
            .ToList();
        if (all.Count + past.Count + ballots.Count == 0 && audience.People.All(p => p.Dislikes is not { Count: > 0 }))
        {
            return LearnedTaste.Nothing;
        }

        try
        {
            // Red ones too: a dish the party must not eat any more still says what they like.
            var dishes = recipes.Query(new RecipeFilter(HideRed: false)).Select(r => TasteDish.Of(r, all.GetValueOrDefault(r.Id))).ToList();
            return LearnedTaste.Learn(audience.People, dishes, all, Eaten(past), ballots);
        }
        catch (DbException ex)
        {
            LogUnreadable(logger, ex);
            return LearnedTaste.Nothing;
        }
    }

    /// <summary>Every fresh cooking once: a pot that feeds three days is one choice.</summary>
    private List<EatenDish> Eaten(List<PlannedMeal> past)
    {
        var parties = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);
        return [.. CookOnce.Cookings(past, past).Select(c => new EatenDish(c.Meal.RecipeId, c.Meal.Day, PeopleOf(c.Meal.AudienceKey)))];

        IReadOnlyCollection<string> PeopleOf(string key)
        {
            return parties.TryGetValue(key, out var known)
                ? known
                : parties[key] = [.. audiences.Resolve(key).People.Select(p => p.Id)];
        }
    }
}
