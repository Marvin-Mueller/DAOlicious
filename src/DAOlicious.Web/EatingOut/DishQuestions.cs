using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// The questions to show the staff for one dish, in the menu's language (wish 14d, ADR 0033):
/// the dish's open points from <see cref="DishEstimate"/> turned into the kitchen card's fixed,
/// reviewed sentences (<see cref="AllergyCardTemplates"/>). A point the menu names is asked
/// about in the menu's own words; a likely one by its food name in that language. What cannot
/// be named, and a dish without points, gets the general "what is in it" question. A described
/// point that is load-bearing (<see cref="DishPoint.Blocking"/>) is never asked about: by the
/// central domain rule it cannot sensibly be left out, which is why the dish is "probably not";
/// a dish with only such points gets no questions at all. A point whose line carries the dish
/// (role "Defining", e.g. the cream of a panna cotta) is replaceable at most by a substitute,
/// never left out, so "without" would be the wrong question: it falls back to the general one,
/// which lets the kitchen name its substitute. Points are matched by their canonical name
/// (<see cref="DishPoint.Key"/>), never by the name shown in the UI language. Pure.
/// </summary>
public static class DishQuestions
{
    /// <summary>Template key: could the dish be made without {0} (the menu's wording).</summary>
    public const string WithoutKey = "dish.without";

    /// <summary>Template key: does the dish contain {0} (a food name in the card language).</summary>
    public const string ContainsKey = "dish.contains";

    /// <summary>Template key: what is in the dish and how is it made.</summary>
    public const string HowKey = "dish.how";

    /// <summary>Prefix of the food names for likely ingredients, followed by the German table name.</summary>
    public const string FoodPrefix = "food.";

    /// <summary>The template keys every card language needs for the questions.</summary>
    public static readonly IReadOnlyList<string> Keys = [WithoutKey, ContainsKey, HowKey];

    /// <summary>The questions for a dish and its estimate, in order of the points, without repeats.</summary>
    public static IReadOnlyList<string> For(SavedDish dish, DishEstimateResult estimate, CardLanguage language)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(estimate);
        ArgumentNullException.ThrowIfNull(language);
        List<string> questions = [];
        var unnamed = estimate.Points.Count == 0;
        foreach (var point in estimate.Points.Where(p => p.Likely || !p.Blocking))
        {
            var question = point.Likely ? Contains(point, language) : Without(point, dish);
            if (question is null)
            {
                unnamed = true;
            }
            else
            {
                questions.Add(language[question.Key].Replace("{0}", question.Name, StringComparison.Ordinal));
            }
        }

        if (unnamed)
        {
            questions.Add(language[HowKey]);
        }

        return [.. questions.Distinct(StringComparer.Ordinal)];
    }

    private static Question? Without(DishPoint point, SavedDish dish) =>
        dish.Lines.FirstOrDefault(l => !l.Likely && string.Equals(l.CanonicalName, point.Key, StringComparison.OrdinalIgnoreCase)) is { } line
            && !string.Equals(line.Role, nameof(StructuralRole.Defining), StringComparison.OrdinalIgnoreCase)
            ? new Question(WithoutKey, line.Text)
            : null;

    private static Question? Contains(DishPoint point, CardLanguage language) =>
        language.Texts.FirstOrDefault(t => t.Key.StartsWith(FoodPrefix, StringComparison.Ordinal)
            && string.Equals(t.Key[FoodPrefix.Length..], point.Key, StringComparison.OrdinalIgnoreCase)) is { Value: { Length: > 0 } food }
            ? new Question(ContainsKey, food)
            : null;

    private sealed record Question(string Key, string Name);
}
