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

        contains.AddRange(TraitLabels(t, concerns.Traits));

        var uncertain = TraitLabels(t, concerns.UncertainTraits);
        if (uncertain.Count > 0)
        {
            clauses.Add(t["Why.MayContain", TextRef.List(uncertain)]);
        }

        if (contains.Count > 0)
        {
            clauses.Insert(0, t["Why.Contains", TextRef.List(contains)]);
        }

        // Commas between clauses once one of them has its own "and" ("histamine and gluten").
        var nested = contains.Count > 1 || uncertain.Count > 1;
        var text = clauses.Count switch
        {
            0 => t["Why.Fallback"],
            > 1 when nested => string.Join(", ", clauses),
            _ => t.Text(TextRef.List(clauses)),
        };
        return Sentence(t, text);
    }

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

    /// <summary>True when this flag alone makes the recipe "Doesn't suit".</summary>
    public static bool Blocks(FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.SuggestedSubstitution is null && flag.Role.Equals("defining", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Name of a single trait (allergen or diet trait) in the reader's language.</summary>
    public static string Trait(this Texts t, FoodTraits trait)
    {
        ArgumentNullException.ThrowIfNull(t);
        return trait switch
        {
            FoodTraits.Gluten => t["Trait.Gluten"],
            FoodTraits.Crustaceans => t["Trait.Crustaceans"],
            FoodTraits.Egg => t["Trait.Egg"],
            FoodTraits.Fish => t["Trait.Fish"],
            FoodTraits.Peanut => t["Trait.Peanut"],
            FoodTraits.Soy => t["Trait.Soy"],
            FoodTraits.Milk => t["Trait.Milk"],
            FoodTraits.TreeNuts => t["Trait.TreeNuts"],
            FoodTraits.Celery => t["Trait.Celery"],
            FoodTraits.Mustard => t["Trait.Mustard"],
            FoodTraits.Sesame => t["Trait.Sesame"],
            FoodTraits.Sulphites => t["Trait.Sulphites"],
            FoodTraits.Lupin => t["Trait.Lupin"],
            FoodTraits.Molluscs => t["Trait.Molluscs"],
            FoodTraits.Meat => t["Trait.Meat"],
            FoodTraits.Pork => t["Trait.Pork"],
            FoodTraits.Honey => t["Trait.Honey"],
            FoodTraits.AnimalRennet => t["Trait.AnimalRennet"],
            FoodTraits.Alcohol => t["Trait.Alcohol"],
            FoodTraits.Fructose => t["Trait.Fructose"],
            FoodTraits.Sorbitol => t["Trait.Sorbitol"],
            FoodTraits.None => "",
            _ => trait.ToString(),
        };
    }

    private static List<string> TraitLabels(Texts t, FoodTraits traits)
    {
        // Pork is a kind of meat: say "pork" only, not "meat and pork".
        if (traits.HasFlag(FoodTraits.Pork))
        {
            traits &= ~FoodTraits.Meat;
        }

        return [.. Enum.GetValues<FoodTraits>()
            .Where(f => long.IsPow2((long)f) && traits.HasFlag(f)) // single traits only, no diet masks
            .Select(f => t.Trait(f))];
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
