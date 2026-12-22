namespace DAOlicious.App.Core;

/// <summary>The device's safe could not be read; whether it keeps a sign-in is unknown.</summary>
public sealed class SecretUnreadableException : Exception
{
    /// <summary>Without details.</summary>
    public SecretUnreadableException()
    {
    }

    /// <summary>With a message.</summary>
    public SecretUnreadableException(string message)
        : base(message)
    {
    }

    /// <summary>With the platform's own error.</summary>
    public SecretUnreadableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
