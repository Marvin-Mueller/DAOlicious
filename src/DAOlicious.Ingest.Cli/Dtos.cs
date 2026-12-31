using System.Text.Json.Serialization;

namespace DAOlicious.Ingest.Cli;

// ---------------------------------------------------------------------------
// Input DTOs — Python writes, C# reads
// ---------------------------------------------------------------------------

/// <summary>
/// Input DTO for a recipe (JSON written by Python).
/// Matches exactly the contract from the task description.
/// </summary>
public sealed record RecipeInputDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("source_url")] string SourceUrl,
    [property: JsonPropertyName("ingredients")] IReadOnlyList<IngredientInputDto> Ingredients,
    [property: JsonPropertyName("instructions")] IReadOnlyList<string>? Instructions = null,
    // Portions the amounts are for: the dose per serving needs them (ADR 0028); null = unknown.
    [property: JsonPropertyName("servings")] int? Servings = null,
    [property: JsonPropertyName("prep_time_minutes")] int? PrepTimeMinutes = null,
    [property: JsonPropertyName("cook_time_minutes")] int? CookTimeMinutes = null,
    [property: JsonPropertyName("rest_time_minutes")] int? RestTimeMinutes = null,
    [property: JsonPropertyName("total_time_minutes")] int? TotalTimeMinutes = null)
{
    /// <summary>The portal's own categories and keywords ("Geflügel"); they settle a generic cut's species when the title names none.</summary>
    [JsonPropertyName("source_categories")]
    public IReadOnlyList<string>? SourceCategories { get; init; }

    /// <summary>true = name the lines the knowledge base does not know (products, ADR 0032).</summary>
    [JsonPropertyName("report_unknown")]
    public bool ReportUnknown { get; init; }

    /// <summary>true = the lines are the full ingredient list of a product, so a marinade named in one is made of the others and a flavouring holds no unnamed allergen.</summary>
    [JsonPropertyName("full_label")]
    public bool FullLabel { get; init; }

    /// <summary>
    /// The household's homemade recipes for ingredients of this recipe (ADR 0073); the output's
    /// flags and verdict are then the household's overlay. Null for an ordinary rating.
    /// </summary>
    [JsonPropertyName("homemade")]
    public IReadOnlyList<HomemadeInputDto>? Homemade { get; init; }

    /// <summary>Foods only the steps or the title name (<c>mentioned_foods.py</c>, ADR 0097); null = none.</summary>
    [JsonPropertyName("mentions")]
    public IReadOnlyList<MentionInputDto>? Mentions { get; init; }
}

/// <summary>
/// A homemade recipe standing in for every line of <c>canonical_name</c> (ADR 0073): its stored
/// flags, its servings and, when its yield text names one, what it makes ("1 l").
/// </summary>
public sealed record HomemadeInputDto(
    [property: JsonPropertyName("canonical_name")] string CanonicalName,
    [property: JsonPropertyName("recipe_id")] string RecipeId,
    [property: JsonPropertyName("flags")] IReadOnlyList<FlagOutputDto> Flags,
    [property: JsonPropertyName("servings")] int? Servings = null,
    [property: JsonPropertyName("yield_amount")] decimal? YieldAmount = null,
    [property: JsonPropertyName("yield_unit")] string? YieldUnit = null);

