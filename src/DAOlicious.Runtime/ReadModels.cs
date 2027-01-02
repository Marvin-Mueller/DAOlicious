using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Data;

// ---------------------------------------------------------------------------
// Read models for the runtime path — lean, denormalised, never written to
// ---------------------------------------------------------------------------

/// <summary>
/// List view: all fields for cards/rows plus a short justification summary.
/// </summary>
public sealed record RecipeListItem(
    string Id,
    string Title,
    string SourceUrl,
    Verdict Verdict,
    bool HasUnfixableCore,
    /// <summary>Short overview of problematic ingredients (for list display).</summary>
    IReadOnlyList<string> FlagSummary,
    /// <summary>true = flags_version below current (3): flags may only cover the default profile or lack their line link.</summary>
    bool HasLegacyFlags = false,
    /// <summary>Web path of the recipe image for the list thumbnail; null when none.</summary>
    string? ImagePath = null,
    /// <summary>Total time in minutes (stored total, else preparation + cooking); null when unknown.</summary>
    int? TotalTimeMinutes = null,
    /// <summary>Search terms besides the title: ingredient names (canonical, else the raw line), plus original title and translations when shown in another language; null when not loaded.</summary>
    IReadOnlyList<string>? Ingredients = null,
    /// <summary>Category keys suggested at import (tags_json, ADR 0012); empty for older rows.</summary>
    IReadOnlyList<string>? Tags = null,
    /// <summary>When the recipe first came in (ISO 8601, for "newest first"); null when unknown.</summary>
    string? AddedAt = null,
    /// <summary>Traits the recipe contains as written (meat, milk, egg, …; ADR 0007), for the diet filter; null for older rows without them.</summary>
    FoodTraits? Traits = null,
    /// <summary>Canonical ingredient names stored at import, for tastes (ADR 0006); empty when none were recognized.</summary>
    IReadOnlyList<string>? CanonicalNames = null,
    /// <summary>Ingredient items translated at import into the shown language, for tastes typed in it; null in German or without a translation.</summary>
    IReadOnlyList<string>? TranslatedNames = null,
    /// <summary>Canonical names of the lines that define the dish (ingest role "Defining"), for a varied week; empty when unknown.</summary>
    IReadOnlyList<string>? MainIngredients = null,
    /// <summary>Nutri-Score and plate stored at ingest, the variant for the chosen party; null when none is stored.</summary>
    RecipeScore? Score = null,
    /// <summary>Month masks stored at ingest (season_json, ADR 0039); null = no seasonal line or an older row.</summary>
    RecipeSeason? Season = null,
    /// <summary>Lines the chosen party cooks with a marked substitute (real swaps only, no label checks); null or empty = none.</summary>
    IReadOnlyList<LineSwap>? Swaps = null,
    /// <summary>
    /// Names of the lines no list knows when they alone make the recipe Yellow (ADR 0074: shown as
    /// "Ungeprüft", with these names); null or empty = the verdict is not uncertain.
    /// </summary>
    IReadOnlyList<string>? Unchecked = null,
    /// <summary>A line was stamped hot at ingest (chili, wasabi, …; docs/features/kids.md point 4): a quiet note for people who like it mild, never part of the verdict.</summary>
    bool Hot = false,
    /// <summary>A step needs the oven (stamped at ingest, docs/features/one-field.md); null = unknown, as for an older row.</summary>
    bool? Oven = null)
{
    /// <summary>Yellow only because of lines no list knows (ADR 0074).</summary>
    public bool Uncertain => Unchecked is { Count: > 0 };

    /// <summary>
    /// Order in which lists and picks offer a recipe (recipe list, guest menu, vote, week fill; ADR 0074):
    /// 0 Green, 1 Yellow with known swaps ("Mit Anpassung"), 2 Yellow only because of unchecked
    /// lines ("Ungeprüft"), 3 Red. A dish with a known swap comes before one nobody has checked.
    /// </summary>
    public int PickOrder => Verdict switch
    {
        Verdict.Green => 0,
        Verdict.Yellow => Uncertain ? 2 : 1,
        Verdict.Red => 3,
        _ => 3,
    };
}

/// <summary>
/// One line of a list recipe that is cooked with a substitute for the chosen party, so "Cook with
/// what I have" asks for the substitute instead of the original (docs/features/pantry.md point 6).
/// </summary>
/// <param name="Original">Canonical name of the recipe line ("sahne").</param>
/// <param name="Substitute">The substitute as shown, without the part in brackets ("Laktosefreie Sahne").</param>
public sealed record LineSwap(string Original, string Substitute);

