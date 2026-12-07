using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>The recipe page says everything once: who it is rated for, and the total time.</summary>
public sealed class RecipePageDuplicatesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-dupes-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileStore _people;
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public RecipePageDuplicatesTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        var query = new FakeRecipeQuery();
        query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow, ["Tomate"]) with
        {
            PrepTimeMinutes = 15,
            CookTimeMinutes = 30,
            TotalTimeMinutes = 45,
        });
        query.Setup("nur-gesamt", TestData.MakeDetail("nur-gesamt", Verdict.Green) with { TotalTimeMinutes = 20 });
        _factory = new ProfileTestFactory(query, _people);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private Task<string> PageAsync(string id) =>
        _client.GetStringAsync(new Uri($"/recipe/{id}", UriKind.Relative));

    [Fact]
    public async Task OnePerson_SaysWhoItIsRatedFor()
    {
        var html = await PageAsync(TestData.ValidId);

        Assert.Contains("Bewertet für:", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/profile#bewertung\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SeveralPeople_LeaveItToTheChips_ButKeepTheInfoLink()
    {
        _ = _people.Save(null, "Nur Laktose", new IntoleranceSettings(false, true, true));

        var html = await PageAsync(TestData.ValidId);

        Assert.DoesNotContain("Bewertet für:", html, StringComparison.Ordinal);
        Assert.Contains("Heute für", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/profile#bewertung\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TotalTime_StandsOnlyInTheHeader()
    {
        var html = await PageAsync(TestData.ValidId);

        Assert.Contains("<dt>Arbeitszeit</dt>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<dt>Gesamt</dt>", html, StringComparison.Ordinal);
        Assert.Contains("class=\"recipe__meta\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyATotal_ShowsNoTimesList()
    {
        var html = await PageAsync("nur-gesamt");

        Assert.DoesNotContain("class=\"times\"", html, StringComparison.Ordinal);
        Assert.Contains("class=\"recipe__meta\"", html, StringComparison.Ordinal);
    }
}
