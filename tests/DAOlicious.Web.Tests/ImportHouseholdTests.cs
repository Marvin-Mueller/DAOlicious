using DAOlicious.Web.Household;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>Import jobs carry the household that started them (ADR 0036).</summary>
public sealed class ImportHouseholdTests
{
    [Fact]
    public void Enqueue_StampsTheRequestsHousehold()
    {
        var jobs = new ImportJobScheduler(TimeProvider.System, () => "abcdefghij");

        var job = jobs.EnqueueRecipe("https://example.org/recipes");

        Assert.Equal("abcdefghij", job.HouseholdId);
        Assert.True(job.IsFor("abcdefghij"));
        Assert.False(job.IsFor(HouseholdRegistry.HomeId));
    }

    [Fact]
    public void Enqueue_ForHouseholdOne_StaysWithoutHousehold()
    {
        var jobs = new ImportJobScheduler(TimeProvider.System, () => HouseholdRegistry.HomeId);

        var job = jobs.EnqueueSaveDraft("d1");

        Assert.Null(job.HouseholdId);
        Assert.True(job.IsFor(HouseholdRegistry.HomeId));
    }

    [Fact]
    public void SameLink_FromTwoHouseholds_IsTwoJobs()
    {
        // Each household gets its own membership, so one job must not stand in for the other.
        var household = HouseholdRegistry.HomeId;
        var jobs = new ImportJobScheduler(TimeProvider.System, () => household);
        var home = jobs.EnqueueRecipe("https://example.org/recipes");
        household = "abcdefghij";

        var other = jobs.EnqueueRecipe("https://example.org/recipes");

        Assert.NotEqual(home.Id, other.Id);
        Assert.Equal("abcdefghij", jobs.Find(other.Id)?.HouseholdId);
    }

    [Theory]
    [InlineData(null, new string[0])]
    [InlineData("home", new string[0])]
    [InlineData("../../etc", new string[0])]
    [InlineData("abcdefghij", new[] { "--household", "abcdefghij" })]
    public void PipelineArguments_NameOnlyAWellFormedHousehold(string? household, string[] expected)
    {
        var args = PythonRecipeImporter.BuildArgumentList("daolicious_ingest.import_recipes", "https://example.org/r", "db.sqlite", household);

        Assert.Equal(["-m", "daolicious_ingest.import_recipes", "https://example.org/r", "--db", "db.sqlite", "--translate-later", .. expected], args);
    }
}
