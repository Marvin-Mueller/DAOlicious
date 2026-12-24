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
    [InlineData("paniermehl", "Paniermehl, glutenfreie, frische Nudeln")]
    [InlineData("auflauf", "Auflauf (Nudeln, glutenfrei, Paniermehl)")]
    [InlineData("auflauf", "Auflauf (glutenfreie, vegane Nudeln, Paniermehl)")]
    [InlineData("nudeln", "glutenfreie Nudeln, z. B. Penne, Paniermehl")]
    [InlineData("nudeln", "glutenfreie Nudeln, z. B. Penne und Paniermehl")]
    [InlineData("nudeln", "glutenfreie Nudeln, in Stücken, Paniermehl")]
    public void TheOtherFoodKeepsItsGluten(string canonical, string line)
    {
        var profile = Kb.LookupProfile(canonical, line);

        Assert.True(profile?.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans));
    }

    [Theory]
    [InlineData("alkoholfreies helles bier", "Alkoholfreies, helles Bier", false)]
    [InlineData("alkoholfreier trockener weisswein und butter", "Alkoholfreier, trockener Weisswein und Butter", false)]
    [InlineData("alkoholfreies helles bier und weisswein", "Alkoholfreies, helles Bier und Weisswein", true)]
    [InlineData("alkoholfreies bier und rum", "Alkoholfreies Bier, Rum", true)]
    public void TheWordItself_HoldsNoAlcohol(string canonical, string line, bool holdsAlcohol) =>
        Assert.Equal(holdsAlcohol, Kb.LookupProfile(canonical, line)?.Contains.HasFlag(FoodTraits.Alcohol));

    /// <summary>
    /// A name that looks like an amount ("Ei") or a participle ("Gersten", "Geflügel") must not become a note of
    /// the food in front, so this goes through every entry. Breading is a note: "Schnitzel, glutenfrei, paniert".
    /// </summary>
    [Theory]
    [InlineData("glutenfreie Nudeln", FoodTraits.Gluten)]
    [InlineData("vegane Butter", FoodTraits.Meat | FoodTraits.Fish | FoodTraits.Egg | FoodTraits.Milk)]
    public void EveryFoodBehindTheComma_KeepsWhatItHolds(string freeFood, FoodTraits freed)
    {
        var lost = Matcher.Entries.Where(e => (e.Contains & freed) != FoodTraits.None && e.Key != "paniert")
            .Select(e => e.Key).Distinct(StringComparer.Ordinal).AsParallel()
            .Where(key => (Matcher.Match(string.Empty, $"Reis, {key}").Contains & ~Matcher.Match(string.Empty, $"{freeFood}, {key}").Contains & freed) != FoodTraits.None)
            .ToList();

        Assert.Empty(lost);
    }

    [Theory]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln")]
    [InlineData("glutenfreie nudeln und salz", "glutenfreie Nudeln und Salz")]
    [InlineData("nudeln und salz", "Nudeln (glutenfrei) und Salz")]
    [InlineData("nudeln", "Nudeln, gekocht, glutenfrei")]
    [InlineData("nudeln", "Nudeln, unbedingt glutenfrei")]
    [InlineData("nudeln", "Nudeln (frisch, glutenfrei)")]
    [InlineData("nudeln", "Nudeln (glutenfreie Spaghetti)")]
    [InlineData("frisches brot", "glutenfreies, frisches Brot")]
    [InlineData("glutenfreie und vegane nudeln", "glutenfreie und vegane Nudeln")]
    [InlineData("nudeln und paniermehl", "Nudeln und Paniermehl (beides glutenfrei)")]
    [InlineData("pizzateig mit glutenfreiem mehl", "Pizzateig mit glutenfreiem Mehl")]
    [InlineData("pizzateig", "Pizzateig, selbstgemacht, mit glutenfreiem Mehl")]
    [InlineData("nudeln", "Nudeln, gekocht (glutenfrei)")]
    [InlineData("nudeln", "nudeln, püriert, glutenfrei")]
    [InlineData("schnitzel", "Schnitzel (glutenfrei), paniert")]
    [InlineData("nudeln", "Nudeln in Salzwasser (unbedingt glutenfrei)")]
    [InlineData("auflauf", "Auflauf (glutenfrei, Nudeln, Paniermehl)")]
    [InlineData("nudeln", "200 g glutenfreie Nudeln, z.B. Spaghetti")]
    [InlineData("nudeln", "Nudeln, glutenfrei, z. B. Penne")]
    [InlineData("brot", "glutenfreies Brot, z. B. Toastbrot")]
    [InlineData("brot", "Brot, in Scheiben, glutenfrei")]
    [InlineData("brot", "Brot, vom Vortag, glutenfrei")]
    [InlineData("brot", "Brot, 2 Tage alt, glutenfrei")]
    [InlineData("nudeln", "Nudeln, nach Wahl, glutenfrei")]
    [InlineData("pizzateig", "Pizzateig, aus dem Kühlregal, glutenfrei")]
    [InlineData("paniermehl", "Paniermehl, glutenfrei und weizenfrei, fein")]
    [InlineData("brot", "Brot, Scheiben, glutenfrei")]
    [InlineData("mehl", "Mehl, Type 550, glutenfrei")]
    [InlineData("nudeln", "nudeln, dünn, glutenfrei")]
    [InlineData("brot", "Brot, auf Zimmertemperatur, glutenfrei")]
    [InlineData("glutenfreies brot mit oder ohne butter", "glutenfreies Brot mit oder ohne Butter")]
    [InlineData("brot", "Brot (mit oder ohne Butter), glutenfrei")]
    public void ItsOwnFoodIsStillFree(string canonical, string line) =>
        Assert.False(Matcher.Match(canonical, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("vegane butter und milch", "vegane Butter und Milch", FoodTraits.Milk)]
    [InlineData("vegane butter und milch", "Butter, vegane, und Milch", FoodTraits.Milk)]
    [InlineData("schnitzel mit veganer sauce", "Schnitzel mit veganer Sauce", FoodTraits.Meat)]
    [InlineData("sauce", "Sauce (vegane Sahne und Käse)", FoodTraits.Milk)]
    [InlineData("vegane tarte ohne ei mit käse", "vegane Tarte ohne Ei mit Käse", FoodTraits.Milk)]
    [InlineData("vegane sahne", "200 ml vegane Sahne, 1 Ei", FoodTraits.Egg)]
    [InlineData("milch und veganes ei", "Milch und veganes Ei", FoodTraits.Milk)]
    [InlineData("vegane butter", "vegane Butter, Geflügelbrust", FoodTraits.Meat)]
    [InlineData("vegane butter", "vegane butter, geflügelstreifen", FoodTraits.Meat)]
    [InlineData("sauce", "Sauce (Sahne, vegan, Käse)", FoodTraits.Milk)]
    [InlineData("vegane butter", "vegane Butter, in Würfeln, Milch", FoodTraits.Milk)]
    [InlineData("sahne", "Sahne, 1 Gurke, vegan", FoodTraits.Milk)]
    [InlineData("fisch", "Fisch, in Butter, vegan", FoodTraits.Fish)]
    [InlineData("vegane butter und milch mit oder ohne salz", "vegane Butter und Milch mit oder ohne Salz", FoodTraits.Milk)]
    [InlineData("vegane suppe mit oder ohne speck mit käse", "vegane Suppe mit oder ohne Speck mit Käse", FoodTraits.Milk)]
    public void Vegan_LeavesTheAnimalFoodNextToIt(string canonical, string line, FoodTraits kept) =>
        Assert.True(Matcher.Match(canonical, line).Contains.HasFlag(kept));

    /// <summary>A word behind the bracket speaks of the food in front of it, not of what may come with it.</summary>
    [Theory]
    [InlineData("nudeln", "Nudeln (mit oder ohne Käse), vegan", FoodTraits.Milk)]
    [InlineData("reis", "Reis (mit oder ohne Butter und Käse), vegan", FoodTraits.Milk)]
    [InlineData("reis", "Reis (mit oder ohne Nudeln), glutenfrei", FoodTraits.Gluten)]
    [InlineData("vegane butter", "vegane Butter, mit oder ohne Käse", FoodTraits.Milk)]
    public void OptionalFood_StaysPossible(string canonical, string line, FoodTraits kept) =>
        Assert.True(Matcher.Match(canonical, line).MayContain.HasFlag(kept));

    [Theory]
    [InlineData("milch und rahm", "Milch (laktosefrei) und Rahm", LactoseLoad.High)]
    [InlineData("butter", "Butter, Zimmertemperatur, laktosefrei", LactoseLoad.None)]
    [InlineData("joghurt", "Joghurt, Natur, laktosefrei", LactoseLoad.None)]
    [InlineData("milch", "milch, warm, laktosefrei", LactoseLoad.None)]
    [InlineData("laktosefreie sahne mit oder ohne butter", "laktosefreie Sahne mit oder ohne Butter", LactoseLoad.Low)]
    [InlineData("laktosefreie milch mit rahm", "laktosefreie Milch mit Rahm", LactoseLoad.High)]
    [InlineData("laktosefreie milch", "laktosefreie Milch (und Rahm)", LactoseLoad.High)]
    [InlineData("rahm und salz", "Rahm (laktosefrei) und Salz", LactoseLoad.None)]
    [InlineData("milch und rahm", "Milch und Rahm (beides laktosefrei)", LactoseLoad.None)]
    [InlineData("milch und veganes ei", "Milch und veganes Ei", LactoseLoad.High)]
    [InlineData("vegane butter", "vegane Butter, 2 EL Ayran", LactoseLoad.High)]
    [InlineData("veganer käse", "veganer Käse, 2 EL Ayran", LactoseLoad.High)]
    [InlineData("milch", "500 ml Milch, 1,5 % Fett, laktosefrei", LactoseLoad.None)]
    [InlineData("sahne", "Sahne mit 30 % Fett, laktosefrei", LactoseLoad.None)]
    [InlineData("butter", "Butter, in Würfeln, laktosefrei", LactoseLoad.None)]
    [InlineData("milch", "laktosefreie Milch, 30 % Sahne", LactoseLoad.High)]
    public void Lactose_GoesByEachFood(string canonical, string line, LactoseLoad expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, line)?.Lactose.Load);

    /// <summary>The dried note brings the sulphites, so a word on the apricots holds for it too.</summary>
    [Theory]
    [InlineData("aprikose", "Aprikosen, getrocknet, ungeschwefelt")]
    [InlineData("aprikose", "Aprikosen, getrocknet (ungeschwefelt)")]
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
    [InlineData("paniermehl", "Paniermehl (glutenfreies), Haferflocken")]
    [InlineData("paniermehl", "Paniermehl, glutenfreies, fein gemahlen")]
    [InlineData("paniermehl", "Paniermehl, glutenfreies (z. B. Schär)")]
    [InlineData("paniermehl", "Paniermehl, glutenfreies (gemahlen)")]
    [InlineData("semmelbrösel", "Semmelbrösel, glutenfreie (z. B. Schär)")]
    [InlineData("paniermehl", "Paniermehl, glutenfreies - fein")]
    [InlineData("paniermehl", "Paniermehl, glutenfreies und fein gemahlen")]
    [InlineData("paniermehl", "Paniermehl, glutenfreies (Schär), Haferflocken")]
    [InlineData("paniermehl", "paniermehl, glutenfreies, haferflocken")]
    [InlineData("paniermehl", "Paniermehl glutenfreie Nudeln")]
    public void GlutenFreeCrumbs_MayStillHoldWheat(string canonical, string line)
    {
        var match = Matcher.Match(canonical, line);

        Assert.False(match.Contains.HasFlag(FoodTraits.Wheat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Wheat));
    }

    /// <summary>"z. B." names the food in front once more, so what is said of that food holds for it too.</summary>
    [Theory]
    [InlineData("käse", "veganer Käse, z. B. Mozzarella")]
    [InlineData("sahne", "vegane Sahne, z. B. Sahne aus Hafer")]
    [InlineData("butter", "Butter, in Stücken, vegan")]
    public void ExamplesAndNotes_ShowNoMilkOfAVeganFood(string canonical, string line) =>
        Assert.False(Matcher.Match(canonical, line).Contains.HasFlag(FoodTraits.Milk));

    [Fact]
    public void VeganFood_StillTellsWhatItMayBeMadeOf()
    {
        var match = Matcher.Match("vegane Sahne, sojafrei und Milch", "vegane Sahne, sojafrei und Milch");

        Assert.True(match.MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.False(match.MayContain.HasFlag(FoodTraits.Soy));
    }
}
