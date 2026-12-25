namespace DAOlicious.Web.Household;

/// <summary>
/// A big part of the app a household can switch off when it does not use it (ADR 0078).
/// Rating, substitutes and the recipe collection are the core and never an area.
/// Stored by name, so the order here may change; a new area starts on everywhere.
/// </summary>
public enum FeatureArea
{
    /// <summary>The week plan tab and "Plan" on a recipe.</summary>
    WeekPlan = 0,

    /// <summary>The shopping list tab and "On the list" on a recipe.</summary>
    Shopping = 1,

    /// <summary>Costs and prices: cost lines, weekly budget, paid prices. Needs <see cref="Shopping"/>.</summary>
    Budget = 2,

    /// <summary>Eating out, a row on the start page (menus, allergy card, restaurants).</summary>
    EatingOut = 3,

    /// <summary>The food and symptom diary, on the start page and its own page.</summary>
    Diary = 4,

    /// <summary>Nutrition values, Nutri-Score and plate badges.</summary>
    Nutrition = 5,
}

/// <summary>
/// The household's choice of areas (ADR 0078): which are switched off, and whether anyone has
/// chosen yet. Pure rules; <see cref="FeatureAreaStore"/> keeps it in <c>feature-areas.json</c>.
/// </summary>
/// <param name="Off">Names of the switched-off areas (<see cref="FeatureArea"/>); unknown names are ignored.</param>
/// <param name="Chosen">True once the household saved a choice (first setup or settings).</param>
public sealed record FeatureAreaChoice(IReadOnlyList<string> Off, bool Chosen = false)
{
    /// <summary>Every area on, nothing chosen yet: a new household and every household before ADR 0078.</summary>
    public static FeatureAreaChoice AllOn { get; } = new([]);

    /// <summary>Every area in the order the settings list them (a sub-area right after its main area).</summary>
    public static IReadOnlyList<FeatureArea> All { get; } = Enum.GetValues<FeatureArea>();

    /// <summary>The main area a sub-area needs, or null for a main area.</summary>
    public static FeatureArea? Parent(FeatureArea area) => area == FeatureArea.Budget ? FeatureArea.Shopping : null;

    /// <summary>
    /// True when the area shows: it is not switched off and neither is the area it needs
    /// (costs come from the shopping list, so no shopping means no costs).
    /// </summary>
    public bool Shows(FeatureArea area) =>
        !Off.Contains(area.ToString(), StringComparer.Ordinal) && (Parent(area) is not { } parent || Shows(parent));

    /// <summary>The areas that show.</summary>
    public IReadOnlyList<FeatureArea> Shown => [.. All.Where(Shows)];

    /// <summary>A saved choice with exactly the given areas on.</summary>
    public static FeatureAreaChoice With(IEnumerable<FeatureArea> on)
    {
        ArgumentNullException.ThrowIfNull(on);
        var set = on.ToHashSet();
        return new([.. All.Where(a => !set.Contains(a)).Select(a => a.ToString())], Chosen: true);
    }

    /// <summary>
    /// Reads the switches of a form (<c>area=WeekPlan&amp;area=Diary…</c>): the areas named are
    /// on, every other area is off. Unknown values are ignored.
    /// </summary>
    public static FeatureAreaChoice FromForm(IEnumerable<string?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return With(values.Select(v => Enum.TryParse<FeatureArea>(v, ignoreCase: false, out var a) && Enum.IsDefined(a) ? a : (FeatureArea?)null)
            .OfType<FeatureArea>());
    }
}
