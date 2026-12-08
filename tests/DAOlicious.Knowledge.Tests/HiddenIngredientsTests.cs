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
    [InlineData("Zürcher Geschnetzeltes mit Rösti", null, "Rahm,Butter,Weißwein,Gemüsebouillon,Weizenmehl,Ei,Paniermehl")]
    [InlineData("Tagesteller", "soup", "Gemüsebouillon")]
    [InlineData("Grilled chicken", null, "")]
    public void For_UnitesTheTypesOfNameAndReader(string dish, string? type, string expected) =>
        Assert.Equal((expected ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries), Embedded.For(dish, type, []));

    [Fact]
    public void For_LeavesOutWhatTheMenuDescribes() =>
        Assert.Equal(["Gemüsebouillon", "Weißwein"], Embedded.For("Risotto", null, ["butter", "Parmesan"]));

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
