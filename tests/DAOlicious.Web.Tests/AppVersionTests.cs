using DAOlicious.Web.News;

namespace DAOlicious.Web.Tests;

public sealed class AppVersionTests
{
    [Theory]
    [InlineData("5b98a89c0ffee5b98a89c0ffee5b98a89c0ffee1", "5b98a89")]
    [InlineData("rollback-5b98a89c0ffee5b98a89c0ffee5b98a89c0ffee1", "rollback-5b98a89")]
    [InlineData("dev", "dev")]
    [InlineData("test-sha", "test-sha")]
    [InlineData("", "dev")]
    [InlineData(null, "dev")]
    public void ShortCommit_ShortensOnlyCommitHashes(string? version, string expected) =>
        Assert.Equal(expected, AppVersion.ShortCommit(version));
}
