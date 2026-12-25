using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Guest links of a further household, opened by someone who is not signed in to it (ADR 0036, decision 6).</summary>
public sealed class GuestHouseholdTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-guest-household-");
    private readonly HostedFactory _factory;
    private readonly HttpClient _client;
    private readonly HouseholdRegistry _registry;
    private readonly HouseholdStores _other;

    public GuestHouseholdTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _factory = new HostedFactory(_dir);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        _registry = _factory.Services.GetRequiredService<HouseholdRegistry>();
        _other = _registry.Find(_registry.Index!.Create("Zweiter").Id)!;
        _ = _registry.Home.People.Save(null, "Luca", IntoleranceSettings.Default);
        _ = _other.People.Save(null, "Robin", IntoleranceSettings.Default);
    }

    private static DateOnly Tomorrow => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AGuest_AnswersChangesAndWithdraws_InTheHouseholdThatInvited(bool further)
    {
        var (host, stranger) = further ? (_other, _registry.Home) : (_registry.Home, _other);
        var (invite, token) = host.GuestInvites.Open(Tomorrow, MealSlot.Dinner, "Alex", "de");
        Assert.True(host.MealPlan.Add(Tomorrow, MealSlot.Dinner, "r1", "Eintopf", "", Tomorrow));
        var page = GuestEndpoints.PageUrl(token);

        Assert.Contains("Alex", await _client.GetStringAsync(new Uri(page, UriKind.Relative)), StringComparison.Ordinal);

        using (var answer = await _client.PostFormAsync(page, page, Answer("Kim")))
        {
            Assert.EndsWith("thanks=1", answer.Headers.Location?.ToString(), StringComparison.Ordinal);
        }

        var guest = Assert.Single(host.People.GetAll(), p => p.Guest is not null);
        Assert.Equal((invite.Id, "Kim"), (guest.Guest!.InviteId, guest.Name));
        Assert.Contains(guest.Id, Assert.Single(host.MealPlan.GetAll()).AudienceKey, StringComparison.Ordinal);

        using (var change = await _client.PostFormAsync(page + "?edit=1", page, Answer("Kim B.")))
        {
            Assert.Equal(HttpStatusCode.Redirect, change.StatusCode);
        }

        Assert.Equal("Kim B.", Assert.Single(host.People.GetAll(), p => p.Guest is not null).Name);

        using (var withdraw = await _client.PostFormAsync(page, page + "/withdraw", []))
        {
            Assert.EndsWith("back=1", withdraw.Headers.Location?.ToString(), StringComparison.Ordinal);
        }

        Assert.DoesNotContain(host.People.GetAll(), p => p.Guest is not null);
        Assert.DoesNotContain(stranger.People.GetAll(), p => p.Guest is not null);
        Assert.Empty(stranger.GuestInvites.GetAll());
    }

    [Fact]
    public async Task AGuest_SeesTheVoteOfTheHouseholdThatInvited()
    {
        var (_, token) = _other.GuestInvites.Open(Tomorrow, MealSlot.Dinner, "Alex", "de");
        var page = GuestEndpoints.PageUrl(token);
        using (var answer = await _client.PostFormAsync(page, page, Answer("Kim")))
        {
            Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var vote = _other.Votes.Start(Tomorrow, MealSlot.Dinner, "alle", ["r1", "r2"], null, DateTimeOffset.UtcNow, today);

        Assert.Contains("data-testid=\"guest-vote\"", await _client.GetStringAsync(new Uri(page, UriKind.Relative)), StringComparison.Ordinal);

        // This test has no recipes, so the ballot reaches the vote but no dish can take it.
        using var ballot = await _client.PostFormAsync(page, page + "/vote", [new("voteId", vote.Id), new("recipeId", "r1")]);
        Assert.EndsWith("=" + VoteEndpoints.NotCast, ballot.Headers.Location?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnOldLink_StillLeadsToItsHousehold_AndAnUnknownOneToNone()
    {
        var (_, old) = _other.GuestInvites.Open(Tomorrow, MealSlot.Dinner, "Alex", "de");
        var (_, current) = _other.GuestInvites.Open(Tomorrow, MealSlot.Dinner, "Alex", "de");

        Assert.Same(_other, _registry.OwnerOfGuestLink(old));
        Assert.Same(_other, _registry.OwnerOfGuestLink(current));
        Assert.Null(_registry.OwnerOfGuestLink("nope"));
        Assert.Null(_registry.OwnerOfGuestLink(null));
    }

    [Fact]
    public void TheDemoHousehold_AnswersForItsOwnLinks()
    {
        var demo = new HouseholdStores(
            HouseholdRegistry.DemoId, new HouseholdFolder(AgentDemoHousehold.DirectoryOf(_registry.Home.Folder)), TimeProvider.System);
        _registry.UseDemo(demo);
        var (_, token) = demo.GuestInvites.Open(Tomorrow, MealSlot.Dinner, "Alex", "de");

        Assert.Same(demo, _registry.OwnerOfGuestLink(token));
    }

    [Fact]
    public async Task AfterTheGuestRoute_TheRequestIsBackInItsOwnHousehold()
    {
        var context = new DefaultHttpContext();
        HouseholdRegistry.Pin(context, _registry.Home);
        HouseholdStores? during = null;

        await HouseholdRegistry.RunAsAsync(context, _other, c =>
        {
            during = _registry.For(c);
            return Task.CompletedTask;
        });
        Assert.Same(_other, during);
        Assert.Same(_registry.Home, _registry.For(context));

        var fresh = new DefaultHttpContext { RequestServices = _factory.Services };
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            HouseholdRegistry.RunAsAsync(fresh, _other, _ => throw new InvalidOperationException("broken form")));
        Assert.Same(_registry.Home, _registry.For(fresh));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AfterARestart_PastGuestsAreGoneFromTheFiles_InEveryHousehold(bool further)
    {
        var host = further ? _other : _registry.Home;
        AddGuest(host, "Coming Guest", Tomorrow);
        // Last, because saving anyone else already drops past guests.
        AddGuest(host, "Past Guest", Tomorrow.AddDays(-4));
        Assert.Contains("Past Guest", File.ReadAllText(host.People.FilePath), StringComparison.Ordinal);

        using (var restarted = new HostedFactory(_dir))
        {
            _ = restarted.Services;
        }

        // The files, because the store hides past guests from every reader before they are deleted.
        var people = File.ReadAllText(host.People.FilePath);
        Assert.DoesNotContain("Past Guest", people, StringComparison.Ordinal);
        Assert.Contains("Coming Guest", people, StringComparison.Ordinal);
        Assert.Equal(Tomorrow, Assert.Single(host.GuestInvites.GetAll()).Day);
    }

    private static void AddGuest(HouseholdStores host, string name, DateOnly day)
    {
        var (invite, _) = host.GuestInvites.Open(day, MealSlot.Dinner, "Alex", "de");
        Assert.NotNull(host.People.SaveGuest(null, name, IntoleranceSettings.Default, [], new GuestVisit(invite.Id, day)));
    }

    private static KeyValuePair<string, string>[] Answer(string name) =>
        [new("name", name), new("consent", "true"), new("histamine", "true")];

    private sealed class HostedFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
