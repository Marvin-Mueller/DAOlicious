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
}
