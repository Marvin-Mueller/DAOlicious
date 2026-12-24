using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>A swap that changes only the dough or the coating keeps the food in its name (docs/features/substitutes.md, point 8).</summary>
public class SwapNameTests
{
    private const string Breaded = "Glutenfrei Paniertes";
    private const string Cake = "Glutenfreier Kuchen";
    private const string WithoutStarch = " ohne Weizenstärke";

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    /// <summary>For a shown name that says how the food is coated; one that has lost it stands for "&lt;food&gt;, paniert".</summary>
    private static SwapName? Named(string swap, string shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        return Kb.NameWithFood(swap, shown, shown.Contains("paniert", StringComparison.OrdinalIgnoreCase) ? shown : shown + ", paniert");
    }

    [Theory]
    [InlineData("Panierte Schnitzel", "Glutenfrei panierte Schnitzel", "Schnitzel")]
    [InlineData("Paniertes Fischfilet", "Glutenfrei paniertes Fischfilet", "Fischfilet")]
    [InlineData("Panierter Sellerie", "Glutenfrei panierter Sellerie", "Sellerie")]
    [InlineData("Paniertes Cordon bleu", "Glutenfrei paniertes Cordon bleu", "Cordon bleu")]
    [InlineData("Panierte Auberginen- und Zucchinischeiben", "Glutenfrei panierte Auberginen- und Zucchinischeiben", "Auberginen- und Zucchinischeiben")]
    [InlineData("Vegane panierte Schnitzel", "Vegane glutenfrei panierte Schnitzel", "Vegane Schnitzel")]
    [InlineData("Kartoffeln und panierte Schnitzel", "Kartoffeln und glutenfrei panierte Schnitzel", "Kartoffeln und Schnitzel")]
    [InlineData("Paniertes Schnitzel mit Pommes", "Glutenfrei paniertes Schnitzel mit Pommes", "Schnitzel mit Pommes")]
    [InlineData("Panierte Schnitzel mit Paniermehl aus Dinkel", "Glutenfrei panierte Schnitzel", "Schnitzel")]
    [InlineData("Schnitzel", "Schnitzel mit glutenfreier Panade", "Schnitzel")]
    [InlineData("Schnitzel paniert mit Panierung aus Mehl", "Schnitzel mit glutenfreier Panade", "Schnitzel")]
    [InlineData("Schnitzel mit Panierung aus Eiern", "Schnitzel mit glutenfreier Panade", "Schnitzel")]
    [InlineData("Fischfilet in knuspriger Panade", "Fischfilet mit glutenfreier Panade", "Fischfilet")]
    [InlineData("Panierte Schnitzel aus Sellerie", "Glutenfrei panierte Schnitzel aus Sellerie", "Schnitzel aus Sellerie")]
    [InlineData("Panierte Schnitzel vom Schwein", "Glutenfrei panierte Schnitzel vom Schwein", "Schnitzel vom Schwein")]
    [InlineData("Panierte Schnitzel vom Schwein mit Paniermehl", "Glutenfrei panierte Schnitzel vom Schwein", "Schnitzel vom Schwein")]
    [InlineData("Schnitzel vom Schwein, paniert", "Schnitzel vom Schwein mit glutenfreier Panade", "Schnitzel vom Schwein")]
    [InlineData("Panierte Schnitzel aus dem Ofen", "Glutenfrei panierte Schnitzel", "Schnitzel")]
    [InlineData("Panierte Schnitzel ohne Knochen", "Glutenfrei panierte Schnitzel", "Schnitzel")]
    [InlineData("Knusprig panierte Garnelen", "Knusprig glutenfrei panierte Garnelen", "Garnelen")]
    [InlineData("Garnelen, knusprig paniert", "Garnelen mit glutenfreier Panade", "Garnelen")]
    [InlineData("TK panierte Garnelen", "TK glutenfrei panierte Garnelen", "TK Garnelen")]
    [InlineData("Panierte Schnitzel von der Pute", "Glutenfrei panierte Schnitzel von der Pute", "Schnitzel von der Pute")]
    [InlineData("Panierte Schnitzel von der Theke", "Glutenfrei panierte Schnitzel", "Schnitzel")]
    [InlineData("Fischstäbchen mit Spinat", "Fischstäbchen mit glutenfreier Panade", "Fischstäbchen")]
    [InlineData("Huhn (frisch)", "Huhn mit glutenfreier Panade", "Huhn")]
    [InlineData("Panierte und frittierte Garnelen", "Glutenfrei panierte und frittierte Garnelen", "Garnelen")]
    [InlineData("Schnitzel à 150 g", "Schnitzel mit glutenfreier Panade", "Schnitzel")]
    public void BreadedFood_IsNamed(string line, string german, string food)
    {
        var name = Named(Breaded, line);

        Assert.Equal((german, food), (name?.German, name?.Food));
    }

