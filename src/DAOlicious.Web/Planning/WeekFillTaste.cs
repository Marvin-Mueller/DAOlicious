using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// What an evening of "Fill the week" wishes among dishes that suit equally well
/// (docs/features/learned-taste.md): the people's turns go round the week, every third evening asks for a
/// dish nobody had yet, and what somebody dislikes comes last on every evening. Pure: the evening
/// decides, no clock and no random numbers.
/// </summary>
/// <param name="taste">What the party likes.</param>
/// <param name="extras">Household changes per recipe id (own categories).</param>
/// <param name="weekStart">Monday of the week to fill.</param>
/// <param name="favourites">
/// false when something else already chooses among the dishes (a weekly budget, a roll of the dice):
/// then only what somebody dislikes comes last.
/// </param>
public sealed class WeekFillTaste(LearnedTaste taste, IReadOnlyDictionary<string, RecipeExtras> extras, DateOnly weekStart, bool favourites = true)
{
    /// <summary>Every third evening is for something new.</summary>
    private const int NewEvery = 3;

    private readonly Dictionary<(string Id, int Evening), TasteStep> _wishes = [];
    private readonly Dictionary<string, TasteDish> _dishes = [with(StringComparer.Ordinal)];

    /// <summary>Where the recipe stands on that evening: wished, neither, or disliked by somebody.</summary>
    public TasteStep Wish(RecipeListItem recipe, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var evening = favourites ? Evening(day) : 0;
        if (_wishes.TryGetValue((recipe.Id, evening), out var known))
        {
            return known;
        }

        if (!_dishes.TryGetValue(recipe.Id, out var dish))
        {
            _dishes[recipe.Id] = dish = TasteDish.Of(recipe, extras.GetValueOrDefault(recipe.Id));
        }

        var step = evening switch
        {
            _ when !favourites => taste.For(dish) == TasteStep.Disliked ? TasteStep.Disliked : TasteStep.Open,
            < 0 => taste.ForSomethingNew(dish),
            _ => taste.ForTurn(dish, evening),
        };
        return _wishes[(recipe.Id, evening)] = step;
    }

    /// <summary>
    /// Whose turn the evening is, counted through the party; negative when it asks for something new.
    /// The count goes on from week to week, so the same person does not get every Monday.
    /// </summary>
    private int Evening(DateOnly day)
    {
        var inWeek = day.DayNumber - weekStart.DayNumber;
        if (inWeek % NewEvery == NewEvery - 1)
        {
            return -1;
        }

        var turn = (weekStart.DayNumber / 7) + inWeek - (inWeek / NewEvery);
        return taste.People == 0 ? 0 : turn % taste.People;
    }
}
