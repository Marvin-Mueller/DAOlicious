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
}
