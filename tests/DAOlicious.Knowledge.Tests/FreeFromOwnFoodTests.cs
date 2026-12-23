using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>A free-from word counts for its own food, never for another food of the line.</summary>
public sealed class FreeFromOwnFoodTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("glutenfreie nudeln und paniermehl", "Glutenfreie Nudeln und Paniermehl")]
    [InlineData("nudeln und paniermehl", "Nudeln (glutenfrei) und Paniermehl")]
    [InlineData("nudeln und paniermehl", "Nudeln und Paniermehl (glutenfrei)")]
    [InlineData("nudeln und paniermehl", "Nudeln und Paniermehl, glutenfrei")]
    [InlineData("nudeln und paniermehl", "Nudeln, glutenfrei und Paniermehl")]
    [InlineData("glutenfreie nudeln und paniermehl", "200 g glutenfreie Nudeln, 2 EL Paniermehl")]
    [InlineData("glutenfreie nudeln und paniermehl", "glutenfreie Nudeln, gekocht & Paniermehl")]
    [InlineData("glutenfreie nudeln mit paniermehl", "glutenfreie Nudeln mit Paniermehl")]
    [InlineData("nudeln mit glutenfreiem paniermehl", "Nudeln mit glutenfreiem Paniermehl")]
    [InlineData("paniermehl + glutenfreie nudeln", "Paniermehl + glutenfreie Nudeln")]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln (und Paniermehl)")]
    [InlineData("glutenfreie nudeln - paniermehl", "glutenfreie Nudeln - Paniermehl")]
    [InlineData("glutenfreie und vegane nudeln und paniermehl", "Glutenfreie und vegane Nudeln und Paniermehl")]
    public void TheOtherFoodKeepsItsGluten(string canonical, string line)
    {
        var profile = Kb.LookupProfile(canonical, line);

        Assert.True(profile?.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans));
    }

    [Theory]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln")]
    [InlineData("glutenfreie nudeln und salz", "glutenfreie Nudeln und Salz")]
    [InlineData("nudeln und salz", "Nudeln (glutenfrei) und Salz")]
    [InlineData("nudeln", "Nudeln, gekocht, glutenfrei")]
    [InlineData("nudeln", "Nudeln, am besten glutenfrei")]
    [InlineData("nudeln", "Nudeln (frisch, glutenfrei)")]
    [InlineData("nudeln", "Nudeln (glutenfreie Spaghetti)")]
    [InlineData("frisches brot", "glutenfreies, frisches Brot")]
    [InlineData("glutenfreie und vegane nudeln", "glutenfreie und vegane Nudeln")]
    [InlineData("nudeln und paniermehl", "Nudeln und Paniermehl (beides glutenfrei)")]
    [InlineData("pizzateig mit glutenfreiem mehl", "Pizzateig mit glutenfreiem Mehl")]
    public void ItsOwnFoodIsStillFree(string canonical, string line) =>
        Assert.False(Matcher.Match(canonical, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("vegane butter und milch", "vegane Butter und Milch", FoodTraits.Milk)]
    [InlineData("vegane butter und milch", "Butter, vegane, und Milch", FoodTraits.Milk)]
    [InlineData("schnitzel mit veganer sauce", "Schnitzel mit veganer Sauce", FoodTraits.Meat)]
    [InlineData("sauce", "Sauce (vegane Sahne und Käse)", FoodTraits.Milk)]
    [InlineData("vegane tarte ohne ei mit käse", "vegane Tarte ohne Ei mit Käse", FoodTraits.Milk)]
    public void Vegan_LeavesTheAnimalFoodNextToIt(string canonical, string line, FoodTraits kept) =>
        Assert.True(Matcher.Match(canonical, line).Contains.HasFlag(kept));

    [Theory]
    [InlineData("milch und rahm", "Milch (laktosefrei) und Rahm", LactoseLoad.High)]
    [InlineData("laktosefreie milch mit rahm", "laktosefreie Milch mit Rahm", LactoseLoad.High)]
    [InlineData("laktosefreie milch", "laktosefreie Milch (und Rahm)", LactoseLoad.High)]
    [InlineData("rahm und salz", "Rahm (laktosefrei) und Salz", LactoseLoad.None)]
    [InlineData("milch und rahm", "Milch und Rahm (beides laktosefrei)", LactoseLoad.None)]
    public void Lactose_GoesByEachFood(string canonical, string line, LactoseLoad expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, line)?.Lactose.Load);

    /// <summary>The dried note brings the sulphites, so a word on the apricots holds for it too.</summary>
    [Theory]
    [InlineData("aprikose", "Aprikosen, getrocknet, ungeschwefelt")]
    [InlineData("ungeschwefelte aprikosen", "ungeschwefelte Aprikosen, getrocknet")]
    [InlineData("ei", "Eier, vegan")]
    public void NotesBehindTheFoodGoWithIt(string canonical, string line) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(canonical, line).Contains & (FoodTraits.Sulphites | FoodTraits.Egg));

    /// <summary>A swap for the food that is free already would read as the answer to the other one.</summary>
    [Theory]
    [InlineData("nudeln und paniermehl", "Nudeln (glutenfrei) und Paniermehl", "Glutenfreie Nudeln", "Glutenfreies Paniermehl")]
    [InlineData("vegane butter und milch", "vegane Butter und Milch", "Laktosefreie Butter", "Laktosefreie Milch")]
    [InlineData("butter und milch", "Butter (laktosefrei) und Milch", "Laktosefreie Butter", "Laktosefreie Milch")]
    public void OnlyTheOtherFoodGetsASwap(string canonical, string line, string notOffered, string offered)
    {
        var swaps = Kb.FindAll(canonical, line, CookingContext.Any).Select(s => s.ToDisplay).ToList();

        Assert.Contains(offered, swaps);
        Assert.DoesNotContain(notOffered, swaps);
    }

    /// <summary>Gluten-free crumbs may be made of wheat starch, wherever the word stands.</summary>
    [Theory]
    [InlineData("paniermehl", "Paniermehl, glutenfreies")]
    [InlineData("glutenfreies paniermehl", "glutenfreies Paniermehl")]
    [InlineData("paniermehl und haferflocken", "Paniermehl (glutenfreies) und Haferflocken")]
    public void GlutenFreeCrumbs_MayStillHoldWheat(string canonical, string line)
    {
        var match = Matcher.Match(canonical, line);

        Assert.False(match.Contains.HasFlag(FoodTraits.Wheat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Wheat));
    }

    [Fact]
    public void VeganFood_StillTellsWhatItMayBeMadeOf()
    {
        var match = Matcher.Match("vegane Sahne, sojafrei und Milch", "vegane Sahne, sojafrei und Milch");

        Assert.True(match.MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.False(match.MayContain.HasFlag(FoodTraits.Soy));
    }
}
