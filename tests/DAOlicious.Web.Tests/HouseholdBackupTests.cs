using System.Formats.Tar;
using System.IO.Compression;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Web.Tests;

/// <summary>
/// ADR 0036, decision 9: backup, export and restore work per household. The backup carries
/// every kept household (household one at the top, others under <c>households/&lt;id&gt;/</c>);
/// export and restore read and write only the household they are given.
/// </summary>
public sealed class HouseholdBackupTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 11, 0, 0, TimeSpan.Zero);

    private readonly TestDataDir _dir = new("dao-household-backup-");

    public HouseholdBackupTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    private string OtherDir => Path.Combine(_dir, HouseholdFiles.HouseholdsFolder, "zweit");

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Fact]
    public void FilesOfAHousehold_AreItsFolder_WithTheConfiguredPeopleFile()
    {
        var stores = new HouseholdStores("zweit", new HouseholdFolder(OtherDir), TimeProvider.System, "leute.json");

        var files = HouseholdFiles.Of(stores);

        Assert.Equal("zweit", files.Id);
        Assert.Equal(Path.Combine(OtherDir, "leute.json"), files.ProfilesPath);
        Assert.Equal(Path.Combine(OtherDir, "groups.json"), files.GroupsPath);
        Assert.All(files.All(), f => Assert.StartsWith(OtherDir, f.Path, StringComparison.Ordinal));
        Assert.Contains(files.All(), f => f is { Name: "profiles.json" } && f.Path.EndsWith("leute.json", StringComparison.Ordinal));
        Assert.Equal(DataFiles.NextToProfiles.Count + 2, files.All().Count());
    }

    [Fact]
    public void FilesFromTheStartUpPaths_AreHouseholdOnes()
    {
        var paths = new OpsPaths(Path.Combine(_dir, "recipes.db"), Path.Combine(_dir, "profiles.json"),
            Path.Combine(_dir, "groups.json"), Path.Combine(_dir, "recipe-images"), "test", Now);
        var home = new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);

        Assert.Equal(HouseholdFiles.Of(home), HouseholdFiles.Of(paths));
        Assert.Equal(paths.GroupsPath, HouseholdFiles.Of(paths).GroupsPath);
    }

    [Fact]
    public void OnlyKeptHouseholds_AreBackedUp_NotTheDemoOne()
    {
        var home = new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);
        var registry = new HouseholdRegistry(home);
        registry.UseDemo(new HouseholdStores(HouseholdRegistry.DemoId, new HouseholdFolder(OtherDir), TimeProvider.System));

        Assert.Equal([HouseholdRegistry.HomeId], registry.Kept.Select(h => h.Id));
    }

    [Fact]
    public void Backup_PutsHouseholdOneAtTheTop_AndOthersInTheirOwnFolder()
    {
        _ = Directory.CreateDirectory(OtherDir);
        File.WriteAllText(Path.Combine(_dir, "profiles.json"), "[]");
        File.WriteAllText(Path.Combine(_dir, ShoppingListStore.FileName), "[]");
        File.WriteAllText(Path.Combine(OtherDir, "profiles.json"), "[]");
        File.WriteAllText(Path.Combine(OtherDir, RecipeExtrasStore.FileName), "{}");
        var paths = Paths();

        var entries = Backup(paths, HouseholdFiles.Of(paths), new HouseholdFiles("zweit", OtherDir, Path.Combine(OtherDir, "profiles.json")));

        Assert.Contains("profiles.json", entries);
        Assert.Contains(ShoppingListStore.FileName, entries);
        Assert.Contains("households/zweit/profiles.json", entries);
        Assert.Contains($"households/zweit/{RecipeExtrasStore.FileName}", entries);
        Assert.DoesNotContain($"households/zweit/{ShoppingListStore.FileName}", entries);
        Assert.DoesNotContain(RecipeExtrasStore.FileName, entries);
    }

    [Fact]
    public void ProfilePhotos_AreInTheBackupWithImages_PerHousehold()
    {
        foreach (var dir in new[] { _dir, OtherDir })
        {
            var photos = Directory.CreateDirectory(Path.Combine(dir, DAOlicious.Web.Profiles.PersonPhotoStore.FolderName)).FullName;
            File.WriteAllText(Path.Combine(photos, dir == _dir ? "home.jpg" : "zweit.jpg"), "jpg");
        }

        var paths = Paths();
        HouseholdFiles[] households = [HouseholdFiles.Of(paths), new("zweit", OtherDir, Path.Combine(OtherDir, "profiles.json"))];

        var entries = Backup(paths, true, households);
        Assert.Contains("person-photos/home.jpg", entries);
        Assert.Contains("households/zweit/person-photos/zweit.jpg", entries);
        Assert.DoesNotContain(Backup(paths, households), e => e.Contains("person-photos", StringComparison.Ordinal));
    }

    [Fact]
    public void Recordings_AreInEveryBackup_PerHousehold()
    {
        foreach (var dir in new[] { _dir, OtherDir })
        {
            var voices = Directory.CreateDirectory(Path.Combine(dir, RecipeVoiceStore.FolderName)).FullName;
            File.WriteAllText(Path.Combine(voices, dir == _dir ? "home.m4a" : "zweit.m4a"), "m4a");
        }

        var paths = Paths();
        var entries = Backup(paths, HouseholdFiles.Of(paths), new HouseholdFiles("zweit", OtherDir, Path.Combine(OtherDir, "profiles.json")));

        Assert.Contains("recipe-voices/home.m4a", entries);
        Assert.Contains("households/zweit/recipe-voices/zweit.m4a", entries);
    }

    [Fact]
    public void ExportAndRestore_StayInTheirHousehold()
    {
        var home = new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);
        var other = new HouseholdStores("zweit", new HouseholdFolder(OtherDir), TimeProvider.System);
        _ = home.People.Save("robin", "Robin", IntoleranceSettings.Default);
        _ = other.People.Save("sam", "Sam", IntoleranceSettings.Default);

        using var zip = new MemoryStream();
        _ = DataExport.Write(HouseholdFiles.Of(other), "test", new FakeRecipeQuery(),
            new Dictionary<string, RecipeExtras>(StringComparer.Ordinal), zip, Now);

        using (var archive = new ZipArchive(new MemoryStream(zip.ToArray()), ZipArchiveMode.Read))
        {
            using var reader = new StreamReader(archive.GetEntry("profiles.json")!.Open());
            var people = reader.ReadToEnd();
            Assert.Contains("Sam", people, StringComparison.Ordinal);
            Assert.DoesNotContain("Robin", people, StringComparison.Ordinal);
        }

        // Restoring household two's ZIP into household two leaves household one alone.
        _ = other.People.Save("neu", "Neu", IntoleranceSettings.Default);
        zip.Position = 0;
        var result = DataRestore.Restore(HouseholdFiles.Of(other), zip, Now);

        Assert.Null(result.Problem);
        Assert.DoesNotContain(other.People.GetAll(), p => p.Name == "Neu");
        Assert.Contains(other.People.GetAll(), p => p.Name == "Sam");
        Assert.Contains(home.People.GetAll(), p => p.Name == "Robin");
        Assert.DoesNotContain(home.People.GetAll(), p => p.Name == "Sam");
        Assert.True(Directory.Exists(Path.Combine(OtherDir, DataRestore.BackupFolder)));
        Assert.False(Directory.Exists(Path.Combine(_dir, DataRestore.BackupFolder)));
    }

    private OpsPaths Paths()
    {
        var db = Path.Combine(_dir, "recipes.db");
        using (var conn = new SqliteConnection($"Data Source={db}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "CREATE TABLE recipes (id TEXT PRIMARY KEY)";
            _ = cmd.ExecuteNonQuery();
        }

        return new OpsPaths(db, Path.Combine(_dir, "profiles.json"), Path.Combine(_dir, "groups.json"),
            Path.Combine(_dir, "recipe-images"), "test", Now);
    }

    private static List<string> Backup(OpsPaths paths, params HouseholdFiles[] households) => Backup(paths, false, households);

    private static List<string> Backup(OpsPaths paths, bool images, params HouseholdFiles[] households)
    {
        using var output = new MemoryStream();
        _ = BackupArchive.Write(paths, households, includeImages: images, output);
        output.Position = 0;
        using var gzip = new GZipStream(output, CompressionMode.Decompress);
        using var tar = new TarReader(gzip);
        List<string> names = [];
        while (tar.GetNextEntry() is { } entry)
        {
            names.Add(entry.Name);
        }

        return names;
    }
}
