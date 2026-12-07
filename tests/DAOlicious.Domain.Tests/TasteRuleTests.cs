using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

public sealed class TasteRuleTests
{
    [Theory]
    [InlineData("Oliven", "olive")]
    [InlineData("Olive", "schwarze olive")]
    [InlineData("Bohnen", "bohne")]
    [InlineData("Pilze", "pilz")]
    [InlineData("Garnelen", "riesengarnele")]
    [InlineData("Käse", "butterkäse")]
    [InlineData("Koriander", "koriander")]
    [InlineData("alter Gouda", "alter gouda")]
    [InlineData("  KORIANDER ", "koriander")]
    public void Matches_WordSingularOrCompoundHead(string dislike, string canonical) =>
        Assert.True(TasteRule.Matches(dislike, canonical));

    [Theory]
    [InlineData("Oliven", "olivenöl")] // head is the oil
    [InlineData("Eis", "reis")]        // too short for a compound tail
    [InlineData("Reis", "reibekäse")]
    [InlineData("Ei", "eigelb")]
    [InlineData("Tomate", "")]
    [InlineData("", "tomate")]
    public void Matches_NotOtherIngredients(string dislike, string canonical) =>
        Assert.False(TasteRule.Matches(dislike, canonical));

    [Fact]
    public void Clean_SplitsTrimsDeduplicatesAndCaps()
    {
        var cleaned = TasteRule.Clean(" Oliven,  koriander ;\nOLIVEN, , x\r\nRosen  kohl");
        Assert.Equal(["Oliven", "koriander", "Rosen kohl"], cleaned);

        var many = TasteRule.Clean(Enumerable.Range(0, 30).Select(i => $"Zutat {i}"));
        Assert.Equal(TasteRule.MaxDislikes, many.Count);

        var longOne = Assert.Single(TasteRule.Clean(new string('a', 60)));
        Assert.Equal(TasteRule.MaxLength, longOne.Length);
    }

    [Fact]
    public void Find_OneNotePerPersonAndDislike_NeverAboutTheVerdict()
    {
        PersonProfile[] people =
        [
            new("a", "Robin", IntoleranceSettings.Default, ["Oliven", "Koriander", "Kapern"]),
            new("b", "Sam", IntoleranceSettings.Default),
            new("c", "Kim", IntoleranceSettings.Default, ["Olive"]),
        ];
        string?[] recipe = ["tomate", "schwarze olive", null, "koriander", "olive"];

        var notes = TasteRule.Find(people, recipe);

        Assert.Equal(
            [
                new TasteNote("Robin", "Oliven", "schwarze olive"),
                new TasteNote("Robin", "Koriander", "koriander"),
                new TasteNote("Kim", "Olive", "schwarze olive"),
            ],
            notes);
    }

    [Fact]
    public void Find_NoDislikes_NoNotes() =>
        Assert.Empty(TasteRule.Find([new PersonProfile("a", "Robin", IntoleranceSettings.Default)], ["olive"]));
}