    [Theory]
    [InlineData(Cake, "Apfelkuchen", "Glutenfreier Apfelkuchen")]
    [InlineData(Cake, "Kuchen mit Äpfeln", "Glutenfreier Kuchen mit Äpfeln")]
    [InlineData(Cake, "Apfelkuchen ohne Ei", "Glutenfreier Apfelkuchen")]
    [InlineData(Cake, "Kuchen mit Äpfeln und ohne Zucker", "Glutenfreier Kuchen mit Äpfeln")]
    [InlineData(Cake, "Kuchen mit Äpfeln (geschält)", "Glutenfreier Kuchen mit Äpfeln")]
    [InlineData("Glutenfreie Nuggets", "Nuggets aus Blumenkohl", "Glutenfreie Nuggets aus Blumenkohl")]
    [InlineData("Glutenfreie Nuggets", "Nuggets aus Hähnchen", "Glutenfreie Nuggets aus Hähnchen")]
    [InlineData(Cake, "Zitronenkuchen vom Vortag", "Glutenfreier Zitronenkuchen")]
    [InlineData(Cake, "Veganer Schokokuchen", "Glutenfreier veganer Schokokuchen")]
    [InlineData(Cake, "Zuckerfreier Apfelkuchen", "Glutenfreier zuckerfreier Apfelkuchen")]
    [InlineData(Cake, "Trockener Kuchen", "Glutenfreier trockener Kuchen")]
    [InlineData(Cake, "Apfelkuchen mit Mürbeteig", "Glutenfreier Apfelkuchen")]
    [InlineData("Glutenfreie Torte", "Schwarzwälder Kirschtorte", "Glutenfreie Schwarzwälder Kirschtorte")]
    [InlineData("Glutenfreie Torte", "Obsttorten", "Glutenfreie Obsttorten")]
    [InlineData("Glutenfreier Strudel", "Spinat-Strudel", "Glutenfreier Spinat-Strudel")]
    [InlineData("Glutenfreie Gipfel", "Nussgipfel", "Glutenfreie Nussgipfel")]
    [InlineData("Glutenfreie Wähe", "Käsewähen", "Glutenfreie Käsewähen")]
    [InlineData("Glutenfreie Cookies", "Schoko-Cookies", "Glutenfreie Schoko-Cookies")]
    [InlineData("Glutenfreie Nuggets", "Tofu-Nuggets", "Glutenfreie Tofu-Nuggets")]
    public void Bake_IsNamed_AndStandsWithItsKind(string swap, string line, string german)
    {
        var name = Named(swap, line);

        Assert.Equal((german, swap), (name?.German, name?.ShelvedAs));
    }

