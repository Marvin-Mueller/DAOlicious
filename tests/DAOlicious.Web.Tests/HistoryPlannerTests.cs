using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Tests;

/// <summary>What the history remembers and what an undo would take back (docs/features/history.md).</summary>
public sealed class HistoryPlannerTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TestDataDir _dir = new("dao-history-");
    private readonly HouseholdStores _household;
    private int _minute;

    public HistoryPlannerTests()
    {
        _household = new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private static ShoppingEntry Entry(string id, string name, bool done = false) =>
        new(id, name, 100, "g", null, [], false, "r", "Suppe", done);

    private DateTimeOffset Next() => Now.AddMinutes(_minute++);

    private HistoryEntry PutAway(string id, string name, string? group = null) =>
        _household.Record(HistorySource.PutAway, Next(), () => _household.Pantry.PutAway([Entry(id, name, done: true)], Today), group: () => group)!;

    /// <summary>The part of an undo that needs no request.</summary>
    private HistoryPlan Move(string id, bool undo = true)
    {
        var now = Next();
        var all = _household.History.Recent(now);
        var plan = new HistoryPlanner(_household.HistoryRows, all).Plan(all.Single(e => e.Id == id), now);
        foreach (var store in _household.HistoryRows)
        {
            store.Store(plan.Rows.Where(r => r.Store == store.Name).ToDictionary(r => r.Key, r => r.After));
        }

        _household.History.SetMove(id, new HistoryMove(now, undo, plan.Rows), now);
        return plan;
    }

    private double? Grams(string name) => _household.Pantry.All().SingleOrDefault(p => p.Name == name)?.Amounts.Single().Amount;

    [Fact]
    public void NothingChanged_LeavesNoEntry()
    {
        Assert.Null(_household.Record(HistorySource.PutAway, Now, () => { }));
        Assert.Empty(_household.History.Recent(Now));
    }

    [Fact]
    public void WriteThatOnlyTeachesTheApp_LeavesNoEntry()
    {
        Assert.Null(_household.Record(HistorySource.Receipt, Now, () => _household.Bought.Note("Milch", "M-Budget Milch", "Migros", Today, Now)));
        Assert.Empty(_household.History.Recent(Now));
    }

    [Fact]
    public void Undo_TakesTheLinesBack_AndPutBackBringsTheVerySameOnes()
    {
        var entry = _household.Record(HistorySource.RecipeOnList, Next(), () => _household.ShoppingList.SetRecipe("r", [Entry("1", "Reis"), Entry("2", "Lauch")]))!;

        _ = Move(entry.Id);
        Assert.Empty(_household.ShoppingList.GetAll());

        _ = Move(entry.Id, undo: false);
        Assert.Equal(["1", "2"], _household.ShoppingList.GetAll().Select(e => e.Id));
    }

    [Fact]
    public void Undo_LeavesATickedLine_AndSaysWhich()
    {
        var entry = _household.Record(HistorySource.RecipeOnList, Next(), () => _household.ShoppingList.SetRecipe("r", [Entry("1", "Reis"), Entry("2", "Lauch")]))!;
        _household.ShoppingList.Toggle(ShoppingList.KeyOf("Lauch"));

        var plan = Move(entry.Id);

        Assert.Equal(["Lauch"], plan.Kept);
        Assert.Equal("Lauch", Assert.Single(_household.ShoppingList.GetAll()).Name);

        // Putting back brings only what the undo had taken.
        _ = Move(entry.Id, undo: false);
        Assert.Equal(["Lauch", "Reis"], _household.ShoppingList.GetAll().Select(e => e.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Undo_TakesOnlyItsOwnAmount_WhenTheHistoryAddedMoreLater()
    {
        var first = PutAway("1", "Reis");
        _ = PutAway("2", "Reis");
        Assert.Equal(200, Grams("Reis"));

        Assert.Empty(Move(first.Id).Kept);
        Assert.Equal(100, Grams("Reis"));

        _ = Move(first.Id, undo: false);
        Assert.Equal(200, Grams("Reis"));
    }

    [Fact]
    public void TwoAdditions_AreBothUndone_OldestFirst_AndPutBack()
    {
        var first = PutAway("1", "Reis");
        var second = PutAway("2", "Reis");

        _ = Move(first.Id);
        Assert.Empty(Move(second.Id).Kept);
        Assert.Empty(_household.Pantry.All());

        _ = Move(second.Id, undo: false);
        _ = Move(first.Id, undo: false);
        Assert.Equal(200, Grams("Reis"));
    }

    [Theory]
    [InlineData(null, null, 0)]
    [InlineData("week:1", "week:1", 0)]
    [InlineData("week:1", null, 0)]
    [InlineData("week:1", "week:2", 1)]
    [InlineData(null, "week:1", 1)]
    public void PutBack_DoublesNothing_ThatCameOntoTheListAgain(string? batch, string? again, int comesBack)
    {
        var list = _household.ShoppingList;
        var entry = _household.Record(HistorySource.RecipeOnList, Next(), () => list.SetRecipe("r", [Entry("1", "Reis")], batch))!;
        _ = Move(entry.Id);
        list.SetRecipe("r", [Entry("2", "Reis")], again);

        Assert.Equal(comesBack, Move(entry.Id, undo: false).Rows.Count);
        Assert.Equal(1 + comesBack, list.GetAll().Count);
    }

    [Fact]
    public void Undo_OfAReplacedRecipe_DoesNotBringItsOlderLinesBack()
    {
        var list = _household.ShoppingList;
        HistoryEntry Put(string id)
        {
            return _household.Record(HistorySource.RecipeOnList, Next(), () => list.SetRecipe("r", [Entry(id, "Reis")]))!;
        }

        _ = Put("1");
        var second = Put("2");
        _ = Put("3");

        Assert.Empty(Move(second.Id).Rows);
        Assert.Equal("3", Assert.Single(list.GetAll()).Id);
    }

    [Fact]
    public void PutBack_BringsTheLineAsItWasRightBeforeTheUndo()
    {
        var list = _household.ShoppingList;
        var entry = _household.Record(HistorySource.RecipeOnList, Next(), () => list.SetRecipe("r", [Entry("1", "Reis")]))!;
        var moved = list.GetAll()[0] with { Department = "dairy" };
        list.HistoryRows.Store(new Dictionary<string, System.Text.Json.JsonElement?>
        {
            ["1"] = System.Text.Json.JsonSerializer.SerializeToElement(moved, System.Text.Json.JsonSerializerOptions.Web),
        });

        _ = Move(entry.Id);
        _ = Move(entry.Id, undo: false);

        Assert.Equal("dairy", Assert.Single(list.GetAll()).Department);
    }

    [Fact]
    public void Undo_LeavesAnAmountSetByHand()
    {
        var entry = PutAway("1", "Reis");
        _ = _household.Pantry.Update(ShoppingList.KeyOf("Reis"), 70, "g", null);

        var plan = Move(entry.Id);

        Assert.Empty(plan.Rows);
        Assert.Equal(["Reis"], plan.Kept);
        Assert.Equal(70, Grams("Reis"));
    }

    [Fact]
    public void Undo_NeverBringsBackOnTheListWhatStaysAtHome()
    {
        _household.ShoppingList.SetRecipe("r", [Entry("1", "Reis"), Entry("2", "Lauch")]);
        _household.ShoppingList.Toggle(ShoppingList.KeyOf("Reis"));
        _household.ShoppingList.Toggle(ShoppingList.KeyOf("Lauch"));
        var entry = _household.Record(HistorySource.PutAway, Next(), () => _household.Pantry.PutAway(_household.ShoppingList.TakeDone(), Today))!;
        _ = _household.Pantry.Update(ShoppingList.KeyOf("Reis"), 70, "g", null);

        _ = Move(entry.Id);

        Assert.Equal("Lauch", Assert.Single(_household.ShoppingList.GetAll()).Name);
        Assert.Equal("Reis", Assert.Single(_household.Pantry.All()).Name);
    }

    [Fact]
    public void OneWalk_IsOneEntry_AndUndoneAsAWhole()
    {
        var first = PutAway("1", "Reis", group: "walk");
        var second = PutAway("2", "Reis", group: "walk");
        _ = PutAway("3", "Lauch", group: "walk");

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(3, Assert.Single(_household.History.Recent(Next())).Changes.Count);

        _ = Move(first.Id);
        Assert.Empty(_household.Pantry.All());

        // What comes after the undo is a new entry, not a way to bring the old one back.
        Assert.NotEqual(first.Id, PutAway("4", "Reis", group: "walk").Id);
    }

    [Fact]
    public void Entries_GoAfterThirtyDays_AndTheOldestWhenThereAreTooMany()
    {
        for (var i = 0; i <= HistoryStore.MaxEntries; i++)
        {
            _ = _household.RecordRecipe($"r{i}", "Suppe", Now.AddMinutes(i));
        }

        var kept = _household.History.Recent(Now.AddMinutes(HistoryStore.MaxEntries));
        Assert.Equal(HistoryStore.MaxEntries, kept.Count);
        Assert.DoesNotContain(kept, e => e.RecipeId == "r0");
        Assert.Empty(_household.History.Recent(Now.AddDays(HistoryStore.KeepDays + 1)));
    }

    [Fact]
    public void DeletedPerson_TakesTheirMealsAlong()
    {
        _ = _household.RecordMeal("robin", "d1", Now);
        _ = _household.RecordRecipe("r", "Suppe", Now);

        _household.History.RemovePerson("robin", Now);

        Assert.Equal(HistorySource.RecipeAdded, Assert.Single(_household.History.Recent(Now)).Source);
    }
}
