using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Knows only "milch"; everything else is unknown to the knowledge base.</summary>
file sealed class MilkOnlyLookup : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) =>
        canonicalName == "milch"
            ? new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
                new LactoseProfile(LactoseLoad.High))
            : null;

    public string DisplayName(string canonicalName) => canonicalName;
}

/// <summary>Knows the histamine of everything; nobody checked the allergens.</summary>
file sealed class HistamineOnlyLookup : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.None));

    public string DisplayName(string canonicalName) => canonicalName;

    public KnowledgeGap GapOf(string canonicalName, string rawText) => KnowledgeGap.Allergens;
}

file sealed class NoSubstitutions : ISubstitutionLookup
{
    public Substitution? Find(string canonicalName, CookingContext context) => null;
}

/// <summary>
/// Products (ADR 0032) must never be Green on lines the knowledge base does not know, so the
/// ingest asks the CLI to name them (<c>report_unknown</c>). Recipes keep their former output.
/// </summary>
public sealed class UnknownIngredientsTests
{
    private static RecipeInputDto Input(bool reportUnknown) => new(
        Id: "product-4006381333931",
        Title: "Joghurt",
        SourceUrl: "https://world.openfoodfacts.org/product/4006381333931",
        Ingredients:
        [
            new IngredientInputDto("Milch", "milch", null, null, "defining"),
            new IngredientInputDto("E 211", "e 211", null, null, "defining"),
            new IngredientInputDto("Wasser", "wasser", null, null, "defining"),
            new IngredientInputDto("E 211", "e 211", null, null, "defining"),
        ])
    { ReportUnknown = reportUnknown };

    [Fact]
    public void ReportUnknown_IsReadFromTheInputJson() =>
        Assert.True(JsonSerializer.Deserialize<RecipeInputDto>("""{"id":"p","title":"t","source_url":"x","ingredients":[],"report_unknown":true}""")?.ReportUnknown);

    [Fact]
    public void ReportUnknown_NamesEachUnknownLineOnceInInputOrder()
    {
        var result = new IngestProcessor(new MilkOnlyLookup(), new NoSubstitutions()).Process(Input(true));

        Assert.Equal(["e 211", "wasser"], result.UnknownIngredients);
    }

