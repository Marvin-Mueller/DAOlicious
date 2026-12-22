using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// What the household adds to a recipe (ADR 0012): favourite, own categories, a note,
/// own photos (files in <see cref="RecipePhotoStore"/>) and video links. Lives in <c>recipe-extras.json</c> next to the DB, not in
/// <c>recipes.db</c>, so re-evaluating a recipe (INSERT OR REPLACE in the ingest) keeps it.
/// </summary>
/// <param name="RecipeId">Recipe id from <c>recipes.db</c>.</param>
/// <param name="Favorite">Marked with the heart.</param>
/// <param name="Tags">Categories chosen by the household; null = the import's suggestion applies.</param>
/// <param name="Note">The household's own note (plain text); null when none.</param>
/// <param name="Photos">File names of own photos in upload order; null when none.</param>
/// <param name="Videos">Linked video addresses; null when none.</param>
/// <param name="DeletedAt">When the recipe was deleted (hidden, can be restored until <see cref="RecipeTrash"/> purges it); null when not.</param>
/// <param name="Tried">Per person whether they tolerated the recipe after cooking; null when nobody answered.</param>
/// <param name="FavoriteSince">
/// Day the heart was switched on (household time zone), for "new favourites" in the monthly
/// review (docs/features/monthly-review.md); null for favourites from before it was stored and when not a favourite.
/// </param>
/// <param name="Ratings">Per person how many stars (1 to 5) they gave the recipe (docs/features/rating.md); null when nobody rated.</param>
/// <param name="SharedFrom">Another household sent this recipe; null when it did not.</param>
/// <param name="Book">The cookbook the recipe comes from (docs/features/cookbook-pages.md); null when none.</param>
/// <param name="Variants">
/// The household's one-time review of written variants (ADR 0034, docs/features/written-version.md):
/// true = accepted, false = declined, keyed by <see cref="StoredVariant.Key"/>; null when none was reviewed.
/// </param>
/// <param name="StepPhotos">
/// The household's own picture per step (docs/features/step-media.md), files in <see cref="RecipePhotoStore"/>;
/// null when none. They count against <see cref="RecipePhotoStore.MaxPerRecipe"/> with <paramref name="Photos"/>.
/// </param>
/// <param name="Cover">
/// One of <paramref name="Photos"/> chosen as the recipe's picture ("Als Rezeptbild", docs/features/own-photos.md),
/// shown instead of the source's picture; null = the source's picture, else the first own photo.
/// </param>
public sealed record RecipeExtras(
    string RecipeId,
    bool Favorite = false,
    IReadOnlyList<string>? Tags = null,
    string? Note = null,
    IReadOnlyList<string>? Photos = null,
    IReadOnlyList<string>? Videos = null,
    DateTimeOffset? DeletedAt = null,
    IReadOnlyList<TriedEntry>? Tried = null,
    int? Servings = null,
    DateOnly? FavoriteSince = null,
    IReadOnlyList<RatingEntry>? Ratings = null,
    RecipeSharedFrom? SharedFrom = null,
    BookReference? Book = null,
    IReadOnlyDictionary<string, bool>? Variants = null,
    IReadOnlyList<StepPhoto>? StepPhotos = null,
    string? Cover = null)
{
    /// <summary>true when nothing is stored, so the entry can be dropped from the file.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty =>
        !Favorite && Tags is null && string.IsNullOrWhiteSpace(Note) && (Photos?.Count ?? 0) == 0 && (Videos?.Count ?? 0) == 0
        && DeletedAt is null && (Tried?.Count ?? 0) == 0 && Servings is null && (Ratings?.Count ?? 0) == 0
        && SharedFrom is null && Book is null && (Variants?.Count ?? 0) == 0 && (StepPhotos?.Count ?? 0) == 0 && Cover is null;

    /// <summary>Own photo files of the recipe, step photos included (the limit counts both).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int PhotoCount => (Photos?.Count ?? 0) + (StepPhotos?.Count ?? 0);

    /// <summary>
    /// Every own photo file of the recipe, step photos included: whatever deletes a recipe or a
    /// household removes these, so a new kind of photo only has to be added here.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<string> AllPhotoFiles => (Photos ?? []).Concat(StepPhotos?.Select(p => p.Photo) ?? []);

    /// <summary>The own picture of step <paramref name="step"/> (1-based); null when none.</summary>
    public string? StepPhotoOf(int step) => StepPhotos?.FirstOrDefault(p => p.Step == step)?.Photo;

    /// <summary>Longest note that is kept.</summary>
    public const int MaxNoteLength = 2000;
}

