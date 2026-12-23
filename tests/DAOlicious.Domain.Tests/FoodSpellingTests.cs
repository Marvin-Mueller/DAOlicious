namespace DAOlicious.Domain.Tests;

/// <summary>Spellings of one food meet in every comparison of a person's words with a recipe's names.</summary>
public sealed class FoodSpellingTests
{
    [Theory]
    [InlineData("Amarant", "amaranth")]
    [InlineData("Avocado", "avokado")]
    [InlineData("Rote Bete", "rote beete")]
    [InlineData("Broccoli", "brokkoli")]
    [InlineData("Bulgur", "bulghur")]
    [InlineData("Bulgur", "boulgour")]
    [InlineData("Bulgur", "boulghour")]
    [InlineData("Kakao", "cacao")]
    [InlineData("Karamell", "caramel")]
    [InlineData("Karamel", "karamell")]
    [InlineData("Kasein", "casein")]
    [InlineData("Chili", "chilli")]
    [InlineData("Kokosflocken", "cocosflocken")]
    [InlineData("Crevetten", "krevetten")]
    [InlineData("Kurkuma", "curcuma")]
    [InlineData("Fruktose", "fructose")]
    [InlineData("Glukosesirup", "glucosesirup")]
    [InlineData("Grie\u00df", "griess")]
    [InlineData("Gries", "grie\u00df")]
    [InlineData("Halva", "halwa")]
    [InlineData("Hummus", "houmous")]
    [InlineData("Hummus", "humus")]
    [InlineData("Joghurt", "yoghurt")]
    [InlineData("Joghurt", "yogurt")]
    [InlineData("Jogurt", "joghurt")]
    [InlineData("Clementine", "klementine")]
    [InlineData("Konjaknudeln", "konjacnudeln")]
    [InlineData("Couscous", "kouskous")]
    [InlineData("Couscous", "kuskus")]
    [InlineData("Laktose", "lactose")]
    [InlineData("Maroni", "marroni")]
    [InlineData("Mozzarella", "mozarella")]
    [InlineData("M\u00fcsli", "muesli")]
    [InlineData("M\u00fcesli", "m\u00fcsli")]
    [InlineData("Pecanuss", "pekanuss")]
    [InlineData("Pekannuss", "pecanuss")]
    [InlineData("Pekann\u00fcsse", "pecann\u00fcsse")]
    [InlineData("Rucola", "ruccola")]
    [InlineData("Rukola", "rucola")]
    [InlineData("Sojasauce", "sojaso\u00dfe")]
    [InlineData("Sojasosse", "sojaso\u00dfe")]
    [InlineData("Sojamilch", "soyamilch")]
    [InlineData("Thunfisch", "tunfisch")]
    [InlineData("Zaziki", "tsatsiki")]
    [InlineData("Zaziki", "tzatziki")]
    [InlineData("Zaziki", "tzaziki")]
    [InlineData("Zaziki", "zatziki")]
    [InlineData("Wodka", "vodka")]
    [InlineData("S\u00fcsskartoffel", "s\u00fc\u00dfkartoffel")]
    [InlineData("Creme fraiche", "cr\u00e8me fra\u00eeche")]
    [InlineData("Jalapeno", "jalape\u00f1o")]
    public void OneFood_TwoSpellings_MeetBothWays(string one, string other)
    {
        Assert.True(TasteRule.MatchesWhole(one, other));
        Assert.True(TasteRule.MatchesWhole(other, one));
        Assert.True(TasteRule.MatchesFood(one, other));
        Assert.True(TasteRule.Matches(other, one));
    }

    [Theory]
    [InlineData("Clementinen", "bio-klementine")]
    [InlineData("Joghurt", "sojajogurt")]
    [InlineData("Crevetten", "riesenkrevetten")]
    [InlineData("Maroni", "marronip\u00fcree")]
    [InlineData("Kartoffel", "kartoffelpur\u00e9e")]
    public void NotTolerated_ReachesCompoundsAndPastes_InTheOtherSpelling(string word, string canonical) =>
        Assert.True(TasteRule.MatchesFood(word, canonical));

    [Theory]
    [InlineData("Ros\u00e9", "weinros\u00e9")]
    [InlineData("Mat\u00e9", "mate")]
    [InlineData("Cr\u00e8me", "buttercreme")]
    public void AccentedWord_StillFindsItsOwnCompoundsAndSpellings(string word, string canonical) =>
        Assert.True(TasteRule.MatchesFood(word, canonical));

    [Theory]
    [InlineData("Pils", "pilz")]
    [InlineData("Gans", "ganz")]
    [InlineData("Marone", "maroni")]           // also a mushroom
    [InlineData("Clementinen", "klementinensaft")]
    [InlineData("K\u00e4se", "kase")]           // umlauts tell words apart
    [InlineData("Karotte", "r\u00fcebli")]      // another name, not a spelling
    [InlineData("Mat\u00e9", "tomate")]         // a folded accent is no compound tail
    [InlineData("Mat\u00e9", "tomatenmark")]
    [InlineData("Ros\u00e9", "saccharose")]
    [InlineData("Ros\u00e9s", "saccharose")]
    public void OtherFoods_StayApart(string word, string canonical) =>
        Assert.False(TasteRule.MatchesFood(word, canonical));
}
