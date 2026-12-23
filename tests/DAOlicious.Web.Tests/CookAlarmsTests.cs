using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which cooking timers the native app hands to the system (docs/plans/native-app.md, 18c-4e).</summary>
public sealed class CookAlarmsTests
{
    private const long Now = 1_000_000;
    private static readonly CookAlarm Pasta = new("1", "Pasta", Now + 60_000, "/recipe/1/cook#schritt-2");
    private static readonly CookAlarm Sauce = new("2", "Sauce", Now + 120_000, "/recipe/1/cook#schritt-3");

    [Fact]
    public void ANewTimer_IsSet_AndTheOthersStay()
    {
        var changes = CookAlarms.Plan([Pasta], [Pasta, Sauce], Now);

        Assert.Empty(changes.Cancel);
        Assert.Equal([Sauce], changes.Set);
        Assert.Equal([Pasta, Sauce], changes.Known);
    }

    [Fact]
    public void ACancelledTimer_NoLongerRings()
    {
        var changes = CookAlarms.Plan([Pasta, Sauce], [Sauce], Now);

        Assert.Equal([Pasta], changes.Cancel);
        Assert.Empty(changes.Set);
        Assert.Equal([Sauce], changes.Known);
    }

    [Fact]
    public void AnotherMinute_ReplacesTheAlarm()
    {
        var longer = Pasta with { End = Pasta.End + 60_000 };

        var changes = CookAlarms.Plan([Pasta], [longer], Now);

        Assert.Equal([Pasta], changes.Cancel);
        Assert.Equal([longer], changes.Set);
        Assert.Equal([longer], changes.Known);
    }

    [Fact]
    public void ATimerThatRang_KeepsItsNotificationUntilItIsDismissed()
    {
        var after = Pasta.End + 1;

        var stillOpen = CookAlarms.Plan([Pasta], [Pasta], after);
        var dismissed = CookAlarms.Plan(stillOpen.Known, [], after);

        Assert.Empty(stillOpen.Cancel);
        Assert.Empty(stillOpen.Set);
        Assert.Equal([Pasta], dismissed.Cancel);
    }

    [Fact]
    public void ATimerAlreadyOver_IsNotSet()
    {
        var changes = CookAlarms.Plan([], [Pasta], Pasta.End);

        Assert.Empty(changes.Set);
        Assert.Empty(changes.Known);
    }

    [Fact]
    public void WhatRingsForATimer_StaysKnown_WhileThePageRepeatsItsList()
    {
        var handedOver = Pasta with { By = CookAlarmBy.SystemAlarm };

        var changes = CookAlarms.Plan([handedOver], [Pasta, Sauce], Now);

        Assert.Empty(changes.Cancel);
        Assert.Equal([Sauce], changes.Set);
        Assert.Equal([handedOver, Sauce], changes.Known);
        Assert.Equal([handedOver], CookAlarms.Plan([handedOver], [], Now).Cancel);
    }

    [Theory]
    [InlineData(true, true, "1", "2")]
    [InlineData(true, false, "1")]
    [InlineData(false, true, "2")]
    [InlineData(false, false)]
    public void TheDeviceRingsOnly_ForTimersWhoseOwnWayIsHeard(bool notification, bool systemAlarm, params string[] ids)
    {
        CookAlarm[] known =
        [
            Pasta with { By = CookAlarmBy.Notification },
            Sauce with { By = CookAlarmBy.SystemAlarm },
            Pasta with { Id = "3" }, // nothing took it
        ];

        Assert.Equal(ids, CookAlarms.RungByDevice(known, new(notification, systemAlarm)));
    }

    [Theory]
    [InlineData(SystemAnswer.Yes, false)]
    [InlineData(SystemAnswer.No, false)]
    [InlineData(SystemAnswer.None, true)]
    public void OnlyAQuestionNobodySaw_IsFollowedByTheOneForNotifications(SystemAnswer alarms, bool asks) =>
        Assert.Equal(asks, CookAlarms.AsksForNotifications(alarms));

    [Theory]
    [InlineData("/recipe/1", true)]
    [InlineData("/recipe/1/cook#schritt-2", true)]
    [InlineData("/recipe/1/why/1", false)]
    [InlineData("/week", false)]
    [InlineData("/", false)]
    [InlineData(null, false)]
    public void OnlyRecipeAndCookingMode_ShowTheTimer(string? path, bool shown) => Assert.Equal(shown, CookAlarms.ShownOn(path));

    [Fact]
    public void ARingsKey_StaysTheSame_UntilTheTimeChanges()
    {
        var sameAfterARestart = CookAlarms.Read(CookAlarms.Write([Pasta]))[0];

        Assert.Equal(CookAlarms.Key(Pasta), CookAlarms.Key(sameAfterARestart));
        Assert.NotEqual(CookAlarms.Key(Pasta), CookAlarms.Key(Pasta with { End = Pasta.End + 60_000 }));
        Assert.NotEqual(CookAlarms.Key(Pasta), CookAlarms.Key(Pasta with { Id = "2" }));
    }

    [Fact]
    public void AList_SurvivesWritingAndReading() =>
        Assert.Equal(
            [Pasta with { By = CookAlarmBy.SystemAlarm }, Sauce],
            CookAlarms.Read(CookAlarms.Write([Pasta with { By = CookAlarmBy.SystemAlarm }, Sauce])));

    [Fact]
    public void ThePagesList_IsRead() =>
        Assert.Equal([Pasta], CookAlarms.Read($$"""[{"id":"1","label":"Pasta","end":{{Pasta.End}},"url":"/recipe/1/cook#schritt-2"}]"""));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[{\"id\":")]
    [InlineData("[{\"id\":\"1\"}]")]
    public void AnUnreadableList_IsEmpty(string? json) => Assert.Empty(CookAlarms.Read(json));
}
