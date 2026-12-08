using System.IO.Compression;
using System.Text;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Import;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Restore from the ZIP": the export's household files come back, nothing else, and nothing is lost.</summary>
public sealed class DataRestoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 23, 0, 0, TimeSpan.Zero);

    private readonly string _from = Path.Combine(Path.GetTempPath(), "dao-restore-from-" + Guid.NewGuid().ToString("N"));
    private readonly string _to = Path.Combine(Path.GetTempPath(), "dao-restore-to-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();

    public DataRestoreTests()
    {
        _ = Directory.CreateDirectory(_from);
        _ = Directory.CreateDirectory(_to);
    }

    public void Dispose()
    {
        foreach (var dir in new[] { _from, _to })
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void ExportThenRestore_BringsTheHouseholdBack_AndTheStoresReadIt()
    {
        var people = new ProfileStore(Path.Combine(_from, "profiles.json"));
        _ = people.Save("kim", "Kim", IntoleranceSettings.Default);
        File.WriteAllText(Path.Combine(_from, ShoppingListStore.FileName), """[{"text":"Reis"}]""");

        var result = Restore(Export());

        Assert.Null(result.Problem);
        Assert.Equal(2, result.Files);
        var restored = new ProfileStore(Path.Combine(_to, "profiles.json"));
        Assert.Contains(restored.GetAll(), p => p.Name == "Kim");
        Assert.Equal("""[{"text":"Reis"}]""", File.ReadAllText(Path.Combine(_to, ShoppingListStore.FileName)));
    }

    [Fact]
    public void ARunningStore_SeesTheRestoredFile()
    {
        var target = new ProfileStore(Path.Combine(_to, "profiles.json"));
        _ = target.Save("alt", "Alt", IntoleranceSettings.Default);
        Assert.Contains(target.GetAll(), p => p.Name == "Alt");
        _ = new ProfileStore(Path.Combine(_from, "profiles.json")).Save("neu", "Neu", IntoleranceSettings.Default);

        _ = Restore(Export());

        Assert.Contains(target.GetAll(), p => p.Name == "Neu");
        Assert.DoesNotContain(target.GetAll(), p => p.Name == "Alt");
    }

    [Fact]
    public void ReplacedFiles_AreKeptInABackup_AndFilesNotInTheZipMoveThere()
    {
        File.WriteAllText(Path.Combine(_from, "profiles.json"), "[]");
        File.WriteAllText(Path.Combine(_to, "profiles.json"), """[{"id":"alt"}]""");
        File.WriteAllText(Path.Combine(_to, MealPlanStore.FileName), """[{"day":"x"}]""");

        _ = Restore(Export());

        var backup = Path.Combine(_to, DataRestore.BackupFolder, "20261207-230000-000");
        Assert.Equal("""[{"id":"alt"}]""", File.ReadAllText(Path.Combine(backup, "profiles.json")));
        Assert.Equal("""[{"day":"x"}]""", File.ReadAllText(Path.Combine(backup, MealPlanStore.FileName)));
        Assert.False(File.Exists(Path.Combine(_to, MealPlanStore.FileName)));
        Assert.Equal("[]", File.ReadAllText(Path.Combine(_to, "profiles.json")));
    }

    [Fact]
    public void SignInData_SharedLink_AndDiary_AreNeverWritten_EvenIfTheZipHasThem()
    {
        var zip = Zip(new()
        {
            ["export.json"] = "{}",
            ["profiles.json"] = "[]",
            [AccountStore.FileName] = """[{"id":"evil"}]""",
            [ShoppingShareStore.FileName] = """{"token":"x"}""",
            [DiaryStore.FileName] = "[]",
            ["../outside.json"] = "[]",
        });

        var result = Restore(zip);

        Assert.Null(result.Problem);
        Assert.Equal(1, result.Files);
        Assert.False(File.Exists(Path.Combine(_to, AccountStore.FileName)));
        Assert.False(File.Exists(Path.Combine(_to, ShoppingShareStore.FileName)));
        Assert.False(File.Exists(Path.Combine(_to, DiaryStore.FileName)));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(_to)!, "outside.json")));
    }

    [Fact]
    public void AZipThatIsNotAnExport_ChangesNothing()
    {
        File.WriteAllText(Path.Combine(_to, "profiles.json"), "[1]");

        var result = Restore(Zip(new() { ["profiles.json"] = "[]" }));

        Assert.Equal(RestoreProblem.NotAnExport, result.Problem);
        Assert.Equal("[1]", File.ReadAllText(Path.Combine(_to, "profiles.json")));
        Assert.False(Directory.Exists(Path.Combine(_to, DataRestore.BackupFolder)));
    }

    [Fact]
    public void BrokenJson_OrNoZipAtAll_ChangesNothing()
    {
        File.WriteAllText(Path.Combine(_to, "profiles.json"), "[1]");

        var broken = Restore(Zip(new() { ["export.json"] = "{}", ["profiles.json"] = "[", }));
        var notZip = Restore(Encoding.UTF8.GetBytes("hello"));

        Assert.Equal(RestoreProblem.Unreadable, broken.Problem);
        Assert.Equal(RestoreProblem.Unreadable, notZip.Problem);
        Assert.Equal("[1]", File.ReadAllText(Path.Combine(_to, "profiles.json")));
    }

    [Fact]
    public void AnOversizedFile_IsRefused()
    {
        var huge = "[" + new string(' ', (int)DataRestore.MaxEntryBytes) + "]";

        var result = Restore(Zip(new() { ["export.json"] = "{}", ["profiles.json"] = huge }));

        Assert.Equal(RestoreProblem.TooLarge, result.Problem);
        Assert.False(File.Exists(Path.Combine(_to, "profiles.json")));
    }

    [Fact]
    public void MissingRecipes_WithALink_AreQueued_OwnOnesAndPresentOnesAreNot()
    {
        _query.Setup("da", new RecipeDetail("da", "Da", "https://www.chefkoch.de/rezepte/1/da.html", Verdict.Green, false, [], [], []));
        var result = new RestoreResult(null, 1,
        [
            new("da", "https://www.chefkoch.de/rezepte/1/da.html"),
            new("chefkoch-2", "https://www.chefkoch.de/rezepte/2/neu.html"),
            new("eigen-1", null),
            new("komisch", "ftp://example.org/x"),
        ]);
        var jobs = new ImportJobScheduler(TimeProvider.System);

        var (queued, own, missing) = DataRestoreEndpoints.QueueMissing(result, _query, jobs, Drafts());

        Assert.Equal(1, queued);
        Assert.Equal(0, own);
        Assert.Equal(2, missing);
        Assert.Equal("https://www.chefkoch.de/rezepte/2/neu.html", Assert.Single(jobs.Recent(10)).Url);
    }

    [Fact]
    public void AnExportWithoutProfiles_IsStillAnExport()
    {
        // A fresh instance never wrote profiles.json, so "Download everything" leaves it out.
        File.WriteAllText(Path.Combine(_from, ShoppingListStore.FileName), """[{"text":"Reis"}]""");
        File.WriteAllText(Path.Combine(_to, "profiles.json"), """[{"id":"alt"}]""");

        var result = Restore(Export());

        Assert.Null(result.Problem);
        Assert.Equal(1, result.Files);
        Assert.Equal("""[{"text":"Reis"}]""", File.ReadAllText(Path.Combine(_to, ShoppingListStore.FileName)));
    }

    [Fact]
    public void TheSameLinkTwice_IsQueuedOnce()
    {
        var result = new RestoreResult(null, 1,
        [
            new("chefkoch-2", "https://www.chefkoch.de/rezepte/2/neu.html"),
            new("chefkoch-2b", "https://www.chefkoch.de/rezepte/2/neu.html"),
        ]);
        var jobs = new ImportJobScheduler(TimeProvider.System);

        var (queued, _, missing) = DataRestoreEndpoints.QueueMissing(result, _query, jobs, Drafts());

        Assert.Equal(1, queued);
        Assert.Equal(0, missing);
        _ = Assert.Single(jobs.Recent(10));
    }

    [Fact]
    public void RecipeLinks_ComeFromTheExportedRecipeList()
    {
        _query.Items.Add(new RecipeListItem("a", "Apfelkuchen", "https://example.org/a", Verdict.Green, false, []));
        _query.Setup("a", new RecipeDetail("a", "Apfelkuchen", "https://example.org/a", Verdict.Green, false, [], [], []));
        File.WriteAllText(Path.Combine(_from, "profiles.json"), "[]");

        var result = Restore(Export());

        Assert.Equal("https://example.org/a", Assert.Single(result.RecipeLinks).SourceUrl);
    }

    [Fact]
    public void TheExportedDiary_ComesBackOnlyForPeopleTheAccountMaySee_WithoutDoubles()
    {
        File.WriteAllText(Path.Combine(_from, "profiles.json"), "[]");
        DiaryEntry[] exported =
        [
            new("m1", "kim", Now.AddDays(-2), DiaryKind.Meal, Title: "Risotto", Foods: [new DiaryFood("Reis")]),
            new("c1", "kim", Now.AddDays(-1), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2),
            new("r1", "robin", Now.AddDays(-1), DiaryKind.Meal, Title: "Robins Essen"),
            new("old", "kim", Now.AddDays(-DiaryStore.KeepDays - 1), DiaryKind.Meal, Title: "Zu alt"),
        ];
        var result = Restore(Export(exported));
        Assert.Equal(4, result.Diary?.Count);
        Assert.False(File.Exists(Path.Combine(_to, DiaryStore.FileName)));

        var diary = new DiaryStore(Path.Combine(_to, DiaryStore.FileName));
        _ = diary.Add(new DiaryEntry("c1", "kim", Now.AddDays(-1), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2), Now);

        Assert.Equal(1, diary.Restore(result.Diary!, new HashSet<string>(["kim"], StringComparer.Ordinal), Now));
        Assert.Equal(["c1", "m1"], diary.For("kim").Select(e => e.Id));
        Assert.Equal("Reis", Assert.Single(diary.For("kim")[1].Foods!).Name);
        Assert.Empty(diary.For("robin"));
        // Restoring the same ZIP again adds nothing for Kim; Robin's entry only once allowed.
        Assert.Equal(0, diary.Restore(result.Diary!, new HashSet<string>(["kim"], StringComparer.Ordinal), Now));
        Assert.Equal(1, diary.Restore(result.Diary!, new HashSet<string>(["kim", "robin"], StringComparer.Ordinal), Now));
    }

    [Fact]
    public void AnExportWithoutDiary_RestoresNoEntries()
    {
        File.WriteAllText(Path.Combine(_from, "profiles.json"), "[]");

        var result = Restore(Export());

        Assert.Empty(result.Diary ?? []);
    }

    private DraftStore Drafts() => new(Path.Combine(_to, "import-drafts"), TimeProvider.System);

    private byte[] Export(IReadOnlyList<DiaryEntry>? diary = null)
    {
        using var output = new MemoryStream();
        _ = DataExport.Write(Paths(_from), _query, new Dictionary<string, RecipeExtras>(StringComparer.Ordinal), output, Now, diary);
        return output.ToArray();
    }

    private RestoreResult Restore(byte[] zip)
    {
        using var stream = new MemoryStream(zip);
        return DataRestore.Restore(Paths(_to), stream, Now);
    }

    private static OpsPaths Paths(string dir) => new(
        Path.Combine(dir, "recipes.db"), Path.Combine(dir, "profiles.json"), Path.Combine(dir, "groups.json"),
        Path.Combine(dir, "recipe-images"), "test", Now);

    private static byte[] Zip(Dictionary<string, string> entries)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return output.ToArray();
    }
}
