using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>One person's "Tolerated it?" answer as the recipe list shows it.</summary>
/// <param name="Person">Person of the chosen party.</param>
/// <param name="Tolerated">true = tolerated it, false = did not.</param>
public sealed record TriedMark(PersonProfile Person, bool Tolerated);

/// <summary>
/// "Tolerated it?" answers on the recipe list: a marker per person of the chosen party and the
/// filter "tolerated by everyone". Only reads the household's answers from
/// <see cref="RecipeExtras.Tried"/>; never part of the traffic light (ADR 0012).
/// </summary>
public static class RecipeTriedList
{
    /// <summary>Answers of the party's people for one recipe, in the party's order; people without an answer, or only with an early "all good", are left out.</summary>
    public static IReadOnlyList<TriedMark> Marks(RecipeExtras? extras, IReadOnlyList<PersonProfile>? people) =>
        extras?.Tried is not { Count: > 0 } tried || people is not { Count: > 0 }
            ? []
            : [.. people
                .Select(p => tried.FirstOrDefault(t => string.Equals(t.PersonId, p.Id, StringComparison.Ordinal)) is { Early: false } entry
                    ? new TriedMark(p, entry.Tolerated)
                    : null)
                .OfType<TriedMark>()];

    /// <summary>
    /// true when every person of the party answered "Yes" for this recipe. Someone who has
    /// not answered yet does not count as tolerated: the filter lists what is proven for
    /// everyone at the table.
    /// </summary>
    public static bool ByEveryone(RecipeExtras? extras, IReadOnlyList<PersonProfile>? people) =>
        people is { Count: > 0 } && Marks(extras, people) is var marks
        && marks.Count == people.Count && marks.All(m => m.Tolerated);

    /// <summary>
    /// true when one of the given recipes has an answer of someone in the party, so the filter
    /// is worth offering. Pass the evaluated list: answers on deleted recipes do not count.
    /// </summary>
    public static bool AnyAnswer(
        IEnumerable<RecipeListItem> recipes,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PersonProfile>? people) =>
        recipes is not null && extras is not null
        && recipes.Any(r => Marks(extras.GetValueOrDefault(r.Id), people).Count > 0);
}
