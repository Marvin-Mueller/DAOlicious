using System.Net;
using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Going on with a cooking on another device (docs/features/cooking-on-another-device.md): the store, the posts and the pages.</summary>
public sealed class CookNowTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 18, 0, 0, TimeSpan.Zero);
    private const string Cook = $"/recipe/{TestData.ValidId}/cook";

    private readonly TestDataDir _dir = new("dao-move-");
    private readonly FakeRecipeQuery _query = new();
    private readonly HouseholdFolder _folder;
    private readonly ProfileTestFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly CookNowStore _store;
    private readonly CookTogetherStore _together;
    private readonly string _first;
    private readonly string _second;

    public CookNowTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Green, []) with
        {
            Instructions = ["Zwiebel w\u00fcrfeln.", "Die Zwiebel in \u00d6l and\u00fcnsten.", "Anrichten."],
        });
        var profiles = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _first = profiles.Save(null, "Alex", IntoleranceSettings.Default).Id;
        _second = profiles.Save(null, "Robin", IntoleranceSettings.Default).Id;
        _folder = new HouseholdFolder(_dir);
        _store = new CookNowStore(_folder);
        _together = new CookTogetherStore(_folder);
        _factory = new ProfileTestFactory(_query, profiles);
        _app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(_store).AddSingleton(_together)));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _app.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    private static CookPlace At(int screen, params CookTimer[] timers) => new(screen, screen, timers, []);

    private static CookTimer Timer(DateTimeOffset end, bool rung = false) =>
        new("t1", "Reis", end.AddMinutes(-10).ToUnixTimeMilliseconds(), end.ToUnixTimeMilliseconds(), rung, Cook);

    private CookNow Cooking(string id = "c1", string device = "phone") =>
        new(id, TestData.ValidId, false, null, "alle", 0, _first, device, CookDevice.Phone, true, [], At(2), Now);

    private HttpClient Device() => _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<JsonElement> Tell(HttpClient device, int screen, string id = "", string timers = "[]")
    {
        using var answer = await device.PostFormAsync(Cook, CookNowEndpoints.Path,
            [new("recipeId", TestData.ValidId), new("id", id), new("screen", $"{screen}"), new("step", $"{screen}"), new("kind", "phone"), new("timers", timers), new("checks", "[\"1\"]")]);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return JsonElement.Parse(await answer.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> Take(HttpClient device, string id) =>
        device.PostFormAsync(Cook, CookNowEndpoints.TakePath, [new("id", id), new("kind", "tablet")]);

    private static string TimerJson(string url, long until) =>
        $$"""{"id":"t","label":"Reis","start":1,"end":{{until}},"rung":false,"url":"{{url}}"}""";

    private static Task<string> Page(HttpClient device, string address = Cook) => device.GetStringAsync(new Uri(address, UriKind.Relative));

    [Fact]
    public void A_turned_step_is_kept_without_refreshing_every_open_page()
    {
        _ = _store.Start(Cooking(), Now);
        var before = _folder.Stamp.Version;

        Assert.Equal(3, _store.Keep("c1", "phone", At(3), Now)!.Place.Screen);
        Assert.Equal(before, _folder.Stamp.Version);

        _ = _store.Take("c1", "tablet", CookDevice.Tablet, null, Now);
        Assert.NotEqual(before, _folder.Stamp.Version);
    }

    [Fact]
    public void The_device_before_changes_nothing_and_learns_when_the_new_one_has_the_timers()
    {
        _ = _store.Start(Cooking(), Now);
        _ = _store.Take("c1", "tablet", CookDevice.Tablet, null, Now);

        var late = _store.Keep("c1", "phone", At(1), Now)!;
        Assert.Equal(("tablet", false, 2), (late.Device, late.Held, late.Place.Screen));

        _ = _store.Keep("c1", "tablet", At(2), Now);
        Assert.True(_store.Keep("c1", "phone", At(1), Now)!.Held);
        _store.End("c1", "phone", Now);
        _ = Assert.Single(_store.Running(Now));
    }

    [Fact]
    public void Going_back_to_the_first_device_makes_it_the_one_that_cooks()
    {
        _ = _store.Start(Cooking(), Now);
        _ = _store.Take("c1", "tablet", CookDevice.Tablet, null, Now);
        var back = _store.Take("c1", "phone", CookDevice.Phone, null, Now)!;

        Assert.Equal("phone", back.Device);
        Assert.Equal(["tablet"], back.Before);
    }

    [Fact]
    public void A_forgotten_cooking_ends_by_itself_but_not_while_its_timer_runs()
    {
        _ = _store.Start(Cooking(), Now);
        Assert.NotEmpty(_store.Running(Now + CookNowStore.Lifetime - TimeSpan.FromMinutes(1)));
        Assert.Empty(_store.Running(Now + CookNowStore.Lifetime));

        _ = _store.Start(Cooking() with { Place = At(2, Timer(Now.AddHours(3))) }, Now);
        Assert.NotEmpty(_store.Running(Now.AddHours(4)));
        Assert.Empty(_store.Running(Now.AddHours(5)));
    }

    [Fact]
    public void Only_timers_of_the_recipes_own_pages_are_kept()
    {
        var end = Now.AddMinutes(5).ToUnixTimeMilliseconds();

        Assert.Equal(Cook, Assert.Single(CookNowEndpoints.Timers(
            $"[{TimerJson(Cook, end)},{TimerJson("https://example.org/", end)},{TimerJson("/recipe/other/cook", end)},{TimerJson(Cook, Now.AddDays(3).ToUnixTimeMilliseconds())},null]", TestData.ValidId, Now)).Url);
        Assert.Empty(CookNowEndpoints.Timers("no json", TestData.ValidId, Now));
    }

    [Fact]
    public async Task Another_device_goes_on_at_the_same_step_with_the_timers()
    {
        using var phone = Device();
        using var tablet = Device();
        var end = DateTimeOffset.UtcNow.AddMinutes(9).ToUnixTimeMilliseconds();
        var id = (await Tell(phone, 2, timers: $"[{TimerJson(Cook, end)}]")).GetProperty("id").GetString()!;
        Assert.Contains("data-cook-take", await Page(tablet, "/"), StringComparison.Ordinal);
        Assert.Contains("data-cook-take", await Page(tablet), StringComparison.Ordinal);

        using var taken = await Take(tablet, id);
        Assert.Equal($"{Cook}#schritt-2", taken.Headers.Location!.OriginalString);

        var state = JsonElement.Parse(await Page(tablet, CookNowEndpoints.Path))[0];
        Assert.True(state.GetProperty("here").GetBoolean());
        Assert.False(state.GetProperty("held").GetBoolean());
        Assert.Equal(end, state.GetProperty("place").GetProperty("timers")[0].GetProperty("end").GetInt64());
        Assert.DoesNotContain("data-cook-take", await Page(tablet), StringComparison.Ordinal);

        // The phone lets go: the way back in place of the steps.
        Assert.False((await Tell(phone, 3, id)).GetProperty("here").GetBoolean());
        var standby = await Page(phone);
        Assert.Contains("data-cook-away", standby, StringComparison.Ordinal);
        Assert.DoesNotContain("data-step", standby, StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_that_missed_the_move_does_not_begin_anew()
    {
        _ = _store.Start(Cooking() with { Place = At(2, Timer(Now.AddMinutes(9))) }, Now);
        _ = _store.Take("c1", "tablet", CookDevice.Tablet, _second, Now);

        var told = _store.Start(Cooking("c2", "tablet") with { Place = At(1) }, Now);

        Assert.Equal("c1", told.Id);
        Assert.False(told.Held);
        Assert.Equal(_second, told.Person);
        _ = Assert.Single(Assert.Single(_store.Running(Now)).Place.Timers);
    }

    [Fact]
    public async Task The_page_without_steps_is_not_kept_for_offline()
    {
        using var phone = Device();
        using var tablet = Device();
        var id = (await Tell(phone, 2)).GetProperty("id").GetString()!;
        using (var steps = await phone.GetAsync(new Uri(Cook, UriKind.Relative)))
        {
            Assert.False(steps.Headers.Contains(OneTimeSecret.OnceHeader));
        }

        using var taken = await Take(tablet, id);

        using var standby = await phone.GetAsync(new Uri(Cook, UriKind.Relative));
        Assert.True(standby.Headers.Contains(OneTimeSecret.OnceHeader));
    }

    [Fact]
    public async Task The_device_that_cooks_gets_a_link_back_to_its_step()
    {
        using var phone = Device();
        _ = await Tell(phone, 2);

        var start = await Page(phone, "/");

        Assert.Contains($"href=\"{Cook}#schritt-2\"", start, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cook-take", start, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_same_people_eat_on_the_new_device()
    {
        _ = _store.Start(Cooking() with { Party = _second, Guests = 2, Place = At(1), SeenAt = DateTimeOffset.UtcNow }, DateTimeOffset.UtcNow);
        using var tablet = Device();

        using var taken = await Take(tablet, "c1");

        var cookies = string.Join('\n', taken.Headers.GetValues("Set-Cookie"));
        Assert.Contains($"{AudienceResolver.CookieName}={_second}", cookies, StringComparison.Ordinal);
        Assert.Contains($"{AudienceResolver.GuestCookieName}=2", cookies, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_start_page_offers_only_what_was_cooked_last()
    {
        var now = DateTimeOffset.UtcNow;
        _ = _store.Start(Cooking() with { Id = "newer", Device = "one", SeenAt = now }, now);
        _ = _store.Start(Cooking() with { Id = "older", Device = "two", SeenAt = now.AddMinutes(-20) }, now);
        using var tablet = Device();

        var page = await Page(tablet, "/");

        Assert.Equal(2, page.Split("data-cook-take").Length);
        Assert.Contains("value=\"newer\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cooking_that_is_over_leads_to_the_start_page()
    {
        using var tablet = Device();
        using var taken = await Take(tablet, "gone");
        Assert.Equal("/", taken.Headers.Location!.OriginalString);
        Assert.DoesNotContain("data-cook-take", await Page(tablet, "/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_late_word_does_not_begin_a_finished_cooking_again()
    {
        using var phone = Device();
        var id = (await Tell(phone, 1)).GetProperty("id").GetString()!;
        using var ended = await phone.PostFormAsync(Cook, CookNowEndpoints.EndPath, [new("id", id)]);

        using var late = await phone.PostFormAsync(Cook, CookNowEndpoints.Path, [new("recipeId", TestData.ValidId), new("id", id), new("screen", "3")]);

        Assert.Equal(HttpStatusCode.Gone, late.StatusCode);
        Assert.Empty(_store.Running(DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task Joining_the_cook_keeps_their_people_and_their_done_steps()
    {
        _ = _store.Start(Cooking() with { Party = _second, Place = At(2), SeenAt = DateTimeOffset.UtcNow }, DateTimeOffset.UtcNow);
        using var other = Device();
        Assert.Contains("name=\"steps\" value=\"1,2,3\"", await Page(other), StringComparison.Ordinal);

        using var started = await other.PostFormAsync(Cook, CookTogetherEndpoints.Path,
            [new("recipeId", TestData.ValidId), new("owners", "010"), new("stove", _first), new("beside", _second), new("with", "c1"), new("steps", "1,2,3")]);

        var together = _together.Running(DateTimeOffset.UtcNow)!;
        Assert.Equal(_second, together.Party);
        Assert.Equal([1], together.Done);
        Assert.Empty(_store.Running(DateTimeOffset.UtcNow));
    }
}
