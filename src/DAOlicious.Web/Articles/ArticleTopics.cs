using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Articles;

/// <summary>
/// Which articles explain one "why" row (docs/features/knowledge-articles.md, point 2): fixed keys from the axes of the
/// stored flag, in the order <see cref="FlagText.Reason"/> says them. Only enum values and
/// a few named keys, never ingredient names: no knowledge base lookup at runtime (ADR 0001).
/// Pure.
/// </summary>
public static partial class ArticleTopics
{
    /// <summary>Listed as histamine-rich without a known mechanism ("laut Liste zu meiden").</summary>
    public const string Histamine = "histamine";

    /// <summary>Histamine depends on freshness and storage (<c>FreshnessDependent</c>).</summary>
    public const string Fresh = "fresh";

    /// <summary>Lactose load of a line.</summary>
    public const string Lactose = "lactose";

    /// <summary>A line lifted because it brings only a little per serving (ADR 0028, docs/features/personal-thresholds.md).</summary>
    public const string SmallAmounts = "small-amounts";

    /// <summary>Own experience of a person (not tolerated, or tolerated by them).</summary>
    public const string Personal = "personal";

    /// <summary>A load-bearing line without a substitute: why the recipe "doesn't suit".</summary>
    public const string Defining = "role:Defining";

    /// <summary>How the traffic light works ("So bewerten wir").</summary>
    public const string Rating = "rating";

    /// <summary>Prefix of a technique how-to's topic: <c>technique:&lt;id&gt;</c> (docs/features/techniques.md).</summary>
    public const string TechniquePrefix = "technique:";

    private const string MechanismPrefix = "mechanism:";
    private const string TraitPrefix = "trait:";

    private static readonly HashSet<string> Named = [Histamine, Fresh, Lactose, SmallAmounts, Personal, Defining, Rating];

    /// <summary>True for a key an article may claim: a named key, a mechanism or a single trait.</summary>
    public static bool IsKnown(string topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        return Named.Contains(topic)
            || (topic.StartsWith(TechniquePrefix, StringComparison.Ordinal) && TechniqueId().IsMatch(topic[TechniquePrefix.Length..]))
            || (topic.StartsWith(MechanismPrefix, StringComparison.Ordinal)
                && Enum.TryParse<HistamineMechanisms>(topic[MechanismPrefix.Length..], out var m)
                && long.IsPow2((long)m) && Enum.IsDefined(m))
            || (topic.StartsWith(TraitPrefix, StringComparison.Ordinal)
                && Enum.TryParse<FoodTraits>(topic[TraitPrefix.Length..], out var t)
                && long.IsPow2((long)t) && Enum.IsDefined(t));
    }

    /// <summary>The topic of a stored technique id (<c>StepTechnique.Id</c>).</summary>
    public static string Technique(string id) => TechniquePrefix + id;

    [System.Text.RegularExpressions.GeneratedRegex("^[a-z][a-z-]*$")]
    private static partial System.Text.RegularExpressions.Regex TechniqueId();

    /// <summary>Topics of one problematic line for this audience, in the order of its reason.</summary>
    public static IReadOnlyList<string> For(FlaggedIngredientDto flag, Concerns concerns)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(concerns);
        var topics = new List<string>();
        if (concerns.Histamine)
        {
            var known = flag.Mechanisms.Where(m => Enum.TryParse<HistamineMechanisms>(m, out _)).ToList();
            topics.AddRange(known.Count > 0 ? known.Select(m => MechanismPrefix + m) : [Histamine]);
            if (flag.FreshnessDependent)
            {
                topics.Add(Fresh);
            }
        }

        if (concerns.Lactose)
        {
            topics.Add(Lactose);
        }

        topics.AddRange(Enum.GetValues<FoodTraits>()
            .Where(f => long.IsPow2((long)f) && (concerns.Traits | concerns.UncertainTraits).HasFlag(f))
            .Select(f => TraitPrefix + f));

        if (concerns.Personal)
        {
            topics.Add(Personal);
        }

        if (FlagText.Blocks(flag))
        {
            topics.Add(Defining);
        }

        return topics;
    }

    /// <summary>
    /// Topics of the whole verdict panel in the order of its rows: the problematic lines
    /// (<paramref name="flags"/>), lines tolerated by own experience, then lines lifted as
    /// small amounts, then lines lifted because they are cooked (<paramref name="cooked"/>,
    /// ADR 0071: the pollen article explains "cooked is fine").
    /// </summary>
    public static IReadOnlyList<string> ForPanel(
        IEnumerable<FlaggedIngredientDto> flags,
        IEnumerable<FlaggedIngredientDto> tolerated,
        IEnumerable<FlaggedIngredientDto> small,
        IReadOnlyList<IntoleranceSettings> audience,
        IEnumerable<FlaggedIngredientDto>? cooked = null)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(tolerated);
        ArgumentNullException.ThrowIfNull(small);
        return [.. flags.SelectMany(f => For(f, RecipeEvaluation.ConcernsFor(f, audience)))
            .Concat(tolerated.Any() ? [Personal] : [])
            .Concat(small.Any() ? [SmallAmounts] : [])
            .Concat(cooked?.Any() == true ? [TraitPrefix + nameof(FoodTraits.PollenFoods)] : [])
            .Distinct()];
    }

    /// <summary>
    /// Topics of the ingredient check ("Check an ingredient"), one answer per person in their
    /// order: the reasons of a problematic answer, own experience for one lifted by it.
    /// </summary>
    public static IReadOnlyList<string> ForAdvice(IEnumerable<IngredientAdvice> answers)
    {
        ArgumentNullException.ThrowIfNull(answers);
        return [.. answers.SelectMany(a => a switch
            {
                { Concerns: { } concerns } => For(a.Flag, concerns),
                { OwnExperience: true } => [Personal],
                _ => [],
            })
            .Distinct()];
    }

    /// <summary>
    /// Topics of what these people avoid, as set in their settings (person page, kitchen card):
    /// histamine, lactose, every single trait they ticked (not the traits a diet implies: a
    /// vegan is not pointed to the allergen article), own experience and small amounts. Pure.
    /// </summary>
    public static IReadOnlyList<string> ForSettings(IEnumerable<IntoleranceSettings> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        var list = people.ToList();
        var avoid = list.Aggregate(FoodTraits.None, (all, s) => all | s.Avoid);
        return [.. (list.Any(s => s.HistamineActive) ? [Histamine] : Array.Empty<string>())
            .Concat(list.Any(s => s.LactoseActive) ? [Lactose] : [])
            .Concat(Enum.GetValues<FoodTraits>()
                .Where(f => long.IsPow2((long)f) && avoid.HasFlag(f))
                .Select(f => TraitPrefix + f))
            .Concat(list.Any(s => s.Tolerated is { Count: > 0 } || s.NotTolerated is { Count: > 0 }) ? [Personal] : [])
            .Concat(list.Any(s => s.SmallAmountsFine != FoodTraits.None) ? [SmallAmounts] : [])
            .Distinct()];
    }

    /// <summary>Link to an article that comes back to <paramref name="returnUrl"/> (a local path).</summary>
    public static string Href(string id, string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl)
            ? $"/knowledge/{Uri.EscapeDataString(id)}"
            : $"/knowledge/{Uri.EscapeDataString(id)}?returnUrl={Uri.EscapeDataString(returnUrl)}";
}
