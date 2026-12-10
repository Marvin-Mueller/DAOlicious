namespace DAOlicious.Domain;

/// <summary>
/// A substitute that helps some people at the table but not everyone: shown only when no
/// candidate works for the whole audience (<see cref="VerdictRule.ChooseSubstitution"/> is null).
/// It never changes the verdict: the traffic light stays the strictest one of the table.
/// </summary>
/// <param name="Substitution">The candidate that helps the most people.</param>
/// <param name="Helped">Positions in the audience for whom the substitute solves the problem.</param>
/// <param name="StillAffected">Positions in the audience for whom the ingredient stays a problem.</param>
public sealed record PartialSubstitution(
    Substitution Substitution,
    IReadOnlyList<int> Helped,
    IReadOnlyList<int> StillAffected)
{
    /// <summary>
    /// The candidate that solves the problem for the most affected people, or null when one
    /// works for everyone, when it helps nobody, or for a single person (then there is no
    /// "most"). A candidate that would be a problem for someone the original is fine for is
    /// never offered. Ties go to the earlier candidate (ingest orders them by preference).
    /// Pure and deterministic, like <see cref="VerdictRule"/>.
    /// </summary>
    public static PartialSubstitution? Choose(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        if (audience.Count < 2 || VerdictRule.ChooseSubstitution(flag, audience) is not null)
        {
            return null;
        }

        var affected = Enumerable.Range(0, audience.Count)
            .Where(i => VerdictRule.IsProblematic(flag, audience[i]))
            .ToList();
        PartialSubstitution? best = null;
        foreach (var candidate in flag.Candidates)
        {
            if (Enumerable.Range(0, audience.Count)
                .Any(i => !affected.Contains(i) && !IsFineFor(candidate, flag, audience[i])))
            {
                continue;
            }

            List<int> helped = [.. affected.Where(i => IsFineFor(candidate, flag, audience[i]))];
            if (helped.Count > 0 && helped.Count > (best?.Helped.Count ?? 0))
            {
                best = new PartialSubstitution(candidate, helped, [.. affected.Except(helped)]);
            }
        }

        return best;
    }

    /// <summary>
    /// Whether the substitute is unproblematic for one person, with the same rules as the choice
    /// for the whole table: a label check does not help someone who does not tolerate the
    /// ingredient itself, a substitute they do not tolerate either is no help, and the load it
    /// still carries must not count for them (a legacy candidate without a load counts as fine).
    /// Also used by the substitute sheet (docs/features/substitutes.md) to say for whom a candidate does not fit.
    /// </summary>
    public static bool IsFineFor(Substitution candidate, FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        return !(candidate.LabelCheck && settings.DoesNotTolerate(VerdictRule.NameOf(flag)))
        && !settings.DoesNotTolerate(candidate.ToDisplay)
        && (TraitHeatRule.RemainingFor(candidate, flag, settings) is not { } rest || !VerdictRule.IsProblematic(rest, settings));
    }
}
