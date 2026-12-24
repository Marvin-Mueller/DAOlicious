using System.Text.RegularExpressions;

namespace DAOlicious.Domain;

/// <summary>
/// Calculates the traffic-light verdict for a list of recipe ingredients.
///
/// Signature: Score(IReadOnlyList&lt;RecipeIngredient&gt;, IntoleranceSettings) =&gt; RecipeAssessment.
/// Deliberate design choice: the method takes the ingredient list (not the whole Recipe),
/// so the scorer can be called before a Recipe record exists
/// (e.g. in the ingest CLI). The caller embeds the result into the Recipe.
///
/// Ingest persists <see cref="CollectFlags"/> (person-independent); the verdict per person
/// is derived from those flags by <see cref="VerdictRule"/>.
///
/// No I/O, no LLM. Pure function: same input =&gt; same output.
/// </summary>
public sealed partial class RecipeScorer(
    IIntoleranceProfileLookup profiles,
    ISubstitutionLookup substitutions,
    ITraitDoseLookup? doses = null)
{
    /// <summary>
    /// Calculates the RecipeAssessment for the given ingredients and settings.
    /// Equivalent to <see cref="VerdictRule.Evaluate(IReadOnlyList{FlaggedIngredient}, IntoleranceSettings)"/>
    /// over <see cref="CollectFlags"/>.
    /// </summary>
    public RecipeAssessment Score(
        IReadOnlyList<RecipeIngredient> ingredients,
        IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return VerdictRule.Evaluate(CollectFlags(ingredients), settings);
    }

    /// <summary>
    /// Collects every ingredient that is problematic for <em>at least some</em> intolerance
    /// settings (histamine not well tolerated, or any lactose), with its full justification
    /// (load, structural role, substitution), plus every line a rating list does not know
    /// (<see cref="FlaggedIngredient.Gap"/>, ADR 0070). This is the person-independent part that ingest
    /// persists; the per-person verdict is derived from it by <see cref="VerdictRule"/>.
    /// </summary>
    /// <param name="ingredients">The recipe lines.</param>
    /// <param name="servings">Portions the amounts are for; null = unknown (doses stay unknown).</param>
    public IReadOnlyList<FlaggedIngredient> CollectFlags(IReadOnlyList<RecipeIngredient> ingredients, int? servings = null)
    {
        ArgumentNullException.ThrowIfNull(ingredients);

        var flags = new List<FlaggedIngredient>();
        var doseLines = new List<DoseLine>();
        foreach (var ingredient in ingredients)
        {
            var profile = profiles.LookupProfile(ingredient.CanonicalName, ingredient.RawText);
            var gap = profiles.GapOf(ingredient.CanonicalName, ingredient.RawText);
            if (profile is null || !VerdictRule.IsCandidate(profile))
            {
                // Unproblematic ingredient: no flag, green contribution. A line some list does
                // not know is kept as a load-less gap flag, so "why?" can name it (ADR 0070).
                if (gap != KnowledgeGap.None)
                {
                    flags.Add(GapFlag(ingredient, gap));
                    doseLines.Add(new DoseLine(FoodTraits.None, ingredient.Amount, null));
                }

                continue;
            }

            // The cooking context (determined during ingest) only steers which
            // substitution fits; it never changes the intrinsic load.
            var load = profile.ToLoad();
            var content = doses?.Lookup(ingredient.CanonicalName, ingredient.RawText);
            var heatLabile = profile.HeatLabile & load.AnyTraits & PollenKinds.Kinds;
            var candidates = substitutions
                .FindAll(ingredient.CanonicalName, ingredient.RawText, ingredient.Context)
                // Cooking it only helps a line that is not heated yet and whose kinds cooking removes.
                .Where(s => !(s.NotWhenDefining && ingredient.Role == StructuralRole.Defining)
                    && (!s.Cooks || (heatLabile != FoodTraits.None && ingredient.Heat != HeatState.Heated)))
                .Select(s => WithRemaining(s, load, heatLabile, ingredient.Heat))
                .ToList();

            flags.Add(new FlaggedIngredient(
                DisplayName: NameOf(ingredient),
                Role: ingredient.Role,
                HistamineClass: profile.Histamine.Class,
                Mechanisms: profile.Histamine.Mechanisms,
                FreshnessDependent: profile.Histamine.FreshnessDependent,
                Lactose: profile.Lactose.Load,
                SuggestedSubstitution: candidates.FirstOrDefault(),
                Contains: load.Contains,
                MayContain: load.MayContain,
                Alternatives: candidates,
                CanonicalName: ingredient.CanonicalName,
                Grams: RoundGrams(TraitDoseRule.GramsPerServing(ingredient.Amount, servings, content)),
                Gap: gap,
                // The heat state only matters for a line with a pollen kind (ADR 0071).
                Heat: (load.AnyTraits & PollenKinds.Kinds) == FoodTraits.None ? HeatState.Unknown : ingredient.Heat,
                HeatLabile: heatLabile));
            doseLines.Add(new DoseLine(load.AnyTraits, ingredient.Amount, content));
        }

        if (doses is null)
        {
            return flags;
        }

        // Amounts are classed per recipe, not per line: small lines of one trait add up.
        var classes = TraitDoseRule.ClassifyRecipe(doseLines, servings, doses.Thresholds);
        return [.. flags.Select((flag, i) => flag with { Doses = classes[i] })];
    }

    /// <summary>
    /// A line with a knowledge gap and no known load: an empty load (problematic for nobody by
    /// the lists), no substitute. A line the parser could not name keeps its raw text as name.
    /// </summary>
    private FlaggedIngredient GapFlag(RecipeIngredient ingredient, KnowledgeGap gap) =>
        new(
            DisplayName: string.IsNullOrWhiteSpace(ingredient.CanonicalName)
                ? ingredient.RawText.Trim()
                : NameOf(ingredient),
            Role: ingredient.Role,
            HistamineClass: ToleranceClass.WellTolerated,
            Mechanisms: HistamineMechanisms.None,
            FreshnessDependent: false,
            Lactose: LactoseLoad.None,
            SuggestedSubstitution: null,
            CanonicalName: ingredient.CanonicalName,
            Gap: gap);

    /// <summary>Grams per serving as stored (one decimal); null stays unknown.</summary>
    public static decimal? RoundGrams(decimal? grams) =>
        grams is { } g ? Math.Round(g, 1, MidpointRounding.AwayFromZero) : null;

    /// <summary>
    /// The substitute with the load it still carries and, on a heated line, the pollen kinds of that
    /// load cooking took away (ADR 0071): a substitute takes the heat state of its line. The cooked
    /// form of the same food keeps its own rule (<see cref="TraitHeatRule.RemainingFor"/>).
    /// </summary>
    private Substitution WithRemaining(Substitution substitution, IngredientLoad original, FoodTraits lineHeatLabile, HeatState heat)
    {
        var (remaining, heatLabile) = RemainingLoad(substitution, original, lineHeatLabile);
        var cookedAway = heat == HeatState.Heated && !substitution.Cooks && remaining is { } r
            ? heatLabile & r.AnyTraits & PollenKinds.Kinds
            : FoodTraits.None;
        return substitution with { Remaining = remaining, CookedAway = cookedAway };
    }

    /// <summary>
    /// The load a substitute still carries: whatever it does not fix stays from the original,
    /// plus the substitute's own load from the knowledge base (e.g. soy in a soy drink), with the
    /// pollen kinds of that load cooking removes (the original's that stay, and the substitute's own).
    /// null when the substitution does not declare what it fixes (legacy behaviour: solves all).
    /// </summary>
    private (IngredientLoad? Load, FoodTraits HeatLabile) RemainingLoad(
        Substitution substitution, IngredientLoad original, FoodTraits lineHeatLabile)
    {
        if (substitution.Fixes is not { } fixes)
        {
            return (null, FoodTraits.None);
        }

        var rest = new IngredientLoad(
            Histamine: fixes.Histamine ? ToleranceClass.WellTolerated : original.Histamine,
            FreshnessDependent: !fixes.Histamine && original.FreshnessDependent,
            Lactose: fixes.Lactose ? LactoseLoad.None : original.Lactose,
            Contains: original.Contains & ~fixes.RemovedTraits,
            MayContain: original.MayContain & ~fixes.RemovedTraits)
            .Combine(fixes.Brings ?? IngredientLoad.Harmless);
        var restLabile = lineHeatLabile & rest.AnyTraits;

        if (string.IsNullOrWhiteSpace(fixes.SubstituteKey))
        {
            return (rest, restLabile);
        }

        var own = profiles.LookupProfile(fixes.SubstituteKey, substitution.ToDisplay);
        if (own is null)
        {
            return (rest, restLabile);
        }

        // Stable wins (as in TraitMatcher): a kind one part brings heat stable does not cook away.
        var ownLoad = own.ToLoad();
        var ownLabile = own.HeatLabile & ownLoad.AnyTraits;
        var stable = (rest.AnyTraits & ~lineHeatLabile) | (ownLoad.AnyTraits & ~ownLabile);
        return (rest.Combine(ownLoad), (restLabile | ownLabile) & ~stable);
    }

    /// <summary>
    /// The list's own name when it has one; otherwise the canonical name (stored in lower case)
    /// with the recipe line's own casing, so German nouns keep their capital ("Gerösteter Sesam",
    /// not "Gerösteter sesam").
    /// </summary>
    private string NameOf(RecipeIngredient ingredient)
    {
        var name = profiles.DisplayName(ingredient.CanonicalName, ingredient.RawText);
        var canonical = ingredient.CanonicalName.Trim();
        if (!string.Equals(name, canonical, StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        if (OwnCasing(canonical, ingredient.RawText) is not { } own)
        {
            return name;
        }

        // A line in capitals ("THYMIAN") keeps the listed spelling, which names.json can translate.
        return own.Any(char.IsLower) ? char.ToUpperInvariant(own[0]) + own[1..] : name;
    }

    /// <summary>
    /// The name as the line writes it. Ingest writes "+" or "sowie" as "und" and drops the amount of a
    /// later food, so "tomaten und kartoffeln" is looked up food by food in "Tomaten + 2 EL Kartoffeln".
    /// Behind an "ohne X" it writes "mit" instead.
    /// </summary>
    private static string? OwnCasing(string canonical, string rawText)
    {
        var whole = rawText.IndexOf(canonical, StringComparison.OrdinalIgnoreCase);
        if (whole >= 0)
        {
            return rawText.Substring(whole, canonical.Length);
        }

        // The joining words are at the odd places.
        var foods = JoiningWord().Split(canonical);
        if (foods.Length < 2)
        {
            return null;
        }

        var from = 0;
        for (var i = 0; i < foods.Length; i += 2)
        {
            var at = rawText.IndexOf(foods[i], from, StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                from = at + foods[i].Length;
                foods[i] = rawText[at..from];
            }
        }

        return string.Concat(foods);
    }

    [GeneratedRegex("( und | mit )", RegexOptions.CultureInvariant)]
    private static partial Regex JoiningWord();
}
