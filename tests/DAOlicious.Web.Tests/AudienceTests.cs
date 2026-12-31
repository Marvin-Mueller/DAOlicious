using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Helpers for building an <see cref="AudienceResolver"/> in tests.</summary>
internal static class AudienceTestData
{
    public static AudienceResolver Resolver(ProfileStore people, GroupStore groups, DateTimeOffset? now = null) =>
        new(people, groups, new FixedTime(now ?? DateTimeOffset.UtcNow), AudienceZone.Find("Europe/Zurich"));

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}

/// <summary>Unit tests: groups, today's selection, labels, nightly reset.</summary>
public sealed class AudienceResolverTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-audience-");
    private readonly ProfileStore _people;
    private readonly GroupStore _groups;
    private readonly AudienceResolver _resolver;
    private readonly PersonProfile _luca;
    private readonly PersonProfile _robin;
    private readonly PersonProfile _guest;

    public AudienceResolverTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        _resolver = AudienceTestData.Resolver(_people, _groups);
        _luca = _people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        _guest = _people.Save(null, "Gast", new IntoleranceSettings(false, false, true));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void NoChoice_NoDefaultGroup_IsEveryone()
    {
        var audience = _resolver.Resolve((string?)null);

        Assert.True(audience.IsEveryone);
        Assert.Equal("Alle zusammen", audience.Label.ToString());
        Assert.Equal(AudienceResolver.AllKey, audience.Key);
    }

    [Fact]
    public void NoChoice_UsesDefaultGroup()
    {
        var household = _groups.Save(null, "Haushalt", [_luca.Id, _robin.Id], isDefault: true);

        var audience = _resolver.Resolve((string?)null);

        Assert.Equal(household.Id, audience.Key);
        Assert.Equal(household.Id, audience.GroupId);
        Assert.Equal("Haushalt", audience.Label.ToString());
        Assert.Equal(["Luca", "Robin"], audience.People.Select(p => p.Name));
    }

    [Fact]
    public void UnknownIds_FallBackToDefaultGroup()
    {
        _ = _groups.Save(null, "Haushalt", [_robin.Id], isDefault: true);

        Assert.Equal("Robin", Assert.Single(_resolver.Resolve("weg,auch-weg").People).Name);
    }

    [Fact]
    public void AdHocSelection_MatchingAGroup_IsShownUnderItsName()
    {
        _ = _groups.Save(null, "Haushalt", [_robin.Id, _luca.Id], isDefault: false);

        var audience = _resolver.Resolve($"{_robin.Id},{_luca.Id}");

        Assert.Equal("Haushalt", audience.Label.ToString());
        Assert.Equal($"{_luca.Id},{_robin.Id}", audience.Key); // canonical: display order
    }

    [Fact]
    public void AdHocSelection_WithoutGroup_JoinsNames()
    {
        Assert.Equal("Luca und Gast", _resolver.Resolve($"{_guest.Id},{_luca.Id}").Label.ToString());
        Assert.Equal("A, B und C", DAOlicious.Web.Localization.TextRef.List(["A", "B", "C"]).ToString());
    }

    [Fact]
    public void Toggle_AddsAndRemoves_ButNeverEmpties()
    {
        var onlyRobin = _resolver.Resolve(_robin.Id);

        var withGuest = _resolver.Resolve(_resolver.Toggle(onlyRobin, _guest.Id));
        Assert.Equal(["Robin", "Gast"], withGuest.People.Select(p => p.Name));

        var backToRobin = _resolver.Resolve(_resolver.Toggle(withGuest, _guest.Id));
        Assert.Equal("Robin", Assert.Single(backToRobin.People).Name);

        Assert.Equal(onlyRobin.Key, _resolver.Toggle(onlyRobin, _robin.Id));
        Assert.Equal(onlyRobin.Key, _resolver.Toggle(onlyRobin, "unbekannt"));
    }

    [Fact]
    public void Toggle_FromGroup_StartsFromItsMembers()
    {
        var household = _groups.Save(null, "Haushalt", [_luca.Id, _robin.Id], isDefault: true);

        var key = _resolver.Toggle(_resolver.Resolve(household.Id), _luca.Id);

        Assert.Equal(_robin.Id, key); // Luca is not eating today
    }

    [Fact]
    public void SelectionChangesVerdictInput()
    {
        // Robin alone: lactose only. With Luca: histamine counts too.
        Assert.False(Assert.Single(_resolver.Resolve(_robin.Id).Settings).HistamineActive);
        Assert.Contains(_resolver.Resolve($"{_robin.Id},{_luca.Id}").Settings, s => s.HistamineActive);
    }

    [Fact]
    public void GroupStore_KeepsOnlyOneDefault_AndDeletes()
    {
        var first = _groups.Save(null, "Haushalt", [_luca.Id, _robin.Id], isDefault: true);
        var second = _groups.Save(null, "Mit Gast", [_luca.Id, _robin.Id, _guest.Id], isDefault: true);

        var reloaded = new GroupStore(_groups.FilePath).GetAll();
        Assert.Equal([false, true], reloaded.Select(g => g.IsDefault));
        Assert.StartsWith(CookingGroup.IdPrefix, second.Id, StringComparison.Ordinal);

        Assert.True(_groups.Delete(first.Id));
        Assert.False(_groups.Delete(first.Id));
        Assert.Equal("Mit Gast", Assert.Single(_groups.GetAll()).Name);
    }

    [Theory]
    [InlineData("2026-12-06T22:30:00Z", "2026-12-07T04:00:00+01:00")] // 23:30 in Zurich
    [InlineData("2026-12-07T02:00:00Z", "2026-12-07T04:00:00+01:00")] // 03:00, still last evening
    [InlineData("2026-07-01T10:00:00Z", "2026-07-02T04:00:00+02:00")] // summer time
    public void NextReset_IsFourInTheMorning(string nowUtc, string expected)
    {
        var resolver = AudienceTestData.Resolver(_people, _groups, DateTimeOffset.Parse(nowUtc, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), resolver.NextReset());
    }

    [Theory]
    [InlineData("2026-12-06T22:30:00Z", 30)] // 23:30 in Zurich: midnight
    [InlineData("2026-12-06T23:30:00Z", 210)] // 00:30: the choice for "Today for" ends at 04:00
    [InlineData("2026-12-07T03:00:00Z", 1200)] // 04:00: the whole day until midnight
    public void UntilNextDay_EndsAtMidnightOrAtTheReset(string nowUtc, int minutes)
    {
        var resolver = AudienceTestData.Resolver(_people, _groups, DateTimeOffset.Parse(nowUtc, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(TimeSpan.FromMinutes(minutes), resolver.UntilNextDay());
    }

    [Fact]
    public void WithoutAChoiceItStartsWithTheSignedInPerson()
    {
        // No default group: me alone instead of everyone together.
        Assert.Equal([_robin.Id], _resolver.Resolve(null, _robin.Id).People.Select(p => p.Id));
        Assert.Equal(3, _resolver.Resolve(null, null).People.Count);

        // A default group I belong to wins; one without me does not.
        var household = _groups.Save(null, "Haushalt", [_luca.Id, _robin.Id], isDefault: true);
        Assert.Equal(household.Id, _resolver.Resolve(null, _robin.Id).GroupId);
        Assert.Equal([_guest.Id], _resolver.Resolve(null, _guest.Id).People.Select(p => p.Id));

        // Today's choice always wins.
        Assert.Equal([_luca.Id], _resolver.Resolve(_luca.Id, _guest.Id).People.Select(p => p.Id));
    }
}

/// <summary>Integration tests: "Today for" chips, group forms and the API with groups.</summary>
public sealed partial class AudienceEndpointsTests : ProfileHostTestBase
{
    private readonly GroupStore _groups;

    public AudienceEndpointsTests()
    {
        _groups = new GroupStore(Path.Combine(Dir, "groups.json"));
    }

    [Fact]
    public async Task TogglePerson_StoresSelectionUntilMorning()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/for/choose?person={ProfileStore.DefaultId}&returnUrl=%2F");
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={AudienceResolver.AllKey}");

        var resp = await Client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{AudienceResolver.CookieName}={LactoseOnly.Id};", cookie, StringComparison.Ordinal);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/for/choose?all=1&guests=plus&returnUrl=%2Fweek", "cross-site", false)]
    [InlineData("/profile/choose?id=alle&returnUrl=%2Fweek", "cross-site", false)]
    [InlineData("/for/choose?all=1&returnUrl=%2Fweek", "same-origin", true)]
    [InlineData("/profile/choose?id=alle&returnUrl=%2Fweek", "none", true)]
    public async Task ALinkOnAnotherSite_OpensThePage_ButChoosesNobody(string address, string site, bool chosen)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, address);
        req.Headers.Add("Sec-Fetch-Site", site);

        using var resp = await Client.SendAsync(req);

        Assert.Equal("/week", resp.Headers.Location!.ToString());
        Assert.Equal(chosen, resp.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task ChooseGroup_StoresGroupId()
    {
        var household = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId, LactoseOnly.Id], isDefault: false);

        var resp = await Client.GetAsync(new Uri($"/for/choose?group={household.Id}", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{AudienceResolver.CookieName}={household.Id};", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipeList_ShowsChips_ForGroupsAndPeople()
    {
        _ = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId, LactoseOnly.Id], isDefault: true);

        var html = await Client.GetStringAsync(new Uri("/recipes", UriKind.Relative));

        Assert.Contains("Heute für", html, StringComparison.Ordinal);
        Assert.Matches(@"name=""group""[^>]*aria-pressed=""true""", html);
        var pressed = html.Split("aria-pressed=\"true\"").Length - 1;
        Assert.Equal(3, pressed); // the default group and both of its people
    }

    [Fact]
    public async Task HomePage_NamesEveryoneTogetherLikeThePill_NotLikeTheRecipeFilter()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={AudienceResolver.AllKey}");
        var resp = await Client.SendAsync(req);
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Matches(@"name=""all""[^>]*aria-pressed=""true""[^>]*>\s*<span class=""audience__group-name"">Alle zusammen</span>", html);
        Assert.Matches(@"class=""audience__pill-text"">(Für|Mitternachtssnack für) <strong>Alle zusammen</strong>", html); // the clock is real
    }

    [Fact]
    public async Task SaveGroup_WithoutAntiforgeryToken_IsRejected()
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "Bande" });
        var resp = await Client.PostAsync(new Uri("/groups/save", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(_groups.GetAll());
    }

    [Fact]
    public async Task NewPerson_FromTodayFor_EatsAlong_AndTheReaderGoesBack()
    {
        var only = People.Save(null, "Kim", IntoleranceSettings.Default).Id;
        using var resp = await SaveNewPerson("?today=1&returnUrl=%2Frecipe%2Fx", party: only);

        Assert.Equal("/recipe/x", resp.Headers.Location?.OriginalString);
        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");
        Assert.True(lena.Settings.LactoseActive);
        var party = PartyCookie(resp);
        Assert.Contains(lena.Id, party, StringComparison.Ordinal);
        Assert.Contains(only, party, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NewPerson_FromTodayFor_WhoJoinsTheHousehold_StaysAtTheTable_WhenEveryoneIsChosen()
    {
        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: AudienceResolver.AllKey, household: true);

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
        // "Everyone" already includes them: a toggle would send them away again.
        Assert.DoesNotContain(AudienceResolver.CookieName, string.Concat(resp.Headers.TryGetValues("Set-Cookie", out var set) ? set : []), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NewPerson_FromTheSettings_LeavesTodayForAlone()
    {
        var only = People.Save(null, "Kim", IntoleranceSettings.Default).Id;
        using var resp = await SaveNewPerson("", party: only);

        Assert.Equal("/profile?saved=1", resp.Headers.Location?.OriginalString);
        Assert.DoesNotContain(AudienceResolver.CookieName, string.Concat(resp.Headers.TryGetValues("Set-Cookie", out var set) ? set : []), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("?today=1&returnUrl=%2F", true, false)] // a visitor for today
    [InlineData("?today=1&returnUrl=%2F", false, false)] // no default group yet
    [InlineData("", true, true)] // added in the settings
    public async Task NewPerson_StartsInTheHousehold_UnlessAddedForToday(string query, bool defaultGroup, bool expected)
    {
        if (defaultGroup)
        {
            _ = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId], isDefault: true);
        }

        var html = await Client.GetStringAsync(new Uri("/profile/person/new" + query, UriKind.Relative));

        var household = HouseholdSwitch().Match(html).Value;
        Assert.NotEmpty(household);
        Assert.Equal(expected, household.Contains("checked", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NewPerson_FromTodayFor_IsAtTheTable_ButNotInTheHousehold()
    {
        var home = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId], isDefault: true);

        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: home.Id);

        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");
        Assert.Contains(lena.Id, PartyCookie(resp), StringComparison.Ordinal);
        Assert.Equal([ProfileStore.DefaultId], new GroupStore(_groups.FilePath).Default?.MemberIds);
    }

    [Theory]
    [InlineData(null)] // nobody chosen today
    [InlineData(AudienceResolver.AllKey)]
    public async Task NewPerson_FromTodayFor_WithoutADefaultGroup_StaysOutOfTheHousehold(string? party)
    {
        var before = People.GetAll().Select(p => p.Id).ToList();

        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party);

        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");
        Assert.Empty(new GroupStore(_groups.FilePath).GetAll());
        Assert.Equal([.. before, lena.Id], Table(resp));
        Assert.Equal(before, Later(party));
    }

    [Fact]
    public async Task NewPerson_FromTodayFor_NeverLeadsToAnotherSite()
    {
        var html = await Client.GetStringAsync(new Uri("/profile/person/new?today=1&returnUrl=https%3A%2F%2Fevil.example", UriKind.Relative));

        Assert.DoesNotContain("evil.example\" class=\"back-link", html, StringComparison.Ordinal);
        Assert.Matches(@"<a href=""/"" class=""back-link""", html);
        Assert.Matches(@"name=""returnUrl"" value=""/""", html);
    }

    /// <summary>Opens the page of a new person with this query, fills it in and sends every field it shows.</summary>
    private async Task<HttpResponseMessage> SaveNewPerson(
        string query, string? party, WebApplicationFactory<Program>? factory = null, bool household = false)
    {
        using var client = (factory ?? Factory).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        using var open = new HttpRequestMessage(HttpMethod.Get, new Uri("/profile/person/new" + query, UriKind.Relative));
        string[] chosen = party is null ? [] : [$"{AudienceResolver.CookieName}={Uri.EscapeDataString(party)}"];
        if (chosen.Length > 0)
        {
            open.Headers.Add("Cookie", chosen);
        }

        using var page = await client.SendAsync(open);
        var html = await page.Content.ReadAsStringAsync();
        var form = html[html.IndexOf("action=\"/profile/save\"", StringComparison.Ordinal)..];
        var fields = HiddenField().Matches(form[..form.IndexOf("</form>", StringComparison.Ordinal)])
            .Select(m => KeyValuePair.Create(m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[2].Value)))
            .Append(KeyValuePair.Create("name", "Lena"))
            .Append(KeyValuePair.Create("lactose", "true"));
        if (household)
        {
            fields = fields.Append(KeyValuePair.Create("household", "true"));
        }

        using var send = new HttpRequestMessage(HttpMethod.Post, new Uri("/profile/save", UriKind.Relative)) { Content = new FormUrlEncodedContent(fields) };
        var antiforgery = page.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]);
        send.Headers.Add("Cookie", string.Join("; ", antiforgery.Concat(chosen)));
        return await client.SendAsync(send);
    }

    private static string PartyCookie(HttpResponseMessage resp) =>
        Uri.UnescapeDataString(Assert.Single(
            resp.Headers.GetValues("Set-Cookie"), c => c.StartsWith(AudienceResolver.CookieName + "=", StringComparison.Ordinal)));

    [System.Text.RegularExpressions.GeneratedRegex(@"<input type=""hidden"" name=""([^""]+)"" value=""([^""]*)""")]
    private static partial System.Text.RegularExpressions.Regex HiddenField();

    [System.Text.RegularExpressions.GeneratedRegex(@"<input type=""checkbox""[^>]*name=""household""[^>]*>")]
    private static partial System.Text.RegularExpressions.Regex HouseholdSwitch();

    /// <summary>Else the pages loaded ahead of a first visit are for other cookies and never open at once (wwwroot/sw.js).</summary>
    [Theory]
    [InlineData("/")]
    [InlineData("/eating-out")]
    public async Task FirstPage_BringsTheFormCookie(string path)
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var resp = await client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Contains(resp.Headers.GetValues("Set-Cookie"), c => c.StartsWith(".AspNetCore.Antiforgery", StringComparison.Ordinal));
    }

    [Fact]
    public async Task HomePage_OffersGuestSheet_AndEnhancedChips()
    {
        var html = await Client.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("popovertarget=\"audience-label-guest\"", html, StringComparison.Ordinal);
        // Someone with an intolerance gets a page of their own; the sheet has no second form for it.
        Assert.Contains("href=\"/profile/person/new?today=1&amp;returnUrl=%2F\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"histamine\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(" required class=\"input\" autocomplete=\"off\" autocapitalize", html, StringComparison.Ordinal);
        Assert.Matches(@"action=""/for/choose""[^>]*data-enhance", html);
    }

    [Theory]
    [InlineData("2", "plus", "3")]
    [InlineData("2", "minus", "1")]
    [InlineData("0", "minus", "0")]
    [InlineData("20", "plus", "20")]
    [InlineData("x", "plus", "1")]
    public async Task GuestStepper_CountsUntilMorning(string current, string change, string expected)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/for/choose?guests={change}&returnUrl=%2F");
        req.Headers.Add("Cookie", $"{AudienceResolver.GuestCookieName}={current}");

        var resp = await Client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"), c => c.StartsWith(AudienceResolver.GuestCookieName, StringComparison.Ordinal));
        Assert.StartsWith($"{AudienceResolver.GuestCookieName}={expected};", cookie, StringComparison.Ordinal);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HomePage_ShowsOnePill_EveryChoiceInTheSheet()
    {
        _ = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId], isDefault: true);

        var html = await Client.GetStringAsync(new Uri("/", UriKind.Relative));

        // One pill names the party; every chip waits in the sheet, the household first.
        var pill = html.IndexOf("class=\"chip audience__pill\"", StringComparison.Ordinal);
        var sheet = html.IndexOf("popover class=\"sheet\"", StringComparison.Ordinal);
        var own = html.IndexOf($"value=\"{ProfileStore.DefaultId}\"", StringComparison.Ordinal);
        var other = html.IndexOf($"value=\"{LactoseOnly.Id}\"", StringComparison.Ordinal);
        Assert.True(pill > 0 && sheet > pill && own > sheet && other > own);
        Assert.Matches("(Für|Mitternachtssnack für) <strong>Haushalt</strong>", WebUtility.HtmlDecode(html)); // the clock is real
        // Guests are counted right in the sheet, which says they only change the amounts.
        Assert.Contains("name=\"guests\"", html, StringComparison.Ordinal);
        Assert.Contains("Zählen nur für die Mengen", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_ChildCountsHalf_AndIsNamed()
    {
        var query = new FakeRecipeQuery();
        query.Setup("gratin", TestData.MakeDetail("gratin", Verdict.Green) with
        {
            Ingredients = [new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")],
            Servings = 4,
        });
        _ = People.Save(null, "Mia", IntoleranceSettings.Default, ageGroup: AgeGroup.Toddler);
        await using var factory = new ProfileTestFactory(query, People);
        using var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/recipe/gratin");
        // Everyone: the two adults of the test store and one toddler (half a portion): 2.5 of 4 portions.
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={AudienceResolver.AllKey}");

        var html = System.Net.WebUtility.HtmlDecode(await (await client.SendAsync(req)).Content.ReadAsStringAsync());

        Assert.Contains("Für 2 Erwachsene und 1 Kind", html, StringComparison.Ordinal);
        Assert.Matches("Ihr esst zusammen etwa 2[.,]5 Portionen.", html);
        Assert.Contains("500 g Kartoffeln", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_ScalesAmounts_ToPeopleAndGuests()
    {
        var query = new FakeRecipeQuery();
        query.Setup("gratin", TestData.MakeDetail("gratin", Verdict.Green) with
        {
            Ingredients = [new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")],
            Servings = 4,
        });
        await using var factory = new ProfileTestFactory(query, People);
        using var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/recipe/gratin");
        // One person chosen plus one guest: 2 of 4 portions.
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={ProfileStore.DefaultId}; {AudienceResolver.GuestCookieName}=1");

        var html = await (await client.SendAsync(req)).Content.ReadAsStringAsync();

        // The amount sits in its own column before the name (AmountLine).
        Assert.Matches("<span class=\"amount-line__qty\">400 g</span>\\s*<span class=\"amount-line__name\"><span[^>]*>Kartoffeln", html);
        Assert.DoesNotContain(">800 g<", html, StringComparison.Ordinal);
        Assert.Contains("name=\"guests\" value=\"plus\"", html, StringComparison.Ordinal);
        // The stepper beside the heading counts the table and steps the guests (back to the ingredients).
        Assert.Contains(">2 Personen</output>", html, StringComparison.Ordinal);
        // Its buttons carry the count they lead to, and every count's words are ready for js/instant.js.
        Assert.Matches("action=\"/for/guests\"[^>]*data-instant=\"count\"", html);
        Assert.Contains("name=\"returnUrl\" value=\"/recipe/gratin#zutaten\"", html, StringComparison.Ordinal);
        Assert.Matches("name=\"guests\" value=\"0\"[^>]*data-instant-step=\"-1\"", html);
        Assert.Matches("name=\"guests\" value=\"2\"[^>]*data-instant-step=\"1\"", html);
        Assert.Contains("data-words-0=\"1 Person\"", html, StringComparison.Ordinal);
        Assert.Contains("data-words-20=\"21 Personen\"", html, StringComparison.Ordinal);
        // The recipe's own 4 portions wait in the correction sheet, not as a line on the page.
        Assert.Matches("id=\"portions-input\"[^>]*value=\"4\"", html);
        Assert.DoesNotContain("Rezept: 4 Portionen", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CookingMode_ScalesAmounts_LikeTheRecipePage()
    {
        var query = new FakeRecipeQuery();
        query.Setup("gratin", TestData.MakeDetail("gratin", Verdict.Green) with
        {
            Ingredients = [new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")],
            Servings = 4,
        });
        await using var factory = new ProfileTestFactory(query, People);
        using var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/recipe/gratin/cook");
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={ProfileStore.DefaultId}; {AudienceResolver.GuestCookieName}=1");

        var html = await (await client.SendAsync(req)).Content.ReadAsStringAsync();
        // The amount sits in its own column before the name (AmountLine).
        Assert.Matches("<span class=\"amount-line__qty\">400 g</span>\\s*<span class=\"amount-line__name\"><span class=\"shop-item__name\">Kartoffeln", html);
        Assert.DoesNotContain(">800 g<", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SettingsPage_OffersGroups()
    {
        var html = await Client.GetStringAsync(new Uri("/profile", UriKind.Relative));

        // Groups are one row of the household section that opens their own page.
        Assert.Matches(@"id=""leute""[\s\S]*href=""/profile/groups""", html);
        var groups = await Client.GetStringAsync(new Uri("/profile/groups", UriKind.Relative));
        // Language-independent: "add group" is a row on that page that opens its own page.
        Assert.Contains("href=\"/profile/group/new\"", groups, StringComparison.Ordinal);

        var page = await Client.GetStringAsync(new Uri("/profile/group/new", UriKind.Relative));
        Assert.Contains("action=\"/groups/save\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"member\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Batch_DefaultGroup_AppliesWithoutProfileParameter()
    {
        _ = _groups.Save(null, "Nur Laktose-Runde", [LactoseOnly.Id], isDefault: true);
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/verdicts/batch")
        {
            Headers = { { "X-DAO-Token", TestData.ApiToken } },
            Content = JsonContent.Create(new { ids = ShakshukaIds }),
        };

        var resp = await Client.SendAsync(req);

        var body = JsonSerializer.Deserialize<JsonElement>(await resp.Content.ReadAsStringAsync());
        Assert.Equal("Green", body.GetProperty("verdicts").GetProperty(TestData.ValidId).GetString());
    }

}
