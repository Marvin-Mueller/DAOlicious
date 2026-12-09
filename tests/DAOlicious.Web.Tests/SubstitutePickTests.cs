using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Für dieses Rezept nehmen" (docs/features/substitutes.md decision 7): the household's picks per
/// recipe, the reader that puts a pick first in every language, and the sheet's view of the keys.
/// </summary>
public sealed class SubstitutePickTests : IDisposable
{
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings MilkAllergy = new(false, false, true, Avoid: FoodTraits.Milk);
    private static readonly ContentLanguage English = new(["en"]);

    private static readonly SubstitutionDto LactoseFree = new(
        "Laktosefreie Sahne", "Any", "Equivalent", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["Milk"], []),
        ToDisplayNames: new Dictionary<string, string> { ["en"] = "Lactose-free cream" });

    private static readonly SubstitutionDto Oat = new(
        "Haferrahm", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", [], []),
        ToDisplayNames: new Dictionary<string, string> { ["en"] = "Oat cream" });

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-swap-pick-" + Guid.NewGuid().ToString("N"));
    private readonly SubstitutePickStore _picks;
    private readonly SubstituteExperienceStore _experience;

    public SubstitutePickTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _picks = new SubstitutePickStore(Path.Combine(_dir, SubstitutePickStore.FileName));
        _experience = new SubstituteExperienceStore(Path.Combine(_dir, SubstituteExperienceStore.FileName));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static RecipeDetail Gratin(string id) => new(
        id, "Kartoffelgratin", "manual", Verdict.Yellow, false,
        [new("200 ml Sahne", "sahne", 200, "ml", "Supporting")],
        [new("Sahne", "supporting", "WellTolerated", [], false, "High", LactoseFree,
            Contains: ["Milk"], Alternatives: [LactoseFree, Oat], CanonicalName: "sahne",
            DisplayNames: new Dictionary<string, string> { ["en"] = "Cream" })],
        []);

    private RankedRecipeQuery Reader() => new(new Fake(Gratin("gratin"), Gratin("suppe")), _experience, _picks);

    private static string Chosen(RecipeDetail recipe, IntoleranceSettings person) =>
        recipe.EvaluatedFor([person]).Flags[0].SuggestedSubstitution!.ToDisplay;

    [Fact]
    public void Store_OnePickPerRecipeAndIngredient_EmptyGoesBack()
    {
        Assert.True(_picks.Set("gratin", "sahne", "Haferrahm"));
        Assert.True(_picks.Set("gratin", "SAHNE", "Laktosefreie Sahne")); // replaces
        Assert.True(_picks.Set("suppe", "sahne", "Haferrahm"));
        Assert.False(_picks.Set("", "sahne", "Haferrahm"));
        Assert.False(_picks.Set("gratin", " ", "Haferrahm"));
        Assert.False(_picks.Set("gratin", "sahne", new string('x', SubstituteExperienceStore.MaxNameLength + 1)));

        var reloaded = new SubstitutePickStore(_picks.FilePath);
        Assert.Equal("Laktosefreie Sahne", Assert.Single(reloaded.ForRecipe("gratin")).Substitute);
        Assert.Equal("Laktosefreie Sahne", reloaded.PickFor("gratin")!("Sahne"));
        Assert.Null(reloaded.PickFor("gratin")!("butter"));
        Assert.Null(reloaded.PickFor("auflauf"));

        Assert.True(reloaded.Set("gratin", "sahne", ""));
        Assert.Empty(reloaded.ForRecipe("gratin"));
        _ = Assert.Single(reloaded.ForRecipe("suppe"));
    }

    [Fact]
    public void Store_BrokenFile_HasNoPicks()
    {
        File.WriteAllText(_picks.FilePath, "{kaputt");
        Assert.Empty(_picks.ForRecipe("gratin"));
    }

    [Fact]
    public void Reader_PickedSubstitute_OnlyForThatRecipe_InEveryLanguage()
    {
        var reader = Reader();
        _ = _picks.Set("gratin", "sahne", "Haferrahm");

        Assert.Equal("Haferrahm", Chosen(reader.GetById("gratin")!, LactoseOnly));
        Assert.Equal("Oat cream", Chosen(reader.GetById("gratin", English)!, LactoseOnly));
        Assert.Equal("Laktosefreie Sahne", Chosen(reader.GetById("suppe")!, LactoseOnly));
        Assert.Equal(Verdict.Yellow, reader.GetById("gratin")!.EvaluatedFor([LactoseOnly]).Verdict);
    }

    [Fact]
    public void Reader_PickBeatsExperience_ButNotTolerance()
    {
        var reader = Reader();
        _ = _experience.Set("sahne", "Laktosefreie Sahne", "suppe", new DateOnly(2026, 12, 9), worked: false);
        _ = _picks.Set("gratin", "sahne", "Laktosefreie Sahne");

        Assert.Equal("Laktosefreie Sahne", Chosen(reader.GetById("gratin")!, LactoseOnly));
        Assert.Equal("Haferrahm", Chosen(reader.GetById("suppe")!, LactoseOnly));
        // A milk allergy cannot have lactose-free cream: the pick is skipped, oat cream it is.
        Assert.Equal("Haferrahm", Chosen(reader.GetById("gratin")!, MilkAllergy));
    }

    [Fact]
    public void View_KeysAreTheGermanNames_PickedIsMarked()
    {
        var reader = Reader();
        _ = _picks.Set("gratin", "sahne", "Haferrahm");
        var shown = reader.GetById("gratin", English)!.EvaluatedFor([LactoseOnly]).Flags[0];

        var view = SubstitutePickView.For("gratin", shown, reader, _picks)!;

        Assert.Equal(("gratin", "sahne", "Haferrahm"), (view.RecipeId, view.Original, view.Picked));
        Assert.Equal("Laktosefreie Sahne", view.KeyOf(shown, shown.Alternatives!.Single(a => a.ToDisplay == "Lactose-free cream")));
        Assert.True(view.IsPicked(shown, shown.SuggestedSubstitution!));
        Assert.False(view.IsPicked(shown, shown.Alternatives!.Single(a => a.ToDisplay == "Lactose-free cream")));
        Assert.Null(SubstitutePickView.For("missing", shown, reader, _picks));
        Assert.Null(SubstitutePickView.For("gratin", shown with { Alternatives = [Oat] }, reader, _picks));
    }

    private sealed class Fake(params RecipeDetail[] details) : IRecipeQuery
    {
        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => [];

        public RecipeDetail? GetById(string id, ContentLanguage? language = null) =>
            details.FirstOrDefault(d => d.Id == id) is { } detail ? Shown(detail, language) : null;

        private static RecipeDetail Shown(RecipeDetail detail, ContentLanguage? language) =>
            language?.IsOriginal != false ? detail : RecipeTranslations.Apply(detail, null, language);
    }
}
