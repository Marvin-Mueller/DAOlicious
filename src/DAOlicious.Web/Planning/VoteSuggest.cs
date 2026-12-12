using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Candidates for the vote on tonight's dish (docs/features/dish-vote.md, decision 3): pure runtime logic over
/// the list evaluated for the party, with the ranking and variety rules of
/// <see cref="WeekFill"/>. Green before Yellow, "Mit Anpassung" before "Ungeprüft", never Red; none planned from a week before to
/// a week after; varied main ingredients against yesterday, today and tomorrow and among the
/// candidates themselves, as long as enough varied ones are left. Stable within a day.
/// </summary>
public static class VoteSuggest
{
    /// <summary>How many candidates a vote offers at most.</summary>
    public const int Count = 3;

    /// <summary>Fewer suitable recipes than this make no vote.</summary>
    public const int Minimum = 2;

    /// <summary>Up to <see cref="Count"/> candidates, or none when fewer than <see cref="Minimum"/> suit.</summary>
    /// <param name="evaluated">The recipe list, evaluated for the party (deleted ones left out).</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    /// <param name="plan">The whole plan.</param>
    /// <param name="day">The day voted on.</param>
    /// <param name="planned">Planned recipes that are not in <paramref name="evaluated"/>, for variety.</param>
    public static IReadOnlyList<RecipeListItem> For(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        DateOnly day,
        IReadOnlyList<RecipeListItem>? planned = null)
    {
        ArgumentNullException.ThrowIfNull(evaluated);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(plan);

        var recent = WeekFill.Recent(plan, day.AddDays(-7), day.AddDays(7));
        var seed = MealPlanEndpoints.Iso(day);
        HashSet<string> taken = [with(StringComparer.OrdinalIgnoreCase), .. WeekFill.MainsByDay(evaluated, planned, plan, day.AddDays(-1), day.AddDays(1)).Values.SelectMany(m => m)];

        var picks = new List<RecipeListItem>();
        // Green, then "Mit Anpassung", then "Ungeprüft" (RecipeListItem.PickOrder); never Red.
        foreach (var order in (int[])[0, 1, 2])
        {
            var pool = WeekFill.Ranked(evaluated, order, extras, recent, seed);
            // Varied ones first, then whatever of this colour is left.
            foreach (var varied in (bool[])[true, false])
            {
                foreach (var candidate in pool)
                {
                    if (picks.Count == Count)
                    {
                        break;
                    }

                    if (picks.Contains(candidate.Recipe) || (varied && candidate.Mains.Overlaps(taken)))
                    {
                        continue;
                    }

                    picks.Add(candidate.Recipe);
                    taken.UnionWith(candidate.Mains);
                }
            }
        }

        return picks.Count < Minimum ? [] : picks;
    }
}
