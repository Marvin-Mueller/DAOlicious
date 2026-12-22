namespace DAOlicious.App.Core;

/// <summary>
/// The device's safe place for the sign-in (Keychain, Android Keystore). It never throws: a
/// safe that cannot be read counts as empty, one that cannot be written keeps nothing, so the
/// person signs in again at the next start.
/// </summary>
public interface ISecretStore
{
    /// <summary>The kept text, or null.</summary>
    Task<string?> ReadAsync();

    /// <summary>Keeps the text in place of the one before.</summary>
    Task WriteAsync(string secret);

    /// <summary>Removes the text.</summary>
    void Clear();
}
