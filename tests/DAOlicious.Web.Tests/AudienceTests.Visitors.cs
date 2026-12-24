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

        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var html = await client.GetStringAsync(new Uri($"/profile/group/{round.Id}", UriKind.Relative));
        var token = HiddenField().Matches(html).First(m => m.Groups[1].Value == "__RequestVerificationToken").Groups[2].Value;
        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token), new("id", round.Id), new("name", "Sonntag"),
            new("member", LactoseOnly.Id), new("member", lena.Id), new("isDefault", "true"),
        ]);
        using var saved = await client.PostAsync(new Uri("/groups/save", UriKind.Relative), form);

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
