using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>A host's list as the ingest writes it (docs/data-contract.md).</summary>
public sealed class RatedListTests
{
    private const string Line = """[{"raw": "2 dl Rahm", "canonical_name": "rahm", "amount": 2, "unit": "dl", "role": "defining"}]""";
    private const string Flag = """[{"display_name": "Rahm", "canonical_name": "rahm", "role": "defining", "histamine_class": "WellTolerated", "lactose": "High"}]""";

    [Fact]
    public void Read_TakesTitleLinesAndFlags()
    {
        var list = RatedList.Read(Json("Curry", Line, Flag))!;

        Assert.Equal("Curry", list.Title);
        Assert.Equal("rahm", Assert.Single(list.Ingredients).CanonicalName);
        Assert.Equal("High", Assert.Single(list.Flags).Lactose);
    }

    [Fact]
    public void Read_GivesNoAnswer_RatherThanAFalseOne()
    {
        Assert.Null(RatedList.Read(Json("", Line, Flag, RecipeDbSchema.FlagsVersion - 1)));
        Assert.Null(RatedList.Read(Json("", "[]", "[]")));
        Assert.Null(RatedList.Read(Json("", Line, """[{"display_name": 5}]""")));
        Assert.Null(RatedList.Read("{}"));
        Assert.Null(RatedList.Read("{"));
    }

    private static string Json(string title, string lines, string flags, int version = RecipeDbSchema.FlagsVersion) =>
        $$"""{"title": "{{title}}", "ingredients": {{lines}}, "flags": {{flags}}, "flags_version": {{version.ToString(CultureInfo.InvariantCulture)}}}""";
}
