using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>"Check ingredient": index over stored flags, matching and the advice per person.</summary>
public sealed class IngredientCatalogTests
{
    private static readonly IntoleranceSettings Histamine = new(true, false, true);
    private static readonly IntoleranceSettings Lactose = new(false, true, true);

    private static readonly SubstitutionDto LactoseFreeCream = new(
        "Laktosefreie Sahne", "Any", "Equivalent", "",
        new LoadDto("Uncertain", false, "None", [], []),
        ToDisplayNames: new Dictionary<string, string> { ["en"] = "Lactose-free cream" });

    private static readonly FlaggedIngredientDto Cream = new(
        "Sahne", "Supporting", "Uncertain", ["HistamineLiberator"], false, "High", LactoseFreeCream,
        Alternatives: [LactoseFreeCream], CanonicalName: "sahne",
        DisplayNames: new Dictionary<string, string> { ["en"] = "Cream" });

    private static readonly FlaggedIngredientDto Tomato = new(
        "Tomate", "Defining", "Avoid", ["HighHistamineContent"], false, "None", null, CanonicalName: "tomate");

    private static RecipeIngredientDto Line(string canonical) => new(canonical, canonical, null, null, "Supporting");

    private static readonly IReadOnlyList<IngredientInfo> Index = IngredientCatalog.Build(
    [
        ([Cream], [Line("sahne"), Line("lachs")], false),
        ([Tomato], [Line("tomate"), Line("ei")], false),
        ([Tomato with { CanonicalName = null }], [Line("tomate"), Line("tomatenmark")], false),
        ([], [Line("ei"), Line("reis"), Line("eisbergsalat"), Line("lasagneplatten")], false),
    ]);

    private static readonly IntoleranceSettings GlutenFree = new(false, false, true, Avoid: FoodTraits.Gluten);

    [Fact]
    public void Build_CountsRecipesPerIngredient_AndKeepsTheRichestFlag()
    {
        Assert.Equal(2, Index.Single(i => i.CanonicalName == "ei").RecipeCount);
        var tomato = Index.Single(i => i.CanonicalName == "tomate");
        Assert.Equal(2, tomato.RecipeCount);
        Assert.Equal("tomate", tomato.Flag!.CanonicalName);
        Assert.Null(Index.Single(i => i.CanonicalName == "reis").Flag);
        Assert.Equal("Reis", Index.Single(i => i.CanonicalName == "reis").DisplayName);
    }

    [Fact]
    public void Build_KeepsTheDrawingMostLinesCarry()
    {
        var index = IngredientCatalog.Build(
        [
            ([], [Line("reis") with { Icon = "rice" }, Line("ei")], false),
            ([], [Line("reis") with { Icon = "grain" }], false),
            ([], [Line("reis") with { Icon = "rice" }], false),
        ]);

        Assert.Equal("rice", index.Single(i => i.CanonicalName == "reis").Icon);
        Assert.Null(index.Single(i => i.CanonicalName == "ei").Icon);
    }

