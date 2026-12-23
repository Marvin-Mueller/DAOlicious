using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>
/// The parsley for anchovies in its own amount, from the knowledge base through the flags to the adapted
/// line and the shopping list: "50 g Petersilie" for 50 g of anchovies would spoil the dish.
/// </summary>
public sealed class AnchovySwapAmountTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    [Theory]
    [InlineData("4 Sardellenfilets", 4, null, "4 TL ", 4, "TL")]
    [InlineData("48 g Sardellenfilets", 48, "g", "4 EL ", 4, "EL")]
    [InlineData("50 g Sardellenfilets", 50, "g", "4 ¼ EL ", 4.25, "EL")]
    [InlineData("1 Dose Sardellenfilets", 1, "dose", "4 EL ", 4, "EL")]
    [InlineData("1 TL Sardellenfilets", 1, "tl", "2 TL ", 2, "TL")]
    public void Anchovies_BecomeSpoonsOfParsley(string raw, double amount, string? unit, string adapted, double bought, string boughtUnit)
    {
        var swap = Swap(raw, amount, unit);
        var recipe = new RecipeDetail(
            "pasta", "Pasta", "manual", Verdict.Yellow, false,
            [new(raw, "sardellenfilets", amount, unit, "Supporting")],
            [new("Sardellen", "Supporting", "WellTolerated", [], false, "None", swap, Contains: ["Fish"], Alternatives: [swap], CanonicalName: "sardellenfilets")],
            []);

        var line = Assert.Single(AdaptedRecipe.For(recipe)!.Lines);
        Assert.Equal([adapted, "Petersilie"], line.Segments.Select(s => s.Substitute ?? s.Text));

        var person = new ShoppingPerson("Robin", new IntoleranceSettings(false, false, false, Avoid: FoodTraits.Fish));
        var entry = Assert.Single(ShoppingList.FromRecipe(recipe, [person], () => "a"));
        Assert.Equal(("Petersilie", bought, boughtUnit), (entry.Name, entry.Amount, entry.Unit));
    }

    private static SubstitutionDto Swap(string raw, double amount, string? unit)
    {
        var flag = Assert.Single(new IngestProcessor(Kb, Kb, new NameTranslations().For).Process(new RecipeInputDto(
            Id: "x", Title: "x", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto(raw, "sardellenfilets", amount, unit, "supporting", "sauce")])).Flags);
        var written = Assert.IsType<SubstitutionOutputDto>(flag.SuggestedSubstitution);
        return new(
            written.ToDisplay, "Any", "Noticeable", "", new LoadDto("WellTolerated", false, "None", [], []),
            Units: [.. written.Units!.Select(u => new UnitSwapDto(u.From, u.Per, u.Amount, u.Unit))]);
    }
}
