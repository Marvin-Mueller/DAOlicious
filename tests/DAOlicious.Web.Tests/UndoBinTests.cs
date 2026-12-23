using DAOlicious.Web.Household;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>Removing with undo: what the stores remember, and the state a post asks for.</summary>
public sealed class UndoBinTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-undo-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Restore_PutsEveryEntryBackInItsPlace_Once()
    {
        var bin = new UndoBin<string>(e => e);
        List<string> all = ["a1", "b", "a2", "c"];

        bin.Remove(all, "a", e => e.StartsWith('a', StringComparison.Ordinal));
        Assert.Equal(["b", "c"], all);

        Assert.True(bin.Restore(all, "a"));
        Assert.Equal(["a1", "b", "a2", "c"], all);
        Assert.False(bin.Restore(all, "a"));
    }

    [Fact]
    public void Restore_OnAShorterList_AddsAtTheEnd_AndNeverTwice()
    {
        var bin = new UndoBin<string>(e => e);
        List<string> all = ["a", "b", "c"];
        bin.Remove(all, "c", e => e == "c");
        all.Clear();

        Assert.True(bin.Restore(all, "c"));
        Assert.Equal(["c"], all);

        bin.Remove(all, "c", e => e == "c");
        all.Add("c");
        Assert.True(bin.Restore(all, "c"));
        Assert.Equal(["c"], all);
    }

    [Fact]
    public void OnlyTheLastRemovals_AreRemembered_AndForgottenOnesStayGone()
    {
        var bin = new UndoBin<string>(e => e);
        List<string> all = [.. Enumerable.Range(0, 30).Select(i => $"r{i}")];
        foreach (var id in all.ToList())
        {
            bin.Remove(all, id, e => e == id);
        }

        bin.Forget(e => e == "r28");

        Assert.False(bin.Restore(all, "r0"));
        Assert.False(bin.Restore(all, "r28"));
        Assert.True(bin.Restore(all, "r29"));
    }

    [Fact]
    public void OwnLine_GoesAndComesBack_WithoutTouchingARecipesLine()
    {
        var list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        _ = list.AddOwn("Kerzen", "Robin");
        list.SetRecipe("gratin", [new("r1", "Kerzen", null, null, null, [], false, "gratin", "Gratin", false)]);
        var before = list.GetAll();

        list.RemoveOwn("KERZEN");
        Assert.Equal("gratin", Assert.Single(list.GetAll()).RecipeId);

        Assert.True(list.RestoreOwn("KERZEN"));
        Assert.Equal(before.Select(e => e.Id), list.GetAll().Select(e => e.Id));
        Assert.Equal("Robin", list.GetAll()[0].AddedBy);
        Assert.False(list.RestoreOwn("SEIFE"));
    }

    [Theory]
    [InlineData(null, "remove", true)]
    [InlineData("true", "remove", true)]
    [InlineData("false", "restore", false)]
    public void RemovedState_RunsWhatThePostAsksFor(string? removed, string ran, bool stored)
    {
        var form = new FormCollection(removed is null ? [] : new() { [RemovedState.Field] = removed });
        List<string> calls = [];

        var result = RemovedState.Apply(form, () => calls.Add("remove"), () =>
        {
            calls.Add("restore");
            return false;
        });

        Assert.Equal([ran], calls);
        Assert.Equal(stored, result);
    }
}
