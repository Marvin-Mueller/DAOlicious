using DAOlicious.Web.Household;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// The people's profile photos: files in <c>person-photos/</c> in the household's own folder, so they go
/// with the household. Kept and checked like the recipe photos (<see cref="RecipePhotoStore"/>), one
/// per person, named by <see cref="Domain.PersonProfile.Photo"/>.
/// </summary>
public sealed class PersonPhotoStore(HouseholdFolder household)
{
    /// <summary>Folder name in the household's folder (also in the backup).</summary>
    public const string FolderName = "person-photos";

    private readonly Lock _gate = household.Gate;
    private readonly RecipePhotoStore _files = new(household.PathOf(FolderName));

    /// <summary>Folder holding the photo files.</summary>
    public string Folder => _files.Folder;

    /// <summary>
    /// Stores the photo and shows it for the person instead of the one before. The file is written
    /// first, so nobody is ever left with the name of a missing photo.
    /// </summary>
    /// <returns>The store's answer; null when the household has no such person (guests of one meal keep the initial).</returns>
    public RecipePhotoStore.SaveResult? Set(ProfileStore people, string? personId, Stream content, long length)
    {
        ArgumentNullException.ThrowIfNull(people);
        lock (_gate)
        {
            if (people.Find(personId) is not { Guest: null })
            {
                return null;
            }

            var (result, name) = _files.Save(content, length);
            if (name is not null)
            {
                _ = people.SetPhoto(personId, name);
                Sweep(people);
            }

            return result;
        }
    }

    /// <summary>The person shows the initial again; their photo is deleted.</summary>
    public void Remove(ProfileStore people, string? personId)
    {
        ArgumentNullException.ThrowIfNull(people);
        lock (_gate)
        {
            if (people.SetPhoto(personId, null))
            {
                Sweep(people);
            }
        }
    }

    /// <summary>Full path and content type of a photo; null for unknown or invalid names.</summary>
    public (string Path, string ContentType)? Find(string? name) => _files.Find(name);

    /// <summary>Deletes the photos no stored person has any more (replaced, removed, or the person is gone).</summary>
    public void Sweep(ProfileStore people)
    {
        ArgumentNullException.ThrowIfNull(people);
        lock (_gate)
        {
            if (!Directory.Exists(Folder))
            {
                return;
            }

            var used = people.Photos();
            foreach (var name in Directory.EnumerateFiles(Folder).Select(f => Path.GetFileName(f)).Where(n => !used.Contains(n)).ToList())
            {
                _files.Delete(name);
            }
        }
    }
}
