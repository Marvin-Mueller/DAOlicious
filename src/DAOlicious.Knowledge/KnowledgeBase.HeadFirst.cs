using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Quark mit Walnüssen" is bought as a quark: what stands behind "mit" only comes along. A swap for
/// the food in front is therefore the better answer when both would solve the problem.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The foods behind the "mit" of a line, and the food in front of it with what the line says of it
    /// ("Quark (laktosefrei) mit Butter").
    /// </summary>
    private sealed record HeadAndCompany(string Head, string HeadText, IReadOnlyList<string> Company);

    /// <summary>
    /// The parser moves a note out of the name ("Blätterteig (mit Butter)" is a "blätterteig"), so the
    /// raw line may name company the canonical name does not. Null for a line without company.
    /// </summary>
    private static HeadAndCompany? SplitAtMit(string canonicalName, string? rawText)
    {
        var name = Mit().Split(canonicalName, 2);
        var written = Mit().Split(rawText ?? string.Empty, 2);
        var company = name.Skip(1).Concat(written.Skip(1))
            .Select(c => c.Trim())
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var head = name[0].Trim();
        return head.Length == 0 || company.Count == 0
            ? null
            : new HeadAndCompany(head, written.Length > 1 ? written[0].Trim() : head, company);
    }

    // The filling verb belongs to the "mit", as in SideBySide.
    [GeneratedRegex(@"[\s,(]+(?:(?:gefüllt|belegt|umwickelt|gespickt)(?:e[mnrs]?)?\s+)?mit\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Mit();

    /// <summary>What a food brings, a swap solves or both share: histamine, lactose and traits.</summary>
    private readonly record struct Problems(bool Histamine, bool Lactose, FoodTraits Traits)
    {
        public bool Any => Histamine || Lactose || Traits != FoodTraits.None;

        public static Problems SolvedBy(IEnumerable<Substitution> swaps) =>
            swaps.Select(s => s.Fixes).OfType<SubstitutionFixes>().Aggregate(default(Problems), (all, f) =>
                new(all.Histamine || f.Histamine, all.Lactose || f.Lactose, all.Traits | f.Traits));

        public Problems And(Problems other) => new(Histamine && other.Histamine, Lactose && other.Lactose, Traits & other.Traits);

        public Problems Without(Problems other) => new(Histamine && !other.Histamine, Lactose && !other.Lactose, Traits & ~other.Traits);
    }

    /// <summary>
    /// The swaps that belong only to the company and solve what the head's own swaps solve just as well. One for a
    /// problem that the head has less of keeps its place, or the line would count as solved while the problem stays
    /// in the dish: butter has less lactose than the yoghurt in "Butter mit Joghurt". Two swaps of the company for
    /// one problem never change places with each other.
    /// </summary>
    /// <param name="ordered">All candidates of the line, best first.</param>
    /// <param name="canonicalName">The name of the line.</param>
    /// <param name="rawText">The original line.</param>
    /// <param name="context">How the line is cooked.</param>
    private HashSet<Substitution> BehindHead(
        List<Substitution> ordered, string canonicalName, string? rawText, CookingContext context)
    {
        if (SplitAtMit(canonicalName, rawText) is not { } line
            || SingleProfile(line.Head, line.HeadText)?.ToLoad() is not { } head)
        {
            return [];
        }

        var names = line.Company.SelectMany(c => OwnSwaps(c, context)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        names.ExceptWith(OwnSwaps(line.Head, context));
        var ofCompany = ordered.FindAll(s => names.Contains(s.ToDisplay));
        var others = ordered.FindAll(s => !names.Contains(s.ToDisplay));

        var (brought, matched) = Compare([.. line.Company.Select(c => SingleProfile(c, c)?.ToLoad()).OfType<IngredientLoad>()], head);
        var answered = matched.And(Problems.SolvedBy(others.Where(s => !s.LabelCheck)));
        var wronglyClaimed = brought.And(Problems.SolvedBy(others)).Without(answered);
        var solved = ofCompany.ConvertAll(s => Problems.SolvedBy([s]).And(brought));

        var stays = new bool[ofCompany.Count];
        for (var i = ofCompany.Count - 1; i >= 0; i--)
        {
            stays[i] = solved[i].And(wronglyClaimed).Any
                || Enumerable.Range(i + 1, ofCompany.Count - i - 1).Any(later => stays[later] && solved[later].And(solved[i]).Any);
        }

        var behind = new List<int>();
        for (var i = 0; i < ofCompany.Count; i++)
        {
            if (!stays[i] && (solved[i].And(answered).Any || behind.Exists(earlier => solved[earlier].And(solved[i]).Any)))
            {
                behind.Add(i);
            }
        }

        return [.. behind.Select(i => ofCompany[i])];
    }

    /// <summary>What the company brings, and what of it the head brings at least as strongly.</summary>
    private static (Problems Brought, Problems Matched) Compare(List<IngredientLoad> company, IngredientLoad head)
    {
        var histamine = company.FindAll(c => c.Histamine != ToleranceClass.WellTolerated || c.FreshnessDependent);
        var certain = company.Aggregate(FoodTraits.None, (all, c) => all | c.Contains);
        var possible = company.Aggregate(FoodTraits.None, (all, c) => all | c.MayContain) & ~certain;
        var brought = new Problems(histamine.Count > 0, company.Exists(c => c.Lactose != LactoseLoad.None), certain | possible);
        return (brought, brought.And(new(
            histamine.TrueForAll(c => head.Histamine <= c.Histamine && (head.FreshnessDependent || !c.FreshnessDependent)),
            company.TrueForAll(c => head.Lactose >= c.Lactose),
            (certain & head.Contains) | (possible & (head.Contains | head.MayContain)))));
    }

    private IEnumerable<string> OwnSwaps(string food, CookingContext context) =>
        Curated(food, context).Select(s => s.ToDisplay)
            .Concat(traits.Match(food).HeadEntries.SelectMany(e => e.Alternatives).Select(a => a.ToDisplay));
}
