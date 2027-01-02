using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>What one person may bring home free of duty from one kind of food.</summary>
/// <param name="Key">Key of the group ("meat"), also names its label.</param>
/// <param name="PerPerson">Free amount per person and day, in kilograms or litres.</param>
/// <param name="Unit">Unit as shown ("kg", "l", "kg/l").</param>
/// <param name="Duty">Duty per kilogram or litre above it, in the home currency.</param>
/// <param name="Words">Patterns of what the head of a name says when the item belongs to it.</param>
/// <param name="Except">Patterns anywhere in the name that rule it out (a stand-in without meat).</param>
/// <param name="MinAge">Youngest age the allowance is for; null = everyone.</param>
/// <param name="Department">Store department whose lines belong to it even when no word matches.</param>
/// <param name="ExceptHead">Patterns of items that are something else in spite of the word or the department.</param>
public sealed partial record AllowanceGroup(
    string Key, decimal PerPerson, string Unit, decimal Duty, IReadOnlyList<string> Words, IReadOnlyList<string> Except,
    int? MinAge = null, string? Department = null, IReadOnlyList<string>? ExceptHead = null)
{
    private readonly Regex _words = Any(Words);
    private readonly Regex _except = Any(Except);
    private readonly Regex _exceptHead = Any(ExceptHead ?? []);

    /// <summary>
    /// Whether an item belongs to the group. Only the head of the name says what it is ("Thunfisch in
    /// Olivenöl" is no oil, "Hackfleisch mit Suppengemüse" is meat), the whole name whether it is a
    /// stand-in ("Rahm (vegan)").
    /// </summary>
    public bool Holds(string name, string? department)
    {
        ArgumentNullException.ThrowIfNull(name);
        var whole = Fold(name);
        var head = Head(whole);
        return !_except.IsMatch(whole)
            && !_exceptHead.IsMatch(head)
            && (_words.IsMatch(head) || (Department is not null && Department == department));
    }

    /// <summary>One spelling for "Hähnchen" and "Haehnchen", "Entrecôte" and "Entrecote".</summary>
    internal static string Fold(string name)
    {
        var plain = name.Normalize(NormalizationForm.FormC).ToUpperInvariant()
            .Replace("\u00C4", "AE", StringComparison.Ordinal).Replace("\u00D6", "OE", StringComparison.Ordinal)
            .Replace("\u00DC", "UE", StringComparison.Ordinal).Replace("\u00DF", "SS", StringComparison.Ordinal)
            .Normalize(NormalizationForm.FormD);
        return string.Concat(plain.Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
    }

    /// <summary>What stands before a comma, a bracket, "in" or "mit", without the amount in front.</summary>
    internal static string Head(string name)
    {
        var head = LeadingAmount().Replace(name, "");
        var end = head.AsSpan().IndexOfAny(',', '(');
        head = end > 0 ? head[..end] : head;
        foreach (var joiner in (string[])[" in ", " mit "])
        {
            var at = head.IndexOf(joiner, StringComparison.OrdinalIgnoreCase);
            head = at > 0 ? head[..at] : head;
        }

        return head;
    }

    // "1,5 KG ", "12 X 0,5 L ", "½ KG, "
    [GeneratedRegex(@"^(?:[\d½¼¾⅓.,/\s]|[X×](?!\p{L}))+(?:(?:KG|KILO|GR|GRAMM|G|ML|CL|DL|LT|LITER|L|PFUND)\b)?[\s,.]*")]
    private static partial Regex LeadingAmount();

    internal static Regex Any(IReadOnlyList<string> patterns) => new(
        patterns.Count == 0 ? "(?!)" : string.Join('|', patterns),
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}

/// <summary>From which receipt on the shop's country gives its VAT back.</summary>
/// <param name="Over">The receipt must be higher than this.</param>
/// <param name="Symbol">Currency sign of the amount.</param>
/// <param name="Until">Last day the limit is known to hold; null = open.</param>
/// <param name="Vat">The country's reduced VAT in percent: most food, and the least a net value can differ from the price paid.</param>
/// <param name="Months">The goods must leave the country by the end of this many months after the month of purchase.</param>
/// <param name="Source">Official page.</param>
/// <param name="Digital">The slip without a stamp, where the country has one.</param>
public sealed record ExportSlipRule(decimal Over, string Symbol, DateOnly? Until, decimal Vat, int Months, Uri Source, DigitalSlipRule? Digital = null)
{
    /// <summary>Last day to have a slip stamped for what was bought on that day.</summary>
    public DateOnly LastDay(DateOnly bought) => new DateOnly(bought.Year, bought.Month, 1).AddMonths(Months + 1).AddDays(-1);

    /// <summary>The VAT in a total; an estimate, since some goods carry the higher rate and shops may keep a fee.</summary>
    public decimal Refund(decimal total) => Math.Round(total * Vat / (100 + Vat), 2);

    /// <summary>Whether the rule still holds on that day.</summary>
    public bool Holds(DateOnly day) => Until is not { } until || day <= until;
}

/// <summary>The slip in an app of the customs office: it sees the border crossing itself, so nothing is stamped.</summary>
/// <param name="App">Official page of the app.</param>
/// <param name="Chains">Chains with branches that take part; only the shop itself knows for sure.</param>
/// <param name="Checked">When the chains were looked up.</param>
/// <param name="Source">Where they were published.</param>
public sealed record DigitalSlipRule(Uri App, IReadOnlyList<string> Chains, DateOnly Checked, Uri Source);

/// <summary>A dated exchange rate, good enough for an estimate.</summary>
/// <param name="Euro">One euro in the home currency.</param>
/// <param name="On">Day of the rate.</param>
/// <param name="Source">Where it was published.</param>
public sealed record EuroRate(decimal Euro, DateOnly On, Uri Source);

/// <summary>What driving costs beyond owning the car: fuel, tyres, service and wear.</summary>
/// <param name="PerKm">Per kilometre, in the home currency.</param>
/// <param name="By">Who publishes it.</param>
/// <param name="On">When it was published.</param>
/// <param name="Source">Where it was published.</param>
public sealed record CarCost(decimal PerKm, string By, DateOnly On, Uri Source);

/// <summary>The rules for people who live in one country and shop in another.</summary>
/// <param name="Checked">When the values were compared with the official pages.</param>
/// <param name="Source">Official page of the allowances.</param>
/// <param name="ValueSource">Official page of the value limit.</param>
/// <param name="Currency">Currency of duties and the value limit.</param>
/// <param name="ValueLimit">Value per person and day that stays free of VAT.</param>
/// <param name="Vat">VAT on food in percent, due on everything above the value limit.</param>
/// <param name="VatSource">Official page of that rate.</param>
/// <param name="Rate">Exchange rate for the value limit.</param>
/// <param name="Groups">The allowances, the first match wins.</param>
/// <param name="Slips">Export slip rule per country shopped in.</param>
/// <param name="Car">What the way there costs.</param>
public sealed record HomeRules(
    DateOnly Checked, Uri Source, Uri ValueSource, string Currency, decimal ValueLimit, decimal Vat, Uri VatSource, EuroRate Rate,
    IReadOnlyList<AllowanceGroup> Groups, IReadOnlyDictionary<string, ExportSlipRule> Slips, CarCost? Car = null);

/// <summary>
/// Customs rules as data with source and date (<c>border-rules.json</c>), read once. Another
/// country is another entry there, not code.
/// </summary>
/// <param name="Chains">Country of the chains that exist in one country only.</param>
/// <param name="Homes">Rules per home country (ISO code).</param>
public sealed record BorderRules(IReadOnlyDictionary<string, string> Chains, IReadOnlyDictionary<string, HomeRules> Homes)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly Lazy<BorderRules> Embedded = new(Load);

    /// <summary>The rules shipped with the app.</summary>
    public static BorderRules Default => Embedded.Value;

    private static BorderRules Load()
    {
        using var stream = typeof(BorderRules).Assembly.GetManifestResourceStream("DAOlicious.Web.Shopping.border-rules.json")
            ?? throw new InvalidOperationException("border-rules.json is not embedded.");
        return JsonSerializer.Deserialize<BorderRules>(stream, JsonOptions)
            ?? throw new InvalidOperationException("border-rules.json could not be read.");
    }
}
