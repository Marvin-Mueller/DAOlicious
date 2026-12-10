using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>One age band of the portion table: its energy guide values and the portion factor.</summary>
/// <param name="KcalMale">Guide value for boys (kcal per day).</param>
/// <param name="KcalFemale">Guide value for girls (kcal per day).</param>
/// <param name="Factor">Portion of an adult serving, rounded to quarters.</param>
public sealed record PortionBand(int KcalMale, int KcalFemale, double Factor);

/// <summary>
/// Portion factor per age band (docs/plans/kids.md, wish 26b): band energy guide value divided by the
/// adult guide value (means of boys and girls, women and men), rounded to quarters. The table
/// is data with its source (<c>data/portion-factors.json</c>), read once; the runtime only
/// multiplies. Adults count 1, guests count 1. A person's appetite (eats rather less or more) multiplies
/// the band factor (docs/plans/kids.md, amendment "Appetite").
/// </summary>
public sealed class PortionFactors
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly Lazy<PortionFactors> Embedded = new(LoadEmbedded);

    private PortionFactors(
        int adultKcalMale, int adultKcalFemale, IReadOnlyDictionary<AgeGroup, PortionBand> bands, IReadOnlyDictionary<Appetite, double> appetite)
    {
        AdultKcal = (adultKcalMale + adultKcalFemale) / 2.0;
        Bands = bands;
        Appetites = appetite;
    }

    /// <summary>The table shipped with the app.</summary>
    public static PortionFactors Default => Embedded.Value;

    /// <summary>Mean adult guide value (kcal per day).</summary>
    public double AdultKcal { get; }

    /// <summary>The child bands.</summary>
    public IReadOnlyDictionary<AgeGroup, PortionBand> Bands { get; }

    /// <summary>Factor per appetite other than <see cref="Appetite.Normal"/>.</summary>
    public IReadOnlyDictionary<Appetite, double> Appetites { get; }

    /// <summary>Portion of an adult serving for the age group; 1 for adults and unknown bands.</summary>
    public double For(AgeGroup group) => Bands.TryGetValue(group, out var band) ? band.Factor : 1.0;

    /// <summary>Factor of the appetite; 1 for <see cref="Appetite.Normal"/> and unknown values.</summary>
    public double For(Appetite appetite) => Appetites.TryGetValue(appetite, out var factor) ? factor : 1.0;

    /// <summary>Portion of an adult serving the person eats: age band times appetite.</summary>
    public double For(PersonProfile person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return For(person.AgeGroup) * For(person.Appetite);
    }

    /// <summary>Portions for the people plus one per guest.</summary>
    public double Sum(IEnumerable<PersonProfile> people, int guests = 0)
    {
        ArgumentNullException.ThrowIfNull(people);
        return people.Sum(For) + Math.Max(0, guests);
    }

    /// <summary>The factor the guide values give, rounded to quarters (the stored factor must match it).</summary>
    public double Computed(PortionBand band)
    {
        ArgumentNullException.ThrowIfNull(band);
        return Math.Round((band.KcalMale + band.KcalFemale) / 2.0 / AdultKcal * 4, MidpointRounding.AwayFromZero) / 4;
    }

    /// <summary>Parses the table; fails on unknown bands or factors outside 0 to 1, or an appetite factor outside 0.5 to 1.5.</summary>
    public static PortionFactors LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("portion-factors.json could not be read.");
        var bands = new Dictionary<AgeGroup, PortionBand>();
        foreach (var (name, band) in raw.Bands ?? [])
        {
            if (!Enum.TryParse<AgeGroup>(name, out var group) || group == AgeGroup.Adult || band.Factor is <= 0 or > 1)
            {
                throw new InvalidOperationException($"portion-factors.json: bad band '{name}'.");
            }

            bands[group] = band;
        }

        var appetite = new Dictionary<Appetite, double>();
        foreach (var (name, factor) in raw.Appetite ?? [])
        {
            if (!Enum.TryParse<Appetite>(name, out var choice) || !Enum.IsDefined(choice) || choice == DAOlicious.Domain.Appetite.Normal || factor is < 0.5 or > 1.5)
            {
                throw new InvalidOperationException($"portion-factors.json: bad appetite '{name}'.");
            }

            appetite[choice] = factor;
        }

        return new PortionFactors(raw.Adult?.KcalMale ?? 0, raw.Adult?.KcalFemale ?? 0, bands, appetite);
    }

    private static PortionFactors LoadEmbedded()
    {
        using var stream = typeof(PortionFactors).Assembly.GetManifestResourceStream("DAOlicious.Data.portion-factors.json")
            ?? throw new InvalidOperationException("Embedded portion-factors.json not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    private sealed record AdultRaw(int KcalMale, int KcalFemale);

    private sealed record FileRaw(AdultRaw? Adult, Dictionary<string, PortionBand>? Bands, Dictionary<string, double>? Appetite);
}
