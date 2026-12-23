namespace DAOlicious.Knowledge.Tests;

/// <summary>Foods typed in English or Spanish find their German name (docs/features/plate-photo.md).</summary>
public sealed class TypedFoodsTests
{
    private static readonly TypedFoods Foods = TypedFoods.Embedded;

    [Theory]
    [InlineData("en", "Milk", "Milch")]
    [InlineData("en", " eggs ", "Eier")]
    [InlineData("en", "Nuts", "Nüsse")]
    [InlineData("en", "sausages", "Wurst")]
    [InlineData("en", "FRENCH FRIES", "Pommes frites")]
    [InlineData("es", "Leche", "Milch")]
    [InlineData("es", "salmón", "Lachs")]
    [InlineData("es", "quesos", "Käse")]
    public void KnownFood_ComesInGerman(string language, string typed, string german) =>
        Assert.Contains(german, Foods.InGerman(typed, language));

    [Theory]
    [InlineData("de", "Milk")]
    [InlineData(null, "Milk")]
    [InlineData("en", "Milch")]
    [InlineData("en", "")]
    [InlineData("en", "s")]
    [InlineData("en", "zorblax")]
    public void GermanText_AndUnknownWords_FindNothing(string? language, string typed) =>
        Assert.Empty(Foods.InGerman(typed, language));

    [Theory]
    [InlineData("Ei", "eier", true)]
    [InlineData("Walnuss", "Walnüsse", true)]
    [InlineData("Gemüsebouillon", "Gemüsebrühe", true)]
    [InlineData("Rind", "Rinder", true)]
    [InlineData("Emmental", "Emmentaler", true)]
    [InlineData("Kraut", "Kräuter", false)]
    [InlineData("Butt", "Butter", false)]
    [InlineData("Goldbutt", "Goldbutter", false)]
    [InlineData("Milch", "Milchreis", false)]
    [InlineData("Ei", "Eis", false)]
    [InlineData("Reis", "Eis", false)]
    [InlineData("", "e", false)]
    public void SameWord_IgnoresNumberAndSpelling_NotTheFood(string a, string b, bool same)
    {
        Assert.Equal(same, Foods.SameWord(a, b));
        Assert.Equal(same, Foods.SameWord(b, a));
    }

    [Theory]
    [InlineData("Butter", "en", true)]
    [InlineData("peanut butter cups", "en", false)]
    [InlineData("peanut butter cups", "de", true)]
    [InlineData("peanut butter cups", null, true)]
    public void IsWholeName_OnlyDoubtsForeignTextWithoutAnEntry(string text, string? language, bool whole) =>
        Assert.Equal(whole, Foods.IsWholeName(text, language));

    [Fact]
    public void Shown_IsTheTranslation_OrTheGermanName()
    {
        Assert.Equal("Cream", Foods.Shown("Rahm", "en"));
        Assert.Equal("Rahm", Foods.Shown("Rahm", "de"));
        Assert.Equal("Unbekannt", Foods.Shown("Unbekannt", "en"));
    }
}
