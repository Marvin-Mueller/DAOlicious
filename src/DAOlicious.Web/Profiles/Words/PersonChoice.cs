using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// A setting of a person as a word: <c>histamine</c>, <c>lactose</c>, <c>fodmap</c>, <c>diet:Vegan</c>,
/// <c>trait:Milk</c>, <c>traces:Milk</c>, <c>own:Erdbeeren</c> (does not tolerate) or <c>taste:Pilze</c>
/// (does not like). Proposals and the confirming form speak in them. There is deliberately none
/// for anything that makes a setting milder (small amounts, cooked, tolerated).
/// </summary>
public static class PersonChoice
{
    /// <summary>Histamine intolerance.</summary>
    public const string Histamine = "histamine";

    /// <summary>Lactose intolerance.</summary>
    public const string Lactose = "lactose";

    /// <summary>All six FODMAP groups.</summary>
    public const string LowFodmap = "fodmap";

    internal const string Trait = "trait:";
    internal const string Traces = "traces:";
    internal const string Own = "own:";
    internal const string Taste = "taste:";
    private const string DietPrefix = "diet:";

    /// <summary>The settings with a fixed name, for the ingest: everything but single foods and traces.</summary>
    public static IReadOnlyList<string> Fixed { get; } =
    [
        Histamine, Lactose, LowFodmap,
        .. TraitText.Diets.Where(d => d != Diet.Omnivore).Select(d => DietPrefix + d),
        .. TraitText.Choices.Select(t => Trait + t),
    ];

    /// <summary>The setting's name in the app, or null for a word that names none.</summary>
    public static string? Name(Texts texts, string key)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(key);
        return (key, TraitOf(key), DietOf(key)) switch
        {
            (Histamine, _, _) => texts["People.Histamine"],
            (Lactose, _, _) => texts["People.Lactose"],
            (LowFodmap, _, _) => texts["People.LowFodmap"],
            (_, { } trait, _) when key.StartsWith(Traces, StringComparison.Ordinal) => texts["People.Words.Traces", texts.TraitName(trait)],
            (_, { } trait, _) => texts.TraitName(trait),
            (_, _, { } diet) => texts.DietName(diet),
            _ when WordOf(key, Own) is { } food => texts["People.Words.Own", string.Join(", ", PersonVocabulary.Names(food))],
            _ when WordOf(key, Taste) is { } food => texts["People.Words.Taste", string.Join(", ", PersonVocabulary.Names(food))],
            _ => null,
        };
    }

    /// <summary>
    /// The settings with the confirmed proposals on top; only ever stricter than before. Null when a
    /// list of single foods would outgrow its limit: leaving one out silently would be worse than asking.
    /// </summary>
    public static (IntoleranceSettings Settings, IReadOnlyList<string> Dislikes)? Apply(
        IntoleranceSettings settings, IReadOnlyList<string>? dislikes, IEnumerable<string> keys)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(keys);
        var chosen = keys.ToList();
        var fodmap = chosen.Contains(LowFodmap);
        var traces = Traits(chosen, Traces);
        // Whoever reacts to traces of a food reacts to the food: the switch that is on counts.
        var avoid = Traits(chosen, Trait) | traces | (fodmap ? Fodmap.Traits : FoodTraits.None);
        var diet = chosen.Select(DietOf).OfType<Diet>().Append(settings.Diet).MaxBy(d => Array.IndexOf(TraitText.Diets, d));
        var tastes = Added(dislikes, chosen, Taste);
        return Added(settings.NotTolerated, chosen, Own) is not { } notTolerated || tastes is null
            ? null
            : (settings with
            {
                HistamineActive = settings.HistamineActive || chosen.Contains(Histamine),
                LactoseActive = settings.LactoseActive || fodmap || chosen.Contains(Lactose),
                Diet = diet,
                Avoid = settings.Avoid | avoid,
                TracesToo = settings.TracesToo | traces,
                NotTolerated = notTolerated.Count == 0 ? null : notTolerated,
            }, tastes);
    }

    /// <summary>The single food a setting is about, or null.</summary>
    public static string? FoodOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return WordOf(key, Own) ?? WordOf(key, Taste);
    }

    /// <summary>
    /// Whether two keys stand for one setting. A single food is saved with all its names, so "Möhren" and
    /// "Karotte" are one, as are "Nuss" and "Nüsse"; what is not tolerated and what is not liked stay two.
    /// </summary>
    internal static bool IsSame(string key, string other) =>
        string.Equals(key, other, StringComparison.OrdinalIgnoreCase)
        || (WordOf(key, Own) is { } own && WordOf(other, Own) is { } otherOwn && PersonVocabulary.IsSameFood(own, otherOwn))
        || (WordOf(key, Taste) is { } taste && WordOf(other, Taste) is { } otherTaste && PersonVocabulary.IsSameFood(taste, otherTaste));

    /// <summary>The proposals that name a setting.</summary>
    public static bool IsKnown(string? key) =>
        key is Histamine or Lactose or LowFodmap
        || (key is not null && (TraitOf(key) is not null || DietOf(key) is not null || WordOf(key, Own) is not null || WordOf(key, Taste) is not null));

    /// <summary>The trait behind <c>trait:</c> or <c>traces:</c>; only the ones a person can tick.</summary>
    internal static FoodTraits? TraitOf(string key) =>
        (WordOf(key, Trait) ?? WordOf(key, Traces)) is { } name && ProfileEndpoints.ParseTraits([name]) is var trait and not FoodTraits.None ? trait : null;

    private static Diet? DietOf(string key) =>
        WordOf(key, DietPrefix) is { } name && ProfileEndpoints.ParseEnum<Diet>(name) is { } diet and not Diet.Omnivore ? diet : null;

    private static string? WordOf(string key, string prefix) =>
        key.StartsWith(prefix, StringComparison.Ordinal) && key.Length > prefix.Length ? key[prefix.Length..] : null;

    private static FoodTraits Traits(IEnumerable<string> keys, string prefix) =>
        keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).Select(TraitOf).OfType<FoodTraits>().Aggregate(FoodTraits.None, (all, t) => all | t);

    private static IReadOnlyList<string>? Added(IReadOnlyList<string>? stored, IEnumerable<string> keys, string prefix)
    {
        var all = (stored ?? []).Concat(keys.Select(k => WordOf(k, prefix)).OfType<string>().SelectMany(PersonVocabulary.Names)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var kept = TasteRule.Clean(all);
        return kept.Count == all.Count ? kept : null;
    }
}
