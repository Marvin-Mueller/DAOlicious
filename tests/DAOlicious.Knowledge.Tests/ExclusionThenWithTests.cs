using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "ohne …" ends at a later "mit": the food behind it is in the line ("Brot ohne Zucker mit
/// Haselnüssen"), and what is left out never rates it.
/// </summary>
public sealed class ExclusionThenWithTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    /// <summary>As in the ingest: name and line together, and the name says the same as the line.</summary>
    private static TraitMatch MatchWithName(string line)
    {
        var match = Matcher.Match(line, line);
        var lineOnly = Matcher.Match(string.Empty, line);
        Assert.Equal((lineOnly.Contains, lineOnly.MayContain), (match.Contains, match.MayContain));
        return match;
    }

    [Theory]
    [InlineData("Brot ohne Zucker mit Haselnüssen", FoodTraits.TreeNuts | FoodTraits.Hazelnut)]
    [InlineData("Kuchen ohne Mehl mit Nüssen", FoodTraits.TreeNuts)]
    [InlineData("Schokolade ohne Zucker mit Milch", FoodTraits.Milk)]
    [InlineData("Suppe ohne Fleisch mit Sellerie", FoodTraits.Celery)]
    [InlineData("Suppe ohne Fleisch und mit Sellerie", FoodTraits.Celery)]
    [InlineData("Suppe ohne Fleisch, dafür mit Sellerie", FoodTraits.Celery)]
    [InlineData("Suppe ohne Fleisch dafür mit Sellerie", FoodTraits.Celery)]
    [InlineData("Brot (ohne Zucker mit Sesam)", FoodTraits.Sesame)]
    [InlineData("Brot ohne Milch mit Sesam ohne Ei", FoodTraits.Sesame)]
    [InlineData("Nudeln ohne Ei mit Eiweiss", FoodTraits.Egg)]
    public void FoodAfterWith_IsInTheLine(string line, FoodTraits expected) =>
        Assert.Equal(expected, MatchWithName(line).Contains & expected);

    [Theory]
    [InlineData("Müsli ohne Nüsse mit Mandeln")]
    [InlineData("Müsli ohne Nüsse, mit Mandeln")]
    [InlineData("Müsli ohne Nüsse mit Rosinen, Mandeln")]
    public void OneNutAfterWithoutNuts_IsTheOnlyNut(string line)
    {
        var match = MatchWithName(line);

        Assert.Equal(FoodTraits.TreeNuts | FoodTraits.Almond, match.Contains & (FoodTraits.TreeNuts | TreeNutKinds.All));
        Assert.Equal(FoodTraits.None, match.MayContain & TreeNutKinds.All);
    }

    [Fact]
    public void NutsAfterWithoutAlmonds_AreEveryOtherNut()
    {
        var match = MatchWithName("Müsli ohne Mandeln mit Nüssen");

        Assert.True(match.Contains.HasFlag(FoodTraits.TreeNuts));
        Assert.Equal(TreeNutKinds.All & ~FoodTraits.Almond, match.MayContain & TreeNutKinds.All);
    }

    [Fact]
    public void ChocolateAfterWithoutNuts_BringsNoNutBack()
    {
        var match = MatchWithName("Müsli ohne Nüsse mit Schokolade");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.TreeNuts | TreeNutKinds.All));
    }

    [Fact]
    public void SausageAfterWithoutMeat_MayBePork()
    {
        var match = MatchWithName("Suppe ohne Fleisch mit Wurst");

        Assert.True(match.Contains.HasFlag(FoodTraits.Meat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Pork | FoodTraits.MammalMeat));
    }

    [Fact]
    public void MinceAfterWithoutPork_IsNoPork() =>
        Assert.False(MatchWithName("Suppe ohne Schweinefleisch mit Hackfleisch").MayContain.HasFlag(FoodTraits.Pork));

    [Fact]
    public void WithoutAAndB_LeavesBothOut()
    {
        var match = MatchWithName("Kekse ohne Sesam und Nüsse");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Sesame | FoodTraits.TreeNuts | TreeNutKinds.All));
    }

    [Theory]
    [InlineData("Schnitzel ohne Panade mit veganer Sauce", FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Brot ohne Zucker mit glutenfreien Haferflocken", FoodTraits.Gluten | FoodTraits.Wheat, LactoseLoad.None)]
    [InlineData("Quiche ohne Speck mit veganer Sahne", FoodTraits.Egg | FoodTraits.Milk, LactoseLoad.High)]
    [InlineData("Tofu ohne Zucker mit veganer Sahne und Käse", FoodTraits.Soy | FoodTraits.Milk, LactoseLoad.None)]
    public void QualifierAfterWith_LeavesTheOtherFoodsAlone(string line, FoodTraits expected, LactoseLoad atLeast)
    {
        var match = MatchWithName(line);

        Assert.Equal(expected, match.Contains & expected);
        Assert.False(match.LactoseFree);
        Assert.True((match.Lactose ?? LactoseLoad.None) >= atLeast);
    }

    /// <summary>The broth says nothing about the animal of the cutlet in front of the "ohne".</summary>
    [Theory]
    [InlineData("Schnitzel ohne Panade mit Hühnerbrühe")]
    [InlineData("Schnitzel ohne Panade mit Geflügelfond")]
    [InlineData("Hackfleisch ohne Ei mit Rinderfond")]
    [InlineData("Hackfleisch ohne Ei mit Rindfleisch")]
    [InlineData("Hackfleisch ohne Ei mit Rinderhackfleisch")]
    [InlineData("Hackfleisch (ohne Ei mit Rinderfond)")]
    public void SpeciesAfterWith_DoesNotSettleTheMeatInFront(string line)
    {
        var match = MatchWithName(line);

        Assert.True(match.Contains.HasFlag(FoodTraits.Meat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Pork));
        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.MammalMeat));
    }

    [Theory]
    [InlineData("Rinderhackfleisch ohne Ei mit Zwiebeln")]
    [InlineData("Hackfleisch (ohne Ei mit Zwiebeln) vom Rind")]
    [InlineData("Suppe ohne Ei mit Hackfleisch vom Rind")]
    public void SpeciesNextToItsMeat_StillSettlesIt(string line) =>
        Assert.False(MatchWithName(line).MayContain.HasFlag(FoodTraits.Pork));

    [Theory]
    [InlineData("Kuchen ohne Butter mit veganer Butter", FoodTraits.Milk)]
    [InlineData("Kuchen ohne Butter mit Butter, vegan", FoodTraits.Milk)]
    [InlineData("Kuchen ohne Ei mit veganem Ei", FoodTraits.Egg)]
    [InlineData("Brot ohne Milch mit pflanzlicher Milch", FoodTraits.Milk)]
    [InlineData("Suppe ohne Fleisch mit veganer Wurst", FoodTraits.Meat | FoodTraits.Pork | FoodTraits.MammalMeat)]
    public void PlantReplacementAfterWith_KeepsTheExclusion(string line, FoodTraits gone)
    {
        var match = MatchWithName(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }

    /// <summary>What a plant substitute may be made of counts behind the "mit" as anywhere else.</summary>
    [Theory]
    [InlineData("Quiche ohne Speck mit veganer Sahne", FoodTraits.Soy | FoodTraits.Cashew)]
    [InlineData("Reis ohne Zucker mit veganem Schnitzel", FoodTraits.Soy | FoodTraits.Wheat)]
    public void PlantSubstituteAfterWith_LeavesItsPlantOpen(string line, FoodTraits open) =>
        Assert.Equal(open, MatchWithName(line).MayContain & open);

    [Fact]
    public void PlantSubstituteAfterWithoutGluten_IsNotMadeOfWheat()
    {
        var match = MatchWithName("Reis ohne Gluten mit veganem Schnitzel");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Soy));
    }

    [Theory]
    [InlineData("Tofu ohne Zucker mit veganer Sahne", FoodTraits.Milk)]
    [InlineData("Reis ohne Zucker mit glutenfreiem Brot", FoodTraits.Gluten)]
    [InlineData("Reis ohne Zucker mit Tofu und glutenfreien Haferflocken", FoodTraits.Gluten)]
    [InlineData("Quiche ohne Speck mit Sahne, vegan", FoodTraits.Milk | FoodTraits.Egg)]
    public void QualifierAfterWith_CountsForItsOwnFood(string line, FoodTraits gone) =>
        Assert.Equal(FoodTraits.None, MatchWithName(line).Contains & gone);

    /// <summary>A food whose traits the qualifier takes away is still a food the lists know.</summary>
    [Fact]
    public void VeganSausageAfterWith_IsChecked()
    {
        const string line = "Suppe ohne Fleisch mit veganer Wurst";
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.False(MatchWithName(line).Contains.HasFlag(FoodTraits.Meat));
        Assert.Equal(kb.GapOf("suppe mit veganer wurst", "Suppe mit veganer Wurst"), kb.GapOf("suppe ohne fleisch mit veganer wurst", line));
    }

    [Fact]
    public void LactoseFreeMilkAfterWith_AddsNoLactose()
    {
        var match = MatchWithName("Reis ohne Zucker mit laktosefreier Milch");

        Assert.True(match.Contains.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.None, match.Lactose);
    }

    [Theory]
    [InlineData("Nusskuchen ohne Nüsse mit Schokolade", FoodTraits.TreeNuts | FoodTraits.Hazelnut)]
    [InlineData("Wurst ohne Fleisch mit Erbsen", FoodTraits.Pork)]
    public void FoodInFrontOfTheOhne_IsNotAdded(string line, FoodTraits gone)
    {
        var match = MatchWithName(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }

    [Theory]
    [InlineData("Müsli ohne Nüsse (statt mit Mandeln)", FoodTraits.TreeNuts | FoodTraits.Almond)]
    [InlineData("Müsli ohne Nüsse statt mit Mandeln", FoodTraits.TreeNuts | FoodTraits.Almond)]
    [InlineData("Tofu ohne Zusätze statt Schnitzel mit Ei", FoodTraits.Egg | FoodTraits.Meat)]
    public void WithBehindStatt_AddsNothing(string line, FoodTraits gone)
    {
        var match = MatchWithName(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }

    /// <summary>The flavour stands behind the name; what the name leaves out does not hide that.</summary>
    [Fact]
    public void SnackWithoutSomething_StillAsksForItsFlavour()
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.Equal(kb.GapOf("nachos", "Nachos, Käse"), kb.GapOf("nachos ohne gluten", "Nachos ohne Gluten, Käse"));
        Assert.NotEqual(KnowledgeGap.None, kb.GapOf("nachos ohne gluten", "Nachos ohne Gluten, Käse"));
    }

    /// <summary>Words that count only as the name of the food keep counting when a "mit" follows.</summary>
    [Theory]
    [InlineData("filet ohne butter mit käse", FoodTraits.Meat | FoodTraits.Fish)]
    [InlineData("filet (ohne butter mit käse)", FoodTraits.Meat | FoodTraits.Fish)]
    [InlineData("schnecken ohne knoblauch mit kräutern", FoodTraits.Molluscs)]
    [InlineData("bio schnecken ohne knoblauch mit kräutern", FoodTraits.Molluscs)]
    [InlineData("gepökelte zunge ohne fett mit senf", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("teig ohne zucker mit sesam", FoodTraits.Gluten | FoodTraits.Wheat)]
    public void NameInFrontOfTheOhne_StillNamesTheFood(string name, FoodTraits expected)
    {
        var match = Matcher.Match(name, name);

        Assert.Equal(expected, (match.Contains | match.MayContain) & expected);
    }

    [Theory]
    [InlineData("tomatensauce ohne zucker", "tomatensauce")]
    [InlineData("tofu ohne zusätze statt schnitzel mit ei", "tofu")]
    [InlineData("suppe ohne fleisch mit sellerie", "suppe mit sellerie")]
    [InlineData("brot mit nüssen ohne milch mit sesam ohne ei", "brot mit nüssen mit sesam")]
    [InlineData("bohnen mit speck", "bohnen mit speck")]
    [InlineData("ohne zucker", "ohne zucker")]
    public void WithoutExclusions_KeepsTheFood(string name, string expected) =>
        Assert.Equal(expected, TraitMatcher.WithoutExclusions(name));

    [Theory]
    [InlineData("tomate ohne zucker", "tomate")]
    [InlineData("reis ohne tomate", "reis")]
    [InlineData("reis ohne zucker mit tomate", "tomate")]
    public void Histamine_GoesByTheFoodNotByWhatIsLeftOut(string name, string ratedAs)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.NotNull(kb.LookupProfile(ratedAs));
        Assert.Equal(kb.LookupProfile(ratedAs)!.Histamine, kb.LookupProfile(name)!.Histamine);
    }

    [Fact]
    public void OnlyTheLeftOutFoodIsKnown_TheLineStaysUnknown() =>
        Assert.Equal(KnowledgeGap.Unknown, KnowledgeBase.Create(TestSighi.Load()).GapOf("blubber ohne zucker", "Blubber ohne Zucker"));

    /// <summary>A qualifier behind an alternative among the added foods describes that alternative, not the line.</summary>
    [Theory]
    [InlineData("Kuchen ohne Ei, mit Butter oder Margarine (vegan)", FoodTraits.Milk)]
    [InlineData("Kuchen ohne Ei mit Butter bzw. Margarine, vegan", FoodTraits.Milk)]
    [InlineData("Schnitzel ohne Panade, mit Käse oder Tofu (vegan)", FoodTraits.Meat | FoodTraits.Milk | FoodTraits.Pork | FoodTraits.MammalMeat)]
    [InlineData("Hackfleisch ohne Zusätze, mit Zwiebeln oder Tofu (vegan)", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Brot ohne Zucker, mit Weizen oder Hafer (glutenfrei)", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Quiche ohne Speck, mit Sahne oder Sojasahne (vegan)", FoodTraits.Egg | FoodTraits.Milk)]
    [InlineData("Suppe ohne Ei mit Speck alternativ veganer Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Suppe ohne Ei mit Speck ersatzweise veganer Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Suppe ohne Ei mit Speck z. B. veganer Speck", FoodTraits.Meat | FoodTraits.Pork)]
    public void QualifierBehindAnAddedAlternative_LeavesTheLineAlone(string line, FoodTraits expected)
    {
        var match = MatchWithName(line);

        Assert.Equal(expected, (match.Contains | match.MayContain) & expected);
        Assert.False(match.LactoseFree);
    }

    /// <summary>Leaving out one product settles nothing for another food that may hold the same.</summary>
    [Theory]
    [InlineData("Pizza ohne Schinken mit Hackfleisch", FoodTraits.Pork)]
    [InlineData("Suppe ohne Speck mit Wurst", FoodTraits.Pork | FoodTraits.MammalMeat)]
    [InlineData("Reis ohne Butter mit Schokolade", FoodTraits.Milk)]
    public void ProductLeftOut_KeepsWhatTheAddedFoodMayContain(string line, FoodTraits open) =>
        Assert.Equal(open, MatchWithName(line).MayContain & open);

    [Theory]
    [InlineData("Reis ohne Milch mit Schokolade", FoodTraits.Milk)]
    [InlineData("Reis ohne Milchprodukte mit Schokolade", FoodTraits.Milk)]
    [InlineData("Suppe ohne Schwein mit Wurst", FoodTraits.Pork)]
    [InlineData("Müsli ohne Haselnüsse mit Nüssen", FoodTraits.Hazelnut)]
    public void AllergenLeftOut_SettlesTheAddedFoodToo(string line, FoodTraits gone)
    {
        var match = MatchWithName(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }
}