/// <summary>
/// Detail view: fully deserialised flags for the "why yellow/red?" explanation.
/// </summary>
public sealed record RecipeDetail(
    string Id,
    string Title,
    string SourceUrl,
    Verdict Verdict,
    bool HasUnfixableCore,
    IReadOnlyList<RecipeIngredientDto> Ingredients,
    IReadOnlyList<FlaggedIngredientDto> Flags,
    IReadOnlyList<string> Instructions,
    /// <summary>Preparation times in minutes; null when the source did not specify them.</summary>
    int? PrepTimeMinutes = null,
    int? CookTimeMinutes = null,
    int? RestTimeMinutes = null,
    int? TotalTimeMinutes = null,
    /// <summary>Web path of the downloaded recipe image (e.g. /recipe-images/&lt;id&gt;.jpg); null when none.</summary>
    string? ImagePath = null,
    /// <summary>true = flags_version below current (3): flags may only cover the default profile or lack their line link.</summary>
    bool HasLegacyFlags = false,
    /// <summary>true = title, ingredient lines and steps are shown in a stored translation, not the German original.</summary>
    bool IsTranslated = false,
    /// <summary>Category keys suggested at import (tags_json, ADR 0012); empty for older rows.</summary>
    IReadOnlyList<string>? Tags = null,
    /// <summary>Where the recipe came from (chefkoch, web, photo, text, social, edited); null for older rows.</summary>
    string? Origin = null,
    /// <summary>Portions the amounts are for (schema.org recipeYield); null when unknown or given in pieces.</summary>
    int? Servings = null,
    /// <summary>
    /// After evaluation for an audience: flags the list counts but someone tolerates by own
    /// experience, so they no longer count (kept as reasons: "why green?"); null before evaluation.
    /// </summary>
    IReadOnlyList<FlaggedIngredientDto>? ToleratedFlags = null,
    /// <summary>Flags that count by the list but are only a small amount, which the party takes (ADR 0028).</summary>
    IReadOnlyList<FlaggedIngredientDto>? SmallAmountFlags = null,
    /// <summary>Flags that count by the list but are heated, and the party takes that pollen kind cooked (ADR 0071).</summary>
    IReadOnlyList<FlaggedIngredientDto>? CookedFlags = null,
    /// <summary>
    /// After evaluation for an audience: lines a rating list does not know whose gap counts for
    /// someone in it (ADR 0070), in recipe order; null before evaluation. Named in "why?"; they
    /// keep a recipe from being Green (<see cref="Uncertain"/>, ADR 0074).
    /// </summary>
    IReadOnlyList<FlaggedIngredientDto>? GapFlags = null,
    /// <summary>
    /// After evaluation: Yellow only because of <see cref="GapFlags"/> (ADR 0074), shown as
    /// "Ungeprüft" instead of "Mit Anpassung": there is nothing to replace, only to check.
    /// </summary>
    bool Uncertain = false,
    /// <summary>Stored nutrient values per line (nutrition_json, ADR 0031); null = not computed.</summary>
    StoredNutrition? Nutrition = null,
    /// <summary>
    /// Nutri-Score and plate stored at ingest (nutrition_json.scores); null = not computed. Not
    /// part of the app contract: the native recipe page shows no nutrition yet.
    /// </summary>
    [property: System.Text.Json.Serialization.JsonIgnore]
    RecipeScores? Scores = null,
    /// <summary>
    /// After evaluation for an audience: per stored flag (index into the flags as read from the
    /// DB), the position of the candidate the audience uses, or null when the original stays.
    /// Null before evaluation. Indexes the unfiltered stored flags (as <c>nutrition_json</c> does),
    /// so evaluation must run on the detail as read, never on an already evaluated one.
    /// </summary>
    IReadOnlyList<int?>? ChosenCandidates = null,
    /// <summary>Month masks stored at ingest (season_json, ADR 0039); null = no seasonal line or an older row.</summary>
    RecipeSeason? Season = null,
    /// <summary>Kitchen techniques per step, tagged at ingest (techniques_json, docs/features/techniques.md); null = none or an older row.</summary>
    IReadOnlyList<StepTechnique>? Techniques = null,
    /// <summary>Picture and video link per step, stored at ingest (step_media_json, docs/features/step-media.md); empty = none or an older row.</summary>
    IReadOnlyList<StepMedia>? StepMedia = null,
    /// <summary>Tags per step from ingest (step_tags_json, docs/features/kids.md point 5), e.g. steps kids can help with; null = an older row.</summary>
    StepTags? StepTags = null,
    /// <summary>
    /// Set when this is the household's own version of the recipe (docs/features/our-version.md):
    /// what it changed against the original. Null for the original text.
    /// </summary>
    OwnVersionNote? Own = null,
    /// <summary>
    /// Hash of the recipe's German text as stored at ingest (recipes.source_hash, schema 12), the same
    /// hash an own version keeps of the text it was made from; null for an older row.
    /// </summary>
    string? SourceHash = null,
    /// <summary>
    /// Calm colour of the photo as <c>#rrggbb</c> (schema 15, <c>recipe_image_tones</c>): tints the
    /// photo's place before it is painted; null = no photo, not computed yet or unreadable.
    /// </summary>
    string? ImageTone = null,
    /// <summary>
    /// Hard-to-find lines with what they are and alternatives (finds_json, docs/features/hard-to-find.md);
    /// null = none or an older row. Indexes the stored lines, so a version with other lines drops them.
    /// </summary>
    IReadOnlyList<IngredientFind>? Finds = null,
    /// <summary>
    /// Ingredients (canonical names) whose portion the household takes out for this recipe
    /// (docs/features/split-portion.md), set by the household's reader; null = none. Applies
    /// only where <c>RecipeEvaluation.SplitOfferFor</c> offers a split for the table.
    /// </summary>
    IReadOnlyList<string>? SplitPicks = null,
    /// <summary>
    /// People (profile ids) whose portion the household takes out of this recipe because they do not like something
    /// in it or like it mild; kept apart from <see cref="SplitPicks"/>, because it changes no amount.
    /// </summary>
    IReadOnlyList<string>? TastePicks = null);

