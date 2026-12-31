using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// One setting proposed from what was said about a person; nothing counts before the person confirms it.
/// Every proposal starts switched on: only a person can say that a food is tolerated.
/// </summary>
/// <param name="Key">The setting (<see cref="PersonChoice"/>).</param>
/// <param name="Quote">The words it came from; empty when they are not to be found in what was said.</param>
/// <param name="Check">Whether the words may mean something else: the row asks to look at it.</param>
/// <param name="Why">Why an allergy that is no choice itself leads here (<see cref="Components.UI.TraitLeads"/>).</param>
/// <param name="Statement">The statement around the quote; empty when the ingest found it.</param>
public sealed record PersonProposal(string Key, string Quote, bool Check = false, TextRef? Why = null, string Statement = "");

/// <summary>What the app made of the words about a person.</summary>
/// <param name="Proposals">The proposed settings, each once.</param>
/// <param name="Open">The parts not, or not fully, understood, in the person's own words.</param>
/// <param name="TracesLeft">Those of the open parts that name traces the app has no setting for.</param>
public sealed record PersonReading(IReadOnlyList<PersonProposal> Proposals, IReadOnlyList<string> Open, IReadOnlyList<string> TracesLeft)
{
    /// <summary>A reading with each setting and each open part once.</summary>
    internal static PersonReading Of(IEnumerable<PersonProposal> proposals, IEnumerable<string> open, IEnumerable<string> tracesLeft)
    {
        string[] traces = [.. tracesLeft.Where(t => t.Length > 0).DistinctBy(PersonVocabulary.Key)];
        return new(Once(proposals), [.. open.Concat(traces).Where(o => o.Length > 0).DistinctBy(PersonVocabulary.Key)], traces);
    }

    /// <summary>
    /// Each setting once; when it was named twice the clearer mention counts.
    /// </summary>
    internal static IReadOnlyList<PersonProposal> Once(IEnumerable<PersonProposal> proposals)
    {
        List<PersonProposal> once = [];
        foreach (var proposal in proposals)
        {
            var at = once.FindIndex(p => PersonChoice.IsSame(p.Key, proposal.Key));
            if (at < 0)
            {
                once.Add(proposal);
            }
            else if (once[at].Check && !proposal.Check)
            {
                once[at] = proposal;
            }
        }

        return once;
    }
}
