using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli;

/// <summary>
/// Testable core logic of the ingest CLI.
/// Takes a RecipeInputDto, maps it to a RecipeIngredient list,
/// calls RecipeScorer and returns a RecipeOutputDto.
/// No I/O, no stdin/stdout — that is Program.Main.
/// </summary>
/// <param name="profiles">Intolerance profiles (SIGHI + lactose table).</param>
/// <param name="substitutions">Curated substitutions.</param>
/// <param name="translate">
/// Knowledge-base names in other languages for a German display text (names.json);
/// null or a null result = German only. Stored with each flag so the runtime only picks.
/// </param>
/// <param name="nutrition">Nutrition per line (ADR 0031); null = no nutrition stored.</param>
/// <param name="doses">Content data for "small amounts are fine" (ADR 0028).</param>
/// <param name="seasons">Seasonal calendar (ADR 0039); null = no season stored.</param>
/// <param name="forRecipe">
/// The knowledge base for one recipe title and its portal categories (generic meat takes the
/// species they name, <see cref="RecipeTitleKnowledge"/>); null or a null result = the plain lookups.
/// </param>
/// <param name="measured">Measured histamine contents (ADR 0075); null = none stored.</param>
/// <param name="hardToFind">Hard-to-find ingredients (docs/features/hard-to-find.md); null = no finds stored.</param>
/// <param name="nameWithFood">Name of a substitute that keeps the food of its line (<see cref="KnowledgeBase.NameWithFood"/>); null = the plain names.</param>
public sealed class IngestProcessor(
    IIntoleranceProfileLookup profiles,
    ISubstitutionLookup substitutions,
    Func<string, IReadOnlyDictionary<string, string>?>? translate = null,
    NutritionCalculator? nutrition = null,
    ITraitDoseLookup? doses = null,
    SeasonCalendar? seasons = null,
    Func<string, IReadOnlyList<string>?, RecipeTitleKnowledge?>? forRecipe = null,
    IMeasuredHistamineLookup? measured = null,
    HardToFind? hardToFind = null,
    Func<string, string, string, SwapName?>? nameWithFood = null)
{
    private readonly RecipeScorer _scorer = new(profiles, substitutions, doses);

    /// <summary>The name the knowledge base shows for a food; spellings of one food share it.</summary>
    public string NameOf(string canonicalName) => profiles.DisplayName(canonicalName);

    /// <summary>
    /// Processes a recipe input DTO and returns the enriched output DTO.
    /// Deterministic: same input => same output.
    /// </summary>
    public RecipeOutputDto Process(RecipeInputDto input)
    {
        ArgumentNullException.ThrowIfNull(input);

        // 1. Map input ingredients to RecipeIngredient
        var ingredients = input.Ingredients
            .Select(l => input.FullLabel ? IngredientMapping.Map(l) with { RawText = TraitMatcher.WithOwnMarinade(l.CanonicalName, l.Raw) } : IngredientMapping.Map(l))
            .ToList();

        // 2. Collect all potentially problematic ingredients (person-independent).
        //    The per-person verdict is derived from these flags at runtime (VerdictRule).
        var scorer = ScorerFor(input);
        var collected = scorer.CollectFlags(ingredients, input.Servings);
        var nutritionResult = nutrition?.Calculate(
            [.. input.Ingredients.Select(l => new NutritionInputLine(l.LookupName, l.Amount is { } a ? (decimal)a : null, l.Unit, l.Raw))],
            collected);
        var candidates = WithNutritionGrams(collected, nutritionResult, input.Servings);

        // 3. Build the flags: ALL candidates, not only the default-relevant ones. A household's
        //    homemade recipes stand in for their lines (ADR 0073).
        var flags = candidates.ConvertAll(f => MapFlag(f, input.Ingredients));
        if (input.Homemade is { Count: > 0 } homemade)
        {
            (candidates, flags) = HomemadeOverlay.Apply(candidates, flags, input, homemade);
        }

        var mentioned = Mentioned(scorer, collected, candidates, input.Mentions ?? []);
        candidates = [.. candidates, .. mentioned.Select(m => m.Flag)];
        flags.AddRange(mentioned.Select(m => MapFlag(m.Flag, [m.Line]) with { NamedIn = m.NamedIn, AlsoNamed = m.OtherNames }));

        // 4. Default verdict (stored in the verdict column for index/legacy use), gaps included (ADR 0074)
        var assessment = KnowledgeGapRule.EvaluateRecipe(candidates, [IntoleranceSettings.Default]);

        // Ingredients, instructions and preparation times pass through unchanged —
        // the scorer only adds verdict/flags and never touches recipe metadata.
        return new RecipeOutputDto(
            Id: input.Id,
            Title: input.Title,
            SourceUrl: input.SourceUrl,
            Verdict: (int)assessment.Verdict,
            VerdictName: assessment.Verdict.ToString(),
            HasUnfixableCore: assessment.HasUnfixableCore,
            Ingredients: input.Ingredients,
            Flags: flags,
            Instructions: input.Instructions ?? [],
            PrepTimeMinutes: input.PrepTimeMinutes,
            CookTimeMinutes: input.CookTimeMinutes,
            RestTimeMinutes: input.RestTimeMinutes,
            TotalTimeMinutes: input.TotalTimeMinutes,
            Nutrition: Nutrition(nutritionResult))
        {
            UnknownIngredients = input.ReportUnknown ? UnknownNames(input.Ingredients) : null,
            Season = Season(ingredients, input.Ingredients),
            Finds = Finds(input.Ingredients),
        };
    }

    /// <summary>
    /// The foods only the steps or the title name that no line explains (ADR 0097), rated like lines. They
    /// come behind the lines' flags, whose positions the stored nutrition refers to. <paramref name="cooked"/> has the
    /// household's homemade recipes in place of the lines of <paramref name="bought"/>.
    /// </summary>
    private static List<MentionedFood> Mentioned(
        RecipeScorer scorer, IReadOnlyList<FlaggedIngredient> bought, IReadOnlyList<FlaggedIngredient> cooked, IReadOnlyList<MentionInputDto> mentions)
    {
        var found = new List<MentionedFood>();
        foreach (var mention in mentions)
        {
            var kind = Enum.Parse<MentionKind>(mention.Kind, ignoreCase: true);
            var lines = kind == MentionKind.Kind ? bought : cooked;
            var (line, flags) = Rate(scorer, mention);
            foreach (var flag in flags.Where(f => MentionedFoods.HasLoad(f) && !MentionedFoods.IsExplained(f, lines, kind, mention.Among)))
            {
                var stored = mention.NamedIn == "title" ? MentionedFoods.OnlyPossible(flag) : flag;
                // One food in two wordings is one flag: it is bought, replaced or left out once.
                var same = found.FindIndex(other => (mention.Food is { } food && other.Food == food) || MentionedFoods.IsSameFood(other.Flag, stored));
                // The step says for sure what the title only suggests.
                if (same >= 0 && found[same].NamedIn != mention.NamedIn)
                {
                    continue;
                }

                if (same >= 0 && MentionedFoods.SaysAsMuch(found[same].Flag, stored))
                {
                    found[same] = found[same].Also(mention.Listed);
                    continue;
                }

                if (same >= 0 && MentionedFoods.SaysAsMuch(stored, found[same].Flag))
                {
                    found[same] = (found[same] with { Line = line, Flag = stored }).Also(mention.Listed);
                    continue;
                }

                found.Add(new MentionedFood(line, mention.NamedIn, mention.Food, stored, mention.Listed is { } name ? [name] : []));
            }
        }

        return found;
    }

    /// <summary>One food only the steps or the title name.</summary>
    /// <param name="Line">The mention as the line it stands for.</param>
    /// <param name="NamedIn">"step" or "title".</param>
    /// <param name="Food">The key all its wordings share.</param>
    /// <param name="Flag">What it brings.</param>
    /// <param name="Names">Every word for it, as a list writes it.</param>
    private sealed record MentionedFood(
        IngredientInputDto Line, string NamedIn, string? Food, FlaggedIngredient Flag, IReadOnlyList<string> Names)
    {
        /// <summary>The words the flag's own names do not say; null = none.</summary>
        public IReadOnlyList<string>? OtherNames =>
            Names.Where(n => !Same(n, Line.CanonicalName) && !Same(n, Flag.DisplayName)).ToList() is { Count: > 0 } others ? others : null;

        public MentionedFood Also(string? name) =>
            name is null || Names.Any(n => Same(n, name)) ? this : this with { Names = [.. Names, name] };

        private static bool Same(string name, string? other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The mention as the line it stands for, under the name a list would give it ("erdnüsse" for "gehackten Erdnüssen"),
    /// which people's own words are compared with. A describing word stays where it changes the load ("glutenfreies Brot").
    /// </summary>
    private static (IngredientInputDto Line, IReadOnlyList<FlaggedIngredient> Flags) Rate(RecipeScorer scorer, MentionInputDto mention)
    {
        var line = mention.AsLine;
        var flags = scorer.CollectFlags([IngredientMapping.Map(line)]);
        if (mention.Listed is { Length: > 0 } listed)
        {
            var plain = line with { CanonicalName = listed };
            var plainFlags = scorer.CollectFlags([IngredientMapping.Map(plain with { Raw = listed })]);
            if (plainFlags.Select(f => f.Load).SequenceEqual(flags.Select(f => f.Load)))
            {
                (line, flags) = (plain, plainFlags);
            }
        }

        // A list's own name for the food ("Sahne (Rahm)") says more than the step's word.
        return (line, mention.Called is { Length: > 0 } called
            ? [.. flags.Select(f => string.Equals(f.DisplayName, line.CanonicalName, StringComparison.OrdinalIgnoreCase) ? f with { DisplayName = called } : f)]
            : flags);
    }

    private RecipeScorer ScorerFor(RecipeInputDto input)
    {
        var titled = forRecipe?.Invoke(input.Title, input.SourceCategories);
        return (input.FullLabel, titled) switch
        {
            (true, _) => new RecipeScorer(new LabelKnowledge(titled ?? profiles), titled ?? substitutions, doses),
            (false, { }) => new RecipeScorer(titled, titled, doses),
            _ => _scorer,
        };
    }

    /// <summary>
    /// Hard-to-find lines with their alternatives (docs/features/hard-to-find.md); null when there is
    /// none. Each alternative carries its own load as <c>remaining</c> (it replaces the whole line);
    /// one the lists do not know is left out, so an unrated food is never offered as fitting.
    /// </summary>
    private List<FindOutputDto>? Finds(IReadOnlyList<IngredientInputDto> lines)
    {
        if (hardToFind is null)
        {
            return null;
        }

        var finds = new List<FindOutputDto>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (hardToFind.Match(lines[i].CanonicalName, lines[i].Raw) is not { } entry)
            {
                continue;
            }

            List<SubstitutionOutputDto> alternatives = [.. entry.Alternatives.Select(Alternative).OfType<SubstitutionOutputDto>()];
            if (alternatives.Count > 0)
            {
                finds.Add(new FindOutputDto(i, entry.Key, entry.What.German, entry.What.Others, alternatives,
                    entry.Where?.German, entry.Where?.Others));
            }
        }

        return finds.Count == 0 ? null : finds;
    }

    private SubstitutionOutputDto? Alternative(HardToFindAlternative alternative)
    {
        var name = alternative.Name.German;
        if (profiles.GapOf(alternative.Canonical, name) != KnowledgeGap.None)
        {
            return null;
        }

        var load = profiles.LookupProfile(alternative.Canonical, name)?.ToLoad()
            ?? new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None);
        return new SubstitutionOutputDto(
            ToDisplay: name,
            Context: nameof(CookingContext.Any),
            Quality: alternative.Quality.ToString(),
            Note: alternative.Note?.German ?? string.Empty,
            Remaining: new LoadOutputDto(load.Histamine.ToString(), load.FreshnessDependent, load.Lactose.ToString(),
                TraitNames(load.Contains), TraitNames(load.MayContain)),
            ToDisplayNames: alternative.Name.Others,
            NoteNames: alternative.Note?.Others);
    }

    /// <summary>Month masks per region (ADR 0039); null when no line is seasonal anywhere.</summary>
    private Dictionary<string, SeasonOutputDto>? Season(IReadOnlyList<RecipeIngredient> lines, IReadOnlyList<IngredientInputDto> input)
    {
        if (seasons is null)
        {
            return null;
        }

        var result = new Dictionary<string, SeasonOutputDto>(StringComparer.Ordinal);
        foreach (var region in seasons.Regions)
        {
            // Canned, frozen, dried or spooned lines are never fresh produce, whatever their name.
            var masks = lines.Select((l, i) => SeasonCalendar.CanBeFresh(input[i].Unit, input[i].Raw)
                ? seasons.Lookup(region, l.CanonicalName)?.Fresh
                : null).ToList();
            if (masks.All(m => m is null))
            {
                continue;
            }

            var recipe = SeasonMask.ForRecipe(lines.Select((l, i) => (l.Role, masks[i])));
            var seasonal = masks
                .Select((m, i) => (Index: i, Mask: m))
                .Where(x => x.Mask is not null)
                .ToDictionary(x => x.Index.ToString(System.Globalization.CultureInfo.InvariantCulture), x => x.Mask!.Value, StringComparer.Ordinal);
            result[region] = new SeasonOutputDto(recipe, seasonal);
        }

        return result.Count == 0 ? null : result;
    }

    /// <summary>Nutrition per line for the stored column; its own axis, never part of the verdict.</summary>
    private static NutritionOutputDto? Nutrition(RecipeNutrition? result) =>
        result is null ? null : new NutritionOutputDto(
            RecipeNutrition.Version,
            result.Coverage,
            [.. result.Lines.Select(l => new NutritionLineOutputDto(
                l.Index, l.Grams, l.Values.ToArray(), l.Flag,
                l.Swaps is { } swaps ? [.. swaps.Select(s => s?.ToArray())] : null))],
            result.Skipped,
            result.Negligible,
            result.Scores is { } scores
                ? new NutritionScoresOutputDto(Score(scores.Original), Score(scores.Default), scores.DefaultPicks)
                : null);

    /// <summary>
    /// Grams per serving of each flag (docs/features/personal-thresholds.md rule 5): the nutrition table converts more units
    /// (volume through density, the food's own units) than the dose data, so its grams win where
    /// it counted the line; otherwise the scorer's mass and dose units stay.
    /// </summary>
    private static List<FlaggedIngredient> WithNutritionGrams(
        IReadOnlyList<FlaggedIngredient> flags, RecipeNutrition? result, int? servings) =>
        [.. flags.Select((flag, i) =>
            servings is > 0 && result?.Lines.FirstOrDefault(l => l.Flag == i) is { } line
                ? flag with { Grams = RecipeScorer.RoundGrams(line.Grams / servings.Value) }
                : flag)];

    private static DishScoreOutputDto Score(DishScore score) => new(
        score.NutriScore.ToString(),
        [.. PlateNames.Where(p => score.Plate.HasFlag(p.Part)).Select(p => p.Name)]);

    /// <summary>Stored names of the plate parts (contract, docs/data-contract.md).</summary>
    private static readonly (PlateParts Part, string Name)[] PlateNames =
        [(PlateParts.Vegetables, "vegetables"), (PlateParts.Protein, "protein"), (PlateParts.Starch, "starch")];

    /// <summary>
    /// Lines no rating list knows: the food itself is unknown, and it is no checked neutral food (ADR 0070),
    /// or its name does not say which food it is ("Gemüse"): on a label it can hide a tomato.
    /// A product answer stays "not sure" for them, so this never names fewer lines than lookup.
    /// </summary>
    private List<string> UnknownNames(IReadOnlyList<IngredientInputDto> lines) =>
        [.. lines
            .Where(l => profiles.GapOf(l.LookupName, l.Raw) switch
            {
                KnowledgeGap.None => false,
                // Also with a profile: of "panierte Jackfruitdinger" only the breading is known.
                KnowledgeGap.Unknown => true,
                KnowledgeGap.Histamine or KnowledgeGap.Allergens or KnowledgeGap.Unlabelled or _ =>
                    profiles.LookupProfile(l.LookupName, l.Raw) is null || profiles.LeavesFoodOpen(l.LookupName, l.Raw),
            })
            .Select(l => l.CanonicalName)
            .Distinct(StringComparer.Ordinal)];

    private IReadOnlyDictionary<string, string>? Translate(string text) =>
        translate is null || string.IsNullOrWhiteSpace(text) ? null : translate(text);

    private FlagOutputDto MapFlag(FlaggedIngredient flag, IReadOnlyList<IngredientInputDto> lines)
    {
        string[] raws = [.. lines.Where(l => l.CanonicalName == flag.CanonicalName).Select(l => l.Raw).Distinct(StringComparer.Ordinal)];
        var mechanisms = ExtractMechanismNames(flag.Mechanisms);

#pragma warning disable CA1308 // Normalisation to lowercase is intentional for JSON contract
        return new FlagOutputDto(
            DisplayName: flag.DisplayName,
            Role: flag.Role.ToString().ToLowerInvariant(),
            HistamineClass: flag.HistamineClass.ToString(),
            Mechanisms: mechanisms,
            FreshnessDependent: flag.FreshnessDependent,
            Lactose: flag.Lactose.ToString(),
            SuggestedSubstitution: flag.SuggestedSubstitution is { } sub ? MapSubstitution(sub, flag.DisplayName, raws) : null,
            Contains: TraitNames(flag.Contains),
            MayContain: TraitNames(flag.MayContain),
            Alternatives: [.. flag.Candidates.Select(s => MapSubstitution(s, flag.DisplayName, raws))],
            CanonicalName: flag.CanonicalName,
            DisplayNames: Translate(flag.DisplayName),
            Doses: DoseNames(flag.Doses),
            Grams: flag.Grams,
            Gap: flag.Gap == KnowledgeGap.None ? null : flag.Gap.ToString().ToLowerInvariant(),
            Heat: ((flag.Contains | flag.MayContain) & PollenKinds.Kinds) != FoodTraits.None ? flag.Heat.ToString().ToLowerInvariant() : null,
            HeatLabile: flag.HeatLabile == FoodTraits.None ? null : TraitNames(flag.HeatLabile),
            HistamineMeasured: Measured(flag.CanonicalName));
#pragma warning restore CA1308
    }

    private MeasuredHistamineOutputDto? Measured(string? canonicalName) =>
        measured is not null && !string.IsNullOrWhiteSpace(canonicalName) && measured.Lookup(canonicalName) is { } m
            ? new MeasuredHistamineOutputDto(m.Group, m.Source, m.Samples, m.Median, m.Mean, m.Max)
            : null;

    private SubstitutionOutputDto MapSubstitution(Substitution sub, string food, string[] raws)
    {
        var (name, names, shelvedAs) = NameOfSwap(sub, food, raws);
        return new(
            ToDisplay: name,
            Context: sub.Context.ToString(),
            Quality: sub.Quality.ToString(),
            Note: sub.Note,
            Remaining: sub.Remaining is { } r
                ? new LoadOutputDto(r.Histamine.ToString(), r.FreshnessDependent, r.Lactose.ToString(),
                    TraitNames(r.Contains), TraitNames(r.MayContain))
                : null,
            LabelCheck: sub.LabelCheck,
            ToDisplayNames: names,
            NoteNames: Translate(sub.Note),
            Product: sub.Product,
            ProductNames: sub.Product is { } product ? Translate(product) : null,
            Ratio: sub.Ratio,
            Units: sub.Units.Count == 0 ? null : [.. sub.Units.Select(u => new UnitSwapOutputDto(u.From, u.Per, u.Amount, u.Unit))],
            Cooks: sub.Cooks,
            CookedAway: sub.CookedAway == FoodTraits.None ? null : TraitNames(sub.CookedAway),
            ShelvedAs: shelvedAs);
    }

    /// <summary>
    /// The substitute's name, with the food in it where it changes only the dough or the coating. Other languages put the food
    /// behind the plain name, in German when it has no translation, as the line itself is shown then. Never in brackets: the
    /// adapted steps and the pantry leave out what stands in brackets.
    /// </summary>
    private (string Name, IReadOnlyDictionary<string, string>? Others, string? ShelvedAs) NameOfSwap(Substitution sub, string food, string[] raws)
    {
        var plain = Translate(sub.ToDisplay);
        // Flags are linked to their line by its name only, so lines that share it have to agree.
        SwapName?[] all = nameWithFood is null || sub.LabelCheck ? [] : [.. raws.Select(raw => nameWithFood(sub.ToDisplay, food, raw)).Distinct()];
        if (all is not [{ } named])
        {
            return (sub.ToDisplay, plain, null);
        }

        // "Huhn (frisch)" has a translation of its own, "Huhn" alone has none.
        var foods = Translate(named.Food)
            ?? (food.StartsWith(named.Food + " (", StringComparison.OrdinalIgnoreCase) ? Translate(food) : null);
        return (named.German,
            plain?.ToDictionary(p => p.Key, p => $"{p.Value}: {WithoutBracket(foods?.GetValueOrDefault(p.Key) ?? named.Food)}", StringComparer.Ordinal),
            named.ShelvedAs);
    }

    private static string WithoutBracket(string name) => name.Split(" (", 2)[0];

    /// <summary>Amount class per trait (ADR 0028), lower case; null = none decided (left out of the JSON).</summary>
#pragma warning disable CA1308 // lower case is the JSON contract
    internal static Dictionary<string, string>? DoseNames(IReadOnlyDictionary<FoodTraits, DoseClass>? doses) =>
        doses is { Count: > 0 }
            ? doses.OrderBy(d => d.Key).ToDictionary(d => d.Key.ToString(), d => d.Value.ToString().ToLowerInvariant())
            : null;
#pragma warning restore CA1308

    /// <summary>Names of the set trait flags (stable contract: enum names).</summary>
    internal static List<string> TraitNames(FoodTraits traits) =>
        [.. Enum.GetValues<FoodTraits>().Where(t => t != FoodTraits.None && traits.HasFlag(t)).Select(t => t.ToString())];

    /// <summary>
    /// Decomposes a HistamineMechanisms flags value into a list of set enum names.
    /// </summary>
    private static List<string> ExtractMechanismNames(HistamineMechanisms mechanisms)
    {
        if (mechanisms == HistamineMechanisms.None)
        {
            return [];
        }

        var result = new List<string>();
        foreach (HistamineMechanisms value in Enum.GetValues<HistamineMechanisms>())
        {
            if (value != HistamineMechanisms.None && mechanisms.HasFlag(value))
            {
                result.Add(value.ToString());
            }
        }

        return result;
    }
}