/// <summary>
/// A hard-to-find recipe line as stored at ingest (docs/features/hard-to-find.md): what it is, where it is
/// sold, and alternatives, best first, each carrying its own load in <see cref="SubstitutionDto.Remaining"/>.
/// </summary>
/// <param name="Line">Index of the line in the recipe's ingredients.</param>
/// <param name="Key">Stable id of the entry in the knowledge base.</param>
/// <param name="What">What it is, in the shown language.</param>
/// <param name="Alternatives">What to take instead; filter with <c>IngredientFinds.FittingAlternatives</c> for "Today for".</param>
/// <param name="Where">Where it is sold; null = no hint.</param>
/// <param name="WhatNames">Translations of <paramref name="What"/> (code → text).</param>
/// <param name="WhereNames">Translations of <paramref name="Where"/> (code → text).</param>
public sealed record IngredientFind(
    int Line,
    string Key,
    string What,
    IReadOnlyList<SubstitutionDto> Alternatives,
    string? Where = null,
    IReadOnlyDictionary<string, string>? WhatNames = null,
    IReadOnlyDictionary<string, string>? WhereNames = null);

/// <summary>What a household's own version changed against the original, for the switch's summary.</summary>
/// <param name="ChangedLines">Ingredient lines changed, added or removed.</param>
/// <param name="ChangedSteps">Steps changed, added or removed.</param>
/// <param name="OriginalTitle">The original's title, when our version renamed the dish; null otherwise.</param>
/// <param name="OriginalChanged">True when the original's text changed after our version was made from it
/// (a re-import or refresh; docs/features/our-version.md point 5).</param>
public sealed record OwnVersionNote(int ChangedLines, int ChangedSteps, string? OriginalTitle = null, bool OriginalChanged = false);

