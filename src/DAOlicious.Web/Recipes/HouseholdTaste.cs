using System.Data.Common;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Gathers what the household stored about its dishes and learns the party's taste from it
/// (<see cref="LearnedTaste"/>, docs/features/learned-taste.md). Stored rows only (ADR 0001).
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
        return For(audience.People);
    }

    /// <summary>What the app learned about one person, to show on their page.</summary>
    public IReadOnlyList<LearnedFood> Foods(PersonProfile person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return For([person]).Foods(person.Id);
    }

    private LearnedTaste For(IReadOnlyList<PersonProfile> people)
    {
        var today = audiences.Today();
        var all = extras.GetAll();
        var past = plan.GetAll().Where(m => m.Day < today).ToList();
        var ballots = votes.Past(today)
            .SelectMany(v => v.Ballots.Select(b => new TasteBallot(b.Key, b.Value, v.Candidates)))
            .ToList();
        if (all.Count + past.Count + ballots.Count == 0 && people.All(p => p.Dislikes is not { Count: > 0 } && p.NotLearned is not { Count: > 0 }))
        {
            return LearnedTaste.Nothing;
        }

        try
        {
            // Red ones too: a dish the party must not eat any more still says what they like.
            var dishes = recipes.Query(new RecipeFilter(HideRed: false)).Select(r => TasteDish.Of(r, all.GetValueOrDefault(r.Id))).ToList();
            return LearnedTaste.Learn(people, dishes, all, Eaten(past), ballots, Swapped(past));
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
        var people = Parties(past);
        return [.. CookOnce.Cookings(past, past).Select(c => new EatenDish(c.Meal.RecipeId, c.Meal.Day, people[c.Meal.AudienceKey]))];
    }

    /// <summary>Somebody who leafs through the whole list says little about each dish: only the latest count.</summary>
    private const int MaxSwapped = 10;

    private List<SwappedDish> Swapped(List<PlannedMeal> past)
    {
        var people = Parties(past.Where(m => m.SwappedAway is not null));
        return [.. past.SelectMany(m => (m.SwappedAway ?? []).TakeLast(MaxSwapped).Select(id => new SwappedDish(id, people[m.AudienceKey])))];
    }

    private Dictionary<string, IReadOnlyCollection<string>> Parties(IEnumerable<PlannedMeal> meals) =>
        meals.Select(m => m.AudienceKey).Distinct(StringComparer.Ordinal)
            .ToDictionary(key => key, IReadOnlyCollection<string> (key) => [.. audiences.Named(key).Select(p => p.Id)], StringComparer.Ordinal);
}
