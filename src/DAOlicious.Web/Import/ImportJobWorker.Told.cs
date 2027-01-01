using DAOlicious.Web.Household;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Import;

public sealed partial class ImportJobWorker
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The voice of told draft {DraftId} could not be handed to its recipe")]
    private static partial void LogVoiceFailed(ILogger logger, Exception ex, string draftId);

    /// <summary>
    /// Gives the recipe of a told draft its teller and recording, in the household that saved it. The
    /// recipe is stored already: a voice that cannot be moved stays with the draft and is logged only.
    /// </summary>
    private void HandOverVoice(IServiceScope scope, ImportJob job, string draftId, string recipeId, RecipeExtrasStore extras)
    {
        var voices = job.HouseholdId is null
            ? scope.ServiceProvider.GetService<RecipeVoiceStore>()
            : scope.ServiceProvider.GetService<HouseholdRegistry>()?.Find(job.HouseholdId)?.Voices;
        if (voices is null)
        {
            return;
        }

        try
        {
            DraftsOf(scope, job).HandOverVoice(draftId, recipeId, extras, voices);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            LogVoiceFailed(logger, ex, draftId);
        }
    }
}
