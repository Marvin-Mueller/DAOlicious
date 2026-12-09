namespace DAOlicious.Domain;

/// <summary>
/// Which stored knowledge gaps (ADR 0070) matter for a person: the runtime half of "say what we
/// do not know". Pure comparison of the flag's gap with the settings, no lookup.
/// Stage 1 of docs/plans/unknown-lines.md: gaps are named in "why?", they never change a verdict.
/// </summary>
public static class KnowledgeGapRule
{
    /// <summary>
    /// Whether the line's gap counts for this person: an unknown line for anyone with a setting
    /// (histamine, lactose or an avoided trait), a line missing from the histamine list only with
    /// histamine on. The person's own experience comes first: a line they marked as tolerated is
    /// no gap for them, one they marked as not tolerated is a problem anyway (not a gap).
    /// </summary>
    public static bool Counts(FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        var name = VerdictRule.NameOf(flag);
        return !settings.Tolerates(name, flag.Grams) && !settings.DoesNotTolerate(name) && flag.Gap switch
        {
            KnowledgeGap.Unknown => settings.HistamineActive || settings.LactoseActive || settings.EffectiveAvoid != FoodTraits.None,
            KnowledgeGap.Histamine => settings.HistamineActive,
            KnowledgeGap.None => false,
            _ => false,
        };
    }

    /// <summary>Whether the gap counts for at least one person in the audience.</summary>
    public static bool CountsForAny(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return audience.Any(s => Counts(flag, s));
    }
}
