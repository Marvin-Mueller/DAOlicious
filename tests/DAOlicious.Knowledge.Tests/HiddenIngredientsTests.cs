using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Likely hidden ingredients per dish type for the menu photo (ADR 0033, wish 14c).</summary>
public sealed class HiddenIngredientsTests
{
    private static readonly HiddenIngredients Embedded = HiddenIngredients.LoadEmbedded();

    [Fact]
    public void Embedded_Loads_WithUniqueTypes() =>
        Assert.Equal(Embedded.Types.Count, Embedded.Types.Select(t => t.Type).Distinct().Count());

    [Theory]
    [InlineData("Risotto ai funghi", null, "Gemüsebouillon,Butter,Parmesan,Weißwein")]
    [InlineData("Zürcher Geschnetzeltes mit Rösti", null, "Rahm,Butter,Weißwein,Gemüsebouillon")]
    [InlineData("Wiener Schnitzel mit Salat", null, "Weizenmehl,Ei,Paniermehl,Butter,Essig,Senf")]
    [InlineData("Tagesteller", "soup", "Gemüsebouillon")]
    [InlineData("Spaghetti al pomodoro", "soup", "Gemüsebouillon")]
    [InlineData("Spaghetti al pomodoro", "unknown", "Parmesan,Butter")]
    [InlineData("Grilled chicken", null, "")]
    public void For_TypeOfTheReaderWins_ElseTheNamedTypes(string dish, string? type, string expected) =>
        Assert.Equal((expected ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries), Embedded.For(dish, type, []));

    [Fact]
    public void For_LeavesOutWhatTheMenuDescribes() =>
        Assert.Equal(["Gemüsebouillon", "Weißwein"], Embedded.For("Risotto", null, ["butter", "Parmesan"]));

    [Theory]
    [InlineData("Tortellini alla panna", "pasta")]
    [InlineData("Flammkuchen Elsässer Art", "pizza")]
    [InlineData("Fishcakes with herbs", "fish")]
    [InlineData("Saucisse de Toulouse", "")]
    [InlineData("Tomatensuppe", "soup")]
    [InlineData("Schokoladentorten", "dessert")]
    [InlineData("Panna cotta", "dessert")]
    [InlineData("Rindsfilet, sauce demi-glace", "sauce-dish")]
    [InlineData("Vanilleglace mit Rahm", "dessert")]
    public void TypesNamedIn_MatchesWordsAndCompoundEnds_NotInsideWords(string dish, string expected) =>
        Assert.Equal((expected ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries), Embedded.TypesNamedIn(dish).Select(t => t.Type));

    [Fact]
    public void For_FoldsUmlautsAndAccents() =>
        Assert.Equal(["Butter", "Milch", "Rahm"], Embedded.For("Kartoffelpüree", null, []));

    [Theory]
    [InlineData("""{ "version": 2, "types": [] }""")]
    [InlineData("""{ "version": 1, "types": [{ "type": "a", "keywords": [], "likely": ["Rahm"] }] }""")]
    [InlineData("""{ "version": 1, "types": [{ "type": "a", "keywords": ["x"], "likely": ["Rahm"] }, { "type": "a", "keywords": ["y"], "likely": ["Ei"] }] }""")]
    public void LoadFromJson_FailsFast(string json) =>
        Assert.Throws<InvalidOperationException>(() => HiddenIngredients.LoadFromJson(json));
}
