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
    public void WithoutADefaultGroup_EverybodyIsHousehold_AndTakingSomeoneOutCreatesIt()
    {
        var groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        Assert.True(groups.InHousehold("p3"));

        groups.SetInHousehold("p1", member: true, Everyone, "Haushalt");
        Assert.Null(groups.Default);

        groups.SetInHousehold("p3", member: false, Everyone, "Haushalt");
        var home = Assert.IsType<DAOlicious.Domain.CookingGroup>(groups.Default);
        Assert.Equal("Haushalt", home.Name);
        Assert.Equal(["p1", "p2"], home.MemberIds);
        Assert.False(groups.InHousehold("p3"));
    }

    [Fact]
    public void TheSwitchAddsAndRemoves_ButNeverEmptiesTheHousehold()
    {
        var groups = new GroupStore(Path.Combine(_dir, "groups.json"));
        var home = groups.Save(null, "Zuhause", ["p1"], isDefault: true);

        groups.SetInHousehold("p2", member: true, Everyone, "Haushalt");
        Assert.Equal(["p1", "p2"], groups.Default!.MemberIds);
        Assert.Equal("Zuhause", groups.Default.Name);
        Assert.Equal(home.Id, groups.Default.Id);

        groups.SetInHousehold("p1", member: false, Everyone, "Haushalt");
        groups.SetInHousehold("p2", member: false, Everyone, "Haushalt");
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

        groups.SetInHousehold("p1", member: true, Everyone, "Haushalt");
        groups.SetInHousehold("p3", member: false, Everyone, "Haushalt");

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
