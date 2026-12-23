using System.Text.Json.Serialization;
using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli;

// ---------------------------------------------------------------------------
// rate-dishes (ADR 0033 point 2): a reviewed menu in, flags per dish out.
// Contract v1 on both sides; ingest/daolicious_ingest/menu_photo.py builds the input.
// ---------------------------------------------------------------------------

/// <summary>Input of <c>rate-dishes</c>: the reviewed menu with German canonical names per line.</summary>
public sealed record MenuInputDto(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("dishes")] IReadOnlyList<DishInputDto> Dishes);

/// <summary>One dish as the household reviewed it.</summary>
public sealed record DishInputDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("lines")] IReadOnlyList<DishLineInputDto> Lines);

/// <summary>
/// A line the menu names: its wording, the German food name and whether the dish is built on it.
/// A dish guessed from a photo (docs/features/plate-photo.md) also says which lines are only
/// likely (typical, but not to be seen) and the span of grams per serving.
/// </summary>
public sealed record DishLineInputDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("de")] string German,
    [property: JsonPropertyName("canonical_name")] string CanonicalName,
    [property: JsonPropertyName("main")] bool Main,
    [property: JsonPropertyName("likely")] bool Likely = false,
    [property: JsonPropertyName("grams")] IReadOnlyList<decimal>? Grams = null);

/// <summary>Output of <c>rate-dishes</c>, stored by the web app in <c>menus.json</c>.</summary>
public sealed record MenuOutputDto(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("dishes")] IReadOnlyList<DishOutputDto> Dishes)
{
    /// <summary>Version of this contract.</summary>
    public const int CurrentVersion = 1;
}

/// <summary>One rated dish: its lines (described first, then likely), all flags, and which flags are only likely.</summary>
public sealed record DishOutputDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("lines")] IReadOnlyList<DishLineOutputDto> Lines,
    [property: JsonPropertyName("flags")] IReadOnlyList<FlagOutputDto> Flags,
    [property: JsonPropertyName("likely")] IReadOnlyList<string> Likely,
    [property: JsonPropertyName("flags_version")] int FlagsVersion = RecipeOutputDto.CurrentFlagsVersion);

/// <summary>
/// A dish line as shown: the menu's wording, or the German name of a likely hidden ingredient,
/// with its canonical name and structural role so the runtime can add the party's own
/// experience (<c>RecipeEvaluation.WithOwnExperience</c>); both null when the line names no food.
/// <c>grams</c> and <c>per_100g</c> (values in contract order, ADR 0031) only for a line that came
/// with grams, so the runtime can add up a span without the food table.
/// </summary>
public sealed record DishLineOutputDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("likely")] bool Likely,
    [property: JsonPropertyName("canonical_name")] string? CanonicalName = null,
    [property: JsonPropertyName("role")] string? Role = null,
    [property: JsonPropertyName("grams")][property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<decimal>? Grams = null,
    [property: JsonPropertyName("per_100g")][property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<decimal>? Per100g = null);

/// <summary>
/// Rates the dishes of a reviewed menu exactly like recipes (one "recipe" per dish), with the
/// likely hidden ingredients of the dish type added as supporting lines. Deterministic, no I/O.
/// </summary>
public sealed class MenuRating(IngestProcessor processor, HiddenIngredients hidden, NutritionKnowledge? nutrition = null)
{
    // Likely names are the table's German display names; knowledge-base lookups ignore case.

    /// <summary>Rates every dish; fail-fast on an unknown contract version.</summary>
    public MenuOutputDto Rate(MenuInputDto menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        return menu.Version != MenuOutputDto.CurrentVersion
            ? throw new InvalidOperationException($"Menu version {menu.Version} is not supported.")
            : new MenuOutputDto(MenuOutputDto.CurrentVersion, [.. menu.Dishes.Select(RateDish)]);
    }

    private DishOutputDto RateDish(DishInputDto dish, int index)
    {
        // A table entry the reader also named keeps the reader's line: it knows the grams.
        var guessed = dish.Lines.Where(l => l.Likely && !string.IsNullOrWhiteSpace(l.CanonicalName)).ToList();
        var described = dish.Lines
            .Where(l => !l.Likely && !string.IsNullOrWhiteSpace(l.CanonicalName))
            .Select(l => new IngredientInputDto(l.German, l.CanonicalName.Trim(), null, null, l.Main ? "Defining" : "Supporting"))
            .ToList();
        List<IngredientInputDto> likely =
        [
            .. guessed.Select(l => new IngredientInputDto(l.German, l.CanonicalName.Trim(), null, null, "Supporting")),
            .. hidden.For(dish.Name, dish.Type, described.Select(l => l.CanonicalName).Concat(guessed.Select(l => l.CanonicalName.Trim())))
                .Select(name => new IngredientInputDto(name, name, null, null, "Supporting")),
        ];
        var rated = processor.Process(new RecipeInputDto($"dish-{index + 1}", dish.Name, "menu", [.. described, .. likely]));
        var likelyNames = likely.Select(l => l.CanonicalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A dish has its own uncertainty ("likely" lines, DishEstimate): lines no list knows stay
        // out of menus for now (ADR 0070 covers recipes); a flag with a load keeps its gap field.
        List<FlagOutputDto> flags = [.. rated.Flags.Where(f => !IsGapOnly(f))];
        return new DishOutputDto(
            dish.Name,
            [.. dish.Lines.Select(ReadLine), .. likely.Skip(guessed.Count).Select(l => new DishLineOutputDto(l.Raw, Likely: true, l.CanonicalName, l.Role))],
            flags,
            [.. flags.Select(f => f.CanonicalName).OfType<string>().Where(likelyNames.Contains).Distinct(StringComparer.Ordinal)]);
    }

    /// <summary>A flag that only marks a knowledge gap: no histamine, lactose or trait load.</summary>
    private static bool IsGapOnly(FlagOutputDto flag) =>
        flag.Gap is not null
        && flag.HistamineClass == nameof(ToleranceClass.WellTolerated)
        && flag.Lactose == nameof(LactoseLoad.None)
        && flag.Contains is not { Count: > 0 }
        && flag.MayContain is not { Count: > 0 };

    private DishLineOutputDto ReadLine(DishLineInputDto line)
    {
        if (string.IsNullOrWhiteSpace(line.CanonicalName))
        {
            return new(line.Text, line.Likely);
        }

        var name = line.CanonicalName.Trim();
        return new(line.Text, line.Likely, name, line is { Main: true, Likely: false } ? "Defining" : "Supporting", line.Grams, line.Grams is null ? null : Per100g(name));
    }

    /// <summary>Values per 100 g; zero for what never counts (water, pepper), null for a food the table lacks.</summary>
    private IReadOnlyList<decimal>? Per100g(string canonicalName) => nutrition?.Match(canonicalName) switch
    {
        null => null,
        { Negligible: NutritionNegligible.Always } => Nutrients.Zero.ToArray(),
        var entry => nutrition.Food(entry.Food)?.ToArray(),
    };
}
