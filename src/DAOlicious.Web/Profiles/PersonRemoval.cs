using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// Deleting a person touches six stores: the person's diary goes (health data, ADR 0025) and so do the
<<<<<<< HEAD
/// portions taken out for their taste (docs/features/split-portion.md) and the meals in the history, accounts that were this
/// person have no person any more ("that's me" again), and the person itself goes, then their photo. All of it happens in one step under the household's gate (ADR 0027),
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
/// Deleting a person touches five stores: the person's diary goes (health data, ADR 0025) and so do the
/// portions taken out for their taste (docs/features/split-portion.md), accounts that were this
/// person have no person any more ("that's me" again), and the person itself goes, then their photo. All of it happens in one step under the household's gate (ADR 0027),
=======
/// portions taken out for their taste (docs/features/split-portion.md), accounts that were this
/// person have no person any more ("that's me" again), and the person itself goes, then their photo
/// and their picks in votes. All of it happens in one step under the household's gate (ADR 0027),
>>>>>>> origin/master
/// so nobody sees a half-deleted person; the person is written last, so a crash in between
/// leaves a person without diary rather than a diary without person.
/// </summary>
public static class PersonRemoval
{
    /// <summary>Deletes the person with everything that belongs to them; false when it does not exist or is the last one.</summary>
    public static bool Delete(
        string? id, string householdId, HouseholdFolder household, ProfileStore people, AccountStore accounts, DiaryStore diary,
<<<<<<< HEAD
        PersonPhotoStore photos, SubstitutePickStore picks, History.HistoryStore history, DateTimeOffset now)
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
        PersonPhotoStore photos, SubstitutePickStore picks, DateTimeOffset now)
=======
        PersonPhotoStore photos, SubstitutePickStore picks, DishVoteStore votes, DateTimeOffset now)
>>>>>>> origin/master
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(diary);
        ArgumentNullException.ThrowIfNull(photos);
        ArgumentNullException.ThrowIfNull(picks);
<<<<<<< HEAD
        ArgumentNullException.ThrowIfNull(history);
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
=======
        ArgumentNullException.ThrowIfNull(votes);
>>>>>>> origin/master

        lock (household.Gate)
        {
            if (!people.CanDelete(id))
            {
                return false;
            }

            diary.RemovePerson(id, now);
            picks.RemovePerson(id);
            history.RemovePerson(id, now);
            foreach (var account in accounts.OfHousehold(householdId).Where(a => string.Equals(a.ProfileId, id, StringComparison.Ordinal)))
            {
                accounts.SetPerson(account.Id, null);
            }

            var deleted = people.Delete(id);
            photos.Sweep(people);
            votes.Sweep(people);
            return deleted;
        }
    }
}
