using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.History;

/// <summary>One part of the message about what was just added (AddedNote.razor): a symbol, a count and the way there.</summary>
/// <param name="Entry">The history entry, for the undo.</param>
/// <param name="Icon">The symbol.</param>
/// <param name="Count">How many things; null where there is one thing with a name.</param>
/// <param name="Name">That name.</param>
/// <param name="Words">All of it for a screen reader.</param>
/// <param name="Href">Where a tap leads.</param>
public sealed record AddedPart(string Entry, string Icon, int? Count, string? Name, string Words, string Href, string? Walk = null)
{
    /// <summary>The part for an entry; null when it is not there or undone by now.</summary>
    public static AddedPart? Find(HttpContext http, string? id, Texts t)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(t);
        var household = http.RequestServices.CurrentHousehold();
        var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        if (household.History.Recent(now).FirstOrDefault(e => e.Id == id && e.PersonId is null) is not { IsUndone: false } entry)
        {
            return null;
        }

        var count = HistoryText.Count(entry);
        var name = count is null ? HistoryText.Title(entry, t) : null;
        var icon = HistoryText.Icon(entry);
        var words = (count, icon) switch
        {
            (null, _) => $"{HistoryText.What(entry, t)}: {name}",
            ({ } many, "bag") => t["History.OnList.Count", many],
            ({ } many, _) => $"{many} · {HistoryText.What(entry, t)}",
        };
        return new AddedPart(entry.Id, icon, count, name, words, HistoryText.Href(entry), Import.StockPutAway.WalkOf(entry));
    }
}
