using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Only lactose matters here: every ingredient carries a high lactose load.</summary>
file sealed class LactoseProfiles : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(LactoseLoad.High));

    public string DisplayName(string canonicalName) =>
        char.ToUpperInvariant(canonicalName[0]) + canonicalName[1..];
}

/// <summary>Product hints of substitutes travel from the knowledge base into the flags, with translations.</summary>
public sealed class ProductHintTests
{
    private static RecipeOutputDto Process(string raw, string canonical, string? context = null)
    {
        var processor = new IngestProcessor(new LactoseProfiles(), new SubstitutionRepository(), new NameTranslations().For);
        return processor.Process(new RecipeInputDto(
            Id: "x", Title: "x", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto(raw, canonical, null, null, "supporting", context)]));
    }

    [Fact]
    public void Substitute_CarriesProductHint_AndItsTranslations()
    {
        var sub = Assert.Single(Process("150 g Crème fraîche", "crème fraîche", "sauce").Flags).SuggestedSubstitution;

        Assert.NotNull(sub);
        Assert.Equal("Kokosmilch (vollfett)", sub.ToDisplay);
        Assert.StartsWith("In der Dose", sub.Product, StringComparison.Ordinal);
        Assert.StartsWith("Canned", sub.ProductNames!["en"], StringComparison.Ordinal);
        Assert.True(sub.ProductNames.ContainsKey("es"));
    }

    [Fact]
    public void Substitute_WithoutHint_WritesNoProduct()
    {
        var sub = Assert.Single(Process("100 g Kondensmilch", "kondensmilch").Flags).SuggestedSubstitution;

        Assert.NotNull(sub);
        Assert.Null(sub.Product);
        Assert.Null(sub.ProductNames);
        // Nothing written into flags_json either: rows without a hint keep their former JSON.
        var json = System.Text.Json.JsonSerializer.Serialize(sub);
        Assert.DoesNotContain("product", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Repository_ReadsProduct_TrimsAndTreatsBlankAsNone()
    {
        var entries = SubstitutionRepository.LoadFromJson("""
            [
              { "fromCanonical": "milch", "toDisplay": "A", "context": "Any", "quality": "Equivalent", "note": "", "fixes": ["Lactose"], "product": "  Im Kühlregal  " },
              { "fromCanonical": "milch", "toDisplay": "B", "context": "Any", "quality": "Equivalent", "note": "", "fixes": ["Lactose"], "product": " " },
              { "fromCanonical": "milch", "toDisplay": "C", "context": "Any", "quality": "Equivalent", "note": "", "fixes": ["Lactose"] }
            ]
            """);

        Assert.Equal(["Im Kühlregal", null, null], entries.Select(e => e.Product));
        Assert.Equal("Im Kühlregal", entries[0].ToDomain().Product);
    }
}
