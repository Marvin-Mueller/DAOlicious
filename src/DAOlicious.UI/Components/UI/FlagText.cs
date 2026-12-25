using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Plain-language wording for one problematic ingredient on the recipe page: why it is a
/// problem for the chosen people (one sentence) and what to do about it (one line).
/// Only what decides the verdict is said; nothing is repeated (docs/product/principles.md, 3).
/// Pure text from pre-computed flags; no lookups. Keys are literal so CI can check them.
/// </summary>
public static class FlagText
{
    /// <summary>
    /// "Contains histamine and gluten, releases histamine and may contain mustard." Only the axes
    /// that matter for the audience; everything the ingredient contains goes into one clause.
    /// </summary>
    public static string Reason(this Texts t, FlaggedIngredientDto flag, Concerns concerns)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(concerns);

        var contains = new List<string>();
        var clauses = new List<string>();
        if (concerns.Histamine)
        {
            AddHistamine(t, flag, contains, clauses);
        }

        if (concerns.Lactose)
        {
            contains.Add(flag.Lactose == "Low" ? t["Why.Content.LactoseLow"] : t["Why.Content.LactoseHigh"]);
        }

        contains.AddRange(TraitLabels(t, concerns.Traits, certain: true));

        var uncertain = TraitLabels(t, UncertainLegumes(concerns.Traits, UncertainNuts(concerns.Traits, concerns.UncertainTraits)), certain: false);
        if (uncertain.Count > 0)
        {
            clauses.Add(t["Why.MayContain", TextRef.List(uncertain)]);
        }

        if (contains.Count > 0)
        {
            clauses.Insert(0, t["Why.Contains", TextRef.List(contains)]);
        }

        if (concerns.Personal)
        {
            clauses.Add(t["Why.Personal"]);
        }

        // Commas between clauses once one of them has its own "and" ("histamine and gluten").
        var nested = contains.Count > 1 || uncertain.Count > 1;
        var text = clauses.Count switch
        {
            0 => t["Why.Fallback"],
            > 1 when nested => string.Join(", ", clauses),
            _ => t.Text(TextRef.List(clauses)),
        };

        // Salicylate and FODMAP data are less certain than the histamine list (more-intolerances.md,
        // 9a): each caveat is its own sentence, so it never chains onto the list of contents.
        var all = concerns.Traits | concerns.UncertainTraits;
        var sentences = new List<string> { Sentence(t, text) };
        if (all.HasFlag(FoodTraits.Salicylates))
        {
            sentences.Add(Sentence(t, t["Why.Salicylates"]));
        }

        if ((all & UncertainFodmaps) != FoodTraits.None)
        {
            sentences.Add(Sentence(t, t["Why.Fodmap"]));
        }

