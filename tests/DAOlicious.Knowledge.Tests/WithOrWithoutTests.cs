using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"mit oder ohne": what the optional food holds depends on the product, and nothing in front of it takes that away.</summary>
public sealed class WithOrWithoutTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    private static readonly string[] FishAndMeat = ["rindfleisch", "hähnchenbrust", "forelle", "kabeljau", "lachs"];

    private static TraitMatch Match(string line) => Matcher.Match(line, line);

    /// <summary>An optional food may hold everything that the same food behind a plain "mit" holds.</summary>
    [Theory]
    [InlineData("reis")]
    [InlineData("suppe ohne fleisch")]
    [InlineData("müsli ohne nüsse")]
    [InlineData("brot ohne milch")]
    [InlineData("nudeln ohne ei")]
    [InlineData("brot ohne gluten")]
    [InlineData("suppe ohne fisch")]
    public void EveryFoodOfTheKnowledgeBase_KeepsItsTraits(string inFront)
    {
        var lost = Matcher.Entries.Select(e => e.Key).Distinct()
            .Select(key => (Key: key, With: Match($"{inFront} mit {key}"), Optional: Match($"{inFront} mit oder ohne {key}")))
            .Where(x => (x.With.Contains & ~(x.Optional.Contains | x.Optional.MayContain)) != FoodTraits.None)
            .Select(x => $"{x.Key}: {x.With.Contains & ~(x.Optional.Contains | x.Optional.MayContain)}");

        Assert.Empty(lost);
    }

    [Theory]
    [InlineData("Reis mit oder ohne Rindfleisch", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Chili mit oder ohne Hackfleisch vom Rind", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Gemüsesuppe mit oder ohne Lamm", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Müsli ohne Nüsse mit oder ohne Mandeln", FoodTraits.TreeNuts | FoodTraits.Almond)]
    [InlineData("Brot ohne Milch mit oder ohne Käse", FoodTraits.Milk)]
    [InlineData("Brot ohne Ei mit oder ohne Mayonnaise", FoodTraits.Egg)]
    [InlineData("Suppe ohne Fleisch mit oder ohne Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Suppe ohne Fleisch mit oder ohne Wurst", FoodTraits.Meat | FoodTraits.Pork | FoodTraits.MammalMeat)]
    [InlineData("Suppe ohne Fisch mit oder ohne Lachs", FoodTraits.Fish)]
    [InlineData("Suppe mit oder ohne Speck und veganen Käse", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Suppe mit oder ohne Markknochen", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Suppe mit oder ohne Knochen", FoodTraits.Meat)]
    public void OptionalFood_DependsOnTheProduct(string line, FoodTraits open)
    {
        var match = Match(line);

        Assert.Equal(FoodTraits.None, match.Contains & open);
        Assert.Equal(open, match.MayContain & open);
    }

    [Theory]
    [InlineData("Müsli ohne Nüsse mit oder ohne Mandeln", TreeNutKinds.All & ~FoodTraits.Almond)]
    [InlineData("Müsli ohne Nüsse mit oder ohne Schokolade", FoodTraits.TreeNuts | TreeNutKinds.All)]
    [InlineData("Reis ohne Milch mit oder ohne Schokolade", FoodTraits.Milk)]
    [InlineData("Chili mit oder ohne Hackfleisch vom Rind", FoodTraits.Pork)]
    public void WhatIsLeftOutOrNamed_StillSettlesTheRest(string line, FoodTraits gone)
    {
        var match = Match(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }

    /// <summary>Next to a cut, bones only say how it is sold.</summary>
    [Theory]
    [InlineData("Hähnchenbrust mit oder ohne Knochen", "Hähnchenbrust")]
    [InlineData("Putenkeule mit oder ohne Haut und Knochen", "Putenkeule")]
    [InlineData("Kabeljau mit oder ohne Knochen", "Kabeljau")]
    public void Bones_AreNoMeatOfTheirOwn(string line, string cut)
    {
        var (match, plain) = (Match(line), Match(cut));

        Assert.Equal((plain.Contains, plain.MayContain), (match.Contains, match.MayContain));
    }

    [Theory]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, vegan", FoodTraits.Milk)]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan (vegan)", FoodTraits.Milk)]
    [InlineData("suppe mit oder ohne speck", "Suppe mit oder ohne Speck (glutenfrei und vegan)", FoodTraits.Meat | FoodTraits.Pork)]
    public void QualifierBehind_HoldsForTheOptionalFood(string name, string line, FoodTraits gone)
    {
        var match = Matcher.Match(name, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }

    [Theory]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, mit veganem Schinken")]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, vegane Wurst")]
    [InlineData("suppe mit oder ohne parmesan oder tofu", "Suppe mit oder ohne Parmesan oder Tofu, vegan")]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, mit oder ohne Tofu, vegan")]
    public void QualifierOfAnotherFood_LeavesTheOptionalFoodOpen(string name, string line)
    {
        var match = Matcher.Match(name, line);

        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.Milk));
    }

    /// <summary>What a plant substitute behind the optional food may be made of counts as anywhere else.</summary>
    [Fact]
    public void PlantSubstituteBehind_LeavesItsPlantOpen()
    {
        const FoodTraits open = FoodTraits.Soy | FoodTraits.Cashew;

        Assert.Equal(open, Match("Suppe mit oder ohne Lachs, mit veganem Käse").MayContain & open);
        Assert.False(Match("Suppe mit oder ohne Lachs, mit veganem Käse").Contains.HasFlag(FoodTraits.Milk));
    }

    [Fact]
    public void LactoseFreeBehind_HoldsForTheOptionalFood()
    {
        Assert.Equal(LactoseLoad.None, Matcher.Match("suppe mit oder ohne sahne", "Suppe mit oder ohne Sahne, laktosefrei").Lactose);
        Assert.Equal(LactoseLoad.High, Matcher.Match("suppe mit oder ohne sahne", "Suppe mit oder ohne Sahne, laktosefreie Wurst").Lactose);
    }

    /// <summary>The ingest cuts the purpose off the name, so the adding word is the last thing it says.</summary>
    [Theory]
    [InlineData("butter ohne salz plus extra", "Butter ohne Salz plus extra zum Einfetten", "butter ohne salz")]
    [InlineData("butter ohne salz plus etwas", "Butter ohne Salz plus etwas für die Form", "butter ohne salz")]
    [InlineData("butter ohne salz plus 1 el", "Butter ohne Salz plus 1 EL für die Form", "butter ohne salz")]
    [InlineData("butter ohne salz plus 20 g", "Butter ohne Salz plus 20 g zum Einfetten", "butter ohne salz")]
    [InlineData("mehl ohne weizen plus etwas mehr", "Mehl ohne Weizen plus etwas mehr zum Bestäuben", "mehl ohne weizen")]
    [InlineData("zwiebeln ohne schale auf dem brett gehackt", "Zwiebeln ohne Schale auf dem Brett gehackt", "zwiebeln ohne schale")]
    public void MoreOfTheSameFood_ChangesNothing(string name, string line, string plain)
    {
        var (match, expected) = (Matcher.Match(name, line), Match(plain));

        Assert.Equal((expected.Contains, expected.MayContain), (match.Contains, match.MayContain));
        Assert.Equal(Knowledge.LookupProfile(plain, plain), Knowledge.LookupProfile(name, line));
        Assert.Equal(Knowledge.GapOf(plain, plain), Knowledge.GapOf(name, line));
    }

    [Theory]
    [InlineData("Butter ohne Salz plus 1 Ei", FoodTraits.Egg)]
    [InlineData("Butter ohne Salz plus 2 EL Mehl", FoodTraits.Gluten)]
    [InlineData("Butter ohne Salz plus etwas Mehl für die Form", FoodTraits.Gluten)]
    public void AmountOfAnotherFood_AddsIt(string line, FoodTraits added) =>
        Assert.True(Match(line).Contains.HasFlag(added));

    /// <summary>The shape behind an "in" is no second food.</summary>
    [Theory]
    [InlineData("reis in scheiben ohne schale mit reis", "reis")]
    [InlineData("tomaten in stücken ohne haut mit reis", "tomaten")]
    [InlineData("tomaten in feinen würfeln ohne haut mit reis", "tomaten")]
    public void Shape_LeavesTheRatingOfTheFood(string name, string food)
    {
        Assert.Equal(Knowledge.LookupProfile(food)!.Histamine.Class, Knowledge.LookupProfile(name)!.Histamine.Class);
        Assert.False(Knowledge.GapOf(name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    /// <summary>A second "ohne" at the end of the line leaves what stands in front of it as it is.</summary>
    [Theory]
    [InlineData("Quiche mit oder ohne Speck mit veganer Sahne ohne Zucker", FoodTraits.Soy | FoodTraits.TreeNuts | FoodTraits.Cashew)]
    [InlineData("Suppe mit oder ohne Speck mit veganem Käse ohne Zucker", FoodTraits.Soy | FoodTraits.TreeNuts | FoodTraits.Gluten)]
    [InlineData("Brot mit oder ohne Speck, mit veganem Käse (ohne Zucker)", FoodTraits.Soy | FoodTraits.TreeNuts)]
    [InlineData("Hackfleisch mit oder ohne Zwiebeln mit Hühnerbrühe ohne Zusatzstoffe", FoodTraits.Pork | FoodTraits.MammalMeat)]
    [InlineData("Schnitzel mit oder ohne Salz mit Hühnerbrühe ohne Zucker", FoodTraits.Pork | FoodTraits.MammalMeat)]
    [InlineData("Schnitzel mit oder ohne Zwiebeln plus Hähnchenbrust, ohne Zucker", FoodTraits.Pork | FoodTraits.MammalMeat)]
    public void LaterOhne_LeavesTheRestOpen(string line, FoodTraits open)
    {
        var match = Match(line);

        Assert.Equal(open, match.MayContain & open);
    }

    [Fact]
    public void LaterOhne_KeepsTheVeganCheeseFreeOfMilk() =>
        Assert.False(Match("Suppe mit oder ohne Speck mit veganem Käse ohne Zucker").Contains.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData(" ohne Zucker")]
    [InlineData(", ohne Zucker")]
    [InlineData(" (ohne Zucker)")]
    public void LaterOhne_ChangesNoTrait(string ending)
    {
        string[] fronts = ["Suppe", "Schnitzel", "Hackfleisch", "Quiche", "Brot", "vegane Suppe", "Suppe ohne Fleisch"];
        string[] optional = ["Speck", "Salz", "Käse", "Mandeln", "Rindfleisch"];
        string[] added = ["mit veganem Käse", "mit veganer Sahne", "mit Hühnerbrühe", "plus Hähnchenbrust", "mit Wurst", "mit glutenfreien Nudeln",
            "mit Tofu und Käse", "und mit veganem Käse", ", mit veganer Wurst", "auf Dinkelbrot"];
        var changed = fronts
            .SelectMany(front => optional.SelectMany(food => added.Select(more => $"{front} mit oder ohne {food} {more}")))
            .Where(line =>
            {
                var (plain, longer) = (Match(line), Match(line + ending));
                return (plain.Contains, plain.MayContain, plain.Lactose) != (longer.Contains, longer.MayContain, longer.Lactose);
            })
            .ToList();

        Assert.Empty(changed);
    }

    /// <summary>The tomatoes stay in the dish, whichever fat is taken and whatever the sauce is swapped for.</summary>
    [Theory]
    [InlineData("reis mit oder ohne butter oder margarine", "Reis mit oder ohne Butter oder Margarine, mit Tomaten")]
    [InlineData("butter oder margarine ohne salz", "Butter oder Margarine ohne Salz, mit Tomaten")]
    [InlineData("sojasauce ohne zucker", "Sojasauce ohne Zucker, mit Tomaten")]
    public void Swap_KeepsTheHistamineOfAFoodOutsideTheName(string name, string line)
    {
        var swaps = Knowledge.FindAll(name, line, CookingContext.Any);
        var ofTomatoes = Knowledge.FindAll("tomaten", "Tomaten", CookingContext.Any).Select(s => s.ToDisplay).ToHashSet();

        Assert.NotEmpty(swaps);
        Assert.DoesNotContain(swaps, s => s.Fixes?.Histamine is true && !ofTomatoes.Contains(s.ToDisplay));
    }

    [Fact]
    public void Swap_StillSettlesTheHistamineNextToAWellToleratedFood()
    {
        var swaps = Knowledge.FindAll("tomaten oder gurken ohne haut", "Tomaten oder Gurken ohne Haut, mit Reis", CookingContext.Any);

        Assert.Contains(swaps, s => s.Fixes?.Histamine is true);
    }

    /// <summary>Behind the name a food keeps its capitals, which change nothing.</summary>
    [Theory]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Tomaten aus der Dose")]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Tomaten im Glas")]
    [InlineData("reis ohne salz", "REIS OHNE SALZ, MIT TOMATEN AUS DER DOSE")]
    [InlineData("reis mit oder ohne butter", "Reis mit oder ohne Butter, mit Tomaten vom Vortag")]
    [InlineData("reis mit oder ohne butter", "Reis mit oder ohne Butter, mit Tomaten Natur")]
    public void CapitalsBehindTheName_ChangeNothing(string name, string line)
    {
        var small = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToLower(line);

        Assert.Equal(Knowledge.LookupProfile(name, small)!.Histamine, Knowledge.LookupProfile(name, line)!.Histamine);
        Assert.Equal(Knowledge.GapOf(name, small), Knowledge.GapOf(name, line));
        Assert.Equal(Knowledge.LookupProfile("tomate")!.Histamine.Class, Knowledge.LookupProfile(name, line)!.Histamine.Class);
    }

    /// <summary>How the food in front is cut, kept or where it is from is no second food.</summary>
    [Theory]
    [InlineData("tomaten im stück ohne haut mit reis", "tomaten")]
    [InlineData("tomaten am stück ohne haut mit reis", "tomaten")]
    [InlineData("tomaten aus norwegen ohne haut mit reis", "tomaten")]
    [InlineData("tomaten aus der region ohne haut mit reis", "tomaten")]
    [InlineData("tomaten aus biologischem anbau mit oder ohne haut", "tomaten")]
    [InlineData("tomaten auf zimmertemperatur mit oder ohne salz", "tomaten")]
    [InlineData("tomaten auf eis ohne haut mit reis", "tomaten")]
    [InlineData("reis auf vorrat ohne salz mit reis", "reis")]
    public void OriginOrKeeping_LeavesTheRatingOfTheFood(string name, string food) =>
        Shape_LeavesTheRatingOfTheFood(name, food);

    /// <summary>Curing and ageing change a food, so the line is never milder than the food as named and never silent about it.</summary>
    [Theory]
    [InlineData("lachs aus dem rauch mit oder ohne salz", "lachs aus dem rauch")]
    [InlineData("lachs aus dem rauch mit oder ohne salz mit reis", "lachs aus dem rauch")]
    [InlineData("lachs aus dem rauch mit reis mit oder ohne butter", "lachs aus dem rauch")]
    [InlineData("forelle aus dem rauch mit oder ohne salz mit reis", "forelle aus dem rauch")]
    [InlineData("nudeln mit oder ohne ei mit lachs aus dem rauch", "lachs aus dem rauch")]
    [InlineData("nudeln mit oder ohne ei mit forelle aus dem rauch", "forelle aus dem rauch")]
    [InlineData("nudeln ohne ei", "lachs aus dem rauch", "Nudeln ohne Ei, mit Lachs aus dem Rauch")]
    [InlineData("reis mit oder ohne salz mit lachs aus der räucherkammer", "lachs aus der räucherkammer")]
    [InlineData("rindfleisch aus dem reifeschrank mit oder ohne salz", "rindfleisch aus dem reifeschrank")]
    [InlineData("rindfleisch aus dem reifeschrank ohne knochen mit butter", "rindfleisch aus dem reifeschrank")]
    [InlineData("schweinefleisch aus dem rauch mit oder ohne schwarte", "schweinefleisch aus dem rauch")]
    [InlineData("weißkohl aus dem fass mit oder ohne kümmel", "weißkohl aus dem fass")]
    [InlineData("gurken aus dem fass mit oder ohne dill", "gurken aus dem fass")]
    [InlineData("gurken aus dem essigsud mit oder ohne dill", "gurken aus dem essigsud")]
    [InlineData("gurken aus der marinade mit oder ohne dill", "gurken aus der marinade")]
    public void CuringBehindAus_IsNoOrigin(string name, string food, string? line = null)
    {
        var profile = Knowledge.LookupProfile(name, line ?? name)?.Histamine.Class ?? ToleranceClass.WellTolerated;
        var alone = Knowledge.LookupProfile(food, food)?.Histamine.Class ?? ToleranceClass.WellTolerated;

        Assert.True(profile <= alone, $"{profile} is milder than {alone}");
        Assert.True(profile == ToleranceClass.Avoid || Knowledge.GapOf(name, line ?? name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    /// <summary>A country takes no word behind it along, whatever letters it ends in.</summary>
    [Theory]
    [InlineData("quiche aus # mit reis mit oder ohne salz")]
    [InlineData("quiche aus # mit reis ohne salz mit butter")]
    [InlineData("tomaten aus # aus der dose mit oder ohne salz")]
    [InlineData("tomaten aus # aus der dose ohne haut mit reis")]
    [InlineData("reis ohne salz mit tomaten aus # aus der dose")]
    [InlineData("lachs aus # aus dem rauch mit oder ohne salz")]
    public void Country_ReadsLikeNone(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var plain = line.Replace("aus # ", string.Empty, StringComparison.Ordinal);
        Assert.All(["italien", "spanien", "norwegen", "deutschland", "der schweiz", "eigenem anbau", "süditalien"], origin =>
        {
            var name = line.Replace("#", origin, StringComparison.Ordinal);
            Assert.Equal(Knowledge.LookupProfile(plain, plain)?.Histamine.Class, Knowledge.LookupProfile(name, name)?.Histamine.Class);
            Assert.Equal(Knowledge.GapOf(plain, plain), Knowledge.GapOf(name, name));
        });
    }

    /// <summary>A qualifier in front of a "mit oder ohne" is about the food in front, not about what comes with it.</summary>
    [Theory]
    [InlineData("vegane Suppe mit oder ohne Speck mit Käse", FoodTraits.Milk)]
    [InlineData("vegane Suppe mit oder ohne Speck, mit Käse", FoodTraits.Milk)]
    [InlineData("vegane Suppe ohne Ei mit oder ohne Speck mit Käse", FoodTraits.Milk)]
    [InlineData("veganer Burger mit oder ohne Zwiebeln plus Schinken", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("glutenfreies Brot mit oder ohne Butter mit Spaghetti", FoodTraits.Gluten | FoodTraits.Wheat)]
    public void QualifierInFront_LeavesWhatComesBehind(string line, FoodTraits kept) =>
        Assert.Equal(kept, Match(line).Contains & kept);

    /// <summary>The cheese may be the vegan one all the same.</summary>
    [Fact]
    public void VeganInFront_LeavesThePlantOfWhatComesBehindOpen()
    {
        const FoodTraits plants = FoodTraits.Soy | FoodTraits.Cashew;
        Assert.Equal(plants, Match("vegane Suppe mit oder ohne Speck mit Käse").MayContain & plants);
    }

    [Fact]
    public void LactoseFreeInFront_LeavesTheCreamBehind()
    {
        Assert.Equal(LactoseLoad.High, Match("laktosefreie Suppe mit oder ohne Speck mit Sahne").Lactose);
        Assert.Equal(LactoseLoad.None, Match("laktosefreie Sahne mit oder ohne Speck mit Reis").Lactose);
    }

    /// <summary>A known food behind an "aus" is in the dish.</summary>
    [Fact]
    public void FoodBehindAus_StillCounts() =>
        Assert.Equal(Knowledge.LookupProfile("tomaten")!.Histamine.Class, Knowledge.LookupProfile("reis aus tomaten ohne salz mit reis")!.Histamine.Class);

    /// <summary>Fish behind or in front of the "ohne" keeps its "buy fresh" mark next to a food of the same class without one.</summary>
    [Fact]
    public void BuyFreshMark_StaysInTheWellToleratedClass()
    {
        string[] fresh = [.. FishAndMeat
            .Where(f => Knowledge.LookupProfile(f)?.Histamine is { Class: ToleranceClass.WellTolerated, FreshnessDependent: true })];

        Assert.True(fresh.Length > 0 || !TestSighi.HasFullList);
        Assert.All(fresh, food =>
        {
            Assert.True(Knowledge.LookupProfile($"{food} ohne salz mit reis")!.Histamine.FreshnessDependent);
            Assert.True(Knowledge.LookupProfile($"reis ohne salz mit {food}")!.Histamine.FreshnessDependent);
        });
    }
}
