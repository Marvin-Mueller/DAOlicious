using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Meat, poultry and sausages as they really appear in recipes get a vegetarian substitute.
/// <see cref="SubstitutionInvariantTests"/> only checks that a substitute does not bring back
/// what it fixes; these tests check that there is one at all.
/// </summary>
public class MeatSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly IntoleranceSettings Vegetarian = new IntoleranceSettings(false, false, true) with { Diet = Diet.Vegetarian };

    [Theory]
    [InlineData("Hähnchen", "Fester Tofu")]
    [InlineData("Hähnchenbrustfilet", "Fester Tofu")]
    [InlineData("Hähnchenbrust", "Fester Tofu")]
    [InlineData("Hähnchenfilet", "Fester Tofu")]
    [InlineData("Hühnerbrust", "Fester Tofu")]
    [InlineData("Hühnchen", "Fester Tofu")]
    [InlineData("Hähnchenkeulen", "Fester Tofu")]
    [InlineData("Hähnchenschenkel", "Fester Tofu")]
    [InlineData("Putenbrust", "Fester Tofu")]
    [InlineData("Putenschnitzel", "Paniertes Tofuschnitzel")]
    [InlineData("Rindfleisch", "Fester Tofu")]
    [InlineData("Rinderfiletstreifen", "Fester Tofu")]
    [InlineData("Rinderhack", "Sojahack (Sojagranulat)")]
    [InlineData("Rindergulasch", "Sojaschnetzel")]
    [InlineData("Würstchen", "Vegetarische Würstchen")]
    [InlineData("Wiener Würstchen", "Vegetarische Würstchen")]
    [InlineData("Bratwurst", "Vegetarische Würstchen")]
    [InlineData("Leberwurst", "Vegetarischer Brotaufstrich")]
    [InlineData("Teewurst", "Vegetarischer Brotaufstrich")]
    [InlineData("Rindsfilet", "Fester Tofu")]
    [InlineData("Kalbs-Filet", "Fester Tofu")]
    [InlineData("Schweinsfilet", "Fester Tofu")]
    [InlineData("Lammfleisch", "Fester Tofu")]
    [InlineData("Ente", "Fester Tofu")]
    [InlineData("Entenbrüste", "Fester Tofu")]
    [InlineData("Kalbsplätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Pouletplätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Kalbs-Plätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Schweins Plätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Wild-Plätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Wild Plätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Rehplätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Hirschplätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Lammplätzli", "Paniertes Tofuschnitzel")]
    [InlineData("Reh-Filet", "Fester Tofu")]
    [InlineData("Hirsch-Filet", "Fester Tofu")]
    [InlineData("Enten-Filet", "Fester Tofu")]
    [InlineData("Rinds-Ragout", "Sojaschnetzel")]
    [InlineData("Rinds Voressen", "Sojaschnetzel")]
    [InlineData("Kalbs-Voressen", "Sojaschnetzel")]
    [InlineData("Rehragout", "Sojaschnetzel")]
    [InlineData("Hirschragout", "Sojaschnetzel")]
    [InlineData("Lammgigot", "Fester Tofu")]
    [InlineData("Rindsvoressen", "Sojaschnetzel")]
    [InlineData("Schweinsragout", "Sojaschnetzel")]
    [InlineData("Schinken", "Räuchertofu")]
    [InlineData("Kochschinken", "Räuchertofu")]
    [InlineData("Trutenschinken", "Räuchertofu")]
    [InlineData("Fleischkäse", "Räuchertofu")]
    [InlineData("Chorizo", "Räuchertofu")]
    [InlineData("Salami", "Vegetarischer Aufschnitt")]
    [InlineData("Mortadella", "Vegetarischer Aufschnitt")]
    [InlineData("Cervelat", "Vegetarische Würstchen")]
    [InlineData("Cervelas", "Vegetarische Würstchen")]
    [InlineData("Salsiccia", "Vegetarische Würstchen")]
    [InlineData("Schmalz", "Kokosfett")]
    [InlineData("Schweineschmalz", "Kokosfett")]
    [InlineData("Gänsefett", "Kokosfett")]
    public void RealisticMeat_GetsVegetarianSubstitute(string ingredient, string expected)
    {
        var first = Enum.GetValues<CookingContext>()
            .SelectMany(c => Kb.FindAll(ingredient, ingredient, c))
            .FirstOrDefault(s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(FoodTraits.Meat) == true);

        Assert.NotNull(first);
        Assert.Equal(expected, first.ToDisplay);
    }

    [Theory]
    [InlineData("Rinderhack")]
    [InlineData("Hackfleisch")]
    [InlineData("Gehacktes")]
    public void Mince_OffersPoultryMince_ForMammalMeat(string ingredient)
    {
        var poultry = Kb.FindAll(ingredient, ingredient, CookingContext.Any)
            .FirstOrDefault(s => s.ToDisplay == "Geflügelhack (Pute oder Poulet)");

        Assert.NotNull(poultry);
        Assert.False(poultry.Fixes!.Traits.HasFlag(FoodTraits.Meat));
        Assert.True(poultry.Fixes.Traits.HasFlag(FoodTraits.MammalMeat));
    }

    [Theory]
    [InlineData("Hähnchenbrustfilet")]
    [InlineData("Hähnchenfilet")]
    [InlineData("Putenbrust")]
    [InlineData("Schweinefilet")]
    [InlineData("Würstchen")]
    public void MeatCuts_StillContainMeat(string ingredient) =>
        Assert.True(Kb.LookupProfile(ingredient, ingredient)!.Contains.HasFlag(FoodTraits.Meat));

    [Fact]
    public void FishFillet_GetsNoMeatSubstitute() =>
        Assert.DoesNotContain(Kb.FindAll("Lachsfilet", "Lachsfilet", CookingContext.Any), s => s.ToDisplay == "Fester Tofu");

    [Fact]
    public void ChickenCurry_IsYellowForVegetarian()
    {
        var verdict = Score(new RecipeIngredient("500 g Hähnchenbrustfilet", "Hähnchenbrustfilet", null, StructuralRole.Defining, CookingContext.Sauce));
        Assert.Equal(Verdict.Yellow, verdict);
    }

    [Fact]
    public void Salmon_IsRedForVegetarian()
    {
        var verdict = Score(new RecipeIngredient("2 Lachsfilets", "Lachsfilet", null, StructuralRole.Defining));
        Assert.Equal(Verdict.Red, verdict);
    }

    /// <summary>The bare Swiss words are also made of fish and vegetables, and the liver is no duck to fry in cubes.</summary>
    [Theory]
    [InlineData("Fischvoressen")]
    [InlineData("Kartoffelplätzli")]
    [InlineData("Entenleber")]
    [InlineData("Lammleber")]
    [InlineData("Knochen vom Lamm")]
    [InlineData("Butterschmalz")]
    public void NamesNextToMeat_GetNoMeatSwap(string ingredient) =>
        Assert.DoesNotContain(Enum.GetValues<CookingContext>().SelectMany(c => Kb.FindAll(ingredient, ingredient, c)),
            s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(FoodTraits.Meat) == true);

    /// <summary>Smoked tofu takes the paprika of the sausage away, not the pepper next to it.</summary>
    [Fact]
    public void Chorizo_LosesItsPaprika_OnlyWithoutPepperInTheLine()
    {
        Assert.True(SmokedTofuFor("Chorizo").HasFlag(FoodTraits.Nightshades));
        Assert.False(SmokedTofuFor("Chorizo und Peperoni").HasFlag(FoodTraits.Nightshades));
    }

    [Theory]
    [InlineData("Ente")]
    [InlineData("Kochschinken")]
    public void DuckOrHam_IsYellowForVegetarian(string ingredient) =>
        Assert.Equal(Verdict.Yellow, Score(new RecipeIngredient($"300 g {ingredient}", ingredient, null, StructuralRole.Defining)));

    [Theory]
    [InlineData("500 g Hackfleisch, 2 EL Schmalz", "hackfleisch", Verdict.Red)]
    [InlineData("Rehrücken (in Entenfett gebraten)", "rehrücken", Verdict.Red)]
    [InlineData("Rindsleber, in Schmalz gebraten", "rindsleber", Verdict.Red)]
    [InlineData("2 EL Schmalz, 500 g Rindsleber", "schmalz", Verdict.Red)]
    [InlineData("100 g Schinken, 500 g Rindsleber", "schinken", Verdict.Red)]
    [InlineData("Salami, Landjäger", "salami", Verdict.Red)]
    [InlineData("Rindsfilet (mit Gänseleber)", "rindsfilet", Verdict.Red)]
    [InlineData("Lammfleisch, Lammleber", "lammfleisch", Verdict.Red)]
    [InlineData("Schweinsragout (mit Leber)", "schweinsragout", Verdict.Red)]
    [InlineData("Speck, Rindsleber", "speck", Verdict.Red)]
    [InlineData("Rehrücken - Schmalz", "rehrücken - schmalz", Verdict.Red)]
    [InlineData("Rindsleber auf Schinken", "rindsleber auf schinken", Verdict.Red)]
    [InlineData("1 Rindsfilet, für die Füllung 100 g Entenleber", "rindsfilet", Verdict.Red)]
    [InlineData("100 g Entenleber für die Füllung, 1 Rindsfilet", "entenleber", Verdict.Red)]
    [InlineData("Schinken, für die Sauce 200 g Rindsleber", "schinken", Verdict.Red)]
    [InlineData("500 g Rindsleber, für die Pfanne 2 EL Schmalz", "rindsleber", Verdict.Red)]
    [InlineData("1 Lammgigot, ohne Knochen mit Lammleber gefüllt", "lammgigot", Verdict.Red)]
    [InlineData("4 Hähnchenschenkel, mit Haut und Knochen", "hähnchenschenkel", Verdict.Yellow)]
    [InlineData("600 g Schweinefleisch (Filet)", "schweinefleisch", Verdict.Yellow)]
    [InlineData("200 g Speck (Schweinefleisch)", "speck", Verdict.Yellow)]
    [InlineData("Schinken (Prosciutto)", "schinken", Verdict.Yellow)]
    [InlineData("Rindfleisch (in Schmalz angebraten)", "rindfleisch", Verdict.Yellow)]
    [InlineData("Kartoffeln, in Schmalz gebraten", "kartoffel", Verdict.Yellow)]
    public void ASwapForOneFood_IsNoSwapForTheMeatNextToIt(string raw, string canonical, Verdict expected) =>
        Assert.Equal(expected, Score(new RecipeIngredient(raw, canonical, null, StructuralRole.Defining)));

    private static FoodTraits SmokedTofuFor(string line) =>
        Kb.FindAll(line, line, CookingContext.Any).Single(s => s.ToDisplay == "Räuchertofu").Fixes!.RemovedTraits;

    private static Verdict Score(RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], Vegetarian).Verdict;
}
