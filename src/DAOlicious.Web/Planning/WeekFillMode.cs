using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Which recipes "Fill the week" may pick (docs/features/week-fill.md). <see cref="Plain"/> knows the
/// verdict only; <see cref="For"/> also knows what the party thinks of its dishes: Yellow comes only
/// when everyone liked it, what somebody did not tolerate never. Which of them an evening gets first
/// is <see cref="WeekFillTaste"/>. Pure: no I/O, no clock, no random numbers.
/// </summary>
public sealed class WeekFillMode
{
    /// <summary>Form value of a shake on the week plan: one free evening, a dish by chance.</summary>
    public const string DiceValue = "wuerfel";

    /// <summary>Form field with the number that was rolled; it picks the dish.</summary>
    public const string RollField = "roll";

    /// <summary>Every green dinner of the list, without anybody's stars.</summary>
    public static readonly WeekFillMode Plain = new(r => r.Verdict == Verdict.Green, string.Empty);

    private readonly Func<RecipeListItem, bool> _keep;

    private WeekFillMode(Func<RecipeListItem, bool> keep, string seed)
    {
        _keep = keep;
        Seed = seed;
    }

    /// <summary>Prefix of the weekly hash, so a roll of the dice does not suggest the week's own order.</summary>
    public string Seed { get; }

    /// <summary>
    /// The fill for a party: every green dinner, plus the Yellow ones everyone of the party gave 4 or
    /// 5 stars (<see cref="RatingSummary.LikedByEveryone"/>; they cooked it with its substitutes
    /// before). Nothing with a "Tolerated it?" answer of the party that is "no" or was taken back by
    /// complaints. Red never.
    /// </summary>
    /// <param name="extras">Household changes per recipe id (stars and tolerance answers).</param>
    /// <param name="party">People the dishes are planned for.</param>
    /// <param name="toChoose">People pick from what comes and see its verdict: then every Yellow dish may come, after the Green ones.</param>
    public static WeekFillMode For(IReadOnlyDictionary<string, RecipeExtras> extras, IReadOnlyList<PersonProfile> party, bool toChoose = false)
    {
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(party);
        var ids = party.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        return new WeekFillMode(
            r => Tolerated(r) && (r.Verdict == Verdict.Green || (r.Verdict == Verdict.Yellow && (toChoose || Liked(r)))),
            string.Empty);

        bool Liked(RecipeListItem r)
        {
            return extras.GetValueOrDefault(r.Id) is { } e && RatingSummary.For(e.Ratings, party).LikedByEveryone;
        }

        bool Tolerated(RecipeListItem r)
        {
            return !(extras.GetValueOrDefault(r.Id)?.Tried ?? []).Any(t => t.Doubtful && ids.Contains(t.PersonId));
        }
    }

    /// <summary>The same dishes in an order the roll decides, so every shake can bring another one.</summary>
    /// <param name="roll">The rolled number as posted.</param>
    public WeekFillMode Rolled(string? roll) => new(_keep, $"{DiceValue}{roll}|");

    /// <summary>Whether the posted form value is a roll of the dice.</summary>
    public static bool IsDice(string? value) => string.Equals(value, DiceValue, StringComparison.Ordinal);

    /// <summary>Whether the mode may pick this evaluated recipe at all.</summary>
    public bool Keeps(RecipeListItem recipe) => _keep(recipe);
}