    [Theory]
    [InlineData(Breaded, "Panierte Schnitzel", "Glutenfrei panierte Schnitzel ohne Weizenstärke")]
    [InlineData(Breaded, "Schnitzel", "Schnitzel mit glutenfreier Panade ohne Weizenstärke")]
    [InlineData(Cake, "Apfelkuchen", "Glutenfreier Apfelkuchen ohne Weizenstärke")]
    [InlineData(Cake, "Kuchen mit Äpfeln", "Glutenfreier Kuchen ohne Weizenstärke, mit Äpfeln")]
    public void WheatStarch_StaysInTheName(string swap, string line, string german) =>
        Assert.Equal(german, Named(swap + WithoutStarch, line)?.German);

    /// <summary>A name that holds the grain would contradict "glutenfrei"; a bare or joined one adds nothing to buy.</summary>
    [Theory]
    [InlineData(Breaded, "Paniertes")]
    [InlineData(Breaded, "Pommes, Paniertes")]
    [InlineData(Breaded, "Paniertes und Salat")]
    [InlineData(Breaded, "Salat, was Paniertes")]
    [InlineData(Breaded, "Reis, 1 Pck. paniertes")]
    [InlineData(Breaded, "Salat mit panierten Hähnchenstreifen")]
    [InlineData(Breaded, "Reis mit panierten Schnitzeln")]
    [InlineData(Breaded, "Salat mit Schnitzel, paniert")]
    [InlineData(Breaded, "Salat mit Fischstäbchen")]
    [InlineData(Breaded, "Salat auf paniertem Fisch")]
    [InlineData(Breaded, "Salat an panierten Garnelen")]
    [InlineData(Breaded, "Salat zu panierten Schnitzeln")]
    [InlineData(Breaded, "Salat dazu panierte Garnelen")]
    [InlineData(Breaded, "Für die Gäste panierte Schnitzel")]
    [InlineData(Breaded, "Panierte Seitanschnitzel")]
    [InlineData(Breaded, "Mehlpanierte Schnitzel")]
    [InlineData(Breaded, "Schnitzel und Kartoffeln")]
    [InlineData(Cake, "Kuchen")]
    [InlineData(Cake, "Rest Kuchen")]
    [InlineData("Glutenfreie Torte", "Eine Torte")]
    [InlineData(Cake, "Für die Gäste Kuchen")]
    [InlineData(Cake, "Kuchen ohne Ei")]
    [InlineData(Cake, "Kuchen vom Blech")]
    [InlineData(Cake, "Dinkelkuchen")]
    [InlineData(Cake, "Biskuitkuchen")]
    [InlineData(Cake, "Kuchen aus Mürbeteig")]
    [InlineData(Cake, "Kuchen mit Dinkelmehl")]
    [InlineData(Cake, "Marmorkuchen oder Rührkuchen")]
    [InlineData(Cake, "Glutenfreier Apfelkuchen")]
    [InlineData("Glutenfreie Cookies", "Schokoladen-Cookie")]
    [InlineData("Glutenfreie Nuggets", "Seitan-Nuggets")]
    [InlineData("Glutenfreies Brot", "Walnussbrot")]
    [InlineData("Hafersahne", "Sahne")]
    public void PlainName_Stays(string swap, string line) =>
        Assert.Null(Named(swap, line));

    /// <summary>A person's own "not tolerated" words are looked for in the shown name, so it must not name what is missing.</summary>
    [Theory]
    [InlineData("Kuchen ohne Ei")]
    [InlineData("Apfelkuchen ohne Ei")]
    public void WhatTheFoodIsWithout_NeverRefusesTheSwap(string line)
    {
        var person = new IntoleranceSettings(false, false, false) { Avoid = FoodTraits.Gluten, NotTolerated = ["Ei"] };
        var flags = new RecipeScorer(Kb, Kb).CollectFlags(
            [new RecipeIngredient("1 " + line, line, null, StructuralRole.Defining)]);
        var named = flags.Select(f => f with
        {
            Alternatives = [.. f.Candidates.Select(s => s with { ToDisplay = Named(s.ToDisplay, line)?.German ?? s.ToDisplay })],
        }).ToList();

        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate(flags, person).Verdict);
        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate(named, person).Verdict);
    }
}
