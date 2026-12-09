using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>Changing "tolerated up to" on the person page (docs/features/personal-thresholds.md): the stepper's pairs.</summary>
public sealed class ToleratedAmountEditTests
{
    [Fact]
    public void Steppers_ChangeTheAmount_EmptyMeansAnyAmount_TooMuchIsCapped()
    {
        var amounts = ProfileEndpoints.ParseUpTo(
            StringValues.Empty,
            new StringValues(["Parmesan", "Spinat", "Tomate", " "]),
            new StringValues(["15", "", "999999", "5"]));

        Assert.NotNull(amounts);
        Assert.Equal(15, amounts["parmesan"]);
        Assert.False(amounts.ContainsKey("Spinat"));
        Assert.Equal(ToleratedAmounts.MaxGrams, amounts["Tomate"]);
        Assert.Equal(2, amounts.Count);
    }

    [Fact]
    public void Steppers_WinOverTheOldFormat_AndZeroOrJunkClearsIt()
    {
        var amounts = ProfileEndpoints.ParseUpTo(
            new StringValues(["10:Parmesan", "20:Spinat"]),
            new StringValues(["Parmesan", "Spinat"]),
            new StringValues(["0", "abc"]));

        Assert.Null(amounts);
    }

    [Fact]
    public void OldFormat_StillReads()
    {
        var amounts = ProfileEndpoints.ParseUpTo(new StringValues(["10:Parmesan", "x:Spinat"]));

        Assert.Equal(10, Assert.Single(amounts!).Value);
    }
}
