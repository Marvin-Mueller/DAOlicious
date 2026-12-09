using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Tomato is a histamine problem, cream a lactose one; nothing else is known.</summary>
file sealed class MenuLookup : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) => canonicalName.ToUpperInvariant() switch
    {
        "TOMATE" => new(new HistamineProfile(ToleranceClass.Avoid, HistamineMechanisms.HighHistamineContent, false), new LactoseProfile(LactoseLoad.None)),
        "RAHM" => new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.High)),
        _ => null,
    };

    public string DisplayName(string canonicalName) => canonicalName;
}

file sealed class NoSubstitutes : ISubstitutionLookup
{
    public Substitution? Find(string canonicalName, CookingContext context) => null;
}

/// <summary>rate-dishes (wish 14c): dishes are rated like recipes, likely hidden lines are added and marked.</summary>
public sealed class MenuRatingTests
{
    /// <summary>The input exactly as ingest/daolicious_ingest/menu_photo.py writes it (contract v1).</summary>
    private const string Input = """
        {"v": 1, "dishes": [
          {"name": "Spaghetti al pomodoro", "type": "pasta",
           "lines": [{"text": "pomodoro fresco", "de": "Tomate", "canonical_name": "tomate", "main": true}]},
          {"name": "Vellutata di zucca", "type": null,
           "lines": [{"text": "zucca", "de": "Kürbis", "canonical_name": "kürbis", "main": true}]}
        ]}
        """;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };

    private static readonly HiddenIngredients Hidden = HiddenIngredients.LoadFromJson("""
        {"version": 1, "types": [
          {"type": "pasta", "keywords": ["spaghetti"], "likely": ["Parmesan", "Tomate"]},
          {"type": "cream-soup", "keywords": ["vellutata"], "likely": ["Rahm"]}
        ]}
        """);

    private static MenuOutputDto Rate(string json = Input) =>
        new MenuRating(new IngestProcessor(new MenuLookup(), new NoSubstitutes()), Hidden)
            .Rate(JsonSerializer.Deserialize<MenuInputDto>(json, Json)!);

    [Fact]
    public void DescribedLinesComeFirst_ThenLikelyOnesWithoutWhatTheMenuNames()
    {
        var pasta = Rate().Dishes[0];

        Assert.Equal("Spaghetti al pomodoro", pasta.Name);
        Assert.Equal([new("pomodoro fresco", false, "tomate", "Defining"), new("Parmesan", true, "Parmesan", "Supporting")], pasta.Lines);
    }

    [Fact]
    public void MainLineIsDefining_AndOnlyHiddenFlagsAreLikely()
    {
        var result = Rate();

        // Lines the lookup does not know are gap flags (ADR 0070); only the rated ones count here.
        var tomato = Assert.Single(result.Dishes[0].Flags, f => f.Gap is null);
        Assert.Equal("tomate", tomato.CanonicalName);
        Assert.Equal("defining", tomato.Role);
        Assert.Empty(result.Dishes[0].Likely);

        // The keyword finds the type the reader left open; the cream is only likely.
        var soup = result.Dishes[1];
        Assert.Equal(["Rahm"], soup.Likely);
        Assert.Equal("supporting", Assert.Single(soup.Flags, f => f.Gap is null).Role);
    }

    [Fact]
    public void Output_UsesTheStoredContractNames()
    {
        var json = JsonSerializer.Serialize(Rate(), Json);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(1, doc.RootElement.GetProperty("v").GetInt32());
        var dish = doc.RootElement.GetProperty("dishes")[1];
        Assert.Equal(RecipeOutputDto.CurrentFlagsVersion, dish.GetProperty("flags_version").GetInt32());
        Assert.True(dish.GetProperty("lines")[1].GetProperty("likely").GetBoolean());
        Assert.Equal("Rahm", dish.GetProperty("likely")[0].GetString());
    }

    [Fact]
    public void ComponentOfTheDishName_AddsItsLikelyLines_ToTheChosenType()
    {
        var hidden = HiddenIngredients.LoadFromJson("""
            {"version": 1,
             "types": [{"type": "pasta", "keywords": ["spaghetti"], "likely": ["Parmesan"]}],
             "components": [{"type": "pesto", "keywords": ["pesto"], "likely": ["Rahm"]}]}
            """);
        var menu = JsonSerializer.Deserialize<MenuInputDto>("""
            {"v": 1, "dishes": [{"name": "Trofie al pesto", "type": "pasta",
              "lines": [{"text": "trofie", "de": "Trofie", "canonical_name": "trofie", "main": true}]}]}
            """, Json)!;

        var dish = new MenuRating(new IngestProcessor(new MenuLookup(), new NoSubstitutes()), hidden).Rate(menu).Dishes[0];

        Assert.Equal(["Parmesan", "Rahm"], dish.Lines.Where(l => l.Likely).Select(l => l.CanonicalName));
        // The lookup does not know Parmesan: it is a likely gap flag (ADR 0070), the cream a likely load.
        Assert.Equal(["Parmesan", "Rahm"], dish.Likely);
        Assert.Equal("unknown", Assert.Single(dish.Flags, f => f.CanonicalName == "Parmesan").Gap);
    }

    [Fact]
    public void UnknownVersion_FailsFast() =>
        Assert.Throws<InvalidOperationException>(() => Rate("""{"v": 2, "dishes": []}"""));
}
