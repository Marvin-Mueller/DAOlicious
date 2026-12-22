using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Varieties of potato, apple and pear named as an example carry the names of other foods
/// ("Granola", "Forelle") and bring none of their traits; every other example keeps counting.
/// </summary>
public class VarietyExampleTests
{
    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("kartoffel", "1 kg Kartoffeln (z. B. Charlotte, Granola)")]
    [InlineData("festkochende kartoffeln", "1 kg festkochende Kartoffeln (z.B. Charlotte oder Granola)")]
    [InlineData("kartoffel", "1 kg Kartoffeln, vorwiegend festkochend (zum Beispiel Granola)")]
    [InlineData("kartoffel", "1 kg Kartoffeln (festkochend, z. B. Granola)")]
    [InlineData("kartoffel", "800 g Kartoffeln, z. B. Granola, geschält")]
    [InlineData("kartoffel", "800 g Kartoffeln (Sorte: Granola)")]
    [InlineData("kartoffel", "800 g Kartoffel(n) (z. B. Granola)")]
    [InlineData("kartoffeln z. b. granola", "Kartoffeln (z. B. Granola")]
    public void APotatoVarietyIsOnlyAPotato(string canonical, string line) => AssertSameAs("kartoffel", canonical, line);

    [Theory]
    [InlineData("apfel", "3 Äpfel (z. B. Cox Orange, Champagner-Renette)")]
    [InlineData("säuerliche äpfel", "3 säuerliche Äpfel (z. B. Schafsnase)")]
    public void AnAppleVarietyIsOnlyAnApple(string canonical, string line) => AssertSameAs("apfel", canonical, line);

    [Theory]
    [InlineData("birne", "2 Birnen (z. B. Williams, Forelle)")]
    [InlineData("birne", "2 reife Birnen (wie Forelle)")]
    public void APearVarietyIsOnlyAPear(string canonical, string line) => AssertSameAs("birne", canonical, line);

    [Theory]
    [InlineData("käse", "Käse (z. B. Tofu)", FoodTraits.Soy)]
    [InlineData("müesli", "Müesli (z. B. Granola)", FoodTraits.Gluten)]
    [InlineData("granatapfel", "Granatapfel (z. B. mit Granola)", FoodTraits.Gluten)]
    [InlineData("kartoffel", "Kartoffeln (z. B. Kroketten)", FoodTraits.Gluten)]
    [InlineData("kartoffel", "Kartoffeln (z. B. Speckkartoffeln)", FoodTraits.Pork)]
    [InlineData("kartoffel", "Kartoffeln (z. B. mit Butter)", FoodTraits.Milk)]
    [InlineData("kartoffel", "Kartoffeln (etwa 500 g, Butter)", FoodTraits.Milk)]
    [InlineData("bratkartoffeln", "Bratkartoffeln (z. B. Hausmacher Speck)", FoodTraits.Pork)]
    [InlineData("kartoffel", "Kartoffeln (und Käse, z. B. Gruyère)", FoodTraits.Milk)]
    [InlineData("kartoffel", "Kartoffeln (z. B. Charlotte), Butter", FoodTraits.Milk)]
    [InlineData("kartoffel", "Kartoffeln, z. B. Charlotte, Butter", FoodTraits.Milk)]
    [InlineData("kartoffel", "Kartoffeln, z. B. Charlotte oder Butter", FoodTraits.Milk)]
    [InlineData("kartoffel", "Kartoffeln, z. B. Charlotte und Butter", FoodTraits.Milk)]
    [InlineData("apfel", "Äpfel (z. B. Apfelwein)", FoodTraits.Alcohol)]
    public void AnythingElseGivenAsAnExampleCounts(string canonical, string line, FoodTraits expected) =>
        Assert.True(Traits.Match(canonical, line).Contains.HasFlag(expected), line);

    [Theory]
    [InlineData("gänseblümchen", FoodTraits.None)]
    [InlineData("gänseblumen", FoodTraits.None)]
    [InlineData("gänseblüemli", FoodTraits.None)]
    [InlineData("gänsefingerkraut", FoodTraits.None)]
    [InlineData("gänsebrust", FoodTraits.Meat)]
    [InlineData("gänseblümchen und gänsebrust", FoodTraits.Meat)]
    public void ADaisyIsNoGoose(string name, FoodTraits meat) =>
        Assert.Equal(meat, Traits.Match(name).Contains & FoodTraits.Meat);

    private static void AssertSameAs(string food, string canonical, string line)
    {
        var expected = Traits.Match(food);
        var actual = Traits.Match(canonical, line);
        Assert.Equal((expected.Contains, expected.MayContain, expected.Lactose), (actual.Contains, actual.MayContain, actual.Lactose));
    }
}
