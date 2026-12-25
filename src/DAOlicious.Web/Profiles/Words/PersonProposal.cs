using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>One setting proposed from what was said about a person; nothing counts before the person confirms it.</summary>
/// <param name="Key">The setting (<see cref="PersonChoice"/>).</param>
/// <param name="Quote">The words it came from; empty when they are not to be found in what was said.</param>
/// <param name="Check">Whether the words may mean something else: the row asks to look at it.</param>
/// <param name="Ticked">Whether the row starts switched on. Off only where the words speak for a food, or name an
/// allergy that merely can go together with one (<see cref="Why"/>).</param>
/// <param name="Why">Why an allergy that is no choice itself leads here (<see cref="Components.UI.TraitLeads"/>).</param>
/// <param name="Statement">The statement around the quote; empty when the ingest found it.</param>
public sealed record PersonProposal(string Key, string Quote, bool Check = false, bool Ticked = true, TextRef? Why = null, string Statement = "");

/// <summary>What the app made of the words about a person.</summary>
/// <param name="Proposals">The proposed settings, each once.</param>
/// <param name="Open">The parts not, or not fully, understood, in the person's own words.</param>
public sealed record PersonReading(IReadOnlyList<PersonProposal> Proposals, IReadOnlyList<string> Open)
{
    /// <summary>
    /// Each setting once. When it was named twice the clearer mention counts, so a doubt about one
    /// of them never switches a setting off.
    /// </summary>
    internal static IReadOnlyList<PersonProposal> Once(IEnumerable<PersonProposal> proposals) =>
        [.. proposals.GroupBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Select(same => same.OrderByDescending(p => p.Ticked).ThenBy(p => p.Check).First())];
}
