using DAOlicious.Web.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DAOlicious.Web.Tests;

/// <summary>The schema rule: only a recipe DB newer than the app is flagged.</summary>
public sealed class SchemaHealthCheckTests
{
    [Theory]
    [InlineData(null, 1, HealthStatus.Healthy)]
    [InlineData(0, 1, HealthStatus.Healthy)]
    [InlineData(1, 1, HealthStatus.Healthy)]
    [InlineData(2, 1, HealthStatus.Degraded)]
    public void Judge_FlagsOnlyANewerFile(int? db, int app, HealthStatus expected) =>
        Assert.Equal(expected, SchemaHealthCheck.Judge(db, app).Status);

    [Fact]
    public void Judge_SaysWhichVersionsDiffer()
    {
        var result = SchemaHealthCheck.Judge(3, 1);

        Assert.Contains("schema 3", result.Description, StringComparison.Ordinal);
        Assert.Contains("(1)", result.Description, StringComparison.Ordinal);
    }
}
