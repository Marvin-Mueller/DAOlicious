using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "ohne …" ends at a later "mit" or another word that adds a food: the food behind it is in the line ("Brot ohne Zucker mit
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
        Assert.Equal(AreAllergensOpen("suppe mit veganer wurst", "Suppe mit veganer Wurst"), AreAllergensOpen("suppe ohne fleisch mit veganer wurst", line));

        bool AreAllergensOpen(string name, string text)
        {
            return kb.GapOf(name, text) is KnowledgeGap.Allergens or KnowledgeGap.Unknown;
        }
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

    /// <summary>Every word that adds a food ends the exclusion as "mit" does.</summary>
    [Theory]
    [InlineData("inkl.")]
    [InlineData("incl.")]
    [InlineData("inclusive")]
    [InlineData("inklusive")]
    [InlineData("einschl.")]
    [InlineData("einschließlich")]
    [InlineData("zzgl.")]
    [InlineData("zuzüglich")]
    [InlineData("plus")]
    [InlineData("samt")]
    [InlineData("mitsamt")]
    [InlineData("nebst")]
    [InlineData("dazu")]
    [InlineData("auf")]
    [InlineData("Plus 20 g")]
    public void AddingWord_CountsLikeMit(string word)
    {
        string[] lines =
        [
            "Müsli ohne Zucker # Nüsse", "Müsli ohne Nüsse # Mandeln", "Müsli ohne Nüsse, # Mandeln", "Brot (ohne Zucker # Sesam)",
            "Schnitzel ohne Panade # Hühnerbrühe", "Schnitzel ohne Panade # veganer Sauce", "Tomate ohne Haut # Reis", "Suppe ohne Fleisch # Speck und Käse",
        ];
        var kb = KnowledgeBase.Create(TestSighi.Load());
        Assert.All(lines, line =>
        {
            var (added, with) = (line.Replace("#", word, StringComparison.Ordinal), line.Replace("#", "mit", StringComparison.Ordinal));
            var (match, expected) = (MatchWithName(added), MatchWithName(with));

            Assert.Equal((expected.Contains, expected.MayContain, expected.Lactose), (match.Contains, match.MayContain, match.Lactose));
            Assert.Equal(kb.LookupProfile(with, with), kb.LookupProfile(added, added));
            Assert.Equal(kb.GapOf(with, with), kb.GapOf(added, added));
        });
    }

    [Theory]
    [InlineData("Müsli ohne Zucker inkl. Nüsse", FoodTraits.TreeNuts)]
    [InlineData("Brot ohne Zucker plus Nüsse", FoodTraits.TreeNuts)]
    [InlineData("Granola ohne Zucker plus Mandeln", FoodTraits.TreeNuts | FoodTraits.Almond)]
    [InlineData("Quiche ohne Speck auf Mürbeteig mit Sesam", FoodTraits.Gluten | FoodTraits.Sesame)]
    public void FoodAfterAnAddingWord_IsInTheLine(string line, FoodTraits expected) =>
        Assert.Equal(expected, MatchWithName(line).Contains & expected);

    /// <summary>"auf veganer Basis" says how the whole food is made.</summary>
    [Fact]
    public void OnVeganBasis_AddsNoFood() =>
        Assert.False(MatchWithName("Quiche ohne Speck, auf veganer Basis").Contains.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("Müsli mit oder ohne Nüsse", FoodTraits.TreeNuts)]
    [InlineData("Müsli mit/ohne Nüsse", FoodTraits.TreeNuts)]
    [InlineData("Müsli ohne oder mit Nüssen", FoodTraits.TreeNuts)]
    [InlineData("Müsli (mit bzw. ohne Mandeln)", FoodTraits.TreeNuts | FoodTraits.Almond)]
    [InlineData("Reis, mit und ohne Sesam", FoodTraits.Sesame)]
    [InlineData("Brot ohne Zucker mit oder ohne Sellerie", FoodTraits.Celery)]
    [InlineData("Reis mit oder ohne Käse", FoodTraits.Milk)]
    public void WithOrWithout_DependsOnTheProduct(string line, FoodTraits open)
    {
        var match = MatchWithName(line);

        Assert.Equal(FoodTraits.None, match.Contains & open);
        Assert.Equal(open, match.MayContain & open);
    }

    /// <summary>What may be added says nothing about the food in front: neither its animal nor whether it is vegan.</summary>
    [Theory]
    [InlineData("Schnitzel mit oder ohne Hühnerbrühe", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Schnitzel mit oder ohne vegane Sauce", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("filet mit oder ohne haut", FoodTraits.Meat | FoodTraits.Fish)]
    public void WithOrWithout_LeavesTheFoodInFrontAlone(string line, FoodTraits expected)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(expected, (match.Contains | match.MayContain) & expected);
    }

    /// <summary>The word in front describes the food in front, not what may be added to it.</summary>
    [Theory]
    [InlineData("Vegane Suppe mit oder ohne Parmesan", FoodTraits.Milk)]
    [InlineData("Veganer Burger mit oder ohne Käse", FoodTraits.Milk)]
    [InlineData("Veganer Reis mit oder ohne Garnelen", FoodTraits.Crustaceans)]
    [InlineData("Suppe (vegan) mit oder ohne Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Glutenfreie Suppe mit oder ohne Brot", FoodTraits.Gluten)]
    public void QualifierInFront_LeavesTheOptionalFoodOpen(string line, FoodTraits open)
    {
        var match = MatchWithName(line);

        Assert.Equal(FoodTraits.None, match.Contains & open);
        Assert.Equal(open, match.MayContain & open);
    }

    [Fact]
    public void LactoseFreeInFront_LeavesTheLactoseOfTheOptionalFood()
    {
        Assert.Equal(LactoseLoad.High, MatchWithName("Laktosefreie Suppe mit oder ohne Sahne").Lactose);
        Assert.Equal(LactoseLoad.None, MatchWithName("Laktosefreie Sahne mit oder ohne Salz").Lactose);
        Assert.NotEqual(LactoseLoad.High, MatchWithName("Suppe mit oder ohne laktosefreie Sahne").Lactose);
    }

    /// <summary>With a "vegan" of its own the optional food has nothing of an animal.</summary>
    [Fact]
    public void OptionalFoodWithItsOwnQualifier_IsSettled()
    {
        var match = MatchWithName("Suppe mit oder ohne veganen Käse");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & FoodTraits.Milk);
    }

    /// <summary>The stricter food counts, whichever of the two the name ends with.</summary>
    [Theory]
    [InlineData("tomate ohne haut mit reis")]
    [InlineData("tomate ohne haut plus reis")]
    [InlineData("reis ohne salz plus tomate")]
    [InlineData("reis mit oder ohne tomate")]
    [InlineData("tomate mit oder ohne reis")]
    [InlineData("tomate mit oder ohne haut")]
    public void Histamine_TakesTheStricterOfFoodAndAddition(string name)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.Equal(kb.LookupProfile("tomate")!.Histamine.Class, kb.LookupProfile(name)!.Histamine.Class);
        Assert.NotEqual(ToleranceClass.WellTolerated, kb.LookupProfile(name)!.Histamine.Class);
    }

    /// <summary>With several additions the last word of the name rates none of the others.</summary>
    [Theory]
    [InlineData("reis mit oder ohne salz mit tomaten", "tomate")]
    [InlineData("reis mit oder ohne salz plus tomaten", "tomate")]
    [InlineData("reis mit oder ohne salz und mit tomate", "tomate")]
    [InlineData("reis mit oder ohne tomate mit mais", "tomate")]
    [InlineData("reis ohne salz mit tomate mit mais", "tomate")]
    [InlineData("reis ohne salz mit tomate plus mais", "tomate")]
    [InlineData("kartoffeln mit oder ohne schale mit spinat", "spinat")]
    [InlineData("kartoffeln mit/ohne schale samt spinat", "spinat")]
    [InlineData("brot mit oder ohne kruste mit walnüssen", "walnuss")]
    [InlineData("brot mit oder ohne kruste plus nüsse", "nüsse")]
    [InlineData("tomaten mit reis mit oder ohne butter", "tomate")]
    [InlineData("spinat mit sellerie mit oder ohne butter", "spinat")]
    [InlineData("walnüsse mit reis mit/ohne butter", "walnuss")]
    [InlineData("parmesan mit brot mit oder ohne butter", "parmesan")]
    [InlineData("erdnüsse mit butter mit oder ohne salz", "erdnuss")]
    [InlineData("tomaten auf reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten plus reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten samt reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten inkl. reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten incl. reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten aus reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten in reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten + reis mit oder ohne butter", "tomate")]
    [InlineData("tomaten mit reis ohne butter mit mais", "tomate")]
    [InlineData("reis mit oder ohne butter mit tomaten + mais", "tomate")]
    [InlineData("reis mit oder ohne butter mit tomaten auf mais", "tomate")]
    [InlineData("spinat-mais mit oder ohne butter", "spinat")]
    [InlineData("reis mit oder ohne butter plus spinat-mais", "spinat")]
    [InlineData("lachs mit oder ohne butter plus spinat-mais", "spinat")]
    [InlineData("lachs-parmesan mit oder ohne butter", "parmesan")]
    public void Histamine_CountsEveryAddition(string name, string strictest)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        // The demo excerpt of the list does not rate every food; such an addition has to leave the line open.
        if (kb.GapOf(strictest, strictest) is KnowledgeGap.Histamine or KnowledgeGap.Unknown)
        {
            Assert.NotEqual(KnowledgeGap.None, kb.GapOf(name, name));
            return;
        }

        Assert.True(kb.LookupProfile(name)!.Histamine.Class <= kb.LookupProfile(strictest)!.Histamine.Class);
    }

    /// <summary>The name ends at the comma or bracket, so only the line shows what else is in the food.</summary>
    [Theory]
    [InlineData("reis mit oder ohne butter", "Reis mit oder ohne Butter, mit Tomaten")]
    [InlineData("reis mit oder ohne butter", "Reis mit oder ohne Butter, mit Mais oder Tomaten")]
    [InlineData("reis mit oder ohne butter", "Reis mit oder ohne Butter (und Tomaten)")]
    [InlineData("reis mit oder ohne butter oder margarine", "Reis mit oder ohne Butter oder Margarine, mit Tomaten")]
    [InlineData("reis ohne salz mit mais", "Reis ohne Salz mit Mais, mit oder ohne Tomate")]
    [InlineData("reis ohne salz", "Reis ohne Salz (mit Tomaten)")]
    [InlineData("reis mit oder ohne butter", "Reis (mit Tomaten) mit oder ohne Butter")]
    [InlineData("reis mit oder ohne butter", "Reis (Tomaten) mit oder ohne Butter")]
    [InlineData("reis mit oder ohne butter", "Reis (mit Tomaten auf Mais) mit oder ohne Butter")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Tomaten gekocht")]
    public void Histamine_CountsWhatTheLineAddsBehindTheName(string name, string line)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.Equal(kb.LookupProfile("tomate")!.Histamine.Class, kb.LookupProfile(name, line)!.Histamine.Class);
    }

    [Theory]
    [InlineData("reis mit oder ohne tomate mit mais", "Reis mit oder ohne Tomate mit Mais", false)]
    [InlineData("reis mit oder ohne salz mit blubber mit reis", "Reis mit oder ohne Salz mit Blubber mit Reis", true)]
    [InlineData("reis mit oder ohne reis", "Reis mit oder ohne Reis, mit Blubber", true)]
    [InlineData("blubber mit reis mit oder ohne reis", "Blubber mit Reis mit oder ohne Reis", true)]
    [InlineData("reis ohne salz plus etwas für die form", "Reis ohne Salz plus etwas für die Form", false)]
    [InlineData("reis mit oder ohne reis", "Reis mit oder ohne Reis, gekocht", false)]
    [InlineData("reis ohne reis", "Reis ohne Reis, mit der Gabel gelockert", false)]
    public void UnratedAddition_LeavesTheHistamineOpen(string name, string line, bool isOpen) =>
        Assert.Equal(isOpen, KnowledgeBase.Create(TestSighi.Load()).GapOf(name, line) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);

    /// <summary>
    /// The food in front warns itself, and that must not hide what is open: every line either has the class of its
    /// strictest food or says that something is not checked.
    /// </summary>
    [Theory]
    [InlineData("brot mit oder ohne salz mit tomaten belegt", "Brot mit oder ohne Salz mit Tomaten belegt", "tomate")]
    [InlineData("lachs mit oder ohne salz mit spinat gefüllt", "Lachs mit oder ohne Salz mit Spinat gefüllt", "spinat")]
    [InlineData("brot mit oder ohne salz mit walnüssen bestreut", "Brot mit oder ohne Salz mit Walnüssen bestreut", "walnuss")]
    [InlineData("brot mit oder ohne salz mit tomaten vom vortag", "Brot mit oder ohne Salz mit Tomaten vom Vortag", "tomate")]
    [InlineData("brot mit oder ohne salz mit tomaten obendrauf", "Brot mit oder ohne Salz mit Tomaten obendrauf", "tomate")]
    [InlineData("brot ohne salz mit tomaten belegt", "Brot ohne Salz mit Tomaten belegt", "tomate")]
    [InlineData("brot ohne salz mit walnüssen bestreut", "Brot ohne Salz mit Walnüssen bestreut", "walnuss")]
    [InlineData("lachs ohne salz mit spinat vom vortag", "Lachs ohne Salz mit Spinat vom Vortag", "spinat")]
    [InlineData("lachs mit quiche mit oder ohne salz", "Lachs mit Quiche mit oder ohne Salz", "quiche")]
    [InlineData("lachs ohne salz mit walnüssen obendrauf", "Lachs ohne Salz mit Walnüssen obendrauf", "walnuss")]
    [InlineData("brot mit tomaten belegt mit oder ohne salz", "Brot mit Tomaten belegt mit oder ohne Salz", "tomate")]
    [InlineData("tomaten geschält mit brot mit oder ohne salz", "Tomaten geschält mit Brot mit oder ohne Salz", "tomate")]
    [InlineData("tomaten gekocht mit oder ohne salz mit brot", "Tomaten gekocht mit oder ohne Salz mit Brot", "tomate")]
    [InlineData("parmesan wahlweise mit oder ohne brot", "Parmesan wahlweise mit oder ohne Brot", "parmesan")]
    [InlineData("tomaten gekocht mit oder ohne brot", "Tomaten gekocht mit oder ohne Brot", "tomate")]
    [InlineData("walnüsse gerieben mit oder ohne brot", "Walnüsse gerieben mit oder ohne Brot", "walnuss")]
    [InlineData("brot mit oder ohne salz", "Brot mit oder ohne Salz, mit Tomaten belegt", "tomate")]
    public void WordBehindAFood_HidesNeitherItsRatingNorTheGap(string name, string line, string strictest)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());
        var isOpen = kb.GapOf(name, line) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

        Assert.True(isOpen || kb.LookupProfile(name, line)!.Histamine.Class <= kb.LookupProfile(strictest)!.Histamine.Class);
        if (kb.GapOf(strictest, strictest) is KnowledgeGap.Histamine or KnowledgeGap.Unknown)
        {
            Assert.True(isOpen);
        }
    }

    /// <summary>The pack makes the fish stricter, wherever the food stands and whether or not it is optional.</summary>
    [Theory]
    [InlineData("lachs aus der dose mit oder ohne salz", "lachs aus der dose mit oder ohne salz")]
    [InlineData("lachs in der dose mit oder ohne salz", "lachs in der dose mit oder ohne salz")]
    [InlineData("lachs in dosen mit oder ohne salz", "lachs in dosen mit oder ohne salz")]
    [InlineData("lachs aus der dose mit oder ohne salz mit reis", "lachs aus der dose mit oder ohne salz mit reis")]
    [InlineData("reis mit oder ohne salz mit lachs aus der dose", "reis mit oder ohne salz mit lachs aus der dose")]
    [InlineData("reis mit lachs aus der dose mit oder ohne salz", "reis mit lachs aus der dose mit oder ohne salz")]
    [InlineData("reis mit oder ohne lachs aus der dose", "reis mit oder ohne lachs aus der dose")]
    [InlineData("reis mit oder ohne salz", "reis mit oder ohne salz, mit lachs aus der dose")]
    public void CannedFood_KeepsTheRatingOfTheCan(string name, string line)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());
        var canned = kb.LookupProfile("lachs aus der dose", "lachs aus der dose")!.Histamine.Class;

        Assert.True(kb.LookupProfile(name, line)!.Histamine.Class <= canned || IsHistamineOpen(kb, name, line));
    }

    /// <summary>Split at its "und" or "oder", a line no longer shows that the part in front joins two foods.</summary>
    [Theory]
    [InlineData("tomaten mit reis und mais mit oder ohne butter", "tomate")]
    [InlineData("tomaten mit reis & mais mit oder ohne butter", "tomate")]
    [InlineData("tomaten mit reis oder mais mit oder ohne butter", "tomate")]
    [InlineData("tomaten mit reis und mais mit/ohne butter", "tomate")]
    [InlineData("tomaten mit reis und mais ohne oder mit butter", "tomate")]
    [InlineData("tomaten auf reis und mais mit oder ohne butter", "tomate")]
    [InlineData("spinat mit kartoffeln und zwiebeln mit oder ohne sahne", "spinat")]
    [InlineData("tomatensalat mit mais und gurke mit oder ohne zwiebeln", "tomatensalat")]
    [InlineData("lachs mit reis und mais mit oder ohne salz", "lachs")]
    [InlineData("walnüsse mit reis und mais mit oder ohne salz", "walnuss")]
    [InlineData("reis mit oder ohne butter und tomaten mit mais", "tomate")]
    public void JoinedFoods_AreRatedBeforeTheLineIsSplit(string line, string strictest)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.True(IsHistamineOpen(kb, line, line)
            || (!IsHistamineOpen(kb, strictest, strictest)
                && kb.LookupProfile(line, line)!.Histamine.Class <= kb.LookupProfile(strictest, strictest)!.Histamine.Class));
    }

    /// <summary>A known food behind a word nobody listed is not rated, so the line says so, although the food is optional.</summary>
    [Theory]
    [InlineData("brot mit oder ohne tomaten pur", true)]
    [InlineData("brot mit oder ohne tomaten extra", true)]
    [InlineData("reis mit oder ohne tomaten darauf", true)]
    [InlineData("reis mit oder ohne parmesan g.u.", true)]
    [InlineData("reis mit oder ohne walnüsse ganz", true)]
    [InlineData("reis mit oder ohne blubber aus dem glas", true)]
    [InlineData("reis mit oder ohne blubber", false)]
    [InlineData("reis mit oder ohne knochen", false)]
    public void OptionalFoodBehindAnUnknownWord_LeavesTheHistamineOpen(string line, bool isOpen) =>
        Assert.Equal(isOpen, IsHistamineOpen(KnowledgeBase.Create(TestSighi.Load()), line, line));

    /// <summary>"auf" and "plus" can also say how the food is kept or that there is more of it.</summary>
    [Theory]
    [InlineData("Butter ohne Salz auf Zimmertemperatur", "Butter ohne Salz")]
    [InlineData("Mehl ohne Gluten auf Vorrat", "Mehl ohne Gluten")]
    [InlineData("Butter ohne Salz plus extra zum Einfetten", "Butter ohne Salz")]
    [InlineData("Mehl ohne Weizen plus etwas mehr zum Bestäuben", "Mehl ohne Weizen")]
    [InlineData("Lachs ohne Haut auf der Haut gebraten", "Lachs ohne Haut")]
    [InlineData("Fischfilet ohne Haut auf Eis", "Fischfilet ohne Haut")]
    public void NoFoodBehindTheAddingWord_ChangesNothing(string line, string plain)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());
        var (match, expected) = (MatchWithName(line), MatchWithName(plain));

        Assert.Equal((expected.Contains, expected.MayContain), (match.Contains, match.MayContain));
        Assert.Equal(kb.LookupProfile(plain, plain), kb.LookupProfile(line, line));
        Assert.Equal(kb.GapOf(plain, plain), kb.GapOf(line, line));
    }

    /// <summary>What the food is made of counts, but the word "basis" is no unrated food.</summary>
    [Fact]
    public void BaseOfAFood_CountsWithoutOpeningTheLine()
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.False(IsHistamineOpen(kb, "reis ohne ei auf blubberbasis", "Reis ohne Ei auf Blubberbasis"));
        Assert.Equal(kb.LookupProfile("tomate")!.Histamine.Class, kb.LookupProfile("reis ohne ei auf tomatenbasis")!.Histamine.Class);
        Assert.True(MatchWithName("Reis ohne Ei auf Hartweizenbasis").Contains.HasFlag(FoodTraits.Wheat));
    }

    private static bool IsHistamineOpen(KnowledgeBase kb, string name, string line) =>
        kb.GapOf(name, line) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    /// <summary>A milder warning next to an unrated food leaves the line open; the strictest class needs no more.</summary>
    [Theory]
    [InlineData("crème fraîche mit oder ohne salz mit blubber", true)]
    [InlineData("crème fraîche ohne salz mit blubber", true)]
    [InlineData("crème fraîche vom vortag mit oder ohne reis", true)]
    [InlineData("blubber ohne salz mit crème fraîche", true)]
    [InlineData("crème fraîche ohne salz mit reis serviert", false)]
    [InlineData("crème fraîche mit oder ohne blubber", false)]
    [InlineData("tomate mit oder ohne salz mit blubber", false)]
    [InlineData("crème fraîche mit blubber mit oder ohne salz", true)]
    [InlineData("crème fraîche aus dem glas mit oder ohne salz", false)]
    public void UnratedFoodNextToAWarning_StaysOpen(string name, bool isOpen)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.NotEqual(ToleranceClass.WellTolerated, kb.LookupProfile(name)!.Histamine.Class);
        Assert.Equal(isOpen, kb.GapOf(name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    [Fact]
    public void ListOfWhatIsLeftOut_AddsNothing()
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.Equal(kb.LookupProfile("reis")!.Histamine, kb.LookupProfile("reis ohne salz", "Reis ohne Salz, Tomaten")!.Histamine);
    }

    /// <summary>"incl." is read like "inkl.", in the traits as well.</summary>
    [Fact]
    public void Incl_AddsTheFoodsBehindIt() =>
        Assert.Equal(FoodTraits.Milk | FoodTraits.Mustard,
            MatchWithName("Sauce ohne Sahne incl. Parmesan und Senf").Contains & (FoodTraits.Milk | FoodTraits.Mustard));

    [Fact]
    public void WithOrWithout_StaysReadable() =>
        Assert.Equal("Müsli mit oder ohne nüsse", KnowledgeBase.Create(TestSighi.Load()).DisplayName("müsli mit oder ohne nüsse"));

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
