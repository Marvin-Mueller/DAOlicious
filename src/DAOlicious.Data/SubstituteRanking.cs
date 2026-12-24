namespace DAOlicious.Data;

/// <summary>
/// Orders a flag's stored substitute candidates by the household's experience (
/// docs/features/substitutes.md decision 5): "worked" answers minus "did not work" answers, highest first; ties
/// keep the knowledge-base order. Pure and deterministic. Applied to the recipe as read, before
/// any evaluation, so the one place that picks the substitute (<see cref="RecipeEvaluation"/>)
/// sees the household's order and the recipe page, the adapted view, the shopping list and the
/// cooking mode all name the same one. It only reorders: whether some candidate works for the
/// party, and so the verdict, never changes, and a candidate that did not work is still chosen
/// when it is the only one that works.
/// </summary>
public static class SubstituteRanking
{
    /// <summary>
    /// The household's balance for a substitute of an ingredient: (original canonical name,
    /// substitute's German display name) to "worked" minus "did not work".
    /// </summary>
    public delegate int Balance(string original, string substitute);

    /// <summary>
    /// The substitute the household picked for an ingredient of this one recipe (German display
    /// name), or null when it kept the suggestion (docs/features/substitutes.md decision 7).
    /// </summary>
    public delegate string? Pick(string original);

    /// <summary>The key of a flag's ingredient: its canonical name, else its display name.</summary>
    public static string OriginalKey(FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return string.IsNullOrWhiteSpace(flag.CanonicalName) ? flag.DisplayName : flag.CanonicalName;
    }

    /// <summary>
    /// Per stored flag the new order of its candidates (positions into <see cref="FlaggedIngredientDto.Alternatives"/>),
    /// or null where nothing moves. Read the keys from the German detail (<c>language = null</c>):
    /// translated names are no keys.
    /// </summary>
    public static IReadOnlyList<int[]?> Orders(RecipeDetail original, Balance balance, Pick? pick = null)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(balance);
        return [.. original.Flags.Select(flag => Order(flag, balance, pick))];
    }

    /// <summary>
    /// The new order of one flag's candidates, or null when there is nothing to reorder. A
    /// candidate picked for this recipe comes first, the rest follow by balance. A pick only moves
    /// a candidate up: whether it works for the party is still decided by the evaluation, which
    /// skips it for a party it does not fit, so the verdict never changes.
    /// </summary>
    public static int[]? Order(FlaggedIngredientDto flag, Balance balance, Pick? pick = null)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(balance);
        if (flag.Alternatives is not { Count: > 1 } candidates)
        {
            return null;
        }

        var key = OriginalKey(flag);
        var picked = pick?.Invoke(key);
        var scores = candidates.Select(c => balance(key, c.ToDisplay)).ToArray();
        var first = picked is null ? -1 : IndexOf(candidates, picked);
        if (first < 0 && scores.All(s => s == 0))
        {
            return null;
        }

        // Both sorts are stable: equal balances keep the knowledge-base order.
        var order = Enumerable.Range(0, candidates.Count).OrderByDescending(i => i == first).ThenByDescending(i => scores[i]).ToArray();
        return order.SequenceEqual(Enumerable.Range(0, candidates.Count)) ? null : order;
    }

    /// <summary>
    /// The detail with each flag's candidates in the given order, the stored nutrition per
    /// candidate and the scores' picks moved along (so <see cref="RecipeDetail.ChosenCandidates"/>
    /// still indexes the right values) and the suggestion following the first candidate. The orders come from
    /// <see cref="Orders"/> on the same recipe (any language: the lists are aligned).
    /// </summary>
    public static RecipeDetail Apply(RecipeDetail detail, IReadOnlyList<int[]?> orders)
    {
        ArgumentNullException.ThrowIfNull(detail);
        ArgumentNullException.ThrowIfNull(orders);
        if (orders.All(o => o is null) || orders.Count != detail.Flags.Count)
        {
            return detail;
        }

        var flags = detail.Flags.Select((flag, i) => orders[i] is { } order ? Reordered(flag, order) : flag).ToList();
        var nutrition = detail.Nutrition is { } stored
            ? stored with
            {
                Lines = [.. stored.Lines.Select(line =>
                    line is { Flag: { } f, Swaps: { } swaps } && f >= 0 && f < orders.Count && orders[f] is { } order && swaps.Count == order.Length
                        ? line with { Swaps = [.. order.Select(i => swaps[i])] }
                        : line)],
            }
            : null;
        var scores = detail.Scores is { } s && s.DefaultPicks.Count == orders.Count
            ? s with { DefaultPicks = [.. s.DefaultPicks.Select((pick, i) => pick is { } p && orders[i] is { } order ? Array.IndexOf(order, p) : pick)] }
            : detail.Scores;
        return detail with { Flags = flags, Nutrition = nutrition, Scores = scores };
    }

    private static int IndexOf(IReadOnlyList<SubstitutionDto> candidates, string substitute)
    {
        for (var i = 0; i < candidates.Count; i++)
        {
            if (string.Equals(candidates[i].ToDisplay, substitute, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static FlaggedIngredientDto Reordered(FlaggedIngredientDto flag, int[] order)
    {
        if (flag.Alternatives is not { } all || all.Count != order.Length)
        {
            return flag;
        }

        IReadOnlyList<SubstitutionDto> sorted = [.. order.Select(i => all[i])];
        // The suggestion is the first candidate as stored; it follows the new first one.
        var suggestion = flag.SuggestedSubstitution is { } s && s.ToDisplay == all[0].ToDisplay ? sorted[0] : flag.SuggestedSubstitution;
        return flag with { Alternatives = sorted, SuggestedSubstitution = suggestion };
    }
}
