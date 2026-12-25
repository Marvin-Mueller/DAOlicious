using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Pure shopping-list logic: substitution per audience, merging, text export.</summary>
public sealed class ShoppingListTests
{
    private static readonly ShoppingPerson Luca = new("Luca", IntoleranceSettings.Default);
    private static readonly ShoppingPerson LactoseOnly = new("Robin", new IntoleranceSettings(false, true, true));
    private static readonly ShoppingPerson Guest = new("Gast", new IntoleranceSettings(false, false, true));

    private static int _next;
    private static string NewId() => $"e{Interlocked.Increment(ref _next)}";

    private static RecipeDetail Gratin(bool withCanonicalInFlags = true) => new(
        "gratin",
        "Kartoffelgratin",
        "manual",
        Verdict.Yellow,
        HasUnfixableCore: false,
        Ingredients:
        [
            new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
            new("1 Prise Muskat", "muskat", null, null, "Garnish"),
            new("100 g Gouda", "gouda", 100, "g", "Supporting"),
        ],
        Flags:
        [
            Flag("Sahne", "WellTolerated", "High", "Laktosefreie Sahne", withCanonicalInFlags ? "sahne" : null),
            Flag("Gouda", "Avoid", "Low", null, withCanonicalInFlags ? "gouda" : null),
        ],
        Instructions: []);

    private static FlaggedIngredientDto Flag(string name, string histamine, string lactose, string? substitute, string? canonical) =>
        new(name, "supporting", histamine, [], false, lactose,
            substitute is null ? null : new SubstitutionDto(substitute, "Any", "Equivalent", ""),
            CanonicalName: canonical);

    [Fact]
    public void ProblemWithSubstitute_IsSwapped_AndNamesWhoNeedsIt()
    {
        var entries = ShoppingList.FromRecipe(Gratin(), [LactoseOnly, Guest], NewId);

        var cream = Assert.Single(entries, e => e.Replaces == "Sahne");
        Assert.Equal("Laktosefreie Sahne", cream.Name);
        Assert.Equal(200, cream.Amount);
        Assert.Equal("ml", cream.Unit);
        Assert.Equal(["Robin"], cream.ForPeople);
        Assert.All(entries, e => Assert.Equal("gratin", e.RecipeId));
    }

    [Fact]
    public void Portions_ScaleAmounts_AndAreRemembered()
    {
        var recipe = Gratin() with { Servings = 4 };

        var entries = ShoppingList.FromRecipe(recipe, [Guest], NewId, portions: 2);

        Assert.Equal(400, Assert.Single(entries, e => e.Name == "Kartoffeln").Amount);
        Assert.Null(Assert.Single(entries, e => e.Name == "Prise Muskat").Amount);
        Assert.All(entries, e => Assert.Equal(2, e.Portions));
    }

    [Fact]
    public void Portions_HouseholdServingsOverrideTheImport()
    {
        var recipe = Gratin() with { Servings = 4 };

        var entries = ShoppingList.FromRecipe(recipe, [Guest], NewId, portions: 3, servings: 2);

        Assert.Equal(1200, Assert.Single(entries, e => e.Name == "Kartoffeln").Amount);
    }

    [Fact]
    public void Portions_UnknownServings_KeepTheRecipeAmounts()
    {
        var entries = ShoppingList.FromRecipe(Gratin(), [Guest], NewId, portions: 3);

        Assert.Equal(800, Assert.Single(entries, e => e.Name == "Kartoffeln").Amount);
        Assert.All(entries, e => Assert.Null(e.Portions));
    }

    [Fact]
    public void NoProblemForAudience_KeepsOriginal()
    {
        var entries = ShoppingList.FromRecipe(Gratin(), [Guest], NewId);

        Assert.Contains(entries, e => e.Name == "Sahne" && e.Replaces is null && e.ForPeople.Count == 0);
        Assert.DoesNotContain(entries, e => e.NoSubstituteKnown);
    }

    [Fact]
    public void ProblemWithoutSubstitute_StaysAndIsMarked()
    {
        var entries = ShoppingList.FromRecipe(Gratin(), [Luca], NewId);

        var cheese = Assert.Single(entries, e => e.Name == "Gouda");
        Assert.True(cheese.NoSubstituteKnown);
        Assert.Equal(["Luca"], cheese.ForPeople);
    }

