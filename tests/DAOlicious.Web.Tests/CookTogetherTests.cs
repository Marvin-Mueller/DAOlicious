using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Two people cook one recipe on two phones (docs/features/cooking-together.md): the store, the posts and the page.</summary>
public sealed class CookTogetherTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 18, 0, 0, TimeSpan.Zero);
    private const string Cook = $"/recipe/{TestData.ValidId}/cook";

    private readonly TestDataDir _dir = new("dao-pair-");
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly CookTogetherStore _store;
    private readonly string _first;
    private readonly string _second;

    public CookTogetherTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Green, []) with
        {
            Instructions = ["Zwiebel w\u00fcrfeln.", "Die Zwiebel in \u00d6l and\u00fcnsten.", "Anrichten."],
        });
        var profiles = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _first = profiles.Save(null, "Alex", IntoleranceSettings.Default).Id;
        _second = profiles.Save(null, "Robin", IntoleranceSettings.Default).Id;

        _store = new CookTogetherStore(new HouseholdFolder(_dir));
        _factory = new ProfileTestFactory(_query, profiles);
        _app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(_store)));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _app.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    private CookTogether Cooking(DateTimeOffset at, int screens = 3) =>
        new(at, TestData.ValidId, false, null, ContentLanguage.Original, "alle", 0, [_first, _second], [.. Enumerable.Range(0, screens).Select(i => i % 2)], []);

    private HttpClient Phone() => _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static Task<HttpResponseMessage> Start(HttpClient phone, string stove, string beside) =>
        phone.PostFormAsync(Cook, CookTogetherEndpoints.Path, [new("recipeId", TestData.ValidId), new("owners", "101"), new("stove", stove), new("beside", beside)]);

    [Fact]
    public void Taps_are_states_so_a_repeated_one_changes_nothing()
    {
        var cooking = Cooking(Now);
        _store.Start(cooking);

        _store.Mark(cooking.Id, 2, true, Now);
        _store.Mark(cooking.Id, 2, true, Now);
        Assert.Equal([2], _store.Running(Now)!.Done);

        _store.Mark(cooking.Id, 2, false, Now);
        _store.Mark(cooking.Id, 9, true, Now);
        Assert.Empty(_store.Running(Now)!.Done);
    }

    [Fact]
    public void A_done_step_stays_with_whoever_did_it()
    {
        var cooking = Cooking(Now);
        _store.Start(cooking);
        _store.Mark(cooking.Id, 1, true, Now);

        _store.Give(cooking.Id, 1, 1, Now);
        _store.Give(cooking.Id, 3, 1, Now);
        _store.Give(cooking.Id, 2, 5, Now);

        Assert.Equal([0, 1, 1], _store.Running(Now)!.Owners);
    }

    [Fact]
    public void The_last_step_the_end_and_six_hours_each_end_it()
    {
        var cooking = Cooking(Now, screens: 2);
        _store.Start(cooking);
        _store.Mark(cooking.Id, 1, true, Now);
        _store.Mark(cooking.Id, 2, true, Now);
        Assert.Null(_store.Running(Now));

        _store.Start(cooking);
        _store.End(cooking.Id, Now);
        Assert.Null(_store.Running(Now));

        _store.Start(cooking);
        Assert.NotNull(_store.Running(Now + CookTogetherStore.Lifetime - TimeSpan.FromMinutes(1)));
        Assert.Null(_store.Running(Now + CookTogetherStore.Lifetime));
    }

    [Fact]
    public void A_late_tap_of_an_earlier_cooking_does_not_touch_the_new_one()
    {
        var old = Cooking(Now);
        _store.Start(old);
        _store.Start(Cooking(Now.AddMinutes(5)));

        _store.Mark(old.Id, 1, true, Now.AddMinutes(6));
        _store.End(old.Id, Now.AddMinutes(6));

        Assert.Empty(_store.Running(Now.AddMinutes(6))!.Done);
    }

    [Theory]
    [InlineData("0110", true)]
    [InlineData("0", false)]
    [InlineData("0120", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_a_division_between_two_is_stored(string? digits, bool valid) =>
        Assert.Equal(valid, CookTogetherEndpoints.ParseOwners(digits) is not null);

    [Fact]
    public async Task Both_phones_see_the_same_cooking_each_with_its_own_person()
    {
        using var first = Phone();
        using var second = Phone();
        using var started = await Start(first, _first, _second);
        Assert.StartsWith(Cook, started.Headers.Location!.OriginalString, StringComparison.Ordinal);

        // Nobody is signed in: each phone is asked once.
        Assert.Contains("data-together-ask", await first.GetStringAsync(new Uri(Cook, UriKind.Relative)), StringComparison.Ordinal);
        using var a = await first.PostFormAsync(Cook, CookTogetherEndpoints.MePath, [new("person", _first)]);
        using var b = await second.PostFormAsync(Cook, CookTogetherEndpoints.MePath, [new("person", _second)]);

        Assert.Contains("\"me\":0", await PageOf(first), StringComparison.Ordinal);
        Assert.Contains("\"me\":1", await PageOf(second), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_state_is_there_only_while_two_cook()
    {
        using var phone = Phone();
        using var none = await phone.GetAsync(new Uri(CookTogetherEndpoints.Path, UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);

        using var started = await Start(phone, _first, _second);
        var id = _store.Running(TimeProvider.System.GetUtcNow())!.Id;
        using var done = await phone.PostFormAsync(Cook, CookTogetherEndpoints.DonePath, [new("id", id), new("screen", "1"), new("done", "1")]);

        Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        Assert.Contains("\"done\":[1]", await phone.GetStringAsync(new Uri(CookTogetherEndpoints.Path, UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_person_cannot_take_both_parts()
    {
        using var phone = Phone();
        using var started = await Start(phone, _second, _second);

        Assert.Equal(_second, _store.Running(TimeProvider.System.GetUtcNow())!.People[0]);
        Assert.NotEqual(_second, _store.Running(TimeProvider.System.GetUtcNow())!.People[1]);
    }

    [Fact]
    public async Task A_cooking_that_no_longer_fits_the_steps_leaves_the_page_alone()
    {
        using var phone = Phone();
        _store.Start(Cooking(TimeProvider.System.GetUtcNow(), screens: 7));

        var html = await PageOf(phone);
        Assert.Contains("data-together-start", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-together-ask", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("?original=1", false)]
    [InlineData("", true)]
    public async Task One_that_no_longer_fits_does_not_change_which_text_this_phone_shows(string query, bool original)
    {
        _store.Start(Cooking(TimeProvider.System.GetUtcNow(), screens: 7) with { Original = original });
        using var phone = Phone();

        var html = await phone.GetStringAsync(new Uri(Cook + query, UriKind.Relative));

        Assert.Equal(!original, html.Contains("name=\"original\" value=\"1\"", StringComparison.Ordinal));
        Assert.Equal(!original, _query.LastLanguage == ContentLanguage.Original);
    }

    [Fact]
    public async Task The_recipe_list_leads_the_second_phone_there()
    {
        using var phone = Phone();
        Assert.DoesNotContain("cook-join", await phone.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);

        using var started = await Start(phone, _first, _second);

        Assert.Contains("cook-join", await phone.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);
    }

    private static async Task<string> PageOf(HttpClient phone) =>
        WebUtility.HtmlDecode(await phone.GetStringAsync(new Uri(Cook, UriKind.Relative)));
}
