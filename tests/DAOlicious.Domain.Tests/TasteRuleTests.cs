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
    [InlineData("Artischockenherzen", "artischockenherz")]
    [InlineData("Tees", "tee")]
    [InlineData("Ei", "ei")]
    [InlineData("  KORIANDER ", "koriander")]
    [InlineData("Tomate", "getrocknete tomaten")] // the ingest keeps the plural next to an adjective
    [InlineData("Tomate", "kirschtomaten")]
    [InlineData("Tomate", "tomaten/butter")]    // two foods, one of them is it
    [InlineData("Tomate", "bio-tomaten")]
    [InlineData("Zwiebel", "rote zwiebeln")]
    [InlineData("Kiwi", "reife kiwis")]
    [InlineData("Apfel", "s\u00E4uerliche \u00E4pfel")]
    [InlineData("\u00C4pfel", "apfel")]
    [InlineData("Nuss", "gehackte haseln\u00FCsse")]
    [InlineData("N\u00FCsse", "haselnuss")]
    public void Matches_WordSingularOrCompoundHead(string dislike, string canonical) =>
        Assert.True(TasteRule.Matches(dislike, canonical));

    [Theory]
    [InlineData("Oliven", "olivenöl")] // head is the oil
    [InlineData("Eis", "reis")]        // too short for a compound tail
    [InlineData("Eis", "ei")]          // ice cream is no plural of egg
    [InlineData("x", "x")]             // too short to be a word
    [InlineData(null, null)]
    [InlineData("Ei", "eigelb")]
    [InlineData("Tomate", "")]
    [InlineData("", "tomate")]
    [InlineData("Rind", "zitronenrinde")]      // peel is no plural of beef
    [InlineData("Rind", "k\u00E4serinden")]
    [InlineData("Wild", "wilde rauke")]
    [InlineData("Tomate", "tomatensaft")]
    [InlineData("Tomate", "tomaten-saft")]
    [InlineData("Ei", "eis")]
    [InlineData("Reis", "reibek\u00E4se")]
    [InlineData("N\u00FCsse", "geriebene muskatnuss")] // no nuts, whatever they are called
    [InlineData("N\u00FCsse", "butternuss")]
    [InlineData("N\u00FCsse", "kokosnuss")]
    [InlineData("N\u00FCsse", "kalbsnuss")]
    [InlineData("Ente", "kamillentee")]
    [InlineData("Ente", "fr\u00FCchtentee")]
    [InlineData("Kohl", "holzkohle")]
    [InlineData("Wein", "schweins filet")]
    [InlineData("Frucht", "meeresfr\u00FCchte")]
    [InlineData("Apfel", "erd\u00E4pfel")]
    [InlineData("\u00C4pfel", "granatapfel")]
    public void Matches_NotOtherIngredients(string? dislike, string? canonical) =>
        Assert.False(TasteRule.Matches(dislike, canonical));

    [Theory]
    [InlineData("Sonnenblumenkerne", "Sonnenblumenkernmus")]
    [InlineData("Kürbiskerne", "kürbiskernmus")]
    [InlineData("Mandeln", "mandelmus")]
    [InlineData("Cashews", "cashewmus")]
    [InlineData("Mandeln", "weisses mandelmus")]
    [InlineData("Nuss", "nussmus")]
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
    [InlineData("Tomate", "tomatenkonzentrat")]
    [InlineData("Tomaten", "tomatenkonzentrat")]
    [InlineData("Tomate", "tomatendoppelkonzentrat")]
    [InlineData("Tomate", "tomatenmarkkonzentrat")]
    [InlineData("Kirschen", "kirschkonzentrat")]
    [InlineData("Tomate", "tomaten-konzentrat")]      // written apart
    [InlineData("Tomate", "tomaten konzentrat")]
    [InlineData("Tomate", "bio tomaten-doppelkonzentrat")]
    [InlineData("Tomate", "tomaten-mark")]
    [InlineData("Mandeln", "mandel-mus")]
    [InlineData("Erdnüsse", "erdnuss - butter")]
    [InlineData("Tomate", "ketchup/tomaten-mark")]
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
    [InlineData("Tomate", "tomatensaftkonzentrat")]
    [InlineData("Tomate", "tomaten-saft")]
    [InlineData("Milch", "milchproteinkonzentrat")]     // only a part of the food
    [InlineData("Nüsse", "nuss-butter")]                // brown butter, written apart
    [InlineData("Tomate", "konzentrat")]
    [InlineData("Tomate", "mark")]
    [InlineData("Mandeln", "")]
    public void MatchesFood_NotOilsButterOrShortWords(string word, string canonical) =>
        Assert.False(TasteRule.MatchesFood(word, canonical));

    [Fact]
    public void Matches_TasteStaysWithTheHead()
    {
        Assert.False(TasteRule.Matches("Sonnenblumenkerne", "sonnenblumenkernmus"));
        Assert.False(TasteRule.Matches("Tomate", "tomatenmark"));
        Assert.False(TasteRule.Matches("Tomate", "tomatenkonzentrat"));
    }

    [Fact]
    public void Clean_KeepsBothSpellings_AsTheyWereTyped() =>
        Assert.Equal(["Clementinen", "Klementinen"], TasteRule.Clean("Clementinen, Klementinen, clementinen"));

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
    public void Clean_NothingTyped_IsEmpty_AndTwoLettersAreEnough()
    {
        Assert.Empty(TasteRule.Clean((string?)null));
        Assert.Empty(TasteRule.Clean((IEnumerable<string>?)null));
        Assert.Equal(["Ei"], TasteRule.Clean([null!, "Ei"]));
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
    [InlineData("Cocos", "coco")]            // folded to "kokos" the plural would be lost
    [InlineData("Yoghurt", "yogurt")]
    [InlineData("Cilantro", "cilantro")]
    [InlineData("Melonen", "melon")] // German plurals of words the languages share
    [InlineData("Falafeln", "falafel")]
    [InlineData("Filete", "filet")]
    public void MatchesTranslated_WholeNameInTheSingular(string dislike, string translated) =>
        Assert.True(TasteRule.MatchesTranslated(dislike, translated));

    [Theory]
    [InlineData("olive", "olive oil")]       // English head at the end
    [InlineData("aceituna", "aceite de oliva")]
    [InlineData("oliva", "aceite de oliva")] // Spanish head at the start
    [InlineData("rice", "rice vinegar")]
    [InlineData("celeriac", "celery")]       // only "ies" turns into "y"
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
    public void Find_OnlyTheTranslatedNameMatches_NamesIt()
    {
        PersonProfile[] people = [new("a", "Robin", IntoleranceSettings.Default, ["tomato"])];

        Assert.Equal([new TasteNote("Robin", "tomato", "tomatoes")], TasteRule.Find(people, ["tomate"], ["tomatoes"]));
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
            new("a", "Luca", IntoleranceSettings.Default),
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
