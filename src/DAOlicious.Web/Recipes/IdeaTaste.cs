namespace DAOlicious.Web.Recipes;

/// <summary>
/// What the start page's idea wishes among recipes that suit equally well
/// (docs/features/learned-taste.md): the people's turns go round, and every third recipe is one nobody
/// had yet. Pure: the day decides.
/// </summary>
public static class IdeaTaste
{
    private const int NewEvery = 3;

    /// <summary>Where the dish stands on that day.</summary>
    /// <param name="taste">What the party likes.</param>
    /// <param name="dish">The dish.</param>
    /// <param name="day">The day of the idea.</param>
    /// <param name="cycle">
    /// Days until a recipe is the idea again, because other kinds of ideas come between. The turns count
    /// these cycles: counted in days, a party as large as the cycle would always get the same person's turn.
    /// </param>
    public static TasteStep Wish(LearnedTaste taste, TasteDish dish, DateOnly day, int cycle)
    {
        ArgumentNullException.ThrowIfNull(taste);
        var round = day.DayNumber / cycle;
        return round % NewEvery == NewEvery - 1 ? taste.ForSomethingNew(dish) : taste.ForTurn(dish, round - (round / NewEvery));
    }
}