    [Fact]
    public void UnflaggedLines_UseRecipeWordingWithoutQuantity()
    {
        var entries = ShoppingList.FromRecipe(Gratin(), [Guest], NewId);

        Assert.Contains(entries, e => e.Name == "Kartoffeln" && e.Amount == 800 && e.Unit == "g");
        Assert.Contains(entries, e => e.Name == "Prise Muskat" && e.Amount is null);
    }

    [Theory]
    [InlineData("1 Prise Muskat", 1.0, "Prise", "Muskat")]
    [InlineData("1 Zucchini", 1.0, null, "Zucchini")]
    [InlineData("1 1/2 EL Öl", 1.5, "EL", "Öl")]
    [InlineData("Salz", null, null, "Salz")]
    [InlineData("200 g", 200.0, "g", "Mehl")]
    // The ingest normalises "1 kg" to 1000 g and "2 Esslöffel" to "el": the written unit word still goes.
    [InlineData("1 kg Kartoffeln", 1000.0, "g", "Kartoffeln")]
    [InlineData("2 Esslöffel Öl", 2.0, "el", "Öl")]
    [InlineData("1 Liter Milch", 1000.0, "ml", "Milch")]
    [InlineData("2 Zehen Knoblauch", 2.0, "zehe", "Knoblauch")]
    [InlineData("3 Eier", 3.0, null, "Eier")]
    [InlineData("2 Schnitze Limette", 2.0, "schnitz", "Limette")]
    [InlineData("1 ⅕ kg Kalbsbrust", 1.2, "kg", "Kalbsbrust")]
    [InlineData("je 1 gelbe und rote Peperoni", 2.0, null, "Gelbe und rote Peperoni")]
    [InlineData("ca. je 1 EL Petersilie und Dill", 2.0, "el", "Petersilie und Dill")]
    [InlineData("etwa 200 g Mehl", 200.0, "g", "Mehl")]
    [InlineData("ca. 200 g Mehl", 200.0, "g", "Mehl")]
    [InlineData("Maximal 2 Eier", 2.0, null, "Eier")]
    // Without a stored amount the words are all the list shows, and a food in front stays.
    [InlineData("etwa 200 g Mehl", null, null, "Etwa 200 g Mehl")]
    [InlineData("Mehl 200 g", 200.0, "g", "Mehl 200 g")]
    // Swiss unit words the ingest maps to another unit ("Tranchen" is stored as "scheibe").
    [InlineData("3 Tranchen Speck", 3.0, "scheibe", "Speck")]
    [InlineData("1 Päckli Hefe", 1.0, "packung", "Hefe")]
    [InlineData("1 Kistchen Erdbeeren", 1.0, "kistchen", "Erdbeeren")]
    [InlineData("1 Schälchen Himbeeren", 1.0, "schale", "Himbeeren")]
    // "Schale" without a stored unit is peel and stays part of the name.
    [InlineData("1 Schale einer Zitrone", 1.0, null, "Schale einer Zitrone")]
    [InlineData("1 Pack Blätterteig", 1.0, "packung", "Blätterteig")]
    // "Pack" without a stored unit is the cabbage and stays part of the name.
    [InlineData("1 Pack Choi", 1.0, null, "Pack Choi")]
    public void UnflaggedLine_Name(string raw, double? amount, string? unit, string expected)
    {
        var recipe = Gratin() with { Ingredients = [new(raw, "mehl", amount, unit, "Supporting")], Flags = [] };

        Assert.Equal(expected, Assert.Single(ShoppingList.FromRecipe(recipe, [Guest], NewId)).Name);
    }

    /// <summary>Old rows (flags_version 2) carry SIGHI names and no canonical_name.</summary>
    private static RecipeDetail LegacyGratin() => Gratin() with
    {
        Ingredients =
        [
            new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
            new("2 Eier", "ei", 2, null, "Supporting"),
            new("100 g Gouda", "gouda", 100, "g", "Supporting"),
        ],
        Flags =
        [
            Flag("Sahne (Rahm)", "WellTolerated", "High", "Laktosefreie Sahne", null),
            Flag("Eier (Huhn)", "Avoid", "None", null, null),
            Flag("Gouda", "Avoid", "Low", null, null),
        ],
        HasLegacyFlags = true,
    };

