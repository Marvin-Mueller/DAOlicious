using DAOlicious.Data;
using DAOlicious.Web.Articles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Kitchen how-tos on the cooking mode's screens (docs/features/techniques.md, wish 34b).</summary>
public sealed class StepHowToTests
{
    private const string Step =
        "Pflanzenöl in einer Pfanne bei mittlerer Hitze erhitzen und die Pfanne gut schwenken, bis es heiss ist. "
        + "Knoblauch kurz anschwitzen, dann die Zucchinischeiben zugeben und 5 Minuten goldgelb braten.";

    private static readonly IReadOnlyList<string> Parts = StepSplitter.Split(Step).Parts;

    private static StepTechnique Sweat(int step = 2) => new(step, Step.IndexOf("anschwitzen", StringComparison.Ordinal), "sweat");

    [Fact]
    public void GermanOffset_PicksTheScreenThatHoldsIt()
    {
        Assert.Equal(2, Parts.Count);

        Assert.Empty(StepHowTos.For([Sweat()], 2, 0, Step, Parts, original: true));
        Assert.Equal(["sweat"], StepHowTos.For([Sweat()], 2, 1, Step, Parts, original: true));
    }

    [Fact]
    public void Translation_OrOffsetPastTheText_UsesTheFirstScreen()
    {
        Assert.Equal(["sweat"], StepHowTos.For([Sweat()], 2, 0, "Sweat the garlic briefly.", ["Sweat the garlic briefly."], original: false));
        Assert.Equal(["sweat"], StepHowTos.For([new StepTechnique(2, 999, "sweat")], 2, 0, Step, Parts, original: true));
    }

    [Fact]
    public void OtherSteps_AndNoTags_ShowNothing()
    {
        Assert.Empty(StepHowTos.For([Sweat(step: 1)], 2, 1, Step, Parts, original: true));
        Assert.Empty(StepHowTos.For(null, 2, 1, Step, Parts, original: true));
        Assert.Empty(StepHowTos.For([], 2, 1, Step, Parts, original: true));
    }

    [Fact]
    public void ScreenShowsEachTechniqueOnce_InTextOrder_AtMostThree()
    {
        string[] one = ["Erst anschwitzen, ablöschen, blanchieren, unterheben."];
        IReadOnlyList<StepTechnique> tags =
        [
            new(0, 20, "deglaze"), new(0, 5, "sweat"), new(0, 5, "sweat"), new(0, 40, "fold-in"), new(0, 30, "blanch"),
        ];

        Assert.Equal(["sweat", "deglaze", "blanch"], StepHowTos.For(tags, 0, 0, one[0], one, original: true));
    }

    [Fact]
    public void Sheets_OnlyForTechniquesWithAHowTo_EachOnce()
    {
        var sheets = StepHowTos.Sheets([new(0, 0, "sweat"), new(3, 0, "sweat"), new(1, 0, "al-dente"), new(2, 0, "no-text-yet")]);

        Assert.Equal(["sweat", "al-dente"], sheets.Select(a => a.Id));
        Assert.All(sheets, a => Assert.Equal(Article.Technique, a.Kind));
        Assert.Null(StepHowTos.Article("no-text-yet"));
    }

    [Fact]
    public void StoredJson_IsReadLeniently()
    {
        Assert.Equal([new StepTechnique(2, 41, "sweat")], StepTechnique.Parse("""[{"step":2,"at":41,"id":"sweat"}]"""));
        Assert.Empty(StepTechnique.Parse(null));
        Assert.Empty(StepTechnique.Parse("[]"));
        Assert.Empty(StepTechnique.Parse("not json"));
        Assert.Equal(
            [new StepTechnique(0, 0, "poach")],
            StepTechnique.Parse("""[{"step":-1,"at":0,"id":"sweat"},{"step":0,"at":0,"id":"<script>"},{"step":0,"at":0,"id":"poach"}]"""));
    }

    [Fact]
    public void TechniqueArticle_NeedsNoSource_ButKnowledgeDoes()
    {
        const string Body = "## de\n# T\nshort: S\nText.\n\n## en\n# T\nshort: S\nText.\n\n## es\n# T\nshort: S\nText.\n";
        var technique = ArticleFile.Parse("a", "---\nid: a\nkind: technique\ntopics: technique:sweat\nsources:\nreviewed: 2026-12\n---\n\n" + Body);

        Assert.Equal(Article.Technique, technique.Kind);
        Assert.Empty(technique.Sources);
        Assert.Equal(ArticleFile.MaxTechniqueWords, technique.MaxWords);
        _ = Assert.Throws<FormatException>(() => ArticleFile.Parse("a", "---\nid: a\ntopics: technique:sweat\nsources:\nreviewed: 2026-12\n---\n\n" + Body));
        _ = Assert.Throws<FormatException>(() => ArticleFile.Parse("a", "---\nid: a\nkind: video\ntopics: technique:sweat\nsources: s\nreviewed: 2026-12\n---\n\n" + Body));
        Assert.True(ArticleTopics.IsKnown("technique:fold-in"));
        Assert.False(ArticleTopics.IsKnown("technique:Fold In"));
    }

    [Fact]
    public void Markup_NumberedSteps_BecomeAnOrderedList()
    {
        var html = ArticleMarkup.ToHtml(["Intro.", "", "1. Heat.", "2. Stir.", "- note"]);

        Assert.Equal("<p>Intro.</p><ol><li>Heat.</li><li>Stir.</li></ol><ul><li>note</li></ul>", html);
    }

    [Fact]
    public void EveryShippedHowTo_IsATechniqueTheIngestKnows()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "ingest", "daolicious_ingest", "techniques.json")))
        {
            root = root.Parent ?? throw new InvalidOperationException("techniques.json not found");
        }

        using var vocabulary = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root.FullName, "ingest", "daolicious_ingest", "techniques.json")));
        var ids = vocabulary.RootElement.GetProperty("techniques").EnumerateArray().Select(t => t.GetProperty("id").GetString()).ToHashSet();

        var howTos = ArticleCatalog.Shared.All.Where(a => a.Kind == Article.Technique).ToList();

        Assert.NotEmpty(howTos);
        Assert.All(howTos, a => Assert.Contains(a.Topics.Single()["technique:".Length..], ids));
    }
}
