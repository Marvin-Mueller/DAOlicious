using System.Text.RegularExpressions;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Recordings of people telling a recipe and those people's photos (docs/features/family-voices.md,
/// ADR 0091): files in <c>recipe-voices/</c> in the household's own folder, so another household
/// never reaches them and they go with the household. Named by <see cref="VoiceRecording"/>.
/// </summary>
/// <param name="household">The household's own folder.</param>
/// <param name="freeBytes">Free space where a folder lies; tests stand in for the drive.</param>
public sealed partial class RecipeVoiceStore(HouseholdFolder household, Func<string, long>? freeBytes = null)
{
    /// <summary>Folder name in the household's folder (also in the backup).</summary>
    public const string FolderName = "recipe-voices";

    /// <summary>Longest recording the recorder makes.</summary>
    public const int MaxMinutes = 30;

    /// <summary>Largest accepted file: <see cref="MaxMinutes"/> at the recorder's 64 kbit/s, with room.</summary>
    public const long MaxFileBytes = 20 * 1024 * 1024;

    /// <summary>Most people per recipe, with or without a recording.</summary>
    public const int MaxPerRecipe = 5;

    /// <summary>Most bytes the household's recordings may use on the 1 GB volume (about 3.5 hours).</summary>
    public const long MaxTotalBytes = 100L * 1024 * 1024;

    /// <summary>
    /// Free space recordings never touch: every household writes to the same volume, and a full one
    /// would stop all of them from saving anything.
    /// </summary>
    public const long KeepFreeBytes = 200L * 1024 * 1024;

    private const string PartSuffix = ".part";

    private readonly Lock _gate = new();
    private readonly Func<string, long> _freeBytes = freeBytes ?? (folder => new DriveInfo(folder).AvailableFreeSpace);
    private readonly RecipePhotoStore _photos = new(household.PathOf(FolderName));

    /// <summary>Folder holding the files.</summary>
    public string Folder => _photos.Folder;

    /// <summary>
    /// Whether <see cref="Save"/> would take this recording now; reads only its first bytes. For a
    /// recipe that is still being saved, so the person hears of a full store while they can act.
    /// </summary>
    public RecipePhotoStore.SaveResult Check(Stream content, long length)
    {
        ArgumentNullException.ThrowIfNull(content);
        Span<byte> head = stackalloc byte[12];
        var read = content.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        if (length > MaxFileBytes)
        {
            return RecipePhotoStore.SaveResult.TooLarge;
        }

        if (Extension(head[..read]) is null)
        {
            return RecipePhotoStore.SaveResult.WrongType;
        }

        lock (_gate)
        {
            _ = Directory.CreateDirectory(Folder);
            return HasRoom(length) ? RecipePhotoStore.SaveResult.Saved : RecipePhotoStore.SaveResult.StoreFull;
        }
    }

    /// <summary>Stores one recording and returns its file name (null unless saved).</summary>
    public (RecipePhotoStore.SaveResult Result, string? Name) Save(Stream content, long length)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (length > MaxFileBytes)
        {
            return (RecipePhotoStore.SaveResult.TooLarge, null);
        }

        Span<byte> head = stackalloc byte[12];
        var read = content.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        if (Extension(head[..read]) is not { } extension)
        {
            return (RecipePhotoStore.SaveResult.WrongType, null);
        }

