using System.Globalization;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>A person the shopping list is built for (name for the "for …" hint, settings for the rule).</summary>
public sealed record ShoppingPerson(string Name, IntoleranceSettings Settings);

/// <summary>
/// One stored entry of the shopping list: either a recipe line (already swapped for the
/// audience it was added for) or an own entry without recipe.
/// </summary>
/// <param name="Id">Stable id of the entry.</param>
/// <param name="Name">What to buy (the substitute when one was chosen).</param>
/// <param name="Amount">Amount from the recipe line, if known.</param>
/// <param name="Unit">Unit from the recipe line, if known.</param>
/// <param name="Replaces">Original ingredient when <paramref name="Name"/> is a substitute.</param>
/// <param name="ForPeople">People for whom the original is a problem (transparency: "for Robin").</param>
/// <param name="NoSubstituteKnown">The original is a problem for someone and no substitute is known.</param>
/// <param name="RecipeId">Recipe the entry comes from; null for own entries.</param>
/// <param name="RecipeTitle">Title of that recipe.</param>
/// <param name="Done">Ticked off.</param>
/// <param name="Batch">
/// What put the entry on the list: null for a single recipe, <c>week:&lt;monday&gt;</c> for a
/// week of the plan. Adding again replaces only entries of the same origin (see the store).
/// </param>
/// <param name="FromOldRating">
/// The recipe had an old rating (flags without line link or without per-person data) when it
/// was added: substitutes can be missing or a line can appear twice until it is re-rated.
/// </param>
/// <param name="AddedBy">Name of the signed-in account that put it on the list (display only, ADR 0015).</param>
/// <param name="Portions">
/// Portions the amounts were scaled to when the recipe was added (people + guests); null when
/// the recipe's portions are unknown and its own amounts were taken.
/// </param>
/// <param name="Department">
/// Store department of what is bought (<see cref="ShoppingDepartments"/>), from the ingest; for own
/// entries the one picked or guessed when adding. Null for entries added before departments
/// existed and own entries without a known one (shown under "other").
/// </param>
/// <param name="Hint">What to look for when buying the substitute (knowledge base); null = none.</param>
/// <param name="FreshOn">
/// Cooking day from the week plan when the line is freshness-dependent fish or meat (stored flag)
/// and the meal's party has someone histamine-sensitive: buy it on that day or frozen. Null otherwise.
/// </param>
/// <param name="Basic">Usually at home (stamped at ingest, docs/features/budget.md): left out of the shopping cost.
/// Never set for a substitute, which is bought on purpose.</param>
/// <param name="MarketId">Favourite market the line is bought at (48b, docs/features/multi-market-trip.md); null = anywhere.
/// All entries of one merged line share it.</param>
public sealed record ShoppingEntry(
    string Id,
    string Name,
    double? Amount,
    string? Unit,
    string? Replaces,
    IReadOnlyList<string> ForPeople,
    bool NoSubstituteKnown,
    string? RecipeId,
    string? RecipeTitle,
    bool Done,
    bool FromOldRating = false,
    string? AddedBy = null,
    string? Batch = null,
    int? Portions = null,
    string? Department = null,
    string? Hint = null,
    DateOnly? FreshOn = null,
    bool Basic = false,
    string? MarketId = null);

/// <summary>Entries with the same name merged into one line of the list.</summary>
/// <param name="Key">Merge key (normalised name), used to tick the line off.</param>
/// <param name="Name">Display name.</param>
/// <param name="Quantity">Summed amounts per unit ("800 g + 2 Stück"), empty when none are known.</param>
/// <param name="Replaces">Originals this line stands in for.</param>
/// <param name="ForPeople">People the swap or warning is for.</param>
/// <param name="NoSubstituteKnown">At least one entry has no known substitute.</param>
/// <param name="Recipes">Titles of the recipes the line comes from.</param>
/// <param name="Done">All merged entries are ticked off.</param>
/// <param name="AddedBy">Who put the entries on the list (accounts, display only).</param>
/// <param name="Department">Store department of the line (a known key, <see cref="ShoppingDepartments.Other"/> when none is known).</param>
/// <param name="Hints">What to look for when buying it (product hints of the substitutes, no duplicates).</param>
/// <param name="FreshOn">Planned cooking days of open entries that want it bought fresh (earliest first).</param>
/// <param name="MarketId">Market the line is bought at (48b); null = anywhere.</param>
public sealed record ShoppingLine(
    string Key,
    string Name,
    string Quantity,
    IReadOnlyList<string> Replaces,
    IReadOnlyList<string> ForPeople,
    bool NoSubstituteKnown,
    IReadOnlyList<string> Recipes,
    bool Done,
    IReadOnlyList<string>? AddedBy = null,
    string Department = ShoppingDepartments.Other,
    IReadOnlyList<string>? Hints = null,
    IReadOnlyList<DateOnly>? FreshOn = null,
    string? MarketId = null);