    [Theory]
    [InlineData("Sahne", "sahne")]
    [InlineData("  sahne ", "sahne")]
    [InlineData("Cream", "sahne")]
    [InlineData("Tomaten", "tomate")]
    [InlineData("toma", "tomate")]
    [InlineData("rei", "reis")]
    [InlineData("Ei", "ei")]
    [InlineData("Eier", "ei")]
    public void Find_MatchesNameTranslationPrefixAndPlural(string typed, string expected) =>
        Assert.Equal(expected, IngredientCatalog.Find(Index, typed)!.CanonicalName);

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("re")]
    [InlineData("Schokolade")]
    public void Find_StartOfTwoLettersOrUnknown_IsNull(string? typed) =>
        Assert.Null(IngredientCatalog.Find(Index, typed));

    [Theory]
    [InlineData("ei", "ei")]
    [InlineData("tomate", "tomate")]
    [InlineData("tomaten", null)]
    [InlineData("", null)]
    public void Named_TakesTheExactName_HoweverShort(string name, string? expected) =>
        Assert.Equal(expected, IngredientCatalog.Named(Index, name)?.CanonicalName);

    [Fact]
    public void Find_InAnotherLanguage_ShowsTranslatedNames()
    {
        var english = new ContentLanguage(["en"]);
        var cream = IngredientCatalog.Find(Index, "sahne", english)!;

        Assert.Equal("Cream", cream.DisplayName);
        Assert.Equal("Lactose-free cream", cream.Flag!.SuggestedSubstitution!.ToDisplay);
    }

    [Fact]
    public void TypedNames_AreInTheLanguage_LongEnoughAndSorted() =>
        Assert.Equal(
            ["Cream", "Eisbergsalat", "Lachs", "Lasagneplatten", "Reis", "Tomate", "Tomatenmark"],
            IngredientCatalog.TypedNames(Index, new ContentLanguage(["en"]), _ => true));

    [Fact]
    public void TypedNames_LeaveOutCollectiveEntries() =>
        Assert.Equal(
            ["Lauch"],
            IngredientCatalog.TypedNames(
                IngredientCatalog.Build([([Tomato with { CanonicalName = "nüsse", DisplayName = "Nüsse (allgemein)" }], [Line("gemüse allgemein"), Line("lauch")], false)]),
                ContentLanguage.Original, _ => true));

    [Fact]
    public void SwissSpelling_FindsAndOffersTheSameFood()
    {
        var index = IngredientCatalog.Build([([Tomato with { CanonicalName = "süßkartoffel", DisplayName = "Süßkartoffel" }], [], false)]);

        Assert.Equal(["Süsskartoffel"], IngredientCatalog.TypedNames(index, new ContentLanguage([], SwissSpelling: true), _ => true));
        Assert.Equal("süßkartoffel", IngredientCatalog.Find(index, "Süsskartoffel")!.CanonicalName);
        Assert.Equal("süßkartoffel", IngredientCatalog.Find(index, "Süßkartoffeln")!.CanonicalName);
    }

    [Fact]
    public void TypedNames_KeepTheMostUsed_WhenThereAreTooMany() =>
        Assert.Equal(["Tomate"], IngredientCatalog.TypedNames(Index, ContentLanguage.Original, i => i.CanonicalName != "ei", max: 1));

    [Fact]
    public void TypedNames_SharedName_CountsForTheIngredientItLeadsTo()
    {
        var sour = Cream with { CanonicalName = "sauerrahm", DisplayName = "Sauerrahm" };
        var index = IngredientCatalog.Build([([Cream], [], false), ([Cream], [], false), ([sour], [], false)]);
        var english = new ContentLanguage(["en"]);

        Assert.Equal("sahne", IngredientCatalog.Find(index, "Cream")!.CanonicalName);
        Assert.Equal(["Cream"], IngredientCatalog.TypedNames(index, english, i => i.CanonicalName == "sahne"));
        Assert.Empty(IngredientCatalog.TypedNames(index, english, i => i.CanonicalName == "sauerrahm"));
        Assert.Equal(["Sauerrahm"], IngredientCatalog.TypedNames(index, ContentLanguage.Original, i => i.CanonicalName == "sauerrahm"));
    }

    [Fact]
    public void Advice_SubstituteSolvesLactose_IsYellowWithIt()
    {
        var advice = IngredientCatalog.AdviceFor(IngredientCatalog.Find(Index, "sahne")!, Lactose);

        Assert.Equal(Verdict.Yellow, advice.Verdict);
        Assert.Equal("Laktosefreie Sahne", advice.Substitution!.ToDisplay);
        Assert.True(advice.Concerns!.Lactose);
    }

    [Fact]
    public void Advice_SubstituteStillUncertain_OffersNoneAndNamesTheCondition()
    {
        // Lactose-free cream is still "uncertain" on the histamine list.
        var advice = IngredientCatalog.AdviceFor(IngredientCatalog.Find(Index, "sahne")!, Histamine);

        Assert.Equal(Verdict.Yellow, advice.Verdict);
        Assert.Equal([FoodCondition.Uncertain], advice.Conditions);
        Assert.Null(advice.Substitution);
        Assert.True(advice.Concerns!.Histamine);
    }

    [Fact]
    public void Advice_NotOnTheListForThisPerson_IsGreen()
    {
        Assert.Equal(Verdict.Green, IngredientCatalog.AdviceFor(IngredientCatalog.Find(Index, "tomate")!, Lactose).Verdict);
        Assert.Equal(Verdict.Green, IngredientCatalog.AdviceFor(IngredientCatalog.Find(Index, "reis")!, Histamine).Verdict);
    }

    [Fact]
    public void Advice_OwnExperienceComesFirst()
    {
        var tomato = IngredientCatalog.Find(Index, "tomate")!;
        var tolerates = IngredientCatalog.AdviceFor(tomato, Histamine with { Tolerated = ["tomate"] });
        Assert.Equal(Verdict.Green, tolerates.Verdict);
        Assert.True(tolerates.OwnExperience);

        var rice = IngredientCatalog.AdviceFor(IngredientCatalog.Find(Index, "reis")!, Histamine with { NotTolerated = ["reis"] });
        Assert.Equal(Verdict.Red, rice.Verdict);
        Assert.True(rice.OwnExperience);
        Assert.True(rice.Concerns!.Personal);
    }

    [Theory]
    [InlineData("eis")]
    [InlineData("eile")]
    [InlineData("Lasagne")]
    public void Find_DoesNotNameALongerUnrelatedIngredient(string typed) =>
        Assert.Null(IngredientCatalog.Find(Index, typed));

    [Fact]
    public void Find_PrefersTheClosestName_ThenTheMostRecipes()
    {
        // "tomatenmark" sits in more recipes, but "tomate" is the plural's stem.
        var index = IngredientCatalog.Build(
        [
            ([], [Line("tomate")], false),
            ([], [Line("tomatenmark")], false),
            ([], [Line("tomatenmark")], false),
            ([], [Line("tomatenmark")], false),
        ]);

        Assert.Equal("tomate", IngredientCatalog.Find(index, "Tomaten")!.CanonicalName);
    }

    [Fact]
    public void Build_SkipsGapFlagsOfUnparsedLines()
    {
        // An unparsed line's gap flag carries its raw text ("etwas") as display name (ADR 0070).
        var unparsed = new FlaggedIngredientDto(
            "etwas", "Garnish", "WellTolerated", [], false, "None", null, CanonicalName: "", Gap: "unknown");
        var index = IngredientCatalog.Build([([unparsed with { CanonicalName = null }, unparsed], [], false)]);

        Assert.Empty(index);
    }

    [Fact]
    public void Build_PrefersTheFlagOfACurrentRow_AndMarksLegacyOnlyIngredients()
    {
        var oldRich = Tomato with { Alternatives = [LactoseFreeCream, LactoseFreeCream] };
        var fresh = Tomato with { DisplayName = "Tomate (neu)" };
        var index = IngredientCatalog.Build(
        [
            ([oldRich], [Line("tomate"), Line("weizenmehl")], true),
            ([fresh], [Line("tomate")], false),
        ]);

        var tomato = index.Single(i => i.CanonicalName == "tomate");
        Assert.Equal("Tomate (neu)", tomato.Flag!.DisplayName);
        Assert.False(tomato.LegacyOnly);
        Assert.True(index.Single(i => i.CanonicalName == "weizenmehl").LegacyOnly);
    }

    [Fact]
    public void Advice_LegacyOnly_IsNeverGreenForPeopleWhoNeedFullFlags()
    {
        var index = IngredientCatalog.Build([([], [Line("weizenmehl")], true)]);
        var flour = IngredientCatalog.Find(index, "Weizenmehl")!;

        var glutenFree = IngredientCatalog.AdviceFor(flour, GlutenFree);
        Assert.Equal(Verdict.Yellow, glutenFree.Verdict);
        Assert.True(glutenFree.OldRating);

        // Histamine with default settings needs nothing the old format lacks.
        var histamine = IngredientCatalog.AdviceFor(flour, Histamine);
        Assert.Equal(Verdict.Green, histamine.Verdict);
        Assert.False(histamine.OldRating);
    }

    [Fact]
    public void Advice_NotOnAListThePersonNeeds_IsUncheckedNeverGreen()
    {
        var capers = IngredientCatalog.Build([([Tomato with { CanonicalName = "kapern", HistamineClass = "WellTolerated", Gap = "histamine" }], [Line("kapern")], false)])[0];

        var advice = IngredientCatalog.AdviceFor(capers, Histamine);
        Assert.Equal(Verdict.Yellow, advice.Verdict);
        Assert.True(advice.Unchecked);
        Assert.Equal(Verdict.Green, IngredientCatalog.AdviceFor(capers, Lactose).Verdict);
        Assert.Equal(Verdict.Green, IngredientCatalog.AdviceFor(capers, Histamine with { Tolerated = ["kapern"] }).Verdict);
    }
}
