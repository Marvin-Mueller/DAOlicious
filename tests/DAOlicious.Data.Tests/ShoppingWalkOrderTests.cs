using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>The household's own walking order through a market: completing, moving, grouping.</summary>
public sealed class ShoppingWalkOrderTests
{
    private static ShoppingLine Line(string name, string department, bool done = false) =>
        new(name, name, "", [], [], false, [], done, null, department);

    [Fact]
    public void Complete_WithoutOrder_IsTheDefault()
    {
        Assert.Equal(ShoppingDepartments.Order, ShoppingDepartments.Complete(null));
        Assert.Equal(ShoppingDepartments.Order, ShoppingDepartments.Complete([]));
        Assert.True(ShoppingDepartments.IsDefault(null));
    }

    [Fact]
    public void Complete_DropsUnknownAndDuplicateKeys_AndAppendsMissingOnesInDefaultOrder()
    {
        var order = ShoppingDepartments.Complete(["dairy", "nonsense", "dairy", "produce"]);

        Assert.Equal(
            ["dairy", "produce", "bakery", "pantry", "spices", "drinks", "meat-fish", "chilled", "frozen", "other"],
            order);
        Assert.False(ShoppingDepartments.IsDefault(order));
    }

    [Fact]
    public void Move_Up_SwapsWithTheOneBefore()
    {
        var order = ShoppingDepartments.Move(null, "bakery", up: true);

        Assert.Equal("bakery", order[0]);
        Assert.Equal("produce", order[1]);
        Assert.Equal(ShoppingDepartments.Order.Count, order.Count);
    }

    [Fact]
    public void Move_Down_SwapsWithTheOneAfter()
    {
        var order = ShoppingDepartments.Move(null, "produce", up: false);

        Assert.Equal(["bakery", "produce"], order.Take(2));
    }

    [Theory]
    [InlineData("produce", true)]
    [InlineData("other", false)]
    [InlineData("nonsense", true)]
    [InlineData(null, false)]
    public void Move_AtTheEdgeOrUnknown_ChangesNothing(string? key, bool up) =>
        Assert.Equal(ShoppingDepartments.Order, ShoppingDepartments.Move(null, key, up));

    [Fact]
    public void Move_UpAndDownAgain_IsTheDefaultAgain()
    {
        var once = ShoppingDepartments.Move(null, "dairy", up: true);

        Assert.True(ShoppingDepartments.IsDefault(ShoppingDepartments.Move(once, "dairy", up: false)));
    }

    [Fact]
    public void Rank_FollowsTheOwnOrder()
    {
        IReadOnlyList<string> own = ["dairy", "produce"];

        Assert.Equal(0, ShoppingDepartments.Rank("dairy", own));
        Assert.Equal(1, ShoppingDepartments.Rank("produce", own));
        Assert.Equal(ShoppingDepartments.Order.Count - 1, ShoppingDepartments.Rank("nonsense", own));
        Assert.Equal(0, ShoppingDepartments.Rank("produce"));
    }

    [Fact]
    public void ByDepartment_UsesTheOwnOrder()
    {
        ShoppingLine[] lines = [Line("Äpfel", "produce"), Line("Brot", "bakery"), Line("Hafermilch", "chilled")];

        var groups = ShoppingList.ByDepartment(lines, ["chilled", "bakery"]);

        Assert.Equal(["chilled", "bakery", "produce"], groups.Select(g => g.Department));
    }

    [Fact]
    public void ByDepartment_WithoutOwnOrder_KeepsTheDefault()
    {
        ShoppingLine[] lines = [Line("Hafermilch", "chilled"), Line("Äpfel", "produce")];

        Assert.Equal(["produce", "chilled"], ShoppingList.ByDepartment(lines).Select(g => g.Department));
    }

    [Fact]
    public void InWalkingOrder_KeepsOpenLinesFirst_AndOrderWithinADepartment()
    {
        ShoppingLine[] lines =
        [
            Line("Äpfel", "produce"), Line("Birnen", "produce"), Line("Hafermilch", "chilled"), Line("Brot", "bakery", done: true),
        ];

        var walked = ShoppingList.InWalkingOrder(lines, ["chilled", "bakery", "produce"]);

        Assert.Equal(["Hafermilch", "Äpfel", "Birnen", "Brot"], walked.Select(l => l.Name));
    }

    [Theory]
    [InlineData("chilled", 0, 0)]
    [InlineData("produce", 3, 3)]
    [InlineData("produce", 99, -1)]
    [InlineData("other", -5, 0)]
    public void MoveTo_PutsTheDepartmentThere_AndKeepsTheOthersInOrder(string key, int place, int expected)
    {
        var order = ShoppingDepartments.MoveTo(null, key, place);

        Assert.Equal(key, order[expected < 0 ? order.Count - 1 : expected]);
        Assert.Equal(ShoppingDepartments.Order.Where(k => k != key), order.Where(k => k != key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nowhere")]
    public void MoveTo_UnknownDepartment_ChangesNothing(string? key) =>
        Assert.Equal(ShoppingDepartments.Order, ShoppingDepartments.MoveTo(null, key, 0));
}
