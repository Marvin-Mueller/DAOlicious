using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Lipid transfer protein allergy at ingest: rose family fruit and tomato carry the trait raw and
/// cooked, foods that only borrow their name do not, and mixed fruit "depends on the product".
/// </summary>
public class LtpFoodMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("2 Pfirsiche")]
    [InlineData("1 Dose Pfirsiche")]
    [InlineData("3 Aprikosen")]
    [InlineData("500 g Marillen")]
    [InlineData("200 g Kirschen")]
    [InlineData("500 g Zwetschgen")]
    [InlineData("2 Nektarinen")]
    [InlineData("1 Apfel")]
    [InlineData("200 g Apfelmus")]
    [InlineData("2 dl Apfelsaft")]
    [InlineData("2 Birnen")]
    [InlineData("1 Quitte")]
    [InlineData("250 g Erdbeeren")]
    [InlineData("2 EL Himbeerkonfitüre")]
    [InlineData("100 g Brombeeren")]
    [InlineData("4 Tomaten")]
    [InlineData("1 Dose Pelati")]
    [InlineData("2 EL Tomatenmark")]
    [InlineData("2 EL Ketchup")]
    public void LtpFoods_CarryTheTrait_AndHeatNeverLiftsIt(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.True(match.Contains.HasFlag(FoodTraits.LtpFoods));
        Assert.False(match.HeatLabile.HasFlag(FoodTraits.LtpFoods));
    }

    [Theory]
    [InlineData("500 g Erdäpfel")]
    [InlineData("1 Granatapfel")]
    [InlineData("2 Apfelsinen")]
    [InlineData("1 Kirschpaprika")]
    [InlineData("2 cl Kirsch")]
    [InlineData("1 EL Apfelessig")]
    [InlineData("1 Bund Apfelminze")]
    [InlineData("2 EL Orangenmarmelade")]
    [InlineData("100 g Heidelbeeren")]
    [InlineData("500 g Kartoffeln")]
    [InlineData("1 Aubergine")]
    public void OtherFoods_DoNot(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.LtpFoods));
    }

    [Theory]
    [InlineData("Müesli")]
    [InlineData("Trockenfrüchte")]
    [InlineData("Fruchtsaft")]
    [InlineData("Smoothie")]
    [InlineData("Obstsalat")]
    [InlineData("Konfitüre")]
    [InlineData("Marmelade")]
    [InlineData("BBQ-Sauce")]
    [InlineData("Pizzasauce")]
    [InlineData("Pizza-Sauce")]
    [InlineData("Guacamole")]
    [InlineData("Gemüse")]
    public void MixedFoods_DependOnTheProduct(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.LtpFoods));
        Assert.True(match.MayContain.HasFlag(FoodTraits.LtpFoods));
    }
}
