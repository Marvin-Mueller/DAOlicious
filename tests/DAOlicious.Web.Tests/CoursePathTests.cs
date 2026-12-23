using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Articles;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Cooking course paths (docs/features/course-paths.md): files, step matching and progress from the answers.</summary>
public sealed class CoursePathTests
{
    private const string Valid = """
        ---
        id: test
        for: LowFodmap
        reviewed: 2026-12
        step1: read: dao
        step2: cook: green category:hauptgericht
        step3: cook: yellow fresh
        ---

        ## de
        # Titel
        short: Kurz
        Einleitung.
        1. Lesen.
        2. Kochen.
        3. Noch mal kochen.

        ## en
        # Title
        short: Short
        Intro.
        1. Read.
        2. Cook.
        3. Cook again.

        ## es
        # Título
        short: Corto
        Intro.
        1. Lee.
        2. Cocina.
        3. Cocina otra vez.
        """;

    private static readonly DateOnly Day = new(2026, 12, 3);

    [Fact]
    public void EveryShippedPath_Parses_WithItsArticles_AndHasWordsWithinTheLimits()
    {
        var all = CoursePathCatalog.Shared.All;

        Assert.Contains(all, p => p.Id == "histamine-basics" && p.For == EliminationDiet.Histamine);
        foreach (var path in all)
        {
            Assert.InRange(path.Steps.Count, CoursePathFile.MinSteps, CoursePathFile.MaxSteps);
            foreach (var text in path.Texts.Values)
            {
                Assert.InRange(Words(text.Intro), 1, CoursePathFile.MaxIntroWords);
                Assert.All(text.Why, why => Assert.InRange(Words([why]), 1, CoursePathFile.MaxWhyWords));
            }
        }
    }

    [Fact]
    public void Parse_ReadsSteps_Diet_AndOneWhyLinePerStep()
    {
        var path = CoursePathFile.Parse("test", Valid);

        Assert.Equal(EliminationDiet.LowFodmap, path.For);
        Assert.Equal("dao", path.Steps[0].Article);
        Assert.Equal(["green", "category:hauptgericht"], path.Steps[1].Words);
        Assert.Equal(2, path.CookSteps.Count());
        Assert.Equal(["Lesen.", "Kochen.", "Noch mal kochen."], path.Texts["de"].Why);
        Assert.Equal(["Einleitung."], path.Texts["de"].Intro);
    }

    [Theory]
    [InlineData("step3: cook: yellow fresh", "step3: cook: yellow spicy")]
    [InlineData("step3: cook: yellow fresh", "step3: bake: yellow")]
    [InlineData("for: LowFodmap", "for: Lactose")]
    [InlineData("for: LowFodmap", "for: 1")]
    [InlineData("id: test", "id: other")]
    [InlineData("3. Cook again.", "")]
    [InlineData("step3: cook: yellow fresh\n", "")]
    public void Parse_RejectsUnknownWords_Diets_AndMissingWhyLines(string replace, string with)
    {
        _ = Assert.Throws<FormatException>(() => CoursePathFile.Parse("test", Valid.Replace(replace, with, StringComparison.Ordinal)));
    }

    [Fact]
    public void Load_RejectsAReadStepWithoutItsArticle()
    {
        var text = Valid.Replace("read: dao", "read: nope", StringComparison.Ordinal);

        _ = Assert.Throws<FormatException>(() => CoursePathCatalog.Load([("test", text)], ArticleCatalog.Shared));
    }

    [Fact]
    public void SwissVariants_ReadGermanWithSs()
    {
        var path = CoursePathCatalog.Shared.Find("histamine-basics")!;

        var text = CoursePathCatalog.Text(path, UiLanguage.Find("gsw-zh")!);

        Assert.DoesNotContain(text.Why, w => w.Contains('ß', StringComparison.Ordinal));
        Assert.StartsWith("Histaminarm", text.Title, StringComparison.Ordinal);
    }