        lock (_gate)
        {
            _ = Directory.CreateDirectory(Folder);
            if (!HasRoom(length))
            {
                return (RecipePhotoStore.SaveResult.StoreFull, null);
            }

            // Straight to disk: the machine has little memory, and a long story is many megabytes.
            // Under its name only once complete: a broken-off copy would count towards the limit for ever.
            var name = $"{Guid.NewGuid():N}.{extension}";
            var part = Path.Combine(Folder, name + PartSuffix);
            try
            {
                using (var file = File.Create(part))
                {
                    file.Write(head[..read]);
                    content.CopyTo(file);
                }

                File.Move(part, Path.Combine(Folder, name));
            }
            finally
            {
                File.Delete(part);
            }

            return (RecipePhotoStore.SaveResult.Saved, name);
        }
    }

    private bool HasRoom(long length) =>
        new DirectoryInfo(Folder).EnumerateFiles().Sum(f => f.Length) + length <= MaxTotalBytes
        && _freeBytes(Folder) - length >= KeepFreeBytes;

    /// <summary>Stores the photo of the person who tells (same rules as <see cref="RecipePhotoStore"/>).</summary>
    public (RecipePhotoStore.SaveResult Result, string? Name) SavePhoto(Stream content, long length) => _photos.Save(content, length);

    /// <summary>True while another person fits, or somebody is there whose recording is still missing.</summary>
    public static bool CanAdd(IReadOnlyList<VoiceRecording>? voices) =>
        voices is null || voices.Count < MaxPerRecipe || voices.Any(v => v.File is null);

    /// <summary>Full path and content type of a recording or photo; null for unknown or invalid names.</summary>
    public (string Path, string ContentType)? Find(string? name)
    {
        if (name is null || !NamePattern().IsMatch(name))
        {
            return _photos.Find(name);
        }

        var path = Path.Combine(Folder, name);
        return File.Exists(path) ? (path, ContentType(name)) : null;
    }

    /// <summary>Deletes a recording with its photo.</summary>
    public void Delete(VoiceRecording voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        if (Find(voice.File) is { } audio)
        {
            File.Delete(audio.Path);
        }

        _photos.Delete(voice.Photo);
    }

    /// <summary>Deletes a photo that was replaced.</summary>
    public void DeletePhoto(string? name) => _photos.Delete(name);

    /// <summary>
    /// After a restore (the ZIP holds no recordings): keeps every recording whose file is still here,
    /// also those newer than the ZIP, with the photo that is still here. An entry of the ZIP
    /// whose file is gone keeps its person, or goes when nobody was named. The ZIP does hold the
    /// people, so one it does not know goes unless they have a recording. A photo nobody is left
    /// with is deleted: no page and no emptied trash would reach it any more.
    /// </summary>
    public void KeepAfterRestore(IReadOnlyDictionary<string, RecipeExtras> before, RecipeExtrasStore extras)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(extras);
        var restored = extras.GetAll();
        foreach (var id in before.Keys.Union(restored.Keys, StringComparer.Ordinal).ToList())
        {
            var old = before.GetValueOrDefault(id)?.Voices ?? [];
            var now = restored.GetValueOrDefault(id)?.Voices ?? [];
            var kept = now
                .Select(v => (Zip: v, Old: old.FirstOrDefault(o => o.Key == v.Key)))
                .Select(v => v.Zip with
                {
                    File = Here(v.Zip.File) ?? Here(v.Old?.File),
                    Photo = Here(v.Zip.Photo) ?? Here(v.Old?.Photo),
                    Id = v.Zip.Key == v.Zip.File && Here(v.Zip.File) is null ? v.Zip.Key : v.Zip.Id,
                })
                .Where(v => v.File is not null || v.By is not null)
                .ToList();
            foreach (var newer in old.Where(o => Here(o.File) is not null && !now.Any(v => v.Key == o.Key)))
            {
                var voice = newer with { Photo = Here(newer.Photo) };
                if (VoiceRecording.EntryFor(kept, voice) is { } same)
                {
                    kept[kept.IndexOf(same)] = same.TakeIn(voice);
                }
                else
                {
                    kept.Add(voice);
                }
            }

            if (!kept.SequenceEqual(now))
            {
                extras.SetVoices(id, kept);
            }

            foreach (var photo in old.Concat(now).Select(v => v.Photo).Except(kept.Select(v => v.Photo), StringComparer.Ordinal))
            {
                DeletePhoto(photo);
            }
        }
    }

    private string? Here(string? file) => Find(file) is not null ? file : null;

    /// <summary>
    /// Type from the first bytes, never from the file name or the browser's claim: what browsers
    /// record (MP4, WebM) and what messengers and voice memo apps send (MP4, Ogg, MP3).
    /// </summary>
    private static string? Extension(ReadOnlySpan<byte> b) => b switch
    {
        [_, _, _, _, 0x66, 0x74, 0x79, 0x70, ..] => "m4a",
        [0x1A, 0x45, 0xDF, 0xA3, ..] => "webm",
        [0x4F, 0x67, 0x67, 0x53, ..] => "ogg",
        [0x49, 0x44, 0x33, ..] or [0xFF, 0xFB or 0xF3 or 0xF2, ..] => "mp3",
        _ => null,
    };

    private static string ContentType(string name) => Path.GetExtension(name) switch
    {
        ".webm" => "audio/webm",
        ".ogg" => "audio/ogg",
        ".mp3" => "audio/mpeg",
        _ => "audio/mp4",
    };

    [GeneratedRegex("^[0-9a-f]{32}\\.(m4a|webm|ogg|mp3)$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
