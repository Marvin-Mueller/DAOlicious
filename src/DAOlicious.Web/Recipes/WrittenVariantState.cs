using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Recipes;

/// <summary>Where the written version of an adapted recipe stands for the party (wish 15c, stage 2).</summary>
public enum WrittenVariantStep
{
    /// <summary>Nothing to show: no adapted view, Red, or no way to write one.</summary>
    None = 0,

    /// <summary>No variant for these swaps yet; the household can ask for one.</summary>
    CanRequest = 1,

    /// <summary>A request for these swaps is queued or running.</summary>
    Writing = 2,

    /// <summary>A new variant waits for the household's one-time review.</summary>
    Review = 3,

    /// <summary>The household accepted the variant: it is the adapted view.</summary>
    Accepted = 4,

    /// <summary>The household declined the variant: the derived adapted view stays.</summary>
    Declined = 5,
}

/// <summary>
/// The written-version state of one recipe for the party, decided from precomputed data only
/// (stored variants, the household's answers, the job queue): no LLM call and no scoring at
/// runtime (ADR 0034). <see cref="LastFailed"/> is set when the latest request for these swaps
/// failed, so the page can say so next to the request button.
/// </summary>
public sealed record WrittenVariantState(WrittenVariantStep Step, string SwapKey, StoredVariant? Variant = null, bool LastFailed = false)
{
    /// <summary>The state when there is nothing to show.</summary>
    public static readonly WrittenVariantState Nothing = new(WrittenVariantStep.None, "");

    /// <summary>
    /// Decides the state. <paramref name="verdictFor"/> evaluates a variant for the party;
    /// <paramref name="recentJobs"/> are the queue's recent jobs; only those of
    /// <paramref name="householdId"/> count, so another household's request never shows here.
    /// </summary>
    public static WrittenVariantState For(
        string recipeId,
        AdaptedRecipe? adapted,
        IEnumerable<StoredVariant> variants,
        Func<StoredVariant, Verdict> verdictFor,
        IReadOnlyDictionary<string, bool>? answers,
        IEnumerable<ImportJob> recentJobs,
        string householdId,
        bool canWrite)
    {
        ArgumentNullException.ThrowIfNull(recentJobs);
        variants = [.. variants];
        if (adapted is null || WrittenVariants.SwapKeyOf(adapted) is not { Length: > 0 } key)
        {
            return Nothing;
        }

        if (WrittenVariants.Pick(variants, adapted, verdictFor) is { } variant)
        {
            return new(StepOf(variant, answers), key, variant);
        }

        // Written already, but not usable for this party (Red): asking again would only repeat it.
        if (variants.Any(v => string.Equals(v.SwapKey, key, StringComparison.Ordinal)))
        {
            return Nothing;
        }

        // Newest job for exactly these swaps first: a running one means "being written".
        var last = recentJobs
            .Where(j => j.Kind == ImportJobKind.Variant && j.VariantOf == recipeId && j.Swaps == key && j.IsFor(householdId))
            .MaxBy(j => j.EnqueuedAt);
        return (last, canWrite) switch
        {
            ({ IsFinished: false }, _) => new(WrittenVariantStep.Writing, key),
            (_, true) => new(WrittenVariantStep.CanRequest, key, LastFailed: last is { State: ImportJobState.Failed }),
            _ => Nothing,
        };
    }

    private static WrittenVariantStep StepOf(StoredVariant variant, IReadOnlyDictionary<string, bool>? answers) =>
        (WrittenVariants.NeedsReview(variant, answers), WrittenVariants.IsAccepted(variant, answers)) switch
        {
            (true, _) => WrittenVariantStep.Review,
            (_, true) => WrittenVariantStep.Accepted,
            _ => WrittenVariantStep.Declined,
        };
}
