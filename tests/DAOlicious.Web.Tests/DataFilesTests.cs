using System.Reflection;
using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>
/// No data silently drops out of the backup: every file store's file is in
/// <see cref="DataFiles.NextToProfiles"/> (or deliberately backed up another way), and
/// <c>deploy/restore-data.sh</c> puts every listed file back.
/// </summary>
public sealed class DataFilesTests
{
    /// <summary>Stores whose data the backup handles separately or deliberately leaves out.</summary>
    private static readonly Dictionary<string, string> Elsewhere = new(StringComparer.Ordinal)
    {
        ["ProfileStore"] = "profiles.json via HouseholdFiles.ProfilesPath",
        ["GroupStore"] = "groups.json via HouseholdFiles.GroupsPath",
        ["FeedbackStore"] = "ops/feedback.jsonl and ops/feedback-filed.jsonl",
        ["RecipePhotoStore"] = "recipe-photos/ with ?images=1, otherwise the volume snapshots",
        ["PersonPhotoStore"] = "person-photos/ with ?images=1, otherwise the volume snapshots",
        ["RecipeVoiceStore"] = "recipe-voices/, always in the backup",
        ["DraftStore"] = "import drafts are temporary and expire",
    };

    /// <summary>A store gets its file either as a path (string) or from the household folder (ADR 0027).</summary>
    private static IEnumerable<Type> FileStores() =>
        typeof(DataFiles).Assembly.GetTypes().Where(t =>
            t is { IsClass: true, IsAbstract: false }
            && t.Name.EndsWith("Store", StringComparison.Ordinal)
            && t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(string) || p.ParameterType == typeof(HouseholdFolder))));

    private static IEnumerable<string> FileNamesOf(Type store) =>
        store.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f is { IsLiteral: true } && f.FieldType == typeof(string) && f.Name.EndsWith("FileName", StringComparison.Ordinal))
            .Select(f => (string)f.GetRawConstantValue()!);

    [Fact]
    public void FindsTheKnownStores()
    {
        var names = FileStores().Select(t => t.Name).ToList();
        Assert.Contains("ShoppingShareStore", names);
        Assert.Contains("AccountStore", names);
        Assert.Contains("ProfileStore", names);
        Assert.Contains("MealPlanStore", names);
    }

    [Fact]
    public void EveryFileStore_IsBackedUp()
    {
        Assert.All(FileStores(), store =>
        {
            if (Elsewhere.ContainsKey(store.Name))
            {
                return;
            }

            var files = FileNamesOf(store).ToList();
            Assert.True(files.Count > 0, $"{store.Name} stores a file but has no FileName constant; add one and list it in DataFiles.NextToProfiles (or in Elsewhere with a reason).");
            Assert.All(files, f => Assert.Contains(f, DataFiles.NextToProfiles));
        });
    }

    [Fact]
    public void ListHasNoDuplicates() =>
        Assert.Equal(DataFiles.NextToProfiles.Count, DataFiles.NextToProfiles.Distinct(StringComparer.Ordinal).Count());

    [Fact]
    public void RestoreScript_PutsEveryFileBack()
    {
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "deploy", "restore-data.sh"));
        var loop = script.Split('\n').Single(l => l.StartsWith("for f in ", StringComparison.Ordinal));
        var restored = loop["for f in ".Length..loop.IndexOf(';', StringComparison.Ordinal)].Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.All(DataFiles.NextToProfiles, name => Assert.Contains(name, restored));
    }

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "deploy")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
