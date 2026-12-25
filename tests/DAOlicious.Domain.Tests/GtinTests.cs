namespace DAOlicious.Domain.Tests;

/// <summary>Barcode normalisation, the same cases as <c>ingest/tests/test_products.py</c>.</summary>
public class GtinTests
{
    [Theory]
    [InlineData("4006381333931", "4006381333931")]
    [InlineData("4006 3813-3393 1", "4006381333931")]
    [InlineData("036000291452", "0036000291452")]
    [InlineData("96385074", "0000096385074")]
    [InlineData("042100005264", "0042100005264")]
    public void ValidCodes_AreNormalised(string code, string expected) =>
        Assert.Equal(expected, Gtin.Normalise(code));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("4006381333932")]
    [InlineData("12345")]
    [InlineData("40063813339310000")]
    public void InvalidCodes_AreRejected(string? code) =>
        Assert.Null(Gtin.Normalise(code));

    [Theory]
    [InlineData("04252614", "042100005264")]
    [InlineData("01234531", "012300000451")]
    [InlineData("01234543", "012340000053")]
    [InlineData("01234565", "012345000065")]
    [InlineData("96385074", "96385074")]
    [InlineData("4006381333931", "4006381333931")]
    [InlineData("0123456x", "0123456x")]
    public void UpcE_IsExpanded_AndEverythingElseKept(string code, string expected) =>
        Assert.Equal(expected, Gtin.ExpandUpcE(code));

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(99_999_999)]
    public void OwnNumber_IsAValidCode_ThatNoProductCarries(int number)
    {
        var code = Gtin.Own(number);
        Assert.Equal(code, Gtin.Normalise(code));
        Assert.True(Gtin.IsOwn(code));
        Assert.False(Gtin.IsOwn("4006381333931"));
        Assert.False(Gtin.IsOwn(null));
    }
}
