using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;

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
        Assert.DoesNotContain("person=1", target, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFreePerson_IsLinkedAtOnce()
    {
        var kim = People.Save(null, "Kim", LactoseOnly.Settings);
        await using var signedIn = SignedInAs(LactoseOnly.Id);
        var accounts = AddAccount("robin", personId: null);

        var target = await ChooseAsync(signedIn, kim.Id);

        Assert.Equal(kim.Id, accounts.Find("acc")!.ProfileId);
        Assert.Contains("person=1", target, StringComparison.Ordinal);
    }

    private AccountStore AddAccount(string id, string? personId)
    {
        var accounts = new AccountStore(Path.Combine(Dir, AccountStore.FileName), TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = id, Name = id, SecurityStamp = "s", CreatedAt = DateTimeOffset.UnixEpoch, ProfileId = personId }));
        return accounts;
    }

    private static async Task<string> ChooseAsync(WebApplicationFactory<Program> host, string personId)
    {
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var resp = await client.PostFormAsync($"/profile/person/{personId}", "/account/person", [new("profil", personId)]);
        return resp.Headers.Location!.ToString();
    }
}
