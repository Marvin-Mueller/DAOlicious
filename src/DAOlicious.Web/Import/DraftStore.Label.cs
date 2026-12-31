using System.Text.Json;
using System.Text.Json.Nodes;

namespace DAOlicious.Web.Import;

/// <summary>
/// What the ingest read from a product label photo, or what the household corrected it to
/// (<c>label.json</c>).
/// </summary>
/// <param name="Barcode">The scanned barcode the photo belongs to (normalised GTIN).</param>
/// <param name="Name">Product name as printed.</param>
/// <param name="Brand">Brand as printed, or empty.</param>
/// <param name="Quantity">Package size as printed, or empty.</param>
/// <param name="Serving">Serving size as printed (<c>Portion 30 g</c>), or empty; the ingest reads its
/// grams so the label order bounds each line per serving (label-serving-size, ADR 0032 item 5).</param>
/// <param name="Ingredients">The German ingredient list as printed; empty when none was readable.</param>
/// <param name="Traces">Trait names of the "may contain" statement (<c>Milk</c>, <c>Celery</c>, …).</param>
public sealed record ProductLabel(
    string Barcode, string Name, string Brand, string Quantity, string Serving, string Ingredients, IReadOnlyList<string> Traces);

/// <summary>
/// Label photos of scanned products (scanner-label-photo): the same draft folders as the recipe
/// import, marked <c>kind.txt</c> = <c>label</c>, with the barcode in <c>barcode.txt</c>. The
/// ingest writes what it read to <c>label.json</c>; the photo is deleted once read. Saving the
/// checked text overwrites <c>label.json</c>, the save job rates it into the product row and
/// then deletes the folder. Label folders never show as open recipe drafts (no <c>draft.json</c>).
/// </summary>
public sealed partial class DraftStore
{
    private const string LabelKind = "label";

    /// <summary>Longest ingredient list accepted from the check form (the ingest keeps 4000).</summary>
    public const int MaxLabelIngredients = 4000;

    /// <summary>Longest name, brand, size or serving accepted from the check form.</summary>
    public const int MaxLabelField = 120;

    /// <summary>Creates a label folder for <paramref name="barcode"/> with the photos of one package and returns its id.</summary>
    public async Task<string> CreateLabelAsync(IReadOnlyList<DraftFile> photos, string barcode, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(photos);
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        var id = await CreateAsync(photos, text: null, url: null, ct).ConfigureAwait(false);
        var folder = FolderOf(id);
        await File.WriteAllTextAsync(Path.Combine(folder, "barcode.txt"), barcode, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(folder, "kind.txt"), LabelKind, ct).ConfigureAwait(false);
        return id;
    }

    /// <summary>The barcode of a label folder, or null when the id names none.</summary>
    public string? LabelBarcodeOf(string? id)
    {
        if (!IsValidId(id) || !File.Exists(Path.Combine(FolderOf(id!), "kind.txt"))
            || File.ReadAllText(Path.Combine(FolderOf(id!), "kind.txt")).Trim() != LabelKind)
        {
            return null;
        }

        var file = Path.Combine(FolderOf(id!), "barcode.txt");
        return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
    }

    /// <summary>Path of the folder's <c>label.json</c> (read by the save job).</summary>
    public string LabelFileOf(string id) => Path.Combine(FolderOf(id), "label.json");

    /// <summary>What was read from the photo of a label folder, or null while it is not read (yet).</summary>
    public ProductLabel? LabelOf(string? id)
    {
        if (LabelBarcodeOf(id) is not { } barcode || !File.Exists(LabelFileOf(id!)))
        {
            return null;
        }

        try
        {
            var json = JsonNode.Parse(File.ReadAllText(LabelFileOf(id!)))?.AsObject();
            return json is null ? null : new ProductLabel(
                barcode,
                (string?)json["name"] ?? "",
                (string?)json["brand"] ?? "",
                (string?)json["quantity"] ?? "",
                (string?)json["serving"] ?? "",
                (string?)json["ingredients"] ?? "",
                [.. (json["traces"]?.AsArray() ?? []).Select(t => (string?)t).OfType<string>()]);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Stores the checked text of a label folder for the save job: trimmed, capped and with the
    /// known trace names only. Returns false when the id names no label folder.
    /// </summary>
    public bool SaveLabel(string? id, ProductLabel label, IReadOnlyCollection<string> knownTraces)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(knownTraces);
        if (LabelBarcodeOf(id) is null)
        {
            return false;
        }

        var json = new JsonObject
        {
            ["name"] = Cap(label.Name, MaxLabelField),
            ["brand"] = Cap(label.Brand, MaxLabelField),
            ["quantity"] = Cap(label.Quantity, MaxLabelField),
            ["serving"] = Cap(label.Serving, MaxLabelField),
            ["ingredients"] = Cap(label.Ingredients, MaxLabelIngredients),
            ["traces"] = new JsonArray([.. label.Traces.Where(knownTraces.Contains).Distinct().Select(t => (JsonNode?)t)]),
        };
        File.WriteAllText(LabelFileOf(id!), json.ToJsonString());
        return true;
    }

    /// <summary>Deletes a label folder (after its product was stored); other drafts are left alone.</summary>
    public void DeleteLabel(string? id)
    {
        if (LabelBarcodeOf(id) is not null)
        {
            Delete(id!);
        }
    }

    /// <summary>One line: label line breaks carry no meaning (commas separate ingredients).</summary>
    private static string Cap(string value, int max)
    {
        var line = string.Join(' ', (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length > max ? line[..max] : line;
    }
}
