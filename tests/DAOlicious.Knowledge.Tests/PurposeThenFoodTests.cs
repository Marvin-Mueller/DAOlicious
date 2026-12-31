using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"Pouletbrust zum Anbraten mit Speck": what stands behind a purpose is in the line, the purpose itself is not.</summary>
public sealed class PurposeThenFoodTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Pouletbrust zum Anbraten mit Speck", FoodTraits.Pork)]
    [InlineData("Reis zum Servieren mit Sojasauce", FoodTraits.Soy | FoodTraits.Gluten)]
    [InlineData("Öl zum Braten mit Butter", FoodTraits.Milk)]
    [InlineData("Butter zum Einfetten und Paniermehl", FoodTraits.Gluten)]
    [InlineData("Öl zum Braten oder Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten + Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten und Backen mit Butter", FoodTraits.Milk)]
    [InlineData("Brot ohne Ei zum Servieren und Butter", FoodTraits.Milk)]
    [InlineData("Reis zur Suppe mit Sellerie", FoodTraits.Celery)]
    [InlineData("Brot zum Servieren ohne Nüsse mit Butter", FoodTraits.Milk)]
    [InlineData("Brot zum Servieren ohne Nüsse und 20 g Butter", FoodTraits.Milk)]
    [InlineData("Brot zum Servieren ohne Nüsse samt Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten ersatzweise Butter", FoodTraits.Milk)]
    [InlineData("Reis zum Fleisch und Speck", FoodTraits.Pork)]
    [InlineData("Zitrone zum Beträufeln von Avocado und 100 g Lachs", FoodTraits.Fish)]
    [InlineData("Mehl zum Bestäuben der Form und Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten in der Pfanne und Speck", FoodTraits.Pork)]
    [InlineData("Margarine zum Backen statt 100 g Butter und 100 g Mehl", FoodTraits.Gluten)]
    [InlineData("Tofu zum Braten statt Fleisch mit Speck", FoodTraits.Pork)]
    [InlineData("Fleisch zum Marinieren in Sojasauce und 2 EL Honig", FoodTraits.Soy | FoodTraits.Gluten)]
    [InlineData("Reis zum Kochen in 1 l Milch und 50 g Zucker", FoodTraits.Milk)]
    [InlineData("Sauce zum Dippen aus Joghurt und 1 EL Senf", FoodTraits.Milk | FoodTraits.Mustard)]
    [InlineData("Kartoffeln zum Braten Butter und 100 g Speck", FoodTraits.Milk | FoodTraits.Pork)]
    [InlineData("Öl zum Braten z.B. Erdnussöl und 20 g Butter", FoodTraits.Peanut | FoodTraits.Milk)]
    [InlineData("Gemüse zum Grillen wie Sellerie und 100 g Lachs", FoodTraits.Celery | FoodTraits.Fish)]
    [InlineData("Öl zum Braten/Backen und Butter", FoodTraits.Milk)]
    [InlineData("Reis zum Servieren und die Sojasauce", FoodTraits.Soy)]
    [InlineData("Öl zum Bestreichen der Brötchen + Butter", FoodTraits.Milk)]
    [InlineData("Butter zum Einfetten einer Form und Mehl", FoodTraits.Gluten)]
    [InlineData("Reis zum Servieren die Erdnusssauce und 100 g Speck", FoodTraits.Peanut | FoodTraits.Pork)]
    [InlineData("Pasta zum Servieren die Rahmsauce und 100 g Speck", FoodTraits.Milk | FoodTraits.Pork)]
    [InlineData("Lachs zum Einwickeln den Blätterteig und 1 EL Senf", FoodTraits.Gluten | FoodTraits.Mustard)]
    [InlineData("Lachs zum Einwickeln und den Blätterteig", FoodTraits.Gluten)]
    [InlineData("Fleisch zum Marinieren 2 Stunden in Sojasauce und 1 EL Honig", FoodTraits.Soy)]
    [InlineData("Reis zum Fleisch + Crevetten", FoodTraits.Crustaceans)]
    [InlineData("Öl zum Braten im Ofen und 100 g Speck", FoodTraits.Pork)]
    [InlineData("Öl zum Braten und weich gekochte Eier", FoodTraits.Egg)]
    [InlineData("Öl zum Braten und Scheiben Speck", FoodTraits.Pork)]
    [InlineData("Öl zum Braten und zum Servieren Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten und für den Teig 100 g Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten und als Beilage Brot", FoodTraits.Gluten)]
    [InlineData("Öl zum Braten für ca. 6 Portionen und Butter", FoodTraits.Milk)]
    [InlineData("Reis, zum Servieren Butter", FoodTraits.Milk)]
    [InlineData("Reis zum Servieren: Butter", FoodTraits.Milk)]
    [InlineData("Reis, zum Garnieren gehackte Erdnüsse", FoodTraits.Peanut)]
    [InlineData("Öl, zum Schluss 20 g Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten z.B. Erdnussöl", FoodTraits.Peanut)]
    public void FoodBehindAPurpose_IsInTheLine(string line, FoodTraits expected)
    {
        Assert.Equal(expected, Matcher.Match(line, line).Contains & expected);
        Assert.Equal(expected, Matcher.Match(string.Empty, line).Contains & expected);
    }

    /// <summary>
    /// These foods count only by their whole name, so the name is given as the parser writes it (the same lines
    /// are in <c>test_purposes.py</c>).
    /// </summary>
    [Theory]
    [InlineData("Teig zum Ausrollen mit Butter", "teig und butter", FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None)]
    [InlineData("Wild zum Schmoren mit Rotwein", "wild und rotwein", FoodTraits.Meat, FoodTraits.None)]
    [InlineData("Schnecken zum Überbacken mit Käse", "schnecken und käse", FoodTraits.Molluscs, FoodTraits.None)]
    [InlineData("Filet zum Braten samt Butter", "filet und butter", FoodTraits.None, FoodTraits.Fish | FoodTraits.Pork)]
    [InlineData("Gemüse zum Dippen mit Hummus", "gemüse und hummus", FoodTraits.None, FoodTraits.Celery)]
    [InlineData("Teig zum Backen mit 40 % Butter", "teig und butter", FoodTraits.Gluten, FoodTraits.None)]
    [InlineData("Teig zum Backen für 4 Personen und Butter", "teig und butter", FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None)]
    [InlineData("Teig zum Backen als Beilage und Butter", "teig und butter", FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None)]
    [InlineData("Wild zum Schmoren je Person und Butter", "wild und butter", FoodTraits.Meat, FoodTraits.None)]
    [InlineData("Schnecken zum Überbacken glutenfrei mit Käse", "schnecken und käse", FoodTraits.Molluscs, FoodTraits.None)]
    [InlineData("Wild zum Schmoren gehackt und Butter", "wild und gehackt und butter", FoodTraits.Meat, FoodTraits.None)]
    [InlineData("Teig zum Backen gefüllt mit Käse", "teig und käse", FoodTraits.Gluten, FoodTraits.None)]
    [InlineData("Teig zum Backen mit und ohne Hefe", "teig", FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None)]
    [InlineData("Teig zum Braten und ohne Butter", "teig", FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None)]
    [InlineData("Wild zum Servieren mit oder ohne Butter", "wild", FoodTraits.Meat, FoodTraits.None)]
    [InlineData("Wild zum Braten mit und/oder ohne Haut", "wild", FoodTraits.Meat, FoodTraits.None)]
    [InlineData("Schnecken zum Servieren mit und ohne Nüsse", "schnecken", FoodTraits.Molluscs, FoodTraits.None)]
    [InlineData("Lachs zum Servieren mit und/oder ohne Nüsse", "lachs", FoodTraits.Fish, FoodTraits.None)]
    [InlineData("Lachs zum Servieren mit und ohne Nüsse und 20 g Butter", "lachs und butter", FoodTraits.Fish | FoodTraits.Milk, FoodTraits.None)]
    public void TheFoodInFront_KeepsItsOwnTraits(string line, string name, FoodTraits contained, FoodTraits possible)
    {
        var match = Matcher.Match(name, line);

        Assert.Equal(contained, match.Contains & contained);
        Assert.Equal(possible, match.MayContain & possible);
    }

    [Theory]
    [InlineData("Öl zum Kochen und Braten")]
    [InlineData("Öl zum Braten oder Backen")]
    [InlineData("Öl zum Braten und zum Backen")]
    [InlineData("Öl zum Fleisch")]
    public void ThePurposeItself_IsNoFood(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("Brot zum Servieren ohne Nüsse und Soja", "brot", FoodTraits.Soy)]
    [InlineData("Öl zum Braten ohne Butter und Milch", "öl", FoodTraits.Milk)]
    [InlineData("Brot zum Toasten ohne Milch und Ei", "brot", FoodTraits.Egg)]
    [InlineData("Margarine zum Backen statt Butter oder Sahne", "margarine", FoodTraits.Milk)]
    [InlineData("Gemüse zum Grillen z.B. Zucchini und Sellerie", "gemüse", FoodTraits.Celery)]
    [InlineData("Gemüse zum Grillen zum Beispiel Zucchini und Sellerie", "gemüse", FoodTraits.Celery)]
    [InlineData("Gemüse zum Grillen wie Zucchini und Sellerie", "gemüse", FoodTraits.Celery)]
    [InlineData("Sauce zum Fleisch oder Fisch", "sauce", FoodTraits.Fish)]
    [InlineData("Zitrone zum Beträufeln von Avocado und Lachs", "zitrone", FoodTraits.Fish)]
    [InlineData("Margarine zum Backen statt 100 g Butter oder 50 g Sahne", "margarine", FoodTraits.Milk)]
    [InlineData("Margarine zum Backen statt Butter oder 50 g Sahne", "margarine", FoodTraits.Milk)]
    [InlineData("Haferdrink zum Backen statt 200 ml Milch oder 100 g Joghurt", "haferdrink", FoodTraits.Milk)]
    [InlineData("Tofu zum Braten statt 200 g Speck oder 200 g Schinken", "tofu", FoodTraits.Pork)]
    [InlineData("Tofu zum Braten anstelle von Fleisch mit Knochen", "tofu", FoodTraits.Meat)]
    [InlineData("Sojasahne zum Kochen statt Rahm mit 35 % Fett oder Milch", "sojasahne", FoodTraits.Milk)]
    [InlineData("Margarine zum Backen statt Butter mit 80 % Fett oder Sahne", "margarine", FoodTraits.Milk)]
    [InlineData("Margarine zum Backen statt Butter mit dem Mixer und Sahne", "margarine", FoodTraits.Milk)]
    [InlineData("Zitrone zum Beträufeln der Avocado und Lachs", "zitrone", FoodTraits.Fish)]
    [InlineData("Eigelb zum Bestreichen der Brötchen und Croissants", "eigelb", FoodTraits.Gluten)]
    [InlineData("Eigelb zum Bestreichen der Teigtaschen und Sesam", "eigelb", FoodTraits.Sesame)]
    [InlineData("Öl zum Anbraten der Zwiebeln und Speck", "öl", FoodTraits.Pork)]
    [InlineData("Sauce zum Poulet oder Fisch", "sauce", FoodTraits.Fish)]
    [InlineData("Sauce zum Spargel und Lachs", "sauce", FoodTraits.Fish)]
    [InlineData("Dip zum Brot und Käse", "dip", FoodTraits.Milk)]
    [InlineData("Preiselbeeren zum Wild oder Camembert", "preiselbeeren", FoodTraits.Milk)]
    [InlineData("Sauce zur Pasta oder Lasagne", "sauce", FoodTraits.Gluten)]
    [InlineData("Margarine zum Backen statt 1,5 dl Milch", "margarine", FoodTraits.Milk)]
    [InlineData("Sauce zum Hähnchen oder Fisch", "sauce", FoodTraits.Fish)]
    [InlineData("Sauce zum gegrillten Fleisch und Fisch", "sauce", FoodTraits.Fish)]
    [InlineData("Öl zum Anbraten für Fleisch und Fisch", "öl", FoodTraits.Fish)]
    [InlineData("Eigelb zum Bestreichen eines Zopfs und Croissants", "eigelb", FoodTraits.Gluten)]
    [InlineData("Fischfilet zum Braten mit Knochen und Haut", "fischfilet", FoodTraits.Meat)]
    [InlineData("Tofu zum Braten mit Fleischgeschmack", "tofu", FoodTraits.Meat)]
    [InlineData("Öl zum Braten mit Buttergeschmack", "öl", FoodTraits.Milk)]
    [InlineData("Mehl zum Backen mit hohem Eiweissgehalt", "mehl", FoodTraits.Egg)]
    [InlineData("Mehl zum Backen mit 12 % Eiweiss", "mehl", FoodTraits.Egg)]
    [InlineData("Teig zum Braten und ohne Butter", "teig", FoodTraits.Milk)]
    [InlineData("Lachs zum Servieren mit oder auch ohne Sesam", "lachs", FoodTraits.Sesame)]
    public void WhatIsLeftOutReplacedOrServed_IsNotContained(string line, string name, FoodTraits absent)
    {
        Assert.Equal(FoodTraits.None, Matcher.Match(name, line).Contains & absent);
    }

    [Theory]
    [InlineData("Öl zum Braten und/oder Butter", "öl oder butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten und / oder Butter", "öl oder butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten und/oder Backen und Speck", "öl und speck", FoodTraits.Pork)]
    [InlineData("Öl zum Braten und Scheiben vom Speck", "öl und scheiben vom speck", FoodTraits.Pork)]
    [InlineData("Öl zum Braten und Scheiben von 2 cm Dicke und 20 g Speck", "öl und speck", FoodTraits.Pork)]
    [InlineData("Lachs zum Braten in Streifen von 2 cm und Speck", "lachs und speck", FoodTraits.Pork)]
    [InlineData("Lachs zum Braten in Streifen vom Speck und 1 EL Senf", "lachs und speck und senf", FoodTraits.Pork)]
    [InlineData("Öl zum Braten und in Scheiben vom Speck", "öl und in scheiben vom speck", FoodTraits.Pork)]
    [InlineData("Öl zum Braten und Scheiben von 100 g Speck", "öl und scheiben von 100 g speck", FoodTraits.Pork)]
    [InlineData("Butter zum Einfetten und Backen und Scheiben von Lachs", "butter und scheiben von lachs", FoodTraits.Fish)]
    public void AndOrAndAShape_JoinAFood(string line, string name, FoodTraits added)
    {
        var match = Matcher.Match(name, line);

        Assert.Equal(added, (match.Contains | match.MayContain) & added);
    }

    /// <summary>The same words are in <c>test_purposes.py</c>.</summary>
    [Theory]
    [InlineData("von Hand")]
    [InlineData("mit der Hand")]
    [InlineData("mit der Gabel")]
    [InlineData("von beiden Seiten")]
    [InlineData("von oben")]
    [InlineData("vom Vortag")]
    [InlineData("von gestern")]
    [InlineData("vom Metzger")]
    [InlineData("des Tages")]
    [InlineData("etwa eine Stunde")]
    [InlineData("für später")]
    [InlineData("für die Gäste")]
    [InlineData("für den nächsten Tag")]
    [InlineData("von Formen")]
    [InlineData("für das Backpapier")]
    [InlineData("der Teigränder")]
    [InlineData("ohne Haut")]
    [InlineData("mit oder ohne Haut")]
    [InlineData("ohne Rühren")]
    public void AFoodBehindABareUnd_StaysWhenAnotherOneFollows(string words)
    {
        var match = Matcher.Match("lachs und butter und senf", $"Lachs zum Braten {words} und Butter und 20 g Senf");

        const FoodTraits all = FoodTraits.Fish | FoodTraits.Milk | FoodTraits.Mustard;
        Assert.Equal(all, match.Contains & all);
    }

    [Theory]
    [InlineData("200 g Lachs zum Braten bzw. Butter oder Margarine", "lachs oder butter oder margarine", FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Lachs zum Backen beziehungsweise Butter oder Reis", "lachs oder butter oder reis", FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Teig zum Braten der Reihe nach mit Butter", "teig und butter", FoodTraits.Gluten | FoodTraits.Milk)]
    [InlineData("Teig zum Braten der Reihe nach und Butter", "teig und butter", FoodTraits.Gluten | FoodTraits.Milk)]
    [InlineData("Lachs zum Braten ohne Fett und mit Butter", "lachs und butter", FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Lachs zum Braten ohne Fett oder mit Butter", "lachs und butter", FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Öl zum Braten und Würfel von 1 cm und Butter", "öl und butter", FoodTraits.Milk)]
    [InlineData("Zitrone zum Beträufeln von Avocado und Lachs und 100 g Reis", "zitrone und lachs und reis", FoodTraits.Fish)]
    public void WordsThatJoinAFood_AreReadOnce(string line, string name, FoodTraits named)
    {
        var match = Matcher.Match(name, line);

        Assert.Equal(named, (match.Contains | match.MayContain) & named);
    }

    [Theory]
    [InlineData("kräftig ")]
    [InlineData("abgetropft glutenfrei ")]
    [InlineData("und/oder halbiert ")]
    public void ManyStates_AreReadQuickly(string words)
    {
        var line = "Öl zum Braten und Backen " + string.Concat(Enumerable.Repeat(words, 2_000)) + "Speck";
        var watch = System.Diagnostics.Stopwatch.StartNew();

        _ = Matcher.Match("öl und speck", line);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{words}: {watch.Elapsed}");
    }

    [Theory]
    [InlineData("Butter, zum Teil ", "geviertelt fein und ")]
    [InlineData("Sauce zum ", "geschmierten ")]
    [InlineData("Nudeln, zur Not ohne ", "salz und ")]
    public void ALongAside_IsReadQuickly(string start, string words)
    {
        var line = start + string.Concat(Enumerable.Repeat(words, 1_000)) + "Speck";
        var watch = System.Diagnostics.Stopwatch.StartNew();

        _ = Matcher.Match("butter", line);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{words}: {watch.Elapsed}");
    }

    [Theory]
    [InlineData("Gemüse zum Beispiel Lauch und Sellerie", FoodTraits.Celery)]
    [InlineData("Öl, zum Beispiel Erdnussöl", FoodTraits.Peanut)]
    [InlineData("Öl (wie zum Beispiel Erdnussöl)", FoodTraits.Peanut)]
    [InlineData("Öl zum Bsp. Erdnussöl", FoodTraits.Peanut)]
    [InlineData("Milch, zum Beispiel Sojamilch", FoodTraits.Milk | FoodTraits.Soy)]
    [InlineData("Öl, zur Not Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten (zur Not Butter)", FoodTraits.Milk)]
    [InlineData("vegane Butter, zur Not Butter", FoodTraits.Milk)]
    [InlineData("Mehl, zum Teil Roggenmehl", FoodTraits.Rye | FoodTraits.Wheat)]
    [InlineData("Mehl, zum grössten Teil Roggenmehl", FoodTraits.Rye | FoodTraits.Wheat)]
    [InlineData("Öl, zur Hälfte Butter", FoodTraits.Milk)]
    public void AnExampleOrOtherPick_IsInTheLine(string line, FoodTraits expected)
    {
        Assert.Equal(expected, Matcher.Match(line, line).Contains & expected);
        Assert.Equal(expected, Matcher.Match(string.Empty, line).Contains & expected);
    }

    [Theory]
    [InlineData("Butter, zum Beispiel vegane", FoodTraits.Milk)]
    [InlineData("Butter, zur Not vegane", FoodTraits.Milk)]
    [InlineData("Butter (z. B. ohne Salz, vegan)", FoodTraits.Milk)]
    [InlineData("Nudeln, zum Beispiel ohne Ei und Salz, glutenfrei", FoodTraits.Gluten)]
    [InlineData("Mehl, zum Teil glutenfrei", FoodTraits.Gluten)]
    [InlineData("Mehl, zur Hälfte glutenfreies", FoodTraits.Gluten)]
    [InlineData("Butter zum Braten vegane Margarine", FoodTraits.Milk)]
    [InlineData("Butter zum Braten: vegane Margarine", FoodTraits.Milk)]
    [InlineData("Käse zum Überbacken vegane Alternative", FoodTraits.Milk)]
    [InlineData("Butter zum Braten: vegan", FoodTraits.Milk)]
    [InlineData("Mehl zum Bestäuben glutenfreies Mehl", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Mehl zum Backen: glutenfrei", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Brot zum Servieren glutenfreies", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Wein zum Ablöschen alkoholfreier Wein", FoodTraits.Alcohol)]
    [InlineData("Wein zum Ablöschen: alkoholfreier Wein", FoodTraits.Alcohol)]
    public void AFreeWordOfTheOtherPick_DoesNotFreeTheFood(string line, FoodTraits kept)
    {
        Assert.Equal(kept, Matcher.Match(line, line).Contains & kept);
    }

    /// <summary>The lactose list reads the same text: a "laktosefrei" of the second food leaves the first its lactose.</summary>
    [Theory]
    [InlineData("Milch zum Servieren laktosefreie Milch")]
    [InlineData("Butter zum Braten: laktosefreie Butter")]
    public void ALactoseFreeSecondFood_KeepsTheLactoseOfTheFirst(string line) =>
        Assert.NotEqual(LactoseLoad.None, Matcher.Match(line, line).Lactose);

    [Theory]
    [InlineData("Öl zum Braten: keine Butter", FoodTraits.Milk)]
    [InlineData("Tofu zum Braten wie Fisch", FoodTraits.Fish)]
    [InlineData("Tofu zum Grillen nicht Fleisch", FoodTraits.Meat)]
    [InlineData("Tofu zum Braten Typ Speck", FoodTraits.Pork)]
    public void ANegationOrComparisonBehindAPurpose_IsNoFood(string line, FoodTraits absent)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & absent);
    }

    [Theory]
    [InlineData("Brot ohne Hefe zum Beispiel Roggenbrot", FoodTraits.Rye)]
    [InlineData("Brot ohne Weizen zum Teil Roggen", FoodTraits.Rye)]
    [InlineData("Müsli ohne Zucker z. B. Nussmüsli", FoodTraits.TreeNuts)]
    [InlineData("Müsli ohne Zucker zum Beispiel Nussmüsli", FoodTraits.TreeNuts)]
    [InlineData("Nudeln, zur Not ohne Ei", FoodTraits.Egg)]
    [InlineData("Nudeln, zum Teil ohne Ei", FoodTraits.Egg)]
    [InlineData("Nudeln, z. B. ohne Ei", FoodTraits.Egg)]
    [InlineData("Brot (zum Teil ohne Milch)", FoodTraits.Milk)]
    [InlineData("Nudeln, zur Not ohne Ei mit Butter", FoodTraits.Egg | FoodTraits.Milk)]
    public void AnOhneNextToAnExampleOrOtherPick_StaysWithItsOwnFood(string line, FoodTraits kept)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(kept, (match.Contains | match.MayContain) & kept);
    }

    public static TheoryData<string, string> AddingBehindALeftOutFood()
    {
        string[] words =
        [
            "mit", "dazu", "und dazu", "dazu:", "auf", "nebst", "inkl.", "inkl", "inklusive", "samt", "mitsamt",
            "einschliesslich", "einschließlich", "zuzüglich", "zzgl.", "plus", "in", "aus",
            "im", "und in", "&", "+", ";", "20 g",
        ];
        var lines = new TheoryData<string, string>();
        foreach (var word in words)
        {
            lines.Add("z. B.", word);
            lines.Add("zum Beispiel", word);
            lines.Add("zur Not", word);
        }

        return lines;
    }

    [Theory]
    [MemberData(nameof(AddingBehindALeftOutFood))]
    public void AFoodAddedBehindAnExampleWithout_StaysInTheLine(string pick, string word)
    {
        foreach (var line in new[] { $"Nudeln, {pick} ohne Salz {word} Butter", $"Nudeln ({pick} ohne Salz {word} Butter)" })
        {
            Assert.Equal(FoodTraits.Milk, Matcher.Match(line, line).Contains & FoodTraits.Milk);
        }

        // Its free-from word leaves the food in front alone, and an "ohne" in front does not reach it.
        var free = $"Lachs, {pick} ohne Haut {word} veganer Sauce";
        Assert.Equal(FoodTraits.Fish, Matcher.Match(free, free).Contains & FoodTraits.Fish);
        var behindWithout = $"Brot ohne Hefe, {pick} ohne Salz {word} Butter";
        Assert.Equal(FoodTraits.Milk, Matcher.Match(behindWithout, behindWithout).Contains & FoodTraits.Milk);
        var nuts = $"Brot ohne Hefe, {pick} ohne Salz {word} Mandeln, Pfeffer";
        Assert.Equal(FoodTraits.Almond, Matcher.Match(nuts, nuts).Contains & FoodTraits.Almond);
    }

    [Theory]
    [InlineData("Vegane Butter, z. B. ohne Palmöl, laktosefreie Milch", FoodTraits.Milk)]
    [InlineData("Vegane Wurst, z. B. ohne Soja, laktosefreier Käse", FoodTraits.Milk)]
    [InlineData("Glutenfreie Nudeln, z. B. ohne Ei, vegane Sojasauce", FoodTraits.Gluten)]
    [InlineData("Vegane Nudeln, zum Beispiel ohne Ei, glutenfreies Rührei", FoodTraits.Egg)]
    [InlineData("Vegane Wurst, z. B. ohne Soja, glutenfreie Würstchen", FoodTraits.Meat)]
    [InlineData("Alkoholfreies Bier, z. B. ohne Zucker, veganer Wein", FoodTraits.Alcohol)]
    [InlineData("Glutenfreies Mehl zur Hälfte Weizenmehl und 20 g Zucker", FoodTraits.Gluten)]
    [InlineData("Glutenfreies Mehl zur Hälfte Weizenmehl + Zucker", FoodTraits.Gluten)]
    [InlineData("Vegane Sauce zum Teil Rahm und 20 g Mehl", FoodTraits.Milk)]
    [InlineData("Veganer Quark (zur Not mit Rührei), Pfeffer", FoodTraits.Egg)]
    [InlineData("Glutenfreier Käse, zum Bsp. in Scheiben oder Sojasauce", FoodTraits.Gluten)]
    [InlineData("Nudeln ohne Nüsse, zur Not ohne Ei etwas Butter plus Pfeffer", FoodTraits.Milk)]
    [InlineData("Nudeln, z. B. ohne Salz, glutenfrei und Butter", FoodTraits.Gluten)]
    [InlineData("Nudeln, z. B. ohne Salz, glutenfrei mit Butter", FoodTraits.Gluten)]
    [InlineData("Nudeln, z. B. ohne Salz, glutenfrei dazu Butter", FoodTraits.Gluten)]
    [InlineData("Sojasauce, z. B. ohne Salz, glutenfrei und Butter", FoodTraits.Gluten)]
    [InlineData("Brot, z. B. ohne Salz, glutenfreies mit Butter", FoodTraits.Gluten)]
    [InlineData("Vegane Nudeln, z. B. ohne Ei, glutenfrei und Butter", FoodTraits.Gluten)]
    [InlineData("Bier, z. B. ohne Salz, alkoholfrei und Butter", FoodTraits.Alcohol)]
    [InlineData("Bier, z. B. ohne Salz, alkoholfrei mit Butter", FoodTraits.Alcohol)]
    [InlineData("Nudeln, z. B. ohne Salz, glutenfrei & Butter", FoodTraits.Gluten)]
    [InlineData("Nudeln, z. B. ohne Salz, glutenfrei zum Fisch", FoodTraits.Gluten)]
    [InlineData("Nudeln, z. B. ohne Salz, glutenfrei gekocht", FoodTraits.Gluten)]
    [InlineData("Bier, zum Beispiel ohne Zucker, alkoholfrei gekühlt", FoodTraits.Alcohol)]
    [InlineData("Vegane Wurst, z. B. ohne Soja, laktosefrei frisch geriebener Käse", FoodTraits.Milk)]
    [InlineData("Vegane Nudeln, z. B. ohne Ei, vegetarisch oder Butter", FoodTraits.Milk)]
    [InlineData("Vegane Wurst, z. B. ohne Salz, glutenfreies oder Butter", FoodTraits.Milk)]
    [InlineData("Vegane Nudeln, z. B. ohne Ei, milchfrei auf Butter", FoodTraits.Milk)]
    public void AFreeWordOfTheFirstFood_DoesNotFreeTheOther(string line, FoodTraits kept) =>
        Assert.Equal(kept, Matcher.Match(line, line).Contains & kept);

    [Theory]
    [InlineData("Butter, zur Hälfte für den Fisch", FoodTraits.Fish)]
    [InlineData("Öl, zum Teil für die Crevetten", FoodTraits.Crustaceans)]
    [InlineData("Mehl, zum Teil für die Arbeitsfläche, glutenfrei", FoodTraits.Gluten)]
    [InlineData("Butter, zur Hälfte geschmolzen, vegan", FoodTraits.Milk)]
    [InlineData("Butter (zum Teil fein gerieben und geschmolzen), vegan", FoodTraits.Milk)]
    [InlineData("Butter zum Braten: für den Fisch", FoodTraits.Fish)]
    [InlineData("Öl zum Frittieren: für Crevetten", FoodTraits.Crustaceans)]
    [InlineData("Dill zum geräucherten Saibling", FoodTraits.Fish)]
    [InlineData("Dill zum frischen Lachs", FoodTraits.Fish)]
    [InlineData("Sauce zum gegrillten Tofu", FoodTraits.Soy)]
    public void AUseOrAStateBehindAPartOrAPurpose_IsNoFood(string line, FoodTraits absent) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(line, line).Contains & absent);

    [Theory]
    [InlineData("Zucker, zum Teil Honig", FoodTraits.Honey)]
    [InlineData("Reis, zur Not Gerstenbrot", FoodTraits.Gluten)]
    [InlineData("reis, zur not gerstenbrot", FoodTraits.Gluten)]
    [InlineData("Öl, zum Teil Geflügelwurst", FoodTraits.Meat)]
    [InlineData("reis, zum teil gelbwurst, gehackt", FoodTraits.Meat)]
    [InlineData("Öl, zur Hälfte Gewürzjoghurt", FoodTraits.Milk)]
    [InlineData("Öl, zum Teil geschmolzene Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Schwenken Butter", FoodTraits.Milk)]
    public void AFoodThatLooksLikeAState_IsStillThePick(string line, FoodTraits expected) =>
        Assert.Equal(expected, Matcher.Match(line, line).Contains & expected);

    /// <summary>The dot of "Pers." ends the words of the purpose, but not the line: this must neither throw nor lose the butter.</summary>
    [Theory]
    [InlineData("Öl zum Braten und für 4 Pers. geeignet", FoodTraits.None)]
    [InlineData("Öl zum Braten und für 4 Pers.", FoodTraits.None)]
    [InlineData("Öl zum Braten und für 4 Pers. und Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten und für 4 Pers. (Butter)", FoodTraits.Milk)]
    public void AnAbbreviationInAPurpose_IsRead(string line, FoodTraits expected) =>
        Assert.Equal(expected, Matcher.Match(line, line).Contains);
}
