using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which text a page shows from <c>?fassung=</c> (ADR 0034, wish 43b).</summary>
public sealed class RecipeVersionTests
{
    [Theory]
    [InlineData(null, null, false)]
    [InlineData("", null, false)]
    [InlineData("angepasst", null, false)]
    [InlineData("original", "original", true)]
    [InlineData("unsere", "unsere", true)]
    public void Normalize_KeepsOnlyKnownTexts(string? raw, string? normalized, bool asWritten)
    {
        Assert.Equal(normalized, RecipeVersion.Normalize(raw));
        Assert.Equal(asWritten, RecipeVersion.AsWritten(raw));
    }

    [Fact]
    public void CookingAddress_CarriesOurVersion() =>
        Assert.Equal("/recipe/a/kochen?fassung=unsere#schritt-2", CookingAddress.For("a", null, "unsere", 2));
}
