using DAOlicious.Web.Accounts;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The household switch on a person page (default group) and invitations for one person:
/// people, household and access are one thing in the settings.
/// </summary>
public sealed class HouseholdTests : IDisposable
{
    private static readonly string[] Everyone = ["p1", "p2", "p3"];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-household-" + Guid.NewGuid().ToString("N"));

    public HouseholdTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void WithoutADefaultGroup_EverybodyButVisitorsIsHousehold_AndTheLastOneStays()
    {
        var groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        var people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        var ids = new[] { "A", "B", "C" }.Select(name => people.Save(null, name, DAOlicious.Domain.IntoleranceSettings.Default).Id).ToList();
        foreach (var other in people.GetAll().Where(p => !ids.Contains(p.Id)).ToList())
        {
            _ = people.Delete(other.Id);
        }

        bool[] Household() => [.. ids.Select(id => groups.InHousehold(id, people.GetAll()))];
        Assert.Equal([true, true, true], Household());

        Assert.False(groups.SetInHousehold(ids[2], member: false));
        people.SetVisitor(ids[2], visitor: true);
        people.SetVisitor(ids[1], visitor: true);
        people.SetVisitor(ids[0], visitor: true);
        Assert.Equal([true, false, false], Household());
        Assert.Empty(groups.GetAll());

        // With only visitors left, they are the household: it never means nobody.
        Assert.True(people.Delete(ids[0]));
        Assert.Equal([false, true, true], Household());
    }

    [Fact]
    public void TheSwitchAddsAndRemoves_ButNeverEmptiesTheHousehold()
    {
        var groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        var home = groups.Save(null, "Zuhause", ["p1"], isDefault: true);

        groups.SetInHousehold("p2", member: true);
        Assert.Equal(["p1", "p2"], groups.Default!.MemberIds);
        Assert.Equal("Zuhause", groups.Default.Name);
        Assert.Equal(home.Id, groups.Default.Id);

        groups.SetInHousehold("p1", member: false);
        groups.SetInHousehold("p2", member: false);
        Assert.Equal(["p2"], groups.Default!.MemberIds);
    }

    [Fact]
    public void SavingSomeoneWhoIsAlreadyInTheHousehold_LeavesTheFileAlone()
    {
        var path = Path.Combine(_dir, "groups.json");
        var groups = new GroupStore(path);
        _ = groups.Save(null, "Zuhause", ["p1", "p2"], isDefault: true);
        var before = DateTime.UtcNow.AddHours(-1);
        File.SetLastWriteTimeUtc(path, before);

        groups.SetInHousehold("p1", member: true);
        groups.SetInHousehold("p3", member: false);

        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
        Assert.Equal(["p1", "p2"], groups.Default!.MemberIds);
    }

    [Fact]
    public void AnInvitationFromAPersonPage_RemembersThePerson_ButADeviceLinkDoesNot()
    {
        var store = new AccountStore(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System);

        var forRobin = store.FindInvitation(store.Invite("a1", "Robin", forProfileId: "p2"))!;
        var device = store.FindInvitation(store.Invite("a1", forAccountId: "a1", forProfileId: "p2"))!;

        Assert.Equal("p2", forRobin.ForProfileId);
        Assert.Null(device.ForProfileId);
        Assert.Equal("p2", new AccountStore(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System)
            .OpenInvitations().Single(i => i.Id == forRobin.Id).ForProfileId);
    }
}
