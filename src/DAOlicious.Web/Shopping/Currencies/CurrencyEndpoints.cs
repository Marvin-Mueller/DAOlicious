using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Shopping.Currencies;

/// <summary>Sets the household's own currency from the settings (plain form post, antiforgery checked by the form binding).</summary>
public static class CurrencyEndpoints
{
    /// <summary>Where the form posts.</summary>
    public const string Path = "/profile/currency";

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static IEndpointRouteBuilder MapCurrencyEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (IFormCollection form, PlanSettingsStore settings, MarketStore markets, ShoppingPriceStore prices, ExchangeRates rates, Texts texts) =>
        {
            if (Currency.Known(form["currency"]) is { } currency)
            {
                // The one the app works out itself is not a choice: it keeps following the household's markets.
                var usual = Purse.Of(null, texts.Language, markets.Favourites(), prices.Stored().Select(p => p.Currency), rates.Franc).Own;
                settings.SetCurrency(currency == usual ? null : currency, before: Currency.Known(settings.Get().Currency) ?? usual);
            }

            return Results.LocalRedirect($"/profile?sheet={CurrencySetting.Id}");
        });
        return app;
    }
}
