namespace DAOlicious.Web.Components.UI;

/// <summary>Why the native app's data is not in step with the server, as far as the person can do something about it.</summary>
public enum SyncTrouble
{
    /// <summary>No connection; it goes on by itself once there is one.</summary>
    Offline = 0,

    /// <summary>The server answered with a failure; trying later helps.</summary>
    ServerFailed = 1,

    /// <summary>The server speaks a newer contract; only an update of the app helps.</summary>
    AppTooOld = 2,
}
