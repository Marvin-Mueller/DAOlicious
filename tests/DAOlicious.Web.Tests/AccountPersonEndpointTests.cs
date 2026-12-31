using System.Security.Claims;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"That's me" on a person's page: <c>POST /account/person</c> links only a free person.</summary>
public sealed class AccountPersonEndpointTests : ProfileHostTestBase
{
    [Fact]
    public async Task APersonWithAnAccount_KeepsIt()
    {
        var kim = People.Save(null, "Kim", LactoseOnly.Settings);
        await using var signedIn = SignedInAs(LactoseOnly.Id);
        var accounts = AddAccount("kim", kim.Id);

        var target = await ChooseAsync(signedIn, kim.Id);

        Assert.Equal(kim.Id, accounts.Find("kim")!.ProfileId);
        Assert.Equal(LactoseOnly.Id, accounts.Find("acc")!.ProfileId);
        Assert.Equal(AccountEndpoints.MinePath(LactoseOnly.Id), target);
    }

    [Fact]
    public async Task ARemovedAccountsDiary_StaysHidden_AndThePagesSayHowItComesBack()
    {
        var kim = People.Save(null, "Kim", LactoseOnly.Settings);
        await using var signedIn = SignedInAs(personId: null);
        var accounts = AddAccount("kim", kim.Id);
        using var client = signedIn.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var removed = await client.PostFormAsync($"/profile/person/{kim.Id}", "/account/remove", [new("id", "kim")]);
        Assert.Null(accounts.Find("kim"));

        var target = await ChooseAsync(signedIn, kim.Id);

        Assert.Equal(AccountEndpoints.SettingsPath, target);
        Assert.Null(accounts.Find("acc")!.ProfileId);
        var diary = await client.GetStringAsync(new Uri($"/diary?person={kim.Id}", UriKind.Relative));
        Assert.Contains($"href=\"/profile/person/{kim.Id}#zugang\"", diary, StringComparison.Ordinal);
        Assert.DoesNotContain($"name=\"personId\" value=\"{kim.Id}\"", diary, StringComparison.Ordinal);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{kim.Id}", UriKind.Relative));
        Assert.Contains("action=\"/account/invite\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("action=\"/account/person\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARemovedAccountsPerson_CanStillBePickedForInTheVote()
    {
        var kim = People.Save(null, "Kim", LactoseOnly.Settings);
        await using var signedIn = SignedInAs(LactoseOnly.Id);
        var accounts = AddAccount("kim", kim.Id);
        var party = new ActiveAudience("x", TextRef.Raw("x"), [LactoseOnly, kim], null, false);
        IEnumerable<string> Voters()
        {
            using var scope = signedIn.Services.CreateScope();
            var context = new DefaultHttpContext
            {
                RequestServices = scope.ServiceProvider,
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "acc")], "test")),
            };
            return [.. VoteEndpoints.Voters(context, party).Select(p => p.Id)];
        }

        Assert.Equal([LactoseOnly.Id], Voters());

        Assert.True(accounts.Delete("kim"));

        Assert.Equal([LactoseOnly.Id, kim.Id], Voters());
    }

    [Fact]
    public async Task AFreePerson_IsLinkedAtOnce()
    {
        var kim = People.Save(null, "Kim", LactoseOnly.Settings);
        await using var signedIn = SignedInAs(personId: null);
        var accounts = AddAccount("robin", personId: null);

        var target = await ChooseAsync(signedIn, kim.Id);

        Assert.Equal(kim.Id, accounts.Find("acc")!.ProfileId);
        Assert.Contains("person=1", target, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAccountWithAPerson_KeepsItWhenAnOldFormIsSent()
    {
        var kim = People.Save(null, "Kim", LactoseOnly.Settings);
        await using var signedIn = SignedInAs(LactoseOnly.Id);

        foreach (var choice in new[] { kim.Id, AccessEndpoints.NewPerson, "" })
        {
            Assert.Equal(AccountEndpoints.MinePath(LactoseOnly.Id), await ChooseAsync(signedIn, kim.Id, choice));
        }

        var accounts = new AccountStore(Path.Combine(Dir, AccountStore.FileName), TimeProvider.System);
        Assert.Equal(LactoseOnly.Id, accounts.Find("acc")!.ProfileId);
        Assert.Equal(2, People.GetAll().Count(p => p.Id == kim.Id || p.Id == LactoseOnly.Id));
    }

    [Fact]
    public async Task ATakenPerson_LeavesAnAccountWithoutAPersonUnlinked()
    {
        var kim = People.Save(null, "Kim", LactoseOnly.Settings);
        await using var signedIn = SignedInAs(personId: null);
        var accounts = AddAccount("kim", kim.Id);

        var target = await ChooseAsync(signedIn, kim.Id);

        Assert.Null(accounts.Find("acc")!.ProfileId);
        Assert.Equal(kim.Id, accounts.Find("kim")!.ProfileId);
        Assert.DoesNotContain("person=1", target, StringComparison.Ordinal);
    }

    private AccountStore AddAccount(string id, string? personId)
    {
        var accounts = new AccountStore(Path.Combine(Dir, AccountStore.FileName), TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = id, Name = id, SecurityStamp = "s", CreatedAt = DateTimeOffset.UnixEpoch, ProfileId = personId }));
        return accounts;
    }

    private static async Task<string> ChooseAsync(WebApplicationFactory<Program> host, string personId, string? choice = null)
    {
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var resp = await client.PostFormAsync($"/profile/person/{personId}", "/account/person", [new("profil", choice ?? personId)]);
        return resp.Headers.Location!.ToString();
    }
}