/// <summary>
/// Ingredient from the DB (ingredients_json column, snake_case contract from Dtos.cs).
/// </summary>
public sealed record RecipeIngredientDto(
    string RawText,
    string CanonicalName,
    double? Amount,
    string? Unit,
    string Role,
    /// <summary>What to buy, without amount and unit, in the shown language; null = derive from <paramref name="RawText"/>.</summary>
    string? Item = null,
    /// <summary>Store department set by the ingest (<see cref="ShoppingDepartments"/>); null = rated before departments existed.</summary>
    string? Department = null,
    /// <summary>Usually at home (salt, oil, spices; stamped at ingest, docs/features/budget.md): left out of the shopping cost. False on older rows.</summary>
    bool Basic = false,
    /// <summary>Taste tags stamped at ingest (docs/features/kids.md point 4, "hot"); null on older rows and lines without one.</summary>
    IReadOnlyList<string>? Tastes = null,
    /// <summary>Where one portion can be kept without the line (ADR 0076); null on older rows, written variants and most lines.</summary>
    SplitPoint? Split = null,
    /// <summary>Id of the line's drawn icon in the sprite (stamped at ingest, docs/features/ingredient-icons.md); null = none.</summary>
    string? Icon = null)
{
    /// <summary>The ingest stamped the line hot (chili, wasabi, …): a note for people who like it mild.</summary>
    public bool Hot => Tastes?.Contains("hot", StringComparer.Ordinal) == true;
}

/// <summary>
/// Processed flag from flags_json — contains everything for the "why?" view.
/// </summary>
public sealed record FlaggedIngredientDto(
    string DisplayName,
    string Role,
    string HistamineClass,
    IReadOnlyList<string> Mechanisms,
    bool FreshnessDependent,
    string Lactose,
    /// <summary>
    /// Read from the DB: the ingest's first candidate. After evaluation for an audience: the
    /// candidate that works for everyone, or null (see <see cref="RecipeEvaluation"/>).
    /// </summary>
    SubstitutionDto? SuggestedSubstitution,
    /// <summary>Food trait names the ingredient certainly has (flags_version 4).</summary>
    IReadOnlyList<string>? Contains = null,
    /// <summary>Product-dependent trait names ("check label").</summary>
    IReadOnlyList<string>? MayContain = null,
    /// <summary>All substitution candidates in order of preference (flags_version 4).</summary>
    IReadOnlyList<SubstitutionDto>? Alternatives = null,
    /// <summary>Canonical name of the flagged recipe line; null for rows imported before it was stored.</summary>
    string? CanonicalName = null,
    /// <summary>Knowledge-base name in other languages (code → text), stored by ingest; null = German only.</summary>
    IReadOnlyDictionary<string, string>? DisplayNames = null,
    /// <summary>Amount class per dose-sensitive trait ("Fructose" → "small", flags_version 5); null = none decided.</summary>
    IReadOnlyDictionary<string, string>? Doses = null,
    /// <summary>Grams of the food per serving (flags_version 6, docs/features/personal-thresholds.md); null = unknown.</summary>
    decimal? Grams = null,
    /// <summary>
    /// Which rating lists do not know the line ("unknown", "histamine", "allergens", on a product also "unlabelled", flags_version 7 and 10, ADR 0070);
    /// null = all do. A gap flag without a load is problematic for nobody by the lists.
    /// </summary>
    string? Gap = null,
    /// <summary>"heated", "raw" or "unknown" (flags_version 8, ADR 0071); null = not decided (counts as raw).</summary>
    string? Heat = null,
    /// <summary>Pollen kind names of the line that cooking removes (flags_version 8, ADR 0071); null = none.</summary>
    IReadOnlyList<string>? HeatLabile = null,
    /// <summary>Measured histamine content of the food group (ADR 0075); detail only, never part of the verdict.</summary>
    MeasuredHistamine? HistamineMeasured = null,
    /// <summary>
    /// Id of the household's homemade recipe the flag was carried from (flags_version 9,
    /// ADR 0073); null for the recipe's own line. Never part of the verdict.
    /// </summary>
    string? Via = null,
    /// <summary>
    /// "step" or "title" when only that names the food and no ingredient line has it (flags_version 12,
    /// ADR 0097); null for a line. Never part of the verdict.
    /// </summary>
    string? NamedIn = null,
    /// <summary>The other words the steps have for a food only they name ("erdnusskerne" next to "erdnüsse"); null = none.</summary>
    IReadOnlyList<string>? AlsoNamed = null)
{
    /// <summary>Whether the flag stands for an ingredient line of this recipe.</summary>
    [JsonIgnore]
    public bool HasLine => Via is null && NamedIn is null;

    /// <summary>Whether only the steps name the food, so its substitute or its absence shows there.</summary>
    [JsonIgnore]
    public bool InStepsOnly => Via is null && NamedIn == "step";
}

