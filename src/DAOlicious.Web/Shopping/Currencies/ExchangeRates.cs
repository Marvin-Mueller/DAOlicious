using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Shopping.Currencies;

/// <summary>
/// The newest known exchange rate between euro and franc: the one <see cref="ExchangeRateJob"/> stored, or
/// the one shipped with the customs rules until there is a newer. Public data in a file of the app, not of
/// a household, and not in the backup: the next day brings it again.
/// </summary>
public sealed class ExchangeRates(string filePath)
{
    /// <summary>File name in the data folder.</summary>
    public const string FileName = "exchange-rates.json";

    /// <summary>The European Central Bank's page of the reference rates.</summary>
    public static readonly Uri Page = new("https://www.ecb.europa.eu/stats/policy_and_exchange_rates/euro_reference_exchange_rates/html/index.en.html");

    private readonly Lock _gate = new();
    private EuroRate? _stored;
    private bool _read;

    /// <summary>One euro in francs, with its day.</summary>
    public EuroRate Franc
    {
        get
        {
            var shipped = BorderRules.Default.Homes[MarketCountry.Switzerland].Rate;
            return Stored() is { } stored && stored.On >= shipped.On ? stored : shipped;
        }
    }

    /// <summary>Keeps a rate; an older one than the stored is ignored.</summary>
    public void Keep(EuroRate rate)
    {
        ArgumentNullException.ThrowIfNull(rate);
        lock (_gate)
        {
            if (Stored() is { } stored && stored.On > rate.On)
            {
                return;
            }

            // Written beside and moved over it, so a machine stopped in between keeps the old rate.
            _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            var draft = filePath + ".tmp";
            File.WriteAllText(draft, JsonSerializer.Serialize(rate));
            File.Move(draft, filePath, overwrite: true);
            (_stored, _read) = (rate, true);
        }
    }

    /// <summary>
    /// Reads the bank's daily list (<c>eurofxref-daily.xml</c>). Null when the franc or the day is missing
    /// or the number cannot be right: a broken list must not change what everything costs.
    /// </summary>
    public static EuroRate? Parse(string? xml, DateOnly today)
    {
        try
        {
            var cubes = XDocument.Parse(xml ?? "").Descendants().Where(e => e.Name.LocalName == "Cube").ToList();
            var day = cubes.Select(c => c.Attribute("time")?.Value).FirstOrDefault(v => v is not null);
            var franc = cubes.FirstOrDefault(c => c.Attribute("currency")?.Value == Currency.Franc)?.Attribute("rate")?.Value;
            return DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on)
                && on <= today.AddDays(1)
                && decimal.TryParse(franc, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)
                && rate is > 0.5m and < 2m
                    ? new EuroRate(rate, on, Page)
                    : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private EuroRate? Stored()
    {
        lock (_gate)
        {
            if (!_read)
            {
                _read = true;
                try
                {
                    _stored = File.Exists(filePath) && JsonSerializer.Deserialize<EuroRate>(File.ReadAllText(filePath)) is { Euro: > 0 } rate ? rate : null;
                }
                catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
                {
                    _stored = null; // the shipped rate stands in until the next read
                }
            }

            return _stored;
        }
    }
}
