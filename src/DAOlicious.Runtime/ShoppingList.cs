using System.Globalization;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Pure shopping-list logic on the runtime path: turns a stored recipe into list entries for
/// the chosen people and merges entries for display. Only compares persisted flags with the
/// people's settings (<see cref="VerdictRule"/>); no knowledge-base lookup, no scoring.
/// </summary>
public static partial class ShoppingList
{
    /// <summary>
    /// Entries for one recipe and audience. A line whose flag is a problem for anyone in the
    /// audience is replaced by the substitute that solves it for everyone in the audience (the
    /// dish is cooked once for everyone, same choice as the recipe page); without such a
    /// substitute the original stays and is marked. A problematic flag that matches
    /// no line (old rows without line link) is never dropped: it is added as its own entry.
    /// With <paramref name="portions"/> and known recipe portions the amounts are scaled
    /// (<see cref="DAOlicious.Data.Portions"/>); <paramref name="servings"/> overrides the
    /// recipe's own number (set by the household). <paramref name="cookDay"/> (from the week plan)
    /// marks freshness-dependent lines with <see cref="ShoppingEntry.FreshOn"/> when someone in the
    /// audience is histamine-sensitive. A line the recipe page leaves out for this audience comes
    /// back as <see cref="ShoppingEntry.LeftOut"/>: named, never bought.
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> FromRecipe(
        RecipeDetail recipe,
        IReadOnlyList<ShoppingPerson> audience,
        Func<string> newId,
        int? portions = null,
        int? servings = null,
        DateOnly? cookDay = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(newId);

        var recipeServings = servings ?? recipe.Servings;
        var scaledTo = portions is > 0 && recipeServings is > 0 ? portions : null;
        var factor = DAOlicious.Data.Portions.Factor(recipeServings, scaledTo ?? 0);
        // Lines someone does not tolerate by own experience count like flags (no substitute known).
        var flags = RecipeEvaluation.WithOwnExperience(recipe.Flags, recipe.Ingredients, [.. audience.Select(p => p.Settings)]);
        var unusedFlags = flags.Select(f => (Dto: f, Domain: RecipeEvaluation.ToDomain(f))).ToList();
        var entries = new List<ShoppingEntry>();
        var freshDay = audience.Any(p => p.Settings.HistamineActive) ? cookDay : null;
        DateOnly? FreshOn(FlaggedIngredientDto dto)
        {
            return dto.FreshnessDependent ? freshDay : null;
        }

        var leftOut = LeftOutLines.IndexesFor(recipe, audience);
        foreach (var (index, line) in recipe.Ingredients.Index())
        {
            var flagIndex = unusedFlags.FindIndex(f => BelongsTo(f.Dto, line));
            var entry = new ShoppingEntry(
                newId(), NameOf(line), DAOlicious.Data.Portions.Scale(line.Amount, Clean(line.Unit), factor), Clean(line.Unit), null, [], false,
                recipe.Id, recipe.Title, Done: false, FromOldRating: recipe.HasLegacyFlags, Portions: scaledTo,
                Department: line.Department, Basic: line.Basic);

            List<ShoppingEntry> bought = [entry];
            if (flagIndex >= 0)
            {
                var (dto, domain) = unusedFlags[flagIndex];
                // A substitute used in another amount (ratio, ADR 0034) or its own unit is bought
                // that way, scaled in one go like the adapted line on the recipe page.
                (double? Amount, string? Unit) AmountAt(SubstitutionDto chosen)
                {
                    var measure = chosen.MeasureFor(Clean(line.Unit), line.Amount);
                    return (DAOlicious.Data.Portions.Scale(line.Amount, measure.Unit, factor * measure.Ratio), measure.Unit);
                }

                bought = Split(recipe, entry with { FreshOn = FreshOn(dto) }, dto, audience, newId, line, factor, scaledTo ?? recipeServings)
                    ?? Apply(entry with { FreshOn = FreshOn(dto) }, dto, domain, audience, newId, AmountAt);
                unusedFlags.RemoveAt(flagIndex);
            }

            entries.AddRange(leftOut.Contains(index) ? AsLeftOut(entry, bought) : bought);
        }

        // A food only the steps name is bought as its substitute; as itself it is on no list, and a title
        // says nothing about buying, that of a linked recipe neither.
        var unlisted = unusedFlags.Where(f => f.Dto is { NamedIn: not null, Via: null } or { NamedIn: "title" }).ToList();
        _ = unusedFlags.RemoveAll(unlisted.Contains);

        // Safety net: a flag without a matching line still reaches the list when it matters, but not one whose
        // line was just left out (the page matches names more loosely than BelongsTo).
        var leftOutNames = leftOut.Select(i => IngredientMarks.Normalize(recipe.Ingredients[i].CanonicalName)).ToHashSet(StringComparer.Ordinal);
        foreach (var (dto, domain) in unusedFlags.Where(f => f.Dto.Via is not null || !leftOutNames.Contains(IngredientMarks.NameOf(f.Dto))))
        {
            var entry = new ShoppingEntry(
                newId(), dto.DisplayName.Trim(), null, null, null, [], false,
                recipe.Id, recipe.Title, Done: false, FromOldRating: recipe.HasLegacyFlags, Portions: scaledTo,
                FreshOn: FreshOn(dto));
            var applied = Apply(entry, dto, domain, audience, newId);
            if (applied[0].ForPeople.Count > 0)
            {
                entries.AddRange(applied);
            }
        }

        foreach (var (dto, domain) in unlisted.Where(f => f.Dto.InStepsOnly))
        {
            var entry = new ShoppingEntry(
                newId(), dto.DisplayName.Trim(), null, null, null, [], false,
                recipe.Id, recipe.Title, Done: false, Portions: scaledTo, FreshOn: FreshOn(dto));
            entries.AddRange(Apply(entry, dto, domain, audience, newId).Where(e => e.Replaces is not null));
        }

        return entries;
    }

