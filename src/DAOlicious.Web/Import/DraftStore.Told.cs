using System.Globalization;
using System.Text.Json;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Import;

/// <summary>Who told a draft's recipe, and what the person chose for the recording, which lies next to it.</summary>
/// <param name="By">The person's name, null when none was given.</param>
/// <param name="On">The day it was told.</param>
/// <param name="Keep">The recording stays with the recipe.</param>
public sealed record ToldBy(string? By, DateOnly On, bool Keep = true);

/// <summary>
/// Drafts of a recipe somebody told aloud (docs/features/family-voices.md). The recording stays on the
/// device; the draft only knows its number there (<c>told.txt</c>, which also tells the ingest that the
/// text was spoken). Only when the person keeps it does it lie here (<c>voice.audio</c>), until the
/// save job moves it to the recipe.
/// </summary>
public sealed partial class DraftStore
{
    private const string ToldFile = "told.txt";
    private const string SettledFile = "told-settled.txt";
    private const string GivenFile = "told-given.txt";

    /// <summary>Notes that the draft's text was told, with the recording's number on the device (0 = none).</summary>
    public void MarkTold(string id, long recording) =>
        WriteWhole(Path.Combine(FolderOf(id), ToldFile), recording.ToString(CultureInfo.InvariantCulture));

    /// <summary>The recording's number on the device it was made on; null for a draft nobody told.</summary>
    public long? ToldRecording(string id) =>
        IsValidId(id) && long.TryParse(ReadLine(id, ToldFile), CultureInfo.InvariantCulture, out var recording) ? recording : null;

    /// <summary>Who told the recipe, as last chosen on the check page; null before that.</summary>
    public ToldBy? Teller(string id)
    {
        try
        {
            return ReadText(TellerOf(id)) is { } text ? JsonSerializer.Deserialize<ToldBy>(text, BookJson) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A recording waits here for the save job.</summary>
    public bool HasVoice(string id) => File.Exists(AudioOf(id));

    /// <summary>The device may drop its copy: the saved recipe has the recording, or nobody wants it. Stays with the draft.</summary>
    public bool IsVoiceSettled(string id) => File.Exists(SettledOf(id));

    /// <summary>The drafts whose recording has this number on the device: several when its words were sent twice, none once they are gone.</summary>
    public IReadOnlyList<string> FindTold(long recording) =>
        recording > 0 && Directory.Exists(Root)
            ? [.. Directory.EnumerateDirectories(Root).Select(static d => Path.GetFileName(d)).Where(d => ToldRecording(d) == recording)]
            : [];

    /// <summary>Remembers the choice only, for a draft that is checked further.</summary>
    public void KeepTeller(string id, ToldBy teller) =>
        WriteWhole(TellerOf(id), JsonSerializer.Serialize(teller, BookJson));

    /// <summary>
    /// Keeps who told the recipe and the recording for the save job. Without a new recording an earlier
    /// one stays: after a save that failed it is the only copy. Only the person's choice drops it.
    /// </summary>
    public void KeepVoice(string id, ToldBy teller, Stream? recording)
    {
        ArgumentNullException.ThrowIfNull(teller);
        if (!teller.Keep)
        {
            DeleteFile(AudioOf(id));
        }
        else if (recording is not null)
        {
            _ = WriteWhole(AudioOf(id), part =>
            {
                using var file = File.Create(part);
                recording.CopyTo(file);
            });
        }

        DeleteFile(SettledOf(id));
        KeepTeller(id, teller);
    }

    /// <summary>
    /// Gives the saved recipe its teller and their recording. What was handed over leaves the draft, so
    /// saving it twice adds nothing twice, also when the device sends its copy again or the name was
    /// corrected; what the household has no room for any more stays with the draft.
    /// </summary>
    public void HandOverVoice(string id, string recipeId, RecipeExtrasStore extras, RecipeVoiceStore voices)
    {
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(voices);
        if (Teller(id) is not { } teller)
        {
            return;
        }

        // Key of the entry an earlier save wrote to, then the recording it handed over, if any.
        var given = ReadLine(id, GivenFile)?.Split('\n');
        if (given is [var key, ..] && extras.Get(recipeId).Voices?.FirstOrDefault(v => v.Key == key) is { } known)
        {
            // A recording the entry got on the recipe page in between is not this draft's.
            var isHandedOver = known.File is not null && given is [_, var handed] && handed == known.File;
            ChangeGiven(recipeId, known, teller, isHandedOver, extras, voices);
            if (isHandedOver)
            {
                _ = WriteWhole(SettledOf(id), string.Empty);
                DropVoice(id, teller);
                return;
            }

            // Only the person so far: a recording that comes now joins that entry, under the name it has by now.
            if (!HasVoice(id))
            {
                DropVoice(id, teller);
                return;
            }

            teller = teller with { By = teller.By ?? known.By };
        }

        if (teller.By is null && !HasVoice(id))
        {
            DropVoice(id, teller);
            return;
        }

        string? file = null;
        if (HasVoice(id))
        {
            using var recording = File.OpenRead(AudioOf(id));
            file = voices.Save(recording, recording.Length).Name;
            if (file is null)
            {
                return;
            }
        }

        var voice = new VoiceRecording(file, teller.On, teller.By, Id: file is null ? $"{Guid.NewGuid():N}" : null);
        if (extras.AddVoice(recipeId, voice) is (true, _, var written))
        {
            // The entry it joined keeps its own key.
            _ = WriteWhole(Path.Combine(FolderOf(id), GivenFile), file is null ? written : $"{written}\n{file}");
            DropVoice(id, teller);
        }
        else
        {
            voices.Delete(voice);
        }
    }

    /// <summary>The recipe has this entry from an earlier save: only a new name or "do not keep" changes anything.</summary>
    private static void ChangeGiven(string recipeId, VoiceRecording known, ToldBy teller, bool isHandedOver, RecipeExtrasStore extras, RecipeVoiceStore voices)
    {
        if (teller.By is { } by && by != known.By)
        {
            _ = extras.ChangeVoice(recipeId, known.Key, v => v with { By = by });
        }

        if (!teller.Keep && isHandedOver && extras.RemoveVoice(recipeId, known.Key, known.File) is { } gone)
        {
            voices.Delete(gone);
        }
    }

    private void DropVoice(string id, ToldBy teller)
    {
        // Wanted, but it never came along: then the device has the only copy.
        if (HasVoice(id) || !teller.Keep)
        {
            _ = WriteWhole(SettledOf(id), string.Empty);
        }

        DeleteFile(TellerOf(id));
        DeleteFile(AudioOf(id));
    }

    private string SettledOf(string id) => Path.Combine(FolderOf(id), SettledFile);

    private string TellerOf(string id) => Path.Combine(FolderOf(id), "voice.json");

    private string AudioOf(string id) => Path.Combine(FolderOf(id), "voice.audio");
}
