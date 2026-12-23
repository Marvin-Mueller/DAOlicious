namespace DAOlicious.Domain.Tests;

/// <summary>Learning from "not tolerated": which flagged ingredients are offered and how they are noted.</summary>
public class ToleranceSuspectsTests
{
    private static FlaggedIngredient Flag(
        string canonical,
        ToleranceClass histamine = ToleranceClass.WellTolerated,
        LactoseLoad lactose = LactoseLoad.None,
        FoodTraits contains = FoodTraits.None) =>
        new(char.ToUpperInvariant(canonical[0]) + canonical[1..], StructuralRole.Supporting, histamine, HistamineMechanisms.None,
            false, lactose, null, contains, CanonicalName: canonical);

    [Fact]
    public void For_OffersFlagsWithALoad_InRecipeOrder_OncePerName()
    {
        IReadOnlyList<FlaggedIngredient> flags =
        [
            Flag("spinat", ToleranceClass.Avoid),
            Flag("weizenmehl", contains: FoodTraits.Gluten),
            Flag("rahm", lactose: LactoseLoad.High),
            Flag("spinat", ToleranceClass.Avoid),
            Flag("parmesan", lactose: LactoseLoad.Low),
        ];

        var suspects = ToleranceSuspects.For(flags, IntoleranceSettings.Default, Verdict.Yellow);

        Assert.Equal(["spinat", "rahm", "parmesan"], suspects.Select(s => s.CanonicalName));
        Assert.Equal("Spinat", suspects[0].DisplayName);
    }

    [Fact]
    public void For_IncludesWhatTheListCallsFine_ForThisPerson()
    {
        // Lactose is off for this person, yet the cream may still be the cause: the list is a guess.
        var settings = IntoleranceSettings.Default with { LactoseActive = false };

        var suspects = ToleranceSuspects.For([Flag("rahm", lactose: LactoseLoad.High)], settings, Verdict.Green);

        Assert.Equal("rahm", Assert.Single(suspects).CanonicalName);
    }

    [Fact]
    public void For_LeavesOutWhatIsAlreadyNoted_AndFlagsWithoutName()
    {
        var settings = IntoleranceSettings.Default with { NotTolerated = ["Spinat"] };
        IReadOnlyList<FlaggedIngredient> flags =
        [
            Flag("spinat", ToleranceClass.Avoid),
            Flag("rahm", lactose: LactoseLoad.High) with { CanonicalName = null },
        ];

        Assert.Empty(ToleranceSuspects.For(flags, settings, Verdict.Yellow));
    }

    [Fact]
    public void For_IsEmpty_WhenRed()
    {
        Assert.Empty(ToleranceSuspects.For([Flag("tomate", ToleranceClass.Avoid)], IntoleranceSettings.Default, Verdict.Red));
    }

    [Fact]
    public void For_IsCapped()
    {
        var flags = Enumerable.Range(0, 10).Select(i => Flag($"zutat{i}", ToleranceClass.Uncertain));

        Assert.Equal(ToleranceSuspects.Max, ToleranceSuspects.For(flags, IntoleranceSettings.Default, Verdict.Yellow).Count);
    }

    [Fact]
    public void Note_AppendsWithoutDuplicates_AndTakesTheWordOffTheToleratedList()
    {
        var settings = IntoleranceSettings.Default with { NotTolerated = ["Knoblauch"], Tolerated = ["spinat", "Tomate"] };

        var noted = ToleranceSuspects.Note(settings, ["spinat", "knoblauch", " ", null]);

        Assert.Equal(["Knoblauch", "spinat"], noted.NotTolerated);
        Assert.Equal(["Tomate"], noted.Tolerated);
        Assert.True(noted.DoesNotTolerate("spinat"));
    }

    [Fact]
    public void Note_WithNothingChosen_KeepsTheSettings()
    {
        var settings = IntoleranceSettings.Default with { Tolerated = ["Tomate"] };

        Assert.Same(settings, ToleranceSuspects.Note(settings, []));
    }

    [Fact]
    public void NoteTolerated_AppendsInAnyAmount_AndTakesTheWordOffTheNotToleratedList()
    {
        var settings = IntoleranceSettings.Default with
        {
            NotTolerated = ["Sumach", "Knoblauch"],
            Tolerated = ["Tomate", "zimt"],
            ToleratedUpTo = new Dictionary<string, int> { ["Tomate"] = 50, ["zimt"] = 2 },
        };

        var noted = ToleranceSuspects.NoteTolerated(settings, ["sumach", "Zimt", " ", null]);

        Assert.Equal(["Knoblauch"], noted.NotTolerated);
        Assert.Equal(["Tomate", "zimt", "sumach"], noted.Tolerated);
        // A stored amount for a tapped word is gone: it is now tolerated in any amount.
        Assert.Equal(new Dictionary<string, int> { ["Tomate"] = 50 }, noted.ToleratedUpTo);
        Assert.True(noted.Tolerates("sumach", 100m));
        Assert.True(noted.Tolerates("zimt", 100m));
    }

    [Fact]
    public void NoteTolerated_WithNothingChosen_KeepsTheSettings()
    {
        var settings = IntoleranceSettings.Default with { NotTolerated = ["Sumach"] };

        Assert.Same(settings, ToleranceSuspects.NoteTolerated(settings, [""]));
    }

    [Fact]
    public void NoteTolerated_TakesAnotherSpellingOffDoesNotTolerate()
    {
        var noted = ToleranceSuspects.NoteTolerated(IntoleranceSettings.Default with { NotTolerated = ["Clementine"] }, ["klementine"]);

        Assert.Null(noted.NotTolerated);
        Assert.True(noted.Tolerates("klementine", 500));
    }

    [Fact]
    public void NoteTolerated_DropsTheAmountOfAnotherSpelling()
    {
        var limited = ToleratedAmounts.Add(IntoleranceSettings.Default, "Clementine", 50);

        Assert.True(ToleranceSuspects.NoteTolerated(limited, ["klementine"]).Tolerates("klementine", 500));
    }

    [Fact]
    public void Note_TakesAnotherSpellingOffTolerates()
    {
        var noted = ToleranceSuspects.Note(IntoleranceSettings.Default with { Tolerated = ["Clementine"] }, ["klementine"]);

        Assert.Null(noted.Tolerated);
        Assert.Equal(["klementine"], noted.NotTolerated);
    }
}
