using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Two dishes from one pack on different days, undone and put back.</summary>
public sealed partial class ShoppingEndpointsTests
{
    /// <summary>Both undone and put back, the later dish first: the pack shows the earlier dish's day again, not the fresher one.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task History_BothPutBackTheLaterDishFirst_ThePackIsOpenSinceTheEarlierDish(bool gratinUndoneFirst)
    {
        SetupMash();
        AtHome("Kartoffeln", 5000);
        var (gratin, mash) = await CookOnTwoDaysAsync(2);
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        _ = await UndoAsync(mash);
        _ = await UndoAsync(gratin);
        _ = await UndoAsync(mash, HistoryEndpoints.RedoPath);
        Assert.Equal(today, Assert.Single(Pantry.All()).Opened);

        _ = await UndoAsync(gratin, HistoryEndpoints.RedoPath);

        var row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(3400, "g")], row.Amounts);
        Assert.Equal(today.AddDays(-2), row.Opened);

        _ = await UndoAsync(gratinUndoneFirst ? gratin : mash);
        Assert.Equal(gratinUndoneFirst ? today : today.AddDays(-2), Assert.Single(Pantry.All()).Opened);
        _ = await UndoAsync(gratinUndoneFirst ? mash : gratin);

        row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(5000, "g")], row.Amounts);
        Assert.Null(row.Opened);
    }

    /// <summary>
    /// After every tap the pack is open since the earliest dish that counts, and closed when none does.
    /// Six taps on two dishes, every order. The pack is large enough to leave a rest: a row the dishes use up
    /// has orders that end closed too early (comment on <see cref="Pantry.PutBack"/>).
    /// </summary>
    [Fact]
    public async Task History_TwoDaysInAnyOrderOfUndoing_ThePackIsOpenSinceTheEarliestDishThatCounts()
    {
        const double Grams = 5000;
        SetupMash();
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        const int Taps = 6;
        List<string> wrong = [];
        for (var order = 0; order < 1 << Taps; order++)
        {
            _ = Pantry.UseUp("KARTOFFELN");
            AtHome("Kartoffeln", Grams);
            var (gratin, mash) = await CookOnTwoDaysAsync(2);
            var (gratinCounts, mashCounts) = (true, true);
            List<string> played = [];
            for (var tap = 0; tap < Taps; tap++)
            {
                var onGratin = ((order >> tap) & 1) == 0;
                var counts = onGratin ? gratinCounts : mashCounts;
                played.Add($"{(counts ? "undo" : "put back")} {(onGratin ? "gratin" : "mash")}");
                _ = await UndoAsync(onGratin ? gratin : mash, counts ? HistoryEndpoints.UndoPath : HistoryEndpoints.RedoPath);
                (gratinCounts, mashCounts) = onGratin ? (!counts, mashCounts) : (gratinCounts, !counts);

                var left = Grams - (gratinCounts ? 800 : 0) - (mashCounts ? 800 : 0);
                DateOnly? opened = (gratinCounts, mashCounts) switch { (true, _) => today.AddDays(-2), (false, true) => today, _ => null };
                var rows = Pantry.All();
                var found = $"{string.Join(", ", played)} -> {string.Join("; ", rows.Select(p => $"{string.Join(", ", p.Amounts)}, opened {p.Opened}"))}";
                if (!(rows is [{ Amounts: [{ Unit: "g" } amount] } row] && Math.Abs(amount.Amount - left) < 0.01 && row.Opened == opened))
                {
                    wrong.Add(found);
                    break;
                }
            }

            File.Delete(Path.Combine(_dir, HistoryStore.FileName));
            File.Delete(Path.Combine(_dir, CookedStore.FileName));
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} orders: {string.Join(" | ", wrong.Take(8))}");
    }
}
