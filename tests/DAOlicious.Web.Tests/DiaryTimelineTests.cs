using DAOlicious.Domain;
using DAOlicious.Web.Api;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The diary by day, as the web page and the app show it.</summary>
public sealed class DiaryTimelineTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Fact]
    public void Days_AreNewestFirst_WithToday_AndOfferAnAnswerOnlyWhereOneIsMissing()
    {
        var timeline = Of(
            [
                Entry(1, 12, DiaryKind.Meal),
                Entry(2, 12, DiaryKind.Meal), Entry(2, 9, DiaryKind.NoComplaints), Entry(2, 18, DiaryKind.Meal),
                Entry(3, 12, DiaryKind.DayMark) with { Factors = DayFactors.Stress },
            ]);

        Assert.Equal([Today, Today.AddDays(-1), Today.AddDays(-2), Today.AddDays(-3)], timeline.Days.Select(d => d.Date));
        Assert.Equal([false, true, false, false], timeline.Days.Select(d => d.Unknown));
        // The day's answer stands above its meals and has no time.
        Assert.Equal([null, 18, 12], timeline.Days[2].Rows.Select(r => r.Time?.Hour));
        Assert.Equal(DayFactors.Stress, timeline.Days[3].Marks);
        Assert.Empty(timeline.Days[3].Rows);
    }

    [Fact]
    public void Days_BeforeTheLastThirty_WaitForTheButton()
    {
        DiaryEntry[] entries = [Entry(30, 12, DiaryKind.Meal), Entry(31, 12, DiaryKind.Meal)];

        var recent = Of(entries);
        Assert.True(recent.HasOlder);
        Assert.Equal([Today, Today.AddDays(-30)], recent.Days.Select(d => d.Date));

        var all = Of(entries, all: true);
        Assert.False(all.HasOlder);
        Assert.Equal(3, all.Days.Count);
    }

    [Fact]
    public void AnEmptyDiary_HasNoDays() => Assert.Empty(Of([]).Days);

    [Fact]
    public void AnAnswerToToleratedIt_StandsOnItsDay()
    {
        var row = new DiaryRow(null, null, new TriedEntry("p1", Tolerated: true, Today), "r1", "Suppe");

        var day = Assert.Single(DiaryTimeline.Of([], [(Today, row)], Today, all: false, at => at.DateTime).Days);

        Assert.Equal(row, Assert.Single(day.Rows));
    }

    [Theory]
    [InlineData(DiaryMood.Unknown, new[] { DiaryKind.Meal })]
    [InlineData(DiaryMood.Good, new[] { DiaryKind.NoComplaints, DiaryKind.Meal })]
    [InlineData(DiaryMood.Complaints, new[] { DiaryKind.NoComplaints, DiaryKind.Complaint })]
    public void Mood_IsWhatTodaysEntriesSay(DiaryMood mood, DiaryKind[] today) =>
        Assert.Equal(mood, Of([.. today.Select(kind => Entry(0, 12, kind)), Entry(1, 12, DiaryKind.Complaint)]).Mood);

    [Fact]
    public void Label_NamesWhatADeviceLogged_WhateverItsKind()
    {
        var texts = Texts.For(UiLanguage.German);
        Assert.Equal("Suppe", DiaryText.Label(Add(DiaryKind.Meal), "Suppe", texts));
        Assert.Equal("Käsebrot", DiaryText.Label(Add(DiaryKind.Meal, "Käsebrot"), null, texts));
        Assert.Equal("Übelkeit", DiaryText.Label(Add(DiaryKind.Complaint, complaints: Complaints.Nausea), null, texts));
        Assert.Equal("Ohne Beschwerden", DiaryText.Label(Add(DiaryKind.NoComplaints), null, texts));
    }

    private static AppDiaryAdd Add(DiaryKind kind, string? text = null, Complaints complaints = Complaints.None) =>
        new("id", "p1", DateTimeOffset.UnixEpoch, kind, Text: text, Complaints: complaints);

    private static DiaryTimeline Of(IReadOnlyList<DiaryEntry> entries, bool all = false) =>
        DiaryTimeline.Of(entries, [], Today, all, at => at.DateTime);

    private static DiaryEntry Entry(int daysAgo, int hour, DiaryKind kind) =>
        new($"{daysAgo}-{hour}-{kind}", "p1", new(Today.AddDays(-daysAgo).ToDateTime(new(hour, 0)), TimeSpan.Zero), kind, Title: "Suppe");
}
