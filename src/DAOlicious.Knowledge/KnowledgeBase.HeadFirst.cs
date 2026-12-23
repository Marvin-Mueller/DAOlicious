using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Quark mit Walnüssen" is bought as a quark: what stands behind "mit" only comes along. A swap for
/// the food in front is therefore the better answer when both would solve the problem.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>The foods behind the "mit" of a line, and the food in front of it. Null for a line without one.</summary>
    private sealed record HeadAndCompany(string Head, IReadOnlyList<string> Company);

    /// <summary>
    /// The parser moves a note out of the name ("Blätterteig (mit Butter)" is a "blätterteig"), so the
    /// raw line may name company the canonical name does not.
    /// </summary>
    private static HeadAndCompany? SplitAtMit(string canonicalName, string? rawText)
    {
        var name = Mit().Split(canonicalName, 2);
        var company = name.Skip(1).Concat(Mit().Split(rawText ?? string.Empty, 2).Skip(1))
            .Select(c => c.Trim())
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var head = name[0].Trim();
        return head.Length == 0 || company.Count == 0 ? null : new HeadAndCompany(head, company);
    }

    // The filling verb belongs to the "mit", as in SideBySide.
    [GeneratedRegex(@"[\s,(]+(?:(?:gefüllt|belegt|umwickelt|gespickt)(?:e[mnrs]?)?\s+)?mit\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Mit();

    /// <summary>
    /// The swaps that belong only to the company and solve something the head brings too, so that one for the
    /// head is the better answer. A swap for what only the company brings competes with none of the head's:
    /// vegetarian cheese in "Sahne mit Käse" keeps its place before "check the label".
    /// </summary>
    private HashSet<Substitution> BehindHead(
        IReadOnlyList<Substitution> candidates, string canonicalName, string? rawText, CookingContext context)
    {
        if (SplitAtMit(canonicalName, rawText) is not { } line)
        {
            return [];
        }

        var ofCompany = line.Company.SelectMany(c => OwnSwaps(c, context)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ofCompany.ExceptWith(OwnSwaps(line.Head, context));
        var head = traits.Match(line.Head);
        return [.. candidates.Where(s => ofCompany.Contains(s.ToDisplay)
            && (s.Fixes is not { Histamine: false, Lactose: false } fixes || (fixes.Traits & (head.Contains | head.MayContain)) != FoodTraits.None))];
    }

    private IEnumerable<string> OwnSwaps(string food, CookingContext context) =>
        Curated(food, context).Select(s => s.ToDisplay)
            .Concat(traits.Match(food).HeadEntries.SelectMany(e => e.Alternatives).Select(a => a.ToDisplay));
}
