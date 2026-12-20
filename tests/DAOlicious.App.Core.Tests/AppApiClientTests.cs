using System.Net;
using System.Text;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core.Tests;

/// <summary>The typed app API client over a fake handler: routes, token, version check, failures.</summary>
public sealed class AppApiClientTests : IDisposable
{
    private readonly List<IDisposable> _owned = [];
    private const string MeJson =
        """{"account":{"id":"a1","name":"Alex","personId":"p1"},"device":{"id":"d1","name":"iPhone","createdAt":"2026-12-20T10:00:00+00:00"}}""";

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var owned in _owned)
        {
            owned.Dispose();
        }
    }

    private HttpClient Http(HttpMessageHandler handler)
    {
        _owned.Add(handler);
        var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("https://dao.test/") };
        _owned.Add(http);
        return http;
    }

    private (AppApiClient Client, FakeHandler Handler) NewClient(Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var handler = new FakeHandler(answer);
        return (new AppApiClient(Http(handler)) { Token = "daoapp_token" }, handler);
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK, string? version = "1")
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (version is not null)
        {
            response.Headers.Add("X-DAO-Api", version);
        }

        return response;
    }

    [Fact]
    public async Task ReadsAnAnswerOfTheContractWithTheToken()
    {
        var (client, handler) = NewClient(_ => Json(MeJson));

        var me = await client.MeAsync();

        Assert.Equal("Alex", me.Account.Name);
        Assert.Equal("p1", me.Account.PersonId);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://dao.test/api/app/v1/me", request.Uri);
        Assert.Equal("Bearer daoapp_token", request.Authorization);
    }

    [Fact]
    public async Task SendsChangesAsContractJson()
    {
        var (client, handler) = NewClient(_ => Json("""{"plan":{"today":"2026-12-20","lastDay":"2026-12-27","meals":[]},"rejected":[1]}"""));

        var answer = await client.SyncWeekPlanAsync(new AppPlanSyncRequest(
            [new AppPlanChange(AppPlanChangeKind.Remove, Id: "m1")]));

        Assert.Equal([1], answer.Rejected);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.EndsWith("/api/app/v1/week-plan/sync", request.Uri, StringComparison.Ordinal);
        Assert.Contains("\"kind\":\"Remove\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"m1\"", request.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMissingRecipeIsNullAndItsIdIsEscaped()
    {
        var (client, handler) = NewClient(_ => Json("""{"error":"not_found"}""", HttpStatusCode.NotFound));

        Assert.Null(await client.RecipeAsync("chefkoch-1/../x"));
        Assert.EndsWith("/recipes/chefkoch-1%2F..%2Fx", Assert.Single(handler.Requests).Uri, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "unauthorized", AppApiFailure.SignedOut)]
    [InlineData(HttpStatusCode.BadRequest, "bad_request", AppApiFailure.Rejected)]
    [InlineData(HttpStatusCode.InternalServerError, null, AppApiFailure.ServerError)]
    [InlineData(HttpStatusCode.NotFound, "not_found", AppApiFailure.NotFound)]
    public async Task ErrorAnswersBecomeFailuresWithTheirCode(HttpStatusCode status, string? code, AppApiFailure failure)
    {
        var body = code is null ? "<html>oops</html>" : $$"""{"error":"{{code}}"}""";
        var (client, _) = NewClient(_ => Json(body, status));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.HouseholdAsync());

        Assert.Equal(failure, error.Failure);
        Assert.Equal(code, error.Code);
    }

    [Fact]
    public async Task TooManyAttemptsSaysWhenToTryAgain()
    {
        var (client, _) = NewClient(_ =>
        {
            var response = Json("""{"error":"too_many_attempts"}""", HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(60));
            return response;
        });

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.MeAsync());

        Assert.Equal(AppApiFailure.TooManyAttempts, error.Failure);
        Assert.Equal(TimeSpan.FromSeconds(60), error.RetryAfter);
    }

    [Fact]
    public async Task AnAnswerOfAnotherContractIsRefused()
    {
        var (client, _) = NewClient(_ => Json(MeJson, version: "2"));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.MeAsync());

        Assert.Equal(AppApiFailure.WrongVersion, error.Failure);
    }

    [Fact]
    public async Task AnAnswerWithoutTheContractHeaderIsNotOnlineYet()
    {
        // The end of a redirect to a hotel Wi-Fi login page: no reason to update the app.
        var (client, _) = NewClient(_ => Json(MeJson, version: null));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.MeAsync());

        Assert.Equal(AppApiFailure.Offline, error.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, null, AppApiFailure.Offline)]
    [InlineData(HttpStatusCode.NotFound, null, AppApiFailure.Offline)]
    [InlineData(HttpStatusCode.Forbidden, null, AppApiFailure.Offline)]
    [InlineData(HttpStatusCode.Unauthorized, "2", AppApiFailure.WrongVersion)]
    [InlineData(HttpStatusCode.NotFound, "2", AppApiFailure.WrongVersion)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null, AppApiFailure.ServerError)]
    public async Task AnErrorFromOutsideTheContractKeepsTheTokenAndTheCache(HttpStatusCode status, string? version, AppApiFailure failure)
    {
        // A captive portal, a proxy or an older server without the route answers without the header.
        var (client, _) = NewClient(_ => Json("<html>login</html>", status, version));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.HouseholdAsync());

        Assert.Equal(failure, error.Failure);
        Assert.Equal("daoapp_token", client.Token);
    }

    [Fact]
    public async Task AMissingRecipeOutsideTheContractIsNoAnswer()
    {
        var (client, _) = NewClient(_ => Json("<html>not here</html>", HttpStatusCode.NotFound, version: null));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.RecipeAsync("chefkoch-1"));

        Assert.Equal(AppApiFailure.Offline, error.Failure);
    }

    [Fact]
    public async Task ABrokenConnectionWhileReadingCountsAsOffline()
    {
        var (client, _) = NewClient(_ => Broken(HttpStatusCode.OK));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.RecipesAsync());

        Assert.Equal(AppApiFailure.Offline, error.Failure);
    }

    [Fact]
    public async Task ABrokenConnectionWhileReadingAnErrorKeepsTheFailure()
    {
        var (client, _) = NewClient(_ => Broken(HttpStatusCode.Unauthorized));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.MeAsync());

        Assert.Equal(AppApiFailure.SignedOut, error.Failure);
        Assert.Null(error.Code);
    }

    private static HttpResponseMessage Broken(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status) { Content = new StreamContent(new BrokenStream()) };
        response.Content.Headers.ContentType = new("application/json");
        response.Headers.Add("X-DAO-Api", "1");
        return response;
    }

    [Fact]
    public async Task NoNetworkCountsAsOffline()
    {
        var (client, _) = NewClient(_ => throw new HttpRequestException("no route"));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.RecipesAsync());

        Assert.Equal(AppApiFailure.Offline, error.Failure);
    }

    [Fact]
    public async Task ASlowServerCountsAsOfflineAfterTheTimeout()
    {
        var client = new AppApiClient(Http(new SlowHandler())) { Timeout = TimeSpan.FromMilliseconds(50) };

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.WeekPlanAsync());

        Assert.Equal(AppApiFailure.Offline, error.Failure);
        Assert.Equal("timeout", error.Code);
    }

    [Fact]
    public async Task CancellingByTheAppIsNoFailure()
    {
        var client = new AppApiClient(Http(new SlowHandler()));
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.DiaryAsync(cancel.Token));
    }

    [Fact]
    public async Task AnUnreadableAnswerIsAServerError()
    {
        var (client, _) = NewClient(_ => Json("not json"));

        var error = await Assert.ThrowsAsync<AppApiException>(() => client.ShoppingListAsync());

        Assert.Equal(AppApiFailure.ServerError, error.Failure);
    }

    [Fact]
    public async Task SigningOutForgetsTheToken()
    {
        var (client, handler) = NewClient(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.NoContent);
            response.Headers.Add("X-DAO-Api", "1");
            return response;
        });

        await client.SignOutAsync();

        Assert.Null(client.Token);
        Assert.EndsWith("/api/app/v1/sign-out", Assert.Single(handler.Requests).Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutATokenNoAuthorizationIsSent()
    {
        var (client, handler) = NewClient(_ => Json(MeJson));
        client.Token = null;

        _ = await client.MeAsync();

        Assert.Null(Assert.Single(handler.Requests).Authorization);
    }

    private sealed record SentRequest(HttpMethod Method, string Uri, string? Authorization, string? Body);

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<SentRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new SentRequest(request.Method, request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString(), body));
            return answer(request);
        }
    }

    private sealed class SlowHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    /// <summary>A body whose connection resets after the first bytes.</summary>
    private sealed class BrokenStream : Stream
    {
        private bool _sent;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_sent)
            {
                throw new IOException("connection reset");
            }

            _sent = true;
            buffer[offset] = (byte)'{';
            return 1;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
