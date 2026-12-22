using System.Net;
using System.Text;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core.Tests;

/// <summary>Waiting for a product the server has to look up first.</summary>
public sealed class ProductLookupTests : IDisposable
{
    private const string Barcode = "4006381333931";
    private const string Looking = """{"state":"Looking","job":"7b0d4f0e-5a52-4f0e-9d57-0d3a0f6f2a11"}""";

    private readonly Clock _time = new();
    private readonly Server _server = new();
    private readonly HttpClient _http;
    private readonly ProductLookup _lookup;

    public ProductLookupTests()
    {
        _http = new HttpClient(_server, disposeHandler: false) { BaseAddress = new Uri("https://dao.test/") };
        _lookup = new ProductLookup(new AppApiClient(_http), _time);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _http.Dispose();
        _server.Dispose();
    }

    [Fact]
    public async Task AsksOnceForTheProduct_AndThenAfterItsJob_UntilItIsThere()
    {
        _server.Answers = [Looking, Looking, """{"state":"Failed"}"""];

        var answer = await _lookup.FindAsync(Barcode);

        Assert.Equal(AppProductState.Failed, answer.State);
        Assert.Equal(
            [
                $"POST /api/app/v1/products/{Barcode}",
                $"GET /api/app/v1/products/{Barcode}?job=7b0d4f0e-5a52-4f0e-9d57-0d3a0f6f2a11",
                $"GET /api/app/v1/products/{Barcode}?job=7b0d4f0e-5a52-4f0e-9d57-0d3a0f6f2a11",
            ],
            _server.Asked);
        Assert.Equal(2 * ProductLookup.Pause, _time.Waited);
    }

    [Fact]
    public async Task AnAnswerWithoutALookup_NeedsNoWaiting()
    {
        _server.Answers = ["""{"state":"Busy"}"""];

        Assert.Equal(AppProductState.Busy, (await _lookup.FindAsync(Barcode)).State);
        Assert.Equal(TimeSpan.Zero, _time.Waited);
    }

    [Fact]
    public async Task ALookupThatNeverEnds_HasFailedAfterTheLimit()
    {
        _server.Answers = [Looking];

        Assert.Equal(AppProductState.Failed, (await _lookup.FindAsync(Barcode)).State);
        Assert.Equal(ProductLookup.Limit, _time.Waited);
    }

    [Fact]
    public async Task ClosingTheSheet_EndsTheWaiting()
    {
        using var closed = new CancellationTokenSource();
        _server.Answers = [Looking];
        _server.OnAsked = count =>
        {
            if (count == 2)
            {
                closed.Cancel();
            }
        };

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _lookup.FindAsync(Barcode, closed.Token));
        Assert.Equal(2, _server.Asked.Count);
    }

    /// <summary>Gives its answers in order and repeats the last one.</summary>
    private sealed class Server : HttpMessageHandler
    {
        public IReadOnlyList<string> Answers { get; set; } = [];

        public List<string> Asked { get; } = [];

        public Action<int>? OnAsked { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = Answers[Math.Min(Asked.Count, Answers.Count - 1)];
            Asked.Add($"{request.Method} {request.RequestUri!.PathAndQuery}");
            OnAsked?.Invoke(Asked.Count);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            response.Headers.Add("X-DAO-Api", "1");
            return Task.FromResult(response);
        }
    }

    /// <summary>A clock whose pauses are over at once and still count as time.</summary>
    private sealed class Clock : TimeProvider
    {
        public TimeSpan Waited { get; private set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Waited.Ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Waited += dueTime;
            return System.CreateTimer(callback, state, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }
}