    /// <summary>
    /// Swaps or marks the entry when the flag is a problem for someone in the audience. The first
    /// result is the entry itself. When no substitute fits everyone but one helps some of them
    /// (<see cref="RecipeEvaluation.PartialSubstitutionFor"/>, same choice as the recipe page), the
    /// original stays marked for those it remains a problem for and the substitute follows as an
    /// extra entry for the people it helps, without an amount (how much of it is the household's call).
    /// </summary>
    private static List<ShoppingEntry> Apply(
        ShoppingEntry entry, FlaggedIngredientDto dto, FlaggedIngredient domain, IReadOnlyList<ShoppingPerson> audience, Func<string> newId,
        Func<SubstitutionDto, (double? Amount, string? Unit)>? amountAt = null)
    {
        var affected = audience
            .Where(p => VerdictRule.IsProblematicForAny(domain, [p.Settings]))
            .Select(p => p.Name)
            .ToList();
        if (affected.Count == 0)
        {
            return [entry];
        }

        // The substitute that solves it for everyone, as on the recipe page: a stored suggestion
        // that leaves someone with a problem (lactose-free milk for a milk allergy) is not named.
        IReadOnlyList<IntoleranceSettings> settings = [.. audience.Select(p => p.Settings)];
        if (RecipeEvaluation.ChosenSubstitution(dto, domain, settings) is { } chosen && !string.IsNullOrWhiteSpace(chosen.ToDisplay))
        {
            // The cooked form of the same food is bought as the food itself; the cooking is in the recipe.
            return chosen.Cooks ? [entry with { ForPeople = affected }] : [Swapped(entry, dto, chosen, affected, amountAt)];
        }

        if (RecipeEvaluation.PartialSubstitutionFor(dto, settings) is { } partial && !string.IsNullOrWhiteSpace(partial.Substitution.ToDisplay))
        {
            if (partial.Substitution.Cooks)
            {
                return [entry with { ForPeople = [.. partial.StillAffected.Select(i => audience[i].Name)], NoSubstituteKnown = true }];
            }

            var extra = entry with { Id = newId(), Amount = null, Unit = null };
            return
            [
                entry with { ForPeople = [.. partial.StillAffected.Select(i => audience[i].Name)], NoSubstituteKnown = true },
                Swapped(extra, dto, partial.Substitution, [.. partial.Helped.Select(i => audience[i].Name)]),
            ];
        }

        return [entry with { ForPeople = affected, NoSubstituteKnown = true }];
    }

    /// <summary>The entry bought as the substitute instead of the original, for the given people.</summary>
    private static ShoppingEntry Swapped(
        ShoppingEntry entry, FlaggedIngredientDto dto, SubstitutionDto chosen, IReadOnlyList<string> forPeople,
        Func<SubstitutionDto, (double? Amount, string? Unit)>? amountAt = null)
    {
        var substitute = chosen.ToDisplay;
        var (amount, unit) = amountAt is not null ? amountAt(chosen) : (entry.Amount, entry.Unit);
        return entry with
        {
            Name = substitute.Trim(),
            Amount = amount,
            Unit = unit,
            Replaces = dto.DisplayName.Trim(),
            ForPeople = forPeople,
            Basic = false, // a substitute is bought on purpose
            FreshOn = null, // the substitute is bought instead, the freshness rule was the original's
            // What is bought decides the shelf (oat cream is not next to the cream); a
            // substitute the ingest could not place keeps the original line's shelf.
            Department = ShoppingDepartments.Normalize(chosen.Department) is var bought && bought != ShoppingDepartments.Other
                ? bought
                : entry.Department,
            // Same rule as the recipe page (FlagText.HasSwap): a label check is no swap, so no hint.
            Hint = chosen.LabelCheck || string.IsNullOrWhiteSpace(chosen.Product) ? null : chosen.Product.Trim(),
        };
    }

