namespace DAOlicious.Web.Recipes;

/// <summary>
/// What the household adds to a recipe (ADR 0012): favourite, own categories, a note,
/// own photos (files in <c>RecipePhotoStore</c>) and video links. Lives in <c>recipe-extras.json</c> next to the DB, not in
/// <c>recipes.db</c>, so re-evaluating a recipe (INSERT OR REPLACE in the ingest) keeps it.
/// </summary>
/// <param name="RecipeId">Recipe id from <c>recipes.db</c>.</param>
/// <param name="Favorite">Marked with the heart.</param>
/// <param name="Tags">Categories chosen by the household; null = the import's suggestion applies.</param>
/// <param name="Note">The household's own note (plain text); null when none.</param>
/// <param name="Photos">File names of own photos in upload order; null when none.</param>
/// <param name="Videos">Linked video addresses; null when none.</param>
/// <param name="DeletedAt">When the recipe was deleted (hidden, can be restored until <c>RecipeTrash</c> purges it); null when not.</param>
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
/// true = accepted, false = declined, keyed by <c>StoredVariant.Key</c>; null when none was reviewed.
/// </param>
/// <param name="StepPhotos">
/// The household's own picture per step (docs/features/step-media.md), files in <c>RecipePhotoStore</c>;
/// null when none. They count against <c>RecipePhotoStore.MaxPerRecipe</c> with <paramref name="Photos"/>.
/// </param>
/// <param name="Cover">
/// One of <paramref name="Photos"/> chosen as the recipe's picture ("Als Rezeptbild", docs/features/own-photos.md),
/// shown instead of the source's picture; null = the source's picture, else the first own photo.
/// </param>
/// <param name="Comeback">The missed dish this recipe brings back, with its earlier versions (docs/features/bring-back.md); null for any other recipe.</param>
/// <param name="Voices">Recordings of someone telling the recipe (docs/features/family-voices.md), files in <c>RecipeVoiceStore</c>; null when none.</param>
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
    string? Cover = null,
    ComebackDish? Comeback = null,
    IReadOnlyList<VoiceRecording>? Voices = null)
{
    /// <summary>true when nothing is stored, so the entry can be dropped from the file.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty =>
        !Favorite && Tags is null && string.IsNullOrWhiteSpace(Note) && (Photos?.Count ?? 0) == 0 && (Videos?.Count ?? 0) == 0
        && DeletedAt is null && (Tried?.Count ?? 0) == 0 && Servings is null && (Ratings?.Count ?? 0) == 0
        && SharedFrom is null && Book is null && (Variants?.Count ?? 0) == 0 && (StepPhotos?.Count ?? 0) == 0 && Cover is null
        && Comeback is null && (Voices?.Count ?? 0) == 0;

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
}

/// <summary>The household's own picture of one step (docs/features/step-media.md).</summary>
/// <param name="Step">Step number, 1-based, as the recipe page and the cooking mode count.</param>
/// <param name="Photo">File name in <c>RecipePhotoStore</c>.</param>
public sealed record StepPhoto(int Step, string Photo);

/// <summary>The person a recipe comes from, with or without a recording of them telling it (docs/features/family-voices.md).</summary>
/// <param name="File">Audio file name in <c>RecipeVoiceStore</c>; null without a recording, then there is a name.</param>
/// <param name="On">Day it was added.</param>
/// <param name="By">Who it comes from; null when nobody was named.</param>
/// <param name="Photo">Photo of that person, a file in <c>RecipeVoiceStore</c>; null when none.</param>
/// <param name="Id">Set when the entry once had no recording; null means the audio file names it.</param>
public sealed record VoiceRecording(string? File, DateOnly On, string? By = null, string? Photo = null, string? Id = null)
{
    /// <summary>What forms name this entry by; it stays the same when a recording is added or deleted.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => Id ?? File ?? "";

    /// <summary>
    /// The entry of the same person that takes in <paramref name="added"/>; null when it stands on its own.
    /// A recording only joins an entry that has none, so nobody's second story replaces the first.
    /// </summary>
    public static VoiceRecording? EntryFor(IEnumerable<VoiceRecording> voices, VoiceRecording added)
    {
        ArgumentNullException.ThrowIfNull(added);
        return added.By is null ? null : voices.FirstOrDefault(v =>
            (added.File is null || v.File is null) && string.Equals(v.By, added.By, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>This entry with the recording and photo of <paramref name="added"/>, as far as it has them.</summary>
    public VoiceRecording TakeIn(VoiceRecording added)
    {
        ArgumentNullException.ThrowIfNull(added);
        return this with { File = added.File ?? File, On = added.File is null ? On : added.On, Photo = added.Photo ?? Photo };
    }

    /// <summary>Longest name kept.</summary>
    public const int MaxNameLength = 60;

    /// <summary>The name as stored: trimmed, at most <see cref="MaxNameLength"/> characters, null when empty.</summary>
    public static string? CleanName(string? name)
    {
        var clean = name?.Trim();
        return string.IsNullOrEmpty(clean) ? null : clean[..Math.Min(clean.Length, MaxNameLength)].TrimEnd();
    }
}