/// <summary>
/// An ingredient in the input DTO.
/// amount and unit may be null (BRIEF contract).
/// context is optional (any | searing | baking | raw_topping | sauce); missing = any.
/// heat is optional (heated | raw | unknown, ADR 0071); missing = unknown.
/// rated_as is optional: the food the recipe makes of a name with two meanings; missing = canonical_name.
/// </summary>
public sealed record IngredientInputDto(
    [property: JsonPropertyName("raw")] string Raw,
    [property: JsonPropertyName("canonical_name")] string CanonicalName,
    [property: JsonPropertyName("amount")] double? Amount,
    [property: JsonPropertyName("unit")] string? Unit,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("context")] string? Context = null,
    [property: JsonPropertyName("heat")] string? Heat = null,
    [property: JsonPropertyName("rated_as"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RatedAs = null)
{
    /// <summary>The name to look the food up by.</summary>
    [JsonIgnore]
    public string LookupName => string.IsNullOrWhiteSpace(RatedAs) ? CanonicalName : RatedAs;
}

/// <summary>
/// A food a step or the title names and no line has by name (ADR 0097): rated like a line of its own when
/// the lines do not explain it (<see cref="DAOlicious.Domain.MentionedFoods"/>).
/// </summary>
/// <param name="NamedIn">"step" or "title".</param>
/// <param name="Kind">"food", "part" or "kind" (<see cref="DAOlicious.Domain.MentionKind"/>).</param>
/// <param name="Called">The name as a list writes it, for people ("Erdnüsse" for "mit gehackten Erdnüssen").</param>
/// <param name="Listed">The same as a canonical name, without the describing words; null for a choice of two foods.</param>
/// <param name="Food">One key for every wording of the same food.</param>
/// <param name="Among">Canonical names of the only lines a "kind" can mean; null = all of them.</param>
public sealed record MentionInputDto(
    [property: JsonPropertyName("raw")] string Raw,
    [property: JsonPropertyName("canonical_name")] string CanonicalName,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("named_in")] string NamedIn,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("context")] string? Context = null,
    [property: JsonPropertyName("heat")] string? Heat = null,
    [property: JsonPropertyName("called")] string? Called = null,
    [property: JsonPropertyName("listed")] string? Listed = null,
    [property: JsonPropertyName("food")] string? Food = null,
    [property: JsonPropertyName("among")] IReadOnlyList<string>? Among = null)
{
    /// <summary>The mention as the line it stands for; a step seldom gives the whole amount, so it has none.</summary>
    [JsonIgnore]
    public IngredientInputDto AsLine => new(Raw, CanonicalName, null, null, Role, Context, Heat);
}

// ---------------------------------------------------------------------------
// Output DTOs — C# writes, Python/DB reads
// ---------------------------------------------------------------------------

