using DAOlicious.Data;

namespace DAOlicious.Web.Localization;

/// <summary>What a "Today for" party is called.</summary>
public static class PartyText
{
    /// <summary>The saved group's name, "Everyone together" or the people's names.</summary>
    /// <param name="party">The resolved party.</param>
    public static TextRef Label(this PartySelection party)
    {
        ArgumentNullException.ThrowIfNull(party);
        return (party.Group, party.IsEveryone && party.HouseholdSize > 1) switch
        {
            ({ } named, _) => TextRef.Raw(named.Name),
            (null, true) => new TextRef("Audience.Everyone"),
            _ => TextRef.List(party.People.Select(p => p.Name)),
        };
    }
}
