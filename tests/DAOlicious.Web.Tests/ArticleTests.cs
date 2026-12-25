using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Articles;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>Knowledge articles (ADR 0041): file format, renderer, catalog, topic map and the shipped articles.</summary>
public sealed class ArticleTests
{
    private const string Sources = """[{"id":"s1","author":"A","title":"T","publisher":"P","year":2020,"url":"https://example.org"}]""";

    private static string File(string id = "a", string topics = "fresh", string sources = "s1", string de = "Text mit Straße.") => $"""
        ---
        id: {id}
        topics: {topics}
        sources: {sources}
        reviewed: 2026-12
        ---

        ## de
        # Titel
        short: Kurz
        {de}

        ## en
        # Title
        short: Short
        Text.

        ## es
        # Título
        short: Corto
        Texto.
        """;

    private static FlaggedIngredientDto Flag(string role = "garnish", string[]? mechanisms = null, bool fresh = false, SubstitutionDto? sub = null) =>
        new("Zutat", role, "Avoid", mechanisms ?? [], fresh, "High", sub);

    [Fact]
    public void Parse_ReadsFrontMatterAndEveryLanguage()
    {
        var article = ArticleFile.Parse("a", File(topics: "fresh lactose"));

        Assert.Equal(["fresh", "lactose"], article.Topics);
        Assert.Equal(["s1"], article.Sources);
        Assert.Equal(new DateOnly(2026, 12, 1), article.Reviewed);
        Assert.Equal("Titel", article.Texts["de"].Title);
        Assert.Equal("Kurz", article.Texts["de"].ShortTitle);
        Assert.Equal(["Text mit Straße."], article.Texts["de"].Body);
    }

