using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// Deleting a person touches several stores: the person's diary goes (health data, ADR 0025) and so do the
/// portions taken out for their taste (docs/features/split-portion.md) and the meals in the history, their answers after cooking, accounts that were this
/// person have no person any more ("that's me" again), and the person itself goes, then their photo
/// and their picks in votes. All of it happens in one step under the household's gate (ADR 0027),
/// so nobody sees a half-deleted person; the person is written last, so a crash in between
/// leaves a person without diary rather than a diary without person.
/// </summary>
public static class PersonRemoval
{
    /// <summary>Deletes the person with everything that belongs to them; false when it does not exist or is the last one.</summary>
    public static bool Delete(
        string? id, string householdId, HouseholdFolder household, ProfileStore people, AccountStore accounts, DiaryStore diary,
        PersonPhotoStore photos, SubstitutePickStore picks, DishVoteStore votes, History.HistoryStore history, CookedStore cooked, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(diary);
        ArgumentNullException.ThrowIfNull(photos);
        ArgumentNullException.ThrowIfNull(picks);
        ArgumentNullException.ThrowIfNull(votes);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(cooked);

        lock (household.Gate)
        {
            if (!people.CanDelete(id))
            {
                return false;
            }

            diary.RemovePerson(id, now);
            picks.RemovePerson(id);
            history.RemovePerson(id, now);
            cooked.RemovePerson(id, now);
            foreach (var account in accounts.OfHousehold(householdId).Where(a => string.Equals(a.ProfileId, id, StringComparison.Ordinal)))
            {
                _ = accounts.SetPerson(account.Id, null);
            }

            accounts.ForgetKept(householdId, id);
            var deleted = people.Delete(id);
            photos.Sweep(people);
            votes.Sweep(people);
            return deleted;
        }
    }
}
