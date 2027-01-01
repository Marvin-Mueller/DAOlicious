using System.Text.Json.Nodes;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Import;

/// <summary>
/// Receipt photos and PDFs (ADR 0030 point 4): the same draft folders as
/// the recipe import, marked <c>kind.txt</c> = <c>receipt</c>. The ingest writes the read text
/// to <c>receipt.json</c>; the upload is deleted once read, the folder when the prices are
/// saved or after <see cref="Lifetime"/>. Receipt folders never show as open recipe drafts
/// (they have no <c>draft.json</c>).
/// </summary>
public sealed partial class DraftStore
{
    private const string ReceiptKind = "receipt";

    /// <summary>Creates a receipt folder with the photos or the PDF of one receipt and returns its id.</summary>
    public async Task<string> CreateReceiptAsync(IReadOnlyList<DraftFile> files, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(files);
        var id = await CreateAsync(files, text: null, url: null, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(FolderOf(id), "kind.txt"), ReceiptKind, ct).ConfigureAwait(false);
        return id;
    }

    /// <summary>True when the id names a receipt folder.</summary>
    public bool IsReceipt(string? id) =>
        IsValidId(id) && File.Exists(Path.Combine(FolderOf(id!), "kind.txt"))
        && File.ReadAllText(Path.Combine(FolderOf(id!), "kind.txt")).Trim() == ReceiptKind;

    /// <summary>The text the ingest read from a receipt, or null while it is not read (yet).</summary>
    public string? ReceiptTextOf(string? id) => ReceiptField(id, "text");

    /// <summary>What the customs field shows when the photo is an export slip; null for an ordinary receipt.</summary>
    public PaperStamp? PaperSlipOf(string? id) => ReceiptField(id, "slip") switch
    {
        "stamped" => PaperStamp.Stamped,
        "open" => PaperStamp.Open,
        "unsure" => PaperStamp.Unsure,
        _ => null,
    };

    private string? ReceiptField(string? id, string name)
    {
        if (!IsReceipt(id))
        {
            return null;
        }

        var file = Path.Combine(FolderOf(id!), "receipt.json");
        try
        {
            return File.Exists(file) ? (string?)JsonNode.Parse(File.ReadAllText(file))?[name] : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Deletes a receipt folder (after its prices were saved); other drafts are left alone.</summary>
    public void DeleteReceipt(string? id)
    {
        if (IsReceipt(id))
        {
            Delete(id!);
        }
    }
}