/// <summary>
/// Enriched recipe DTO for the DB.
/// Contains all input fields plus Verdict + Flags.
/// Verdict/HasUnfixableCore are for <c>IntoleranceSettings.Default</c>; Flags holds every
/// potentially problematic ingredient so the runtime can evaluate per person.
/// </summary>
public sealed record RecipeOutputDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("source_url")] string SourceUrl,
    [property: JsonPropertyName("verdict")] int Verdict,
    [property: JsonPropertyName("verdict_name")] string VerdictName,
    [property: JsonPropertyName("has_unfixable_core")] bool HasUnfixableCore,
    [property: JsonPropertyName("ingredients")] IReadOnlyList<IngredientInputDto> Ingredients,
    [property: JsonPropertyName("flags")] IReadOnlyList<FlagOutputDto> Flags,
    [property: JsonPropertyName("instructions")] IReadOnlyList<string> Instructions,
    [property: JsonPropertyName("prep_time_minutes")] int? PrepTimeMinutes = null,
    [property: JsonPropertyName("cook_time_minutes")] int? CookTimeMinutes = null,
    [property: JsonPropertyName("rest_time_minutes")] int? RestTimeMinutes = null,
    [property: JsonPropertyName("total_time_minutes")] int? TotalTimeMinutes = null,
    [property: JsonPropertyName("flags_version")] int FlagsVersion = RecipeOutputDto.CurrentFlagsVersion,
    // Nutrition per line (ADR 0031), stored in its own column nutrition_json; null = not computed.
    [property: JsonPropertyName("nutrition"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NutritionOutputDto? Nutrition = null)
{
    /// <summary>
    /// Canonical names the knowledge base does not know at all, in input order, only when the
    /// input asked for them (<c>report_unknown</c>, products: ADR 0032). Left out otherwise, so
    /// recipe output keeps its former JSON.
    /// </summary>
    [JsonPropertyName("unknown_ingredients"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? UnknownIngredients { get; init; }

    /// <summary>
    /// Month masks per region (ADR 0039), stored in its own column season_json; left out when
    /// the recipe has no seasonal line or no calendar was given.
    /// </summary>
    [JsonPropertyName("season"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, SeasonOutputDto>? Season { get; init; }

    /// <summary>
    /// Hard-to-find lines with what they are and alternatives rated by their own load
    /// (finds_json, docs/features/hard-to-find.md); null when no line is hard to find.
    /// </summary>
    [JsonPropertyName("finds"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FindOutputDto>? Finds { get; init; }

    /// <summary>
    /// 2 = flags hold every potentially problematic ingredient (per-person evaluation);
    /// 3 = each flag also names its recipe line (canonical_name, used by the shopping list);
    /// 4 = flags carry food traits and all substitution candidates with their remaining load (ADR 0007);
    /// 5 = flags carry the amount class per dose-sensitive trait (<c>doses</c>, ADR 0028);
    /// 6 = flags carry the grams of the food per serving (<c>grams</c>, docs/features/personal-thresholds.md);
    /// 7 = lines a rating list does not know are flags too, with <c>gap</c> (ADR 0070);
    /// 8 = flags carry the heat state of pollen lines (ADR 0071);
    /// 9 = a flag carried from a household's homemade recipe names it in <c>via</c> (ADR 0073);
    /// 10 = <c>gap</c> also says when nobody checked the allergens of a line (<c>allergens</c>, ADR 0070);
    /// 11 = gluten flags say whether the grain is rye (trait <c>Rye</c>);
    /// 12 = foods only the steps or the title name are flags too, with <c>named_in</c> (ADR 0097).
    /// </summary>
    public const int CurrentFlagsVersion = 12;
}

/// <summary>
/// Flag DTO for a problematic ingredient.
/// HistamineClass and Role as strings (contract: human-readable JSON).
/// Mechanisms as list of string names of set flags.
/// </summary>
public sealed record FlagOutputDto(
    [property: JsonPropertyName("display_name")] string DisplayName,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("histamine_class")] string HistamineClass,
    [property: JsonPropertyName("mechanisms")] IReadOnlyList<string> Mechanisms,
    [property: JsonPropertyName("freshness_dependent")] bool FreshnessDependent,
    [property: JsonPropertyName("lactose")] string Lactose,
    [property: JsonPropertyName("suggested_substitution")] SubstitutionOutputDto? SuggestedSubstitution,
    [property: JsonPropertyName("contains")] IReadOnlyList<string>? Contains = null,
    [property: JsonPropertyName("may_contain")] IReadOnlyList<string>? MayContain = null,
    [property: JsonPropertyName("alternatives")] IReadOnlyList<SubstitutionOutputDto>? Alternatives = null,
    [property: JsonPropertyName("canonical_name")] string? CanonicalName = null,

    [property: JsonPropertyName("display_names")] IReadOnlyDictionary<string, string>? DisplayNames = null,
    // Amount class per dose-sensitive trait ("Fructose": "small"); left out when none was decided.
    [property: JsonPropertyName("doses"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, string>? Doses = null,
    // Grams of the food per serving (docs/features/personal-thresholds.md); left out when they cannot be known.
    [property: JsonPropertyName("grams"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    decimal? Grams = null,
    // Which rating lists do not know the line: "unknown", "histamine", "allergens" or, on a full label, "unlabelled" (ADR 0070); left out when all do.
    [property: JsonPropertyName("gap"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Gap = null,
    // Raw or heated on the plate (ADR 0071): "heated", "raw" or "unknown"; only on a line with a pollen kind.
    [property: JsonPropertyName("heat"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Heat = null,
    // Pollen kinds of the line cooking removes ("BirchPollenFoods"); left out when none.
    [property: JsonPropertyName("heat_labile"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? HeatLabile = null,
    // Measured histamine content of the food group (ADR 0075); detail only, left out when none is known.
    [property: JsonPropertyName("histamine_measured"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    MeasuredHistamineOutputDto? HistamineMeasured = null,
    // The household's homemade recipe this flag was carried from (ADR 0073, flags_version 9); left out otherwise.
    [property: JsonPropertyName("via"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Via = null,
    // "step" or "title" for a food no line has (ADR 0097, flags_version 12); left out for a line.
    [property: JsonPropertyName("named_in"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? NamedIn = null,
    // The other words the steps have for that food ("erdnusskerne"), so the adapted steps find each.
    [property: JsonPropertyName("also_named"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? AlsoNamed = null);

/// <summary>Measured histamine content in mg/kg (ADR 0075); <c>median</c> null when the source gives none.</summary>
public sealed record MeasuredHistamineOutputDto(
    [property: JsonPropertyName("group")] string Group,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("samples")] int Samples,
    [property: JsonPropertyName("median"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Median,
    [property: JsonPropertyName("mean")] decimal Mean,
    [property: JsonPropertyName("max")] decimal Max);

/// <summary>
/// Substitution DTO for the output. <c>remaining</c> is the load the substitute still carries
/// (null = legacy, solves everything); <c>label_check</c> marks "same product, check the label".
/// </summary>
public sealed record SubstitutionOutputDto(
    [property: JsonPropertyName("to_display")] string ToDisplay,
    [property: JsonPropertyName("context")] string Context,
    [property: JsonPropertyName("quality")] string Quality,
    [property: JsonPropertyName("note")] string Note,
    [property: JsonPropertyName("remaining")] LoadOutputDto? Remaining = null,
    [property: JsonPropertyName("label_check")] bool LabelCheck = false,
    [property: JsonPropertyName("to_display_names")] IReadOnlyDictionary<string, string>? ToDisplayNames = null,
    [property: JsonPropertyName("note_names")] IReadOnlyDictionary<string, string>? NoteNames = null,
    // Optional and new: left out when empty, so rows without a hint keep their former JSON.
    [property: JsonPropertyName("product"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Product = null,
    [property: JsonPropertyName("product_names"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, string>? ProductNames = null,
    // Amount of the substitute per amount of the original; left out for 1:1 (ADR 0034).
    [property: JsonPropertyName("ratio"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Ratio = null,
    // The substitute in its own unit for originals in given units; left out when there is none.
    [property: JsonPropertyName("units"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<UnitSwapOutputDto>? Units = null,
    // The same food, cooked (docs/features/pollen-food-fit.md point 6); left out when false.
    [property: JsonPropertyName("cooks"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Cooks = false,
    // Pollen kinds of "remaining" cooking took away on a heated line (ADR 0071); left out when none.
    [property: JsonPropertyName("cooked_away"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? CookedAway = null,
    // What stands on the shelf when the shown name also holds the food of the line: "Glutenfreier Kuchen" for
    // "Glutenfreier Kuchen mit Äpfeln", which is not next to the apples. Read by the Python side only.
    [property: JsonPropertyName("shelved_as"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ShelvedAs = null);

/// <summary>"6 Blatt" of the original take "0.75 TL" of the substitute (<c>per</c> from-units → <c>amount</c> unit).</summary>
public sealed record UnitSwapOutputDto(
    [property: JsonPropertyName("from")] IReadOnlyList<string> From,
    [property: JsonPropertyName("per")] double Per,
    [property: JsonPropertyName("amount")] double Amount,
    [property: JsonPropertyName("unit")] string Unit);

/// <summary>Load on every axis (histamine, lactose, traits) — persisted for substitutes.</summary>
public sealed record LoadOutputDto(
    [property: JsonPropertyName("histamine_class")] string HistamineClass,
    [property: JsonPropertyName("freshness_dependent")] bool FreshnessDependent,
    [property: JsonPropertyName("lactose")] string Lactose,
    [property: JsonPropertyName("contains")] IReadOnlyList<string> Contains,
    [property: JsonPropertyName("may_contain")] IReadOnlyList<string> MayContain);

/// <summary>
/// Nutrition of a recipe, version 2 of <c>nutrition_json</c> (ADR 0031; v2 adds calcium): values for the recipe's
/// own servings (the runtime divides by the <c>servings</c> column), coverage = counted lines /
/// lines that are not negligible.
/// </summary>
public sealed record NutritionOutputDto(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("coverage")] decimal Coverage,
    [property: JsonPropertyName("lines")] IReadOnlyList<NutritionLineOutputDto> Lines,
    [property: JsonPropertyName("skipped")] IReadOnlyList<int> Skipped,
    [property: JsonPropertyName("negligible")] IReadOnlyList<int> Negligible,
    [property: JsonPropertyName("scores"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NutritionScoresOutputDto? Scores = null);

/// <summary>
/// Scores at ingest (ADR 0031, point 6): for the original and for the default
/// substitution; <c>picks</c> = candidate index per flag for the default settings (null = original).
/// Missing when a line that is not negligible was not counted (coverage below 1).
/// </summary>
public sealed record NutritionScoresOutputDto(
    [property: JsonPropertyName("original")] DishScoreOutputDto Original,
    [property: JsonPropertyName("default")] DishScoreOutputDto Default,
    [property: JsonPropertyName("picks")] IReadOnlyList<int?> Picks);

/// <summary>Nutri-Score letter (2023 method, "A"–"E") and the balanced-plate parts present ("vegetables", "protein", "starch").</summary>
public sealed record DishScoreOutputDto(
    [property: JsonPropertyName("nutri")] string Nutri,
    [property: JsonPropertyName("plate")] IReadOnlyList<string> Plate);

/// <summary>
/// A counted line: index into the ingredients, grams, the eight values (kcal, fat, saturates,
/// carbohydrate, sugars, fibre, protein, salt) and calcium in mg as a ninth when the food table
/// has it (v2). A flagged line names its flag and one vector per
/// candidate in the flag's <c>alternatives</c> order (null = that substitute is not counted).
/// </summary>
public sealed record NutritionLineOutputDto(
    [property: JsonPropertyName("i")] int Index,
    [property: JsonPropertyName("g")] decimal Grams,
    [property: JsonPropertyName("n")] IReadOnlyList<decimal> Values,
    [property: JsonPropertyName("flag"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Flag = null,
    [property: JsonPropertyName("swaps"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<IReadOnlyList<decimal>?>? Swaps = null);

/// <summary>
/// Season of a recipe in one region (ADR 0039): month masks, bit 0 = January.
/// <c>recipe</c> is left out when no defining line is seasonal (neutral); <c>lines</c> holds
/// only seasonal lines, keyed by line index.
/// </summary>
public sealed record SeasonOutputDto(
    [property: JsonPropertyName("recipe"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Recipe,
    [property: JsonPropertyName("lines")] IReadOnlyDictionary<string, int> Lines);

/// <summary>
/// A hard-to-find recipe line (finds_json, docs/features/hard-to-find.md): what it is, where it is
/// sold and what to take instead. Each alternative carries its own load in <c>remaining</c>, so the
/// runtime shows only those that fit "Today for".
/// </summary>
public sealed record FindOutputDto(
    [property: JsonPropertyName("line")] int Line,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("what")] string What,
    [property: JsonPropertyName("what_names")] IReadOnlyDictionary<string, string>? WhatNames,
    [property: JsonPropertyName("alternatives")] IReadOnlyList<SubstitutionOutputDto> Alternatives,
    [property: JsonPropertyName("where"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Where = null,
    [property: JsonPropertyName("where_names"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string>? WhereNames = null);
