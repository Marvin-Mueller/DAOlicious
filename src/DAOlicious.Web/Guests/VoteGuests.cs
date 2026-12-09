using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Guests;

/// <summary>
/// Guests in the vote on tonight's dish (wish 31c, docs/features/dish-vote.md decision 8): the guests who
/// answered the invitation of the voted meal (docs/features/guests.md) belong to the vote's party, so their
/// settings choose and rate the candidates and their ballots count. The vote keeps the
/// household's own party key; guests are added when it is read, so a guest who withdraws
/// simply drops out and nothing has to be rewritten.
/// </summary>
public sealed class VoteGuests(GuestInviteStore invites, GuestHost host, AudienceResolver audiences)
{
    /// <summary>The guests who answered the invitation of this day and meal, in answer order.</summary>
    public IReadOnlyList<PersonProfile> Of(DateOnly day, MealSlot meal) =>
        invites.For(day, meal) is { } invite ? host.GuestsOf(invite) : [];

    /// <summary>The party of a vote: its own people plus the guests of that meal.</summary>
    public ActiveAudience PartyOf(DishVote vote)
    {
        ArgumentNullException.ThrowIfNull(vote);
        return PartyOf(audiences.Resolve(vote.PartyKey), vote.Day, vote.Meal);
    }

    /// <summary>The household party <paramref name="own"/> plus the guests of that meal (unchanged without guests).</summary>
    public ActiveAudience PartyOf(ActiveAudience own, DateOnly day, MealSlot meal)
    {
        ArgumentNullException.ThrowIfNull(own);
        var guests = Of(day, meal).Select(g => g.Id).ToList();
        return guests.Count == 0 ? own : audiences.Resolve(KeyWithGuests(own, guests));
    }

    /// <summary>Whether a planned dish's party key is the vote's party, with or without the guests of that meal.</summary>
    public bool IsPartyOf(DishVote vote, string? dishKey)
    {
        ArgumentNullException.ThrowIfNull(vote);
        if (string.Equals(dishKey, vote.PartyKey, StringComparison.Ordinal))
        {
            return true;
        }

        var guests = Of(vote.Day, vote.Meal).Select(g => g.Id).ToList();
        return guests.Count > 0 && string.Equals(dishKey, KeyWithGuests(audiences.Resolve(vote.PartyKey), guests), StringComparison.Ordinal);
    }

    /// <summary>Seats the guests of the meal at the dish a vote just planned (it was planned after they answered).</summary>
    public void Seat(DishVote vote)
    {
        ArgumentNullException.ThrowIfNull(vote);
        host.Seat(vote.Day, vote.Meal);
    }

    /// <summary>The party key of a household party with guests: the same rule as for a planned dish (docs/features/guests.md, decision 4).</summary>
    public static string KeyWithGuests(ActiveAudience own, IReadOnlyList<string> guestIds)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(guestIds);
        var note = new GuestParty(own.Key, own.Key);
        return GuestParties.Next(note, own.Key, [.. own.People.Where(p => p.Guest is null).Select(p => p.Id)], guestIds)!;
    }
}
