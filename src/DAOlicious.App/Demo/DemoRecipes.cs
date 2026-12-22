using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.App.Demo;

/// <summary>
/// A few made-up recipes for the first app build (18c-3b), until the app reads the household's
/// recipes through <c>DAOlicious.App.Core</c> (18c-2b). Own titles, no third-party texts.
/// </summary>
public sealed class DemoRecipes
{
    private static readonly LoadDto FreeOfLoad = new("WellTolerated", false, "None", [], []);

    /// <summary>The recipes as the list shows them.</summary>
    public IReadOnlyList<RecipeListItem> All { get; } =
    [
        new("demo-1", "Hirse-Gemüse-Pfanne", "", Verdict.Green, false, [], TotalTimeMinutes: 25),
        new("demo-2", "Kürbissuppe mit Kokosmilch", "", Verdict.Yellow, false, ["Zwiebel"], TotalTimeMinutes: 40),
        new("demo-3", "Ofenkartoffeln mit Kräuterquark", "", Verdict.Yellow, false, ["Quark"], TotalTimeMinutes: 50),
        new("demo-4", "Shakshuka", "", Verdict.Red, true, ["Tomate"], TotalTimeMinutes: 30),
        new("demo-5", "Reis mit Zucchini und Pouletstreifen", "", Verdict.Green, false, [], TotalTimeMinutes: 35),
    ];

    /// <summary>Whom the demo cooks for.</summary>
    public IReadOnlyList<PersonProfile> People { get; } = [new("demo", "Robin", IntoleranceSettings.Default)];

    private readonly Dictionary<string, IReadOnlyList<FlaggedIngredientDto>> _flags = new(StringComparer.Ordinal)
    {
        ["demo-3"] =
        [
            new("Quark", "Supporting", "WellTolerated", [], FreshnessDependent: false, Lactose: "High",
                new SubstitutionDto("laktosefreier Quark", "Any", "Equivalent", "", FreeOfLoad),
                Alternatives:
                [
                    new SubstitutionDto("laktosefreier Quark", "Any", "Equivalent", "", FreeOfLoad),
                    new SubstitutionDto("laktosefreier Frischkäse", "Any", "Acceptable", "", FreeOfLoad),
                ]),
        ],
        ["demo-4"] =
        [
            new("Tomate", "Defining", "Avoid", ["HistamineLiberator"], FreshnessDependent: false, Lactose: "None", SuggestedSubstitution: null),
        ],
    };

    /// <summary>What is marked in a recipe, blocking ingredients first.</summary>
    /// <param name="recipeId">The recipe.</param>
    public IReadOnlyList<FlaggedIngredientDto> FlagsOf(string recipeId) => _flags.GetValueOrDefault(recipeId) ?? [];

    /// <summary>One reason of a recipe, null when there is none.</summary>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="number">Its position, from 1.</param>
    public FlaggedIngredientDto? Flag(string recipeId, int number) => FlagsOf(recipeId).ElementAtOrDefault(number - 1);
}
