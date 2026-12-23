using System.Numerics;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Substitute gaps visible (core source C3): every knowledge-base entry that carries a trait
/// or a high lactose load either has a substitute that fixes it, or is listed in
/// <c>Golden/substitute-gaps.txt</c> with a reason. A new entry without a swap fails here
/// instead of going unnoticed, and a closed gap must leave the list, so the list stays true.
/// </summary>
public class SubstituteGapTests
{
    private const string LactoseGap = "Lactose";

    private static readonly string RepoRoot =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static readonly string LactosePath =
        Path.Combine(RepoRoot, "src", "DAOlicious.Knowledge", "data", "lactose.json");

    /// <summary>
    /// Always the demo excerpt: traits and lactose do not depend on the SIGHI list, and the
    /// result must not differ between public CI and a cloud session with the full list.
    /// </summary>
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromFiles(Path.Combine(RepoRoot, "data", "sighi-demo.json"), LactosePath));

    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();

    private static readonly FoodTraits[] SingleTraits =
        [.. Enum.GetValues<FoodTraits>().Where(t => BitOperations.PopCount((ulong)t) == 1)];

    private static readonly Lazy<GapList> Listed = new(GapList.Load);

    /// <summary>Found once for all tests here: rating every entry takes about 20 seconds.</summary>
    private static readonly Lazy<HashSet<string>> ActualGaps = new(FindGaps);

    [Fact]
    public void EveryGap_IsListedWithAReason()
    {
        var missing = ActualGaps.Value.Except(Listed.Value.Gaps).Order(StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0,
            "These entries have no substitute that fixes the trait. Add a swap to substitutions.json or "
            + "the traits.json alternatives, or list the gap with a reason in Golden/substitute-gaps.txt:\n"
            + string.Join('\n', missing));
    }

    [Fact]
    public void EveryListedGap_IsStillAGap()
    {
        var closed = Listed.Value.Gaps.Except(ActualGaps.Value).Order(StringComparer.Ordinal).ToList();

        Assert.True(closed.Count == 0,
            "These gaps are closed now (a substitute fixes them, or the entry changed). "
            + "Remove them from Golden/substitute-gaps.txt:\n" + string.Join('\n', closed));
    }

    [Fact]
    public void GapList_IsWellFormed()
    {
        Assert.Empty(Listed.Value.Problems);
    }

    /// <summary>A gap the test must find, so the check itself cannot go blind.</summary>
    [Theory]
    [InlineData("Fish lachs")]
    [InlineData("Egg spiegelei")]
    public void KnownGap_IsFound(string gap)
    {
        Assert.Contains(gap, ActualGaps.Value);
    }

    /// <summary>Entries with a swap for the trait are not gaps.</summary>
    [Theory]
    [InlineData("Gluten mehl")]
    [InlineData("Lactose milch")]
    public void CoveredEntry_IsNoGap(string gap)
    {
        Assert.DoesNotContain(gap, ActualGaps.Value);
    }

    private static IReadOnlyList<Substitution> SubstitutesOf(string name) =>
        [.. Enum.GetValues<CookingContext>()
            .SelectMany(c => Kb.FindAll(name, name, c))
            .Where(s => !s.LabelCheck && s.Fixes is not null)];

    private static HashSet<string> FindGaps()
    {
        var gaps = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in Traits.Entries.Where(e => e.Contains != FoodTraits.None).DistinctBy(e => e.Key))
        {
            // A cooked form of the same food fixes the kinds cooking removes (for who takes them cooked).
            var fixedTraits = SubstitutesOf(entry.Key).Aggregate(FoodTraits.None,
                (all, s) => all | s.Fixes!.RemovedTraits | (s.Fixes.Cooks ? entry.HeatLabile : FoodTraits.None));
            foreach (var trait in SingleTraits.Where(t => entry.Contains.HasFlag(t) && !fixedTraits.HasFlag(t)))
            {
                _ = gaps.Add($"{trait} {entry.Key}");
            }
        }

        foreach (var name in LactoseNames())
        {
            if (Kb.LookupProfile(name, name)?.Lactose.Load == LactoseLoad.High
                && !SubstitutesOf(name).Any(s => s.Fixes!.Lactose))
            {
                _ = gaps.Add($"{LactoseGap} {name}");
            }
        }

        return gaps;
    }

    private static IEnumerable<string> LactoseNames()
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var doc = JsonDocument.Parse(File.ReadAllText(LactosePath), options);
        var curated = doc.RootElement.EnumerateArray().Select(e => e.GetProperty("canonicalName").GetString()!).ToList();
        return curated.Concat(Traits.Entries.Where(e => e.Lactose is not null).Select(e => e.Key)).Distinct(StringComparer.Ordinal);
    }

    /// <summary>The parsed allow-list: gap lines and the format problems found on the way.</summary>
    private sealed record GapList(HashSet<string> Gaps, List<string> Problems)
    {
        public static GapList Load()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Golden", "substitute-gaps.txt");
            var gaps = new HashSet<string>(StringComparer.Ordinal);
            var problems = new List<string>();
            var inSection = false;
            var number = 0;
            foreach (var raw in File.ReadLines(path))
            {
                number++;
                var line = raw.Trim();
                if (line.Length == 0 || (line.StartsWith('#', StringComparison.Ordinal) && !line.StartsWith("##", StringComparison.Ordinal)))
                {
                    continue;
                }

                if (line.StartsWith("##", StringComparison.Ordinal))
                {
                    inSection = IsSectionHeader(line);
                    if (!inSection)
                    {
                        problems.Add($"line {number}: section needs \"## deliberate: <reason>\" or \"## open: <reason>\"");
                    }

                    continue;
                }

                var space = line.IndexOf(' ', StringComparison.Ordinal);
                var trait = space < 0 ? line : line[..space];
                if (!inSection)
                {
                    problems.Add($"line {number}: gap outside a section with a reason");
                }

                if (space < 0 || (trait != LactoseGap && !Enum.TryParse<FoodTraits>(trait, out _)))
                {
                    problems.Add($"line {number}: expected \"<Trait> <key>\", got \"{line}\"");
                }

                if (!gaps.Add(line))
                {
                    problems.Add($"line {number}: listed twice: {line}");
                }
            }

            return new GapList(gaps, problems);
        }

        private static bool IsSectionHeader(string line)
        {
            foreach (var kind in (string[])["## deliberate:", "## open:"])
            {
                if (line.StartsWith(kind, StringComparison.Ordinal) && line[kind.Length..].Trim().Length > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
