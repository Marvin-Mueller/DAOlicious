using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The household's own aisle per item: learnt by hand, used before the guess.</summary>
public sealed class ShoppingAisleMemoryTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-aisles-" + Guid.NewGuid().ToString("N"));

    private ShoppingAisleMemory NewMemory() => new(new HouseholdFolder(_dir));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void RemembersPerItem_IgnoringCaseAndSpaces_AndSurvivesARestart()
    {
        NewMemory().Remember("Hafer  Drink", "drinks", Noon);

        var reloaded = NewMemory();
        Assert.Equal("drinks", reloaded.For(" hafer drink "));
        Assert.Null(reloaded.For("Haferflocken"));
    }

    [Fact]
    public void TheLastChoiceWins_OneEntryPerItem()
    {
        var memory = NewMemory();
        memory.Remember("Kerzen", "other", Noon);
        memory.Remember("KERZEN", "pantry", Noon.AddMinutes(1));

        Assert.Equal("pantry", memory.For("Kerzen"));
        _ = Assert.Single(File.ReadAllText(memory.FilePath).Split("\"item\"")[1..]);
    }

    [Theory]
    [InlineData("Kerzen", "nonsense")]
    [InlineData("Kerzen", null)]
    [InlineData("", "pantry")]
    [InlineData("   ", "pantry")]
    public void IgnoresUnknownDepartmentsAndEmptyNames(string name, string? department)
    {
        var memory = NewMemory();
        memory.Remember(name, department, Noon);

        Assert.Null(memory.For(name));
        Assert.False(File.Exists(memory.FilePath));
    }

    [Fact]
    public void KeepsTheNewestItemsOnly()
    {
        var memory = NewMemory();
        for (var i = 0; i <= ShoppingAisleMemory.MaxItems; i++)
        {
            memory.Remember($"Item {i}", "pantry", Noon.AddMinutes(i));
        }

        Assert.Null(memory.For("Item 0"));
        Assert.Equal("pantry", memory.For($"Item {ShoppingAisleMemory.MaxItems}"));
    }

    [Fact]
    public void ChoosingTheSameDepartmentAgain_KeepsAnItemInRegularUse()
    {
        var memory = NewMemory();
        memory.Remember("Hafermilch", "drinks", Noon);
        for (var i = 1; i < ShoppingAisleMemory.MaxItems; i++)
        {
            memory.Remember($"Item {i}", "pantry", Noon.AddMinutes(i));
        }

        // Picked again this week: it counts as recent, so the next newcomer evicts "Item 1".
        memory.Remember("Hafermilch", "drinks", Noon.AddDays(1));
        memory.Remember("Newcomer", "pantry", Noon.AddDays(2));

        Assert.Equal("drinks", memory.For("Hafermilch"));
        Assert.Null(memory.For("Item 1"));
    }

    [Fact]
    public void Forget_RemovesOnlyThatItem_AndSurvivesARestart()
    {
        var memory = NewMemory();
        memory.Remember("Kerzen", "pantry", Noon);
        memory.Remember("Hafer Drink", "drinks", Noon);

        Assert.True(memory.Forget(" kerzen "));

        var reloaded = NewMemory();
        Assert.Null(reloaded.For("Kerzen"));
        Assert.Equal("drinks", reloaded.For("Hafer Drink"));
        Assert.Equal(new Dictionary<string, string> { ["HAFER DRINK"] = "drinks" }, reloaded.Snapshot());
    }

    [Fact]
    public void Forget_AnUnknownOrEmptyItem_ChangesNothing()
    {
        var memory = NewMemory();

        Assert.False(memory.Forget("Kerzen"));
        Assert.False(memory.Forget("  "));
        Assert.Empty(memory.Snapshot());
    }
}
