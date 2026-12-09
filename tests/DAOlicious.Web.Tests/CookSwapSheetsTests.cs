using DAOlicious.Data;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Tests;

/// <summary>Substitute sheets of the cooking mode: which lines get an opener, one sheet per id.</summary>
public sealed class CookSwapSheetsTests
{
    private static FlaggedIngredientDto Flag(string name, SubstitutionDto? sub) =>
        new(name, "Supporting", "WellTolerated", [], false, "High", sub, CanonicalName: name);

    private static readonly SubstitutionDto Oat = new("Hafersahne", "Any", "Acceptable", "");

    [Fact]
    public void Id_OnlyForAFlagWithASubstitute()
    {
        Assert.StartsWith("cook-swap-", CookSwapSheets.Id(Flag("Sahne", Oat)), StringComparison.Ordinal);
        Assert.Null(CookSwapSheets.Id(null));
        Assert.Null(CookSwapSheets.Id(Flag("Tomate", null)));
        // "Check the label" is not a substitute of its own: no sheet.
        Assert.Null(CookSwapSheets.Id(Flag("Joghurt", new("Joghurt", "Any", "Equivalent", "", LabelCheck: true))));
    }

    [Fact]
    public void Sheets_OnePerIngredientAndSubstitute()
    {
        var cream = Flag("Sahne", Oat);
        var sheets = CookSwapSheets.Sheets([cream, Flag("Sahne", Oat), Flag("Tomate", null), Flag("Butter", new("Margarine", "Any", "Acceptable", ""))]).ToList();
        Assert.Equal(2, sheets.Count);
        Assert.Same(cream, sheets[0].Flag);
        Assert.Equal(CookSwapSheets.Id(cream), sheets[0].Id);
        Assert.Equal("Margarine", sheets[1].Sub.ToDisplay);
    }
}
