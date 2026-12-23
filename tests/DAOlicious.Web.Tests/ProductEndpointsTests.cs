using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Check a product": a stored product answers at once, an unknown one starts one
/// product job, an old one is refreshed in the background, a wrong number goes back to the field.
/// </summary>
public sealed class ProductEndpointsTests : IDisposable
{
    private const string Barcode = "4006381333931";

    private readonly FixedTime _time = new(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeProductQuery _products = new();
    private readonly ImportJobScheduler _jobs;
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-check-").FullName;
    private readonly CheckedProductStore _history;

    public ProductEndpointsTests()
    {
        _jobs = new ImportJobScheduler(_time);
        _history = new CheckedProductStore(new HouseholdFolder(_dir));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void StoredProduct_AnswersWithoutAJob()
    {
        _products.Add(Product(fetched: _time.GetUtcNow().AddDays(-2)));

        var next = ProductEndpoints.Check(Barcode, _products, _jobs, _history, _time, NullLoggerFactory.Instance);

        Assert.Equal($"/shopping?scan={Barcode}", next);
        Assert.Empty(_jobs.Recent(10));
        Assert.Equal([Barcode], _history.Newest());
    }

    [Fact]
    public void HistoryThatCannotBeSaved_StillAnswers()
    {
        _products.Add(Product(fetched: _time.GetUtcNow().AddDays(-2)));
        // A folder where the file belongs: every save fails.
        _ = Directory.CreateDirectory(_history.FilePath);

        var next = ProductEndpoints.Check(Barcode, _products, _jobs, _history, _time, NullLoggerFactory.Instance);

        Assert.Equal($"/shopping?scan={Barcode}", next);
        Assert.Empty(_history.Newest());
    }

    [Fact]
    public void UnknownProduct_StartsOneJob_AndFollowsIt()
    {
        var first = ProductEndpoints.Check("4006 3813 3393 1", _products, _jobs, _history, _time, NullLoggerFactory.Instance);
        var again = ProductEndpoints.Check(Barcode, _products, _jobs, _history, _time, NullLoggerFactory.Instance);

        var job = Assert.Single(_jobs.Recent(10));
        Assert.Equal(ImportJobKind.Product, job.Kind);
        Assert.Equal(Barcode, job.Barcode);
        Assert.Equal($"/shopping?scan={Barcode}&job={job.Id}", first);
        Assert.Equal(first, again);
        Assert.Equal([Barcode], _history.Newest());
    }

    [Fact]
    public void OldProduct_AnswersFromTheStoredRow_AndRefreshesInTheBackground()
    {
        _products.Add(Product(fetched: _time.GetUtcNow().AddDays(-31)));

        var next = ProductEndpoints.Check(Barcode, _products, _jobs, _history, _time, NullLoggerFactory.Instance);

        Assert.Equal($"/shopping?scan={Barcode}", next);
        Assert.Equal(Barcode, Assert.Single(_jobs.Recent(10)).Barcode);
    }

    [Theory]
    [InlineData("4006381333932")]
    [InlineData("12ab")]
    [InlineData("")]
    public void WrongNumber_GoesBackToTheField(string code)
    {
        var next = ProductEndpoints.Check(code, _products, _jobs, _history, _time, NullLoggerFactory.Instance);

        Assert.StartsWith("/shopping?scan=1&invalid=", next, StringComparison.Ordinal);
        Assert.Empty(_history.Newest());
        Assert.Empty(_jobs.Recent(10));
    }

    [Fact]
    public void TooManyLookups_AskToWait()
    {
        for (var i = 0; i < ProductEndpoints.MaxLookupsPerMinute; i++)
        {
            _ = _jobs.EnqueueProduct($"{i:D12}0");
        }

        var next = ProductEndpoints.Check(Barcode, _products, _jobs, _history, _time, NullLoggerFactory.Instance);

        Assert.Equal($"/shopping?scan={Barcode}&wait=1", next);
        Assert.Empty(_history.Newest());
    }

    private static ProductReadModel Product(DateTimeOffset fetched) => new(
        Barcode, "Haferdrink", "Hof", "1 l", ProductState.Ok,
        [new ProductLabelLine("Hafer", "hafer", false)], [], [], [], false, null, fetched);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
