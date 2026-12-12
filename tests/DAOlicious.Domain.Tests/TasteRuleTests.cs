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

    [Theory]
    [InlineData("Sonnenblumenkerne", "Sonnenblumenkernmus")]
    [InlineData("Kürbiskerne", "kürbiskernmus")]
    [InlineData("Mandeln", "mandelmus")]
    [InlineData("Cashews", "cashewmus")]
    [InlineData("Mandeln", "weisses mandelmus")]
    [InlineData("Mandeln", "mandel")] // the plain match still holds
    [InlineData("Mandeln", "mandelbutter")]
    [InlineData("Cashews", "cashewbutter")]
    [InlineData("Erdnüsse", "erdnussbutter")]
    [InlineData("Erdnüsse", "erdnussmus")]
    [InlineData("Haselnüsse", "haselnussmus")]
    [InlineData("Pflaume", "pflaumenmus")]
    [InlineData("Tomate", "tomatenmark")]
    [InlineData("Tomaten", "tomatenmark")]
    [InlineData("Tomate", "tomatenpüree")]           // the Swiss word for tomato paste
    [InlineData("Tomaten", "Tomatenpueree")]
    [InlineData("Vanille", "vanillemark")]
    [InlineData("Kartoffeln", "kartoffelpüree")]
    public void MatchesFood_AlsoReachesAPasteOfTheFood(string word, string canonical)
    {
        Assert.True(TasteRule.MatchesFood(word, canonical));
        Assert.True((IntoleranceSettings.Default with { NotTolerated = [word] }).DoesNotTolerate(canonical));
    }

    [Theory]
    [InlineData("Sonnenblumenkerne", "sonnenblumenöl")] // refined oil, not a paste
    [InlineData("Nüsse", "nussbutter")]                 // brown butter
    [InlineData("Nuss", "nussbutter")]
    [InlineData("Oliven", "olivenöl")]
    [InlineData("Ei", "eimus")]                         // too short for a compound tail
    [InlineData("Tomate", "tomatensaft")]               // juice stays out
    [InlineData("Tomate", "mark")]
    [InlineData("Mandeln", "")]
    public void MatchesFood_NotOilsButterOrShortWords(string word, string canonical) =>
        Assert.False(TasteRule.MatchesFood(word, canonical));

    [Fact]
    public void Matches_TasteStaysWithTheHead()
    {
        Assert.False(TasteRule.Matches("Sonnenblumenkerne", "sonnenblumenkernmus"));
        Assert.False(TasteRule.Matches("Tomate", "tomatenmark"));
    }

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

    [Theory]
    [InlineData("olives", "olives")]
    [InlineData("Olive", "olives")]
    [InlineData("tomato", "tomatoes")]
    [InlineData("berries", "berry")]
    [InlineData("aceitunas", "aceituna")]
    [InlineData("limones", "limones")]
    [InlineData("Cilantro", "cilantro")]
    public void MatchesTranslated_WholeNameInTheSingular(string dislike, string translated) =>
        Assert.True(TasteRule.MatchesTranslated(dislike, translated));

    [Theory]
    [InlineData("olive", "olive oil")]       // English head at the end
    [InlineData("aceituna", "aceite de oliva")]
    [InlineData("oliva", "aceite de oliva")] // Spanish head at the start
    [InlineData("rice", "rice vinegar")]
    [InlineData("olive", "")]
    [InlineData("", "olive")]
    public void MatchesTranslated_NotPhrasesWithAnotherHead(string dislike, string translated) =>
        Assert.False(TasteRule.MatchesTranslated(dislike, translated));

    [Fact]
    public void Find_DislikeTypedInEnglish_MatchesTheTranslatedName()
    {
        PersonProfile[] people = [new("a", "Robin", IntoleranceSettings.Default, ["olive", "Koriander"])];

        var notes = TasteRule.Find(people, ["olive", "koriander"], ["olives", "coriander"]);
        var english = TasteRule.Find([people[0] with { Dislikes = ["olives", "coriander"] }], ["tomate", "olivenöl"], ["tomatoes", "olive oil"]);

        Assert.Equal([new TasteNote("Robin", "olive", "olive"), new TasteNote("Robin", "Koriander", "koriander")], notes);
        Assert.Empty(english);
    }

    [Fact]
    public void German_matching_keeps_its_own_plural_endings()
    {
        // "es" is an English and Spanish plural only: it must not widen the German or the
        // strict own-tolerance match, which lifts a load.
        Assert.False(TasteRule.MatchesWhole("Tomates", "tomat"));
        Assert.False(TasteRule.Matches("berries", "berry"));
    }

    [Fact]
    public void FindHot_OneNotePerMildPersonAndHotLine()
    {
        PersonProfile[] people =
        [
            new("a", "Marvin", IntoleranceSettings.Default),
            new("b", "Mia", IntoleranceSettings.Default) { Mild = true },
        ];

        var notes = TasteRule.FindHot(people, ["1 Chilischote", "", "1 TL Sambal Oelek", "1 Chilischote"]);

        Assert.Equal(
            [new TasteNote("Mia", "", "1 Chilischote", Hot: true), new TasteNote("Mia", "", "1 TL Sambal Oelek", Hot: true)],
            notes);
        Assert.Empty(TasteRule.FindHot([people[0]], ["1 Chilischote"]));
    }

    [Theory]
    [InlineData(AgeGroup.Toddler, true)]
    [InlineData(AgeGroup.Small, true)]
    [InlineData(AgeGroup.School, false)]
    [InlineData(AgeGroup.Adult, false)]
    public void MildByDefault_OnlyForOneToSixYears(AgeGroup group, bool expected) =>
        Assert.Equal(expected, PersonProfile.MildByDefault(group));
}
