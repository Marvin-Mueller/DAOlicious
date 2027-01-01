using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gluten-free swaps for yeast buns, nut corners, pastry sticks, muffins and crescents (sources.md, PSW), and the
/// wheat starch that bread and biscuits called gluten-free may hold.
/// </summary>
public class PastrySwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Zimtschnecken", "Glutenfreie Zimtschnecken")]
    [InlineData("Nussschnecken", "Glutenfreie Nussschnecken")]
    [InlineData("Käse-Schnecken", "Glutenfreies Schneckengebäck")]
    [InlineData("Nussecken", "Glutenfreie Gebäckecken")]
    [InlineData("Kokosecken", "Glutenfreie Kokosecken")]
    [InlineData("Käsestangen", "Glutenfreie Gebäckstangen")]
    [InlineData("Blätterteigstangen", "Glutenfreie Blätterteigstangen")]
    [InlineData("Pizzastangen", "Glutenfreie Pizzastangen")]
    [InlineData("Schokomuffins", "Glutenfreie Muffins")]
    [InlineData("Rehrückenkuchen", "Glutenfreier Rehrückenkuchen")]
    [InlineData("Zopf", "Glutenfreier Zopf")]
    [InlineData("Biskuitboden", "Biskuit aus glutenfreier Mehlmischung")]
    [InlineData("Nusshörnchen", "Glutenfreie Gebäckhörnchen")]
    [InlineData("Schoko-Hörnchen", "Glutenfreie Gebäckhörnchen")]
    public void Pastry_GetsTheGlutenFreeOne(string ingredient, string expected)
    {
        Assert.Equal(expected, SwapFor(ingredient, FoodTraits.Gluten)?.ToDisplay);
        Assert.Equal(expected + " ohne Weizenstärke", SwapFor(ingredient, FoodTraits.Wheat)?.ToDisplay);
    }

    /// <summary>The swap changes the dough. The filling, the chocolate and the onion stay.</summary>
    [Theory]
    [InlineData("Nussecken", FoodTraits.TreeNuts)]
    [InlineData("Käsestangen", FoodTraits.Milk)]
    [InlineData("Speckstangen", FoodTraits.Pork)]
    [InlineData("Rehrückenkuchen", FoodTraits.Nickel)]
    [InlineData("Rehrückenkuchen", FoodTraits.Egg)]
    [InlineData("Zwiebelschnecken", FoodTraits.Fructans)]
    [InlineData("Pistazienecken", FoodTraits.Fructans)]
    public void Filling_StaysAProblem(string ingredient, FoodTraits filling)
    {
        Assert.NotNull(SwapFor(ingredient, FoodTraits.Gluten));
        Assert.Null(SwapFor(ingredient, FoodTraits.Gluten | filling));
    }

    /// <summary>It may be a snail, pasta, an ice cream cone or only the purpose of the line.</summary>
    [Theory]
    [InlineData("Blubberschnecken")]
    [InlineData("Hörnchen")]
    [InlineData("Vollkornhörnchen")]
    [InlineData("Eishörnchen")]
    [InlineData("Hefeteig für Zimtschnecken")]
    [InlineData("Teig für Muffins")]
    [InlineData("Butter für die Muffins")]
    public void NoCertainPastry_GetsNoPastrySwap(string ingredient)
    {
        var line = new RecipeIngredient($"100 g {ingredient}", ingredient, null, StructuralRole.Supporting);
        var flags = new RecipeScorer(Kb, Kb).CollectFlags([line]);

        Assert.DoesNotContain(flags.SelectMany(f => f.Candidates), s => s.ToDisplay.StartsWith("Glutenfreie", StringComparison.Ordinal)
            && !s.ToDisplay.Contains("teig", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The ingest names the crescents of a recipe as pasta or as a pastry; the written line stays as it is.</summary>
    [Fact]
    public void SettledCrescents_GetTheSwapOfTheirKind()
    {
        Assert.Equal("Glutenfreie Nudeln", SwapFor("hörnchennudeln", FoodTraits.Gluten, "300 g Hörnchen")?.ToDisplay);
        Assert.Equal("Glutenfreie Gebäckhörnchen", SwapFor("frühstückshörnchen", FoodTraits.Gluten, "4 Hörnchen")?.ToDisplay);
        Assert.False(Kb.LookupProfile("hörnchennudeln", "300 g Hörnchen")!.MayContain.HasFlag(FoodTraits.TreeNuts));
    }

    /// <summary>Steps, homemade links and the reason find the line by the name the recipe uses.</summary>
    [Fact]
    public void SettledCrescents_KeepTheNameOfTheRecipe()
    {
        var line = new RecipeIngredient("300 g Hörnchen", "hörnchen", null, StructuralRole.Supporting) { RatedAs = "hörnchennudeln" };

        var flag = Assert.Single(new RecipeScorer(Kb, Kb).CollectFlags([line]));

        Assert.Equal(("hörnchen", "Hörnchen"), (flag.CanonicalName, flag.DisplayName));
        Assert.Contains(flag.Candidates, s => s.ToDisplay == "Glutenfreie Nudeln");
    }

    [Theory]
    [InlineData("glutenfreie Muffins")]
    [InlineData("glutenfreie Guetzli")]
    [InlineData("glutenfreie Vollkornkekse")]
    [InlineData("Kekse (glutenfrei)")]
    [InlineData("glutenfreies Baguette")]
    [InlineData("glutenfreie Cracker")]
    [InlineData("glutenfreie Waffeln")]
    [InlineData("glutenfreier Blätterteig")]
    [InlineData("glutenfreies Stangenbrot")]
    [InlineData("glutenfreie Cantuccini")]
    [InlineData("glutenfreie Pfannkuchen")]
    [InlineData("glutenfreie Crêpes")]
    public void GlutenFreeBakeryProduct_MayHoldWheatStarch(string ingredient)
    {
        var line = Kb.LookupProfile(ingredient, ingredient)!;

        Assert.True(line.MayContain.HasFlag(FoodTraits.Wheat));
        Assert.False((line.Contains | line.MayContain).HasFlag(FoodTraits.Gluten));
    }

    /// <summary>
    /// Every wheat food either warns about wheat starch when it is called gluten-free or is listed here as no bakery
    /// product, so that a new bread or biscuit cannot be missed.
    /// </summary>
    [Fact]
    public void EveryWheatFood_WarnsAboutStarchOrIsNoBakeryProduct()
    {
        using var stream = typeof(TraitMatcher).Assembly.GetManifestResourceStream("DAOlicious.Knowledge.data.traits.json")!;
        using var json = JsonDocument.Parse(stream, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var silent = json.RootElement.GetProperty("entries").EnumerateArray()
            .Where(e => e.TryGetProperty("contains", out var c) && c.EnumerateArray().Any(t => t.GetString() == "Wheat")
                && (!e.TryGetProperty("grain", out var g) || g.GetString() == "Dough"))
            .Select(e => e.GetProperty("key").GetString()!)
            .Where(key => Kb.LookupProfile($"glutenfreie {key}", $"glutenfreie {key}") is not { } line
                || !(line.Contains | line.MayContain).HasFlag(FoodTraits.Wheat))
            .Distinct(StringComparer.Ordinal)
            .Except(NoBakeryProducts, StringComparer.Ordinal);

        var missed = string.Join(", ", silent);
        Assert.True(missed.Length == 0, missed);
    }

    /// <summary>Grain, pasta, sauces and other dishes, and endings that are a pastry only behind their filling ("Nussecke").</summary>
    private static readonly string[] NoBakeryProducts =
    [
        "seitan", "bulgur", "bulghur", "boulghour", "boulgour", "couscous", "griess", "ebly", "freekeh", "frikeh", "weizenprotein",
        "ecke", "eckchen", "ecklein", "eckli", "stange", "staengel", "staengchen", "staenglein", "teig", "boden", "schnecke", "schnecken",
        "teigwaren", "eierteigwaren", "nudel", "muschelnudel", "pasta", "spaghetti", "spaghettini", "linguine", "penne", "rigatoni",
        "fusilli", "farfalle", "makkaroni", "hoernli", "bucatini", "maccheroni", "orecchiette", "conchiglie", "orzo", "kritharaki",
        "fregola", "fregula", "fideli", "magronen", "spirelli", "tortiglioni", "reginette", "cavatelli",
        "paccheri", "risoni", "mueschel", "somen", "aelplermagronen", "aelpler magronen", "tagliatelle", "pappardelle", "fettuccine",
        "lasagne", "lasagneblatt", "lasagneblaetter", "lasagneplatte", "lasagnenudel", "lasagneteig",
        "lasagne blatt", "lasagne blaetter", "lasagne platte", "lasagne platten", "platten lasagne", "blaetter lasagne", "lasagne nudeln", "lasagne teig",
        "schwarze nudeln", "schwarze bandnudeln", "schwarze pasta", "schwarze spaghetti", "schwarze linguine", "schwarze tagliatelle",
        "cannelloni", "pizokel", "capuns", "udon", "ramen", "mie", "sobanudel", "soba nudel", "buchweizen nudel", "pizzoccheri",
        "krokette", "frikadelle", "smarties", "mehlschwitze", "roux", "bechamel", "dinkelmilch", "suppenwuerze", "maggi",
        "unagisauce", "unagi sauce", "unagisosse", "unagi sosse", "unagi tare", "aalsauce", "aal sauce", "aalsosse", "aal sosse", "eel sauce",
        "sojasauce", "sojasosse", "shoyu", "ponzu", "teriyaki",
        "chinkiang", "chinkiang essig", "chinkiang reisessig", "chinkiangessig", "essig chinkiang", "reisessig chinkiang",
        "zhenjiang", "zhenjiang essig", "zhenjiang reisessig", "zhenjiangessig",
        "baoning", "baoning essig", "baoning reisessig", "baoningessig",
    ];

    [Theory]
    [InlineData("glutenfreie Nudeln")]
    [InlineData("glutenfreie Haferflocken")]
    [InlineData("glutenfreies Maismehl")]
    [InlineData("glutenfreie Muffins ohne Weizenstärke")]
    public void OtherGlutenFreeFood_HoldsNoWheat(string ingredient)
    {
        var line = Kb.LookupProfile(ingredient, ingredient);

        // A checked food without any trait has no profile in the demo list.
        Assert.False(line is not null && (line.Contains | line.MayContain).HasFlag(FoodTraits.Wheat));
    }

    private static Substitution? SwapFor(string ingredient, FoodTraits avoid, string? raw = null)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient(raw ?? $"4 {ingredient}", ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        return VerdictRule.ChooseSubstitution(new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single(), [settings]);
    }
}