    /// <summary>
    /// Merges entries with the same name (case-insensitive); open lines first, then in the default
    /// walking order of the store departments, then by name (so shared text follows it too).
    /// Left-out entries are not on the list.
    /// </summary>
    public static IReadOnlyList<ShoppingLine> Merge(IEnumerable<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        return [.. Bought(entries)
            .GroupBy(e => KeyOf(e.Name))
            .Select(g => new ShoppingLine(
                g.Key,
                g.First().Name,
                FormatQuantity(g),
                Distinct(g.Select(e => e.Replaces)),
                Distinct(g.SelectMany(e => e.ForPeople)),
                g.Any(e => e.NoSubstituteKnown),
                Distinct(g.Select(e => e.RecipeTitle)),
                g.All(e => e.Done),
                Distinct(g.Select(e => e.AddedBy)),
                DepartmentOf(g),
                Distinct(g.Select(e => e.Hint)),
                [.. g.Where(e => !e.Done && e.FreshOn is not null).Select(e => e.FreshOn!.Value).Distinct().Order()],
                g.Select(e => e.MarketId).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))))
            .OrderBy(l => l.Done)
            .ThenBy(l => ShoppingDepartments.Rank(l.Department))
            .ThenBy(l => l.Name, StringComparer.Create(CultureInfo.GetCultureInfo("de-CH"), ignoreCase: true))];
    }

    /// <summary>
    /// Lines grouped by store department in the walking order (the household's own one for the
    /// chosen market, else the default); empty groups are left out. Keeps the order of
    /// <paramref name="lines"/> inside each group.
    /// </summary>
    public static IReadOnlyList<(string Department, IReadOnlyList<ShoppingLine> Lines)> ByDepartment(
        IEnumerable<ShoppingLine> lines, IReadOnlyList<string>? walkingOrder = null)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var order = ShoppingDepartments.Complete(walkingOrder);
        return [.. lines
            .GroupBy(l => ShoppingDepartments.Normalize(l.Department))
            .OrderBy(g => ShoppingDepartments.Rank(g.Key, order))
            .Select(g => (g.Key, (IReadOnlyList<ShoppingLine>)[.. g]))];
    }

    /// <summary>
    /// Lines in the walking order of the chosen market: open lines first, then by department in
    /// <paramref name="walkingOrder"/>, inside a department as learnt for the market (<paramref name="within"/>,
    /// ADR 0079), keeping the order of <paramref name="lines"/> otherwise (shared text follows the page).
    /// </summary>
    public static IReadOnlyList<ShoppingLine> InWalkingOrder(
        IEnumerable<ShoppingLine> lines, IReadOnlyList<string>? walkingOrder, WalkSort? within = null)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var order = ShoppingDepartments.Complete(walkingOrder);
        var sort = within ?? WalkSort.None;
        return [.. lines.OrderBy(l => l.Done).ThenBy(l => ShoppingDepartments.Rank(l.Department, order))
            .ThenBy(l => sort.KeyOf(l.Key))];
    }

    /// <summary>Most frequent known department of merged entries (first seen on a tie), else "other".</summary>
    private static string DepartmentOf(IEnumerable<ShoppingEntry> entries) =>
        entries
            .Select(e => ShoppingDepartments.Normalize(e.Department))
            .Where(d => d != ShoppingDepartments.Other)
            .GroupBy(d => d, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault() ?? ShoppingDepartments.Other;

    private static string FormatQuantity(IEnumerable<ShoppingEntry> entries)
    {
        var parts = entries
            .Where(e => e.Amount is > 0)
            .GroupBy(e => e.Unit ?? "", StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var sum = DAOlicious.Data.Portions.SumText(g.Sum(e => e.Amount!.Value), g.Key);
                return g.Key.Length == 0 ? sum : $"{sum} {g.First().Unit}";
            });
        return string.Join(" + ", parts);
    }

    private static string? Clean(string? unit) => string.IsNullOrWhiteSpace(unit) ? null : unit.Trim();

    private static List<string> Distinct(IEnumerable<string?> values) =>
        [.. values
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
}
