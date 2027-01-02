using System.Net;
using DAOlicious.Domain;
using DAOlicious.Web.Kitchens;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>The oven's mode in the steps of the cooking mode and the recipe page (docs/plans/kitchen-fit.md).</summary>
public sealed class KitchenPageTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-kitchen-page-");
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;

    private const string Cook = $"/recipe/{TestData.ValidId}/cook";
    private const string Recipe = $"/recipe/{TestData.ValidId}";

    public KitchenPageTests()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Green, []) with
        {
            Instructions = ["Backofen auf 200 °C Ober-/Unterhitze vorheizen.", "Bei 175 °C 20 Minuten backen."],
        });
        _factory = new ProfileTestFactory(_query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        _dir.Dispose();
    }

    [Fact]
    public async Task BeforeAnybodySaidIt_TheStepReadsAsWritten_AndItsTemperatureOpensBothWays()
    {
        using var client = _factory.CreateClient();

        var page = await client.GetStringAsync(new Uri(Cook, UriKind.Relative));

        Assert.Contains("popovertarget=\"oven-200-180\"", page, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"200 °C Ober-/Unterhitze\"", page, StringComparison.Ordinal);
        Assert.Contains("id=\"oven-200-180\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("oven-175", page, StringComparison.Ordinal);
        Assert.DoesNotContain("oven-chip--own", page, StringComparison.Ordinal);
        // Reading aloud takes the chip's text: the mode's word is in it, though only the number shows.
        Assert.Contains("180 °C<span class=\"visually-hidden\"> Ober-/Unterhitze</span>", page.Replace("200 °C", "180 °C", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/recipe/{0}/cook")]
    [InlineData("/recipe/{0}")]
    public async Task OnceTheHouseholdBakesWithFan_EveryPageShowsTheFanTemperature(string address)
    {
        using var client = _factory.CreateClient(new() { AllowAutoRedirect = false });
        using var said = await client.PostFormAsync(Cook, KitchenEndpoints.OvenPath, [new(KitchenEndpoints.OvenField, KitchenEndpoints.Fan), new("returnUrl", Cook + "#schritt-1")]);
        Assert.Equal(HttpStatusCode.Redirect, said.StatusCode);
        Assert.Equal(Cook + "#schritt-1", said.Headers.Location?.OriginalString);

        var page = await client.GetStringAsync(new Uri(string.Format(System.Globalization.CultureInfo.InvariantCulture, address, TestData.ValidId), UriKind.Relative));

        Assert.Contains("aria-label=\"180 °C Umluft\"", page, StringComparison.Ordinal);
        Assert.Contains("oven-chip--own", page, StringComparison.Ordinal);
        // The text shared with another household stays the recipe's own.
        Assert.DoesNotContain("aria-label=\"200 °C Ober-/Unterhitze\"", page, StringComparison.Ordinal);
        Assert.Contains("Bei 175 °C", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRecipeAsWritten_StaysAsWritten()
    {
        using var client = _factory.CreateClient();
        using var said = await client.PostFormAsync(Cook, KitchenEndpoints.OvenPath, [new(KitchenEndpoints.OvenField, KitchenEndpoints.Fan)]);

        var page = await client.GetStringAsync(new Uri(Cook + "?version=original", UriKind.Relative));

        Assert.Contains("200 °C Ober-/Unterhitze", page, StringComparison.Ordinal);
        Assert.DoesNotContain("oven-chip", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSettingsForgetTheOven()
    {
        using var client = _factory.CreateClient();
        using var said = await client.PostFormAsync(Cook, KitchenEndpoints.OvenPath, [new(KitchenEndpoints.OvenField, KitchenEndpoints.Fan)]);
        using var forgotten = await client.PostFormAsync("/profile/language", KitchenEndpoints.OvenPath, [new(KitchenEndpoints.OvenField, KitchenEndpoints.Forget), new("returnUrl", "/profile/language")]);

        var page = await client.GetStringAsync(new Uri(Recipe, UriKind.Relative));

        Assert.Contains("aria-label=\"200 °C Ober-/Unterhitze\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnknownAnswer_ChangesNothing()
    {
        using var client = _factory.CreateClient(new() { AllowAutoRedirect = false });
        using var said = await client.PostFormAsync(Cook, KitchenEndpoints.OvenPath, [new(KitchenEndpoints.OvenField, "steam"), new("returnUrl", "https://example.org/")]);

        Assert.Equal("/", said.Headers.Location?.OriginalString);
        Assert.False(File.Exists(Path.Combine(_dir, KitchenStore.FileName)));
    }
}
