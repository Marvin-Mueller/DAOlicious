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
        Assert.Equal([new("pomodoro fresco", false, "tomate"), new("Parmesan", true, "Parmesan")], pasta.Lines);
    }

    [Fact]
    public void MainLineIsDefining_AndOnlyHiddenFlagsAreLikely()
    {
        var result = Rate();

        var tomato = Assert.Single(result.Dishes[0].Flags);
        Assert.Equal("tomate", tomato.CanonicalName);
        Assert.Equal("defining", tomato.Role);
        Assert.Empty(result.Dishes[0].Likely);

        // The keyword finds the type the reader left open; the cream is only likely.
        var soup = result.Dishes[1];
        Assert.Equal(["Rahm"], soup.Likely);
        Assert.Equal("supporting", Assert.Single(soup.Flags).Role);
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
        // The canonical name per line lets the app name a point in the menu's words (wish 14d).
        Assert.Equal("kürbis", dish.GetProperty("lines")[0].GetProperty("name").GetString());
    }

    [Fact]
    public void UnknownVersion_FailsFast() =>
        Assert.Throws<InvalidOperationException>(() => Rate("""{"v": 2, "dishes": []}"""));
}
