using System.Text.Json.Serialization;
using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli;

// ---------------------------------------------------------------------------
// rate-dishes (wish 14c, ADR 0033 point 2): a reviewed menu in, flags per dish out.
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

/// <summary>A line the menu names: its wording, the German food name and whether the dish is built on it.</summary>
public sealed record DishLineInputDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("de")] string German,
    [property: JsonPropertyName("canonical_name")] string CanonicalName,
    [property: JsonPropertyName("main")] bool Main);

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
/// </summary>
public sealed record DishLineOutputDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("likely")] bool Likely,
    [property: JsonPropertyName("canonical_name")] string? CanonicalName = null,
    [property: JsonPropertyName("role")] string? Role = null);

/// <summary>
/// Rates the dishes of a reviewed menu exactly like recipes (one "recipe" per dish), with the
/// likely hidden ingredients of the dish type added as supporting lines. Deterministic, no I/O.
/// </summary>
public sealed class MenuRating(IngestProcessor processor, HiddenIngredients hidden)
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
        var described = dish.Lines
            .Where(l => !string.IsNullOrWhiteSpace(l.CanonicalName))
            .Select(l => new IngredientInputDto(l.German, l.CanonicalName.Trim(), null, null, l.Main ? "Defining" : "Supporting"))
            .ToList();
        var likely = hidden.For(dish.Name, dish.Type, described.Select(l => l.CanonicalName))
            .Select(name => new IngredientInputDto(name, name, null, null, "Supporting"))
            .ToList();
        var rated = processor.Process(new RecipeInputDto($"dish-{index + 1}", dish.Name, "menu", [.. described, .. likely]));
        var likelyNames = likely.Select(l => l.CanonicalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A dish has its own uncertainty ("likely" lines, DishEstimate): lines no list knows stay
        // out of menus for now (ADR 0070 covers recipes); a flag with a load keeps its gap field.
        List<FlagOutputDto> flags = [.. rated.Flags.Where(f => !IsGapOnly(f))];
        return new DishOutputDto(
            dish.Name,
            [.. dish.Lines.Select(DescribedLine), .. likely.Select(l => new DishLineOutputDto(l.Raw, Likely: true, l.CanonicalName, l.Role))],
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

    private static DishLineOutputDto DescribedLine(DishLineInputDto line) =>
        string.IsNullOrWhiteSpace(line.CanonicalName)
            ? new(line.Text, Likely: false)
            : new(line.Text, Likely: false, line.CanonicalName.Trim(), line.Main ? "Defining" : "Supporting");
}
