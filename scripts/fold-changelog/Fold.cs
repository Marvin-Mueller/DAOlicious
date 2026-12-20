#:project ../../src/DAOlicious.Web/DAOlicious.Web.csproj
// Folds released changelog.d fragments into CHANGELOG.md and Locales/changelog/{de,es}.md
// with the app's own ChangelogFragment.Merge, so the in-app News stays exactly the same.
// Run through scripts/fold-changelog.sh, which passes the release times from git.
using System.Globalization;
using DAOlicious.Web.News;

var (repo, releasedFile, cutoff) = (args[0], args[1], DateOnly.Parse(args[2], CultureInfo.InvariantCulture));
var released = File.ReadAllLines(releasedFile)
    .Select(l => l.Split(' ', 2))
    .Where(p => p.Length == 2)
    .ToDictionary(p => p[0], p => DateTimeOffset.Parse(p[1], CultureInfo.InvariantCulture), StringComparer.Ordinal);
var dir = Path.Combine(repo, "changelog.d");
var fragments = Directory.GetFiles(dir, "*.md")
    .Select(f => Path.GetFileNameWithoutExtension(f))
    .Where(n => n != "README")
    .Order(StringComparer.Ordinal)
    .Select(n => ChangelogFragment.Parse(n, File.ReadAllText(Path.Combine(dir, n + ".md")), released.TryGetValue(n, out var at) ? at : null))
    .Where(f => f.Released is { } r && DateOnly.FromDateTime(r.UtcDateTime) < cutoff)
    .ToList();

var changelogs = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["en"] = "CHANGELOG.md",
    ["de"] = "src/DAOlicious.Web/Locales/changelog/de.md",
    ["es"] = "src/DAOlicious.Web/Locales/changelog/es.md",
};
foreach (var (code, file) in changelogs)
{
    var path = Path.Combine(repo, file);
    var merged = ChangelogFragment.Merge(File.ReadAllText(path), code, fragments, cutoff);
    File.WriteAllText(path, merged.TrimEnd('\n') + "\n");
}

foreach (var f in fragments)
{
    File.Delete(Path.Combine(dir, f.Name + ".md"));
}

Console.WriteLine($"Folded {fragments.Count} fragments released before {cutoff:yyyy-MM-dd}.");
