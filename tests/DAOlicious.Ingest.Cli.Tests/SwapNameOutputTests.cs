using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>The food in a swap's name reaches the flags in every language, next to what it is on the shelf.</summary>
public sealed class SwapNameOutputTests
{
    private const string Plain = "Glutenfrei Paniertes";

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

    /// <summary>The shown name has lost "paniert", so only the line tells which food wears the coating.</summary>
    [Theory]
    [InlineData("4 Schnitzel, paniert", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 Schnitzel (vom Schwein, paniert)", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 Schnitzel (Schwein), paniert", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 Schnitzel, dünn geklopft und paniert", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 Schnitzel (panierte)", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 schnitzel, paniert", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("200 g Tofu, in Sesam paniert", "tofu", "Tofu mit glutenfreier Panade")]
    [InlineData("2 Auberginen in Scheiben, TK, vorpaniert", "aubergine", "Aubergine mit glutenfreier Panade")]
    [InlineData("Reis, panierte Schnitzel", "reis", Plain)]
    [InlineData("Reis, 4 panierte Schnitzel", "reis", Plain)]
    [InlineData("Reis, Schnitzel paniert", "reis", Plain)]
    [InlineData("Reis, Schnitzel (paniert)", "reis", Plain)]
    [InlineData("Reis, in Butter geschwenkt, Schnitzel paniert", "reis", Plain)]
    [InlineData("reis, schnitzel paniert", "reis", Plain)]
    [InlineData("Reis mit Schnitzel, paniert", "reis", Plain)]
    [InlineData("Pommes, panierte Schnitzel", "pommes", Plain)]
    [InlineData("Pommes, Schnitzel paniert", "pommes", Plain)]
    [InlineData("Pommes, Schnitzel, paniert", "pommes", Plain)]
    [InlineData("Erbsen, panierte Schnitzel", "erbse", Plain)]
    [InlineData("Kartoffelpüree, dazu panierte Schnitzel", "kartoffelpüree", Plain)]
    [InlineData("Salat (mit panierten Garnelen)", "salat", Plain)]
    [InlineData("Salat (dazu panierte Garnelen)", "salat", Plain)]
    [InlineData("Salat (mit Garnelen), paniert", "salat", Plain)]
    [InlineData("Hähnchenbrustfilet, paniert und frittiert", "hähnchenbrustfilet", "Hähnchenbrustfilet mit glutenfreier Panade")]
    [InlineData("4 Schnitzel, paniert (z.B. aus Schwein)", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 SCHNITZEL, DÜNN GEKLOPFT UND PANIERT", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 Schnitzel, in Mehl und Ei gewendet, mit Semmelbröseln paniert", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("4 Schnitzel, ca. 150 g, ohne Knochen, bereits fertig paniert", "schnitzel", "Schnitzel mit glutenfreier Panade")]
    [InlineData("Pommes, panierte und frittierte Schnitzel", "pommes", Plain)]
    [InlineData("Kartoffelsalat, panierte und frittierte Schnitzel", "kartoffelsalat", Plain)]
    [InlineData("Kartoffelsalat, panierte, knusprige Schnitzel", "kartoffelsalat", Plain)]
    [InlineData("Pommes, panierte (knusprige) Schnitzel", "pommes", Plain)]
    [InlineData("Salat (panierte und frittierte Garnelen)", "salat", Plain)]
    [InlineData("Pommes, paniert und frittiertes Schnitzel", "pommes", Plain)]
    [InlineData("Reis, schnitzel paniert", "reis", Plain)]
    [InlineData("Reis, schnitzel, paniert", "reis", Plain)]
    [InlineData("Kartoffelsalat, schnitzel paniert", "kartoffelsalat", Plain)]
    [InlineData("Pommes (schnitzel paniert)", "pommes", Plain)]
    [InlineData("REIS, SCHNITZEL, PANIERT", "reis", Plain)]
    [InlineData("Pommes, paniert: Schnitzel", "pommes", Plain)]
    [InlineData("Pommes, paniert (Schnitzel)", "pommes", Plain)]
    [InlineData("Pommes, paniertes, Schnitzel", "pommes", Plain)]
    [InlineData("Reis (Schnitzel), paniert", "reis", Plain)]
    [InlineData("Reis (Hähnchen), paniert", "reis", Plain)]
    [InlineData("Pommes, für Schnitzel paniert", "pommes", Plain)]
    public void CoatingIsNamed_OnlyOnTheFoodThatHasIt(string raw, string canonical, string german) =>
        Assert.Contains(german, Swaps(raw, canonical).Select(s => s.ToDisplay));

    [Fact]
    public void LinesWithOneName_ButDifferentCoatedFoods_KeepThePlainName()
    {
        var recipe = Processor.Process(new RecipeInputDto("x", "x", "manual",
        [
            new IngredientInputDto("Schnitzel, paniert", "schnitzel", null, null, "supporting"),
            new IngredientInputDto("Schnitzel, dazu panierte Garnelen", "schnitzel", null, null, "supporting"),
        ]));

        Assert.All(recipe.Flags, f => Assert.Contains(Plain, f.Alternatives!.Select(a => a.ToDisplay)));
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
