using System.Collections.Concurrent;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The swaps of every food that has some. The theories about them ask for the same foods again and again,
/// and xUnit already does so for each theory while it only collects the cases, so each food is rated once.
/// </summary>
internal static class EverySwap
{
    private static readonly ConcurrentDictionary<string, IReadOnlyList<Substitution>> Known = new(StringComparer.Ordinal);

    public static KnowledgeBase Kb { get; } = KnowledgeBase.Create(TestSighi.Load());

    /// <summary>Every food with swaps of its own, in traits.json or in substitutions.json.</summary>
    public static IReadOnlyList<string> Foods { get; } =
        [.. TraitMatcher.LoadEmbedded().Entries.Where(e => e.Alternatives.Count > 0).Select(e => e.Key)
            .Concat(new SubstitutionRepository().Entries.Select(e => e.FromCanonical))
            .Distinct(StringComparer.Ordinal)];

    /// <summary>The swaps of a food in every cooking context, one after the other.</summary>
    public static IReadOnlyList<Substitution> Of(string food) =>
        Known.GetOrAdd(food, static f => [.. Enum.GetValues<CookingContext>().SelectMany(c => Kb.FindAll(f, f, c))]);
}
