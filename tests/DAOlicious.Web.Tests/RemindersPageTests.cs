using System.Security.Cryptography;
using DAOlicious.Web.Household;
using DAOlicious.Web.Reminders;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The reminders page of a signed-in person.</summary>
public sealed class RemindersPageTests : ProfileHostTestBase
{
    [Fact]
    public async Task ExportSlips_AreOffered_OnceTheHouseholdHasHadOne()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var key = Convert.ToBase64String(ec.ExportPkcs8PrivateKey());
        await using var signedIn = SignedInAs(LactoseOnly.Id);
        await using var host = signedIn.WithWebHostBuilder(b => b
            .UseSetting(PushKeys.ConfigKey, key)
            .UseSetting("Daolicious:DbPath", Path.Combine(Dir, "recipes.db")));
        using var client = host.CreateClient();
        var address = new Uri(ReminderEndpoints.PagePath, UriKind.Relative);
        const string Switch = "value=\"TakeAlong\"";

        var before = await client.GetStringAsync(address);
        Assert.Contains("value=\"Thaw\"", before, StringComparison.Ordinal);
        Assert.DoesNotContain(Switch, before, StringComparison.Ordinal);

        var slips = host.Services.GetRequiredService<HouseholdRegistry>().Home.ExportSlips;
        var shop = new Market("node/1", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
        var slip = slips.Add(ExportSlip.Of(shop, DateOnly.FromDateTime(DateTime.UtcNow), 80m, "CH")!);
        slips.Redeem(slip.Id, true, DateTimeOffset.UtcNow);
        Assert.Contains(Switch, await client.GetStringAsync(address), StringComparison.Ordinal);
    }
}