        return string.Join(" ", sentences);
    }

    /// <summary>
    /// What speaks against a food in a word each ("Histamin, Laktose"), for a list of many foods:
    /// never how the food acts, which would copy the histamine list row by row (ADR 0090).
    /// </summary>
    public static string ShortReason(this Texts t, Concerns concerns)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(concerns);
        List<string> words = [];
        if (concerns.Personal)
        {
            words.Add(t["Foods.Own"]);
        }

        if (concerns.Histamine)
        {
            words.Add(t["People.Histamine.Short"]);
        }

        if (concerns.Lactose)
        {
            words.Add(t["People.Lactose.Short"]);
        }

        words.AddRange(TraitLabels(t, concerns.Traits, certain: true));
        return string.Join(", ", words);
    }

    /// <summary>
    /// The FODMAP groups whose published values disagree (same set as the picker's shared note,
    /// People.Allergies.Fodmap.Hint). Fructose is left out: its threshold tables are the basis
    /// of "small amounts are fine" (ADR 0028).
    /// </summary>
    private const FoodTraits UncertainFodmaps =
        FoodTraits.Fructans | FoodTraits.Gos | FoodTraits.Sorbitol | FoodTraits.Mannitol;

    /// <summary>
    /// "about 8 g per serving" for a flagged line whose grams per serving the ingest stored
    /// (docs/features/personal-thresholds.md rule 5); null when unknown. Rounded so it reads as
    /// an estimate: under 1 g says so, whole grams below 50 g, steps of 5 g above.
    /// </summary>
    public static string? Amount(this Texts t, FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(flag);
        return RoundedGrams(flag.Grams) switch
        {
            null => null,
            0 => t["Why.AmountUnderOne"],
            var grams => t["Why.Amount", grams],
        };
    }

    /// <summary>Grams as shown on the "Why?" line: 0 = under 1 g, null = unknown or nonsense.</summary>
    public static int? RoundedGrams(decimal? grams) => grams switch
    {
        null or <= 0 => null,
        < 1 => 0,
        < 50 => (int)Math.Round(grams.Value, MidpointRounding.AwayFromZero),
        _ => (int)(Math.Round(grams.Value / 5, MidpointRounding.AwayFromZero) * 5),
    };

    /// <summary>
    /// What to do when there is no substitution: weglassen, or why it cannot be saved.
    /// Null when a substitution is shown instead.
    /// </summary>
    public static string? WithoutSwap(this Texts t, FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(flag);
        return flag.SuggestedSubstitution is not null
            ? null
            : flag.Role.ToUpperInvariant() switch
            {
                "DEFINING" => t["Why.Defining"],
                "GARNISH" => t["Why.Garnish"],
                _ => t["Why.Sparingly"],
            };
    }

    /// <summary>
    /// The action in two or three words for the ingredient list, same meaning as the panel:
    /// the substitute's name, "Check the label", "No substitute", "Leave out" or "Leave out or use sparingly".
    /// </summary>
    public static string ShortAction(this Texts t, FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(flag);
        return flag.SuggestedSubstitution switch
        {
            { LabelCheck: true } => t["Why.Short.Label"],
            { } sub => sub.ToDisplay,
            null => flag.Role.ToUpperInvariant() switch
            {
                "DEFINING" => t["Why.Short.NoSwap"],
                "GARNISH" => t["Why.Short.Omit"],
                _ => t["Why.Short.Sparingly"],
            },
        };
    }

    /// <summary>True when a real substitute (another product) is suggested, not just a label check.</summary>
    public static bool HasSwap(FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.SuggestedSubstitution is { LabelCheck: false };
    }

    /// <summary>Short addition to a substitution: cooking context and a taste warning, or null.</summary>
    public static string? SwapDetail(this Texts t, SubstitutionDto sub)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(sub);
        var parts = new List<string>();
        if (t.Context(sub.Context) is { } context)
        {
            parts.Add(context);
        }

        if (sub.Quality == "Noticeable")
        {
            parts.Add(t["Why.TasteDiffers"]);
        }

        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>The reasons in the order every page and sheet counts them: what decides a red verdict first.</summary>
    public static IReadOnlyList<FlaggedIngredientDto> BlockingFirst(IReadOnlyList<FlaggedIngredientDto> flags) => [.. flags.OrderByDescending(Blocks)];

    /// <summary>True when this flag alone makes the recipe "Doesn't suit".</summary>
    public static bool Blocks(FlaggedIngredientDto flag) => RecipeEvaluation.Blocks(flag);

    /// <summary>
    /// A supporting line left out without a substitute; enough of them make the recipe Red
    /// (<see cref="DAOlicious.Domain.VerdictRule.LeftOutLimit"/>).
    /// </summary>
    public static bool LeftOutSupporting(FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.SuggestedSubstitution is null && flag.Role.Equals("supporting", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Single nuts that may be in it are not worth naming when the reason already says
    /// "nuts" ("contains nuts", "may contain nuts" covers "hazelnuts"). After a named nut
    /// ("contains almonds") they stay: "may contain hazelnuts" is news then.
    /// </summary>
    private static FoodTraits UncertainNuts(FoodTraits certain, FoodTraits uncertain)
    {
        var saysNuts = uncertain.HasFlag(FoodTraits.TreeNuts)
            || (certain.HasFlag(FoodTraits.TreeNuts) && (certain & TreeNutKinds.All) == FoodTraits.None);
        return saysNuts ? uncertain & ~TreeNutKinds.All : uncertain;
    }

    /// <summary>
    /// The same for the pulses: "may contain legumes" when any pulse is possible, but the pulse by
    /// name when only some are ("glass noodles may contain peas, beans").
    /// </summary>
    private static FoodTraits UncertainLegumes(FoodTraits certain, FoodTraits uncertain)
    {
        var saysLegumes = (uncertain.HasFlag(FoodTraits.Legumes) && uncertain.HasFlag(LegumeKinds.Pulses))
            || (certain.HasFlag(FoodTraits.Legumes) && (certain & LegumeKinds.All) == FoodTraits.None);
        return saysLegumes ? uncertain & ~LegumeKinds.All : uncertain;
    }

    private static List<string> TraitLabels(Texts t, FoodTraits traits, bool certain)
    {
        // Pork is a kind of mammal meat, mammal meat a kind of meat: name only the narrowest
        // ("pork", not "meat and pork"). Certain pork is certain mammal meat; "may be pork" does
        // not say whether it may be beef, so both stay ("Hackfleisch").
        if ((traits & MeatKinds.All) != FoodTraits.None)
        {
            traits &= ~FoodTraits.Meat;
        }

        if (certain && traits.HasFlag(FoodTraits.Pork))
        {
            traits &= ~FoodTraits.MammalMeat;
        }

        // Likewise a named nut or pulse: "almonds", not "tree nuts and almonds".
        traits = TraitFamilies.Narrowest(traits);

        return [.. Enum.GetValues<FoodTraits>()
            .Where(f => long.IsPow2((long)f) && traits.HasFlag(f)) // single traits only, no diet masks
            .Select(f => t.TraitWord(f))];
    }

    private static void AddHistamine(Texts t, FlaggedIngredientDto flag, List<string> contains, List<string> clauses)
    {
        var any = false;
        foreach (var (isContent, text) in flag.Mechanisms.Select(m => MechanismPhrase(t, m)).OfType<(bool, string)>())
        {
            (isContent ? contains : clauses).Add(text);
            any = true;
        }

        var fresh = flag.FreshnessDependent && flag.HistamineClass == "Uncertain";
        if (!any)
        {
            clauses.Add((flag.HistamineClass == "Uncertain", fresh) switch
            {
                (true, true) => t["Why.ListedUncertainFresh"],
                (true, false) => t["Why.ListedUncertain"],
                _ => t["Why.ListedAvoid"],
            });
        }
        else if (fresh)
        {
            clauses.Add(t["Why.FreshOnly"]);
        }
    }

    /// <summary>Content ("histamine" for "contains …") or a clause of its own; null if unknown.</summary>
    private static (bool IsContent, string Text)? MechanismPhrase(Texts t, string mechanism) => mechanism switch
    {
        "HighHistamineContent" => (true, t["Why.Content.Histamine"]),
        "OtherBiogenicAmines" => (true, t["Why.Content.Amines"]),
        "HistamineLiberator" => (false, t["Why.Releases"]),
        "DaoInhibitor" => (false, t["Why.DaoInhibitor"]),
        "GutPermeability" => (false, t["Why.Gut"]),
        _ => null,
    };

    private static string Sentence(Texts t, string text) =>
        text.Length == 0
            ? text
            : $"{char.ToUpper(text[0], t.Language.Culture)}{text[1..]}{(text[^1] == '.' ? "" : ".")}";
}
