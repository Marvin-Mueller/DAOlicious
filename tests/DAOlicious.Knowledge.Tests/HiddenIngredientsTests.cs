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

    [Theory]
    [InlineData("Gnocchi al pesto", "pasta", "Parmesan,Butter,Pinienkerne")]
    [InlineData("Bruschetta mit Basilikumpesto", null, "Pinienkerne,Parmesan")]
    [InlineData("Minestrone al pesto", null, "Gemüsebouillon,Pinienkerne,Parmesan")]
    [InlineData("Pestos", "salad", "Essig,Senf,Pinienkerne,Parmesan")]
    [InlineData("Soupe au pistou", "soup", "Gem\u00fcsebouillon,Knoblauch,Parmesan")]
    [InlineData("Fischknusperli mit A\u00efoli", "fried", "Weizenmehl,Ei,Paniermehl,Butter,Knoblauch")]
    [InlineData("Spargel mit Sauce Hollandaise", "vegetables", "Butter,Ei")]
    [InlineData("Falafel with tahini dressing", null, "Tahin,Knoblauch")]
    [InlineData("Entrecôte mit Béarnaise", null, "Ei,Butter")]
    [InlineData("Souvlaki mit Zaziki", null, "Joghurt,Knoblauch")]
    [InlineData("Fischknusperli mit Remoulade", "fried", "Weizenmehl,Ei,Paniermehl,Butter,Senf")]
    [InlineData("Nachos mit Guacamole", null, "Avocado,Zwiebel")]
    [InlineData("Lammkoteletts mit Baba Ganoush", null, "Aubergine,Tahin")]
    [InlineData("Couscous mit Harissa", null, "Chili,Knoblauch")]
    public void For_AddsTheComponentsOfTheDishName_WhateverTheType(string dish, string? type, string expected) =>
        Assert.Equal((expected ?? "").Split(','), Embedded.For(dish, type, []));

    [Fact]
    public void For_ComponentLeavesOutWhatTheMenuDescribes() =>
        Assert.Equal(["Pinienkerne"], Embedded.For("Trofie al pesto", "pasta", ["Parmesan", "Butter"]));

    [Theory]
    [InlineData("Pesto-Pasta", "pesto")]
    [InlineData("Spaghetti alla carbonara", "")]
    [InlineData("Pestomix", "")]
    [InlineData("Patatas con allioli", "aioli")]
    [InlineData("Huevos con salsa holandesa", "hollandaise")]
    [InlineData("Tahinisauce", "")]
    [InlineData("Steak con salsa bearnesa", "bearnaise")]
    [InlineData("Gurkentzatziki", "tzatziki")]
    [InlineData("Remouladensauce", "")]
    [InlineData("Tacos with guacamole and salsa", "guacamole")]
    [InlineData("Baba ghanoush with flatbread", "baba-ganoush")]
    public void ComponentsNamedIn_UsesTheWordRulesOfTypes(string dish, string expected) =>
        Assert.Equal((expected ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries), Embedded.ComponentsNamedIn(dish).Select(c => c.Type));

    [Fact]
    public void Components_AreNeverDishTypes() =>
        Assert.Empty(Embedded.Components.Select(c => c.Type).Intersect(Embedded.Types.Select(t => t.Type)));

    [Fact]
    public void For_FoldsUmlautsAndAccents() =>
        Assert.Equal(["Butter", "Milch", "Rahm"], Embedded.For("Kartoffelpüree", null, []));

    [Theory]
    [InlineData("""{ "version": 2, "types": [] }""")]
    [InlineData("""{ "version": 1, "types": [{ "type": "a", "keywords": [], "likely": ["Rahm"] }] }""")]
    [InlineData("""{ "version": 1, "types": [{ "type": "a", "keywords": ["x"], "likely": ["Rahm"] }, { "type": "a", "keywords": ["y"], "likely": ["Ei"] }] }""")]
    [InlineData("""{ "version": 1, "types": [{ "type": "a", "keywords": ["x"], "likely": ["Rahm"] }], "components": [{ "type": "a", "keywords": ["y"], "likely": ["Ei"] }] }""")]
    [InlineData("""{ "version": 1, "types": [], "components": [{ "type": "b", "keywords": ["y"], "likely": [] }] }""")]
    public void LoadFromJson_FailsFast(string json) =>
        Assert.Throws<InvalidOperationException>(() => HiddenIngredients.LoadFromJson(json));
}
