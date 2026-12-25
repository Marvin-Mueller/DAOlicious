using System.Formats.Tar;
using System.IO.Compression;
using DAOlicious.Data;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Builds the backup bundle (tar.gz) in the layout that <c>deploy/restore-data.sh</c>
/// reads: <c>recipes.db</c> (with every household's recipe memberships), household one's
/// <c>profiles.json</c>, <c>groups.json</c> and files of <see cref="DataFiles.NextToProfiles"/>
/// at the top, every further household's files under <c>households/&lt;id&gt;/</c> (ADR 0036,
/// decision 9), each household's voice recordings (<c>recipe-voices/</c>), pending feedback, optionally <c>llm-role-cache.sqlite</c> and, with images,
/// <c>recipe-images/</c> and <c>recipe-photos/</c>. SQLite files are consistent snapshots, so a
/// running import cannot produce a torn copy.
/// </summary>
public static class BackupArchive
{
    /// <summary>Writes the bundle and returns the number of recipes it contains.</summary>
    /// <param name="paths">Recipe DB, caches and images.</param>
    /// <param name="households">The kept households (<see cref="Household.HouseholdRegistry.Kept"/>).</param>
    /// <param name="includeImages">Also recipe images and own photos.</param>
    /// <param name="output">Stream the bundle goes to.</param>
    public static long Write(OpsPaths paths, IEnumerable<HouseholdFiles> households, bool includeImages, Stream output)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(households);
        var work = Directory.CreateTempSubdirectory("dao-backup-");
        try
        {
            var db = Path.Combine(work.FullName, "recipes.db");
            DatabaseSnapshot.CopyTo(paths.DbPath, db);
            var recipes = DatabaseSnapshot.CountRecipes(db);

            using var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true);
            using var tar = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true);
            tar.WriteEntry(db, "recipes.db");
            // Feedback not yet filed as an issue (and the filed log) must not get lost.
            AddIfExists(tar, Path.Combine(paths.DataDir, "ops", "feedback.jsonl"), "ops/feedback.jsonl");
            AddIfExists(tar, Path.Combine(paths.DataDir, "ops", "feedback-filed.jsonl"), "ops/feedback-filed.jsonl");
            foreach (var household in households)
            {
                // Household one at the top, as restore-data.sh and old bundles expect.
                var prefix = household.Id == Household.HouseholdRegistry.HomeId ? string.Empty : $"{HouseholdFiles.HouseholdsFolder}/{household.Id}/";
                foreach (var (name, path) in household.All())
                {
                    AddIfExists(tar, path, prefix + name);
                }

                // Always, unlike photos: nobody can tell the recipe again once the person is gone.
                AddFolder(tar, Path.Combine(household.Directory, Recipes.RecipeVoiceStore.FolderName), $"{prefix}{Recipes.RecipeVoiceStore.FolderName}/");

                if (includeImages)
                {
                    AddFolder(tar, Path.Combine(household.Directory, Profiles.PersonPhotoStore.FolderName), $"{prefix}{Profiles.PersonPhotoStore.FolderName}/");
                }
            }

            if (File.Exists(paths.LlmCachePath))
            {
                var cache = Path.Combine(work.FullName, "llm-role-cache.sqlite");
                DatabaseSnapshot.CopyTo(paths.LlmCachePath, cache);
                tar.WriteEntry(cache, "llm-role-cache.sqlite");
            }

            // Own photos only with ?images=1 like the images: the daily bundle is a GitHub
            // artifact (500 MB storage on the free plan). The Fly volume snapshots cover them.
            if (includeImages)
            {
                AddFolder(tar, Path.Combine(paths.DataDir, Recipes.RecipePhotoStore.FolderName), $"{Recipes.RecipePhotoStore.FolderName}/");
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

    private static void AddFolder(TarWriter tar, string folder, string prefix)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal))
        {
            tar.WriteEntry(file, prefix + Path.GetFileName(file));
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
