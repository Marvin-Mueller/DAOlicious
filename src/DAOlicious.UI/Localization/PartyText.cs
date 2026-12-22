using DAOlicious.Data;

namespace DAOlicious.Web.Localization;

/// <summary>What a party is called: its group, "Everyone together" or the names.</summary>
public static class PartyText
{
    /// <summary>The party's name, rendered in the reader's language.</summary>
    /// <param name="party">The resolved selection.</param>
    public static TextRef Label(PartySelection party)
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
