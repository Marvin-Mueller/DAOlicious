using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DAOlicious.Web.Operations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// In-app feedback: stored on the volume until the ops workflow has filed it as an issue,
/// then marked filed. The ops endpoints sit behind the site password.
/// </summary>
public sealed class FeedbackTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-feedback-" + Guid.NewGuid().ToString("N"));

    public FeedbackTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void EmptyMessagesAreRejectedAndLongOnesCut()
    {
        var store = new FeedbackStore(_dir, TimeProvider.System);
        Assert.False(store.Add("   ", "v", "de"));
        Assert.False(store.Add(null, "v", "de"));
        Assert.True(store.Add(new string('x', FeedbackStore.MaxLength + 10), "v", "de"));
        Assert.Equal(FeedbackStore.MaxLength, store.Pending().Single().Text.Length);
    }

    [Fact]
    public void FiledMessagesLeaveThePendingList()
    {
        var store = new FeedbackStore(_dir, TimeProvider.System);
        Assert.True(store.Add("Eins", "v", "de"));
        Assert.True(store.Add("Zwei", "v", "en"));
        var first = store.Pending()[0];

        Assert.Equal(1, store.MarkFiled([first.Id, "unbekannt"]));
        Assert.Equal("Zwei", store.Pending().Single().Text);
        Assert.Equal(0, store.MarkFiled([first.Id]));
    }

    [Fact]
    public void AMessageCutOffByACrash_DoesNotTakeTheNextOneWithIt()
    {
        var store = new FeedbackStore(_dir, TimeProvider.System);
        Assert.True(store.Add("Eins", "v", "de"));
        File.AppendAllText(Path.Combine(_dir, "feedback.jsonl"), "{\"id\":\"abc\",\"te");

        Assert.True(store.Add("Zwei", "v", "de"));

        Assert.Equal(["Eins", "Zwei"], store.Pending().Select(f => f.Text));
    }

    [Fact]
    public void PendingIsCapped()
    {
        var store = new FeedbackStore(_dir, TimeProvider.System);
        for (var i = 0; i < FeedbackStore.MaxPending; i++)
        {
            Assert.True(store.Add($"m{i}", "v", "de"));
        }

        Assert.False(store.Add("zu viel", "v", "de"));
    }

    [Fact]
    public async Task OpsEndpointsListAndMarkFeedback()
    {
        await using var factory = new FeedbackFactory(Path.Combine(_dir, "recipes.db"));
        using var anonymous = factory.CreateClient();
        using var denied = await anonymous.GetAsync(new Uri("/ops/feedback", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        var store = factory.Services.GetRequiredService<FeedbackStore>();
        Assert.True(store.Add("Knopf fehlt", "sha", "de"));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("dao:geheim")));

        using var list = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/feedback", UriKind.Relative)));
        var id = list.RootElement[0].GetProperty("id").GetString();
        Assert.Equal("Knopf fehlt", list.RootElement[0].GetProperty("text").GetString());

        using var done = await client.PostAsJsonAsync(new Uri("/ops/feedback/done", UriKind.Relative), new { ids = new[] { id } });
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Empty(store.Pending());
    }

    private sealed class FeedbackFactory(string dbPath) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", dbPath)
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
