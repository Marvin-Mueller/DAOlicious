using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The recipe title settles a generic cut or mince to its species ("Hähnchen-Curry" with
/// "Brustfilet"), so pork, alpha-gal and diets stop guessing (<see cref="RecipeTitleKnowledge"/>).
/// </summary>
public class TitleSpeciesTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    [Theory]
    [InlineData("Hähnchen-Curry mit Reis", FoodTraits.None)]
    [InlineData("Putengeschnetzeltes Zürcher Art", FoodTraits.None)]
    [InlineData("Rindsgulasch", FoodTraits.MammalMeat)]
    [InlineData("Kalbsnuss an Morchelsauce", FoodTraits.MammalMeat)]
    [InlineData("Lammkeule mit Rosmarin", FoodTraits.MammalMeat)]
    [InlineData("Schweinsbraten mit Knödeln", FoodTraits.MammalMeat | FoodTraits.Pork)]
    [InlineData("St. Galler Bratwurst mit Zwiebelsauce", FoodTraits.MammalMeat | FoodTraits.Pork)]
    public void TitleWithOneSpecies_NamesItsKinds(string title, FoodTraits kinds) =>
        Assert.Equal(kinds, Matcher.SpeciesOfTitle(title));

    [Theory]
    [InlineData("Spaghetti Bolognese")]
    [InlineData("Hähnchen im Speckmantel")]
    [InlineData("Surf and Turf: Rinderfilet und Garnelen mit Pute")]
    [InlineData("Vegetarisches Geschnetzeltes")]
    [InlineData("Veganes Hähnchen-Curry")]
    [InlineData("Kalbsbratwurst mit Rösti")]
    public void TitleWithoutOneSpecies_SettlesNothing(string title) =>
        Assert.Null(Matcher.SpeciesOfTitle(title));

    [Theory]
    [InlineData("brustfilet", "400 g Brustfilet")]
    [InlineData("hackfleisch", "500 g Hackfleisch")]
    [InlineData("fleisch", "800 g Fleisch, gewürfelt")]
    [InlineData("schnitzel", "4 Schnitzel")]
    [InlineData("keule", "2 Keulen")]
    public void GenericCutsAndMince_AreSettledByTitle(string canonical, string raw) =>
        Assert.True(Matcher.SettlesByTitle(canonical, raw), raw);

    [Theory]
    [InlineData("hackfleisch", "500 g Hackfleisch, gemischt")]
    [InlineData("hackfleisch", "500 g gemischtes Hackfleisch")]
    [InlineData("wurst", "200 g Wurst")]
    [InlineData("gelatine", "4 Blatt Gelatine")]
    [InlineData("rindfleisch", "500 g Rindfleisch")]
    [InlineData("haehnchenbrust", "400 g Hähnchenbrust")]
    [InlineData("lachsfiletstreifen", "300 g Lachsfiletstreifen")]
    [InlineData("tomate", "2 Tomaten")]
    public void NamedSpeciesMixesAndProducts_KeepTheirOwnTraits(string canonical, string raw) =>
        Assert.False(Matcher.SettlesByTitle(canonical, raw), raw);

    [Fact]
    public void MixedMince_IsCertainlyMammalMeat()
    {
        var match = Matcher.Match("hackfleisch", "500 g gemischtes Hackfleisch");
        Assert.True(match.Contains.HasFlag(FoodTraits.MammalMeat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Pork));
    }

    [Fact]
    public void PoultryTitle_CutIsNoMammalMeatAndNeedsNoLabelCheckForIt()
    {
        var plain = Kb.LookupProfile("brustfilet", "400 g Brustfilet")!;
        Assert.True(plain.MayContain.HasFlag(FoodTraits.MammalMeat));

        var titled = Kb.ForRecipe("Hähnchen-Curry", null)!;
        var profile = titled.LookupProfile("brustfilet", "400 g Brustfilet")!;
        Assert.Equal(FoodTraits.None, profile.MayContain & MeatKinds.All);
        Assert.True(profile.Contains.HasFlag(FoodTraits.Meat));
        Assert.DoesNotContain(titled.FindAll("brustfilet", "400 g Brustfilet", CookingContext.Any), s => s.LabelCheck);
        Assert.Contains(titled.FindAll("brustfilet", "400 g Brustfilet", CookingContext.Any), s => s.ToDisplay == "Fester Tofu");
    }

    [Fact]
    public void BeefTitle_MinceIsMammalMeatButNoPork()
    {
        var profile = Kb.ForRecipe("Rinds-Hackbraten", null)!.LookupProfile("hackfleisch", "500 g Hackfleisch")!;
        Assert.True(profile.Contains.HasFlag(FoodTraits.MammalMeat));
        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Pork));
    }

    [Fact]
    public void PorkTitle_CutIsPork()
    {
        var profile = Kb.ForRecipe("Schweinsbraten", null)!.LookupProfile("schnitzel", "4 Schnitzel")!;
        Assert.True(profile.Contains.HasFlag(FoodTraits.Pork));
    }

    [Fact]
    public void TitledKnowledge_LeavesOtherLinesAlone()
    {
        var titled = Kb.ForRecipe("Hähnchen-Curry", null)!;
        Assert.Equal(Kb.LookupProfile("wurst", "200 g Wurst"), titled.LookupProfile("wurst", "200 g Wurst"));
        Assert.Equal(Kb.GapOf("tomate", "2 Tomaten"), titled.GapOf("tomate", "2 Tomaten"));
    }

    [Fact]
    public void TitleWithoutSpecies_HasNoTitledKnowledge() =>
        Assert.Null(Kb.ForRecipe("Spaghetti Bolognese", null));

    [Theory]
    [InlineData("Curry mit Reis", new[] { "Hauptspeise", "Geflügel" }, FoodTraits.None)]
    [InlineData("Geschnetzeltes Zürcher Art", new[] { "Fleisch", "Kalb" }, FoodTraits.MammalMeat)]
    [InlineData("Ofenbraten", new[] { "Schwein", "Braten", "Herbst" }, FoodTraits.MammalMeat | FoodTraits.Pork)]
    [InlineData("Hähnchen-Curry", new[] { "Rind" }, FoodTraits.None)]
    [InlineData("Gulasch", new[] { "Rindfleisch" }, FoodTraits.MammalMeat)]
    [InlineData("Curry mit Reis", new[] { "Geflügel", "Geflügelfond" }, FoodTraits.None)]
    public void Recipe_TakesTheTitlesSpeciesElseTheCategories(string title, string[] categories, FoodTraits kinds) =>
        Assert.Equal(kinds, Matcher.SpeciesOfRecipe(title, categories));

    [Theory]
    [InlineData("Curry mit Reis", new[] { "Geflügel", "Rind" })]
    [InlineData("Curry mit Reis", new[] { "Geflügel", "Vegetarisch" })]
    [InlineData("Curry mit Reis", new[] { "Hauptspeise", "Fleisch" })]
    [InlineData("Curry mit Reis", new string[0])]
    [InlineData("Hähnchen im Speckmantel", new[] { "Geflügel" })]
    [InlineData("Vegetarisches Geschnetzeltes", new[] { "Geflügel" })]
    [InlineData("Lasagne", new[] { "Geflügelfond" })]
    [InlineData("Lasagne", new[] { "Rinderbrühe" })]
    [InlineData("Lasagne", new[] { "Geflügelwurst" })]
    [InlineData("Lasagne", new[] { "Geflügelschinken" })]
    [InlineData("Lasagne", new[] { "Schweinefleischfrei" })]
    [InlineData("Lasagne", new[] { "Rinderfilet" })]
    public void Recipe_WithoutOneSpecies_SettlesNothing(string title, string[] categories) =>
        Assert.Null(Matcher.SpeciesOfRecipe(title, categories));

    [Fact]
    public void PoultryCategory_CutIsNoMammalMeat()
    {
        var profile = Kb.ForRecipe("Curry mit Reis", ["Geflügel"])!.LookupProfile("brustfilet", "400 g Brustfilet")!;
        Assert.Equal(FoodTraits.None, profile.MayContain & MeatKinds.All);
    }
}
