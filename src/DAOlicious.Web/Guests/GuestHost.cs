using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Guests;

/// <summary>
/// What happens when guests answer or leave (docs/features/guests.md): the guest is saved as a dated person,
/// joins the party of every dish planned for that meal, and the dish gets its own party back
/// when the last guest is gone. Invitations, people and the plan change in one step under the
/// household's gate (ADR 0027), so nobody sees a guest without the party or the other way round.
/// </summary>
public sealed class GuestHost(GuestInviteStore invites, ProfileStore people, MealPlanStore plan, DishVoteStore votes, AudienceResolver audiences)
{
    /// <summary>Saves a new answer or changes one (same device). Null when the link is closed or full, or the meal is over.</summary>
    /// <param name="invite">The invitation behind the link.</param>
    /// <param name="guestId">The guest's id when they change their answer, else null.</param>
    /// <param name="name">The guest's name.</param>
    /// <param name="settings">What they do not tolerate.</param>
    /// <param name="dislikes">What they do not like.</param>
    /// <param name="keep">They want to be kept for next time.</param>
    /// <param name="editHash">Hash of the edit secret in their cookie.</param>
    public PersonProfile? Answer(
        GuestInvite invite, string? guestId, string name, IntoleranceSettings settings, IReadOnlyList<string> dislikes, bool keep, string editHash)
    {
        ArgumentNullException.ThrowIfNull(invite);
        var today = audiences.Today();
        lock (invites.Gate)
        {
            // A new answer needs an open link; a guest who answered may change theirs until the meal.
            if (Fresh(invite) is not { } current || !current.CanChange(today)
                || (guestId is null && (!current.IsOpen(today) || current.Answers.Count >= Portions.MaxGuests))
                || (guestId is not null && !current.Answers.Contains(guestId)))
            {
                return null;
            }

            var visit = new GuestVisit(current.Id, current.Day, keep, editHash);
            if (people.SaveGuest(guestId, name, settings, dislikes, visit) is not { } guest)
            {
                return null;
            }

            var answers = current.Answers.Contains(guest.Id) ? current.Answers : [.. current.Answers, guest.Id];
            Rejoin(current with { Answers = answers }, today);
            return guest;
        }
    }

    /// <summary>Removes a guest and their place at the table (withdrawn by the guest or removed by the host).</summary>
    public bool Remove(GuestInvite invite, string? guestId)
    {
        ArgumentNullException.ThrowIfNull(invite);
        lock (invites.Gate)
        {
            if (Fresh(invite) is not { } current || guestId is null || !current.Answers.Contains(guestId))
            {
                return false;
            }

            _ = Delete(people, votes, p => p.Id == guestId && p.Guest?.InviteId == current.Id);
            Rejoin(current with { Answers = [.. current.Answers.Where(a => a != guestId)] }, audiences.Today());
            return true;
        }
    }

    /// <summary>Ends the link early; the guests who answered stay until the meal is over.</summary>
    public void End(GuestInvite invite)
    {
        ArgumentNullException.ThrowIfNull(invite);
        lock (invites.Gate)
        {
            if (Fresh(invite) is { } current)
            {
                _ = invites.Update(current with { Ended = true });
            }
        }
    }

    /// <summary>
    /// Plans the suggested menu for the meal: each dish for the host's own people,
    /// then the guests join it like every other dish of the meal. Returns how many were planned,
    /// or null when the invitation is gone or its meal is past (nothing to report then).
    /// </summary>
    /// <param name="invite">The meal's invitation.</param>
    /// <param name="dishes">The suggested recipes (id and title), in course order.</param>
    /// <param name="ownKey">Party key of the household people at the table ("Today for").</param>
    public int? PlanMenu(GuestInvite invite, IReadOnlyList<(string Id, string Title)> dishes, string ownKey)
    {
        ArgumentNullException.ThrowIfNull(invite);
        ArgumentNullException.ThrowIfNull(dishes);
        var today = audiences.Today();
        lock (invites.Gate)
        {
            if (Fresh(invite) is not { } current || current.Day < today)
            {
                return null;
            }

            var planned = dishes.Count(d => plan.Add(current.Day, current.Meal, d.Id, d.Title, ownKey, today));
            Rejoin(current, today);
            return planned;
        }
    }

