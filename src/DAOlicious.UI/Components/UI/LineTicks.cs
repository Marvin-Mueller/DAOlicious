namespace DAOlicious.Web.Components.UI;

/// <summary>
/// The ingredient lines, or the steps, ticked off on a page that stays alive while its text changes (the native
/// app). A <see cref="CheckLine"/> below it as a cascading value reads and keeps its tick here, so
/// a line that is drawn anew, as written or adapted, does not lose it.
/// </summary>
public sealed class LineTicks
{
    private readonly HashSet<int> _ticked = [];

    /// <summary>Whether the line is ticked off.</summary>
    /// <param name="line">Its position in the list.</param>
    public bool this[int line]
    {
        get => _ticked.Contains(line);
        set => _ = value ? _ticked.Add(line) : _ticked.Remove(line);
    }
}
