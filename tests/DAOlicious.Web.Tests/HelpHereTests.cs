using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Tests;

/// <summary>Context help (docs/features/redesign.md): which tours the "?" offers for the page it came from.</summary>
public class HelpHereTests
{
    [Theory]
    [InlineData("/", "start,heute-fuer")]
    [InlineData("/recipes", "start")]
    [InlineData("/week", "woche")]
    [InlineData("/eating-out/menu", "auswaerts")]
    [InlineData("/shopping?x=1", "einkauf")]
    [InlineData("/recipe/abc", "")]
    [InlineData("/weekly", "")]
    [InlineData("week", "")]
    [InlineData(null, "")]
    public void For_OffersTheToursThatStartOnOrPassThatPage(string? from, string expected) =>
        Assert.Equal(expected, string.Join(',', HelpHere.For(from, _ => true).Select(t => t.Id)));

    [Fact]
    public void For_LeavesOutToursOfSwitchedOffAreas() =>
        Assert.Empty(HelpHere.For("/week", t => t.Id != "woche"));
}
