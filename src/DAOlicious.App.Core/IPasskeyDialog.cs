namespace DAOlicious.App.Core;

/// <summary>The system's passkey dialog (AuthenticationServices on Apple, Credential Manager on Android).</summary>
public interface IPasskeyDialog
{
    /// <summary>
    /// Asks the person to sign in with a passkey and returns the assertion as WebAuthn JSON,
    /// the shape the browser's <c>PublicKeyCredential.toJSON()</c> has.
    /// </summary>
    /// <param name="optionsJson">The server's request options, as <c>/sign-in/options</c> sends them.</param>
    /// <param name="cancel">Closes the dialog.</param>
    /// <exception cref="PasskeyException">No assertion: closed, no passkey here, or the system refused.</exception>
    Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default);
}

/// <summary>Why the passkey dialog gave no assertion.</summary>
public enum PasskeyFailure
{
    /// <summary>The system refused, e.g. because it does not know the app as one of the site's.</summary>
    Failed = 0,

    /// <summary>The person closed the dialog.</summary>
    Cancelled = 1,

    /// <summary>This device has no passkey for the server.</summary>
    NoPasskey = 2,
}

/// <summary>The passkey dialog ended without an assertion.</summary>
public sealed class PasskeyException : Exception
{
    /// <summary>Creates the exception for a failure.</summary>
    public PasskeyException(PasskeyFailure failure, string? detail = null, Exception? inner = null)
        : base($"Passkey dialog: {failure}{(detail is null ? "" : $" ({detail})")}", inner)
    {
        Failure = failure;
    }

    /// <summary>Creates an exception without a known reason (for serializers and analyzers).</summary>
    public PasskeyException()
        : this(PasskeyFailure.Failed)
    {
    }

    /// <summary>Creates an exception with a message only; counts as refused by the system.</summary>
    public PasskeyException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and cause; counts as refused by the system.</summary>
    public PasskeyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>What went wrong.</summary>
    public PasskeyFailure Failure { get; }
}
