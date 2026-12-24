using System.Security.Claims;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>"+ Person" under "Today for" in a household without a default group.</summary>
public sealed partial class AudienceEndpointsTests
{
    [Fact]
    public async Task NewPerson_FromTodayFor_JoinsTheSignedInPersonAlone_WhoKeepsStartingAlone()
    {
        await using var signedIn = SignedInAs(LactoseOnly.Id);

        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: null, signedIn);

        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");
        Assert.Equal([LactoseOnly.Id, lena.Id], Table(resp));
        // From tomorrow on, without a choice: as before.
        var groups = new GroupStore(_groups.FilePath);
        Assert.Empty(groups.GetAll());
        var tomorrow = AudienceTestData.Resolver(People, groups).Resolve(null, LactoseOnly.Id);
        Assert.Equal(LactoseOnly.Id, Assert.Single(tomorrow.People).Id);
        // Nor for "everyone", or on a device nobody is signed in on.
        Assert.False(groups.InHousehold(lena.Id, People.GetAll()));
        Assert.DoesNotContain(lena.Id, Later(null));
        Assert.DoesNotContain(lena.Id, Later(AudienceResolver.AllKey));
        var page = await Client.GetStringAsync(new Uri($"/profile/person/{lena.Id}", UriKind.Relative));
        Assert.DoesNotContain("checked", HouseholdSwitch().Match(page).Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASecondVisitor_DoesNotBringTheFirstOneIntoTheHousehold()
    {
        var household = People.GetAll().Select(p => p.Id).ToList();
        await using var signedIn = SignedInAs(LactoseOnly.Id);

        using var first = await SaveNewPerson("?today=1&returnUrl=%2F", party: null, signedIn);
        using var second = await SaveNewPerson("?today=1&returnUrl=%2F", party: null);

        Assert.Equal(household.Count + 2, People.GetAll().Count);
        Assert.Equal(household, Later(null));
    }

    [Fact]
    public async Task AVisitorAddedWithoutSignIn_DoesNotChangeWhomSignedInPeopleStartWith()
    {
        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: null);

        Assert.Equal([LactoseOnly.Id], Later(null, LactoseOnly.Id));
    }

    [Fact]
    public async Task AGroupWithAVisitor_IsRecognizedOnlyWithThem_AndMakesThemHouseholdOnceItIsTheDefault()
    {
        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: null);
        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");
        var round = _groups.Save(null, "Sonntag", [LactoseOnly.Id, lena.Id], isDefault: false);
        var resolver = AudienceTestData.Resolver(People, _groups);
        Assert.Equal(round.Id, resolver.Resolve($"{LactoseOnly.Id},{lena.Id}").GroupId);
        Assert.Null(resolver.Resolve(LactoseOnly.Id).GroupId);

        await SaveGroup(round.Id, "Sonntag", isDefault: true, LactoseOnly.Id, lena.Id);

