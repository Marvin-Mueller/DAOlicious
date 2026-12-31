using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Three dishes from one pack on three days, undone and put back.</summary>
public sealed partial class ShoppingEndpointsTests
{
    /// <summary>
    /// After every tap the pack is open since the earliest dish that counts, and closed when none does.
    /// Five taps on three dishes, every order: with a third dish the day can pass to a dish that is neither
    /// the next one cooked nor the next one that took.
    /// </summary>
    [Fact]
    public async Task History_ThreeDaysInAnyOrderOfUndoing_ThePackIsOpenSinceTheEarliestDishThatCounts()
    {
        const double Grams = 5000;
        const int Taps = 5;
        SetupMash();
        _query.Setup("roesti", new RecipeDetail(
            "roesti", "Rösti", "manual", Domain.Verdict.Green, false, [new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")], [], []));
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        int[] daysAgo = [4, 2, 0];
        string[] names = ["gratin", "mash", "roesti"];
        var orders = (int)Math.Pow(names.Length, Taps);
        List<string> wrong = [];
        for (var order = 0; order < orders; order++)
        {
            _ = Pantry.UseUp("KARTOFFELN");
            AtHome("Kartoffeln", Grams);
            var dishes = await CookOnThreeDaysAsync(daysAgo);
            bool[] counts = [true, true, true];
            List<string> played = [];
            for (var (tap, rest) = (0, order); tap < Taps; tap++, rest /= names.Length)
            {
                var dish = rest % names.Length;
                played.Add($"{(counts[dish] ? "undo" : "put back")} {names[dish]}");
                _ = await UndoAsync(dishes[dish], counts[dish] ? HistoryEndpoints.UndoPath : HistoryEndpoints.RedoPath);
                counts[dish] = !counts[dish];

                var left = Grams - (800 * counts.Count(c => c));
                var earliest = Array.IndexOf(counts, true);
                DateOnly? opened = earliest < 0 ? null : today.AddDays(-daysAgo[earliest]);
                var rows = Pantry.All();
                if (!(rows is [{ Amounts: [{ Unit: "g" } amount] } row] && Math.Abs(amount.Amount - left) < 0.01 && row.Opened == opened))
                {
                    wrong.Add($"{string.Join(", ", played)} -> {string.Join("; ", rows.Select(p => $"{string.Join(", ", p.Amounts)}, opened {p.Opened}"))}");
                    break;
                }
            }

            File.Delete(Path.Combine(_dir, HistoryStore.FileName));
            File.Delete(Path.Combine(_dir, CookedStore.FileName));
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} orders: {string.Join(" | ", wrong.Take(8))}");
    }

    /// <summary>The gratin, the mash and the rösti, each so many days ago; the ids of their history entries.</summary>
    private async Task<string[]> CookOnThreeDaysAsync(int[] daysAgo)
    {
        List<string> ids = [];
        for (var dish = 0; dish < daysAgo.Length; dish++)
        {
            _ = _client.DefaultRequestHeaders.Remove(Pwa.InstantReplayMiddleware.AgeHeader);
            if (daysAgo[dish] > 0)
            {
                Waited(TimeSpan.FromDays(daysAgo[dish]));
            }

            if (dish == 0)
            {
                _ = await FinishAsync();
            }
            else
            {
                using var resp = await _client.PostFormAsync($"/recipe/{(dish == 1 ? "stampf" : "roesti")}/cook", CookFinish.Path, [new("recipeId", dish == 1 ? "stampf" : "roesti")]);
            }

            ids.Add(Newest.Id);
        }

        _ = _client.DefaultRequestHeaders.Remove(Pwa.InstantReplayMiddleware.AgeHeader);
        return [.. ids];
    }
}
