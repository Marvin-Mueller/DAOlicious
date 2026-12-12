using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Where the written version stands on the recipe page (wish 15c stage 2).</summary>
public sealed class WrittenVariantStateTests
{
    private static readonly AdaptedRecipe Adapted =
        new([new AdaptedLine(1, [new AdaptedSegment("200 ml "), new AdaptedSegment("Sahne", "Hafersahne")], "Sahne")], [], []);

    private static readonly StoredVariant Variant =
        new(StoredVariant.OriginalBase, "1=Hafersahne", Verdict.Green, [], [], [], [], null, null, null, null, false, "hash", "2026-12-08T10:00:00Z");

    private const string Home = DAOlicious.Web.Household.HouseholdRegistry.HomeId;

    private static ImportJob Job(ImportJobState state, string swaps = "1=Hafersahne", int minute = 0, string? household = null, string? onBase = null) =>
        new(Guid.NewGuid(), ImportJobKind.Variant, null, state, new DateTimeOffset(2026, 12, 8, 10, minute, 0, TimeSpan.Zero),
            HouseholdId: household, VariantOf: "gratin", Swaps: swaps, VariantBase: onBase);

    [Fact]
    public void OnOurVersion_OnlyVariantsAndRequestsOnOurVersionCount()
    {
        var onOurs = Variant with { Base = "own:home" };
        var onOriginal = WrittenVariantState.For("gratin", Adapted, [Variant], v => v.Verdict, null, [], Home, true, "own:home");
        var writing = WrittenVariantState.For(
            "gratin", Adapted, [Variant], v => v.Verdict, null, [Job(ImportJobState.Running), Job(ImportJobState.Queued, minute: 1, onBase: "own:home")], Home, true, "own:home");
        var review = WrittenVariantState.For("gratin", Adapted, [Variant, onOurs], v => v.Verdict, null, [], Home, true, "own:home");

        Assert.Equal((WrittenVariantStep.CanRequest, "own:home"), (onOriginal.Step, onOriginal.Base));
        Assert.Equal(WrittenVariantStep.Writing, writing.Step);
        Assert.Equal(WrittenVariantStep.CanRequest, State(jobs: [Job(ImportJobState.Running, onBase: "own:home")]).Step);
        Assert.Equal((WrittenVariantStep.Accepted, "own:home|1=Hafersahne"), (review.Step, review.Variant?.Key));
    }

    private static WrittenVariantState State(
        AdaptedRecipe? adapted = null, StoredVariant[]? variants = null, Dictionary<string, bool>? answers = null,
        ImportJob[]? jobs = null, bool canWrite = true) =>
        WrittenVariantState.For("gratin", adapted ?? Adapted, variants ?? [], v => v.Verdict, answers, jobs ?? [], Home, canWrite);

    [Fact]
    public void AnotherHouseholdsRequest_DoesNotShowAsWriting()
    {
        var other = State(jobs: [Job(ImportJobState.Running, household: "h-other"), Job(ImportJobState.Failed, minute: 5, household: "h-other")]);

        Assert.Equal(WrittenVariantStep.CanRequest, other.Step);
        Assert.False(other.LastFailed);
    }

    [Fact]
    public void NoAdaptedView_ShowsNothing()
    {
        Assert.Equal(WrittenVariantStep.None, WrittenVariantState.For("gratin", null, [Variant], v => v.Verdict, null, [], Home, true).Step);
        Assert.Equal(WrittenVariantStep.None, State(adapted: new AdaptedRecipe([], [], [])).Step);
    }

    [Fact]
    public void WithoutVariant_OffersTheRequest_OnlyWhenItCanBeWritten()
    {
        var state = State();

        Assert.Equal(WrittenVariantStep.CanRequest, state.Step);
        Assert.Equal("1=Hafersahne", state.SwapKey);
        Assert.False(state.LastFailed);
        Assert.Equal(WrittenVariantStep.None, State(canWrite: false).Step);
    }

    [Fact]
    public void RunningJob_ForTheseSwaps_IsWriting_AFailedOneOffersItAgain()
    {
        Assert.Equal(WrittenVariantStep.Writing, State(jobs: [Job(ImportJobState.Running)]).Step);
        Assert.Equal(WrittenVariantStep.Writing, State(jobs: [Job(ImportJobState.Queued)], canWrite: false).Step);
        Assert.Equal(WrittenVariantStep.CanRequest, State(jobs: [Job(ImportJobState.Running, "1=Laktosefreie Sahne")]).Step);

        var failed = State(jobs: [Job(ImportJobState.Failed, minute: 5), Job(ImportJobState.Succeeded, minute: 1)]);
        Assert.Equal(WrittenVariantStep.CanRequest, failed.Step);
        Assert.True(failed.LastFailed);
    }

    [Fact]
    public void Variant_ShowsRightAway_UntilTheHouseholdStopsUsingIt()
    {
        Assert.Equal(WrittenVariantStep.Accepted, State(variants: [Variant]).Step);
        Assert.Same(Variant, State(variants: [Variant]).Variant);
        Assert.Equal(WrittenVariantStep.Accepted, State(variants: [Variant], answers: new() { [Variant.Key] = true }).Step);
        Assert.Equal(WrittenVariantStep.Declined, State(variants: [Variant], answers: new() { [Variant.Key] = false }).Step);
    }

    [Fact]
    public void RedVariant_ForTheParty_IsNotOffered_NorWrittenAgain()
    {
        var red = Variant with { Verdict = Verdict.Red };

        Assert.Equal(WrittenVariantStep.None, State(variants: [red]).Step);
    }
}
