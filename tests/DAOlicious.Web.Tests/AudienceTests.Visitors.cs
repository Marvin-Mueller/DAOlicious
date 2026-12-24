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
    public async Task NewPerson_FromTodayFor_WithoutADefaultGroup_LeavesGuestsOfAMealOutOfTheNewOne()
    {
        var household = People.GetAll().Select(p => p.Id).ToList();
        var guest = People.SaveGuest(
            null, "Mika", IntoleranceSettings.Default, [], new GuestVisit("invite", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3)));

        using var resp = await SaveNewPerson("?today=1&returnUrl=%2F", party: null);

        Assert.Equal(household, new GroupStore(_groups.FilePath).Default?.MemberIds);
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
