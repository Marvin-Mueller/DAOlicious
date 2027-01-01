using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Import;

/// <summary>
/// Several things in one upload or one picture (ADR 0095): each gets a scan of its own, so it is read,
/// checked and corrected like any other. The scan they came with lists them.
/// </summary>
public sealed partial class DraftStore
{
    private const string ThingsFile = "things.txt";
    private const string ThingOfFile = "thing-of.txt";

    /// <summary>What else the picture shows; the readers leave that out (<c>draft_media.py</c>).</summary>
    private const string BesideFile = "beside.txt";

    /// <summary>What a split scan hands on to each of its things: whom it is for.</summary>
    private static readonly string[] WhomFiles = ["language.txt", "person.txt", ShopsMark, ByFile];

    private sealed record ScanThing(
        [property: JsonPropertyName("kind")] string? Kind,
        [property: JsonPropertyName("sure")] bool Sure,
        [property: JsonPropertyName("foods")] IReadOnlyList<ScannedFood>? Foods,
        [property: JsonPropertyName("photos")] IReadOnlyList<int>? Photos);

    /// <summary>The things that came with a scan, itself first; empty when it shows one thing only.</summary>
    public IReadOnlyList<string> ThingsOf(string? id) =>
        IsScan(id) && ReadText(Path.Combine(FolderOf(id!), ThingsFile)) is { } others
            ? [.. Names(others).Prepend(id!).Where(thing => IsScan(thing) && ScanJoined(thing) is null)]
            : [];

    /// <summary>True when the picture a reader got also shows something else, so a line may belong to that.</summary>
    public bool IsBeside(string draft) => File.Exists(Path.Combine(FolderOf(draft), BesideFile));

    /// <summary>The scan that lists this one among its things, or null when it stands alone.</summary>
    public string? ThingsBehind(string? id)
    {
        var first = IsScan(id) ? ReadLine(id!, ThingOfFile) ?? id : null;
        return ThingsOf(first).Count > 0 ? first : null;
    }

    /// <summary>
    /// Gives every further thing the ingest named a scan of its own, with its photos, lists them and
    /// returns those that have no reader yet. Recognised a second time, the scan is not split again.
    /// </summary>
    public async Task<IReadOnlyList<string>> SplitScanAsync(string id, CancellationToken ct)
    {
        if (ThingsOf(id) is { Count: > 0 } split)
        {
            return [.. split.Where(thing => thing != id && ScanTargetOf(thing) is null && !IsStock(thing))];
        }

        if (!IsScan(id) || ReadPlateFile<ScanFile>(id, "scan.json") is not { Version: 1, Also.Count: > 0 } found)
        {
            return [];
        }

        var pages = ScanPages(id).ToList();
        IReadOnlyList<ScanThing> things = [new(found.Kind, found.Sure, found.Foods, found.Photos), .. found.Also];
        var ids = new List<string>();
        foreach (var thing in things.Skip(1))
        {
            // Each is read on its own, so each counts; what was photographed already is never refused.
            _ = CountRescan();
            ids.Add(await CreateThingAsync(id, thing, PagesOf(thing, pages), ct).ConfigureAwait(false));
        }

        // Listed before a photo leaves the first scan: after a restart in between none of them is lost.
        SetThings(id, ids);
        for (var i = 0; i < things.Count; i++)
        {
            NoteBeside(i == 0 ? id : ids[i - 1], things[i], things);
        }

        KeepPages(pages, PagesOf(things[0], pages));
        return ids;
    }

    private void SetThings(string id, IEnumerable<string> others) =>
        _ = WriteWhole(Path.Combine(FolderOf(id), ThingsFile), string.Join('\n', others));