/// <summary>The household's own picture of one step (docs/features/step-media.md).</summary>
/// <param name="Step">Step number, 1-based, as the recipe page and the cooking mode count.</param>
/// <param name="Photo">File name in <see cref="RecipePhotoStore"/>.</param>
public sealed record StepPhoto(int Step, string Photo);

/// <summary>
/// Reads and writes <see cref="RecipeExtras"/> in a JSON file (like the profiles).
/// All changes are serialised; reads are cached until the file changes.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class RecipeExtrasStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles (also in the backup).</summary>
    public const string FileName = "recipe-extras.json";

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<RecipeExtras> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>All stored extras by recipe id.</summary>
    public IReadOnlyDictionary<string, RecipeExtras> GetAll()
    {
        lock (_gate)
        {
            return Load().ToDictionary(e => e.RecipeId, StringComparer.Ordinal);
        }
    }

    /// <summary>The extras of one recipe; an empty entry when nothing is stored.</summary>
    public RecipeExtras Get(string recipeId) =>
        GetAll().TryGetValue(recipeId, out var extras) ? extras : new RecipeExtras(recipeId);

    /// <summary>
    /// Marks or unmarks a recipe as favourite. Switching it on stores <paramref name="on"/> as
    /// <see cref="RecipeExtras.FavoriteSince"/> (kept when it already was one), off clears it.
    /// </summary>
    public void SetFavorite(string recipeId, bool favorite, DateOnly? on = null) =>
        Change(recipeId, e => e with
        {
            Favorite = favorite,
            FavoriteSince = SinceAfter(e, favorite, on),
        });

    /// <summary>Off clears the day; on keeps the day it was first switched on.</summary>
    private static DateOnly? SinceAfter(RecipeExtras extras, bool favorite, DateOnly? on) => (favorite, extras.Favorite) switch
    {
        (false, _) => null,
        (true, true) => extras.FavoriteSince,
        (true, false) => on,
    };

    /// <summary>
    /// The household's number of portions for a recipe whose page states none or a wrong one;
    /// null (or the recipe's own number) goes back to the imported value.
    /// </summary>
    public void SetServings(string recipeId, int? servings) =>
        Change(recipeId, e => e with { Servings = servings is >= 1 and <= Portions.MaxServings ? servings : null });

    /// <summary>Stores the book a recipe comes from (docs/features/cookbook-pages.md); null removes it.</summary>
    public void SetBook(string recipeId, BookReference? book) =>
        Change(recipeId, e => e with { Book = book });

    /// <summary>The household's earlier book titles, for suggestions: distinct, alphabetical.</summary>
    public IReadOnlyList<string> BookTitles() =>
        [.. GetAll().Values.Select(e => e.Book?.Title).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Stores the household's categories; null goes back to the import's suggestion.</summary>
    public void SetTags(string recipeId, IReadOnlyList<string>? tags) =>
        Change(recipeId, e => e with { Tags = tags });

    /// <summary>Stores the note (trimmed, cut to <see cref="RecipeExtras.MaxNoteLength"/>); empty removes it.</summary>
    public void SetNote(string recipeId, string? note)
    {
        var text = (note ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (text.Length > RecipeExtras.MaxNoteLength)
        {
            text = text[..RecipeExtras.MaxNoteLength].TrimEnd();
        }

        Change(recipeId, e => e with { Note = text.Length == 0 ? null : text });
    }

    /// <summary>Appends stored photo files to a recipe (the caller keeps to <see cref="RecipePhotoStore.MaxPerRecipe"/>).</summary>
    public void AddPhotos(string recipeId, IEnumerable<string> names) =>
        Change(recipeId, e => e with { Photos = [.. e.Photos ?? [], .. names] });

    /// <summary>Removes a photo reference; true when the recipe had it (then the file may go).</summary>
    public bool RemovePhoto(string recipeId, string name)
    {
        var had = Get(recipeId).Photos?.Contains(name, StringComparer.Ordinal) == true;
        if (had)
        {
            Change(recipeId, e => e with { Photos = [.. (e.Photos ?? []).Where(p => p != name)], Cover = e.Cover == name ? null : e.Cover });
        }

        return had;
    }

    /// <summary>
    /// Shows own photo <paramref name="name"/> as the recipe's picture; null goes back to the
    /// source's picture. A name that is not one of the recipe's photos changes nothing.
    /// </summary>
    public void SetCover(string recipeId, string? name) =>
        Change(recipeId, e => name is null || (e.Photos?.Contains(name, StringComparer.Ordinal) ?? false) ? e with { Cover = name } : e);

    /// <summary>
    /// Stores the own picture of step <paramref name="step"/> (1-based), replacing an earlier one.
    /// Returns the replaced file name, so the caller can delete that file.
    /// </summary>
    public string? SetStepPhoto(string recipeId, int step, string name)
    {
        var old = Get(recipeId).StepPhotoOf(step);
        Change(recipeId, e => e with { StepPhotos = [.. (e.StepPhotos ?? []).Where(p => p.Step != step), new StepPhoto(step, name)] });
        return old;
    }

    /// <summary>Removes the own picture of a step; returns its file name (then the file may go), null when there was none.</summary>
    public string? RemoveStepPhoto(string recipeId, int step)
    {
        var old = Get(recipeId).StepPhotoOf(step);
        if (old is not null)
        {
            Change(recipeId, e => e with { StepPhotos = Without(e.StepPhotos, p => p.Step == step) });
        }

        return old;
    }

    /// <summary>
    /// After an edit left <paramref name="steps"/> steps: pictures of steps that no longer exist
    /// move to the recipe's own photos, so nothing is lost (docs/features/step-media.md point 4).
    /// </summary>
    public void KeepStepPhotos(string recipeId, int steps) =>
        Change(recipeId, e => e.StepPhotos?.Where(p => p.Step > steps).Select(p => p.Photo).ToList() is { Count: > 0 } gone
            ? e with { Photos = [.. e.Photos ?? [], .. gone], StepPhotos = Without(e.StepPhotos, p => p.Step > steps) }
            : e);

    private static List<StepPhoto>? Without(IReadOnlyList<StepPhoto>? photos, Func<StepPhoto, bool> drop) =>
        (photos ?? []).Where(p => !drop(p)).ToList() is { Count: > 0 } rest ? rest : null;

    /// <summary>Adds a video address unless it is there already or the recipe has <see cref="RecipeVideo.MaxPerRecipe"/>.</summary>
    public bool AddVideo(string recipeId, RecipeVideo video)
    {
        ArgumentNullException.ThrowIfNull(video);
        var videos = Get(recipeId).Videos ?? [];
        if (videos.Count >= RecipeVideo.MaxPerRecipe || videos.Contains(video.Url, StringComparer.Ordinal))
        {
            return false;
        }

        Change(recipeId, e => e with { Videos = [.. e.Videos ?? [], video.Url] });
        return true;
    }

    /// <summary>Removes a video address.</summary>
    public void RemoveVideo(string recipeId, string url) =>
        Change(recipeId, e => e with { Videos = [.. (e.Videos ?? []).Where(v => v != url)] });

    /// <summary>
    /// Stores whether a person tolerated the recipe; replaces that person's earlier answer. An
    /// answer of a later day stays: a tap that waited on a phone without a connection arrives after it.
    /// The note is cleaned with <see cref="TriedEntry.CleanNote"/>.
    /// </summary>
    /// <returns>False when nothing was stored, so the page can show the answer that counts.</returns>
    public bool SetTried(string recipeId, string personId, bool tolerated, string? note, DateOnly on)
    {
        if (string.IsNullOrWhiteSpace(personId))
        {
            return false;
        }

        var entry = new TriedEntry(personId, tolerated, on, TriedEntry.CleanNote(note));
        var stored = false;
        Change(recipeId, e =>
        {
            stored = e.Tried?.Any(t => t.PersonId == personId && t.On > on) != true;
            return stored ? e with { Tried = [.. (e.Tried ?? []).Where(t => t.PersonId != personId), entry] } : e;
        });
        return stored;
    }

    /// <summary>Removes a person's answer.</summary>
    public void RemoveTried(string recipeId, string personId) =>
        Change(recipeId, e => e with { Tried = (e.Tried ?? []).Where(t => t.PersonId != personId).ToList() is { Count: > 0 } rest ? rest : null });

    /// <summary>
    /// Stores how many stars a person gave the recipe; replaces that person's earlier stars
    /// (the date moves). Null or a value outside 1 to 5 clears them. Stars of a later day stay: a tap
    /// that waited on a phone without a connection arrives after them.
    /// </summary>
    /// <returns>False when nothing was stored, so the page can show the stars that count.</returns>
    public bool SetRating(string recipeId, string personId, int? stars, DateOnly on)
    {
        if (string.IsNullOrWhiteSpace(personId))
        {
            return false;
        }

        var stored = false;
        Change(recipeId, e =>
        {
            stored = e.Ratings?.Any(r => r.PersonId == personId && r.On > on) != true;
            if (!stored)
            {
                return e;
            }

            var others = (e.Ratings ?? []).Where(r => r.PersonId != personId).ToList();
            if (stars is { } value && RatingEntry.IsValid(value))
            {
                others.Add(new RatingEntry(personId, value, on));
            }

            return e with { Ratings = others.Count > 0 ? others : null };
        });
        return stored;
    }

    /// <summary>Stores the household's review of a written variant (accepted or declined); a later answer replaces it.</summary>
    public void SetVariantAnswer(string recipeId, string variantKey, bool accepted)
    {
        if (string.IsNullOrWhiteSpace(variantKey))
        {
            return;
        }

        Change(recipeId, e => e with
        {
            Variants = new Dictionary<string, bool>(e.Variants ?? new Dictionary<string, bool>(), StringComparer.Ordinal) { [variantKey] = accepted },
        });
    }

    /// <summary>The ids of the recipes in the trash: they do not count for lookups, like on the list (ADR 0013).</summary>
    public IReadOnlySet<string> DeletedIds() =>
        GetAll().Where(e => e.Value.DeletedAt is not null).Select(e => e.Key).ToHashSet(StringComparer.Ordinal);

    /// <summary>Marks a recipe as deleted (hidden, restorable) or, with null, restores it.</summary>
    public void SetDeleted(string recipeId, DateTimeOffset? deletedAt) =>
        Change(recipeId, e => e with { DeletedAt = deletedAt });

    /// <summary>
    /// Takes in what another household sent with a recipe: their note and categories
    /// only where this household has none, the photos appended, a deleted mark lifted, and who
    /// sent it. Nothing of this household's own is overwritten.
    /// </summary>
    public void Receive(string recipeId, RecipeExtras sent, IReadOnlyList<string> photos, RecipeSharedFrom from)
    {
        ArgumentNullException.ThrowIfNull(sent);
        ArgumentNullException.ThrowIfNull(photos);
        Change(recipeId, e => e with
        {
            Note = string.IsNullOrWhiteSpace(e.Note) ? sent.Note : e.Note,
            Tags = e.Tags ?? sent.Tags,
            Photos = photos.Count == 0 ? e.Photos : [.. e.Photos ?? [], .. photos],
            DeletedAt = null,
            SharedFrom = from,
        });
    }

    /// <summary>Drops everything stored for a recipe (after the trash purged it).</summary>
    public void Remove(string recipeId) =>
        Change(recipeId, e => new RecipeExtras(e.RecipeId));

    private void Change(string recipeId, Func<RecipeExtras, RecipeExtras> change)
    {
        if (string.IsNullOrWhiteSpace(recipeId))
        {
            return;
        }

        lock (_gate)
        {
            var all = Load().ToList();
            var index = all.FindIndex(e => string.Equals(e.RecipeId, recipeId, StringComparison.Ordinal));
            var changed = change(index >= 0 ? all[index] : new RecipeExtras(recipeId));
            if (index < 0)
            {
                all.Add(changed);
            }
            else
            {
                all[index] = changed;
            }

            _ = all.RemoveAll(e => e.IsEmpty);

            _file.Save(all);
        }
    }

    private List<RecipeExtras> Load() =>
        _file.Load(e => !string.IsNullOrWhiteSpace(e.RecipeId)) ?? [];
}
