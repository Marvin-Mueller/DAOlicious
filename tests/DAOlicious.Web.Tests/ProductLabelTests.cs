using System.Text.Json.Nodes;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Photograph the label" (scanner-label-photo): the photo becomes a label folder and a reading
/// job, the checked text is stored for the save job, and nothing reaches another barcode's folder.
/// </summary>
public sealed class ProductLabelTests : IDisposable
{
    private const string Barcode = "4006381333931";

    private readonly string _root = Directory.CreateTempSubdirectory("dao-label-").FullName;
    private readonly DraftStore _drafts;
    private readonly ImportJobScheduler _jobs = new(TimeProvider.System);
    private readonly FakeProducts _products = new();

    public ProductLabelTests()
    {
        _drafts = new DraftStore(_root, TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Photo_BecomesALabelFolder_AndAReadingJob()
    {
        var next = await Upload(new DraftReading(true), Photo("etikett.jpg", "image/jpeg", 3));

        var job = Assert.Single(_jobs.Recent(10));
        Assert.Equal(ImportJobKind.ExtractLabel, job.Kind);
        Assert.Equal($"/shopping?scan={Barcode}&etikett={job.DraftId}&job={job.Id}", next);
        Assert.Equal(Barcode, _drafts.LabelBarcodeOf(job.DraftId));
        Assert.Null(_drafts.LabelOf(job.DraftId));
        Assert.Null(_drafts.Read(job.DraftId!));
    }

    [Theory]
    [InlineData(true, "etikett.exe", "application/x-msdownload", 3, "type")]
    [InlineData(true, "etikett.jpg", "image/jpeg", 0, "empty")]
    [InlineData(false, "etikett.jpg", "image/jpeg", 3, "off")]
    public async Task UnusablePhoto_GoesBackWithAProblem_AndStartsNothing(bool enabled, string name, string type, int length, string problem)
    {
        var next = await Upload(new DraftReading(enabled), Photo(name, type, length));

        Assert.Equal($"/shopping?scan={Barcode}&etikett-problem={problem}", next);
        Assert.Empty(_jobs.Recent(10));
    }

    [Fact]
    public async Task WrongBarcode_GoesBackToTheCamera()
    {
        var form = new FormCollection(new Dictionary<string, StringValues> { ["code"] = "123" }, new FormFileCollection { Photo("a.jpg", "image/jpeg", 3) });

        var next = await ProductLabelEndpoints.UploadAsync(form, _drafts, new DraftReading(true), _products, _jobs, CancellationToken.None);

        Assert.Equal(ProductEndpoints.StartAddress, next);
        Assert.Empty(_jobs.Recent(10));
    }

    [Fact]
    public async Task CheckedText_IsStoredForTheSaveJob_WithKnownTracesOnly()
    {
        var id = await _drafts.CreateLabelAsync(new DraftFile("a.jpg", "image/jpeg", new MemoryStream([1, 2, 3])), Barcode, CancellationToken.None);

        var next = ProductLabelEndpoints.Save(Form(id, "Tomaten,\n  Salz", "Celery", "Unicorn", "Celery"), _drafts, _products, _jobs);

        var job = Assert.Single(_jobs.Recent(10));
        Assert.Equal((ImportJobKind.SaveLabel, Barcode, id), (job.Kind, job.Barcode, job.DraftId));
        Assert.Equal($"/shopping?scan={Barcode}&job={job.Id}", next);
        var label = _drafts.LabelOf(id);
        Assert.NotNull(label);
        Assert.Equal((Barcode, "Sauce", "Demo", "", "Portion 30 g", "Tomaten, Salz"), (label.Barcode, label.Name, label.Brand, label.Quantity, label.Serving, label.Ingredients));
        Assert.Equal(["Celery"], label.Traces);
        var stored = JsonNode.Parse(await File.ReadAllTextAsync(_drafts.LabelFileOf(id)))!;
        Assert.Equal("Tomaten, Salz", (string?)stored["ingredients"]);
        Assert.Equal("Portion 30 g", (string?)stored["serving"]);
    }

    [Fact]
    public async Task EmptyList_GoesBackToTheCheck_AndStartsNothing()
    {
        var id = await _drafts.CreateLabelAsync(new DraftFile("a.jpg", "image/jpeg", new MemoryStream([1])), Barcode, CancellationToken.None);

        var next = ProductLabelEndpoints.Save(Form(id, "  "), _drafts, _products, _jobs);

        Assert.Equal($"/shopping?scan={Barcode}&etikett={id}&etikett-problem=list", next);
        Assert.Empty(_jobs.Recent(10));
    }

    [Fact]
    public async Task OtherDrafts_AreNoLabels()
    {
        var receipt = await _drafts.CreateReceiptAsync(new DraftFile("a.jpg", "image/jpeg", new MemoryStream([1])), CancellationToken.None);

        Assert.Null(_drafts.LabelBarcodeOf(receipt));
        Assert.Null(_drafts.LabelBarcodeOf("../etc"));
        Assert.Equal(ProductEndpoints.StartAddress, ProductLabelEndpoints.Save(Form(receipt, "Salz"), _drafts, _products, _jobs));
        _drafts.DeleteLabel(receipt);
        Assert.True(Directory.Exists(_drafts.FolderOf(receipt)));
        Assert.Empty(_jobs.Recent(10));
    }

    [Fact]
    public async Task GermanListAtOpenFoodFacts_RefusesThePhoto_AndStartsNothing()
    {
        _products.Product = Product(ProductState.Ok, fromLabel: false);

        var next = await Upload(new DraftReading(true), Photo("etikett.jpg", "image/jpeg", 3));

        Assert.Equal($"/shopping?scan={Barcode}", next);
        Assert.Empty(_jobs.Recent(10));
    }

    [Fact]
    public async Task GermanListAtOpenFoodFacts_RefusesTheCheckedText_AndDropsTheFolder()
    {
        var id = await _drafts.CreateLabelAsync(new DraftFile("a.jpg", "image/jpeg", new MemoryStream([1])), Barcode, CancellationToken.None);
        _products.Product = Product(ProductState.Ok, fromLabel: false);

        var next = ProductLabelEndpoints.Save(Form(id, "Salz"), _drafts, _products, _jobs);

        Assert.Equal($"/shopping?scan={Barcode}", next);
        Assert.Empty(_jobs.Recent(10));
        Assert.Null(_drafts.LabelBarcodeOf(id));
    }

    [Theory]
    [InlineData(ProductState.OtherLanguage, false)]
    [InlineData(ProductState.NoIngredients, false)]
    [InlineData(ProductState.Ok, true)]
    public async Task WithoutAGermanList_ThePhotoIsTaken(ProductState state, bool fromLabel)
    {
        _products.Product = Product(state, fromLabel);

        _ = await Upload(new DraftReading(true), Photo("etikett.jpg", "image/jpeg", 3));

        Assert.Equal(ImportJobKind.ExtractLabel, Assert.Single(_jobs.Recent(10)).Kind);
    }

    private static ProductReadModel Product(ProductState state, bool fromLabel) =>
        new(Barcode, "Sauce", "", "", state, [], [], [], [], false, null, DateTimeOffset.UnixEpoch, fromLabel);

    private sealed class FakeProducts : IProductQuery
    {
        public ProductReadModel? Product { get; set; }

        public ProductReadModel? Find(string barcode) => Product;
    }

    private Task<string> Upload(DraftReading reading, IFormFile photo) =>
        ProductLabelEndpoints.UploadAsync(
            new FormCollection(new Dictionary<string, StringValues> { ["code"] = Barcode }, new FormFileCollection { photo }),
            _drafts, reading, _products, _jobs, CancellationToken.None);

    private static FormFile Photo(string name, string type, int length) =>
        new(new MemoryStream(new byte[length]), 0, length, "file", name) { Headers = new HeaderDictionary(), ContentType = type };

    private static FormCollection Form(string id, string ingredients, params string[] traces) =>
        new(new Dictionary<string, StringValues>
        {
            ["id"] = id,
            ["name"] = " Sauce ",
            ["brand"] = "Demo",
            ["quantity"] = "",
            ["serving"] = " Portion\n 30 g ",
            ["ingredients"] = ingredients,
            ["traces"] = traces,
        });
}
