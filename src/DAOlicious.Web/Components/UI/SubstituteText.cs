using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Wording of the substitute sheet (docs/features/substitutes.md): amount, where it works, taste and for whom it
/// fits, all from the stored candidate. A fact the data does not carry returns null, so the
/// sheet leaves that row out instead of filling it. Keys are literal so CI can check them.
/// </summary>
public static class SubstituteText
{
    /// <summary>Sheet id per flag, unique on the page and safe as an HTML id.</summary>
    public static string SheetId(string prefix, FlaggedIngredientDto flag, SubstitutionDto sub)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(sub);
        var key = $"{flag.CanonicalName ?? flag.DisplayName}|{sub.ToDisplay}";
        var hash = key.Aggregate(17u, (h, c) => unchecked((h * 31) + c));
        return $"{prefix}-{hash.ToString("x8", CultureInfo.InvariantCulture)}";
    }

    /// <summary>"gleiche Menge", "halb so viel", "ein Drittel so viel", "doppelt so viel" or "1,5-mal so viel" (a missing ratio is 1:1, ADR 0034).</summary>
    public static string Amount(this Texts t, SubstitutionDto sub)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(sub);
        return sub.Ratio switch
        {
            _ when sub.Units is [var unit, ..] => t.InUnit(unit),
            null => t["Swap.Sheet.Amount.Same"],
            var r when Math.Abs(r.Value - 1) < 0.01 => t["Swap.Sheet.Amount.Same"],
            var r when Math.Abs(r.Value - 0.5) < 0.01 => t["Swap.Sheet.Amount.Half"],
            var r when Math.Abs(r.Value - (1.0 / 3)) < 0.01 => t["Swap.Sheet.Amount.Third"],
            var r when Math.Abs(r.Value - 2) < 0.01 => t["Swap.Sheet.Amount.Double"],
            var r => t["Swap.Sheet.Amount.Times", r.Value.ToString("0.##", t.Language.Culture)],
        };
    }

    /// <summary>A substitute in its own unit: "¾ TL statt 6 Blatt".</summary>
    public static string InUnit(this Texts t, UnitSwapDto unit)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(unit);
        var from = unit.From[0];
        return t["Swap.Sheet.Amount.Unit",
            Portions.FormatAmount(unit.Amount, unit.Unit), unit.Unit, Portions.FormatAmount(unit.Per, from), from];
    }

    /// <summary>
    /// What a step adds after a substitute, because an amount written in the step stays the
    /// original's: "(¾ TL statt 6 Blatt)" for its own unit, "(Menge × 0,5)" for a ratio, else null.
    /// </summary>
    public static string? StepNote(this Texts t, AdaptedSegment segment)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(segment);
        return segment switch
        {
            { Substitute: null } => null,
            { InUnit: { } unit } => $"({t.InUnit(unit)})",
            { HasRatio: true } => t["Adapted.StepRatio", segment.Ratio.ToString("0.##", t.Language.Culture)],
            _ => null,
        };
    }

    /// <summary>"überall" for any context, "nur zum Backen" otherwise; null for an unknown context.</summary>
    public static string? Use(this Texts t, SubstitutionDto sub)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(sub);
        return (sub.Context, t.Context(sub.Context)) switch
        {
            (nameof(CookingContext.Any), _) => t["Swap.Sheet.Use.Any"],
            (_, { } context) => t["Swap.Sheet.Use.Only", context],
            _ => null,
        };
    }

    /// <summary>"gleichwertig", "kaum anders" or "schmeckt anders"; null for an unknown quality.</summary>
    public static string? Taste(this Texts t, SubstitutionDto sub)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(sub);
        return sub.Quality switch
        {
            nameof(SubstitutionQuality.Equivalent) => t["Swap.Sheet.Taste.Equivalent"],
            nameof(SubstitutionQuality.Acceptable) => t["Swap.Sheet.Taste.Acceptable"],
            nameof(SubstitutionQuality.Noticeable) => t["Why.TasteDiffers"],
            _ => null,
        };
    }

    /// <summary>
    /// For whom it fits: "nichts, was euch stört" (the sheet's own substitute) or "passt für alle"
    /// (another candidate), else "passt nicht für Lena. Enthält Gluten.". Null for a legacy
    /// candidate without a stored load that fits everyone: nothing is known to say.
    /// </summary>
    public static string? Fit(this Texts t, FlaggedIngredientDto flag, SubstitutionDto sub, IReadOnlyList<PersonProfile> people, bool chosen)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(sub);
        ArgumentNullException.ThrowIfNull(people);
        var fit = SubstituteFit.For(flag, sub, [.. people.Select(p => p.Settings)]);
        if (fit.FitsAll)
        {
            return (chosen, sub.Remaining) switch
            {
                (true, null) => null,
                (true, _) => t["Swap.Sheet.Brings.Nothing"],
                _ => people.Count == 1 ? t["Swap.Sheet.Fits.One", people[0].Name] : t["Swap.Sheet.Fits.All"],
            };
        }

        var names = t.Text(TextRef.List(fit.NotFor.Select(i => people[i].Name)));
        var notFor = t["Swap.Sheet.Fits.NotFor", names];
        return fit.Concerns is { } concerns && SubstituteFit.RemainingAsFlag(sub) is { } load
            ? $"{notFor} {t.Reason(load, concerns)}"
            : notFor;
    }
}
