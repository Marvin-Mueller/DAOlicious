using System.Text.Json.Nodes;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Diary;

/// <summary>A likely food that matters to the person: worth a question before eating.</summary>
/// <param name="Food">The food.</param>
/// <param name="Answer">True = it is in there, false = it is not, null = nobody knows yet.</param>
public sealed record PlateQuestion(GuessedFood Food, bool? Answer);

/// <summary>
/// A guessed dish with the person's corrections, as the review page shows it and the diary keeps
/// it (docs/features/plate-photo.md). Reads stored flags and values only; the estimate is the one
/// of a menu dish (<see cref="DishRating"/>), so it never says "fine".
/// </summary>
public sealed class PlateGuess
{
    private readonly PlateDish _dish;
    private readonly GuessAnswers _answers;

    /// <summary>Applies <paramref name="answers"/> to <paramref name="dish"/> for one person.</summary>
    public PlateGuess(PlateDish dish, GuessAnswers answers, IntoleranceSettings settings, ContentLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(answers);
        ArgumentNullException.ThrowIfNull(settings);
        _dish = dish;
        _answers = answers;
        // Likely foods mostly come from the German table of the dish types: named as in the reasons below them.
        var names = DishRating.ShownNames(dish.FlagsJson, language);
        var foods = dish.Foods.Select(f => f.Likely && names.TryGetValue(f.CanonicalName, out var shown) ? f with { Name = shown } : f).ToList();
        Visible = [.. foods.Where(f => !f.Likely)];
        Unrated = [.. foods.Where(f => f.Unrated && (IsIn(f) || DishGuess.IsOpen(f, answers))).Select(f => f.Name)];
        var likely = foods.Where(f => f.Likely).ToList();
        // Every likely food counts as open here: an answered question stays on the page.
        var asked = Rate(GuessAnswers.None, settings, language).Points.Where(p => p.Likely).Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Questions = [.. likely.Where(f => asked.Contains(f.CanonicalName)).Select(f => new PlateQuestion(f, AnswerTo(f)))];
        Unasked = [.. likely.Where(f => !f.Unrated && !asked.Contains(f.CanonicalName)).Select(f => f.Name)];
        Estimate = Rate(answers, settings, language);
        Nutrition = DishGuess.Nutrition(foods, answers);
    }

    /// <summary>Foods seen on the photo or added by the person.</summary>
    public IReadOnlyList<GuessedFood> Visible { get; }

    /// <summary>Names of the foods that are or may be on the plate and that no list knows: the reasons say nothing about them.</summary>
    public IReadOnlyList<string> Unrated { get; }

    /// <summary>Likely foods the person has to watch.</summary>
    public IReadOnlyList<PlateQuestion> Questions { get; }

    /// <summary>Names of likely foods without a problem for the person: they only widen the span.</summary>
    public IReadOnlyList<string> Unasked { get; }

    /// <summary>"Probably not" or "ask", with the points behind it.</summary>
    public DishEstimateResult Estimate { get; }

    /// <summary>The span of the serving, or null when too little of it is in the food table.</summary>
    public GuessedNutrition? Nutrition { get; }

    /// <summary>Whether a visible food is still part of the dish.</summary>
    public bool IsIn(GuessedFood food) => DishGuess.IsConfirmed(food, _answers);

    /// <summary>The confirmed foods for the diary: nothing that is only likely.</summary>
    public IReadOnlyList<DiaryFood> Foods() =>
        DishRating.Eaten(_dish.FlagsJson, [.. _dish.Foods.Where(f => DishGuess.IsConfirmed(f, _answers)).Select(f => f.CanonicalName)]);

    private bool? AnswerTo(GuessedFood food) => (DishGuess.IsOpen(food, _answers), DishGuess.IsConfirmed(food, _answers)) switch
    {
        (true, _) => null,
        (_, var confirmed) => confirmed,
    };

    private DishEstimateResult Rate(GuessAnswers answers, IntoleranceSettings settings, ContentLanguage? language)
    {
        var kept = _dish.Foods.Where(f => !answers.Out.Contains(f.CanonicalName)).ToList();
        var estimate = DishRating.For(
            Without(_dish.FlagsJson, answers.Out),
            [.. kept.Where(f => DishGuess.IsOpen(f, answers)).Select(f => f.CanonicalName)],
            [.. kept.Select(f => new DishLine(f.CanonicalName, RoleOf(f), DishGuess.IsOpen(f, answers)))],
            [settings],
            _dish.FlagsVersion,
            language);
        // The reasons name a food like its chip: in the person's own word, where the rating only knows the German one.
        var shown = Visible.DistinctBy(f => f.CanonicalName).ToDictionary(f => f.CanonicalName, f => f.Name, StringComparer.OrdinalIgnoreCase);
        return estimate with { Points = [.. estimate.Points.Select(p => shown.TryGetValue(p.Key, out var name) ? p with { Name = name } : p)] };
    }

    private string RoleOf(GuessedFood food) => _dish.Main.Contains(food.CanonicalName) ? nameof(StructuralRole.Defining) : nameof(StructuralRole.Supporting);

    /// <summary>The flags without those of the foods taken out.</summary>
    private static string Without(string flagsJson, IReadOnlySet<string> names) =>
        names.Count == 0 || JsonNode.Parse(flagsJson) is not JsonArray flags
            ? flagsJson
            : new JsonArray([.. flags.Where(f => f?["canonical_name"]?.GetValue<string>() is not { } name || !names.Contains(name)).Select(f => f?.DeepClone())]).ToJsonString();
}