/// <summary>
/// Substitution suggestion from flags_json.
/// </summary>
public sealed record SubstitutionDto(
    string ToDisplay,
    string Context,
    string Quality,
    string Note,
    /// <summary>Load the substitute still carries; null = legacy (treated as solving).</summary>
    LoadDto? Remaining = null,
    /// <summary>true = same ingredient, pick a product without the trait ("check label").</summary>
    bool LabelCheck = false,
    /// <summary>Substitute name in other languages (code → text); null = German only.</summary>
    IReadOnlyDictionary<string, string>? ToDisplayNames = null,
    /// <summary>Note in other languages (code → text); null = German only.</summary>
    IReadOnlyDictionary<string, string>? NoteNames = null,
    /// <summary>Store department of the substitute, set by the ingest; null = unknown.</summary>
    string? Department = null,
    /// <summary>What to look for when buying the substitute (knowledge base); null = no hint.</summary>
    string? Product = null,
    /// <summary>Product hint in other languages (code → text); null = German only.</summary>
    IReadOnlyDictionary<string, string>? ProductNames = null,
    /// <summary>Amount of the substitute per amount of the original; null = 1:1 (ADR 0034).</summary>
    double? Ratio = null,
    /// <summary>The substitute in its own unit for originals in given units; null = none.</summary>
    IReadOnlyList<UnitSwapDto>? Units = null,
    /// <summary>true = the same food, cooked: lifts the line's heat-labile pollen kinds for who takes them cooked.</summary>
    bool Cooks = false,
    /// <summary>Pollen kinds of <see cref="Remaining"/> cooking took away on a heated line (ADR 0071); null = none.</summary>
    IReadOnlyList<string>? CookedAway = null,
    /// <summary>Id of the substitute's own drawn icon (stamped at ingest, docs/features/ingredient-icons.md); null = none.</summary>
    string? Icon = null)
{
    /// <summary>
    /// The German name once <see cref="ToDisplay"/> is shown in another language; null = it still is
    /// the German one. People's own lists are compared with this name, never with the shown one.
    /// </summary>
    public string? GermanName { get; init; }

    /// <summary>
    /// How much of the substitute, in which unit, for an original measured in
    /// <paramref name="unit"/>: the matching <see cref="Units"/> entry, else <see cref="Ratio"/>
    /// in the original's unit. A line without an <paramref name="amount"/> never changes its unit.
    /// </summary>
    public SubstituteMeasure MeasureFor(string? unit, double? amount) =>
        SubstituteMeasure.For(Units, Ratio is > 0 and var r ? r : 1.0, unit, amount);
}

/// <summary>Persisted unit change of a substitute: <c>Per</c> of the original in a <c>From</c> unit take <c>Amount</c> <c>Unit</c>.</summary>
public sealed record UnitSwapDto(IReadOnlyList<string> From, double Per, double Amount, string Unit)
{
    /// <summary>Amount of the substitute per one unit of the original.</summary>
    public double Ratio => Amount / Per;

    /// <summary>True when the original's unit is one of <see cref="From"/>.</summary>
    public bool Matches(string? unit) => UnitSwap.Matches(From, unit);
}

/// <summary>
/// The substitute's amount for one original line: <paramref name="Ratio"/> per unit of the
/// original, measured in <paramref name="Unit"/>; <paramref name="Swap"/> is set when the unit changes.
/// </summary>
public sealed record SubstituteMeasure(double Ratio, string? Unit, UnitSwapDto? Swap)
{
    /// <summary>True when the substitute is measured in another unit than the original.</summary>
    public bool ChangesUnit => Swap is not null;

    /// <summary>
    /// The entry of <paramref name="units"/> for <paramref name="unit"/>, else <paramref name="ratio"/> in the
    /// original's unit. Without an <paramref name="amount"/> there is nothing to convert, and the new unit would
    /// stand alone: "Walnüsse zum Garnieren" would become "g Geröstete Kürbiskerne".
    /// </summary>
    public static SubstituteMeasure For(IReadOnlyList<UnitSwapDto>? units, double ratio, string? unit, double? amount) =>
        amount is > 0 && units?.FirstOrDefault(u => u.Matches(unit)) is { } swap
            ? new SubstituteMeasure(swap.Ratio, swap.Unit, swap)
            : new SubstituteMeasure(ratio, unit, null);
}

/// <summary>Persisted load of a substitute (flags_version 4).</summary>
public sealed record LoadDto(
    string HistamineClass,
    bool FreshnessDependent,
    string Lactose,
    IReadOnlyList<string> Contains,
    IReadOnlyList<string> MayContain);
