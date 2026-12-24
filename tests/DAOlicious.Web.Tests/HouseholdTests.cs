using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The household switch on a person page (default group) and invitations for one person:
/// people, household and access are one thing in the settings.
/// </summary>
public sealed class HouseholdTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-household-");

    public HouseholdTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void WithoutADefaultGroup_EverybodyButVisitorsIsHousehold_AndTheLastOneStays()
    {
        var groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        var people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        var ids = Enumerable.Range(1, 3).Select(n => people.Save(null, $"P{n}", IntoleranceSettings.Default).Id).ToList();
        foreach (var other in people.GetAll().Where(p => !ids.Contains(p.Id)).ToList())
        {
            _ = people.Delete(other.Id);
        }

        bool[] Household()
        {
            return [.. ids.Select(id => groups.InHousehold(id, people.GetAll()))];
        }

        Assert.Equal([true, true, true], Household());

        Assert.False(groups.SetInHousehold(ids[2], member: false, people.GetAll()));
        people.SetVisitor(ids[2], visitor: true);
        people.SetVisitor(ids[1], visitor: true);
        people.SetVisitor(ids[0], visitor: true);
        Assert.Equal([true, false, false], Household());
        Assert.Empty(groups.GetAll());

        // With only visitors left, they are the household: it never means nobody.
        Assert.True(people.Delete(ids[0]));
        Assert.Equal([false, true, true], Household());
    }

    private static readonly PersonProfile[] Stored =
        [.. new[] { "p1", "p2", "p3" }.Select(id => new PersonProfile(id, id, IntoleranceSettings.Default))];

    [Fact]
    public void TheSwitchNeverLeavesOnlyDeletedPeopleInTheHousehold()
    {
        var groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        _ = groups.Save(null, "Zuhause", ["p1", "deleted"], isDefault: true);

        Assert.True(groups.SetInHousehold("p1", member: false, Stored));

        Assert.True(groups.InHousehold("p1", Stored));
    }

    [Fact]
    public void TheSwitchAddsAndRemoves_ButNeverEmptiesTheHousehold()
    {
        var groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        var home = groups.Save(null, "Zuhause", ["p1"], isDefault: true);

        _ = groups.SetInHousehold("p2", member: true, Stored);
        Assert.Equal(["p1", "p2"], groups.Default!.MemberIds);
        Assert.Equal("Zuhause", groups.Default.Name);
        Assert.Equal(home.Id, groups.Default.Id);

        _ = groups.SetInHousehold("p1", member: false, Stored);
        _ = groups.SetInHousehold("p2", member: false, Stored);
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

        _ = groups.SetInHousehold("p1", member: true, Stored);
        _ = groups.SetInHousehold("p3", member: false, Stored);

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
