using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

public sealed class RecipeShareTextTests
{
    private static readonly Texts German = Texts.For(UiLanguage.German);

    private static RecipeIngredientDto Line(string raw, string canonical) => new(raw, canonical, null, null, "Main");

    private static FlaggedIngredientDto Flag(string name, string role, SubstitutionDto? sub, string? canonical) =>
        new(name, role, "Avoid", ["HighHistamineContent"], false, "None", sub, CanonicalName: canonical);

    private static RecipeDetail Recipe(
        IReadOnlyList<RecipeIngredientDto> ingredients,
        IReadOnlyList<FlaggedIngredientDto> flags,
        string source = "https://example.org/rahmschnitzel",
        Verdict verdict = Verdict.Yellow) =>
        new("r1", "Rahmschnitzel", source, verdict, false, ingredients, flags, ["Anbraten.", "Rahm dazu."], TotalTimeMinutes: 35);

    [Fact]
    public void Share_PutsSubstituteAndActionIntoTheLines()
    {
        var recipe = Recipe(
            [Line("200 ml Rahm", "rahm"), Line("1 Zwiebel", "zwiebel"), Line("1 EL Essig", "essig")],
            [
                Flag("Rahm", "main", new("Laktosefreier Rahm", "", "Equivalent", ""), "rahm"),
                Flag("Essig", "garnish", null, "essig"),
            ]);

        var text = German.RecipeShare(recipe, "Marvin und Robin");

        Assert.Equal(
            """
            Rahmschnitzel
            Mit Anpassung (bewertet für Marvin und Robin)
            Zeit: 35 Min.

            Zutaten
            - 200 ml Rahm → Laktosefreier Rahm
            - 1 Zwiebel
            - 1 EL Essig (Weglassen)

            Zubereitung
            1. Anbraten.
            2. Rahm dazu.

            Original: https://example.org/rahmschnitzel
            """.ReplaceLineEndings("\n"),
            text);
    }

    [Fact]
    public void Share_LabelCheckIsNotShownAsSubstitute()
    {
        var recipe = Recipe(
            [Line("1 Würfel Bouillon", "bouillon")],
            [Flag("Bouillon", "main", new("Bouillon", "", "Equivalent", "", LabelCheck: true), "bouillon")]);

        Assert.Contains("- 1 Würfel Bouillon (Etikett prüfen)", German.RecipeShare(recipe, "Alle"), StringComparison.Ordinal);
    }

    [Fact]
    public void Share_UnmatchedFlags_FollowAsNoteSoNothingLooksSafe()
    {
        var recipe = Recipe(
            [Line("2 Eier", "ei"), Line("Salz", "salz")],
            [Flag("Eier (Huhn)", "main", null, null)]);

        var text = German.RecipeShare(recipe, "Robin");

        Assert.Contains("- 2 Eier\n- Salz\n\nAchtung\n- Eier (Huhn) (Weglassen oder sparsam)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_ManualRecipeHasNoSourceLine()
    {
        var text = German.RecipeShare(Recipe([Line("1 Apfel", "apfel")], [], source: "manual", verdict: Verdict.Green), "Robin");

        Assert.DoesNotContain("Original", text, StringComparison.Ordinal);
        Assert.StartsWith("Rahmschnitzel\nPasst (bewertet für Robin)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_FollowsLanguage()
    {
        var text = Texts.For(UiLanguage.English).RecipeShare(Recipe([Line("1 Apfel", "apfel")], []), "Robin");

        Assert.Contains("With changes (rated for Robin)", text, StringComparison.Ordinal);
        Assert.Contains("\nMethod\n1. Anbraten.", text, StringComparison.Ordinal);
    }
}
