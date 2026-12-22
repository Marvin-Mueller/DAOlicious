using DAOlicious.App.Core;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.App.Components.UI;

/// <summary>What a failed contact with the server means for the person.</summary>
public static class SyncTroubles
{
    /// <summary>The trouble to show for <paramref name="failure"/>.</summary>
    /// <param name="failure">Why the last contact failed, or null when it worked.</param>
    public static SyncTrouble? Of(AppApiFailure? failure) => failure switch
    {
        null => null,
        AppApiFailure.Offline => SyncTrouble.Offline,
        AppApiFailure.WrongVersion => SyncTrouble.AppTooOld,
        AppApiFailure.ServerError or AppApiFailure.Rejected or AppApiFailure.NotFound or AppApiFailure.TooManyAttempts
            or AppApiFailure.SignedOut or _ => SyncTrouble.ServerFailed,
    };

    /// <summary>Why a page has no recipes to show; null while they are on their way.</summary>
    /// <param name="state">Whether there are recipes.</param>
    /// <param name="failure">Why the last contact failed; null when only a later one, for something else, worked.</param>
    public static SyncTrouble? WithoutRecipes(AppRecipesState state, AppApiFailure? failure) =>
        state == AppRecipesState.Failed ? Of(failure) ?? SyncTrouble.ServerFailed : null;
}