    [Fact]
    public void Matches_ReadsVerdict_Category_OwnCategory_Main_AndFresh()
    {
        var fish = Item("fisch", Verdict.Green, tags: ["hauptgericht"], traits: FoodTraits.Fish, main: ["Lachs"]);
        var salad = Item("salat", Verdict.Yellow, tags: ["salat"]);

        Assert.True(Step("green category:hauptgericht").Matches(fish, null));
        Assert.False(Step("green category:hauptgericht").Matches(salad, null));
        Assert.True(Step("category:hauptgericht").Matches(salad, new RecipeExtras("salat", Tags: ["hauptgericht"])));
        Assert.False(Step("category:hauptgericht").Matches(fish, new RecipeExtras("fisch", Tags: ["suppe"])));
        Assert.True(Step("green fresh main:lachs").Matches(fish, null));
        Assert.False(Step("fresh").Matches(salad, null));
        Assert.True(Step("yellow").Matches(salad, null));
        Assert.False(new CourseStep("dao", []).Matches(fish, null));
    }

    [Fact]
    public void Recipes_PutGreenFirst_TakeAtMostThree_AndSkipDeletedOnes()
    {
        List<RecipeListItem> list = [Item("a", Verdict.Yellow), Item("b", Verdict.Green), Item("c", Verdict.Yellow), Item("d", Verdict.Yellow), Item("e", Verdict.Green)];
        var extras = new Dictionary<string, RecipeExtras> { ["e"] = new("e", DeletedAt: DateTimeOffset.UnixEpoch) };

        var recipes = CourseProgress.Recipes(Step("category:hauptgericht"), list, extras);

        Assert.Equal(["b", "a", "c"], recipes.Select(r => r.Id));
    }

    [Fact]
    public void Recipes_PutUncheckedOnesLast()
    {
        List<RecipeListItem> list = [Item("unchecked", Verdict.Yellow) with { Unchecked = ["Sumach"] }, Item("swap", Verdict.Yellow), Item("green", Verdict.Green)];

        var recipes = CourseProgress.Recipes(Step("category:hauptgericht"), list, new Dictionary<string, RecipeExtras>());

        Assert.Equal(["green", "swap", "unchecked"], recipes.Select(r => r.Id));
    }

    [Fact]
    public void Answers_TakeEachPersonsLatestAnswer_OnAnyDishOfTheStep()
    {
        List<RecipeListItem> list = [Item("a", Verdict.Green), Item("b", Verdict.Green), Item("rot", Verdict.Yellow)];
        var extras = new Dictionary<string, RecipeExtras>
        {
            ["a"] = new("a", Tried: [new("lena", true, Day), new("sam", true, Day)]),
            ["b"] = new("b", Tried: [new("lena", false, Day.AddDays(2))]),
            ["rot"] = new("rot", Tried: [new("kim", true, Day)]),
        };
        var step = Step("green");

        var answers = CourseProgress.Answers(step, list, extras, ["lena", "sam", "kim"]);

        Assert.Equal([new StepAnswer("lena", false, Day.AddDays(2)), new StepAnswer("sam", true, Day)], answers);
    }

    [Fact]
    public void Done_CountsCookStepsWithAnAnswer_PerPerson()
    {
        var path = CoursePathFile.Parse("test", Valid);
        List<RecipeListItem> list = [Item("main", Verdict.Green), Item("fish", Verdict.Yellow, tags: ["vorspeise"], traits: FoodTraits.Fish)];
        var extras = new Dictionary<string, RecipeExtras>
        {
            ["main"] = new("main", Tried: [new("lena", true, Day)]),
            ["fish"] = new("fish", Tried: [new("lena", false, Day)]),
        };

        Assert.Equal(2, CourseProgress.Done(path, "lena", list, extras));
        Assert.Equal(0, CourseProgress.Done(path, "sam", list, extras));
    }

    private static CourseStep Step(string words) => new(null, words.Split(' '));

    private static RecipeListItem Item(string id, Verdict verdict, IReadOnlyList<string>? tags = null, FoodTraits? traits = null, IReadOnlyList<string>? main = null) =>
        new(id, id, "", verdict, false, [], Tags: tags ?? ["hauptgericht"], Traits: traits, MainIngredients: main);

    private static int Words(IEnumerable<string> lines) => lines.Sum(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
}