    [Theory]
    [InlineData("b", "fresh", "s1", "id")]
    [InlineData("a", "", "s1", "topic")]
    [InlineData("a", "fresh", "", "source")]
    public void Parse_Fails_WithTheFileName(string id, string topics, string sources, string expected)
    {
        var ex = Assert.Throws<FormatException>(() => ArticleFile.Parse("a", File(id, topics, sources)));

        Assert.Contains("Articles/a.md", ex.Message, StringComparison.Ordinal);
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_Fails_WhenALanguageIsMissing()
    {
        var text = File()[..File().IndexOf("## es", StringComparison.Ordinal)];

        var ex = Assert.Throws<FormatException>(() => ArticleFile.Parse("a", text));

        Assert.Contains("es", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Markup_RendersParagraphsListsAndBold_AndEncodesTheRest()
    {
        var html = ArticleMarkup.ToHtml(["Eins", "zwei <b>.", "", "- **Fett:** a", "  weiter", "- b", "Danach"]);

        Assert.Equal(
            "<p>Eins zwei &lt;b&gt;.</p><ul><li><strong>Fett:</strong> a weiter</li><li>b</li></ul><p>Danach</p>",
            html);
    }

    [Fact]
    public void Catalog_FindsByTopic_InOrder_WithoutDuplicates()
    {
        var catalog = ArticleCatalog.Load([("a", File("a", "fresh lactose")), ("b", File("b", "personal"))], Sources);

        var found = catalog.For(["personal", "fresh", "lactose", "trait:Gluten"]);

        Assert.Equal(["b", "a"], found.Select(a => a.Id));
    }

    [Fact]
    public void Catalog_Rejects_UnknownTopic_UnknownSource_AndTopicsClaimedTwice()
    {
        _ = Assert.Throws<FormatException>(() => ArticleCatalog.Load([("a", File(topics: "parmesan"))], Sources));
        _ = Assert.Throws<FormatException>(() => ArticleCatalog.Load([("a", File(sources: "nope"))], Sources));
        _ = Assert.Throws<FormatException>(() => ArticleCatalog.Load([("a", File("a")), ("b", File("b"))], Sources));
    }

    [Fact]
    public void Text_SwissVariantsReadGermanWithSs_OthersTheirOwn()
    {
        var article = ArticleFile.Parse("a", File());

        Assert.Equal(["Text mit Straße."], ArticleCatalog.Text(article, UiLanguage.German).Body);
        Assert.Equal(["Text mit Strasse."], ArticleCatalog.Text(article, UiLanguage.Zurich).Body);
        Assert.Equal(["Text mit Strasse."], ArticleCatalog.Text(article, UiLanguage.SwissGerman).Body);
        Assert.Equal("Título", ArticleCatalog.Text(article, UiLanguage.Spanish).Title);
    }

    [Theory]
    [InlineData("mechanism:DaoInhibitor", true)]
    [InlineData("trait:Gluten", true)]
    [InlineData("role:Defining", true)]
    [InlineData("small-amounts", true)]
    [InlineData("mechanism:None", false)]
    [InlineData("trait:Vegan", false)]
    [InlineData("parmesan", false)]
    public void IsKnown_AcceptsOnlyEnumValuesAndNamedKeys(string topic, bool known) =>
        Assert.Equal(known, ArticleTopics.IsKnown(topic));

    [Fact]
    public void For_FollowsTheReason_HistamineFreshLactoseTraitsPersonalRole()
    {
        var flag = Flag(role: "defining", mechanisms: ["HighHistamineContent", "HistamineLiberator"], fresh: true);

        var topics = ArticleTopics.For(flag, new Concerns(true, true, FoodTraits.Gluten, FoodTraits.Mustard, Personal: true));

        Assert.Equal(
            ["mechanism:HighHistamineContent", "mechanism:HistamineLiberator", "fresh", "lactose", "trait:Gluten", "trait:Mustard", "personal", "role:Defining"],
            topics);
    }

    [Fact]
    public void For_ListedWithoutMechanism_IsTheHistamineTopic_AndOnlyForTheAxesThatMatter()
    {
        Assert.Equal(["histamine"], ArticleTopics.For(Flag(), new Concerns(true, false, FoodTraits.None, FoodTraits.None)));

        // A lactose-only audience never gets the histamine articles.
        Assert.Equal(["lactose"], ArticleTopics.For(Flag(mechanisms: ["HighHistamineContent"], fresh: true), new Concerns(false, true, FoodTraits.None, FoodTraits.None)));
    }

    [Fact]
    public void For_ARowWithASubstitute_DoesNotBlock()
    {
        var sub = new SubstitutionDto("Ersatz", "Always", "Same", "");

        Assert.DoesNotContain(ArticleTopics.Defining, ArticleTopics.For(Flag(role: "defining", sub: sub), new Concerns(false, true, FoodTraits.None, FoodTraits.None)));
    }

    [Fact]
    public void ForSettings_NamesWhatTheyAvoid_InOrder_WithoutDietTraits()
    {
        var robin = new IntoleranceSettings(true, false, true, Diet: Diet.Vegan, Avoid: FoodTraits.Gluten)
        {
            Tolerated = ["Spinat"],
        };
        var guest = new IntoleranceSettings(false, true, false, Avoid: FoodTraits.Gluten | FoodTraits.Celery)
        {
            SmallAmountsFine = FoodTraits.Celery,
        };

        Assert.Equal(
            ["histamine", "lactose", "trait:Gluten", "trait:Celery", "personal", "small-amounts"],
            ArticleTopics.ForSettings([robin, guest]));

        // A vegan diet alone brings no allergen topics (milk, egg, fish are not ticked by hand).
        Assert.Empty(ArticleTopics.ForSettings([new IntoleranceSettings(false, false, false, Diet: Diet.Vegan)]));
    }

    [Fact]
    public void ForAdvice_FollowsEachAnswer_ProblemsByReason_OwnExperienceAsPersonal()
    {
        var flag = Flag(mechanisms: ["DaoInhibitor"]);
        IngredientAdvice[] answers =
        [
            new(Verdict.Green, null, null, false, flag),
            new(Verdict.Red, null, new Concerns(true, false, FoodTraits.None, FoodTraits.None), false, flag),
            new(Verdict.Green, null, null, true, flag),
            new(Verdict.Red, null, new Concerns(true, false, FoodTraits.None, FoodTraits.None), false, flag),
        ];

        Assert.Equal(["mechanism:DaoInhibitor", "personal"], ArticleTopics.ForAdvice(answers));
        Assert.Empty(ArticleTopics.ForAdvice([new(Verdict.Green, null, null, false, flag)]));
    }

    [Fact]
    public void Shipped_ArticlesLoad_WithAllLanguages_WithinTheLengthLimit()
    {
        var all = ArticleCatalog.Shared.All;

        Assert.Equal(
            ["rating", "al-dente", "allergens", "alpha-gal", "buckwheat", "dao", "fodmap", "fresh-and-leftovers", "histamine-in-food", "lactose", "latex-fruits", "ltp-allergy", "nickel", "poach", "pollen", "rye", "salicylates", "small-amounts", "sweat"],
            all.Select(a => a.Id));
        foreach (var article in all)
        {
            foreach (var code in ArticleFile.Languages)
            {
                var words = article.Texts[code].Words;
                Assert.True(words <= article.MaxWords, $"{article.Id} ({code}) has {words} words, at most {article.MaxWords}");
            }

            Assert.All(article.Sources, s => Assert.NotNull(ArticleCatalog.Shared.Source(s)));
        }
    }

    [Fact]
    public void Shipped_EveryHistamineMechanism_HasAnArticle()
    {
        var mechanisms = Enum.GetValues<HistamineMechanisms>().Where(m => long.IsPow2((long)m)).Select(m => $"mechanism:{m}");

        Assert.All(mechanisms, m => Assert.Single(ArticleCatalog.Shared.For([m])));
    }

    [Fact]
    public void Shipped_EveryAllergenSugarAndSensitivityTrait_HasAnArticle()
    {
        // Diet traits, legumes and nightshades get their articles in a later stage.
        const FoodTraits later = FoodTraits.Meat | FoodTraits.Pork | FoodTraits.Honey | FoodTraits.AnimalRennet
            | FoodTraits.Insects | FoodTraits.Alcohol | FoodTraits.Legumes | LegumeKinds.All | FoodTraits.Nightshades;
        var traits = Enum.GetValues<FoodTraits>()
            .Where(t => long.IsPow2((long)t) && !later.HasFlag(t))
            .Select(t => $"trait:{t}");

        Assert.All(traits, t => Assert.Single(ArticleCatalog.Shared.For([t])));
    }
}
