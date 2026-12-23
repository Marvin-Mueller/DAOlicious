namespace DAOlicious.Web.Pwa;

/// <summary>
/// The state a removal post asks for. "Rückgängig" goes to the same address as the removal, so the
/// device's outbox keeps both in order and only the last word per row counts (js/remove-undo.js).
/// </summary>
public static class RemovedState
{
    /// <summary>Form field: "false" takes the removal back; anything else, or none, removes.</summary>
    public const string Field = "removed";

    /// <summary>
    /// Runs the wanted one. A row that is gone already counts as removed (another device was
    /// faster); an undo only when the row is there again.
    /// </summary>
    public static bool Apply(IFormCollection form, Action remove, Func<bool> restore)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(remove);
        ArgumentNullException.ThrowIfNull(restore);
        if (form[Field] == "false")
        {
            return restore();
        }

        remove();
        return true;
    }
}
