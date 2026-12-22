namespace DAOlicious.App.Core;

/// <summary>
/// The device's safe place for the sign-in (Keychain, Android Keystore). Only reading may fail,
/// with <see cref="SecretUnreadableException"/>; a safe that cannot be written keeps nothing, so
/// the person signs in again at the next start.
/// </summary>
public interface ISecretStore
{
    /// <summary>The kept text, or null when nothing is kept.</summary>
    /// <exception cref="SecretUnreadableException">The safe refused, so it may still keep one.</exception>
    Task<string?> ReadAsync();

    /// <summary>Keeps the text in place of the one before.</summary>
    Task WriteAsync(string secret);

    /// <summary>Removes the text.</summary>
    void Clear();
}
