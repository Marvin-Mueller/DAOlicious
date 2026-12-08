using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Planning;

/// <summary>
/// A vote on one meal of one day (docs/features/dish-vote.md): the party of "Today for" when it started, two or
/// three candidate recipes and one ballot per person (person id to recipe id). Ending it
/// writes a normal <see cref="PlannedMeal"/>; the vote itself never changes a verdict.
/// </summary>
/// <param name="Id">Stable id.</param>
/// <param name="Day">The day voted on (today when it started).</param>
/// <param name="Meal">The meal voted on.</param>
/// <param name="PartyKey">"Today for" key of the party (who votes, whose traffic light counts).</param>
/// <param name="Candidates">Recipe ids in suggestion order (the last tie-breaker).</param>
/// <param name="Ballots">Person id to the recipe id that person picked.</param>
/// <param name="StartedBy">Account that started it, or null without accounts.</param>
/// <param name="StartedAt">When it started.</param>
/// <param name="EndedAt">When it ended, or null while it runs.</param>
/// <param name="Winner">Recipe id that won, once ended; null when it ended without planning a dish.</param>
/// <param name="Outcome">The count that decided, kept so the result shows the numbers that counted.</param>
public sealed record DishVote(
    string Id,
    DateOnly Day,
    MealSlot Meal,
    string PartyKey,
    IReadOnlyList<string> Candidates,
    IReadOnlyDictionary<string, string> Ballots,
    string? StartedBy,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt = null,
    string? Winner = null,
    VoteOutcome? Outcome = null)
{
    /// <summary>Whether ballots can still be cast.</summary>
    public bool IsOpen => EndedAt is null;

    /// <summary>The people of <paramref name="partyIds"/> who picked this recipe, in party order.</summary>
    public IReadOnlyList<string> VotersFor(string recipeId, IEnumerable<string> partyIds) =>
        [.. partyIds.Where(p => Ballots.TryGetValue(p, out var r) && r == recipeId)];
}

/// <summary>The outcome of a vote: the winning recipe and whether a tie had to be broken.</summary>
/// <param name="RecipeId">The winner.</param>
/// <param name="Votes">Ballots the winner got.</param>
/// <param name="Tie">True when another candidate had as many ballots.</param>
/// <param name="Counted">Ballots that counted (people of the party).</param>
public sealed record VoteOutcome(string RecipeId, int Votes, bool Tie, int Counted);

/// <summary>What ending a vote decided: whether it ends, and with which outcome (null: ended without a dish).</summary>
/// <param name="End">True to end the vote, false to keep it open.</param>
/// <param name="Outcome">The winner, or null when it ends without planning one.</param>
public sealed record VoteSettlement(bool End, VoteOutcome? Outcome);

/// <summary>
/// Counting a vote (docs/features/dish-vote.md, decision 5): pure, no I/O. Most ballots win; on a tie Green
/// before Yellow, then the order of the suggestion. A candidate that is Red for the party at
/// that moment (a setting changed) or gone cannot win.
/// </summary>
public static class VoteCount
{
    /// <summary>Whether everyone of the party has cast a ballot.</summary>
    public static bool IsComplete(DishVote vote, IEnumerable<string> partyIds)
    {
        ArgumentNullException.ThrowIfNull(vote);
        return partyIds.All(vote.Ballots.ContainsKey);
    }

    /// <summary>
    /// The winner among the candidates that can still win, or null when nobody has voted for
    /// one of them or none can win.
    /// </summary>
    /// <param name="vote">The vote.</param>
    /// <param name="partyIds">The party's people; ballots of anyone else do not count.</param>
    /// <param name="verdictOf">The party's verdict for a candidate now; null when the recipe is gone.</param>
    public static VoteOutcome? Winner(DishVote vote, IReadOnlyCollection<string> partyIds, Func<string, Verdict?> verdictOf)
    {
        ArgumentNullException.ThrowIfNull(vote);
        ArgumentNullException.ThrowIfNull(verdictOf);
        var counted = vote.Ballots.Where(b => partyIds.Contains(b.Key)).Select(b => b.Value).ToList();
        var eligible = vote.Candidates
            .Select((id, order) => (Id: id, Order: order, Verdict: verdictOf(id)))
            .Where(c => CanWin(c.Verdict))
            .Select(c => (c.Id, c.Order, c.Verdict, Votes: counted.Count(r => r == c.Id)))
            .ToList();
        if (eligible.Count == 0 || eligible.All(c => c.Votes == 0))
        {
            return null;
        }

        var most = eligible.Max(c => c.Votes);
        var best = eligible.Where(c => c.Votes == most).OrderBy(c => c.Verdict).ThenBy(c => c.Order).ToList();
        return new VoteOutcome(best[0].Id, most, best.Count > 1, counted.Count);
    }

    /// <summary>Whether a candidate can still be picked and win: the party's verdict is Green or Yellow.</summary>
    public static bool CanWin(Verdict? verdict) => verdict is Verdict.Green or Verdict.Yellow;
}