    /// <summary>
    /// Seats the guests of a meal at a dish planned after they answered (the winner of a vote,
    /// docs/features/dish-vote.md decision 8): the same as when a guest answers, so the dish gets its own party
    /// back once the last guest is gone. Does nothing without an invitation or answers.
    /// </summary>
    public void Seat(DateOnly day, MealSlot meal)
    {
        lock (invites.Gate)
        {
            if (invites.For(day, meal) is { Answers.Count: > 0 } current)
            {
                Rejoin(current, audiences.Today());
            }
        }
    }

    /// <summary>
    /// Plans a dish by hand (week plan, recipe page, freezer, app): like <see cref="MealPlanStore.Add"/>,
    /// and when guests already answered for that meal they join the dish, so its verdict covers them
    /// (docs/features/guests.md decision 4). Planning a dish again is the latest choice: its party is
    /// the one just chosen, plus the guests. Returns false when the day is full or input is missing.
    /// </summary>
    /// <param name="recipeTitle">The recipe's title.</param>
    /// <param name="audienceKey">The party ("Today for" key) chosen for it.</param>
    /// <param name="today">Today, for the plan's window.</param>
    /// <param name="fromFreezer">Eaten from frozen portions.</param>
    public bool Plan(DateOnly day, MealSlot meal, string recipeId, string recipeTitle, string audienceKey, DateOnly today, bool fromFreezer = false)
    {
        lock (invites.Gate)
        {
            if (!plan.Add(day, meal, recipeId, recipeTitle, audienceKey, today, fromFreezer))
            {
                return false;
            }

            SeatAt(day, meal, recipeId, today);
            return true;
        }
    }

    /// <summary>
    /// Moves a dish to another day and meal (<see cref="MealPlanStore.Move"/>). It leaves the guests
    /// of its old meal behind (its own party back, unless the host changed it by hand) and takes
    /// along the guests of the new one.
    /// </summary>
    public PlanMove Move(string? id, DateOnly day, MealSlot meal, DateOnly today)
    {
        lock (invites.Gate)
        {
            var move = plan.Move(id, day, meal, today);
            if (move is not { Result: PlanMoveResult.Moved, Before: { } before } || (before.Day == day && before.Meal == meal))
            {
                return move;
            }

            if (invites.For(before.Day, before.Meal) is { } left && left.Parties.TryGetValue(before.Id, out var note))
            {
                if (Dish(day, meal, before.RecipeId) is { } moved && string.Equals(moved.AudienceKey, note.Written, StringComparison.Ordinal))
                {
                    plan.SetParties(new Dictionary<string, string>(StringComparer.Ordinal) { [moved.Id] = note.Before }, today);
                }

                Rejoin(left, today);
            }

            SeatAt(day, meal, before.RecipeId, today);
            return move;
        }
    }

    /// <summary>
    /// Deletes guests whose meal is over (not the kept ones the host still decides on) and
    /// the invitations of past days. Runs at start-up and when the week plan is shown.
    /// </summary>
    public static void Sweep(GuestInviteStore invites, ProfileStore people, DishVoteStore votes, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(invites);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(votes);
        lock (invites.Gate)
        {
            _ = Delete(people, votes, p => p.IsPastGuest(today));
            _ = invites.RemoveWhere(i => i.Day < today);
        }
    }

