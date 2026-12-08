using System.Text.Json;
using DAOlicious.Data;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>
/// The scorer writes the flags format the read side expects: both follow the version in
/// <c>data/recipes-db-contract.json</c> (docs/data-contract.md).
/// </summary>
public sealed class FlagsVersionContractTests
{
    [Fact]
    public void WrittenFlagsVersion_IsTheContractVersion_AndTheOneTheReaderKnows()
    {
        var file = Directory.GetParent(AppContext.BaseDirectory)!.FullName;
        while (!File.Exists(Path.Combine(file, "data", "recipes-db-contract.json")))
        {
            file = Directory.GetParent(file)?.FullName ?? throw new InvalidOperationException("Contract file not found.");
        }

        using var contract = JsonDocument.Parse(File.ReadAllText(Path.Combine(file, "data", "recipes-db-contract.json")));
        Assert.Equal(RecipeOutputDto.CurrentFlagsVersion, contract.RootElement.GetProperty("flagsVersion").GetInt32());
        Assert.Equal(RecipeDbSchema.FlagsVersion, RecipeOutputDto.CurrentFlagsVersion);
    }
}
