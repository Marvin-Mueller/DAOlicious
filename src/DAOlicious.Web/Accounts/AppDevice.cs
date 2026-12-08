namespace DAOlicious.Web.Accounts;

/// <summary>
/// An app signed in with an account (the native app, wish 18b, ADR 0037 point 5). Only the
/// token's hash is stored. The token works only while the account's security stamp is the
/// one it was created under, so removing a passkey (which changes the stamp) signs every app
/// out, like every browser.
/// </summary>
/// <param name="Id">Short random id, to name the device when it is removed.</param>
/// <param name="Name">Device name the app sent (e.g. "iPhone"), shortened.</param>
/// <param name="TokenHash">SHA-256 (hex) of the token.</param>
/// <param name="Stamp">The account's security stamp when the token was created.</param>
/// <param name="CreatedAt">When the app signed in.</param>
public sealed record AppDevice(string Id, string Name, string TokenHash, string Stamp, DateTimeOffset CreatedAt);
