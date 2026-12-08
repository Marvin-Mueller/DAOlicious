using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Recipes;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Wish 17e: a household sends a recipe to another one: membership, not a copy; their note,
/// photos and tolerated count go along; only between households that know each other.
/// </summary>
public sealed class RecipeSharingTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-share-").FullName;
    private readonly HouseholdRegistry _registry;
    private readonly SharedRecipes _shared;
    private readonly RecipeSharing _sharing;
    private readonly HouseholdEntry _neighbours;
    private readonly HouseholdEntry _cousins;

    public RecipeSharingTests()
    {
        var db = Path.Combine(_dir, "recipes.db");
        using (var conn = new SqliteConnection($"Data Source={db};Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
                    verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,
                    flags_json TEXT NOT NULL, instructions_json TEXT NOT NULL DEFAULT '[]',
                    prep_time_minutes INTEGER, cook_time_minutes INTEGER, rest_time_minutes INTEGER,
                    total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL);
                INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
                    VALUES ('gratin', 'Gratin', 'manual', 0, 0, '[]', '[]', '2026-12-08');
                CREATE TABLE recipe_households (recipe_id TEXT NOT NULL, household_id TEXT NOT NULL, added_at TEXT NOT NULL,
                    PRIMARY KEY (recipe_id, household_id));
                INSERT INTO recipe_households VALUES ('gratin', 'home', 'x');
                """;
            _ = cmd.ExecuteNonQuery();
        }

        _registry = new HouseholdRegistry(
            new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System),
            new HouseholdIndex(_dir, TimeProvider.System),
            (entry, dir) => new HouseholdStores(entry.Id, new HouseholdFolder(dir), TimeProvider.System));
        _neighbours = _registry.Index!.Create("Nachbarn");
        _cousins = _registry.Index.Create("Cousins");
        _shared = new SharedRecipes(db, Path.Combine(_dir, RecipePhotoStore.FolderName));
        _sharing = new RecipeSharing(_registry, _shared, TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private HouseholdStores Neighbours => _registry.Find(_neighbours.Id)!;

    [Fact]
    public void Targets_HouseholdOneSendsToItsHouseholds_TheyOnlyBack()
    {
        Assert.Equal(["Nachbarn", "Cousins"], _sharing.Targets(_registry.Home).Select(t => t.Name));
        Assert.Equal([HouseholdRegistry.HomeId], _sharing.Targets(Neighbours).Select(t => t.Id));
        var single = new HouseholdRegistry(_registry.Home);
        Assert.Empty(new RecipeSharing(single, _shared, TimeProvider.System).Targets(single.Home));
    }

    [Fact]
    public void Send_GivesThemTheRecipe_WithNotePhotosAndTheToleratedCount()
    {
        var home = _registry.Home;
        var (_, photo) = _shared.Value.Photos.Save(new MemoryStream(RecipeMediaTests.Jpeg), RecipeMediaTests.Jpeg.Length);
        home.Extras.SetNote("gratin", "Mit Hafersahne top.");
        home.Extras.AddPhotos("gratin", [photo!]);
        home.Extras.SetTried("gratin", "p1", tolerated: true, null, new DateOnly(2026, 12, 1));
        home.Extras.SetTried("gratin", "p2", tolerated: false, null, new DateOnly(2026, 12, 1));
        Assert.Null(_shared.For(_neighbours.Id).Query.GetById("gratin"));

        Assert.True(_sharing.Send(home, "gratin", _neighbours.Id));

        Assert.NotNull(_shared.For(_neighbours.Id).Query.GetById("gratin"));
        Assert.NotNull(_shared.Value.Query.GetById("gratin"));
        Assert.Null(_shared.For(_cousins.Id).Query.GetById("gratin"));
        var theirs = Neighbours.Extras.Get("gratin");
        Assert.Equal("Mit Hafersahne top.", theirs.Note);
        Assert.Equal((HouseholdRegistry.HomeId, 1, 2), (theirs.SharedFrom!.Household, theirs.SharedFrom.Tolerated, theirs.SharedFrom.Tried));
        Assert.Null(theirs.Tried);
        var copy = Assert.Single(theirs.Photos!);
        Assert.NotEqual(photo, copy);
        _ = Assert.NotNull(_shared.Value.Photos.Find(copy));
    }

    [Fact]
    public void Send_RefusesARecipeFromABook()
    {
        _registry.Home.Extras.SetBook("gratin", new BookReference("Kochen für alle", "A. Muster", "42"));

        Assert.True(RecipeSharing.IsFromBook(_registry.Home, "gratin"));
        Assert.False(_sharing.Send(_registry.Home, "gratin", _neighbours.Id));
        Assert.Null(_shared.For(_neighbours.Id).Query.GetById("gratin"));
        Assert.Null(Neighbours.Extras.Get("gratin").SharedFrom);
    }

    [Fact]
    public void Send_KeepsTheirOwnNote_AndLiftsTheirDeletedMark()
    {
        Neighbours.Extras.SetNote("gratin", "Unsere Notiz");
        Neighbours.Extras.SetDeleted("gratin", DateTimeOffset.UtcNow);
        _registry.Home.Extras.SetNote("gratin", "Eure Notiz");

        Assert.True(_sharing.Send(_registry.Home, "gratin", _neighbours.Id));

        var theirs = Neighbours.Extras.Get("gratin");
        Assert.Equal("Unsere Notiz", theirs.Note);
        Assert.Null(theirs.DeletedAt);
    }

    [Fact]
    public void Send_OnlyToAKnownHousehold_AndOnlyWhatTheSenderHas()
    {
        Assert.False(_sharing.Send(_registry.Home, "gratin", "unknownxyz"));
        Assert.False(_sharing.Send(_registry.Home, "fehlt", _neighbours.Id));
        Assert.False(_sharing.Send(Neighbours, "gratin", _cousins.Id));
        // The neighbours do not have it, so they cannot send it back.
        Assert.False(_sharing.Send(Neighbours, "gratin", HouseholdRegistry.HomeId));
        Assert.Null(SharedFromOf(_cousins.Id));
    }

    private RecipeSharedFrom? SharedFromOf(string household) => _registry.Find(household)!.Extras.Get("gratin").SharedFrom;
}
