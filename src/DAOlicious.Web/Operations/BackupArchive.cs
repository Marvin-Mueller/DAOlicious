using System.Formats.Tar;
using System.IO.Compression;
using DAOlicious.Data;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Builds the backup bundle (tar.gz) in the layout that <c>deploy/restore-data.sh</c>
/// reads: <c>recipes.db</c>, <c>profiles.json</c>, <c>groups.json</c>, pending feedback, optionally
/// <c>shopping-list.json</c>, <c>markets.json</c>, <c>market-favourites.json</c>, <c>recipe-extras.json</c>,
/// <c>llm-role-cache.sqlite</c>, <c>accounts.db</c> and, with images, <c>recipe-images/</c> and <c>recipe-photos/</c>. SQLite files are consistent
/// snapshots, so a running import cannot produce a torn copy.
/// </summary>
public static class BackupArchive
{
    /// <summary>Writes the bundle and returns the number of recipes it contains.</summary>
    public static long Write(OpsPaths paths, bool includeImages, Stream output)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var work = Directory.CreateTempSubdirectory("dao-backup-");
        try
        {
            var db = Path.Combine(work.FullName, "recipes.db");
            DatabaseSnapshot.CopyTo(paths.DbPath, db);
            var recipes = DatabaseSnapshot.CountRecipes(db);

            using var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true);
            using var tar = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true);
            tar.WriteEntry(db, "recipes.db");
            AddIfExists(tar, paths.ProfilesPath, "profiles.json");
            AddIfExists(tar, paths.GroupsPath, "groups.json");
            // Feedback not yet filed as an issue (and the filed log) must not get lost.
            AddIfExists(tar, Path.Combine(paths.DataDir, "ops", "feedback.jsonl"), "ops/feedback.jsonl");
            AddIfExists(tar, Path.Combine(paths.DataDir, "ops", "feedback-filed.jsonl"), "ops/feedback-filed.jsonl");
            var configDir = Path.GetDirectoryName(Path.GetFullPath(paths.ProfilesPath))!;
            AddIfExists(tar, Path.Combine(configDir, "shopping-list.json"), "shopping-list.json");
            AddIfExists(tar, Path.Combine(configDir, "markets.json"), "markets.json");
            AddIfExists(tar, Path.Combine(configDir, "market-favourites.json"), "market-favourites.json");
            AddIfExists(tar, Path.Combine(configDir, Recipes.RecipeExtrasStore.FileName), Recipes.RecipeExtrasStore.FileName);
            var accounts = Path.Combine(paths.DataDir, Accounts.AccountsSetup.FileName);
            if (File.Exists(accounts))
            {
                var copy = Path.Combine(work.FullName, Accounts.AccountsSetup.FileName);
                DatabaseSnapshot.CopyTo(accounts, copy);
                tar.WriteEntry(copy, Accounts.AccountsSetup.FileName);
            }

            if (File.Exists(paths.LlmCachePath))
            {
                var cache = Path.Combine(work.FullName, "llm-role-cache.sqlite");
                DatabaseSnapshot.CopyTo(paths.LlmCachePath, cache);
                tar.WriteEntry(cache, "llm-role-cache.sqlite");
            }

            // Own photos only with ?bilder=1 like the images: the daily bundle is a GitHub
            // artifact (500 MB storage on the free plan). The Fly volume snapshots cover them.
            var photos = Path.Combine(paths.DataDir, Recipes.RecipePhotoStore.FolderName);
            if (includeImages && Directory.Exists(photos))
            {
                foreach (var file in Directory.EnumerateFiles(photos).Order(StringComparer.Ordinal))
                {
                    tar.WriteEntry(file, $"{Recipes.RecipePhotoStore.FolderName}/{Path.GetFileName(file)}");
                }
            }

            if (includeImages && Directory.Exists(paths.ImagesPath))
            {
                foreach (var file in Directory.EnumerateFiles(paths.ImagesPath, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                {
                    var relative = Path.GetRelativePath(paths.ImagesPath, file).Replace('\\', '/');
                    tar.WriteEntry(file, "recipe-images/" + relative);
                }
            }

            return recipes;
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static void AddIfExists(TarWriter tar, string path, string name)
    {
        if (File.Exists(path))
        {
            tar.WriteEntry(path, name);
        }
    }
}
