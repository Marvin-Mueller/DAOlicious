using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>The food in a swap's name reaches the flags in every language, next to what it is on the shelf.</summary>
public sealed class SwapNameOutputTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly IngestProcessor Processor = new(Kb, Kb, new NameTranslations().For, nameWithFood: Kb.NameWithFood);

    private static List<SubstitutionOutputDto> Swaps(string raw, string canonical) =>
        SwapsOf(Processor.Process(new RecipeInputDto("x", "x", "manual",
            [new IngredientInputDto(raw, canonical, null, null, "supporting")])));

    private static List<SubstitutionOutputDto> SwapsOf(RecipeOutputDto recipe) =>
        [.. (Assert.Single(recipe.Flags).Alternatives ?? []).Where(a => !a.LabelCheck)];

    [Fact]
    public void BreadedFoods_GetDifferentNamesInEveryLanguage()
    {
        var rings = Swaps("200 g panierte Zwiebelringe", "panierte zwiebelringe")[0];
        var carp = Swaps("2 panierte Karpfenstücke", "panierte karpfenstücke")[0];

        Assert.Equal("Glutenfrei panierte Zwiebelringe", rings.ToDisplay);
        Assert.Equal("Gluten-free breaded pieces: Onion rings", rings.ToDisplayNames!["en"]);
        Assert.Equal("Empanado sin gluten: Aros de cebolla", rings.ToDisplayNames["es"]);
        // A food without a translation stays German, as its line does.
        Assert.Equal("Gluten-free breaded pieces: Karpfenstücke", carp.ToDisplayNames!["en"]);
    }

    /// <summary>The adapted steps and the pantry cut a name at its first bracket, and the food would be lost there.</summary>
    [Fact]
    public void TranslatedName_HasNoBracket_AndFindsTheFoodShownWithOne()
    {
        var names = Swaps("500 g Huhn (frisch), paniert und frittiert", "huhn (frisch)")[0].ToDisplayNames!;

        Assert.Equal("Gluten-free breaded pieces: Chicken", names["en"]);
        Assert.Equal("Empanado sin gluten: Pollo", names["es"]);
    }

    [Fact]
    public void CakeWithApples_IsShelvedAsCake()
    {
        var swap = Swaps("1 Kuchen mit Äpfeln", "kuchen mit äpfeln")[0];

        Assert.Equal(("Glutenfreier Kuchen mit Äpfeln", "Glutenfreier Kuchen"), (swap.ToDisplay, swap.ShelvedAs));
    }

    [Fact]
    public void TheNameLeavesTheLoadAlone()
    {
        var plain = new IngestProcessor(Kb, Kb, new NameTranslations().For)
            .Process(new RecipeInputDto("x", "x", "manual", [new IngredientInputDto("4 Nussgipfel", "nussgipfel", null, null, "supporting")]));
        var named = Swaps("4 Nussgipfel", "nussgipfel");

        Assert.Equal(
            SwapsOf(plain).Select(s => string.Join(',', s.Remaining!.Contains.Concat(s.Remaining.MayContain))),
            named.Select(s => string.Join(',', s.Remaining!.Contains.Concat(s.Remaining.MayContain))));
    }
}
