using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which own recipes the meal sheet offers first and a plate photo may match (wish 38b, docs/features/plate-photo.md).</summary>
public sealed class PlateCandidatesTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    [Fact]
    public void Order_PutsTodayFavouritesAndRecentFirst_ThenTheRestByTitle_EachOnce()
    {
        (string, string)[] all = [("z", "Zucchini-Pasta"), ("a", "Apfelkuchen"), ("p", "Pilzrisotto"), ("f", "Fenchelsalat"), ("r", "Rösti"), ("c", "Curry")];

        var order = PlateCandidates.Order(planned: ["p", "gone"], cooked: ["c", "p"], favorites: ["f"], recent: ["r", "c"], all);

        Assert.Equal(["p", "c", "f", "r", "a", "z"], order);
    }

    [Fact]
    public void Order_IsCapped()
    {
        var all = Enumerable.Range(0, 200).Select(i => ($"id{i:D3}", $"Rezept {i:D3}"));

        var order = PlateCandidates.Order([], [], [], ["id199"], all);

        Assert.Equal(PlateCandidates.MaxRecipes, order.Count);
        Assert.Equal("id199", order[0]);
    }

    [Fact]
    public void CookedOn_IsAnAnswerOrStarsFromThatDay_NotFromTheTrash()
    {
        Dictionary<string, RecipeExtras> extras = new()
        {
            ["tried"] = new("tried", Tried: [new TriedEntry("kim", true, Today)]),
            ["stars"] = new("stars", Ratings: [new RatingEntry("kim", 4, Today)]),
            ["yesterday"] = new("yesterday", Tried: [new TriedEntry("kim", true, Today.AddDays(-1))]),
            ["trashed"] = new("trashed", DeletedAt: DateTimeOffset.UnixEpoch, Tried: [new TriedEntry("kim", true, Today)]),
            ["fav"] = new("fav", Favorite: true),
        };

        Assert.Equal(["stars", "tried"], PlateCandidates.CookedOn(extras, Today));
    }

    [Fact]
    public void LoggedSince_IsThePersonsRecipeMeals_NewestFirst()
    {
        var at = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        DiaryEntry[] entries =
        [
            new("1", "kim", at.AddDays(-2), DiaryKind.Meal, "old"),
            new("2", "kim", at, DiaryKind.Meal, "new"),
            new("3", "kim", at.AddDays(-1), DiaryKind.Meal, "old"),
            new("4", "kim", at.AddDays(-40), DiaryKind.Meal, "ancient"),
            new("5", "kim", at, DiaryKind.Meal, Title: "Käsebrot"),
        ];

        var ids = PlateCandidates.LoggedSince(entries, Today.AddDays(-30), a => DateOnly.FromDateTime(a.UtcDateTime));

        Assert.Equal(["new", "old"], ids);
    }

    [Fact]
    public void Ingredients_AreDistinctAndCapped()
    {
        string?[] names = ["Reis", "reis", " ", null, "A", "B", "C", "D", "E", "F", "G", "H"];

        Assert.Equal(["Reis", "A", "B", "C", "D", "E", "F", "G"], PlateCandidates.Ingredients(names));
    }
}

/// <summary>Plate folders in the draft store (wish 38b, docs/features/plate-photo.md).</summary>
public sealed class DraftStorePlateTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-plate-drafts-" + Guid.NewGuid().ToString("N"));
    private readonly DraftStore _store;

    public DraftStorePlateTests()
    {
        _store = new DraftStore(_dir, TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private async Task<string> CreateAsync()
    {
        await using var photo = new MemoryStream([1, 2, 3]);
        return await _store.CreatePlateAsync(new DraftFile("teller.jpg", "image/jpeg", photo), "kim",
            [new PlateRecipe("pasta", "Pasta", ["Zucchini"])], CancellationToken.None);
    }

    [Fact]
    public async Task Plate_BelongsToItsPerson_HasNoMatchUntilRead_AndNeverShowsAsAnOpenDraft()
    {
        var id = await CreateAsync();

        Assert.True(_store.IsPlateOf(id, "kim"));
        Assert.False(_store.IsPlateOf(id, "robin"));
        Assert.Null(_store.PlateMatchOf(id, "kim"));
        Assert.Contains("\"pasta\"", await File.ReadAllTextAsync(Path.Combine(_store.FolderOf(id), "plate-candidates.json")), StringComparison.Ordinal);
        Assert.Empty(_store.Open());
        Assert.Empty(_store.OpenMenus());
    }

    [Fact]
    public async Task Match_IsReadForItsPersonOnly_AndDeletingTakesTheFolder()
    {
        var id = await CreateAsync();
        await File.WriteAllTextAsync(Path.Combine(_store.FolderOf(id), "candidates.json"), """{"v":1,"recipes":["pasta"]}""");

        Assert.Equal(["pasta"], _store.PlateMatchOf(id, "kim"));
        Assert.Null(_store.PlateMatchOf(id, "robin"));

        _store.DeletePlate(id, "robin");
        Assert.True(Directory.Exists(_store.FolderOf(id)));
        _store.DeletePlate(id, "kim");
        Assert.False(Directory.Exists(_store.FolderOf(id)));
    }

    [Fact]
    public async Task OldPlates_AreNoLongerOffered()
    {
        var id = await CreateAsync();
        Directory.SetLastWriteTimeUtc(_store.FolderOf(id), DateTime.UtcNow - DraftStore.PlateLifetime - TimeSpan.FromMinutes(1));

        Assert.False(_store.IsPlateOf(id, "kim"));
    }

    [Fact]
    public void ReceiptsAndRecipeDrafts_AreNoPlates() => Assert.False(_store.IsPlateOf("../x", "kim"));
}
