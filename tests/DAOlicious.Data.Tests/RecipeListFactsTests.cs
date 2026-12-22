using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

public sealed partial class SqliteRecipeQueryTests
{
    /// <summary>
    /// The device builds its list from stored recipes (<see cref="RecipeListFacts.ListItem"/>), the server
    /// from its rows: both must show the same for every party. Scores are not on the device.
    /// </summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AStoredRecipe_GivesTheListRowOfTheServer(bool histamine, bool lactose)
    {
        IntoleranceSettings[] audience = [new(histamine, lactose, AssumeFresh: true)];

        var rows = _query.Query(new RecipeFilter(Audience: audience));

        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.Equal(
            JsonSerializer.Serialize(row with { Score = null }),
            JsonSerializer.Serialize(_query.GetById(row.Id)!.ListItem(row.AddedAt, audience))));
    }
}