    private static string[] Names(string lines) => lines.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// The scan <paramref name="id"/> became a page of <paramref name="scan"/>: what else its picture
    /// showed is listed there from now on, and the reader of all the pages is told about it.
    /// </summary>
    private void HandOnThings(string id, string scan)
    {
        if (ReadText(Path.Combine(FolderOf(id), ThingsFile)) is not { } lines)
        {
            return;
        }

        var first = ThingsBehind(scan) ?? scan;
        var others = Names(lines);
        SetThings(first, Names(ReadText(Path.Combine(FolderOf(first), ThingsFile)) ?? "").Union(others, StringComparer.Ordinal));
        foreach (var thing in others.Append(id).Where(IsScan))
        {
            File.WriteAllText(Path.Combine(FolderOf(thing), ThingOfFile), first);
        }

        if (ReadLine(id, BesideFile) is { } beside)
        {
            var kinds = (ReadLine(scan, BesideFile)?.Split(' ') ?? []).Union(beside.Split(' '), StringComparer.Ordinal);
            File.WriteAllText(Path.Combine(FolderOf(scan), BesideFile), string.Join(' ', kinds));
        }
    }

    private async Task<string> CreateThingAsync(string first, ScanThing thing, IReadOnlyList<string> pages, CancellationToken ct)
    {
        var files = pages.Select(static p => new DraftFile(Path.GetFileName(p), null, File.OpenRead(p))).ToList();
        try
        {
            var id = await CreateAsync(files, text: null, url: null, ct).ConfigureAwait(false);
            var dir = FolderOf(id);
            foreach (var name in WhomFiles.Where(name => File.Exists(Path.Combine(FolderOf(first), name))))
            {
                File.Copy(Path.Combine(FolderOf(first), name), Path.Combine(dir, name));
            }

            await File.WriteAllTextAsync(Path.Combine(dir, ThingOfFile), first, ct).ConfigureAwait(false);
            await File.WriteAllTextAsync(
                Path.Combine(dir, "scan.json"), JsonSerializer.Serialize(new ScanFile(1, thing.Kind, thing.Sure, thing.Foods)), ct).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(dir, "kind.txt"), ScanMark, ct).ConfigureAwait(false);
            return id;
        }
        finally
        {
            foreach (var file in files)
            {
                await file.Content.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private void NoteBeside(string id, ScanThing thing, IReadOnlyList<ScanThing> things)
    {
        var beside = things.Where(t => t != thing && (t.Photos ?? []).Intersect(thing.Photos ?? []).Any()).Select(static t => t.Kind).Distinct().ToList();
        if (beside.Count > 0)
        {
            File.WriteAllText(Path.Combine(FolderOf(id), BesideFile), string.Join(' ', beside));
        }
    }

    /// <summary>Tells the reader of <paramref name="kind"/> what else is in the picture, but never that its own kind is somebody else's.</summary>
    private void HandOnBeside(string scan, string draft, ScanKind kind)
    {
        var beside = ReadLine(scan, BesideFile)?.Split(' ').Where(k => !string.Equals(k, kind.ToString(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (beside is { Count: > 0 })
        {
            File.WriteAllText(Path.Combine(FolderOf(draft), BesideFile), string.Join(' ', beside));
        }
    }

    private static List<string> PagesOf(ScanThing thing, List<string> pages) =>
        [.. (thing.Photos ?? []).Where(n => n >= 1 && n <= pages.Count).Select(n => pages[n - 1])];

    /// <summary>Drops the photos of the other things and counts the rest from one again, as <see cref="JoinPages"/> expects.</summary>
    private static void KeepPages(List<string> pages, List<string> own)
    {
        pages.Except(own, StringComparer.Ordinal).ToList().ForEach(File.Delete);
        for (var i = 0; i < own.Count; i++)
        {
            var place = Path.Combine(Path.GetDirectoryName(own[i])!, $"{i + 1:D2}{Path.GetExtension(own[i])}");
            if (!string.Equals(place, own[i], StringComparison.Ordinal))
            {
                File.Move(own[i], place);
            }
        }
    }
}
