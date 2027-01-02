using DAOlicious.Data;

namespace DAOlicious.App.Core;

/// <summary>"Today for" on this device: the choice, and the recipes rated for it (ADR 0006).</summary>
public sealed partial class DeviceData
{
    private readonly TimeProvider _time;

    /// <summary>Stored choice; it counts until <paramref name="Until"/>, then the default group applies again.</summary>
    private sealed record TodayChoice(string Key, int Guests, DateTimeOffset Until);

    /// <summary>Who is cooked for today; null before the first sync.</summary>
    public DeviceParty? Today()
    {
        if (Household is not { } household)
        {
            return null;
        }

        var choice = StoredChoice();
        if (choice.Key.Length > 0)
        {
            return new DeviceParty(household, household.Party(choice.Key), choice.Guests, []);
        }

        var start = StartOf(household, KitchenDay);
        return new DeviceParty(household, start.Party, choice.Guests, start.Joined);
    }

    /// <summary>Who eats on a day somebody plans: a choice made by hand, otherwise the day's own start. Null before the first sync.</summary>
    /// <param name="day">The day.</param>
    public PartySelection? PartyFor(DateOnly day) => Household is { } household ? PartyFor(household, day) : null;

    private PartySelection PartyFor(DeviceHousehold household, DateOnly day) =>
        StoredChoice().Key is { Length: > 0 } key ? household.Party(key) : StartOf(household, day).Party;

    private DateOnly KitchenDay => DateOnly.FromDateTime(_time.GetLocalNow().DateTime.AddHours(-PartySelection.ResetHour));

    /// <summary>A day's start by the plan with its past days; whom a dish was cooked for stays on the server.</summary>
    private PartyStart StartOf(DeviceHousehold household, DateOnly day) => PartyStart.For(
        day, KitchenDay, household.OwnPersonId, household.People, household.Groups, WeekPlan()?.Meals ?? [], []);

    private TodayChoice StoredChoice() =>
        _store.Read<TodayChoice>(DeviceStore.Today) is { } stored && stored.Until > _time.GetUtcNow()
            ? stored
            : new TodayChoice("", 0, default);

    /// <summary>
    /// One tap in the "Today for" sheet, named like the web form's fields: <c>person</c> toggles,
    /// <c>group</c> and <c>all</c> replace the choice, <c>guests</c> steps the number of guests.
    /// The choice stays on this device, as the web keeps it in the browser.
    /// </summary>
    /// <param name="field">Which field.</param>
    /// <param name="value">Its value: an id, "plus" or "minus".</param>
    public void Choose(string field, string value)
    {
        if (Today() is not { } today)
        {
            return;
        }

        var party = today.Party;
        var key = field switch
        {
            "person" => PartySelection.Toggle(party.Key, party.People, value, today.Household.People),
            "group" => today.Household.Party(value).Key,
            "all" => PartySelection.AllKey,
            _ => StoredChoice().Key, // a guest more says nothing about the people: they still follow the plan
        };
        var guests = field == "guests" ? PartySelection.NextGuests(today.Guests, value) : today.Guests;
        _store.Write(DeviceStore.Today, new TodayChoice(key, guests, PartySelection.NextReset(_time.GetUtcNow(), _time.LocalTimeZone)));
    }

    /// <summary>
    /// The recipe list for the chosen party, rated on the device, with the pictures that can be
    /// shown (<see cref="DevicePhotos.Shown"/>).
    /// </summary>
    /// <param name="party">Who it is for.</param>
    public IReadOnlyList<RecipeListItem> RecipesFor(PartySelection party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var settings = party.Settings;
        return [.. Recipes().Select(r => r.Recipe.ListItem(r.AddedAt, settings) with { ImagePath = Photos.Shown(PhotoOf(r)) })];
    }
}

/// <summary>Who is cooked for today on this device.</summary>
/// <param name="Household">The household the party belongs to.</param>
/// <param name="Party">The chosen people.</param>
/// <param name="Guests">Guests who only count for the amounts.</param>
/// <param name="Joined">Who came along by the plan or the habit, not by a tap.</param>
public sealed record DeviceParty(DeviceHousehold Household, PartySelection Party, int Guests, IReadOnlyList<PartyJoin> Joined);
