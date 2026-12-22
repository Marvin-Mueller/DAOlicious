using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.App.Demo;

/// <summary>
/// A few made-up recipes for the first app builds, until the app reads the household's recipes
/// through <c>DAOlicious.App.Core</c>. Own titles and texts, no third-party ones. They are stored
/// with flags like real ones, so the verdicts come from the same evaluation as on the server.
/// </summary>
public sealed class DemoRecipes
{
    private static readonly LoadDto FreeOfLoad = new("WellTolerated", false, "None", [], []);

    /// <summary>Whom the demo cooks for.</summary>
    public static IReadOnlyList<PersonProfile> People { get; } = [new("demo", "Robin", IntoleranceSettings.Default)];

    private readonly List<RecipeDetail> _recipes =
    [
        .. Stored().Select(recipe => recipe.EvaluatedFor([.. People.Select(p => p.Settings)])),
    ];

    /// <summary>The recipes as the list shows them.</summary>
    public IReadOnlyList<RecipeListItem> All =>
    [
        .. _recipes.Select(r => new RecipeListItem(r.Id, r.Title, "", r.Verdict, r.HasUnfixableCore,
            [.. r.Flags.Select(f => f.DisplayName)], TotalTimeMinutes: r.TotalTimeMinutes)),
    ];

    /// <summary>One recipe, evaluated for <see cref="People"/>; null when there is none.</summary>
    /// <param name="recipeId">The recipe.</param>
    public RecipeDetail? Find(string recipeId) => _recipes.Find(r => r.Id == recipeId);

    /// <summary>One reason of a recipe, null when there is none.</summary>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="number">Its position, from 1, blocking ingredients first.</param>
    public FlaggedIngredientDto? Flag(string recipeId, int number) =>
        Find(recipeId) is { } recipe ? FlagText.BlockingFirst(recipe.Flags).ElementAtOrDefault(number - 1) : null;

    private static IEnumerable<RecipeDetail> Stored() =>
    [
        Recipe("demo-1", "Hirse-Gemüse-Pfanne", 25, [],
            [
                Line("200 g Hirse", "hirse", 200, "g", "Defining", "grain"),
                Line("2 Zucchini", "zucchini", 2, null, "Supporting", "zucchini"),
                Line("2 Karotten", "karotte", 2, null, "Supporting", "carrot"),
                Line("2 EL Olivenöl", "olivenöl", 2, "EL", "Supporting", "oil"),
            ],
            [
                "Hirse heiss abspülen und in 400 ml Wasser 10 Minuten köcheln lassen.",
                "Karotten und Zucchini in Scheiben schneiden und im Öl 8 Minuten braten.",
                "Hirse unterheben und mit Salz abschmecken.",
            ]),
        Recipe("demo-2", "Kürbissuppe mit Rahm", 40,
            [
                Flag("Rahm", "rahm", "Supporting", "WellTolerated", "High", Swap("laktosefreier Rahm")),
            ],
            [
                Line("800 g Kürbis", "kürbis", 800, "g", "Defining", "pumpkin"),
                Line("300 g Kartoffeln", "kartoffel", 300, "g", "Supporting", "potato"),
                Line("200 ml Rahm", "rahm", 200, "ml", "Supporting", "cream"),
            ],
            [
                "Kürbis und Kartoffeln würfeln und knapp mit Wasser bedecken.",
                "25 Minuten weich kochen und fein pürieren.",
                "Rahm einrühren und nochmals erwärmen.",
            ]),
        Recipe("demo-3", "Ofenkartoffeln mit Kräuterquark", 50,
            [
                Flag("Quark", "quark", "Supporting", "WellTolerated", "High", Swap("laktosefreier Quark"), Swap("laktosefreier Frischkäse", "Acceptable")),
            ],
            [
                Line("1 kg Kartoffeln", "kartoffel", 1, "kg", "Defining", "potato"),
                Line("250 g Quark", "quark", 250, "g", "Supporting", "cream"),
                Line("1 Bund Schnittlauch", "schnittlauch", 1, "Bund", "Supporting", "chives"),
            ],
            [
                "Kartoffeln halbieren und bei 200 °C 40 Minuten backen.",
                "Schnittlauch schneiden und mit dem Quark verrühren.",
                "Den Quark zu den heissen Kartoffeln geben.",
            ]),
        Recipe("demo-4", "Shakshuka", 30,
            [
                Flag("Tomate", "tomate", "Defining", "Avoid", "None"),
            ],
            [
                Line("800 g Tomaten", "tomate", 800, "g", "Defining", "tomato"),
                Line("4 Eier", "ei", 4, null, "Defining", "egg"),
                Line("1 Peperoni", "peperoni", 1, null, "Supporting", "bell-pepper"),
            ],
            [
                "Peperoni und Tomaten würfeln und 15 Minuten einkochen.",
                "Vier Mulden drücken, die Eier hineingeben und zugedeckt 6 Minuten stocken lassen.",
            ]),
        Recipe("demo-5", "Reis mit Zucchini und Pouletstreifen", 35, [],
            [
                Line("250 g Reis", "reis", 250, "g", "Defining", "rice"),
                Line("400 g Pouletbrust", "pouletbrust", 400, "g", "Defining", "chicken"),
                Line("2 Zucchini", "zucchini", 2, null, "Supporting", "zucchini"),
            ],
            [
                "Reis nach Packung garen.",
                "Poulet in Streifen schneiden und 5 Minuten rundum anbraten.",
                "Zucchini dazugeben, 6 Minuten mitbraten und mit dem Reis anrichten.",
            ]),
    ];

    private static RecipeDetail Recipe(string id, string title, int minutes, IReadOnlyList<FlaggedIngredientDto> flags,
        IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<string> steps) =>
        new(id, title, "", Verdict.Green, false, lines, flags, steps, TotalTimeMinutes: minutes, Servings: 4);

    private static RecipeIngredientDto Line(string text, string name, double amount, string? unit, string role, string icon) =>
        new(text, name, amount, unit, role, Icon: icon);

    private static FlaggedIngredientDto Flag(string shown, string name, string role, string histamine, string lactose, params SubstitutionDto[] swaps) =>
        new(shown, role, histamine, [], FreshnessDependent: false, lactose, swaps.FirstOrDefault(), Alternatives: swaps, CanonicalName: name);

    private static SubstitutionDto Swap(string name, string quality = "Equivalent") => new(name, "Any", quality, "", FreeOfLoad);
}
