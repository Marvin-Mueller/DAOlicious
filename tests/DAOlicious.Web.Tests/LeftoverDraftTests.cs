using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>Drafting a recipe from leftovers (docs/features/leftovers.md): request and daily cap.</summary>
public sealed class LeftoverDraftTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"drafts-{Guid.NewGuid():N}");
    private readonly ManualTimeProvider _time = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Request_CarriesOnlyRestrictionKeys_ForTheWholeParty()
    {
        IReadOnlyList<IntoleranceSettings> party =
        [
            new(HistamineActive: true, LactoseActive: false, AssumeFresh: false),
            new(HistamineActive: false, LactoseActive: true, AssumeFresh: false, AvoidLowLactose: true, Diet: Diet.Vegetarian, Avoid: FoodTraits.Gluten),
        ];

        var request = LeftoverDraftRequest.For(["Reis", "Zucchini"], party, headcount: 3);

        Assert.Equal(["Reis", "Zucchini"], request.Words);
        Assert.Equal(3, request.Servings);
        Assert.Equal("histamine", request.Avoid[0]);
        Assert.Equal("lactose-strict", request.Avoid[1]);
        Assert.Contains("diet:Vegetarian", request.Avoid);
        Assert.Contains("trait:Gluten", request.Avoid);
        Assert.Contains("trait:Meat", request.Avoid); // the diet expanded to its traits
        Assert.All(request.Avoid, key => Assert.Matches("^(histamine|lactose|lactose-strict|diet:[A-Za-z]+|trait:[A-Za-z]+)$", key));
    }

    [Fact]
    public void Request_WithoutRestrictions_IsEmpty_AndServingsAreClamped()
    {
        var request = LeftoverDraftRequest.For(["Reis"], [new(false, false, false)], headcount: 40);

        Assert.Empty(request.Avoid);
        Assert.Equal(LeftoverDraftRequest.MaxServings, request.Servings);
        Assert.Equal(1, LeftoverDraftRequest.For(["Reis"], [], headcount: 0).Servings);
    }

    [Fact]
    public void CreateGenerated_WritesTheRequest_ForTheIngest()
    {
        var store = new DraftStore(_root, _time);

        var id = store.CreateGenerated(new(["Reis"], ["histamine"], 2))!;

        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(store.FolderOf(id), "generate.json")));
        Assert.Equal("Reis", json.RootElement.GetProperty("words")[0].GetString());
        Assert.Equal("histamine", json.RootElement.GetProperty("avoid")[0].GetString());
        Assert.Equal(2, json.RootElement.GetProperty("servings").GetInt32());
        Assert.Null(store.Read(id)); // no draft until the ingest has written one
    }

    [Fact]
    public void CreateGenerated_StopsAtTheDailyCap_EvenAfterDraftsAreDeleted_AndOpensAgainNextDay()
    {
        var store = new DraftStore(_root, _time);
        for (var i = 0; i < DraftStore.MaxGeneratedPerDay; i++)
        {
            store.Delete(store.CreateGenerated(new(["Reis"], [], 2))!);
        }

        Assert.Equal(DraftStore.MaxGeneratedPerDay, store.GeneratedToday());
        Assert.Null(store.CreateGenerated(new(["Reis"], [], 2)));

        _time.Advance(TimeSpan.FromHours(25));
        Assert.Equal(0, store.GeneratedToday());
        Assert.NotNull(store.CreateGenerated(new(["Reis"], [], 2)));
    }

    [Fact]
    public void CreateGenerated_ParallelTaps_NeverPassTheCap()
    {
        var store = new DraftStore(_root, _time);

        var ids = new string?[DraftStore.MaxGeneratedPerDay * 3];
        _ = Parallel.For(0, ids.Length, i => ids[i] = store.CreateGenerated(new(["Reis"], [], 2)));

        Assert.Equal(DraftStore.MaxGeneratedPerDay, ids.Count(id => id is not null));
        Assert.Equal(DraftStore.MaxGeneratedPerDay, store.GeneratedToday());
    }

    [Fact]
    public void CreateGenerated_RemembersTheListToRetryFrom()
    {
        var store = new DraftStore(_root, _time);

        var id = store.CreateGenerated(new(["Reis"], [], 2), "/recipes?have=Reis")!;
        var plain = store.CreateGenerated(new(["Reis"], [], 2))!;

        Assert.True(store.IsGenerated(id));
        Assert.Equal("/recipes?have=Reis", store.GeneratedBackOf(id));
        Assert.Null(store.GeneratedBackOf(plain));
        Assert.False(store.IsGenerated(Guid.NewGuid().ToString("N")));
    }
}
