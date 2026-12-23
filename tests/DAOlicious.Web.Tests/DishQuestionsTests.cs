using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;

namespace DAOlicious.Web.Tests;

/// <summary>Questions per dish in the menu's language (ADR 0033).</summary>
public sealed class DishQuestionsTests
{
    private static readonly AllergyCardTemplates Templates = AllergyCardTemplates.Shared;

    private static CardLanguage Italian => Templates.Pick("it", "de");

    private static SavedDish Dish(params SavedDishLine[] lines) => new("Spaghetti al pomodoro", lines, "[]", [], 6);

    [Fact]
    public void ReplaceableDescribedPoint_IsAskedInTheMenusOwnWords()
    {
        var dish = Dish(new("pomodoro fresco", false, "tomate"), new("panna", false, "rahm"));
        var estimate = new DishEstimateResult(DishAnswer.Ask, [new("rahm", Likely: false)]);

        Assert.Equal(["Si può preparare senza panna?"], DishQuestions.For(dish, estimate, Italian));
    }

    /// <summary>Cream on the risotto, milk only likely in the panna cotta; both translated for the UI.</summary>
    private const string TranslatedFlags = """
        [{"display_name": "Rahm", "display_names": {"en": "Cream", "es": "Nata", "de-DE": "Sahne (Rahm)"}, "canonical_name": "rahm", "role": "supporting", "histamine_class": "Compatible", "lactose": "High"},
         {"display_name": "Milch", "display_names": {"en": "Milk", "es": "Leche"}, "canonical_name": "Milch", "role": "supporting", "histamine_class": "Compatible", "lactose": "High"}]
        """;

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    [InlineData("de-DE")]
    [InlineData(null)]
    public void Questions_DoNotDependOnTheUiLanguage(string? uiLanguage)
    {
        // Points carry the display name of the UI language; questions must match on the canonical name.
        var language = uiLanguage is null ? null : new ContentLanguage([uiLanguage]);
        var risotto = new SavedDish("Risotto ai funghi", [new("riso", false), new("panna", false, "rahm", "Supporting")], TranslatedFlags, ["Milch"], 6);
        var pannaCotta = new SavedDish("Panna cotta", [new("frutti di bosco", false), new("Milch", true, "Milch")], TranslatedFlags, ["Milch"], 6);
        DishLine[] risottoLines = [new("rahm", "Supporting")];

        var risottoEstimate = DishRating.For(TranslatedFlags, ["Milch"], risottoLines, [], RecipeDbSchema.FlagsVersion, language);
        var pannaCottaEstimate = DishRating.For(TranslatedFlags, ["Milch"], [new("Milch", "Supporting", Likely: true)], [], RecipeDbSchema.FlagsVersion, language);

        Assert.Contains("Si può preparare senza panna?", DishQuestions.For(risotto, risottoEstimate, Italian));
        Assert.Contains("Contiene latte?", DishQuestions.For(pannaCotta, pannaCottaEstimate, Italian));
    }

    [Fact]
    public void DefiningPoint_IsNotAskedWithout_ButByTheGeneralQuestion()
    {
        // Cream carries a panna cotta: replaceable by lactose-free cream, never left out.
        var dish = Dish(new("panna", false, "rahm", "Defining"), new("frutti di bosco", false));
        var estimate = new DishEstimateResult(DishAnswer.Ask, [new("rahm", Likely: false)]);

        Assert.Equal([Italian[DishQuestions.HowKey]], DishQuestions.For(dish, estimate, Italian));
    }

    [Fact]
    public void LoadBearingPoint_IsNeverAskedAbout_OnlyTheOthers()
    {
        // The tomato carries the dish: "without tomato" would suggest a swap the rating says does not work.
        var dish = Dish(new("pomodoro fresco", false, "tomate"), new("panna", false, "rahm"));
        var blocking = new DishPoint("Tomate", Likely: false, Blocking: true);

        Assert.Empty(DishQuestions.For(dish, new DishEstimateResult(DishAnswer.ProbablyNot, [blocking]), Italian));
        Assert.Equal(
            ["Si può preparare senza panna?"],
            DishQuestions.For(dish, new DishEstimateResult(DishAnswer.ProbablyNot, [blocking, new("rahm", Likely: false)]), Italian));
    }

    [Fact]
    public void LikelyPoints_AreNamedInTheMenusLanguage_OneQuestionEach()
    {
        var dish = Dish(new("Parmesan", true, "Parmesan"), new("Butter", true, "Butter"));
        var estimate = new DishEstimateResult(DishAnswer.Ask, [new("Parmesan", Likely: true), new("butter", Likely: true)]);

        Assert.Equal(["Contiene parmigiano?", "Contiene burro?"], DishQuestions.For(dish, estimate, Italian));
        Assert.Equal(["Does it contain parmesan?", "Does it contain butter?"], DishQuestions.For(dish, estimate, Templates.Pick("en", "de")));
    }

    [Fact]
    public void NoPoints_OrPointsWithoutAName_AskHowTheDishIsMade_Once()
    {
        // An older saved menu has no canonical names on its lines.
        var old = Dish(new("pomodoro", false), new("panna", false));
        var estimate = new DishEstimateResult(DishAnswer.Ask, [new("Tomate", false), new("rahm", false), new("Unbekannt", true)]);
        var how = Italian[DishQuestions.HowKey];

        Assert.Equal([how], DishQuestions.For(old, estimate, Italian));
        Assert.Equal([how], DishQuestions.For(old, new DishEstimateResult(DishAnswer.Ask, []), Italian));
    }

    [Fact]
    public void SameWordingTwice_IsAskedOnce()
    {
        var dish = Dish(new("pomodoro", false, "tomate"), new("pomodoro", false, "tomatenmark"));
        var estimate = new DishEstimateResult(DishAnswer.Ask, [new("tomate", false), new("tomatenmark", false)]);

        _ = Assert.Single(DishQuestions.For(dish, estimate, Italian));
    }

    [Fact]
    public void EveryCardLanguage_HasTheQuestions_AndAFoodNameForEveryLikelyIngredient()
    {
        var likely = LikelyIngredients();
        Assert.NotEmpty(likely);
        foreach (var lang in Templates.Languages)
        {
            foreach (var key in DishQuestions.Keys.Concat(likely.Select(name => DishQuestions.FoodPrefix + name)))
            {
                Assert.True(
                    lang.Texts.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text),
                    $"Dish question template '{key}' is missing in '{lang.Code}' (EatingOut/allergy-card.json).");
            }

            Assert.Contains("{0}", lang[DishQuestions.WithoutKey], StringComparison.Ordinal);
            Assert.Contains("{0}", lang[DishQuestions.ContainsKey], StringComparison.Ordinal);
        }
    }

    /// <summary>The likely ingredients of hidden-ingredients.json, types and components (the Knowledge data the ingest adds to dishes).</summary>
    private static List<string> LikelyIngredients()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "deploy")))
        {
            dir = dir.Parent;
        }

        var path = Path.Combine(dir?.FullName ?? throw new InvalidOperationException("repo root not found"), "src", "DAOlicious.Knowledge", "data", "hidden-ingredients.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        return [.. doc.RootElement.GetProperty("types").EnumerateArray()
            .Concat(doc.RootElement.GetProperty("components").EnumerateArray())
            .SelectMany(t => t.GetProperty("likely").EnumerateArray())
            .Select(l => l.GetString()!)
            .Distinct(StringComparer.Ordinal)];
    }
}
