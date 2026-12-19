using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.App.Demo;

/// <summary>
/// A few made-up recipes for the first app build (18c-3b), until the app reads the household's
/// recipes through <c>DAOlicious.App.Core</c> (18c-2b). Own titles, no third-party texts.
/// </summary>
public sealed class DemoRecipes
{
    /// <summary>The recipes as the list shows them.</summary>
    public IReadOnlyList<RecipeListItem> All { get; } =
    [
        new("demo-1", "Hirse-Gemüse-Pfanne", "", Verdict.Green, false, [], TotalTimeMinutes: 25),
        new("demo-2", "Kürbissuppe mit Kokosmilch", "", Verdict.Yellow, false, ["Zwiebel"], TotalTimeMinutes: 40),
        new("demo-3", "Ofenkartoffeln mit Kräuterquark", "", Verdict.Yellow, false, ["Quark"], TotalTimeMinutes: 50),
        new("demo-4", "Shakshuka", "", Verdict.Red, true, ["Tomate"], TotalTimeMinutes: 30),
        new("demo-5", "Reis mit Zucchini und Pouletstreifen", "", Verdict.Green, false, [], TotalTimeMinutes: 35),
    ];
}
