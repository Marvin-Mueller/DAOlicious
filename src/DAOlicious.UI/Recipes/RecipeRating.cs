using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// How much one person liked a recipe: one to five stars (docs/features/rating.md). Stored with the
/// household's extras (<see cref="RecipeExtras.Ratings"/>) next to the "Tolerated it?"
/// answers, one entry per person, the latest answer wins. Taste only: it never touches the
/// traffic light, the "why" or the default order.
/// </summary>
/// <param name="PersonId">Id of the person in <c>profiles.json</c>.</param>
/// <param name="Stars">1 to 5.</param>
/// <param name="On">Day of the answer (UTC).</param>
/// <param name="First">Day of the person's first stars when these replaced them; null when it is <paramref name="On"/>.</param>
public sealed record RatingEntry(string PersonId, int Stars, DateOnly On, DateOnly? First = null)
{
    /// <summary>Fewest stars a person can give.</summary>
    public const int Min = 1;

    /// <summary>Most stars a person can give.</summary>
    public const int Max = 5;

    /// <summary>Stars from which a dish counts as "gladly again" (and "liked by everyone").</summary>
    public const int Liked = 4;

    /// <summary>true for 1 to 5.</summary>
    public static bool IsValid(int stars) => stars is >= Min and <= Max;

    /// <summary>
    /// What the stars say about "cook again?", so no second question is needed:
    /// 1–2 rather not again, 3 so-so, 4–5 gladly again.
    /// </summary>
    public static CookAgain Meaning(int stars) => stars switch
    {
        >= Liked => CookAgain.Gladly,
        3 => CookAgain.SoSo,
        _ => CookAgain.RatherNot,
    };
}

/// <summary>The words under the stars (docs/features/rating.md).</summary>
public enum CookAgain
{
    /// <summary>1 or 2 stars: „lieber nicht wieder“.</summary>
    RatherNot = 0,

    /// <summary>3 stars: „geht so“.</summary>
    SoSo = 1,

    /// <summary>4 or 5 stars: „gern wieder“.</summary>
    Gladly = 2,
}

/// <summary>
/// The stars of a party for one recipe (pure, no I/O): what the sort "most stars" and later
/// readers (surprise me, monthly review) need, so none of them reads the list on its own.
/// </summary>
/// <param name="Rated">How many people of the party gave stars.</param>
/// <param name="Lowest">Fewest stars among them; 0 when nobody rated.</param>
/// <param name="Mean">Mean stars among them; 0 when nobody rated.</param>
/// <param name="LikedByEveryone">Every person of the party gave at least <see cref="RatingEntry.Liked"/> stars.</param>
public sealed record RatingSummary(int Rated, int Lowest, double Mean, bool LikedByEveryone)
{
    /// <summary>Nobody of the party rated it.</summary>
    public static readonly RatingSummary None = new(0, 0, 0, false);

    /// <summary>
    /// Summary over the party's people. Someone without stars counts as unrated, so a recipe
    /// only one person tried is not "liked by everyone".
    /// </summary>
    /// <param name="ratings">Stored stars of the recipe; null when nobody rated.</param>
    /// <param name="party">Today's party; null or empty gives <see cref="None"/>.</param>
    public static RatingSummary For(IReadOnlyList<RatingEntry>? ratings, IReadOnlyList<PersonProfile>? party)
    {
        if (ratings is null || party is null || ratings.Count == 0 || party.Count == 0)
        {
            return None;
        }

        var size = party.Count;
        var stars = party
            .Select(p => ratings.FirstOrDefault(r => string.Equals(r.PersonId, p.Id, StringComparison.Ordinal))?.Stars)
            .OfType<int>()
            .ToList();
        return stars.Count == 0
            ? None
            : new(stars.Count, stars.Min(), stars.Average(), stars.Count == size && stars.Min() >= RatingEntry.Liked);
    }

    /// <summary>Group for the sort: 0 = liked by everyone, 1 = some stars, 2 = none.</summary>
    public int Group => (LikedByEveryone, Rated) switch
    {
        (true, _) => 0,
        (false, > 0) => 1,
        _ => 2,
    };
}
