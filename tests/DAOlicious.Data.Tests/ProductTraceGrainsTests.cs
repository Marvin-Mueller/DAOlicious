using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>The grains the ingest stores next to "Gluten" (ADR 0032 item 6) reach the rule.</summary>
public class ProductTraceGrainsTests
{
    [Theory]
    [InlineData("Gluten", GlutenGrains.None)]
    [InlineData("Gluten,Rye", GlutenGrains.Rye)]
    [InlineData("Barley,Gluten,Oats", GlutenGrains.Barley | GlutenGrains.Oats)]
    [InlineData("Gluten,None,7,Spelt", GlutenGrains.None)]
    public void StoredNames_BecomeGrains(string traces, GlutenGrains grains)
    {
        var product = new ProductReadModel(
            "2000000000022", "Reis", "", "", ProductState.Ok, [], [], [], traces?.Split(',') ?? [], false, null, DateTimeOffset.UnixEpoch);

        Assert.Equal(FoodTraits.Gluten, product.Facts.Traces);
        Assert.Equal(grains, product.Facts.TraceGrains);
    }
}