    [Fact]
    public void WithoutReportUnknown_TheFieldIsLeftOutOfTheJson()
    {
        var result = new IngestProcessor(new MilkOnlyLookup(), new NoSubstitutions()).Process(Input(false));

        Assert.Null(result.UnknownIngredients);
        Assert.DoesNotContain("unknown_ingredients", JsonSerializer.Serialize(result), StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownLines_AreStoredAsGapFlags_WithTheirKind()
    {
        var result = new IngestProcessor(new MilkOnlyLookup(), new NoSubstitutions()).Process(Input(false));

        var json = JsonSerializer.Serialize(result);
        Assert.Equal(RecipeOutputDto.CurrentFlagsVersion, result.FlagsVersion);
        Assert.True(RecipeOutputDto.CurrentFlagsVersion >= 7);
        Assert.Equal(["e 211", "wasser", "e 211"], result.Flags.Where(f => f.Gap == "unknown").Select(f => f.CanonicalName));
        Assert.Null(Assert.Single(result.Flags, f => f.CanonicalName == "milch").Gap);
        Assert.Contains("\"gap\":\"unknown\"", json, StringComparison.Ordinal);
        // Known lines leave the field out: three gap lines, three "gap" keys.
        Assert.Equal(3, json.Split("\"gap\"").Length - 1);
    }

    [Fact]
    public void ReportUnknown_LeavesUncheckedAllergensToTheGapFlag()
    {
        // The app names such a line only for people who avoid lactose or a trait (ProductAnswer.Unchecked).
        var result = new IngestProcessor(new HistamineOnlyLookup(), new NoSubstitutions()).Process(new RecipeInputDto(
            Id: "product-3", Title: "Brühe", SourceUrl: "manual", Ingredients: [Line("Aroma", "aroma")])
        { ReportUnknown = true });

        Assert.Empty(result.UnknownIngredients ?? []);
        Assert.Equal("allergens", Assert.Single(result.Flags).Gap);
    }

    [Theory]
    [InlineData("Aroma", "aroma", true, "unlabelled")]
    [InlineData("Aroma", "aroma", false, "allergens")]
    [InlineData("Hefeextrakt", "hefeextrakt", true, "unlabelled")]
    [InlineData("Hefeextrakt", "hefeextrakt", false, "allergens")]
    public void AnAdditive_IsRatedByTheLabellingRules_OnlyOnAFullLabel(string name, string canonical, bool fullLabel, string gap)
    {
        var result = new IngestProcessor(new HistamineOnlyLookup(), new NoSubstitutions()).Process(new RecipeInputDto(
            Id: "product-4", Title: "Pudding", SourceUrl: "manual", Ingredients: [Line(name, canonical)])
        { ReportUnknown = true, FullLabel = fullLabel });

        Assert.Empty(result.UnknownIngredients ?? []);
        Assert.Equal(gap, Assert.Single(result.Flags).Gap);
    }

    [Fact]
    public void ReportUnknown_NamesALine_OnlyATraitlessGuardEntryKnows()
    {
        // "drink" and "brotaufstrich" only stop a wrong match; a product with such a line must
        // stay "not sure", never Green for a milk- or nut-allergic person (#435 review).
        var knowledge = VerdictGoldenTests.DemoKnowledge();
        var result = new IngestProcessor(knowledge, knowledge).Process(new RecipeInputDto(
            Id: "product-1", Title: "Drink", SourceUrl: "manual",
            Ingredients:
            [
                Line("Proteindrink", "proteindrink"),
                Line("Brotaufstrich", "brotaufstrich"),
                Line("Salz", "salz"),
            ])
        { ReportUnknown = true });

        Assert.Equal(["proteindrink", "brotaufstrich"], result.UnknownIngredients);
    }

    [Fact]
    public void ReportUnknown_NamesALine_ThatDoesNotSayWhichFoodItIs()
    {
        // "may contain celery" is known for bare vegetables, which ones they are is not: the
        // product stays "not sure" for someone who only avoids histamine.
        var knowledge = VerdictGoldenTests.DemoKnowledge();
        var result = new IngestProcessor(knowledge, knowledge).Process(new RecipeInputDto(
            Id: "product-2", Title: "Gemüsebrühe", SourceUrl: "manual",
            Ingredients:
            [
                Line("Gemüse", "gemüse"),
                Line("Gemüse, getrocknet", "gemüse"),
                Line("Wurzelgemüse", "wurzelgemüse"),
                Line("Pflanzenöl", "pflanzenöl"),
                Line("Würze", "würze"),
                Line("Salz", "salz"),
            ])
        { ReportUnknown = true });

        Assert.Equal(["gemüse", "wurzelgemüse"], result.UnknownIngredients);
    }

    [Fact]
    public void ReportUnknown_NamesABreadedFood_NobodyKnows()
    {
        // The breading has a profile, the food in it does not: the product must stay "not sure".
        var knowledge = VerdictGoldenTests.DemoKnowledge();
        var result = new IngestProcessor(knowledge, knowledge).Process(new RecipeInputDto(
            Id: "product-1", Title: "Jackfruitdinger", SourceUrl: "manual",
            Ingredients: [Line("Panierte Jackfruitdinger", "panierte jackfruitdinger"), Line("Paniertes Schnitzel", "paniertes schnitzel")])
        { ReportUnknown = true });

        Assert.Equal(["panierte jackfruitdinger"], result.UnknownIngredients);
    }

    private static IngredientInputDto Line(string raw, string canonical) =>
        new(raw, canonical, null, null, "defining");
}
