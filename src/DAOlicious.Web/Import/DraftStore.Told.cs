using System.Globalization;
using System.Text.Json;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Import;

/// <summary>Who told a draft's recipe, and when; the recording itself lies next to it.</summary>
/// <param name="By">The person's name, null when none was given.</param>
/// <param name="On">The day it was told.</param>
public sealed record ToldBy(string? By, DateOnly On);

/// <summary>
/// Drafts of a recipe somebody told aloud (docs/features/family-voices.md). The recording stays on the
/// device; the draft only knows its number there (<c>told.txt</c>, which also tells the ingest that the
/// text was spoken). Only when the person keeps it does it lie here (<c>voice.audio</c>), until the
/// save job moves it to the recipe.
/// </summary>
public sealed partial class DraftStore
{
    private const string ToldFile = "told.txt";

    /// <summary>Notes that the draft's text was told, with the recording's number on the device (0 = none).</summary>
    public void MarkTold(string id, long recording) =>
        File.WriteAllText(Path.Combine(FolderOf(id), ToldFile), recording.ToString(CultureInfo.InvariantCulture));

    /// <summary>The recording's number on the device it was made on; null for a draft nobody told.</summary>
    public long? ToldRecording(string id) =>
        IsValidId(id) && long.TryParse(ReadLine(id, ToldFile), CultureInfo.InvariantCulture, out var recording) ? recording : null;

    /// <summary>Keeps who told the recipe and, when given, the recording for the save job; replaces an earlier choice.</summary>
    public void KeepVoice(string id, ToldBy teller, Stream? recording)
    {
        ArgumentNullException.ThrowIfNull(teller);
        DropVoice(id);
        if (recording is not null)
        {
            using var file = File.Create(AudioOf(id));
            recording.CopyTo(file);
        }

        if (recording is not null || teller.By is not null)
        {
            File.WriteAllText(TellerOf(id), JsonSerializer.Serialize(teller, BookJson));
        }
    }

    /// <summary>
    /// Gives the saved recipe its teller and their recording. What was handed over leaves the draft, so
    /// saving it twice adds nothing twice; what the household has no room for any more stays with the draft.
    /// </summary>
    public void HandOverVoice(string id, string recipeId, RecipeExtrasStore extras, RecipeVoiceStore voices)
    {
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(voices);
        if (!File.Exists(TellerOf(id)) || JsonSerializer.Deserialize<ToldBy>(File.ReadAllText(TellerOf(id)), BookJson) is not { } teller)
        {
            return;
        }

        string? file = null;
        if (File.Exists(AudioOf(id)))
        {
            using var recording = File.OpenRead(AudioOf(id));
            file = voices.Save(recording, recording.Length).Name;
            if (file is null)
            {
                return;
            }
        }

        var voice = new VoiceRecording(file, teller.On, teller.By, Id: file is null ? $"{Guid.NewGuid():N}" : null);
        if (extras.AddVoice(recipeId, voice).Stored)
        {
            DropVoice(id);
        }
        else
        {
            voices.Delete(voice);
        }
    }

    private void DropVoice(string id)
    {
        File.Delete(TellerOf(id));
        File.Delete(AudioOf(id));
    }

    private string TellerOf(string id) => Path.Combine(FolderOf(id), "voice.json");

    private string AudioOf(string id) => Path.Combine(FolderOf(id), "voice.audio");
}
