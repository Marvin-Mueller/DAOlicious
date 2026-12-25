using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Votes on tonight's dish (docs/features/dish-vote.md, decision 6) in <c>dish-votes.json</c> in the household
/// folder (ADR 0027; also in the backup and the export). At most one vote per day and meal.
/// A vote lapses with its day, so nothing needs a background job; it stays readable for the learned
/// taste (<see cref="Past"/>) as long as the plan of that day and goes after that even when nobody votes any more
/// (<see cref="Expire"/>), and a ballot goes with its person (<see cref="Sweep"/>). Holds ids and names of picks only, nothing about health.
/// </summary>
public sealed class DishVoteStore(HouseholdFolder household)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "dish-votes.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<DishVote> _file = household.ListFile<DishVote>(FileName);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The vote on this day and meal, open or ended, or null.</summary>
    public DishVote? Find(DateOnly day, MealSlot meal, DateOnly today)
    {
        lock (_gate)
        {
            return Load(today).FirstOrDefault(v => v.Day == day && v.Meal == meal && v.Day >= today);
        }
    }

    /// <summary>The votes of days that are over, ended or lapsed.</summary>
    public IReadOnlyList<DishVote> Past(DateOnly today)
    {
        lock (_gate)
        {
            return [.. Load(today).Where(v => v.Day < today)];
        }
    }

    /// <summary>
    /// Starts a vote. An open vote on the same day and meal is kept and returned instead; an
    /// ended one is replaced (its dish was taken off the plan again).
    /// </summary>
    public DishVote Start(
        DateOnly day, MealSlot meal, string partyKey, IReadOnlyList<string> candidates, string? startedBy, DateTimeOffset now, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        DishVote? result = null;
        Change(today, all =>
        {
            result = all.FirstOrDefault(v => v.Day == day && v.Meal == meal && v.IsOpen);
            if (result is not null)
            {
                return;
            }

            _ = all.RemoveAll(v => v.Day == day && v.Meal == meal);
            result = new DishVote(
                StoreText.NewId(), day, meal, partyKey ?? "", [.. candidates], new Dictionary<string, string>(StringComparer.Ordinal), startedBy, now);
            all.Add(result);
        });
        return result!;
    }

    /// <summary>
    /// One person's pick on an open vote; a new pick replaces the old one. Returns the changed
    /// vote, or null when the vote is gone, ended or the recipe is not a candidate.
    /// </summary>
    public DishVote? Cast(string? voteId, string personId, string? recipeId, DateOnly today)
    {
        DishVote? result = null;
        Change(today, all =>
        {
            var index = all.FindIndex(v => v.Id == voteId && v.IsOpen && v.Day >= today && v.Candidates.Contains(recipeId ?? ""));
            if (index < 0)
            {
                return;
            }

            var ballots = new Dictionary<string, string>(all[index].Ballots, StringComparer.Ordinal) { [personId] = recipeId! };
            all[index] = result = all[index] with { Ballots = ballots };
        });
        return result;
    }

    /// <summary>
    /// Replaces one candidate of an open vote in place (docs/features/dish-vote.md, decision 3):
    /// the ballots for it are cleared, so those people pick again. Returns the changed vote,
    /// or null when the vote is gone or ended, <paramref name="replaced"/> is not a candidate
    /// or <paramref name="recipeId"/> already is one.
    /// </summary>
    public DishVote? Swap(string? voteId, string? replaced, string recipeId, DateOnly today)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipeId);
        DishVote? result = null;
        Change(today, all =>
        {
            var index = all.FindIndex(v => v.Id == voteId && v.IsOpen && v.Day >= today);
            var at = index < 0 ? -1 : all[index].Candidates.ToList().IndexOf(replaced ?? "");
            if (at < 0 || all[index].Candidates.Contains(recipeId))
            {
                return;
            }

            var vote = all[index];
            var ballots = vote.Ballots.Where(b => b.Value != replaced).ToDictionary(StringComparer.Ordinal);
            all[index] = result = vote with { Candidates = [.. vote.Candidates.Select((id, i) => i == at ? recipeId : id)], Ballots = ballots };
        });
        return result;
    }

    /// <summary>
    /// Ends an open vote. <paramref name="settle"/> sees the vote as stored, inside the
    /// household lock, so a ballot cast at the same moment is counted or rejected, never lost;
    /// it decides (and may plan the winner) and says whether the vote ends. Returns the ended
    /// vote, or null when it was already ended, is gone or stays open.
    /// </summary>
    public DishVote? End(string? voteId, Func<DishVote, VoteSettlement> settle, DateTimeOffset now, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(settle);
        DishVote? result = null;
        Change(today, all =>
        {
            var index = all.FindIndex(v => v.Id == voteId && v.IsOpen && v.Day >= today);
            if (index < 0 || settle(all[index]) is not { End: true } settled)
            {
                return;
            }

            all[index] = result = all[index] with { EndedAt = now, Winner = settled.Outcome?.RecipeId, Outcome = settled.Outcome };
        });
        return result;
    }

    /// <summary>
    /// Takes the ballots of everybody who is gone out of every vote, past ones included: a pick must
    /// not outlive its person. Asks who is left instead of who went, because a guest of a past meal
    /// also goes with any other write to the people (<see cref="ProfileStore"/>). Does nothing while the
    /// people cannot be read: that says nothing about who is left, and picks do not come back.
    /// </summary>
    public void Sweep(ProfileStore people)
    {
        ArgumentNullException.ThrowIfNull(people);
        lock (_gate)
        {
            var all = Stored();
            if (people.StoredIds() is not { } left || all.All(v => v.Ballots.Keys.All(left.Contains)))
            {
                return;
            }

            _file.Save([.. all.Select(v => v with { Ballots = v.Ballots.Where(b => left.Contains(b.Key)).ToDictionary(StringComparer.Ordinal) })]);
        }
    }

    /// <summary>
    /// Drops the votes of days the plan no longer keeps (<see cref="MealPlanStore.KeepDays"/>). Every write does
    /// so too; this is for a household that stopped voting.
    /// </summary>
    public void Expire(DateOnly today)
    {
        lock (_gate)
        {
            var kept = Load(today);
            if (kept.Count < Stored().Count)
            {
                _file.Save(kept);
            }
        }
    }

    private void Change(DateOnly today, Action<List<DishVote>> change)
    {
        lock (_gate)
        {
            var all = Load(today);
            change(all);
            _file.Save(all);
        }
    }

    private List<DishVote> Load(DateOnly today) =>
        [.. Stored().Where(v => v.Day >= today.AddDays(-MealPlanStore.KeepDays))];

    private List<DishVote> Stored() =>
        _file.Load(v => !string.IsNullOrWhiteSpace(v.Id) && v.Candidates is { Count: > 0 })
            ?.Select(v => v with { Ballots = v.Ballots ?? new Dictionary<string, string>(), PartyKey = v.PartyKey ?? "" })
            .ToList()
        ?? [];
}
