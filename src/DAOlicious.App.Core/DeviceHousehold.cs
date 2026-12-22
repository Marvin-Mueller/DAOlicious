using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>
/// The household as the device knows it from <c>/household</c>: resolves "Today for" keys and
/// rates stored recipes for a party with the server's own code (<see cref="PartySelection"/>,
/// <see cref="RecipeEvaluation"/>, ADR 0072), so a verdict on the device equals the web
/// app's for the same people. No network and no knowledge base: only the stored flags.
/// </summary>
/// <param name="household">The household answer of the app API.</param>
public sealed class DeviceHousehold(AppHouseholdResponse household)
{
    private readonly AppHouseholdResponse _household = household ?? throw new ArgumentNullException(nameof(household));

    /// <summary>The account's own person ("that's me"), or null.</summary>
    public string? OwnPersonId => _household.Me.PersonId;

    /// <summary>Everyone in display order.</summary>
    public IReadOnlyList<PersonProfile> People => _household.People;

    /// <summary>The saved groups.</summary>
    public IReadOnlyList<CookingGroup> Groups => _household.Groups;

    /// <summary>
    /// The party for a "Today for" key; without a valid key the default group, else the own
    /// person, else everyone together (the web app's fallback for a signed-in account).
    /// </summary>
    public PartySelection Party(string? key) =>
        PartySelection.Resolve(key, OwnPersonId, _household.People, _household.Groups);

    /// <summary>The stored recipe rated for the party: verdict, reasons and substitutes for exactly these people.</summary>
    public static RecipeDetail Rate(RecipeDetail stored, PartySelection party)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(party);
        return stored.EvaluatedFor(party.Settings);
    }

    /// <summary>The verdict of a stored recipe for the party of a "Today for" key.</summary>
    public Verdict VerdictFor(RecipeDetail stored, string? key) => Rate(stored, Party(key)).Verdict;
}
