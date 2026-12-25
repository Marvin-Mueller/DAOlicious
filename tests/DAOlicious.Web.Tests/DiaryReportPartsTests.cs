using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Choosing the parts of the doctor report (docs/features/doctor-report.md).</summary>
public sealed class ReportPartsTests
{
    [Fact]
    public void NoValue_MeansTheDefaults_WithoutNotesAndNutrition()
    {
        Assert.Equal(ReportParts.Default, ReportParts.Parse(null));
        Assert.Equal(ReportParts.Default, ReportParts.Parse([]));
        Assert.Equal(new ReportParts(true, true, false, true, false), ReportParts.Default);
    }

    [Fact]
    public void CommaListsAndRepeatedValues_AreRead_UnknownWordsIgnored()
    {
        Assert.Equal(new ReportParts(false, true, true, false, false), ReportParts.Parse(["uebersicht,naehrwerte,quatsch"]));
        Assert.Equal(new ReportParts(true, false, false, true, true), ReportParts.Parse(["", "einstellungen", "eintraege", "notizen"]));
    }

    [Fact]
    public void NotesWithoutEntries_AreDropped_AndTheEmptyMarkerMeansNothing()
    {
        Assert.Equal(new ReportParts(false, false, false, false, false), ReportParts.Parse(["notizen"]));
        Assert.Equal(new ReportParts(false, false, false, false, false), ReportParts.Parse([""]));
    }

    [Theory]
    [InlineData("einstellungen,uebersicht,eintraege")]
    [InlineData("naehrwerte,eintraege,notizen")]
    [InlineData("")]
    public void Query_RoundTrips(string query) =>
        Assert.Equal(query, ReportParts.Parse([query]).ToQuery());
}

/// <summary>The doctor report renders only the chosen parts and says so (docs/features/doctor-report.md).</summary>
public sealed partial class DiaryEndpointTests
{
    [Fact]
    public async Task Report_LeavesOutNotesByDefault_AndShowsThemWhenChosen()
    {
        _ = await PostAsync("/diary/symptoms", ("personId", ProfileStore.DefaultId), ("complaint", "Headache"), ("strength", "2"), ("note", "Nachbarin krank"));

        var standard = await Report("");
        Assert.DoesNotContain("Nachbarin krank", standard, StringComparison.Ordinal);
        Assert.Contains("Enthält: Einstellungen, Übersicht und Hinweise, Alle Einträge. Weggelassen: Nährwerte, Notizen.", standard, StringComparison.Ordinal);
        Assert.Contains("report-footer", standard, StringComparison.Ordinal);
        Assert.Matches(@"Erstellt am \S+ um \S+ für [^,]+, 4 Wochen\. <span class=""print-only"">Enthält:", standard);

        var withNotes = await Report("&parts=eintraege,notizen");
        Assert.Contains("Nachbarin krank", withNotes, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"report-person\"", withNotes, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"report-overview\"", withNotes, StringComparison.Ordinal);
        Assert.Contains("Weggelassen: Einstellungen, Übersicht und Hinweise, Nährwerte.", withNotes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Report_ChoiceSurvivesThePeriodLinks_AndTheSheetPreselectsIt()
    {
        var html = await Report("&parts=uebersicht,eintraege");

        Assert.Contains("weeks=12&amp;parts=uebersicht%2Ceintraege", html, StringComparison.Ordinal);
        Assert.Matches("value=\"uebersicht\" checked", html);
        Assert.DoesNotMatch("value=\"einstellungen\" checked", html);
        Assert.DoesNotContain("id=\"report-entries\"", await Report("&parts="), StringComparison.Ordinal);
        Assert.Contains("Alle Teile weggelassen.", await Report("&parts="), StringComparison.Ordinal);
    }

    private Task<string> Report(string query) =>
        _client.GetStringAsync(new Uri($"/diary/report?person={ProfileStore.DefaultId}&weeks=4{query}", UriKind.Relative));
}