    /// <summary>
    /// The host's choice on a guest of a past meal who asked to stay (settings, "Gäste"):
    /// <paramref name="keep"/> turns them into a household person, otherwise they are deleted.
    /// Never touches a household person. Returns false when nothing changed.
    /// </summary>
    public static bool Decide(HouseholdFolder household, ProfileStore people, DishVoteStore votes, string? guestId, bool keep)
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(votes);
        lock (household.Gate)
        {
            return keep
                ? people.KeepGuest(guestId)
                : Delete(people, votes, p => p.Id == guestId && p.Guest is not null) > 0;
        }
    }

    /// <summary>Deletes guests together with what they picked in votes; returns how many went. Under the household's gate.</summary>
    private static int Delete(ProfileStore people, DishVoteStore votes, Func<PersonProfile, bool> which)
    {
        var gone = people.RemoveWhere(which);
        votes.RemovePeople([.. gone.Select(p => p.Id)]);
        return gone.Count;
    }

    /// <summary>The guests of an invitation who still exist, in answer order.</summary>
    public IReadOnlyList<PersonProfile> GuestsOf(GuestInvite invite)
    {
        ArgumentNullException.ThrowIfNull(invite);
        var all = people.GetAll();
        return [.. invite.Answers.Select(id => all.FirstOrDefault(p => p.Id == id && p.Guest?.InviteId == invite.Id)).OfType<PersonProfile>()];
    }

    /// <summary>Seats the guests of a meal at one dish just planned there, as a new choice of the host.</summary>
    private void SeatAt(DateOnly day, MealSlot meal, string recipeId, DateOnly today)
    {
        if (invites.For(day, meal) is not { Answers.Count: > 0 } current || Dish(day, meal, recipeId) is not { } dish)
        {
            return;
        }

        // Forget what the app last wrote for this dish: the host just chose its party.
        var parties = current.Parties.Where(p => p.Key != dish.Id).ToDictionary(StringComparer.Ordinal);
        Rejoin(current with { Parties = parties }, today);
    }

    private PlannedMeal? Dish(DateOnly day, MealSlot meal, string recipeId) =>
        plan.GetAll().FirstOrDefault(m => m.Day == day && m.Meal == meal && m.RecipeId == recipeId);

    private GuestInvite? Fresh(GuestInvite invite) => invites.GetAll().FirstOrDefault(i => i.Id == invite.Id);

    /// <summary>Writes the guests into the party of every dish of that meal and stores the invitation.</summary>
    private void Rejoin(GuestInvite invite, DateOnly today)
    {
        var guests = GuestsOf(invite).Select(p => p.Id).ToList();
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        var parties = new Dictionary<string, GuestParty>(StringComparer.Ordinal);
        foreach (var dish in plan.GetAll().Where(m => m.Day == invite.Day && m.Meal == invite.Meal))
        {
            var note = invite.Parties.TryGetValue(dish.Id, out var known) ? known : new GuestParty(dish.AudienceKey, dish.AudienceKey);
            var own = audiences.Resolve(note.Before).People.Where(p => p.Guest is null).Select(p => p.Id).ToList();
            if (GuestParties.Next(note, dish.AudienceKey, own, guests) is not { } next)
            {
                continue; // the host changed this dish's party by hand: it stays as it is
            }

            if (next != dish.AudienceKey)
            {
                keys[dish.Id] = next;
            }

            if (guests.Count > 0)
            {
                parties[dish.Id] = note with { Written = next };
            }
        }

        plan.SetParties(keys, today);
        _ = invites.Update(invite with { Answers = guests, Parties = parties });
    }
}

/// <summary>The party of a dish with guests (docs/features/guests.md, decision 4); pure.</summary>
public static class GuestParties
{
    /// <summary>
    /// The new party key of a dish: its own people plus the guests, or its party from before
    /// once no guest is left. Null when the host changed the party by hand since the app last
    /// wrote it (then the dish is left alone).
    /// </summary>
    /// <param name="note">The dish's party before the guests and the key last written.</param>
    /// <param name="current">The dish's party key now.</param>
    /// <param name="own">The household people of the party before the guests.</param>
    /// <param name="guests">The guests of the meal, in answer order.</param>
    public static string? Next(GuestParty note, string current, IReadOnlyList<string> own, IReadOnlyList<string> guests)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(guests);
        if (!string.Equals(current ?? "", note.Written ?? "", StringComparison.Ordinal))
        {
            return null;
        }

        var joined = string.Join(',', own.Concat(guests).Distinct(StringComparer.Ordinal));
        return guests.Count == 0 ? note.Before : joined;
    }
}
