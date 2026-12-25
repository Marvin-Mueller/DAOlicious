namespace DAOlicious.Data.Tests;

/// <summary>Taking one earlier step out of a pantry row that changed again since.</summary>
public sealed class PantryHistoryTests
{
    private static readonly DateOnly Day = new(2026, 12, 7);

    private static PantryItem Rice(double grams, DateOnly? opened = null) =>
        Pantry.PutAwayProduct([], "Reis", $"{grams} g", "pantry", Day)[0] with { Opened = opened };

    [Fact]
    public void AnAddedAmount_IsTakenOffWhatIsThereNow()
    {
        Assert.True(Pantry.TryShift(Rice(700), Rice(500), null, out var row));

        Assert.Equal([new PantryAmount(200, "g")], row?.Amounts);
    }

    [Fact]
    public void AUsedAmount_ComesBack_AndTheOpenedDateWithIt()
    {
        Assert.True(Pantry.TryShift(Rice(100, Day), Rice(300, Day), Rice(500), out var row));

        Assert.Equal([new PantryAmount(300, "g")], row?.Amounts);
        Assert.Null(row?.Opened);
    }

    [Fact]
    public void NothingLeft_RemovesTheRow()
    {
        Assert.True(Pantry.TryShift(Rice(500), Rice(500), null, out var row));

        Assert.Null(row);
    }

    [Fact]
    public void TheEarlierAdditionWentFirst_TheLaterOneStillGoes()
    {
        Assert.True(Pantry.TryShift(Rice(100), Rice(200), Rice(100), out var row));

        Assert.Null(row);
    }

    [Fact]
    public void UsedUpByALaterStep_OnlyThisStepsAmountComesBack()
    {
        Assert.True(Pantry.TryShift(null, Rice(300), Rice(500), out var row));

        Assert.Equal([new PantryAmount(200, "g")], row?.Amounts);
        Assert.False(Pantry.TryShift(null, Rice(300) with { Amounts = [] }, Rice(500), out _));
        Assert.False(Pantry.TryShift(null, Rice(500), Rice(300), out _));
    }

    [Fact]
    public void LessThanHasToGo_AnUnknownAmount_OrAGoneRow_StaysAsItIs()
    {
        Assert.False(Pantry.TryShift(Rice(200), Rice(500), null, out _));
        Assert.False(Pantry.TryShift(Rice(200), Rice(500) with { Amounts = [] }, null, out _));
        Assert.False(Pantry.TryShift(null, Rice(500), null, out _));
    }
}
