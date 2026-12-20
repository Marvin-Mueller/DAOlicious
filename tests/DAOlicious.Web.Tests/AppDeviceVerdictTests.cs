using System.Net.Http.Json;
using DAOlicious.App.Core;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Device equals server (docs/plans/native-app.md, 18c-2b): the app core reads the household
/// and the stored recipes through the app API and rates them on the device; for every party
/// its verdicts are the ones the server gives the extension for the same "Today for" key.
/// </summary>
public sealed class AppDeviceVerdictTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-appdevice-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();

    public AppDeviceVerdictTests()
    {
        _ = Directory.CreateDirectory(_dir);
        foreach (var recipe in Fixture())
        {
            _query.Setup(recipe.Id, recipe);
            _query.Items.Add(new RecipeListItem(recipe.Id, recipe.Title, recipe.SourceUrl, recipe.Verdict, false, []));
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task EveryPartyRatesTheSameOnTheDeviceAsOnTheServer()
    {
        await using var factory = new DeviceFactory(_dir, _query);
        using var http = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var parties = SeedHousehold(factory.Services.GetRequiredService<HouseholdRegistry>().Home);
        var accounts = factory.Services.GetRequiredService<AccountStore>();
        // Without an own person, so the server's extension route and the device fall back alike.
        Assert.True(accounts.TryCreate(new Account { Id = "a1", Name = "Alex", SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch }));
        var device = new AppApiClient(http) { Token = accounts.CreateDeviceToken("a1", "iPhone")!.Value.Token };

        var household = new DeviceHousehold(await device.HouseholdAsync());
        var stored = new List<RecipeDetail>();
        foreach (var summary in (await device.RecipesAsync()).Recipes)
        {
            stored.Add(Assert.IsType<RecipeDetail>(await device.RecipeAsync(summary.Id)));
        }

        Assert.Equal(Fixture().Count, stored.Count);
        var seen = new HashSet<Verdict>();
        foreach (var party in parties)
        {
            var server = await ServerVerdictsAsync(http, party, [.. stored.Select(r => r.Id)]);
            foreach (var recipe in stored)
            {
                var onDevice = household.VerdictFor(recipe, party);
                Assert.True(server[recipe.Id] == onDevice, $"{recipe.Id} for '{party}': server {server[recipe.Id]}, device {onDevice}");
                _ = seen.Add(onDevice);
            }
        }

        // The fixture covers all three lights, so the comparison is not trivially green.
        Assert.Equal([Verdict.Green, Verdict.Yellow, Verdict.Red], seen.Order());
    }

    /// <summary>Three people with different needs, a guest and a default group; returns the "Today for" keys to compare.</summary>
    private static string[] SeedHousehold(HouseholdStores home)
    {
        foreach (var existing in home.People.GetAll())
        {
            _ = home.People.Delete(existing.Id);
        }

        var histamine = new IntoleranceSettings(HistamineActive: true, LactoseActive: false, AssumeFresh: true);
        var lactose = new IntoleranceSettings(HistamineActive: false, LactoseActive: true, AssumeFresh: true);
        var gluten = new IntoleranceSettings(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: FoodTraits.Gluten);
        var luca = home.People.Save(null, "Luca", histamine).Id;
        var robin = home.People.Save(null, "Robin", lactose).Id;
        var kim = home.People.Save(null, "Kim", gluten).Id;
        var guest = home.People.SaveGuest(null, "Gast", histamine, [], new GuestVisit("inv-1", new DateOnly(2026, 12, 24)))!.Id;
        var couple = home.Groups.Save(null, "Paar", [luca, robin], isDefault: true).Id;

        return ["", "alle", couple, luca, robin, kim, $"{robin},{kim}", $"{kim},{guest}", "unbekannt"];
    }

    private static async Task<Dictionary<string, Verdict>> ServerVerdictsAsync(HttpClient http, string party, string[] ids)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch?profile=" + Uri.EscapeDataString(party))
        {
            Content = JsonContent.Create(new { ids }),
        };
        request.Headers.Add("X-DAO-Token", TestData.ApiToken);
        using var response = await http.SendAsync(request);
        _ = response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadFromJsonAsync<BatchAnswer>(Web.Api.AppApiContract.JsonOptions);
        return new Dictionary<string, Verdict>(answer!.Verdicts, StringComparer.Ordinal);
    }

    private static List<RecipeDetail> Fixture() =>
    [
        Recipe("chefkoch-101", "Reis"),
        Recipe("chefkoch-102", "Salat mit Tomate", Flag("Tomate", "garnish", histamine: "Avoid")),
        Recipe("chefkoch-103", "Shakshuka", Flag("Tomate", "defining", histamine: "Avoid")),
        Recipe(
            "chefkoch-104",
            "Rahmsauce",
            Flag("Rahm", "defining", lactose: "High") with
            {
                SuggestedSubstitution = new SubstitutionDto("laktosefreier Rahm", "Any", "Equivalent", ""),
            }),
        Recipe("chefkoch-105", "Brot", Flag("Weizenmehl", "defining", contains: ["Gluten"])),
        Recipe("chefkoch-106", "Pasta", Flag("Pfeffer", "seasoning") with { Gap = "unknown" }, Flag("Parmesan", "garnish", lactose: "Low")),
    ];

    private static RecipeDetail Recipe(string id, string title, params FlaggedIngredientDto[] flags) =>
        new(id, title, $"https://www.chefkoch.de/rezepte/{id[9..]}/x.html", Verdict.Green, HasUnfixableCore: false, Ingredients: [], Flags: flags, Instructions: []);

    private static FlaggedIngredientDto Flag(string name, string role, string histamine = "Compatible", string lactose = "None", IReadOnlyList<string>? contains = null) =>
        new(name, role, histamine, [], FreshnessDependent: false, Lactose: lactose, SuggestedSubstitution: null, Contains: contains);

    private sealed record BatchAnswer(Dictionary<string, Verdict> Verdicts);

    private sealed class DeviceFactory(string dir, IRecipeQuery query) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"))
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .UseSetting("Daolicious:Api:Token", TestData.ApiToken)
                .ConfigureServices(services =>
                {
                    _ = services.RemoveAll<IRecipeQuery>();
                    _ = services.AddSingleton(query);
                });
    }
}
