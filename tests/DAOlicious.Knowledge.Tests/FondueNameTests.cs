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
    [InlineData("Fondue Chinoise ohne Sauce")]
    [InlineData("Zutaten für Fondue Chinoise")]
    [InlineData("1 kg für Fondue Chinoise")]
    [InlineData("Für Fondue Chinoise: 500 g")]
    [InlineData("Zutaten fürs Fleischfondue")]
    [InlineData("Zutaten für 4 Personen Fleischfondue")]
    [InlineData("Zutaten für unser Fleischfondue")]
    [InlineData("Zutaten für ein leckeres Fleischfondue")]
    [InlineData("Zutaten für ein leckeres Fondue Chinoise")]
    [InlineData("Alles fürs Fondue Chinoise")]
    [InlineData("200 g pro Person für Fleischfondue")]
    [InlineData("200 g dünn geschnitten für Fleischfondue")]
    [InlineData("Tiefgekühltes für Fleischfondue")]
    [InlineData("Mischung für Fleischfondue")]
    [InlineData("Teller für Fleischfondue")]
    [InlineData("200 g pro Person für Fondue Chinoise")]
    [InlineData("Geschnittenes für Fondue Chinoise")]
    [InlineData("Tiefgekühltes für Fondue Chinoise")]
    [InlineData("Frisch für Fondue Chinoise")]
    [InlineData("Tomaten und alles für Fleischfondue")]
    [InlineData("Brühe und Zutaten für Fleischfondue")]
    [InlineData("Tomaten + Zutaten für Fondue Chinoise")]
    [InlineData("Tomaten & Zutaten für Fondue Chinoise")]
    [InlineData("Tomaten, alles für Fleischfondue")]
    [InlineData("Tomaten samt Zutaten für Fleischfondue")]
    public void FondueOfMeat_HoldsMeatAndNoCheese(string name)
    {
        var match = Matcher.Match(name, "500 g " + name);

        Assert.True(match.Contains.HasFlag(FoodTraits.Meat));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & Cheese);
        Assert.NotEqual(LactoseLoad.Low, Kb.LookupProfile(name, name)?.Lactose.Load);
    }

    /// <summary>The dish word of the set, the breading and the bread may bring milk of their own.</summary>
    [Theory]
    [InlineData("Fondue-Set für Fleischfondue")]
    [InlineData("Fonduetopf für Fleischfondue")]
    [InlineData("Fondue-Platte für Fleischfondue")]
    [InlineData("Fondueplatte für Fondue Chinoise")]
    [InlineData("Fondue-Zutaten für Fleischfondue")]
    [InlineData("Raclette-Grill für Fleischfondue")]
    [InlineData("Käsefondue-Topf für Fleischfondue")]
    [InlineData("Paniertes für Fleischfondue")]
    [InlineData("200 g paniert für Fleischfondue")]
    [InlineData("Brot und Zutaten für Fleischfondue")]
    public void WhatStandsNextToTheMeat_DoesNotReplaceIt(string name) =>
        Assert.True(Matcher.Match(name, "1 " + name).Contains.HasFlag(FoodTraits.Meat));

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
    [InlineData("Sauce für Fondue Chinoise")]
    [InlineData("Saucen für Fondue bourguignonne")]
    [InlineData("Cocktailsauce für Fondue Chinoise")]
    [InlineData("Dip für Fleischfondue")]
    [InlineData("Fertigsaucen zu Fondue Chinoise")]
    [InlineData("Fondue Chinoise Saucenmischung")]
    [InlineData("Fondue Chinoise: Sauce")]
    [InlineData("Fondue Chinoise \"Sauce\"")]
    [InlineData("Fondue Chinoise Knoblauch Sauce")]
    [InlineData("Fondue Chinoise fertige Sauce")]
    [InlineData("Fondue Chinoise Cocktail Sauce")]
    [InlineData("Fondue Chinoise Saucenpulver")]
    [InlineData("Fleischfondue Knoblauch Dip")]
    [InlineData("Fondue Chinoise Gewürz Sauce")]
    [InlineData("Raclettegewürz Sauce")]
    [InlineData("Raclette-Gewürz-Sauce")]
    [InlineData("Fonduegewürz fertige Sauce")]
    [InlineData("Fonduefleisch Sauce")]
    [InlineData("Sauce für Fonduefleisch")]
    [InlineData("Sauce für Fondue-Fleisch")]
    [InlineData("Saucen zu Fonduefleisch")]
    [InlineData("Dip für Raclettefleisch")]
    [InlineData("Raclettefleisch Sauce")]
    [InlineData("Sauce für Fonduebrühe")]
    [InlineData("Raclettegewürz mit Sauce")]
    [InlineData("Raclettegewürz, Sauce")]
    [InlineData("Fonduegewürz mit Sauce")]
    [InlineData("Fonduegewürz, Dip")]
    [InlineData("Fondue Chinoise Creme")]
    [InlineData("Fondue Chinoise Crème")]
    [InlineData("Fondue Chinoise Knoblauchcreme")]
    [InlineData("Creme für Fondue Chinoise")]
    [InlineData("Sour Cream für Fondue Chinoise")]
    [InlineData("Fondue Chinoise Sourcream")]
    [InlineData("Knoblauch-Cream für Fleischfondue")]
    [InlineData("Cream Cheese für Fondue Chinoise")]
    [InlineData("Créme für Fondue Chinoise")]
    [InlineData("Fleischfondue Knoblauchcréme")]
    [InlineData("Knoblauch Crema für Fondue Chinoise")]
    [InlineData("Sößchen für Fondue Chinoise")]
    [InlineData("Sösschen für Fleischfondue")]
    [InlineData("Sössli für Fondue Chinoise")]
    [InlineData("Soosse für Fondue Chinoise")]
    [InlineData("Sösseli für Fondue Chinoise")]
    [InlineData("Säuceli für Fondue Chinoise")]
    [InlineData("Salsa für Fondue Chinoise")]
    [InlineData("Kräuterdipp für Fondue Chinoise")]
    [InlineData("Knoblauchdippli für Fleischfondue")]
    [InlineData("Cre\u0300me für Fondue Chinoise")]
    [InlineData("Knoblauchcre\u0301me für Fleischfondue")]
    [InlineData("Sose für Fondue Chinoise")]
    [InlineData("Knoblauchsose für Fleischfondue")]
    [InlineData("Sauze für Fondue Chinoise")]
    [InlineData("Sauzen für Fleischfondue")]
    [InlineData("Cremeli für Fondue Chinoise")]
    [InlineData("Crèmeli für Fleischfondue")]
    [InlineData("Cremli für Fondue Chinoise")]
    [InlineData("Cremchen für Fondue Chinoise")]
    [InlineData("Krem für Fondue Chinoise")]
    [InlineData("Raclettegewürz, Cre\u0300me")]
    [InlineData("Raclettegewürz für die Sauce, Dip")]
    [InlineData("Raclettegewürz und Raclette für die Sauce")]
    public void CheeseAndSauces_KeepTheirMilk(string name) =>
        Assert.True(Matcher.Match(name, "200 g " + name).Contains.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("Fondue Chinoise mit Sauce")]
    [InlineData("Fondue Chinoise mit Saucen")]
    [InlineData("Fondue Chinoise und Saucen")]
    [InlineData("Fondue Chinoise, Sauce")]
    [InlineData("Saucen und Fondue Chinoise")]
    [InlineData("Käse- und Fleischfondue")]
    [InlineData("Käse- oder Fleischfondue")]
    [InlineData("Käse-/Fleischfondue")]
    [InlineData("Käse- & Fleischfondue")]
    [InlineData("Käse-Fleischfondue")]
    [InlineData("Fonduefleisch mit Sauce")]
    [InlineData("Fondue Chinoise für 4 Personen mit Saucen")]
    [InlineData("Fondue Chinoise mit Sour Cream")]
    [InlineData("Fondue Chinoise, Sour Cream")]
    [InlineData("Fleischfondue mit Knoblauchcréme")]
    [InlineData("Fondue Chinoise mit Sösschen")]
    [InlineData("Fondue Chinoise mit Säuceli")]
    [InlineData("Fleischfondue mit Kräuterdipp")]
    [InlineData("Fondue Chinoise mit Cre\u0300me")]
    [InlineData("Fondue Chinoise mit Sauzen")]
    [InlineData("Fleischfondue mit Sose")]
    [InlineData("Fondue Chinoise mit Cremeli")]
    [InlineData("Fleischfondue, Krem")]
    public void MeatFondueNextToCheeseOrSauce_KeepsBoth(string name) =>
        Assert.True(Matcher.Match(name, "200 g " + name).Contains.HasFlag(FoodTraits.Milk | FoodTraits.Meat));

    [Theory]
    [InlineData("Käse- und Fleischfondue")]
    [InlineData("Käse- oder Fleischfondue")]
    [InlineData("Käse-Fleischfondue")]
    public void ShortenedPair_IsRatedLikeCheeseFondue(string name)
    {
        var cheese = Matcher.Match("Käsefondue", "200 g Käsefondue");
        var match = Matcher.Match(name, "200 g " + name);

        Assert.Equal(cheese.Contains, match.Contains & cheese.Contains);
        Assert.Equal(cheese.MayContain, (match.Contains | match.MayContain) & cheese.MayContain);
        Assert.Equal(Kb.LookupProfile("fondue", "fondue")?.Histamine.Class, Kb.LookupProfile(name, name)?.Histamine.Class);
    }

    [Theory]
    [InlineData("Raclettegewürz")]
    [InlineData("Raclette-Gewürz")]
    [InlineData("Raclette-Gewürzmischung")]
    [InlineData("Fonduegewürz")]
    [InlineData("Käsefondue-Gewürz")]
    [InlineData("Fondue-Chinoise-Gewürz")]
    [InlineData("Bio-Raclettegewürz")]
    [InlineData("Fondue Chinoise Gewürz")]
    [InlineData("Fleischfondue Gewürz")]
    [InlineData("Raclette-Gewürz-Mischung")]
    [InlineData("Fondue-Gewürz-Mischung")]
    [InlineData("Raclettegewürz für den Dip")]
    [InlineData("Raclettegewürz für die Sauce")]
    [InlineData("Raclettegewürz (für die helle Sauce)")]
    [InlineData("Für den Dip: 1 TL Raclettegewürz")]
    [InlineData("Fondue Chinoise Gewürz für die Saucen")]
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
    [InlineData("Spekulatius-Gewürz-Mischung")]
    [InlineData("Spekulatiusgewürzpulver")]
    [InlineData("Spekulatiusgewürz für die Creme")]
    [InlineData("Spekulatiusgewürz (für die Creme)")]
    [InlineData("Spekulatiusgewürz, für die Creme")]
    [InlineData("Für die Creme: 1 TL Spekulatiusgewürz")]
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
    [InlineData("Spekulatiusgewürz, Sauce")]
    [InlineData("Spekulatius-Gewürz mit Sauce")]
    public void Biscuits_KeepTheirWheat(string name) =>
        Assert.True(Matcher.Match(name, "200 g " + name).Contains.HasFlag(FoodTraits.Wheat));

    [Theory]
    [InlineData("Rindfleisch für Fondue Chinoise")]
    [InlineData("Rindfleisch fürs Fleischfondue")]
    [InlineData("Rindfleisch für ein leckeres Fleischfondue")]
    [InlineData("Rindfleisch für 4 Personen Fondue Chinoise")]
    [InlineData("Rindfleisch, dünn geschnitten, für Fondue Chinoise")]
    public void Purpose_BringsNeitherCheeseNorOtherMeat(string name)
    {
        var match = Matcher.Match(name, "500 g " + name);

        Assert.Equal(FoodTraits.Meat | FoodTraits.MammalMeat, match.Contains);
        Assert.Equal(FoodTraits.None, match.MayContain & (Cheese | FoodTraits.Pork));
    }

    [Theory]
    [InlineData("Fondue Chinoise Bouillon")]
    [InlineData("1 Würfel Fondue Chinoise Bouillon")]
    [InlineData("Fleischfondue Brühe")]
    [InlineData("Fondue Chinoise Bouillonwürfel")]
    public void BrothWrittenApart_IsRatedLikeBroth(string name)
    {
        var broth = Matcher.Match("Bouillon", "Bouillon");
        var match = Matcher.Match(name, name);

        Assert.Equal((broth.Contains, broth.MayContain), (match.Contains, match.MayContain));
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
    [InlineData(" für fondue chinoise")]
    [InlineData(" mit fondue chinoise sauce")]
    [InlineData("käse-")]
    [InlineData(" und zutaten für fleischfondue")]
    [InlineData(" raclettegewürz für die creme")]
    [InlineData(" für die creme")]
    [InlineData("sosse")]
    [InlineData(" - ")]
    public void LongText_IsReadInTime(string part)
    {
        var text = "fondue chinoise" + string.Concat(Enumerable.Repeat(part, 200)) + "x";
        var watch = Stopwatch.StartNew();

        _ = Matcher.Match(text, text);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{watch.Elapsed}");
    }
}
