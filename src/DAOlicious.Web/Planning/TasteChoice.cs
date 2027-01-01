using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// What each place wishes when people get a few dishes to choose from (docs/features/learned-taste.md):
/// the party's turns go round the places and on from day to day, and the last place is something new.
/// </summary>
public static class TasteChoice
{
    /// <summary>Where the dish stands for that place.</summary>
    /// <param name="taste">What the party likes.</param>
    /// <param name="dish">The dish.</param>
    /// <param name="day">The day the choice is for.</param>
    /// <param name="place">Place in the choice, from 0.</param>
    /// <param name="places">How many dishes the choice has.</param>
    public static TasteStep Wish(LearnedTaste taste, TasteDish dish, DateOnly day, int place, int places)
    {
        ArgumentNullException.ThrowIfNull(taste);
        return place == places - 1 ? taste.ForSomethingNew(dish) : taste.ForTurn(dish, day.DayNumber + place);
    }
}
