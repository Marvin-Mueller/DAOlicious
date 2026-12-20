namespace DAOlicious.App.Core;

/// <summary>Why a call to the app API did not give an answer the app can use.</summary>
public enum AppApiFailure
{
    /// <summary>No answer: no network, the server is down or the call took too long. Keep the cached data.</summary>
    Offline = 0,

    /// <summary>The token is missing, wrong or revoked: sign in again.</summary>
    SignedOut = 1,

    /// <summary>The recipe or entry does not exist (any more).</summary>
    NotFound = 2,

    /// <summary>Too many wrong tokens or sign-ins from this device; <see cref="AppApiException.RetryAfter"/> says when to try again.</summary>
    TooManyAttempts = 3,

    /// <summary>The server did not accept the request (a bug in the app, never retried as is).</summary>
    Rejected = 4,

    /// <summary>The server failed; try again later.</summary>
    ServerError = 5,

    /// <summary>The server speaks another contract version: the app needs an update.</summary>
    WrongVersion = 6,
}

/// <summary>A failed app API call, with the error code of the server's answer when there was one.</summary>
public sealed class AppApiException : Exception
{
    /// <summary>Creates the exception for a failure.</summary>
    public AppApiException(AppApiFailure failure, string? code = null, TimeSpan? retryAfter = null, Exception? inner = null)
        : base($"App API call failed: {failure}{(code is null ? "" : $" ({code})")}", inner)
    {
        Failure = failure;
        Code = code;
        RetryAfter = retryAfter;
    }

    /// <summary>Creates an exception without a known failure (for serializers and analyzers).</summary>
    public AppApiException()
        : this(AppApiFailure.ServerError)
    {
    }

    /// <summary>Creates an exception with a message only; counts as a server error.</summary>
    public AppApiException(string message)
        : base(message)
    {
        Failure = AppApiFailure.ServerError;
    }

    /// <summary>Creates an exception with a message and cause; counts as a server error.</summary>
    public AppApiException(string message, Exception innerException)
        : base(message, innerException)
    {
        Failure = AppApiFailure.ServerError;
    }

    /// <summary>What went wrong.</summary>
    public AppApiFailure Failure { get; }

    /// <summary>The <c>error</c> code of the server's answer (e.g. <c>bad_request</c>), or null.</summary>
    public string? Code { get; }

    /// <summary>When to try again after <see cref="AppApiFailure.TooManyAttempts"/>, if the server said.</summary>
    public TimeSpan? RetryAfter { get; }
}
