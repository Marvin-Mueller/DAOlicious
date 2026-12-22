using System.Net;
using System.Text;

namespace DAOlicious.App.Core.Tests;

/// <summary>The app's sign-in over a fake server, dialog and safe.</summary>
public sealed class AppSessionTests : IDisposable
{
    private const string Alex = """{"id":"a1","name":"Alex","personId":"p1"}""";
    private const string Device = """{"id":"d1","name":"iPhone","createdAt":"2026-12-20T10:00:00+00:00"}""";
    private const string KeptAlex = $$"""{"token":"daoapp_kept","account":{{Alex}}}""";

    private readonly Server _server = new();
    private readonly HttpClient _http;
    private readonly AppApiClient _client;
    private readonly Dialog _dialog = new();
    private readonly Safe _safe = new();
    private readonly AppSession _session;
    private int _changes;

    public AppSessionTests()
    {
        _http = new HttpClient(_server) { BaseAddress = new Uri("https://dao.test/") };
        _client = new AppApiClient(_http);
        _session = new AppSession(_client, _dialog, _safe, "iPhone");
        _session.Changed += (_, _) => _changes++;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _session.Dispose();
        _http.Dispose();
        _server.Dispose();
    }

    [Fact]
    public async Task SigningIn_AsksTheDialogWithTheServersOptions_AndKeepsTheToken()
    {
        Assert.Equal(SignInOutcome.Done, await _session.SignInAsync());

        Assert.Equal("""{"challenge":"AQID"}""", _dialog.Asked);
        Assert.Contains("\"device\":\"iPhone\"", _server.Bodies[^1], StringComparison.Ordinal);
        Assert.Equal(AppSessionState.SignedIn, _session.State);
        Assert.Equal("Alex", _session.Account?.Name);
        Assert.Equal("daoapp_new", _client.Token);
        Assert.Contains("daoapp_new", _safe.Content, StringComparison.Ordinal);
        Assert.Equal(1, _changes);
    }

    [Theory]
    [InlineData(PasskeyFailure.Cancelled, SignInOutcome.Cancelled)]
    [InlineData(PasskeyFailure.NoPasskey, SignInOutcome.Refused)]
    [InlineData(PasskeyFailure.Failed, SignInOutcome.Refused)]
    public async Task ADialogWithoutAnswer_ChangesNothing(PasskeyFailure failure, SignInOutcome expected)
    {
        _dialog.Failure = failure;

        Assert.Equal(expected, await _session.SignInAsync());

        Assert.Null(_safe.Content);
        Assert.Equal(0, _changes);
        Assert.Equal(["/api/app/v1/sign-in/options"], _server.Paths);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "1", SignInOutcome.Refused)]
    [InlineData(HttpStatusCode.TooManyRequests, "1", SignInOutcome.TooManyAttempts)]
    [InlineData(HttpStatusCode.InternalServerError, "1", SignInOutcome.Unreachable)]
    [InlineData(HttpStatusCode.OK, "2", SignInOutcome.AppTooOld)]
    [InlineData(HttpStatusCode.OK, null, SignInOutcome.Unreachable)]
    public async Task AServerThatDoesNotSignIn_ChangesNothing(HttpStatusCode status, string? version, SignInOutcome expected)
    {
        _server.SignIn = () => Answer("{}", status, version);

        Assert.Equal(expected, await _session.SignInAsync());

        Assert.Null(_client.Token);
        Assert.Null(_safe.Content);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"token":"","account":null}""")]
    public async Task WithoutAReadableSignIn_TheAppStartsSignedOut(string? kept)
    {
        _safe.Content = kept;
        Assert.Equal(AppSessionState.Starting, _session.State);

        await _session.RestoreAsync();

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Empty(_server.Paths);
        Assert.Equal(1, _changes);
    }

    [Fact]
    public async Task AKeptSignIn_IsCheckedAndTakesTheNewName()
    {
        _safe.Content = KeptAlex;
        _server.Me = () => Answer($$"""{"account":{{Alex.Replace("Alex", "Alexa", StringComparison.Ordinal)}},"device":{{Device}}}""");

        await _session.RestoreAsync();

        Assert.Equal("Alexa", _session.Account?.Name);
        Assert.Equal("daoapp_kept", _client.Token);
        Assert.Contains("Alexa", _safe.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOfflineStart_StaysSignedIn()
    {
        _safe.Content = KeptAlex;
        _server.Me = () => throw new HttpRequestException("no network");

        await _session.RestoreAsync();

        Assert.Equal(AppSessionState.SignedIn, _session.State);
        Assert.Equal("Alex", _session.Account?.Name);
        Assert.Equal(KeptAlex, _safe.Content);
    }

    [Fact]
    public async Task ARevokedToken_EndsTheSignIn()
    {
        _safe.Content = KeptAlex;
        _server.Me = () => Answer("""{"error":"unauthorized"}""", HttpStatusCode.Unauthorized);

        await _session.RestoreAsync();

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Null(_client.Token);
        Assert.Null(_safe.Content);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, null)]
    [InlineData(HttpStatusCode.Unauthorized, null)]
    [InlineData(HttpStatusCode.InternalServerError, AppApiFailure.ServerError)]
    public async Task SigningOut_NeedsTheServer(HttpStatusCode status, AppApiFailure? failure)
    {
        var signedOut = failure is null;
        _ = await _session.SignInAsync();
        _server.SignOut = () => Answer("{}", status);

        Assert.Equal(failure, await _session.SignOutAsync());

        Assert.Equal(signedOut ? AppSessionState.SignedOut : AppSessionState.SignedIn, _session.State);
        Assert.Equal(signedOut, _safe.Content is null);
        Assert.Equal(signedOut, _client.Token is null);
    }

    private static HttpResponseMessage Answer(string json, HttpStatusCode status = HttpStatusCode.OK, string? version = "1")
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (version is not null)
        {
            response.Headers.Add("X-DAO-Api", version);
        }

        return response;
    }

    private sealed class Server : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        public List<string> Bodies { get; } = [];

        private static readonly Func<HttpResponseMessage> Options = () => Answer("""{"challenge":"AQID"}""");

        public Func<HttpResponseMessage> SignIn { get; set; } =
            () => Answer($$"""{"token":"daoapp_new","device":{{Device}},"account":{{Alex}}}""");

        public Func<HttpResponseMessage> Me { get; set; } = () => Answer($$"""{"account":{{Alex}},"device":{{Device}}}""");

        public Func<HttpResponseMessage> SignOut { get; set; } = () => Answer("{}", HttpStatusCode.NoContent);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Paths.Add(path);
            Bodies.Add(request.Content is { } body ? await body.ReadAsStringAsync(cancellationToken) : "");
            return path switch
            {
                "/api/app/v1/sign-in/options" => Options(),
                "/api/app/v1/sign-in" => SignIn(),
                "/api/app/v1/me" => Me(),
                "/api/app/v1/sign-out" => SignOut(),
                _ => throw new InvalidOperationException(path),
            };
        }
    }

    private sealed class Dialog : IPasskeyDialog
    {
        public string? Asked { get; private set; }

        public PasskeyFailure? Failure { get; set; }

        public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default)
        {
            Asked = optionsJson;
            return Failure is { } failure ? Task.FromException<string>(new PasskeyException(failure)) : Task.FromResult("{}");
        }
    }

    private sealed class Safe : ISecretStore
    {
        public string? Content { get; set; }

        public Task<string?> ReadAsync() => Task.FromResult(Content);

        public Task WriteAsync(string secret)
        {
            Content = secret;
            return Task.CompletedTask;
        }

        public void Clear() => Content = null;
    }
}