/// <summary>
/// Pure shopping-list logic on the runtime path: turns a stored recipe into list entries for
/// the chosen people and merges entries for display. Only compares persisted flags with the
/// people's settings (<see cref="VerdictRule"/>); no knowledge-base lookup, no scoring.
/// </summary>
public static class ShoppingList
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
    /// audience is histamine-sensitive.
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

        foreach (var line in recipe.Ingredients)
        {
            var flagIndex = unusedFlags.FindIndex(f => BelongsTo(f.Dto, line));
            var entry = new ShoppingEntry(
                newId(), NameOf(line), DAOlicious.Data.Portions.Scale(line.Amount, Clean(line.Unit), factor), Clean(line.Unit), null, [], false,
                recipe.Id, recipe.Title, Done: false, FromOldRating: recipe.HasLegacyFlags, Portions: scaledTo,
                Department: line.Department, Basic: line.Basic);

            if (flagIndex >= 0)
            {
                var (dto, domain) = unusedFlags[flagIndex];
                // A substitute used in another amount (ratio, ADR 0034) or its own unit is bought
                // that way, scaled in one go like the adapted line on the recipe page.
                (double? Amount, string? Unit) AmountAt(SubstitutionDto chosen)
                {
                    var measure = chosen.MeasureFor(Clean(line.Unit));
                    return (DAOlicious.Data.Portions.Scale(line.Amount, measure.Unit, factor * measure.Ratio), measure.Unit);
                }

                entries.AddRange(Apply(entry with { FreshOn = FreshOn(dto) }, dto, domain, audience, newId, AmountAt));
                unusedFlags.RemoveAt(flagIndex);
            }
            else
            {
                entries.Add(entry);
            }
        }

        // Safety net: a flag without a matching line still reaches the list when it matters.
        foreach (var (dto, domain) in unusedFlags)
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
    /// </summary>
    public static IReadOnlyList<ShoppingLine> Merge(IEnumerable<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        return [.. entries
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

    /// <summary>Merge key of a name: trimmed, single spaces, upper case.</summary>
    public static string KeyOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToUpperInvariant();
    }

    /// <summary>
    /// Flag and line match by canonical name. Old rows without it fall back to the display name
    /// without its SIGHI suffix ("Sahne (Rahm)" → "sahne"); what still does not match is caught
    /// by the safety net in <see cref="FromRecipe"/>.
    /// </summary>
    private static bool BelongsTo(FlaggedIngredientDto flag, RecipeIngredientDto line)
    {
        if (string.IsNullOrWhiteSpace(line.CanonicalName))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(flag.CanonicalName))
        {
            return string.Equals(flag.CanonicalName, line.CanonicalName, StringComparison.OrdinalIgnoreCase);
        }

        var display = flag.DisplayName ?? "";
        var paren = display.IndexOf('(', StringComparison.Ordinal);
        var stem = (paren > 0 ? display[..paren] : display).Trim();
        return string.Equals(display.Trim(), line.CanonicalName.Trim(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(stem, line.CanonicalName.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// What a line is, without amount, in the recipe's own wording (also used for "not counted"
    /// in the nutrition note); the SIGHI name only appears in "instead of …".
    /// </summary>
    public static string NameOf(RecipeIngredientDto line)
    {
        ArgumentNullException.ThrowIfNull(line);
        // The recipe's own wording ("Zucchini") is more precise than a generic canonical name.
        var name = string.IsNullOrWhiteSpace(line.Item) ? WithoutQuantity(line.RawText, line.Unit, line.Amount is not null) : line.Item.Trim();
        if (name.Length == 0)
        {
            name = line.CanonicalName.Trim();
        }

        return name.Length == 0 ? name : char.ToUpper(name[0], CultureInfo.GetCultureInfo("de-CH")) + name[1..];
    }

    /// <summary>"800 g Kartoffeln" → "Kartoffeln", "1 Prise Muskat" → "Muskat", "1 kg Kartoffeln" stored as 1000 g → "Kartoffeln" (amount and unit stay separate fields).</summary>
    private static string WithoutQuantity(string raw, string? unit, bool hasAmount)
    {
        var tokens = (raw ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var start = 0;
        while (start < tokens.Length && tokens[start].Any(c => char.IsDigit(c) || c is '½' or '¼' or '¾'))
        {
            start++;
        }

        // The stored unit may be normalised ("1 kg" is stored as 1000 g), so any known unit word
        // right after the amount goes, not only the stored one. Without a stored amount the
        // word stays ("Prise Muskat"): it is then the only quantity the list shows.
        if (start > 0 && start < tokens.Length
            && ((hasAmount && IsWrittenUnit(tokens[start].TrimEnd('.'), unit))
                || (!string.IsNullOrWhiteSpace(unit)
                    && string.Equals(tokens[start].TrimEnd('.'), unit.Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase))))
        {
            start++;
        }

        return string.Join(' ', tokens.Skip(start));
    }

    /// <summary>
    /// Unit words the ingest recognises after an amount (<c>_UNIT_PATTERNS</c> in
    /// <c>ingest/daolicious_ingest/parse_ingredients.py</c>), in the forms a recipe writes them.
    /// <c>ingest/tests/test_unit_words_sync.py</c> fails when the two lists drift apart.
    /// </summary>
    private static readonly HashSet<string> UnitWords = new(
    [
        "kg", "g", "ml", "dl", "cl", "l", "Liter", "Litern", "EL", "Esslöffel", "Essloffel", "TL", "Teelöffel", "Teeloffel",
        "Dose", "Dosen", "Prise", "Prisen", "Packung", "Packungen", "Pack", "Packs", "Pck", "Päckchen", "Päckli", "Paeckli", "Briefchen", "Becher", "Bund", "Kistchen", "Kistli",
        "Schale", "Schalen", "Schälchen", "Schaelchen",
        "Zweig", "Zweige", "Zweiglein", "Zweig/e",
        "Msp", "Messerspitze", "Messerspitzen", "Kugel", "Kugeln", "Stange", "Stangen", "Stängel", "Stiel", "Stiele",
        "Tasse", "Tassen", "Tüte", "Tüten", "Beutel", "Flasche", "Flaschen", "Knolle", "Knollen", "Kopf", "Köpfe",
        "Würfel", "Rolle", "Rollen", "Blatt", "Tropfen", "Scheibe", "Scheiben", "Tranche", "Tranchen", "cm", "Stück", "Stk", "Zehe", "Zehen",
        "Handvoll", "Glas", "Gl", "Schuss", "Spritzer",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A unit word after the amount. Without its stored unit, "Schale" is peel ("1 Schale einer
    /// Zitrone") and "Pack" is part of the cabbage ("1 Pack Choi").
    /// </summary>
    private static bool IsWrittenUnit(string token, string? unit) =>
        UnitWords.Contains(token)
        && (token.StartsWith("Schale", StringComparison.OrdinalIgnoreCase)
            ? string.Equals(unit?.Trim(), "schale", StringComparison.OrdinalIgnoreCase)
            : !IsPack(token) || string.Equals(unit?.Trim(), "packung", StringComparison.OrdinalIgnoreCase));

    private static bool IsPack(string token) =>
        token.Equals("Pack", StringComparison.OrdinalIgnoreCase) || token.Equals("Packs", StringComparison.OrdinalIgnoreCase);

    private static string FormatQuantity(IEnumerable<ShoppingEntry> entries)
    {
        var parts = entries
            .Where(e => e.Amount is > 0)
            .GroupBy(e => e.Unit ?? "", StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var sum = g.Sum(e => e.Amount!.Value).ToString("0.##", CultureInfo.GetCultureInfo("de-CH"));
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
