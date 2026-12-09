using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Which written variant belongs to a party's adapted view (ADR 0034, wish 15c stage 2).</summary>
public sealed class WrittenVariantsTests
{
    private static AdaptedLine Swapped(int index, string original, string substitute) =>
        new(index, [new AdaptedSegment("200 ml "), new AdaptedSegment(original, substitute)], original);

    private static AdaptedRecipe Adapted(params AdaptedLine[] lines) => new(lines, [], []);

    private static StoredVariant Variant(string swapKey, Verdict verdict = Verdict.Green, string onBase = StoredVariant.OriginalBase) =>
        new(onBase, swapKey, verdict, [], [], [], [], null, null, null, null, false, "hash", "2026-12-08T10:00:00Z");

    [Fact]
    public void SwapKey_ListsEachChangedLineWithItsSubstitute_InLineOrder()
    {
        var adapted = Adapted(Swapped(4, "Mehl", "Reismehl"), Swapped(1, "Sahne", "Hafersahne"));

        Assert.Equal("1=Hafersahne|4=Reismehl", WrittenVariants.SwapKeyOf(adapted));
        Assert.Equal("", WrittenVariants.SwapKeyOf(Adapted()));
    }

    [Fact]
    public void Pick_TakesTheSameSwaps_NeverRedForTheParty()
    {
        var adapted = Adapted(Swapped(1, "Sahne", "Hafersahne"));
        var other = Variant("1=Laktosefreie Sahne");
        var red = Variant("1=Hafersahne", Verdict.Red);
        var fits = Variant("1=Hafersahne", Verdict.Yellow);

        Assert.Null(WrittenVariants.Pick([other], adapted, v => v.Verdict));
        Assert.Null(WrittenVariants.Pick([red], adapted, v => v.Verdict));
        Assert.Same(fits, WrittenVariants.Pick([other, red, fits], adapted, v => v.Verdict));
        Assert.Null(WrittenVariants.Pick([fits], Adapted(), v => v.Verdict));
    }

    [Fact]
    public void Pick_TakesOnlyVariantsOnTheBaseTheViewStandsOn()
    {
        var adapted = Adapted(Swapped(1, "Sahne", "Hafersahne"));
        var onOriginal = Variant("1=Hafersahne");
        var onOurs = Variant("1=Hafersahne", onBase: "own:home");
        var onTheirs = Variant("1=Hafersahne", onBase: "own:h2");

        Assert.Same(onOriginal, WrittenVariants.Pick([onOurs, onOriginal], adapted, v => v.Verdict));
        Assert.Same(onOurs, WrittenVariants.Pick([onOriginal, onTheirs, onOurs], adapted, v => v.Verdict, "own:home"));
        Assert.Null(WrittenVariants.Pick([onOriginal], adapted, v => v.Verdict, "own:home"));
    }

    [Fact]
    public void BaseOf_IsOurVersionOnlyWhenThePageShowsIt()
    {
        var own = Variant("", onBase: "own:home");
        RecipeDetail original = new("gratin", "Gratin", "https://x.example/1", Verdict.Green, false, [], [], []);
        var ours = original with { Own = new OwnVersionNote(1, 0) };

        Assert.Equal("own:home", WrittenVariants.BaseOf(ours, [Variant("1=Hafersahne"), own]));
        Assert.Equal(StoredVariant.OriginalBase, WrittenVariants.BaseOf(original, [own]));
        Assert.Equal(StoredVariant.OriginalBase, WrittenVariants.BaseOf(ours, [Variant("1=Hafersahne")]));
    }

    [Fact]
    public void Review_IsNeededOnce_AndOnlyAnAcceptedVariantShows()
    {
        var variant = Variant("1=Hafersahne");

        Assert.True(WrittenVariants.NeedsReview(variant, null));
        Assert.False(WrittenVariants.IsAccepted(variant, null));
        Assert.False(WrittenVariants.NeedsReview(variant, new Dictionary<string, bool> { [variant.Key] = false }));
        Assert.False(WrittenVariants.IsAccepted(variant, new Dictionary<string, bool> { [variant.Key] = false }));
        Assert.True(WrittenVariants.IsAccepted(variant, new Dictionary<string, bool> { [variant.Key] = true }));
        Assert.True(WrittenVariants.NeedsReview(variant, new Dictionary<string, bool> { ["gratin|2=Reismehl"] = true }));
    }
}
