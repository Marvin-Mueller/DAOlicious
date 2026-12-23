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
    [property: JsonPropertyName("lines")] IReadOnlyList<DishLineInputDto> Lines,
    [property: JsonPropertyName("language")] string? Language = null);

/// <summary>
/// A line the menu names: its wording, the German food name and whether the dish is built on it.
/// A dish guessed from a photo (docs/features/plate-photo.md) also says which lines are only
/// likely (typical, but not to be seen), the span of grams per serving, and which the person typed.
/// </summary>
public sealed record DishLineInputDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("de")] string German,
    [property: JsonPropertyName("canonical_name")] string CanonicalName,
    [property: JsonPropertyName("main")] bool Main,
    [property: JsonPropertyName("likely")] bool Likely = false,
    [property: JsonPropertyName("grams")] IReadOnlyList<decimal>? Grams = null,
    [property: JsonPropertyName("typed")] bool Typed = false);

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
/// with grams, so the runtime can add up a span without the food table; <c>unrated</c> when no list
/// knows the food of a guessed dish; <c>typed</c> the words of the person this line stands for.
/// </summary>
public sealed record DishLineOutputDto(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("likely")] bool Likely,
    [property: JsonPropertyName("canonical_name")] string? CanonicalName = null,
    [property: JsonPropertyName("role")] string? Role = null,
    [property: JsonPropertyName("grams")][property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<decimal>? Grams = null,
    [property: JsonPropertyName("per_100g")][property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<decimal>? Per100g = null,
    [property: JsonPropertyName("unrated")][property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Unrated = false,
    [property: JsonPropertyName("typed")][property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Typed = null);

/// <summary>
/// Rates the dishes of a reviewed menu exactly like recipes (one "recipe" per dish), with the
/// likely hidden ingredients of the dish type added as supporting lines. Deterministic, no I/O.
/// </summary>
public sealed class MenuRating(IngestProcessor processor, HiddenIngredients hidden, NutritionKnowledge? nutrition = null)
{
    private readonly TypedFoods _foods = TypedFoods.Embedded;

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
        var lines = WithHidden(dish);
        var words = AddTyped(lines, dish);
        var named = lines.Where(l => !string.IsNullOrWhiteSpace(l.CanonicalName)).ToList();
        var rated = processor.Process(new RecipeInputDto(
            $"dish-{index + 1}", dish.Name, "menu", [.. named.Where(l => !l.Likely).Concat(named.Where(l => l.Likely)).Select(ToIngredient)]));
        var likelyNames = named.Where(l => l.Likely).Select(l => l.CanonicalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A dish has its own uncertainty ("likely" lines, DishEstimate): lines no list knows stay
        // out of menus for now (ADR 0070 covers recipes); a flag with a load keeps its gap field.
        List<FlagOutputDto> flags = [.. rated.Flags.Where(f => !IsGapOnly(f))];
        // A guessed dish says which foods nobody could rate: the person may have typed one.
        var unrated = dish.Language is null
            ? []
            : rated.Flags.Where(f => IsGapOnly(f) && string.Equals(f.Gap, nameof(KnowledgeGap.Unknown), StringComparison.OrdinalIgnoreCase)).Select(f => f.CanonicalName).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new DishOutputDto(
            dish.Name,
            [.. lines.Select((l, i) => ReadLine(l) with
            {
                Unrated = unrated.Contains(l.CanonicalName) || (l.Typed && !IsTranslated(l, dish.Language)),
                Typed = words.GetValueOrDefault(i),
            })],
            flags,
            [.. flags.Select(f => f.CanonicalName).OfType<string>().Where(likelyNames.Contains).Distinct(StringComparer.Ordinal)]);
    }

    private static IngredientInputDto ToIngredient(DishLineInputDto line) =>
        new(line.German, line.CanonicalName.Trim(), null, null, RoleOf(line));

    private static string RoleOf(DishLineInputDto line) => line is { Main: true, Likely: false } ? "Defining" : "Supporting";

    /// <summary>
    /// The lines that were read, each food once, then the likely hidden ones of the dish type. A
    /// food that was read keeps its line, whatever the table calls it: it knows the grams.
    /// </summary>
    private List<DishLineInputDto> WithHidden(DishInputDto dish)
    {
        var read = dish.Lines.Where(l => !l.Typed).ToList();
        List<DishLineInputDto> lines = [];
        foreach (var line in read)
        {
            if (!line.Likely || !read.Where(o => !o.Likely).Concat(lines).Any(o => IsSameFood(o.CanonicalName, line.CanonicalName)))
            {
                lines.Add(line);
            }
        }

        var weighed = lines.Exists(l => l.Grams is not null);
        lines.AddRange(hidden.For(dish.Name, dish.Type, lines.Select(l => l.CanonicalName))
            .Where(name => !read.Exists(l => IsSameFood(l.CanonicalName, name)))
            .Select(name => new DishLineInputDto(
                _foods.Shown(name, dish.Language), name, name, Main: false, Likely: true,
                // Salt and pepper weigh nothing that counts, so the span does not have to name them.
                Grams: weighed && nutrition?.Match(name)?.Negligible == NutritionNegligible.Always ? [0m, 0m] : null)));
        return lines;
    }

    /// <summary>
    /// Adds the foods the person typed, in the language of the app. One the dish already has is
    /// confirmed by that instead of listed twice. Returns the typed words by line, so the app knows
    /// which food each of them means.
    /// </summary>
    private Dictionary<int, IReadOnlyList<string>> AddTyped(List<DishLineInputDto> lines, DishInputDto dish)
    {
        Dictionary<int, IReadOnlyList<string>> words = [];
        foreach (var typed in dish.Lines.Where(l => l.Typed))
        {
            // Names of one translation can differ in what the lists know: the one that says most counts.
            List<string> german = [.. _foods.InGerman(typed.Text, dish.Language).OrderByDescending(LoadCount)];
            List<string> names = german.Count > 0 ? german : [typed.CanonicalName];
            // The rules of a German plural hold for German words only: "peppers" are no more of the "Pepper" in the dish.
            var known = lines.FindIndex(l => (german.Count > 0 ? IsSameText(l.Text, typed.Text) : _foods.SameWord(l.Text, typed.Text))
                || names.Any(n => IsSameFood(l.CanonicalName, n) && !IsMadeOf(l.CanonicalName, n)));
            if (known >= 0)
            {
                var line = lines[known];
                // A line of the table only has its German name: the person's own word reads better.
                lines[known] = line with { Likely = false, Text = line.Text == line.CanonicalName ? typed.Text : line.Text };
            }
            else
            {
                lines.Add(typed with { German = german.Count > 0 ? german[0] : typed.German, CanonicalName = names[0] });
                known = lines.Count - 1;
            }

            words[known] = [.. words.GetValueOrDefault(known) ?? [], typed.Text];
        }

        return words;
    }

    private static bool IsSameText(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// One food under two names: another spelling, or one name in the knowledge base with the same
    /// loads (a shared list entry alone can hide a different allergen).
    /// </summary>
    private bool IsSameFood(string a, string b) =>
        !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b)
        && (_foods.SameWord(a, b)
            || (string.Equals(processor.NameOf(a), processor.NameOf(b), StringComparison.OrdinalIgnoreCase) && LoadsOf(a) == LoadsOf(b)));

    /// <summary>"Tomatensauce" shares its entry with "Tomate", but typing tomatoes means more than the sauce.</summary>
    private bool IsMadeOf(string a, string b) =>
        !_foods.SameWord(a, b)
        && (a.Contains(b, StringComparison.OrdinalIgnoreCase) || b.Contains(a, StringComparison.OrdinalIgnoreCase));

    private bool IsTranslated(DishLineInputDto line, string? language) =>
        _foods.InGerman(line.Text, language).Count > 0 || _foods.IsWholeName(line.Text, language);

    private int LoadCount(string name) => FlagsOf(name).Sum(f => (f.Contains?.Count ?? 0) + (f.Lactose is null or "None" ? 0 : 1));

    private string LoadsOf(string name) => string.Join('|', FlagsOf(name)
        .Select(f => $"{f.HistamineClass} {f.Lactose} {string.Join(',', f.Contains ?? [])} {string.Join(',', f.MayContain ?? [])}"));

    private IReadOnlyList<FlagOutputDto> FlagsOf(string name) =>
        processor.Process(new RecipeInputDto("food", "", "menu", [new IngredientInputDto(name, name, null, null, "Supporting")])).Flags;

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
        return new(line.Text, line.Likely, name, RoleOf(line), line.Grams, line.Grams is null ? null : Per100g(name));
    }

    /// <summary>Values per 100 g; zero for what never counts (water, pepper), null for a food the table lacks.</summary>
    private IReadOnlyList<decimal>? Per100g(string canonicalName) => nutrition?.Match(canonicalName) switch
    {
        null => null,
        { Negligible: NutritionNegligible.Always } => Nutrients.Zero.ToArray(),
        var entry => nutrition.Food(entry.Food)?.ToArray(),
    };
}
