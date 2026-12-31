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

        Assert.Equal("Curry", list.Lines.Title);
        Assert.Equal("rahm", Assert.Single(list.Lines.Ingredients).CanonicalName);
        Assert.Equal("High", Assert.Single(list.Lines.Flags).Lactose);
        Assert.Empty(list.Headings);
    }

    [Fact]
    public void Read_KeepsHeadingsApart_WithTheirFlags()
    {
        const string lines = """[{"raw": "Rahm", "canonical_name": "rahm", "role": "defining"}, {"raw": "1 kg Reis", "canonical_name": "reis", "role": "defining"}]""";

        var list = RatedList.Read(Json("", lines, Flag, headings: "[0]"))!;

        Assert.Equal("reis", Assert.Single(list.Lines.Ingredients).CanonicalName);
        Assert.Empty(list.Lines.Flags);
        Assert.Equal("High", Assert.Single(Assert.Single(list.Headings).Flags).Lactose);
    }

    [Fact]
    public void Read_NamesTheLinesThatWereHardToRead()
    {
        var json = Json("", Line, Flag);

        Assert.Empty(RatedList.Read(json)!.Uncertain);
        Assert.Equal(["2 dl Rahm"], RatedList.Read(json.Replace("\"flags_version\"", "\"uncertain\": [\"2 dl Rahm\"], \"flags_version\"", StringComparison.Ordinal))!.Uncertain);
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

    private static string Json(string title, string lines, string flags, int version = RecipeDbSchema.FlagsVersion, string headings = "[]") =>
        $$"""{"title": "{{title}}", "ingredients": {{lines}}, "headings": {{headings}}, "flags": {{flags}}, "flags_version": {{version.ToString(CultureInfo.InvariantCulture)}}}""";
}
