using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Deleting a person with diary and account in one step under the household gate (ADR 0027).</summary>
public sealed class PersonRemovalTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private readonly TestDataDir _dir = new("dao-removal-");
    private readonly HouseholdFolder _household;
    private readonly ProfileStore _people;
    private readonly AccountStore _accounts;
    private readonly DiaryStore _diary;
    private readonly PersonPhotoStore _photos;
    private readonly SubstitutePickStore _picks;
<<<<<<< HEAD
    private readonly History.HistoryStore _history;
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
=======
    private readonly DishVoteStore _votes;
>>>>>>> origin/master
    private readonly PersonProfile _robin;

    public PersonRemovalTests()
    {
        _household = new HouseholdFolder(_dir);
        _people = new ProfileStore(_household.PathOf("profiles.json"), _household.Gate);
        _accounts = new AccountStore(_household.PathOf(AccountStore.FileName), new ManualTimeProvider(), _household.Gate);
        _diary = new DiaryStore(_household.PathOf(DiaryStore.FileName), _household.Gate);
        _photos = new PersonPhotoStore(_household);
        _picks = new SubstitutePickStore(_household.PathOf(SubstitutePickStore.FileName), _household.Gate);
<<<<<<< HEAD
        _history = new History.HistoryStore(_household);
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
=======
        _votes = new DishVoteStore(_household);
>>>>>>> origin/master
        _ = _people.Save(ProfileStore.DefaultId, "Kim", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        Assert.True(_accounts.TryCreate(new Account { Id = "a1", Name = "Robin", SecurityStamp = "s", CreatedAt = Now }));
        _accounts.SetPerson("a1", _robin.Id);
        Assert.True(_diary.Add(new DiaryEntry("", _robin.Id, Now, DiaryKind.Meal, Title: "Gratin"), Now));
        Assert.True(_diary.Add(new DiaryEntry("", ProfileStore.DefaultId, Now, DiaryKind.Meal, Title: "Salat"), Now));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Delete_TakesDiaryAndAccountLinkAlong()
    {
<<<<<<< HEAD
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _history, Now));
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, Now));
=======
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));
>>>>>>> origin/master

        Assert.Null(_people.Find(_robin.Id));
        Assert.Empty(_diary.For(_robin.Id));
        _ = Assert.Single(_diary.For(ProfileStore.DefaultId));
        Assert.Null(_accounts.Find("a1")!.ProfileId);
    }

    [Fact]
    public void Delete_TakesTheirTasteChoicesAlong()
    {
        _picks.SetTaste("pasta", [_robin.Id, ProfileStore.DefaultId], taken: true);
        _picks.SetSplit("pasta", "sahne", split: true);

<<<<<<< HEAD
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _history, Now));
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, Now));
=======
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));
>>>>>>> origin/master

        Assert.Equal([ProfileStore.DefaultId], SubstitutePickStore.TastesOf(_picks.ForRecipe("pasta")));
        Assert.Equal(["sahne"], _picks.SplitsFor("pasta"));
    }

    [Fact]
    public void Delete_TakesTheirPicksInVotesAlong_PastOnesIncluded()
    {
        var yesterday = DateOnly.FromDateTime(Now.Date).AddDays(-1);
        var vote = _votes.Start(yesterday, MealSlot.Dinner, "alle", ["pasta", "suppe"], null, Now, yesterday);
        Assert.NotNull(_votes.Cast(vote.Id, _robin.Id, "pasta", yesterday));
        Assert.NotNull(_votes.Cast(vote.Id, ProfileStore.DefaultId, "suppe", yesterday));

        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));

        Assert.DoesNotContain(_robin.Id, File.ReadAllText(_votes.FilePath), StringComparison.Ordinal);
        Assert.Equal([ProfileStore.DefaultId], _votes.Past(yesterday.AddDays(1)).Single().Ballots.Keys);
    }

    [Fact]
    public void Delete_InAnotherHousehold_KeepsHomeAccountsLinked()
    {
        // The demo household (ADR 0038) has its own people, some with the same ids as at home.
<<<<<<< HEAD
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.DemoId, _household, _people, _accounts, _diary, _photos, _picks, _history, Now));
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.DemoId, _household, _people, _accounts, _diary, _photos, _picks, Now));
=======
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.DemoId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));
>>>>>>> origin/master

        Assert.Equal(_robin.Id, _accounts.Find("a1")!.ProfileId);
    }

    [Fact]
    public void Delete_UnknownPerson_TouchesNothing()
    {
<<<<<<< HEAD
        Assert.False(PersonRemoval.Delete("nobody", HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _history, Now));
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
        Assert.False(PersonRemoval.Delete("nobody", HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, Now));
=======
        Assert.False(PersonRemoval.Delete("nobody", HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));
>>>>>>> origin/master

        Assert.Equal(2, _people.GetAll().Count);
        _ = Assert.Single(_diary.For(_robin.Id));
        Assert.Equal(_robin.Id, _accounts.Find("a1")!.ProfileId);
    }

    [Fact]
    public void Delete_LastPerson_KeepsTheirDiary()
    {
<<<<<<< HEAD
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _history, Now));
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, Now));
=======
        Assert.True(PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));
>>>>>>> origin/master

<<<<<<< HEAD
        Assert.False(PersonRemoval.Delete(ProfileStore.DefaultId, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _history, Now));
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
        Assert.False(PersonRemoval.Delete(ProfileStore.DefaultId, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, Now));
=======
        Assert.False(PersonRemoval.Delete(ProfileStore.DefaultId, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));
>>>>>>> origin/master

        _ = Assert.Single(_people.GetAll());
        _ = Assert.Single(_diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task Delete_WaitsWhileTheHouseholdIsBusy()
    {
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = Task.Factory.StartNew(
            () =>
            {
                lock (_household.Gate)
                {
                    held.Set();
                    release.Wait();
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
        try
        {
            Assert.True(held.Wait(TimeSpan.FromSeconds(10)));

            // Only the delete runs here: reading a store now would wait for the gate too.
<<<<<<< HEAD
            var deleting = Task.Run(() => PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _history, Now));
||||||| 1c5db3a946266103d9430a3d06e1e9fc04a02a73
            var deleting = Task.Run(() => PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, Now));
=======
            var deleting = Task.Run(() => PersonRemoval.Delete(_robin.Id, HouseholdRegistry.HomeId, _household, _people, _accounts, _diary, _photos, _picks, _votes, Now));
>>>>>>> origin/master
            await Task.Delay(200);
            Assert.False(deleting.IsCompleted);

            release.Set();
            await holder;
            Assert.True(await deleting);
            Assert.Empty(_diary.For(_robin.Id));
        }
        finally
        {
            release.Set();
        }
    }
}