        Assert.False(People.Find(lena.Id)!.Visitor);
    }

    [Fact]
    public async Task NewPerson_FromTodayFor_LeavesTheHouseholdGroupOfASignedInPersonAsItIs()
    {
        var home = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId, LactoseOnly.Id], isDefault: true);
        await using var signedIn = SignedInAs(LactoseOnly.Id);

        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: null, signedIn);

        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");
        Assert.Equal([ProfileStore.DefaultId, LactoseOnly.Id, lena.Id], Table(resp));
        Assert.Equal(home.MemberIds, new GroupStore(_groups.FilePath).Default?.MemberIds);
    }

    [Fact]
    public async Task NewPerson_FromTodayFor_WithoutADefaultGroup_LeavesGuestsOfAMealOut()
    {
        var household = People.GetAll().Select(p => p.Id).ToList();
        var guest = People.SaveGuest(
            null, "Mika", IntoleranceSettings.Default, [], new GuestVisit("invite", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3)));

        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: null);

        Assert.Equal(household, Later(null));
        var table = Table(resp);
        Assert.Contains(People.GetAll().Single(p => p.Name == "Lena").Id, table);
        Assert.DoesNotContain(guest!.Id, table);
    }

    [Fact]
    public async Task SavingSomeoneOutsideTheDefaultGroup_WithoutTouchingTheSwitch_KeepsThemInEveryone()
    {
        // As stored before the mark existed: outside the group, but no visitor.
        var kim = People.Save(null, "Kim", IntoleranceSettings.Default);
        _ = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId, LactoseOnly.Id], isDefault: true);

        await SavePerson(kim.Id, household: false);
        Assert.False(People.Find(kim.Id)!.Visitor);
        Assert.Contains(kim.Id, Later(AudienceResolver.AllKey));

        // The switch really changes: in, then out again.
        await SavePerson(kim.Id, household: true);
        Assert.Contains(kim.Id, Later(null));
        await SavePerson(kim.Id, household: false);
        Assert.True(People.Find(kim.Id)!.Visitor);
        Assert.DoesNotContain(kim.Id, Later(AudienceResolver.AllKey));
    }

    [Fact]
    public async Task TakingSomeoneOutOnTheGroupPage_MeansTheSameAsTheirSwitch()
    {
        var kim = People.Save(null, "Kim", IntoleranceSettings.Default);
        var old = People.Save(null, "Alt", IntoleranceSettings.Default);
        var home = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId, LactoseOnly.Id, kim.Id], isDefault: true);

        await SaveGroup(home.Id, "Haushalt", isDefault: true, ProfileStore.DefaultId, LactoseOnly.Id);

        Assert.True(People.Find(kim.Id)!.Visitor);
        Assert.DoesNotContain(kim.Id, Later(AudienceResolver.AllKey));
        // Was outside before: this save did not take them out.
        Assert.Contains(old.Id, Later(AudienceResolver.AllKey));

        await SaveGroup(home.Id, "Haushalt", isDefault: true, ProfileStore.DefaultId, LactoseOnly.Id, kim.Id);
        Assert.False(People.Find(kim.Id)!.Visitor);
    }

    [Theory]
    [InlineData(true)] // another group takes over as the default
    [InlineData(false)] // the first group ever
    public async Task MakingASmallerGroupTheDefault_KeepsTheOthersInEveryone(bool another)
    {
        var kim = People.Save(null, "Kim", IntoleranceSettings.Default);
        if (another)
        {
            _ = _groups.Save(null, "Haushalt", [ProfileStore.DefaultId, LactoseOnly.Id, kim.Id], isDefault: true);
        }

        var pair = another ? _groups.Save(null, "Paar", [ProfileStore.DefaultId, LactoseOnly.Id], isDefault: false).Id : "";
        await SaveGroup(pair, "Paar", isDefault: true, ProfileStore.DefaultId, LactoseOnly.Id);

        Assert.DoesNotContain(kim.Id, Later(null));
        Assert.False(People.Find(kim.Id)!.Visitor);
        Assert.Contains(kim.Id, Later(AudienceResolver.AllKey));
    }

    [Theory]
    [InlineData(true, false)] // added in the settings
    [InlineData(false, false)] // added for today
    [InlineData(true, true)] // the default group only names deleted people
    [InlineData(false, true)]
    public async Task VisitorsLeftAlone_AreTheHousehold_AndStayInItWhenSomeoneJoins(bool household, bool withGroup)
    {
        if (withGroup)
        {
            _ = _groups.Save(null, "Haushalt", [.. People.GetAll().Select(p => p.Id)], isDefault: true);
        }

        using var first = await SaveNewPerson("?today=1&returnUrl=%2F", party: null);
        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");
        foreach (var other in People.GetAll().Where(p => p.Id != lena.Id))
        {
            using var gone = await Client.PostFormAsync($"/profile/person/{other.Id}", "/profile/delete", [new("id", other.Id)]);
        }

        Assert.Equal([lena.Id], People.GetAll().Select(p => p.Id));
        var page = await Client.GetStringAsync(new Uri($"/profile/person/{lena.Id}", UriKind.Relative));
        Assert.Contains("checked", HouseholdSwitch().Match(page).Value, StringComparison.Ordinal);
        await SavePerson("", household);

        var second = Assert.Single(People.GetAll(), p => p.Id != lena.Id);
        Assert.Equal(household ? [lena.Id, second.Id] : [lena.Id], Later(AudienceResolver.AllKey));
        Assert.Equal(Later(AudienceResolver.AllKey), Later(null));
    }

    [Fact]
    public void RemovingTheLastOneOfTheHousehold_ClearsTheMarkOfWhoIsLeft()
    {
        var kim = People.Save(null, "Kim", IntoleranceSettings.Default);
        People.SetVisitor(kim.Id, visitor: true);

        _ = People.RemoveWhere(p => p.Id != kim.Id);

        Assert.False(Assert.Single(People.GetAll()).Visitor);
    }

    [Fact]
    public async Task TheRowForEveryone_IsLeftOutOnlyForAGroupOfExactlyThem()
    {
        var household = People.GetAll().Select(p => p.Id).ToList();
        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: null);
        var lena = Assert.Single(People.GetAll(), p => p.Name == "Lena");

        var round = _groups.Save(null, "Sonntag", [.. household, lena.Id], isDefault: false);
        Assert.Contains(EveryoneRow, await Client.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);

        _ = _groups.Save(round.Id, "Sonntag", household, isDefault: false);
        Assert.DoesNotContain(EveryoneRow, await Client.GetStringAsync(new Uri("/", UriKind.Relative)), StringComparison.Ordinal);
    }

    private const string EveryoneRow = "name=\"all\" value=\"1\"";

    /// <summary>Saves the person page with its switch in this position; an empty id adds Kim.</summary>
    private async Task SavePerson(string id, bool household)
    {
        List<KeyValuePair<string, string>> fields = [new("id", id), new("name", "Kim"), new("householdShown", "true")];
        if (household)
        {
            fields.Add(new("household", "true"));
        }

        using var resp = await Client.PostFormAsync("/profile/person/new", "/profile/save", fields);
        Assert.Equal("/profile?saved=1", resp.Headers.Location?.OriginalString);
    }

    /// <summary>Saves the group page with these members ticked.</summary>
    private async Task SaveGroup(string id, string name, bool isDefault, params string[] members)
    {
        List<KeyValuePair<string, string>> fields = [new("id", id), new("name", name), .. members.Select(m => KeyValuePair.Create("member", m))];
        if (isDefault)
        {
            fields.Add(new("isDefault", "true"));
        }

        using var resp = await Client.PostFormAsync($"/profile/group/{(id.Length == 0 ? "new" : id)}", "/groups/save", fields);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, resp.StatusCode);
    }

    /// <summary>Who eats today after this answer: the ids its cookie stands for.</summary>
    private List<string> Table(HttpResponseMessage resp)
    {
        var key = PartyCookie(resp).Split(';')[0][(AudienceResolver.CookieName.Length + 1)..];
        return [.. AudienceTestData.Resolver(People, new GroupStore(_groups.FilePath)).Resolve(key).People.Select(p => p.Id)];
    }

    /// <summary>Who eats on another day for this key, or without a choice.</summary>
    private List<string> Later(string? key, string? ownPersonId = null) =>
        [.. AudienceTestData.Resolver(People, new GroupStore(_groups.FilePath)).Resolve(key, ownPersonId).People.Select(p => p.Id)];

    /// <summary>The same host for a request signed in with an account of this person.</summary>
    private WebApplicationFactory<Program> SignedInAs(string personId)
    {
        var accounts = new AccountStore(Path.Combine(Dir, AccountStore.FileName), TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account
        {
            Id = "acc",
            Name = "acc",
            SecurityStamp = "s",
            CreatedAt = DateTimeOffset.UnixEpoch,
            ProfileId = personId,
        }));
        return Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.RemoveAll<AccountStore>().AddSingleton(accounts).AddTransient<IStartupFilter, SignIn>()));
    }

    /// <summary>Signs every request in, ahead of the app's own middleware.</summary>
    private sealed class SignIn : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            _ = app.Use((context, rest) =>
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "acc")], "Identity.Application"));
                return rest(context);
            });
            next(app);
        };
    }
}
