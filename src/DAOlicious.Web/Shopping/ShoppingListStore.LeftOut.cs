using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>What the recipes on the list leave out for their party (<see cref="ShoppingEntry.LeftOut"/>).</summary>
public sealed partial class ShoppingListStore
{
    /// <summary>The foods to name as left out, once each.</summary>
    public IReadOnlyList<LeftOutFood> LeftOut()
    {
        lock (_gate)
        {
            return ShoppingList.LeftOut(Load());
        }
    }

    /// <summary>Puts a left-out food on the list anyway; a key that is not left out changes nothing.</summary>
    public void BuyLeftOut(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        ChangeStored(all =>
        {
            var back = all.Where(e => ShoppingList.ComesBackWith(e, key)).ToList();
            _ = all.RemoveAll(back.Contains);
            all.AddRange(WithLineMarkets([.. ShoppingList.Bought(all)], back.Select(e => e with { LeftOut = false })));
        });
    }

    /// <summary>A recipe added again (the week changed) keeps the foods the household had put back.</summary>
    private static IEnumerable<ShoppingEntry> PutBack(IEnumerable<ShoppingEntry> before, IReadOnlyList<ShoppingEntry> entries)
    {
        var keys = before.Where(e => e.LeftOut is false).Select(e => ShoppingList.KeyOf(e.Name)).ToList();
        return entries.Select(e => keys.Exists(key => ShoppingList.ComesBackWith(e, key)) ? e with { LeftOut = false } : e);
    }
}
