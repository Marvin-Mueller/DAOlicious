using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Every ingredient is honey-like: fructose and honey.</summary>
file sealed class FructoseProfiles : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.None))
        {
            Contains = FoodTraits.Fructose | FoodTraits.Honey,
        };

    public string DisplayName(string canonicalName) => canonicalName;
}

/// <summary>Every ingredient carries sorbitol.</summary>
file sealed class SorbitolProfiles : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.None))
        {
            Contains = FoodTraits.Sorbitol,
        };

    public string DisplayName(string canonicalName) => canonicalName;
}

/// <summary>The amount class per trait goes into flags_json as "doses" (ADR 0028, flags_version 5).</summary>
public sealed class DoseFlagsTests
{
    private static RecipeOutputDto Process(int? servings, ITraitDoseLookup? doses) =>
        new IngestProcessor(new FructoseProfiles(), new SubstitutionRepository(), doses: doses).Process(new RecipeInputDto(
            Id: "x", Title: "x", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto("1 TL Honig", "honig", 1, "tl", "supporting")],
            Servings: servings));

    [Fact]
    public void Flag_CarriesTheClass_FromServingsAndAmount()
    {
        var flag = Assert.Single(Process(4, TraitDoseRepository.LoadEmbedded()).Flags);

        Assert.Equal(new Dictionary<string, string> { ["Fructose"] = "small" }, flag.Doses);
        Assert.Contains("\"doses\":{\"Fructose\":\"small\"}", JsonSerializer.Serialize(flag), StringComparison.Ordinal);
    }

    [Fact]
    public void DriedLine_IsNotClassedWithTheFreshValue()
    {
        // The parser strips ", getrocknet": the scorer must pass the raw line to the dose lookup.
        var output = new IngestProcessor(new SorbitolProfiles(), new SubstitutionRepository(), doses: TraitDoseRepository.LoadEmbedded())
            .Process(new RecipeInputDto(
                Id: "x", Title: "x", SourceUrl: "manual",
                Ingredients:
                [
                    new IngredientInputDto("50 g Aprikosen, getrocknet", "aprikose", 50, "g", "supporting"),
                    new IngredientInputDto("20 g Pflaumen (getrocknet)", "pflaume", 20, "g", "supporting"),
                ],
                Servings: 4));

        Assert.All(output.Flags, flag => Assert.NotEqual("small", flag.Doses!["Sorbitol"]));
    }

    [Theory]
    [InlineData("2 Aprikosenhälften", "aprikosenhälften", 2, "small")] // 9 g apricot per serving
    [InlineData("8 Pfirsichhälften (aus der Dose)", "pfirsichhälften", 8, "large")] // 150 g peach per serving
    [InlineData("1 getrocknete Aprikose", "getrocknete aprikose", 1, "small")] // 2.5 g dried apricot per serving
    public void FruitHalvesAndDriedApricots_AreClassed_WithTheRealKnowledgeBase(string raw, string canonical, int amount, string expected)
    {
        // The parser keeps the compound ("aprikosenhälften"): the trait must still be found, and
        // the dose entry of the halves must give it a weight.
        var knowledge = VerdictGoldenTests.DemoKnowledge();
        var output = new IngestProcessor(knowledge, knowledge, doses: TraitDoseRepository.LoadEmbedded()).Process(new RecipeInputDto(
            Id: "x", Title: "x", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto(raw, canonical, amount, null, "supporting")],
            Servings: 4));

        Assert.Equal(expected, Assert.Single(output.Flags).Doses!["Sorbitol"]);
    }

    [Fact]
    public void WithoutServings_TheClassIsUnknown() =>
        Assert.Equal("unknown", Assert.Single(Process(null, TraitDoseRepository.LoadEmbedded()).Flags).Doses!["Fructose"]);

    [Fact]
    public void WithoutDoseData_NoDosesAreWritten()
    {
        var flag = Assert.Single(Process(4, null).Flags);

        Assert.Null(flag.Doses);
        Assert.DoesNotContain("doses", JsonSerializer.Serialize(flag), StringComparison.Ordinal);
    }
}
