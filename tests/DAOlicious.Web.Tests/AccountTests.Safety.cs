using System.Net;
using System.Net.Http.Headers;
using System.Text;
using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Accounts (ADR 0015): guessing brakes, removed people, broken files, races.</summary>
public sealed partial class AccountTests
{
    [Fact]
    public async Task OnTheHostedInstanceTheFirstAccountComesOnlyFromTheMachine()
    {
        await using var factory = new HostedFactory(_dir);
        await using var hosted = factory.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        using var client = hosted.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var antiforgery = KeyValuePair.Create(PageForm.TokenField, await client.TokenAsync("/sign-in"));
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("dao:geheim")));

        // Even the right site password sets up no account: it only opens /ops for machines.
        using var body = new FormUrlEncodedContent([new("name", "Mallory"), antiforgery]);
        using var response = await client.PostAsync(new Uri("/account/passkey/options", UriKind.Relative), body);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public void ARemovedPersonsInvitationsEndWithThem()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        Assert.True(store.TryCreate(NewAccount("a2", "Sam")));
        var fromSam = store.Invite("a2", "Robin");
        var fromAlex = store.Invite("a1", "Kim");

        Assert.True(store.Delete("a2"));

        Assert.Null(store.FindInvitation(fromSam));
        Assert.NotNull(store.FindInvitation(fromAlex));
    }

    [Fact]
    public void AnUnreadableFileFailsClosed()
    {
        File.WriteAllText(FilePath, "{ kaputt");
        var store = new AccountStore(FilePath, _time);

        Assert.False(store.IsEmpty);
        Assert.True(File.Exists(FilePath + ".defekt"));

        // The machine command repairs it.
        using var output = new StringWriter();
        Assert.True(AccountCommands.TryRun(["invite", "Alex"], new AccountStore(FilePath, _time), output, null));
        Assert.True(new AccountStore(FilePath, _time).IsEmpty);
    }

    [Fact]
    public void AStoreKeepsItsLastGoodStateWhenTheFileBreaks()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        File.WriteAllText(FilePath, "{ kaputt");
        File.SetLastWriteTimeUtc(FilePath, DateTime.UtcNow.AddSeconds(5));

        Assert.NotNull(store.Find("a1"));
        Assert.False(store.IsEmpty);
    }

    [Fact]
    public void OnlyOneFirstAccountIsCreated()
    {
        var store = new AccountStore(FilePath, _time);
        var first = NewAccount("a1", "Alex");
        first.OnlyAsFirst = true;
        var second = NewAccount("a2", "Sam");
        second.OnlyAsFirst = true;

        Assert.True(store.TryCreate(first));
        Assert.False(store.TryCreate(second));
    }

    [Fact]
    public void AnInvitationThatCouldNotBeUsedComesBack()
    {
        var store = new AccountStore(FilePath, _time);
        var token = store.Invite("setup", "Robin");
        var invitation = store.FindInvitation(token)!;
        Assert.True(store.RemoveInvitation(invitation.Id));

        store.RestoreInvitation(invitation);

        Assert.NotNull(store.FindInvitation(token));
    }

    [Theory]
    [InlineData(null, "/profile?welcome=1")]
    [InlineData("p1", "/profile/person/p1?welcome=1")]
    public void ANewPersonLandsOnTheirOwnSettings(string? person, string expected) =>
        Assert.Equal(expected, AccountEndpoints.WelcomePath(person));

    [Fact]
    public void OnlyAnAccountThatIsNotTheLastCanDeleteItself()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var me = store.Find("a1")!;
        Assert.False(AccessEndpoints.CanDeleteSelf(store, me));

        Assert.True(store.TryCreate(NewAccount("a2", "Robin")));
        Assert.True(AccessEndpoints.CanDeleteSelf(store, me));

        Assert.True(store.Delete("a2"));
        Assert.False(AccessEndpoints.CanDeleteSelf(store, me));

        // An account of another household keeps no access to household one's data (ADR 0036).
        var other = NewAccount("b1", "Kim");
        other.HouseholdId = "abcdefghij";
        Assert.True(store.TryCreate(other));
        Assert.False(AccessEndpoints.CanDeleteSelf(store, me));
        Assert.False(AccessEndpoints.CanDeleteSelf(store, store.Find("b1")!));
    }
}
