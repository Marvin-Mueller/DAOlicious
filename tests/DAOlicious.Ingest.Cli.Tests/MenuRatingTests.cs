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

/// <summary>rate-dishes: dishes are rated like recipes, likely hidden lines are added and marked.</summary>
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
        Assert.Equal(["Rahm"], dish.Likely);
    }

    [Fact]
    public void UnknownVersion_FailsFast() =>
        Assert.Throws<InvalidOperationException>(() => Rate("""{"v": 2, "dishes": []}"""));

    /// <summary>A dish guessed from a photo exactly as ingest/daolicious_ingest/plate_photo.py writes it.</summary>
    private const string Guess = """
        {"v": 1, "dishes": [{"name": "Vellutata", "type": "cream-soup", "lines": [
          {"text": "Kürbis", "de": "Kürbis", "canonical_name": "kürbis", "main": true, "likely": false, "grams": [150, 250]},
          {"text": "Sahne", "de": "Rahm", "canonical_name": "rahm", "main": true, "likely": true, "grams": [20, 60]},
          {"text": "Yuzu", "de": "Yuzu", "canonical_name": "yuzu", "main": false, "likely": false, "grams": null}
        ]}]}
        """;

    [Fact]
    public void GuessedLikelyLine_StaysLikely_KeepsItsGrams_AndReplacesTheTableEntry()
    {
        var dish = Rate(Guess).Dishes[0];

        var cream = Assert.Single(dish.Lines, l => string.Equals(l.CanonicalName, "rahm", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(("Sahne", true, "Supporting"), (cream.Text, cream.Likely, cream.Role));
        Assert.Equal([20m, 60m], cream.Grams);
        Assert.Equal("rahm", Assert.Single(dish.Likely), ignoreCase: true);
        Assert.Equal("supporting", Assert.Single(dish.Flags).Role);
    }

    [Fact]
    public void ValuesPer100g_ComeWithLinesThatHaveGrams_WhenTheFoodTableIsThere()
    {
        var nutrition = NutritionKnowledge.LoadDemo();
        var rating = new MenuRating(new IngestProcessor(new MenuLookup(), new NoSubstitutes()), Hidden, nutrition);

        var lines = rating.Rate(JsonSerializer.Deserialize<MenuInputDto>(Guess.Replace("kürbis", "kartoffel", StringComparison.Ordinal), Json)!).Dishes[0].Lines;

        Assert.NotNull(lines[0].Per100g);
        Assert.True(lines[1].Per100g![0] > 100m, "cream has energy");
        Assert.Null(lines[2].Per100g);
        Assert.All(Rate(Guess).Dishes[0].Lines, l => Assert.Null(l.Per100g));
    }

    [Theory]
    [InlineData("en", "Milk", "Milch", "Milk", "High")]
    [InlineData("en", "Cheese", "Käse", "Milk", "Low")]
    [InlineData("en", "walnuts", "Walnüsse", "Walnut", "None")]
    [InlineData("en", "Shrimp", "Garnelen", "Crustaceans", "None")]
    [InlineData("en", "peanut butter", "Erdnussbutter", "Peanut", "None")]
    [InlineData("en", "grated cheese", "Geriebener Käse", "Milk", "Low")]
    [InlineData("en", "peppers", "Paprika", "Nightshades", "None")]
    [InlineData("es", "salsa de pescado", "Fischsauce", "Fish", "None")]
    [InlineData("es", "tortilla de patatas", "Rührei", "Egg", "None")]
    [InlineData("es", "tortilla francesa", "Rührei", "Egg", "None")]
    [InlineData("es", "tortilla de trigo", "Weizentortilla", "Gluten", "None")]
    [InlineData("es", "huevo duro", "Eier", "Egg", "None")]
    [InlineData("en", "heavy cream", "Schlagsahne", "Milk", "High")]
    [InlineData("en", "double cream", "Schlagsahne", "Milk", "High")]
    [InlineData("en", "boiled eggs", "Eier", "Egg", "None")]
    [InlineData("en", "omelette", "Rührei", "Egg", "None")]
    [InlineData("en", "cherry tomatoes", "Kirschtomaten", "Nightshades", "None")]
    [InlineData("es", "queso rallado", "Geriebener Käse", "Milk", "Low")]
    [InlineData("es", "Leche", "Milch", "Milk", "High")]
    [InlineData("es", "natillas", "Vanillesauce", "Milk", "High")]
    [InlineData("en", "custard", "Vanillesauce", "Milk", "High")]
    [InlineData("es", "Queso", "Käse", "Milk", "Low")]
    [InlineData("es", "nueces", "Walnüsse", "Walnut", "None")]
    [InlineData("es", "Harina", "Mehl", "Gluten", "None")]
    public void TypedFood_InTheLanguageOfTheApp_IsRatedByItsGermanName(string language, string typed, string german, string contains, string lactose)
    {
        var dish = RateTyped(language, typed);

        var line = Assert.Single(dish.Lines, l => l.Text == typed);
        Assert.Equal((german, false, false), (line.CanonicalName, line.Likely, line.Unrated));
        var flag = Assert.Single(dish.Flags, f => f.CanonicalName == german);
        Assert.Contains(contains, flag.Contains!);
        Assert.Equal(lactose, flag.Lactose);
    }

    [Theory]
    [InlineData("de", "Rahm")]
    [InlineData("de", "Sahne")]
    [InlineData("en", "cream")]
    [InlineData("es", "nata")]
    public void TypedFood_TheDishAlreadyHas_ConfirmsItsLine(string language, string typed)
    {
        var dish = RateTyped(language, typed);

        var cream = Assert.Single(dish.Lines, l => l.CanonicalName is "sahne" or "Rahm" or "Sahne");
        Assert.False(cream.Likely);
        Assert.Equal([typed], cream.Typed);
        Assert.Equal([20m, 60m], cream.Grams);
        Assert.DoesNotContain("sahne", dish.Likely);
    }

    [Fact]
    public void TypedFood_NoListKnows_SaysSo() =>
        Assert.True(Assert.Single(RateTyped("en", "zorblax").Lines, l => l.Text == "zorblax").Unrated);

    [Theory]
    [InlineData("en", "coconut butter")]
    [InlineData("en", "peanut butter cups")]
    [InlineData("es", "salsa de queso")]
    [InlineData("es", "tortilla")]
    [InlineData("es", "tortillas")]
    public void TypedFood_ThatOnlyPartlyMatchesAGermanWord_IsNotRated(string language, string typed) =>
        Assert.True(Assert.Single(RateTyped(language, typed).Lines, l => l.Text == typed).Unrated);

    [Fact]
    public void TypedFood_NextToAProductMadeOfIt_GetsItsOwnLine()
    {
        var dish = Rate(new DishInputDto("Pasta", null,
        [
            new("Tomatensauce", "Tomatensauce", "tomatensauce", Main: false),
            new("tomatoes", "tomatoes", "tomatoes", Main: false, Typed: true),
        ], "en"));

        Assert.Equal(["Tomatensauce", "tomatoes"], dish.Lines.Select(l => l.Text));
    }

    /// <summary>Also on a menu: the likely butter of a fish dish stays next to the flatfish.</summary>
    [Fact]
    public void Butter_IsNotMoreOfTheFishButt()
    {
        var menu = Rate(new DishInputDto("Butt vom Grill", "fish", [new("Butt", "Butt", "butt", Main: true)]));
        var guess = Rate(new DishInputDto("Butt vom Grill", null,
        [
            new("Butt", "Butt", "butt", Main: true),
            new("Butter", "Butter", "butter", Main: false, Typed: true),
        ], "de"));

        Assert.Contains("Butter", menu.Likely);
        Assert.Equal(["Butt", "Butter"], guess.Lines.Select(l => l.Text));
        Assert.Contains("Milk", Assert.Single(guess.Flags, f => string.Equals(f.CanonicalName, "butter", StringComparison.OrdinalIgnoreCase)).Contains!);
    }

    /// <summary>The spice and the vegetable differ by one "s" in English.</summary>
    [Theory]
    [InlineData("Pepper", "Pfeffer", true, "peppers", "Paprika")]
    [InlineData("Pepper", "Pfeffer", false, "peppers", "Paprika")]
    [InlineData("Peppers", "Paprika", true, "pepper", "Pfeffer")]
    [InlineData("Peppers", "Paprika", false, "pepper", "Pfeffer")]
    public void TypedFood_ThatOnlyLooksLikeAPluralOfALine_GetsItsOwnLine(string text, string german, bool likely, string typed, string typedGerman)
    {
        var dish = Rate(new DishInputDto("Pasta", null,
        [
            new(text, german, german, Main: false, Likely: likely),
            new(typed, typed, typed, Main: false, Typed: true),
        ], "en"));

        Assert.Equal([(text, german, likely), (typed, typedGerman, false)], dish.Lines.Select(l => (l.Text, l.CanonicalName!, l.Likely)));
        Assert.Contains("Nightshades", Assert.Single(dish.Flags, f => f.CanonicalName == "Paprika").Contains!);
    }

    /// <summary>The word the page already shows means that line, whatever German name the photo gave it.</summary>
    [Fact]
    public void TypedFood_WithTheWordOfALine_ConfirmsThatLine()
    {
        var dish = Rate(new DishInputDto("Pasta", null,
        [
            new("Cream", "Schlagsahne", "schlagsahne", Main: false, Likely: true),
            new("cream", "cream", "cream", Main: false, Typed: true),
        ], "en"));

        Assert.False(Assert.Single(dish.Lines).Likely);
    }

    [Fact]
    public void OneLikelyFood_NamedTwiceByThePhoto_IsAskedAboutOnce()
    {
        var dish = Rate(new DishInputDto("Pasta", null,
        [
            new("Sahne", "Sahne", "sahne", Main: false, Likely: true, Grams: [20m, 60m]),
            new("Rahm", "Rahm", "rahm", Main: false, Likely: true, Grams: [10m, 30m]),
        ], "de"));

        Assert.Equal("Sahne", Assert.Single(dish.Lines).Text);
    }

    [Fact]
    public void OneFood_UnderTwoNames_IsAskedAboutOnce()
    {
        // The table says "Rahm" and "Gemüsebouillon", the photo "Sahne" and "Gemüsebrühe".
        var dish = RateTyped("de");

        Assert.Equal(["Kürbis", "Sahne", "Gemüsebrühe"], dish.Lines.Select(l => l.Text));
    }

    private static DishOutputDto RateTyped(string language, params string[] typed) =>
        Rate(new DishInputDto("Vellutata", "cream-soup",
        [
            new("Kürbis", "Kürbis", "kürbis", Main: true, Grams: [150m, 250m]),
            new("Sahne", "Sahne", "sahne", Main: false, Likely: true, Grams: [20m, 60m]),
            new("Gemüsebrühe", "Gemüsebrühe", "gemüsebrühe", Main: false, Likely: true, Grams: [100m, 200m]),
            .. typed.Select(t => new DishLineInputDto(t, t, t, Main: false, Typed: true)),
        ], language));

    private static DishOutputDto Rate(DishInputDto dish)
    {
        var knowledge = KnowledgeBase.Create(SighiProfileRepository.LoadFromSighiFile(
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "sighi-demo.json"))));
        var hidden = HiddenIngredients.LoadFromJson("""
            {"version": 1, "types": [
              {"type": "cream-soup", "keywords": ["vellutata"], "likely": ["Rahm", "Gemüsebouillon"]},
              {"type": "fish", "keywords": ["fisch"], "likely": ["Butter", "Weißwein"]}]}
            """);
        return new MenuRating(new IngestProcessor(knowledge, knowledge), hidden).Rate(new MenuInputDto(1, [dish])).Dishes[0];
    }
}
