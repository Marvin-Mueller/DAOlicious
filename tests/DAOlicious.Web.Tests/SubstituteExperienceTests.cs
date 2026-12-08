using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Hat der Ersatz geklappt?" (wish 36c): the household's answers, the rows of the question and
/// the recipe reader that applies the household's order everywhere.
/// </summary>
public sealed class SubstituteExperienceTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 8);
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);

    private static readonly SubstitutionDto LactoseFree = new(
        "Laktosefreie Sahne", "Any", "Equivalent", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["Milk"], []),
        ToDisplayNames: new Dictionary<string, string> { ["en"] = "Lactose-free cream" });

    private static readonly SubstitutionDto Oat = new(
        "Haferrahm", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", [], []),
        ToDisplayNames: new Dictionary<string, string> { ["en"] = "Oat cream" });

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-swap-worked-" + Guid.NewGuid().ToString("N"));
    private readonly SubstituteExperienceStore _store;

    public SubstituteExperienceTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _store = new SubstituteExperienceStore(Path.Combine(_dir, SubstituteExperienceStore.FileName));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static RecipeDetail Gratin(string id = "gratin") => new(
        id, "Kartoffelgratin", "manual", Verdict.Yellow, false,
        [new("200 ml Sahne", "sahne", 200, "ml", "Supporting")],
        [new("Sahne", "supporting", "WellTolerated", [], false, "High", LactoseFree,
            Contains: ["Milk"], Alternatives: [LactoseFree, Oat], CanonicalName: "sahne",
            DisplayNames: new Dictionary<string, string> { ["en"] = "Cream" })],
        []);

    [Fact]
    public void Store_OneAnswerPerSubstituteRecipeAndDay_BalanceOverAll()
    {
        Assert.True(_store.Set("sahne", "Haferrahm", "gratin", Day, worked: true));
        Assert.True(_store.Set("sahne", "haferrahm", "gratin", Day, worked: false)); // same day: replaces
        Assert.True(_store.Set("sahne", "Haferrahm", "suppe", Day, worked: false));
        Assert.True(_store.Set("sahne", "Haferrahm", "gratin", Day.AddDays(1), worked: true));
        Assert.False(_store.Set("sahne", "  ", "gratin", Day, worked: true));
        Assert.False(_store.Set("sahne", new string('x', SubstituteExperienceStore.MaxNameLength + 1), "gratin", Day, worked: true));

        var reloaded = new SubstituteExperienceStore(_store.FilePath);
        Assert.Equal(3, reloaded.All().Count);
        Assert.Equal(2, reloaded.ForRecipe("gratin").Count);
        Assert.Equal(-1, reloaded.Balance()("Sahne", "HAFERRAHM"));
        Assert.Equal(0, reloaded.Balance()("sahne", "Laktosefreie Sahne"));
    }

    [Fact]
    public void Store_BrokenFile_HasNoAnswers()
    {
        File.WriteAllText(_store.FilePath, "{kaputt");
        Assert.Empty(_store.All());
    }

    [Fact]
    public void Reader_AppliesTheHouseholdOrder_InEveryLanguage()
    {
        var inner = new Fake(Gratin());
        var reader = new RankedRecipeQuery(inner, _store);
        Assert.Equal("Laktosefreie Sahne", reader.GetById("gratin")!.EvaluatedFor([LactoseOnly]).Flags[0].SuggestedSubstitution!.ToDisplay);

        _ = _store.Set("sahne", "Laktosefreie Sahne", "gratin", Day, worked: false);

        Assert.Equal("Haferrahm", reader.GetById("gratin")!.EvaluatedFor([LactoseOnly]).Flags[0].SuggestedSubstitution!.ToDisplay);
        Assert.Equal("Oat cream", reader.GetById("gratin", English)!.EvaluatedFor([LactoseOnly]).Flags[0].SuggestedSubstitution!.ToDisplay);
        Assert.Equal(Verdict.Yellow, reader.GetById("gratin")!.EvaluatedFor([LactoseOnly]).Verdict);
        Assert.Null(reader.GetById("missing"));
    }

    [Fact]
    public void Rows_TheChosenSubstitute_PlusAnsweredOnes_WithShownNames()
    {
        var reader = new RankedRecipeQuery(new Fake(Gratin()), _store);
        var rows = SubstituteWorked.Rows(reader.GetById("gratin")!, reader.GetById("gratin", English)!, [LactoseOnly], []);
        var row = Assert.Single(rows);
        Assert.Equal(("sahne", "Laktosefreie Sahne", "Cream", "Lactose-free cream"),
            (row.Original, row.Substitute, row.OriginalShown, row.SubstituteShown));
        Assert.Null(row.Answer);

        // After "no" the next substitute is used; the answered one stays with its answer.
        _ = _store.Set("sahne", "Laktosefreie Sahne", "gratin", Day, worked: false);
        rows = SubstituteWorked.Rows(reader.GetById("gratin")!, reader.GetById("gratin")!, [LactoseOnly], _store.ForRecipe("gratin"));
        Assert.Equal(["Haferrahm", "Laktosefreie Sahne"], rows.Select(r => r.Substitute));
        Assert.Equal([null, false], rows.Select(r => r.Answer?.Worked));
    }

    [Fact]
    public void Rows_NoneWhenNobodyNeedsASubstitute()
    {
        var gratin = Gratin();
        Assert.Empty(SubstituteWorked.Rows(gratin, gratin, [IntoleranceSettings.Default with { LactoseActive = false }], []));
    }

    [Theory]
    [InlineData("sahne", "Haferrahm", true)]
    [InlineData("SAHNE", "haferrahm", true)]
    [InlineData("sahne", "Sojasahne", false)]
    [InlineData("butter", "Haferrahm", false)]
    public void Belongs_OnlyStoredSubstitutesOfTheRecipe(string original, string substitute, bool expected) =>
        Assert.Equal(expected, SubstituteWorked.Belongs(Gratin(), original, substitute));

    private static readonly ContentLanguage English = new(["en"]);

    private sealed class Fake(RecipeDetail detail) : IRecipeQuery
    {
        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => [];

        public RecipeDetail? GetById(string id, ContentLanguage? language = null) =>
            id == detail.Id ? Shown(language) : null;

        private RecipeDetail Shown(ContentLanguage? language) =>
            language?.IsOriginal != false ? detail : RecipeTranslations.Apply(detail, null, language);
    }
}
