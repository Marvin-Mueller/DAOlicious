using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Which recipes "Fill the week" may pick and how it orders them inside a category (docs/features/surprise-me.md).
/// <see cref="Plain"/> is the classic fill (green recipes only); <see cref="Liked"/> is "Surprise
/// me": dishes everyone of the party gave 4 or 5 stars and nobody reported as not tolerated,
/// Green before Yellow, with its own weekly seed. Pure: no I/O, no clock, no random numbers.
/// </summary>
public sealed class WeekFillMode
{
    /// <summary>Form value of the "Surprise me" button (<c>mode=geschmeckt</c>).</summary>
    public const string LikedValue = "geschmeckt";

    /// <summary>Form value of a shake on the week plan: one free evening, a dish by chance.</summary>
    public const string DiceValue = "wuerfel";

    /// <summary>Form field with the number that was rolled; it picks the dish.</summary>
    public const string RollField = "roll";

    /// <summary>Classic "Fill the week": every green dinner of the list.</summary>
    public static readonly WeekFillMode Plain = new(r => r.Verdict == Verdict.Green, string.Empty);

    private readonly Func<RecipeListItem, bool> _keep;

    private WeekFillMode(Func<RecipeListItem, bool> keep, string seed)
    {
        _keep = keep;
        Seed = seed;
    }

    /// <summary>Prefix of the weekly hash, so the two modes do not suggest the same order.</summary>
    public string Seed { get; }

    /// <summary>
    /// "Surprise me" for a party: Green or Yellow, liked by everyone of the party
    /// (<see cref="RatingSummary.LikedByEveryone"/>) and nobody's "Tolerated it?" answer is
    /// "no" or was taken back by complaints. Red never.
    /// </summary>
    /// <param name="extras">Household changes per recipe id (stars and tolerance answers).</param>
    /// <param name="party">People of the party under "Today for".</param>
    public static WeekFillMode Liked(IReadOnlyDictionary<string, RecipeExtras> extras, IReadOnlyList<PersonProfile> party)
    {
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(party);
        var ids = party.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        return new WeekFillMode(
            r => r.Verdict is Verdict.Green or Verdict.Yellow
                && extras.GetValueOrDefault(r.Id) is { } e
                && RatingSummary.For(e.Ratings, party).LikedByEveryone
                && !(e.Tried ?? []).Any(t => t.Doubtful && ids.Contains(t.PersonId)),
            LikedValue + "|");
    }

    /// <summary>Mode from the posted form value; anything unknown is the plain fill.</summary>
    public static bool IsLiked(string? value) => string.Equals(value, LikedValue, StringComparison.Ordinal);

    /// <summary>The dishes of the plain fill in an order the roll decides, so every shake can bring another one.</summary>
    /// <param name="roll">The rolled number as posted.</param>
    public static WeekFillMode Dice(string? roll) => new(Plain.Keeps, $"{DiceValue}{roll}|");

    /// <summary>The mode a posted fill form asks for; anything unknown is the plain fill.</summary>
    /// <param name="form">The posted form.</param>
    /// <param name="extras">Household changes per recipe id, for <see cref="Liked"/>.</param>
    /// <param name="party">People of the party under "Today for", for <see cref="Liked"/>.</param>
    public static WeekFillMode Of(IFormCollection form, IReadOnlyDictionary<string, RecipeExtras> extras, IReadOnlyList<PersonProfile> party)
    {
        ArgumentNullException.ThrowIfNull(form);
        return form[MealPlanEndpoints.ModeParam].ToString() switch
        {
            LikedValue => Liked(extras, party),
            DiceValue => Dice(form[RollField]),
            _ => Plain,
        };
    }

    /// <summary>Whether the posted form value is a roll of the dice.</summary>
    public static bool IsDice(string? value) => string.Equals(value, DiceValue, StringComparison.Ordinal);

    /// <summary>Whether the mode may pick this evaluated recipe at all.</summary>
    public bool Keeps(RecipeListItem recipe) => _keep(recipe);

    /// <summary>
    /// Whether at least one dish of this mode can still go into the week: a dinner that is not
    /// planned this week or the week before. The page shows the button only then.
    /// </summary>
    public bool CanPlan(IReadOnlyList<RecipeListItem> evaluated, IReadOnlyDictionary<string, RecipeExtras> extras, IReadOnlyList<PlannedMeal> plan, DateOnly weekStart) =>
        WeekFill.Candidates(evaluated, extras, plan, weekStart, this).Count > 0;
}
