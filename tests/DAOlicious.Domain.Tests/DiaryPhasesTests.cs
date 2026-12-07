namespace DAOlicious.Domain.Tests;

/// <summary>Elimination diet phases in the diary (ADR 0025, stage 4): read from entries only.</summary>
public sealed class DiaryPhasesTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 1, 9, 0, 0, TimeSpan.FromHours(1));

    private static DiaryEntry Phase(DietPhase phase, int day) => new("p" + day, "a", Start.AddDays(day), DiaryKind.Phase, Phase: phase);

    private static DiaryEntry Test(string food, int day, int hour = 0) =>
        new("t" + day + hour, "a", Start.AddDays(day).AddHours(hour), DiaryKind.Meal, Title: food, IsTest: true);

    private static DiaryEntry Complaint(int day, int hour) =>
        new("c" + day + hour, "a", Start.AddDays(day).AddHours(hour), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2);

    private static DateOnly Local(DateTimeOffset at) => DateOnly.FromDateTime(at.DateTime);

    [Fact]
    public void NoPhase_OrEnded_IsNull()
    {
        Assert.Null(DiaryPhases.Current([]));
        Assert.Null(DiaryPhases.Current([Phase(DietPhase.Avoidance, 0), Phase(DietPhase.None, 3)]));
    }

    [Fact]
    public void LatestPhaseWins_AndDaysCountFromOne()
    {
        var current = DiaryPhases.Current([Phase(DietPhase.Testing, 12), Phase(DietPhase.Avoidance, 0)]);

        Assert.Equal(new CurrentPhase(DietPhase.Testing, Start.AddDays(12)), current);
        Assert.Equal(1, current!.Day(Local(Start.AddDays(12)), Local));
        Assert.Equal(3, current.Day(Local(Start.AddDays(14)), Local));
    }

    [Fact]
    public void Tests_GroupByFood_IgnoringCase_AndCountComplaintsInTheWindow()
    {
        List<DiaryEntry> entries =
        [
            Test("Tomate", 0), Complaint(0, 3),
            Test("tomate ", 3), Complaint(3, 10),
            Test("Spinat", 6),
            new("m", "a", Start, DiaryKind.Meal, Title: "Reis"),
        ];

        Assert.Equal([new TestResult("Tomate", 2, 1), new TestResult("Spinat", 1, 0)], DiaryPhases.Tests(entries));
    }
}
