using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

// -----------------------------------------------------------------------
// Fakes
// -----------------------------------------------------------------------

/// <summary>Fake lookup that returns exactly what was configured via the constructor.</summary>
file sealed class FakeProfileLookup(
    Dictionary<string, IntoleranceProfile> profiles) : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) =>
        profiles.TryGetValue(canonicalName, out var p) ? p : null;

    public string DisplayName(string canonicalName) =>
        char.ToUpperInvariant(canonicalName[0]) + canonicalName[1..];
}

file sealed class FakeSubstitutionLookup(
    Dictionary<string, Substitution>? subs = null) : ISubstitutionLookup
{
    private readonly Dictionary<string, Substitution> _subs =
        new(subs ?? [], StringComparer.OrdinalIgnoreCase);

    public Substitution? Find(string canonicalName, CookingContext context) =>
        _subs.TryGetValue(canonicalName, out var s) ? s : null;
}

/// <summary>Records the context the processor passed for each ingredient.</summary>
file sealed class RecordingSubstitutionLookup : ISubstitutionLookup
{
    public Dictionary<string, CookingContext> Seen { get; } = [];

    public Substitution? Find(string canonicalName, CookingContext context)
    {
        Seen[canonicalName] = context;
        return null;
    }
}

// -----------------------------------------------------------------------
// Profile factory helpers
// -----------------------------------------------------------------------

file static class Profiles
{
    public static IntoleranceProfile Avoid(
        HistamineMechanisms mechanisms = HistamineMechanisms.HighHistamineContent | HistamineMechanisms.HistamineLiberator,
        bool freshnessDependent = false) =>
        new(new HistamineProfile(ToleranceClass.Avoid, mechanisms, freshnessDependent),
            new LactoseProfile(LactoseLoad.None));

    public static IntoleranceProfile Green() =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(LactoseLoad.None));

    public static IntoleranceProfile HighLactose() =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(LactoseLoad.High));
}

// ============================================================
// Tests
// ============================================================

public sealed class IngestProcessorTests
{
    // -----------------------------------------------------------------------
    // Test 1: Shakshuka — tomato defining, Avoid, no substitution => Red
    // -----------------------------------------------------------------------

    [Fact]
    public void Shakshuka_TomatoDefining_NoSubstitution_IsRed()
    {
        var profiles = new FakeProfileLookup(new()
        {
            ["tomate"] = Profiles.Avoid(
                HistamineMechanisms.HighHistamineContent | HistamineMechanisms.HistamineLiberator),
        });
        var subs = new FakeSubstitutionLookup(); // no substitution for tomato

        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "chefkoch-12345",
            Title: "Shakshuka",
            SourceUrl: "https://www.chefkoch.de/shakshuka",
            Ingredients:
            [
                new IngredientInputDto("4 Tomaten", "tomate", 4.0, "Stück", "defining"),
                new IngredientInputDto("2 Eier", "ei", 2.0, "Stück", "supporting"),
            ]);

        var result = processor.Process(input);

