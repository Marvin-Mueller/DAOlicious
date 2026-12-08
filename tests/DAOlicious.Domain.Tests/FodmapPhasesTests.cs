namespace DAOlicious.Domain.Tests;

/// <summary>Low FODMAP phases (wish 8b): results per group live in the person's settings.</summary>
public sealed class FodmapPhasesTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 1, 9, 0, 0, TimeSpan.FromHours(1));

    private static readonly IntoleranceSettings Plain = IntoleranceSettings.Default with { LactoseActive = false, Avoid = FoodTraits.Egg };

    private static DiaryEntry Phase(DietPhase phase, int day, EliminationDiet diet = EliminationDiet.LowFodmap) =>
        new("p" + day, "a", Start.AddDays(day), DiaryKind.Phase, Phase: phase, Diet: diet);

    private static DiaryEntry Test(FodmapGroup group, int day, int hour = 0) =>
        new("t" + day + hour, "a", Start.AddDays(day).AddHours(hour), DiaryKind.Meal, Title: "Test", IsTest: true, TestGroup: group);

    private static DiaryEntry Complaint(int day, int hour) =>
        new("c" + day + hour, "a", Start.AddDays(day).AddHours(hour), DiaryKind.Complaint, Complaints: Complaints.Bloating, Strength: 2);

    [Fact]
    public void AvoidAll_TicksTheSixGroups_AndKeepsTheRest()
    {
        var settings = FodmapPhases.AvoidAll(Plain);

        Assert.True(Fodmap.IsLowFodmap(settings));
        Assert.True(settings.Avoid.HasFlag(FoodTraits.Egg));
        Assert.All(FodmapPhases.Groups, g => Assert.True(FodmapPhases.Avoids(settings, g)));
    }

    [Theory]
    [InlineData(FodmapGroup.Fructose)]
    [InlineData(FodmapGroup.Lactose)]
    [InlineData(FodmapGroup.Sorbitol)]
    [InlineData(FodmapGroup.Mannitol)]
    [InlineData(FodmapGroup.Gos)]
    [InlineData(FodmapGroup.Fructans)]
    public void Result_ToleratedStopsAvoidingOnlyThatGroup_AndAvoidAgainBringsItBack(FodmapGroup group)
    {
        var all = FodmapPhases.AvoidAll(Plain);

        var tolerated = FodmapPhases.WithResult(all, group, tolerated: true);
        Assert.False(FodmapPhases.Avoids(tolerated, group));
        Assert.All(FodmapPhases.Groups.Where(g => g != group), g => Assert.True(FodmapPhases.Avoids(tolerated, g)));
        Assert.True(tolerated.Avoid.HasFlag(FoodTraits.Egg));

        Assert.Equal(all, FodmapPhases.WithResult(tolerated, group, tolerated: false));
    }

    [Fact]
    public void Result_NoGroup_ChangesNothing() =>
        Assert.Equal(Plain, FodmapPhases.WithResult(Plain, FodmapGroup.None, tolerated: true));

    [Fact]
    public void Results_CountTestsSinceTheLatestStart_PerGroup_WithComplaints()
    {
        List<DiaryEntry> entries =
        [
            Test(FodmapGroup.Lactose, -30),
            Phase(DietPhase.Avoidance, 0),
            Phase(DietPhase.Testing, 21),
            Test(FodmapGroup.Lactose, 22), Complaint(22, 3),
            Test(FodmapGroup.Lactose, 23),
            Test(FodmapGroup.Fructose, 28),
            new("free", "a", Start.AddDays(29), DiaryKind.Meal, Title: "Tomate", IsTest: true),
        ];
        var settings = FodmapPhases.WithResult(FodmapPhases.AvoidAll(Plain), FodmapGroup.Fructose, tolerated: true);

        var results = FodmapPhases.Results(entries, settings);

        Assert.Equal(FodmapPhases.Groups, results.Select(r => r.Group));
        Assert.Equal(new FodmapGroupResult(FodmapGroup.Lactose, 2, 1, Avoided: true), results.Single(r => r.Group == FodmapGroup.Lactose));
        Assert.Equal(new FodmapGroupResult(FodmapGroup.Fructose, 1, 0, Avoided: false), results.Single(r => r.Group == FodmapGroup.Fructose));
        Assert.Equal(new FodmapGroupResult(FodmapGroup.Gos, 0, 0, Avoided: true), results.Single(r => r.Group == FodmapGroup.Gos));
    }

    [Fact]
    public void Results_CountATestTypedInTheSameMinuteAsTheStart()
    {
        var start = Phase(DietPhase.Avoidance, 0) with { At = Start.AddSeconds(40) };

        var results = FodmapPhases.Results([start, Test(FodmapGroup.Gos, 0)], Plain);

        Assert.Equal(1, results.Single(r => r.Group == FodmapGroup.Gos).Tests);
    }

    [Fact]
    public void Current_CarriesTheDiet()
    {
        Assert.Equal(EliminationDiet.LowFodmap, DiaryPhases.Current([Phase(DietPhase.Testing, 3)])!.Diet);
        Assert.Equal(EliminationDiet.Histamine, DiaryPhases.Current([Phase(DietPhase.Testing, 3, EliminationDiet.Histamine)])!.Diet);
    }
}
