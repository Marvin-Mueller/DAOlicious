using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>How full the one machine is (wish 17f stage 3): households and volume against 80 %.</summary>
public sealed class CapacityCheckTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-capacity-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(0, 20, 0, false)]
    [InlineData(15, 20, 75, false)]
    [InlineData(16, 20, 80, true)]
    [InlineData(25, 20, 100, true)]
    [InlineData(0, 0, 100, true)]
    public void Households_AreTightFrom80PercentOfTheLimit(int households, int limit, int percent, bool tight)
    {
        var check = new CapacityCheck(households, limit, null, null);

        Assert.Equal(percent, check.HouseholdPercent);
        Assert.Equal(tight, check.HouseholdsTight);
        Assert.Equal(tight, check.Tight);
        Assert.Null(check.DiskUsedPercent);
        Assert.False(check.DiskTight);
    }

    [Fact]
    public void Disk_IsTightFrom80PercentUsed()
    {
        Assert.Equal(79, new CapacityCheck(0, 20, 210, 1000).DiskUsedPercent);
        Assert.False(new CapacityCheck(0, 20, 210, 1000).Tight);
        Assert.True(new CapacityCheck(0, 20, 200, 1000).DiskTight);
        Assert.True(new CapacityCheck(0, 20, 200, 1000).Tight);
        Assert.Null(new CapacityCheck(0, 20, 200, 0).DiskUsedPercent);
    }

    [Fact]
    public void FolderSize_CountsNestedFiles_AndAMissingFolderIsEmpty()
    {
        _ = Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        File.WriteAllText(Path.Combine(_dir, "a.json"), "1234");
        File.WriteAllText(Path.Combine(_dir, "sub", "b.json"), "56");

        Assert.Equal(6, FolderSize.Of(_dir));
        Assert.Equal(0, FolderSize.Of(Path.Combine(_dir, "missing")));
    }
}
