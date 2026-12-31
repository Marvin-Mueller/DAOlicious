using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>A learned ingredient as the person page draws it: the clearer the taste, the larger.</summary>
/// <param name="Key">What the form posts (<see cref="LearnedFood.Key"/>).</param>
/// <param name="Name">Name in the shown language.</param>
/// <param name="Icon">Drawn icon, or null: then its first letter stands in, never a wrong picture.</param>
/// <param name="Size">1 (faint) to 3 (clear).</param>
/// <param name="Liked">Likes it, or rather not; null when nothing speaks for either any more (then it was taken back).</param>
/// <param name="TakenBack">The person said it is not so.</param>
public sealed record TasteBubble(string Key, string Name, string? Icon, int Size, bool? Liked, bool TakenBack)
{
    /// <summary>Form field: one value per ingredient that was on the page.</summary>
    public const string ShownField = "learnedShown";

    /// <summary>Form field: the ones among them that are still right.</summary>
    public const string Field = "learned";

    /// <summary>At most this many liked, and half as many disliked, are drawn.</summary>
    private const int Most = 8;

    /// <summary>Basics by their icon: every kitchen uses them, whatever anybody likes.</summary>
    private static readonly HashSet<string> Basics = [with(StringComparer.Ordinal), "water", "salt", "pepper", "oil", "sugar", "flour", "sachet"];

    /// <summary>
    /// Draws what was learned with the household's own ingredient names. An ingredient no recipe has any
    /// more is only kept when it was taken back, so that it can be brought back.
    /// </summary>
    /// <param name="foods">What was learned.</param>
    /// <param name="dislikes">The person's own words, also typed in the shown language: these stand below anyway.</param>
    /// <param name="index">The ingredients of the household's recipes.</param>
    /// <param name="language">Shown language.</param>
    public static IReadOnlyList<TasteBubble> Of(
        IReadOnlyList<LearnedFood> foods, IReadOnlyList<string> dislikes, IReadOnlyList<IngredientInfo> index, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(foods);
        ArgumentNullException.ThrowIfNull(dislikes);
        ArgumentNullException.ThrowIfNull(index);
        if (foods.Count == 0)
        {
            return [];
        }

        var known = index.Where(IngredientCatalog.IsFoodName)
            .GroupBy(i => TasteRule.Normalize(i.CanonicalName), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.MaxBy(i => i.RecipeCount), StringComparer.Ordinal);
        var telling = foods.Where(f =>
            !f.TakenBack
            && known.TryGetValue(f.Key, out var info) && info is not null
            && !Basics.Contains(info.Icon ?? "")
            && !SaidThemselves(info)).ToList();
        return [.. telling.Where(f => f.Liking >= 0).Take(Most)
            .Concat(telling.Where(f => f.Liking < 0).Take(Most / 2))
            .Concat(foods.Where(f => f.TakenBack))
            .Select(f =>
            {
                var info = known.GetValueOrDefault(f.Key);
                var name = info is null ? char.ToUpperInvariant(f.Key[0]) + f.Key[1..] : IngredientCatalog.FoodName(info, language);
                return new TasteBubble(f.Key, name, info?.Icon, SizeOf(Math.Abs(f.Liking)), DirectionOf(f.Liking), f.TakenBack);
            })];

        bool SaidThemselves(IngredientInfo info)
        {
            var shown = IngredientCatalog.FoodName(info, language);
            return dislikes.Any(d => TasteRule.MatchesTranslated(d, shown));
        }
    }

    /// <summary>The signs can go again (a star cleared, a vote too old): then nothing is claimed about a taken-back one.</summary>
    private static bool? DirectionOf(double liking) => Math.Abs(liking) < LearnedTaste.Clear ? null : liking > 0;

    /// <summary>
    /// What the person took back, read from the form: what was on the page and is not ticked any more. Null when the
    /// page showed nothing, so the stored ones stay.
    /// </summary>
    public static IReadOnlyList<string>? TakenBackIn(IEnumerable<string?> shown, IEnumerable<string?> ticked)
    {
        List<string> all = [.. shown.OfType<string>()];
        return all.Count == 0 ? null : [.. all.Except(ticked.OfType<string>(), StringComparer.Ordinal)];
    }

    /// <summary>Two dishes with five stars are a clear taste, two with four a faint one.</summary>
    private static int SizeOf(double liking) => liking switch
    {
        >= 0.55 => 3,
        >= 0.35 => 2,
        _ => 1,
    };
}
