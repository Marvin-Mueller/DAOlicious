using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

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

    /// <summary>Stores the note (<see cref="RecipeNotes.Clean"/>); empty removes it.</summary>
    public void SetNote(string recipeId, string? note) =>
        Change(recipeId, e => e with { Note = RecipeNotes.Clean(note) });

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

    /// <summary>
    /// Adds the person a recipe comes from, with or without a recording, or completes the entry of the
    /// same person (<see cref="VoiceRecording.EntryFor"/>). Looks and writes in one step: an upload takes
    /// long, and the entry may have been filled or removed in the meantime.
    /// </summary>
    /// <returns>False when there is no room; the photo that was replaced (then its file may go); and the key of the entry that has it now.</returns>
    public (bool Stored, string? OldPhoto, string Key) AddVoice(string recipeId, VoiceRecording voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        var stored = false;
        string? oldPhoto = null;
        var key = voice.Key;
        Change(recipeId, e =>
        {
            var voices = e.Voices ?? [];
            if (VoiceRecording.EntryFor(voices, voice) is { } known)
            {
                stored = true;
                oldPhoto = voice.Photo is null ? null : known.Photo;
                key = known.Key;
                return e with { Voices = [.. voices.Select(v => v.Key == known.Key ? v.TakeIn(voice) : v)] };
            }

            stored = voices.Count < RecipeVoiceStore.MaxPerRecipe;
            return stored ? e with { Voices = [.. voices, voice] } : e;
        });
        return (stored, oldPhoto, key);
    }

    /// <summary>
    /// Changes who tells a recording and their photo; returns the entry as it was, null (and nothing
    /// changed) for an unknown <see cref="VoiceRecording.Key"/>.
    /// </summary>
    public VoiceRecording? ChangeVoice(string recipeId, string key, Func<VoiceRecording, VoiceRecording> change)
    {
        VoiceRecording? old = null;
        Change(recipeId, e =>
        {
            old = e.Voices?.FirstOrDefault(v => v.Key == key);
            return old is null ? e : e with { Voices = [.. e.Voices!.Select(v => v.Key == key ? change(v) : v)] };
        });
        return old;
    }

    /// <summary>
    /// Deletes the recording <paramref name="file"/> and keeps its person, or removes the entry when
    /// nobody is named; without <paramref name="file"/> removes a person who has no recording. An entry
    /// that looks different by now stays: the page that asked was out of date.
    /// </summary>
    /// <returns>What went (its files may go), null when nothing did.</returns>
    public VoiceRecording? RemoveVoice(string recipeId, string key, string? file)
    {
        VoiceRecording? gone = null;
        Change(recipeId, e =>
        {
            if (e.Voices?.FirstOrDefault(v => v.Key == key && v.File == file) is not { } voice)
            {
                return e;
            }

            if (file is not null && voice.By is not null)
            {
                gone = voice with { Photo = null };
                return e with { Voices = [.. e.Voices.Select(v => v.Key == key ? v with { File = null, Id = key } : v)] };
            }

            gone = voice;
            return e with { Voices = e.Voices.Where(v => v.Key != key).ToList() is { Count: > 0 } rest ? rest : null };
        });
        return gone;
    }

    /// <summary>Replaces the recipe's recordings (after a restore).</summary>
    public void SetVoices(string recipeId, IReadOnlyList<VoiceRecording> voices) =>
        Change(recipeId, e => e with { Voices = voices is { Count: > 0 } ? voices : null });

    /// <summary>Who told a recipe before, for suggestions: distinct, alphabetical.</summary>
    public IReadOnlyList<string> VoiceNames() =>
        [.. GetAll().Values.SelectMany(e => e.Voices ?? []).Select(v => v.By).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)];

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
    /// The day of the first answer is kept. The note is cleaned with <see cref="TriedEntry.CleanNote"/>.
    /// </summary>
    /// <param name="at">The moment of an "all good" right after cooking (<see cref="TriedEntry.At"/>); null for a real answer.</param>
    /// <returns>False when nothing was stored, so the page can show the answer that counts.</returns>
    public bool SetTried(string recipeId, string personId, bool tolerated, string? note, DateOnly on, DateTimeOffset? at = null)
    {
        if (string.IsNullOrWhiteSpace(personId))
        {
            return false;
        }

        var entry = new TriedEntry(personId, tolerated, on, TriedEntry.CleanNote(note), At: at);
        var stored = false;
        Change(recipeId, e =>
        {
            var earlier = e.Tried?.FirstOrDefault(t => t.PersonId == personId);
            stored = !(earlier?.On > on);
            return stored
                ? e with { Tried = [.. (e.Tried ?? []).Where(t => t.PersonId != personId), entry with { First = FirstDay(earlier?.First ?? earlier?.On, on) }] }
                : e;
        });
        return stored;
    }

    /// <summary>Changes only the note of a person's answer. False without an answer.</summary>
    public bool SetTriedNote(string recipeId, string personId, string? note)
    {
        var stored = false;
        Change(recipeId, e =>
        {
            stored = e.Tried?.Any(t => t.PersonId == personId) == true;
            return stored ? e with { Tried = [.. e.Tried!.Select(t => t.PersonId == personId ? t with { Note = TriedEntry.CleanNote(note) } : t)] } : e;
        });
        return stored;
    }

    /// <summary>The first day to keep with an answer of <paramref name="on"/>; null when that is the first.</summary>
    private static DateOnly? FirstDay(DateOnly? earlier, DateOnly on) => earlier < on ? earlier : null;

    /// <summary>
    /// Complaints came: takes back this person's "all good" (<see cref="TriedEntry.At"/>) for what they ate in the
    /// hours before (<see cref="DAOlicious.Domain.DiaryPatterns.Window"/>). It does not become "not tolerated",
    /// because nobody knows yet which dish it was; the question is just open again, and the note stays.
    /// </summary>
    public void WithdrawEarly(string personId, DateTimeOffset complaintsAt)
    {
        bool Doubted(TriedEntry t)
        {
            return t is { Tolerated: true, Withdrawn: false, At: { } at } && t.PersonId == personId && TriedEntry.Doubts(at, complaintsAt);
        }

        foreach (var recipeId in GetAll().Where(e => e.Value.Tried?.Any(Doubted) == true).Select(e => e.Key).ToList())
        {
            Change(recipeId, e => e with { Tried = [.. (e.Tried ?? []).Select(t => Doubted(t) ? t with { Withdrawn = true } : t)] });
        }
    }

    /// <summary>Puts an earlier answer back in place of the one that is there now.</summary>
    public void PutBackTried(string recipeId, TriedEntry before)
    {
        ArgumentNullException.ThrowIfNull(before);
        Change(recipeId, e => e with { Tried = [.. (e.Tried ?? []).Where(t => t.PersonId != before.PersonId), before] });
    }

    /// <summary>Removes a person's answer.</summary>
    public void RemoveTried(string recipeId, string personId) =>
        Change(recipeId, e => e with { Tried = (e.Tried ?? []).Where(t => t.PersonId != personId).ToList() is { Count: > 0 } rest ? rest : null });

    /// <summary>
    /// Stores how many stars a person gave the recipe; replaces that person's earlier stars
    /// (the date moves, the day of the first ones is kept). Null or a value outside 1 to 5 clears them. Stars of a later day stay: a tap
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
            var earlier = e.Ratings?.FirstOrDefault(r => r.PersonId == personId);
            stored = !(earlier?.On > on);
            if (!stored)
            {
                return e;
            }

            var others = (e.Ratings ?? []).Where(r => r.PersonId != personId).ToList();
            if (stars is { } value && RatingEntry.IsValid(value))
            {
                others.Add(new RatingEntry(personId, value, on, FirstDay(earlier?.First ?? earlier?.On, on)));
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

    /// <summary>Stores where the household stands with a missed dish (docs/features/bring-back.md).</summary>
    public void SetComeback(string recipeId, ComebackDish dish) =>
        Change(recipeId, e => e with { Comeback = dish });

    /// <summary>
    /// A version of a missed dish was saved: a new dish starts, or <paramref name="replaced"/> joins
    /// the earlier versions. Without it, a dish that is stored already keeps its versions.
    /// </summary>
    public void SaveComeback(string recipeId, string dish, ComebackVersion? replaced) =>
        Change(recipeId, e => e with
        {
            Comeback = replaced is null ? e.Comeback ?? new ComebackDish(dish) : (e.Comeback ?? new ComebackDish(dish)).Next(replaced),
        });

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