    [Fact]
    public void LegacyFlags_WithSighiName_MatchByNameWithoutSuffix()
    {
        var entries = ShoppingList.FromRecipe(LegacyGratin(), [LactoseOnly], NewId);

        var cream = Assert.Single(entries, e => e.Replaces == "Sahne (Rahm)");
        Assert.Equal("Laktosefreie Sahne", cream.Name);
        Assert.Equal(200, cream.Amount);
        Assert.DoesNotContain(entries, e => e.Name == "Sahne");
        Assert.All(entries, e => Assert.True(e.FromOldRating));
    }

    [Fact]
    public void LegacyFlags_WithoutMatchingLine_AreNeverDropped()
    {
        // "Eier (Huhn)" does not match the line "ei": the problem must still reach the list.
        var entries = ShoppingList.FromRecipe(LegacyGratin(), [Luca], NewId);

        var eggs = Assert.Single(entries, e => e.Name == "Eier (Huhn)");
        Assert.True(eggs.NoSubstituteKnown);
        Assert.Equal(["Luca"], eggs.ForPeople);
        Assert.Equal("gratin", eggs.RecipeId);
    }

    [Fact]
    public void UnmatchedFlag_NotAProblemForAudience_IsLeftOut()
    {
        var entries = ShoppingList.FromRecipe(LegacyGratin(), [Guest], NewId);

        Assert.DoesNotContain(entries, e => e.Name == "Eier (Huhn)");
        Assert.Equal(3, entries.Count);
    }

    [Fact]
    public void CurrentFlags_AreNotMarkedOld()
    {
        Assert.All(ShoppingList.FromRecipe(Gratin(), [Luca], NewId), e => Assert.False(e.FromOldRating));
    }

    [Fact]
    public void FlaggedLine_WithoutProblem_KeepsRecipeWording()
    {
        var recipe = Gratin() with
        {
            Ingredients = [new("2 Eier", "ei", 2, null, "Supporting")],
            Flags = [Flag("Eier (Huhn)", "Avoid", "None", null, "ei")],
        };

        var entry = Assert.Single(ShoppingList.FromRecipe(recipe, [LactoseOnly], NewId));
        Assert.Equal("Eier", entry.Name);
        Assert.Null(entry.Replaces);
    }

    [Fact]
    public void Merge_SumsSameNameAndUnit_AndKeepsRecipes()
    {
        ShoppingEntry[] entries =
        [
            new("1", "Kartoffel", 800, "g", null, [], false, "a", "Gratin", false, AddedBy: "Alex"),
            new("2", "kartoffel ", 200, "g", null, [], false, "b", "Rösti", false, AddedBy: "Sam"),
            new("3", "Kartoffel", 2, "Stück", null, [], false, "b", "Rösti", false),
        ];

        var line = Assert.Single(ShoppingList.Merge(entries));

        Assert.Equal("1000 g + 2 Stück", line.Quantity);
        Assert.Equal(["Gratin", "Rösti"], line.Recipes);
        Assert.Equal(["Alex", "Sam"], line.AddedBy);
        Assert.False(line.Done);
    }

    [Fact]
    public void Merge_DoneOnlyWhenAllDone_OpenFirst()
    {
        ShoppingEntry[] entries =
        [
            new("1", "Apfel", 1, null, null, [], false, null, null, true),
            new("2", "Zucchini", 0.5, "kg", null, [], false, null, null, false),
            new("3", "Brot", null, null, null, [], false, null, null, true),
            new("4", "Brot", null, null, null, [], false, null, null, false),
        ];

        var lines = ShoppingList.Merge(entries);

        Assert.Equal(["Brot", "Zucchini", "Apfel"], lines.Select(l => l.Name));
        Assert.Equal("0.5 kg", lines[1].Quantity);
        Assert.Equal("", lines[0].Quantity);
    }
}
