using System.Diagnostics;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Fondues without cheese and spice mixes named after a dish (backlog fondue-names).</summary>
public class FondueNameTests
{
    private const FoodTraits Cheese = FoodTraits.Milk | FoodTraits.AnimalRennet;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Fondue Chinoise")]
    [InlineData("fondue chinoise")]
    [InlineData("Fondue-Chinoise")]
    [InlineData("Fonduechinoise")]
    [InlineData("Fondue à la chinoise")]
    [InlineData("Chinesisches Fondue")]
    [InlineData("Fondue bourguignonne")]
    [InlineData("Fondue Bourgignonne")]
    [InlineData("Brühfondue")]
    [InlineData("Fleischfondue")]
    [InlineData("Fettfondue")]
    [InlineData("Rindfleischfondue")]
    [InlineData("Hähnchenfondue")]
    [InlineData("Fondue-Fleisch")]
    [InlineData("Raclettefleisch")]
    [InlineData("Fondue bourguignonne-Fleisch")]
    [InlineData("Fondue Chinoise mit Reis")]
    [InlineData("Fondue Chinoise - 500 g")]
    public void FondueOfMeat_HoldsMeatAndNoCheese(string name)
    {
        var match = Matcher.Match(name, "500 g " + name);

        Assert.True(match.Contains.HasFlag(FoodTraits.Meat));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & Cheese);
        Assert.NotEqual(LactoseLoad.Low, Kb.LookupProfile(name, name)?.Lactose.Load);
    }

    [Theory]
    [InlineData("Fondue")]
    [InlineData("Käsefondue")]
    [InlineData("Fondue moitié-moitié")]
    [InlineData("Fondue, Gewürze")]
    [InlineData("Raclette, Gewürz")]
    [InlineData("Raclette Gewürz")]
    [InlineData("Raclettegewürzbutter")]
    [InlineData("Raclettegewürz und Raclettekäse")]
    [InlineData("Fondue Chinoise und Käsefondue")]
    [InlineData("Käsefondue oder Fondue Chinoise")]
    [InlineData("Fondue-Fleisch, Käse")]
    [InlineData("Fondue-Chinoise-Sauce")]
    [InlineData("Fondue Chinoise Sauce")]
    [InlineData("Fondue Chinoise - Cocktailsauce")]
    [InlineData("Fleischfondue-Sauce")]
    [InlineData("Fonduesauce")]
    public void CheeseAndSauces_KeepTheirMilk(string name) =>
        Assert.True(Matcher.Match(name, "200 g " + name).Contains.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("Raclettegewürz")]
    [InlineData("Raclette-Gewürz")]
    [InlineData("Raclette-Gewürzmischung")]
    [InlineData("Fonduegewürz")]
    [InlineData("Käsefondue-Gewürz")]
    [InlineData("Fondue-Chinoise-Gewürz")]
    [InlineData("Bio-Raclettegewürz")]
    public void CheeseSpice_HoldsNoCheese(string name)
    {
        var match = Matcher.Match(name, "1 TL " + name);

        Assert.Equal(FoodTraits.None, match.Contains);
        Assert.Equal(FoodTraits.None, match.MayContain & Cheese);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Nightshades | FoodTraits.Celery | FoodTraits.Mustard | FoodTraits.Fructans));
        Assert.Equal(LactoseLoad.None, Kb.LookupProfile(name, name)?.Lactose.Load);
    }

    [Theory]
    [InlineData("Spekulatiusgewürz")]
    [InlineData("Spekulatius-Gewürz")]
    [InlineData("Spekulatiusgewürzmischung")]
    public void BiscuitSpice_IsRatedLikeGingerbreadSpice(string name)
    {
        var spice = Matcher.Match("Lebkuchengewürz", "1 TL Lebkuchengewürz");
        var match = Matcher.Match(name, "1 TL " + name);

        Assert.Equal((spice.Contains, spice.MayContain), (match.Contains, match.MayContain));
    }

    [Theory]
    [InlineData("Spekulatius")]
    [InlineData("Spekulatius, Gewürz")]
    [InlineData("Spekulatius-Gewürzkekse")]
    [InlineData("Spekulatiusgewürzkuchen")]
    public void Biscuits_KeepTheirWheat(string name) =>
        Assert.True(Matcher.Match(name, "200 g " + name).Contains.HasFlag(FoodTraits.Wheat));

    [Fact]
    public void Purpose_BringsNeitherCheeseNorOtherMeat()
    {
        var match = Matcher.Match("rindfleisch für fondue chinoise", "500 g Rindfleisch für Fondue Chinoise");

        Assert.Equal(FoodTraits.Meat | FoodTraits.MammalMeat, match.Contains);
        Assert.Equal(FoodTraits.None, match.MayContain & (Cheese | FoodTraits.Pork));
    }

    [Theory]
    [InlineData("Brühfondue", "Brühe")]
    [InlineData("Fonduebrühe", "Brühe")]
    [InlineData("Fondue Chinoise", "Fleisch")]
    [InlineData("Fleischfondue", "Fleisch")]
    public void Histamine_IsThatOfWhatIsInIt(string name, string food)
    {
        Assert.Equal(Kb.LookupProfile(food, food)?.Histamine.Class, Kb.LookupProfile(name, name)?.Histamine.Class);
        Assert.Equal(Kb.GapOf(food, food), Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("vegane Fondue Chinoise")]
    [InlineData("veganes Fleischfondue")]
    public void PlantFondue_HoldsNoMeat(string name) =>
        Assert.False(Matcher.Match(name, name).Contains.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("fondue ")]
    [InlineData("fondue chinoise-")]
    [InlineData("raclette- ")]
    [InlineData("rindfleisch")]
    [InlineData(" - ")]
    public void LongText_IsReadInTime(string part)
    {
        var text = "fondue chinoise" + string.Concat(Enumerable.Repeat(part, 400)) + "x";
        var watch = Stopwatch.StartNew();

        _ = Matcher.Match(text, text);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"{watch.Elapsed}");
    }
}
