using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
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

        var text = German.RecipeShare(recipe, "Person A und Person B");

        Assert.Equal(
            """
            Rahmschnitzel
            Mit Anpassung (bewertet für Person A und Person B)
            Zeit: 35 Min.

            Zutaten
            - 200 ml Rahm → Laktosefreier Rahm
            - 1 Zwiebel
            - 1 EL Essig (Weglassen)

            Zubereitung
            1. Anbraten.
            2. Rahm dazu.

            Original: https://example.org/rahmschnitzel

            Bewertet von DAOlicious nach der Liste. Teste deine eigene Grenze.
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

        var text = German.RecipeShare(recipe, "Person A");

        Assert.Contains("- 2 Eier\n- Salz\n\nAchtung\n- Eier (Huhn) (Weglassen)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_FoodOnlyTheStepsName_IsLeftOutInTheAdaptedViewAndANoteInTheOriginal()
    {
        var recipe = Recipe([Line("200 g Reis", "reis")], [Flag("Erdnüsse", "garnish", null, "erdnüsse") with { NamedIn = "step" }]) with
        {
            Instructions = ["Reis kochen.", "Reis mit Erdnüssen bestreuen."],
        };

        var adapted = German.RecipeShare(recipe, "Person A", leftOut: new HashSet<int>());
        var original = German.RecipeShare(recipe, "Person A");

        Assert.Contains("- 200 g Reis\nWeggelassen: Erdnüsse", adapted, StringComparison.Ordinal);
        Assert.DoesNotContain("Achtung", adapted, StringComparison.Ordinal);
        Assert.Contains("Achtung\n- Erdnüsse (Weglassen)", original, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_AdaptedView_NamesLeftOutLinesUnderTheListAndDropsThemFromTheSteps()
    {
        var recipe = Recipe(
            [Line("2 Karotten", "karotte"), new("1 EL Senf", "senf", 1, "EL", "Garnish")],
            [Flag("Senf", "garnish", null, "senf")]) with
        {
            Instructions = ["Karotten und Senf verrühren.", "Den Senf vorher 5 Minuten ruhen lassen."],
        };

        var text = German.RecipeShare(recipe, "Person A", leftOut: new HashSet<int> { 1 });

        Assert.Contains("- 2 Karotten\nWeggelassen: Senf\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("- 1 EL Senf", text, StringComparison.Ordinal);
        Assert.Contains("1. Karotten verrühren.\n2. Den Senf (weglassen) vorher", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_ManualRecipeHasNoSourceLine()
    {
        var text = German.RecipeShare(Recipe([Line("1 Apfel", "apfel")], [], source: "manual", verdict: Verdict.Green), "Person A");

        Assert.DoesNotContain("Original", text, StringComparison.Ordinal);
        Assert.StartsWith("Rahmschnitzel\nPasst (bewertet für Person A)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_FollowsLanguage()
    {
        var text = Texts.For(UiLanguage.English).RecipeShare(Recipe([Line("1 Apfel", "apfel")], []), "Person A");

        Assert.Contains("With changes (rated for Person A)", text, StringComparison.Ordinal);
        Assert.Contains("\nMethod\n1. Anbraten.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_OldRating_CarriesTheCaveat()
    {
        var recipe = Recipe([Line("1 Apfel", "apfel")], []);

        Assert.StartsWith("Rahmschnitzel\nMit Anpassung (bewertet für Person A)\nAlte Bewertung\n", German.RecipeShare(recipe, "Person A", legacy: true), StringComparison.Ordinal);
        Assert.DoesNotContain("Alte Bewertung", German.RecipeShare(recipe, "Person A"), StringComparison.Ordinal);
    }

    [Fact]
    public void Share_SecondFlagWithSameName_IsNotLost()
    {
        var recipe = Recipe(
            [Line("100 g Käse", "käse"), Line("1 Zwiebel", "zwiebel")],
            [
                Flag("Käse (Hart)", "main", new("Laktosefreier Käse", "", "Equivalent", ""), null),
                Flag("Käse (Weich)", "garnish", null, null),
            ]);

        var text = German.RecipeShare(recipe, "Person A");

        Assert.Contains("- 100 g Käse → Laktosefreier Käse\n- 1 Zwiebel\n\nAchtung\n- Käse (Weich) (Weglassen)\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("- Käse (Hart)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_SubstituteCaveatFollowsInBrackets()
    {
        var recipe = Recipe(
            [Line("50 g Butter", "butter")],
            [Flag("Butter", "main", new("Laktosefreie Butter", "Baking", "Noticeable", ""), "butter")]);

        var text = German.RecipeShare(recipe, "Person A");
        var detail = German.SwapDetail(recipe.Flags[0].SuggestedSubstitution!);

        Assert.NotNull(detail);
        Assert.Contains($"- 50 g Butter → Laktosefreie Butter ({detail})", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_SourceLinkStaysAsStored()
    {
        var text = German.RecipeShare(Recipe([Line("1 Apfel", "apfel")], [], source: "https://example.org/käsespätzle"), "Person A");

        Assert.Contains("Original: https://example.org/käsespätzle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_UsesTheLinesAsThePageRendersThem()
    {
        var recipe = Recipe([Line("200 ml Rahm", "rahm")], [Flag("Rahm", "main", new("Laktosefreier Rahm", "", "Equivalent", ""), "rahm")]);

        var text = German.RecipeShare(recipe, "Person A", line: _ => "400 ml Rahm");

        Assert.Contains("- 400 ml Rahm → Laktosefreier Rahm", text, StringComparison.Ordinal);
        Assert.DoesNotContain("200 ml", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Share_FollowsTheAdaptedView_WhenThePageShowsIt()
    {
        var recipe = Recipe(
            [Line("200 ml Rahm", "rahm"), Line("1 Zwiebel", "zwiebel")],
            [Flag("Rahm", "main", new("Laktosefreier Rahm", "", "Equivalent", "", Ratio: 0.5), "rahm")]);
        var adapted = AdaptedRecipe.For(recipe);

        var text = German.RecipeShare(recipe, "Person A", adapted: adapted);

        Assert.Contains("- 200 ml Laktosefreier Rahm (statt Rahm)\n", text, StringComparison.Ordinal);
        Assert.Contains("- 1 Zwiebel\n", text, StringComparison.Ordinal);
        Assert.Contains("2. Rahm → Laktosefreier Rahm (Menge × 0,5) dazu.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("→ Laktosefreier Rahm\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Query_CarriesTheChosenVersionToCookingMode()
    {
        Assert.Equal("", RecipeAdaptSwitch.Query(untranslated: false, version: null));
        Assert.Equal("", RecipeAdaptSwitch.Query(untranslated: false, version: "x"));
        Assert.Equal("?version=original", RecipeAdaptSwitch.Query(untranslated: false, version: "original"));
        Assert.Equal("?version=unsere", RecipeAdaptSwitch.Query(untranslated: false, version: "unsere"));
        Assert.Equal("?original=1&version=original", RecipeAdaptSwitch.Query(untranslated: true, version: "original"));
    }
}
