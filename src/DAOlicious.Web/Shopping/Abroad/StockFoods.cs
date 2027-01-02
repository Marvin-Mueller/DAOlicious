using System.Text.Json;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>A food that keeps long enough to buy several packs of it.</summary>
/// <param name="Key">Name of the entry.</param>
/// <param name="Months">Months it keeps, the lower end of the source's range.</param>
/// <param name="Freeze">Only when it goes into the freezer right away.</param>
/// <param name="Source">Key of the source.</param>
/// <param name="Words">Patterns of what the head of the name says.</param>
/// <param name="Except">Patterns anywhere in the name that rule it out.</param>
public sealed record StockFood(string Key, int Months, bool Freeze, string Source, IReadOnlyList<string> Words, IReadOnlyList<string> Except)
{
    private readonly FoodWords _name = new(Words, Except);

    /// <summary>Whether the item is this food.</summary>
    public bool Holds(string name) => _name.Hold(name);
}

/// <summary>Patterns that recognise a food by its name.</summary>
/// <param name="Words">Patterns of what the head of the name says.</param>
/// <param name="Except">Patterns anywhere in the name that rule it out.</param>
public sealed record FoodWords(IReadOnlyList<string> Words, IReadOnlyList<string> Except)
{
    private readonly Regex _words = AllowanceGroup.Any(Words);
    private readonly Regex _except = AllowanceGroup.Any(Except);

    /// <summary>Whether the name says this food.</summary>
    public bool Hold(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var whole = AllowanceGroup.Fold(name);
        return !_except.IsMatch(whole) && _words.IsMatch(AllowanceGroup.Head(whole));
    }
}

/// <summary>
/// How long foods keep, as data with source and date (<c>stock-foods.json</c>), read once. A food that is
/// not in it is never suggested for stocking up.
/// </summary>
/// <param name="Checked">When the values were compared with the sources.</param>
/// <param name="Sources">The pages by key.</param>
/// <param name="Foods">The foods, the first match wins.</param>
/// <param name="Fish">Fresh fish: never worth a stock, but to freeze at once when it was bought.</param>
/// <param name="Frozen">Patterns anywhere in the name that say it was bought frozen.</param>
public sealed record StockFoods(
    DateOnly Checked, IReadOnlyDictionary<string, Uri> Sources, IReadOnlyList<StockFood> Foods, FoodWords Fish, IReadOnlyList<string> Frozen)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly Regex _frozen = AllowanceGroup.Any(Frozen);
    private static readonly Lazy<StockFoods> Embedded = new(Load);

    /// <summary>The list shipped with the app.</summary>
    public static StockFoods Default => Embedded.Value;

    /// <summary>The entry for an item, or null when it is nothing to keep.</summary>
    public StockFood? Of(string name) => Foods.FirstOrDefault(f => f.Holds(name));

    /// <summary>Fresh meat or fish, neither cured nor cooked nor bought frozen.</summary>
    public bool IsFreshMeatOrFish(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return !_frozen.IsMatch(AllowanceGroup.Fold(name)) && (Of(name) is { Freeze: true } || Fish.Hold(name));
    }

    private static StockFoods Load()
    {
        using var stream = typeof(StockFoods).Assembly.GetManifestResourceStream("DAOlicious.Web.Shopping.stock-foods.json")
            ?? throw new InvalidOperationException("stock-foods.json is not embedded.");
        return JsonSerializer.Deserialize<StockFoods>(stream, JsonOptions)
            ?? throw new InvalidOperationException("stock-foods.json could not be read.");
    }
}
