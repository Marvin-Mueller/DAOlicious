using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Mapping, units and the demo table of the nutrition knowledge (ADR 0031, wish 12c).</summary>
public sealed class NutritionKnowledgeTests
{
    private static readonly NutritionKnowledge Demo = NutritionKnowledge.LoadDemo();

    [Theory]
    [InlineData("Crème fraîche", "creme fraiche")]
    [InlineData("Hähnchenschenkel", "haehnchenschenkel")]
    [InlineData("Laktosefreie Sahne", "sahne")]
    [InlineData("  Frühlingszwiebel ", "fruehlingszwiebel")]
    public void Normalize_FoldsUmlautsAccentsAndLactoseFree(string input, string expected) =>
        Assert.Equal(expected, NutritionKnowledge.Normalize(input));

    [Theory]
    [InlineData("kartoffel", "kartoffel-roh")]
    [InlineData("festkochende kartoffel", "kartoffel-roh")] // adjective before the food: its last word
    [InlineData("rote zwiebeln", "zwiebel")]
    [InlineData("saure sahne", null)] // counter-entry for the whole name: another food
    [InlineData("getrocknete tomaten", null)]
    [InlineData("salz und pfeffer", null)] // "und" is no adjective: stays whole (negligible entry, no food)
    [InlineData("kartoffel mit schale", null)] // words after the food: never guessed
    [InlineData("süsskartoffel", null)] // counter-entry: no potato
    [InlineData("mandelmehl", null)]
    [InlineData("kokosmehl", null)]
    [InlineData("sojajoghurt", null)]
    [InlineData("kokosjoghurt", null)]
    [InlineData("zucchininudel", null)]
    [InlineData("kirschtomate", "tomate")]
    [InlineData("frühlingszwiebel", "zwiebel")]
    [InlineData("kokosmilch", "kokosmilch")] // longest key wins over "milch"
    [InlineData("buttermilch", null)] // "milch" is word-only: no guess
    [InlineData("erdnussbutter", null)] // "butter" is word-only
    [InlineData("laktosefreie milch", "milch-35")]
    [InlineData("", null)]
    public void Match_FindsTheFoodOrNothing(string name, string? food) =>
        Assert.Equal(food, Demo.Match(name)?.Food);

    /// <summary>Plurals exactly as <c>parse_ingredient</c> hands them over (checked 2026-12-08).</summary>
    [Theory]
    [InlineData("nudeln", "teigwaren-roh")]
    [InlineData("kirschtomaten", "tomate")]
    [InlineData("knoblauchzehen", "knoblauch")]
    [InlineData("frühlingszwiebeln", "zwiebel")]
    [InlineData("kartoffeln", "kartoffel-roh")]
    [InlineData("eier", "ei")]
    [InlineData("zucchininudeln", null)]
    public void Match_FoldsParserPlurals(string name, string? food) =>
        Assert.Equal(food, Demo.Match(name)?.Food);

    [Theory]
    [InlineData("kartoffel", "800", "g", "800")]
    [InlineData("kartoffel", "1", "kg", "1000")]
    [InlineData("kartoffel", "2", null, "300")]
    [InlineData("kartoffel", "2", "Stück", "300")]
    [InlineData("sahne", "200", "ml", "200")]
    [InlineData("milch", "1", "l", "1030")]
    [InlineData("butter", "1", "EL", "13.65")]
    [InlineData("pflanzenöl", "2", "TL", "9.2")]
    [InlineData("knoblauch", "2", "Zehe", "8")]
    [InlineData("knoblauch", "2", "Zehen", "8")]
    [InlineData("kartoffel", null, "g", null)]
    [InlineData("kartoffel", "0", "g", null)]
    [InlineData("sahne", "1", "Becher", "200")]
    [InlineData("tomate", "2", "Dose", "800")]
    [InlineData("butter", "1", "Würfel", "250")]
    [InlineData("sahne", "1", "Tasse", null)]
    public void Grams_ConvertsKnownUnitsOnly(string name, string? amount, string? unit, string? grams)
    {
        var entry = Demo.Match(name)!;
        Assert.Equal(Dec(grams), NutritionKnowledge.Grams(entry, Dec(amount), unit));
    }

    private static decimal? Dec(string? value) =>
        value is null ? null : decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("Prise", true)]
    [InlineData("Msp", true)]
    [InlineData("TL", false)]
    [InlineData(null, false)]
    public void IsPinch(string? unit, bool pinch) => Assert.Equal(pinch, NutritionKnowledge.IsPinch(unit));

    [Fact]
    public void EveryMappedFood_IsInTheDemoTable()
    {
        var missing = Demo.Entries.Where(e => e.Food is not null && Demo.Food(e.Food) is null).Select(e => e.Key).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void CounterEntries_AreNeverNegligible() =>
        Assert.All(Demo.Entries.Where(e => e.Food is null), e => Assert.NotEqual(NutritionNegligible.WithoutAmount, e.Negligible));

    [Fact]
    public void MappingKeys_AreUnique() =>
        Assert.Equal(Demo.Entries.Count, Demo.Entries.Select(e => e.Key).Distinct(StringComparer.Ordinal).Count());

    [Fact]
    public void DemoTable_IsMarkedAsDemo() => Assert.Equal("demo", Demo.Source);

    [Fact]
    public void Load_WithoutATable_StoresNothing() =>
        Assert.Null(NutritionKnowledge.Load(tablePath: null));

    [Fact]
    public void Load_AGivenButMissingPath_IsAnError() =>
        Assert.Throws<FileNotFoundException>(() =>
            NutritionKnowledge.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json")));

    [Fact]
    public void FromJson_RejectsAWrongVectorLength() =>
        Assert.Throws<ArgumentException>(() => NutritionKnowledge.FromJson(
            """{"foods":[{"id":"x","name":"x","n":[1,2,3]}]}""", """{"entries":[]}"""));

    [Fact]
    public void FromJson_RejectsAnUnknownMode() =>
        Assert.Throws<InvalidOperationException>(() => NutritionKnowledge.FromJson(
            """{"foods":[]}""", """{"entries":[{"key":"x","mode":"part","food":"x"}]}"""));
}
