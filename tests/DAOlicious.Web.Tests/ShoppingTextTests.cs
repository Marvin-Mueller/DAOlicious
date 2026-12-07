using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

public sealed class ShoppingTextTests
{
    private static readonly Texts German = Texts.For(UiLanguage.German);

    [Fact]
    public void ShareText_ListsOpenLinesWithSwapHint()
    {
        var lines = ShoppingList.Merge(
        [
            new("1", "Laktosefreie Sahne", 200, "ml", "Sahne", ["Robin"], false, "a", "Gratin", false),
            new("2", "Brot", null, null, null, [], false, null, null, false),
            new("3", "Apfel", null, null, null, [], false, null, null, true),
        ]);

        Assert.Equal("- Brot\n- Laktosefreie Sahne 200 ml (statt Sahne, für Robin)", German.ShoppingShareText(lines));
    }

    [Fact]
    public void ShareText_KeepsNoSubstituteWarning()
    {
        var lines = ShoppingList.Merge([new("1", "Tomate", 4, null, null, ["Marvin", "Robin"], true, "a", "Shakshuka", false)]);

        Assert.Equal("- Tomate 4 (kein Ersatz bekannt, für Marvin und Robin)", German.ShoppingShareText(lines));
    }

    [Fact]
    public void Hint_FollowsLanguage()
    {
        var line = ShoppingList.Merge([new("1", "Hafermilch", null, null, "Milch", ["Robin"], false, "a", "Brei", false)])[0];

        Assert.Equal("instead of Milch, for Robin", Texts.For(UiLanguage.English).ShoppingHint(line));
    }
}
