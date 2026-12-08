using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Web.Import;

/// <summary>
/// What the ingest gets to draft a recipe from leftovers (wish 28c, docs/features/leftovers.md): the typed words,
/// the party's restrictions as keys and the portions. Never names, profile ids or other personal
/// data: the keys only say which axes, traits and diets are avoided at the table.
/// </summary>
/// <param name="Words">The ingredients the person still has, as typed under "Ich habe noch".</param>
/// <param name="Avoid">Restriction keys: <c>histamine</c>, <c>lactose</c>, <c>lactose-strict</c>, <c>diet:&lt;Diet&gt;</c>, <c>trait:&lt;FoodTraits&gt;</c>.</param>
/// <param name="Servings">Portions the recipe is for ("Today for" plus guests).</param>
public sealed record LeftoverDraftRequest(IReadOnlyList<string> Words, IReadOnlyList<string> Avoid, int Servings)
{
    /// <summary>At most this many portions are asked for.</summary>
    public const int MaxServings = 12;

    /// <summary>The request for these words and this party. Pure.</summary>
    public static LeftoverDraftRequest For(IReadOnlyList<string> words, IReadOnlyList<IntoleranceSettings> party, int headcount)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(party);
        List<string> avoid = [];
        if (party.Any(p => p.HistamineActive))
        {
            avoid.Add("histamine");
        }

        if (party.Any(p => p.LactoseActive))
        {
            avoid.Add(party.Any(p => p.LactoseActive && p.AvoidLowLactose) ? "lactose-strict" : "lactose");
        }

        avoid.AddRange(party.Select(p => p.Diet).Where(d => d != Diet.Omnivore).Distinct().Order().Select(d => $"diet:{d}"));
        var traits = party.Aggregate(FoodTraits.None, (all, p) => all | p.EffectiveAvoid);
        avoid.AddRange(Enum.GetValues<FoodTraits>()
            .Where(t => long.IsPow2((long)t) && traits.HasFlag(t))
            .Select(t => $"trait:{t}"));
        return new(words, avoid, Math.Clamp(headcount, 1, MaxServings));
    }

    /// <summary>The <c>generate.json</c> the ingest reads (<c>generate_draft.py</c>).</summary>
    public string ToJson() =>
        JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["words"] = Words,
            ["avoid"] = Avoid,
            ["servings"] = Servings,
        });
}