        Assert.Equal(2, result.Verdict);          // Red = 2
        Assert.Equal("Red", result.VerdictName);
        Assert.True(result.HasUnfixableCore);
        Assert.Contains(result.Flags, f => f.DisplayName.Equals("Tomate", StringComparison.OrdinalIgnoreCase));
        // The flag names its recipe line, so the shopping list can swap exactly that line.
        Assert.Contains(result.Flags, f => f.CanonicalName == "tomate");
    }

    // -----------------------------------------------------------------------
    // Test 2: Yellow — replaceable ingredient (cream, Lactose High, substitution available)
    // -----------------------------------------------------------------------

    [Fact]
    public void CreamSupporting_WithSubstitution_IsYellow()
    {
        var profiles = new FakeProfileLookup(new()
        {
            ["sahne"] = Profiles.HighLactose(),
        });
        var subs = new FakeSubstitutionLookup(new()
        {
            ["sahne"] = new Substitution("sahne", "Laktosefreie Sahne", CookingContext.Any, SubstitutionQuality.Equivalent, "1:1 austauschbar"),
        });

        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "chefkoch-99",
            Title: "Pasta",
            SourceUrl: "https://www.chefkoch.de/pasta",
            Ingredients:
            [
                new IngredientInputDto("200 ml Sahne", "sahne", 200.0, "ml", "supporting"),
            ]);

        var result = processor.Process(input);

        Assert.Equal(1, result.Verdict);           // Yellow = 1
        Assert.Equal("Yellow", result.VerdictName);
        Assert.False(result.HasUnfixableCore);
        var flag = Assert.Single(result.Flags);
        Assert.NotNull(flag.SuggestedSubstitution);
        Assert.Equal("Laktosefreie Sahne", flag.SuggestedSubstitution.ToDisplay);
    }

    // -----------------------------------------------------------------------
    // Test 3: Green — no problematic ingredients
    // -----------------------------------------------------------------------

    [Fact]
    public void AllGreenIngredients_IsGreen()
    {
        var profiles = new FakeProfileLookup(new()
        {
            ["kartoffel"] = Profiles.Green(),
            ["olivenoel"] = Profiles.Green(),
        });
        var subs = new FakeSubstitutionLookup();

        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "chefkoch-1",
            Title: "Kartoffelsuppe",
            SourceUrl: "https://www.chefkoch.de/kartoffelsuppe",
            Ingredients:
            [
                new IngredientInputDto("500 g Kartoffeln", "kartoffel", 500.0, "g", "defining"),
                new IngredientInputDto("2 EL Olivenoel", "olivenoel", 2.0, "el", "supporting"),
            ]);

        var result = processor.Process(input);

        Assert.Equal(0, result.Verdict);           // Green = 0
        Assert.Equal("Green", result.VerdictName);
        Assert.False(result.HasUnfixableCore);
        Assert.Empty(result.Flags);
    }

    // -----------------------------------------------------------------------
    // Test 4: Role mapping — all three roles mapped correctly
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("defining", "defining")]
    [InlineData("supporting", "supporting")]
    [InlineData("garnish", "garnish")]
    public void RoleMapping_StringToEnum_IsCorrect(string roleString, string expectedRoleString)
    {
        // Flag.Role in output is the lowercase string per JSON contract
        var profiles = new FakeProfileLookup(new()
        {
            ["zutat"] = Profiles.Avoid(),
        });
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "test-role",
            Title: "Test",
            SourceUrl: "https://example.com",
            Ingredients:
            [
                new IngredientInputDto("Zutat", "zutat", null, null, roleString),
            ]);

        var result = processor.Process(input);

        var flag = Assert.Single(result.Flags);
        Assert.Equal(expectedRoleString, flag.Role);
    }

    // -----------------------------------------------------------------------
    // Test 5: Verdict integer and enum serialisation
    // -----------------------------------------------------------------------

    [Fact]
    public void VerdictInt_MatchesEnumOrdinal()
    {
        // Green=0, Yellow=1, Red=2 — explicit per JSON contract
        var profiles = new FakeProfileLookup(new()
        {
            ["tomate"] = Profiles.Avoid(),
        });
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        var redInput = new RecipeInputDto("id-red", "Red", "http://x",
            [new IngredientInputDto("Tomate", "tomate", null, null, "defining")]);
        var greenInput = new RecipeInputDto("id-green", "Green", "http://x", []);

        var red = processor.Process(redInput);
        var green = processor.Process(greenInput);

        Assert.Equal(2, red.Verdict);
        Assert.Equal(0, green.Verdict);
    }

    // -----------------------------------------------------------------------
    // Test 6: Output DTO preserves all input fields (pass-through)
    // -----------------------------------------------------------------------

    [Fact]
    public void OutputDto_PreservesInputFields()
    {
        var profiles = new FakeProfileLookup([]);
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "chefkoch-abc",
            Title: "Testrezept",
            SourceUrl: "https://www.chefkoch.de/test",
            Ingredients:
            [
                new IngredientInputDto("100 g Mehl", "mehl", 100.0, "g", "supporting"),
            ]);

        var result = processor.Process(input);

        Assert.Equal("chefkoch-abc", result.Id);
        Assert.Equal("Testrezept", result.Title);
        Assert.Equal("https://www.chefkoch.de/test", result.SourceUrl);
        _ = Assert.Single(result.Ingredients);
        Assert.Equal("mehl", result.Ingredients[0].CanonicalName);
        Assert.Equal(100.0, result.Ingredients[0].Amount);
        Assert.Equal("g", result.Ingredients[0].Unit);
        Assert.Equal("supporting", result.Ingredients[0].Role);
    }

    // -----------------------------------------------------------------------
    // Test 7a: Instructions pass-through — input Instructions => output Instructions unchanged
    // -----------------------------------------------------------------------

    [Fact]
    public void Instructions_PassedThrough_Unchanged()
    {
        var profiles = new FakeProfileLookup([]);
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        IReadOnlyList<string> steps = ["Wasser aufkochen.", "Nudeln kochen.", "Abgießen."];

        var input = new RecipeInputDto(
            Id: "chefkoch-pass",
            Title: "Nudeltest",
            SourceUrl: "https://www.chefkoch.de/test",
            Ingredients: [],
            Instructions: steps);

        var result = processor.Process(input);

        Assert.Equal(3, result.Instructions.Count);
        Assert.Equal("Wasser aufkochen.", result.Instructions[0]);
        Assert.Equal("Abgießen.", result.Instructions[2]);
    }

    [Fact]
    public void Instructions_NullInput_YieldsEmptyList()
    {
        var profiles = new FakeProfileLookup([]);
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "chefkoch-noinstr",
            Title: "Kein Schritte",
            SourceUrl: "https://www.chefkoch.de/test2",
            Ingredients: []); // Instructions defaults to null

        var result = processor.Process(input);

        Assert.NotNull(result.Instructions);
        Assert.Empty(result.Instructions);
    }

    // -----------------------------------------------------------------------
    // Test 7b: Preparation times pass-through — metadata, untouched by the scorer
    // -----------------------------------------------------------------------

    [Fact]
    public void PreparationTimes_PassedThrough_Unchanged()
    {
        var profiles = new FakeProfileLookup([]);
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "chefkoch-times",
            Title: "Marmelade",
            SourceUrl: "https://www.chefkoch.de/test",
            Ingredients: [],
            Instructions: null,
            PrepTimeMinutes: 20,
            CookTimeMinutes: 15,
            RestTimeMinutes: 480,
            TotalTimeMinutes: 515);

        var result = processor.Process(input);

        Assert.Equal(20, result.PrepTimeMinutes);
        Assert.Equal(15, result.CookTimeMinutes);
        Assert.Equal(480, result.RestTimeMinutes);
        Assert.Equal(515, result.TotalTimeMinutes);
    }

    [Fact]
    public void PreparationTimes_DefaultNull_StayNull()
    {
        var profiles = new FakeProfileLookup([]);
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto(
            Id: "chefkoch-notimes",
            Title: "Ohne Zeiten",
            SourceUrl: "https://www.chefkoch.de/test",
            Ingredients: []);

        var result = processor.Process(input);

        Assert.Null(result.PrepTimeMinutes);
        Assert.Null(result.CookTimeMinutes);
        Assert.Null(result.RestTimeMinutes);
        Assert.Null(result.TotalTimeMinutes);
    }

    // -----------------------------------------------------------------------
    // Test 7: Flag serialisation — HistamineClass as string name in output
    // -----------------------------------------------------------------------

    [Fact]
    public void FlagOutput_HistamineClassIsStringName()
    {
        var profiles = new FakeProfileLookup(new()
        {
            ["tomate"] = Profiles.Avoid(HistamineMechanisms.HighHistamineContent | HistamineMechanisms.HistamineLiberator),
        });
        var subs = new FakeSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        var input = new RecipeInputDto("id", "Title", "http://x",
            [new IngredientInputDto("Tomate", "tomate", null, null, "defining")]);

        var result = processor.Process(input);

        var flag = Assert.Single(result.Flags);
        Assert.Equal("Avoid", flag.HistamineClass);
        Assert.Contains("HighHistamineContent", flag.Mechanisms);
        Assert.Contains("HistamineLiberator", flag.Mechanisms);
    }

    // -----------------------------------------------------------------------
    // Cooking context: optional "context" field, mapped to CookingContext
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(null, CookingContext.Any)]
    [InlineData("", CookingContext.Any)]
    [InlineData("any", CookingContext.Any)]
    [InlineData("searing", CookingContext.Searing)]
    [InlineData("baking", CookingContext.Baking)]
    [InlineData("raw_topping", CookingContext.RawTopping)]
    [InlineData("Sauce", CookingContext.Sauce)]
    public void ContextMapping_StringToEnum_IsPassedToSubstitutionLookup(string? context, CookingContext expected)
    {
        var profiles = new FakeProfileLookup(new() { ["sahne"] = Profiles.HighLactose() });
        var subs = new RecordingSubstitutionLookup();
        var processor = new IngestProcessor(profiles, subs);

        _ = processor.Process(new RecipeInputDto(
            Id: "x", Title: "x", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto("Sahne", "sahne", null, null, "supporting", context)]));

        Assert.Equal(expected, subs.Seen["sahne"]);
    }

    [Theory]
    [InlineData("frying")]
    [InlineData("3")]
    [InlineData("searing,baking")]
    public void ContextMapping_UnknownValue_Throws(string context)
    {
        var processor = new IngestProcessor(new FakeProfileLookup([]), new FakeSubstitutionLookup());

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => processor.Process(new RecipeInputDto(
            Id: "x", Title: "x", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto("Zutat", "zutat", null, null, "supporting", context)])));
    }

    /// <summary>
    /// End-to-end with the real substitution knowledge base: crème fraîche in a sauce
    /// gets the coconut-milk suggestion (solves lactose AND histamine), without context
    /// the generic lactose-free product (solves lactose only).
    /// </summary>
    [Theory]
    [InlineData("sauce", "Kokosmilch (vollfett)", "Sauce")]
    [InlineData(null, "Laktosefreie Crème fraîche", "Any")]
    public void CremeFraiche_SubstitutionDependsOnContext(string? context, string expectedDisplay, string expectedContext)
    {
        var profiles = new FakeProfileLookup(new() { ["crème fraîche"] = Profiles.HighLactose() });
        var processor = new IngestProcessor(profiles, new DAOlicious.Knowledge.SubstitutionRepository());

        var result = processor.Process(new RecipeInputDto(
            Id: "x", Title: "Pasta", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto("150 g Crème fraîche", "crème fraîche", 150, "g", "supporting", context)]));

        var sub = Assert.Single(result.Flags).SuggestedSubstitution;
        Assert.NotNull(sub);
        Assert.Equal(expectedDisplay, sub.ToDisplay);
        Assert.Equal(expectedContext, sub.Context);
        Assert.Equal(context, Assert.Single(result.Ingredients).Context);
    }

    // -----------------------------------------------------------------------
    // Knowledge-base names in other languages travel with the flag
    // -----------------------------------------------------------------------

    [Fact]
    public void Flags_CarryNameTranslations_WhenKnown()
    {
        var profiles = new FakeProfileLookup(new() { ["sahne"] = Profiles.HighLactose() });
        var subs = new FakeSubstitutionLookup(new()
        {
            ["sahne"] = new Substitution("sahne", "Laktosefreie Sahne", CookingContext.Any, SubstitutionQuality.Equivalent, "1:1"),
        });
        var names = new NameTranslations("""
            { "Sahne": { "en": "Cream", "de-CH": "Rahm" }, "Laktosefreie Sahne": { "en": "Lactose-free cream" } }
            """);
        var processor = new IngestProcessor(profiles, subs, names.For);

        var result = processor.Process(new RecipeInputDto(
            Id: "x", Title: "Pasta", SourceUrl: "manual",
            Ingredients: [new IngredientInputDto("200 ml Sahne", "sahne", 200.0, "ml", "supporting")]));

        var flag = Assert.Single(result.Flags);
        Assert.Equal("Cream", flag.DisplayNames!["en"]);
        Assert.Equal("Rahm", flag.DisplayNames["de-CH"]);
        Assert.Equal("Lactose-free cream", flag.SuggestedSubstitution!.ToDisplayNames!["en"]);
        Assert.Null(flag.SuggestedSubstitution.NoteNames);
        Assert.Equal("Lactose-free cream", Assert.Single(flag.Alternatives!).ToDisplayNames!["en"]);
        Assert.Equal("Sahne", flag.DisplayName);
    }
}
