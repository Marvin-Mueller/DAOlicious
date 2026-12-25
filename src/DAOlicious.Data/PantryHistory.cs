namespace DAOlicious.Data;

public static partial class Pantry
{
    /// <summary>
    /// Takes one earlier step out of a row that later steps changed too: what the step from
    /// <paramref name="from"/> to <paramref name="to"/> adds or takes is added to or taken from
    /// what is there now (docs/features/history.md). False when less is left than has to go, or when
    /// an amount was never known.
    /// </summary>
    public static bool TryShift(PantryItem? current, PantryItem? from, PantryItem? to, out PantryItem? row)
    {
        row = current;
        if (current is null)
        {
            return false; // used up since: nothing is left to take it from
        }

        if ((from is { Amounts.Count: 0 } && to is null) || (to is { Amounts.Count: 0 } && from is null))
        {
            return false;
        }

        List<PantryAmount> left = [];
        foreach (var unit in current.Amounts.Concat(from?.Amounts ?? []).Concat(to?.Amounts ?? []).Select(a => a.Unit).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var amount = In(current, unit) + In(to, unit) - In(from, unit);
            if (amount < -Rounding)
            {
                return false;
            }

            if (amount > Rounding)
            {
                left.Add(new PantryAmount(Math.Round(amount, 6), unit));
            }
        }

        // Nothing known is left: the step had brought all there was.
        row = left.Count == 0 && current.Amounts.Count > 0 && to is null
            ? null
            : current with { Amounts = left, Opened = from is not null && to is not null && current.Opened == from.Opened ? to.Opened : current.Opened };
        return row is null || left.Count > 0 || current.Amounts.Count == 0;
    }

    /// <summary>Below this an amount is a rounding leftover.</summary>
    private const double Rounding = 1e-6;

    private static double In(PantryItem? item, string? unit) =>
        item?.Amounts.Where(a => string.Equals(a.Unit, unit, StringComparison.OrdinalIgnoreCase)).Sum(a => a.Amount) ?? 0;
}
