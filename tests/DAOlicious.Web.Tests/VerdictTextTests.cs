using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>User-facing verdict wording must match what the recipe actually needs.</summary>
public sealed class VerdictTextTests
{
    private static readonly Texts German = Texts.For(UiLanguage.German);

    [Fact]
    public void Explanation_WithoutFlags_IsOneShortSentence() =>
        Assert.Equal("Passt mit kleinen Anpassungen.", German.Explanation(Verdict.Yellow));

    [Fact]
    public void Labels_AreDistinctPlainLanguage()
    {
        Assert.Equal("Passt", German.Label(Verdict.Green));
        Assert.Equal("Mit Anpassung", German.Label(Verdict.Yellow));
        Assert.Equal("Passt nicht", German.Label(Verdict.Red));
    }
}
