using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Tests for SighiProfileRepository.
///
/// Fixture strategy: small controlled test JSON fixtures instead of the real sighi-cache.json.
/// Rationale: testing against the real file makes tests brittle to data edits
/// (data changes on each ingest run, every SIGHI revision breaks tests).
/// A controlled fixture is deterministic and shows exactly what is being tested.
/// Exception: path resolution and EmbeddedResource loading are verified via the real path
/// in a separate test to validate integration.
/// </summary>
public class SighiProfileRepositoryTests
{
    // -----------------------------------------------------------------------
    // Test fixtures (small controlled JSON strings)
    // -----------------------------------------------------------------------

    /// <summary>
    /// Minimal SIGHI fixture: tomato (Avoid + HistamineLiberator + HighHistamineContent),
    /// fresh fish (WellTolerated, FreshnessDependent), Salami (Avoid),
    /// bekannte-histamin-zutat (a known histamine ingredient, WellTolerated),
    /// hüttenkäse (for umlaut-folding test: ü→ue, ä→ae).
    /// </summary>
    private const string SighiFixtureJson = """
        [
          {
            "name": "Tomate",
            "canonical_name": "tomate",
            "category": "VegetablesMushrooms",
            "class": "Avoid",
            "mechanisms": ["HighHistamineContent", "HistamineLiberator"],
            "freshness_dependent": false
          },
          {
            "name": "Fangfrischer Fisch",
            "canonical_name": "fangfrischer fisch",
            "category": "Fish",
            "class": "WellTolerated",
            "mechanisms": [],
            "freshness_dependent": true
          },
          {
            "name": "Salami",
            "canonical_name": "salami",
            "category": "MeatEggs",
            "class": "Avoid",
            "mechanisms": ["HighHistamineContent"],
            "freshness_dependent": false
          },
          {
            "name": "Bekannte Histamin-Zutat",
            "canonical_name": "bekannte histamin-zutat",
            "category": "General",
            "class": "WellTolerated",
            "mechanisms": [],
            "freshness_dependent": false
          },
          {
            "name": "Hüttenkäse",
            "canonical_name": "hüttenkäse",
            "category": "Dairy",
            "class": "Uncertain",
            "mechanisms": [],
            "freshness_dependent": false
          }
        ]
        """;

    /// <summary>
    /// Lactose fixture: sahne (cream, High), parmesan (Low), hafermilch (oat milk, None).
    /// Deliberately NO entry for 'tomate' (vegetable → None by default).
    /// </summary>
    private const string LactoseFixtureJson = """
        [
          { "canonicalName": "sahne", "load": "High" },
          { "canonicalName": "parmesan", "load": "Low" },
          { "canonicalName": "hafermilch", "load": "None" }
        ]
        """;

    private readonly SighiProfileRepository _sut =
        SighiProfileRepository.LoadFromJsonStrings(SighiFixtureJson, LactoseFixtureJson);

    // -----------------------------------------------------------------------
    // Tomato: Avoid + HighHistamineContent | HistamineLiberator
    // -----------------------------------------------------------------------

    [Fact]
    public void Tomato_Returns_Avoid_With_HistamineLiberator_And_HighHistamineContent()
    {
        var profile = _sut.LookupProfile("tomate");

        Assert.NotNull(profile);
        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
        Assert.True(profile.Histamine.Mechanisms.HasFlag(HistamineMechanisms.HighHistamineContent));
        Assert.True(profile.Histamine.Mechanisms.HasFlag(HistamineMechanisms.HistamineLiberator));
        Assert.False(profile.Histamine.FreshnessDependent);
    }

    // -----------------------------------------------------------------------
    // Fresh-caught fish ("fangfrischer fisch"): WellTolerated + FreshnessDependent = true
    // -----------------------------------------------------------------------

    [Fact]
    public void FreshCaughtFish_Returns_WellTolerated_FreshnessDependentTrue()
    {
        var profile = _sut.LookupProfile("fangfrischer fisch");

        Assert.NotNull(profile);
        Assert.Equal(ToleranceClass.WellTolerated, profile.Histamine.Class);
        Assert.True(profile.Histamine.FreshnessDependent);
        Assert.Equal(HistamineMechanisms.None, profile.Histamine.Mechanisms);
    }

    // -----------------------------------------------------------------------
    // Salami: Avoid
    // -----------------------------------------------------------------------

    [Fact]
    public void Salami_Returns_Avoid()
    {
        var profile = _sut.LookupProfile("salami");

        Assert.NotNull(profile);
        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
    }

    // -----------------------------------------------------------------------
    // Cream ("sahne"): LactoseLoad.High (even if histamine unknown → profile NOT null)
    // -----------------------------------------------------------------------

    [Fact]
    public void Cream_Returns_NonNull_Profile_With_LactoseHigh()
    {
        // "sahne" is NOT in the histamine fixture → no histamine cache hit
        // But it IS in the lactose table → profile must be returned
        var profile = _sut.LookupProfile("sahne");

        Assert.NotNull(profile);
        Assert.Equal(LactoseLoad.High, profile.Lactose.Load);
        // Histamine default for unknown ingredient: WellTolerated, None, false
        Assert.Equal(ToleranceClass.WellTolerated, profile.Histamine.Class);
        Assert.Equal(HistamineMechanisms.None, profile.Histamine.Mechanisms);
        Assert.False(profile.Histamine.FreshnessDependent);
    }

    // -----------------------------------------------------------------------
    // Synonym: "rahm" → same as "sahne" (LactoseLoad.High)
    // -----------------------------------------------------------------------

    [Fact]
    public void SwissCreamSynonym_Returns_Same_As_Cream()
    {
        var swissCream = _sut.LookupProfile("rahm");
        var cream = _sut.LookupProfile("sahne");

        Assert.NotNull(swissCream);
        Assert.NotNull(cream);
        Assert.Equal(cream.Lactose.Load, swissCream.Lactose.Load);
        Assert.Equal(cream.Histamine.Class, swissCream.Histamine.Class);
    }

    // -----------------------------------------------------------------------
    // Completely unknown ingredient → null
    // -----------------------------------------------------------------------

    [Fact]
    public void TotallyUnknownIngredient_Returns_Null()
    {
        var profile = _sut.LookupProfile("xyzfantasie");

        Assert.Null(profile);
    }

    // -----------------------------------------------------------------------
    // DisplayName: known entry → name from cache
    // -----------------------------------------------------------------------

    [Fact]
    public void DisplayName_KnownEntry_Returns_CacheName()
    {
        var name = _sut.DisplayName("tomate");

        Assert.Equal("Tomate", name);
    }

    // -----------------------------------------------------------------------
    // DisplayName: unknown entry → fallback (capitalised)
    // -----------------------------------------------------------------------

    [Fact]
    public void DisplayName_UnknownEntry_Returns_CapitalizedFallback()
    {
        var name = _sut.DisplayName("xyzfantasie");

        // Must return some non-empty string
        Assert.False(string.IsNullOrWhiteSpace(name));
        // Must not be lowercase
        Assert.NotEqual("xyzfantasie", name);
    }

    // -----------------------------------------------------------------------
    // Normalisation: case and whitespace
    // -----------------------------------------------------------------------

    [Fact]
    public void LookupProfile_IsCaseAndWhitespaceInsensitive()
    {
        var lower = _sut.LookupProfile("tomate");
        var upper = _sut.LookupProfile("  TOMATE  ");

        Assert.NotNull(lower);
        Assert.NotNull(upper);
        Assert.Equal(lower.Histamine.Class, upper.Histamine.Class);
    }

    // -----------------------------------------------------------------------
    // Invalid enum value in SIGHI fixture → exception on load (fail fast)
    // -----------------------------------------------------------------------

    [Fact]
    public void InvalidClassEnumInSighiJson_ThrowsOnLoad()
    {
        const string badSighiJson = """
            [
              {
                "name": "Test",
                "canonical_name": "test",
                "category": "General",
                "class": "UNGÜLTIG_KLASSE",
                "mechanisms": [],
                "freshness_dependent": false
              }
            ]
            """;

        _ = Assert.Throws<InvalidOperationException>(() =>
            SighiProfileRepository.LoadFromJsonStrings(badSighiJson, LactoseFixtureJson));
    }

    [Fact]
    public void InvalidMechanismEnumInSighiJson_ThrowsOnLoad()
    {
        const string badMechanismJson = """
            [
              {
                "name": "Test",
                "canonical_name": "test",
                "category": "General",
                "class": "Avoid",
                "mechanisms": ["UNGÜLTIGER_MECHANISMUS"],
                "freshness_dependent": false
              }
            ]
            """;

        _ = Assert.Throws<InvalidOperationException>(() =>
            SighiProfileRepository.LoadFromJsonStrings(badMechanismJson, LactoseFixtureJson));
    }

    // -----------------------------------------------------------------------
    // Umlaut folding: ae/oe/ue form finds umlaut entries
    // -----------------------------------------------------------------------

    [Fact]
    public void UmlautFolding_FoldedSpelling_Returns_Same_Profile_As_UmlautForm()
    {
        // "hüttenkäse" is in the SIGHI index with a umlaut key.
        // "huettenkaese" (ü→ue, ä→ae) must return the same profile.
        var byUmlaut = _sut.LookupProfile("hüttenkäse");
        var byFolded = _sut.LookupProfile("huettenkaese");

        Assert.NotNull(byUmlaut);
        Assert.NotNull(byFolded);
        Assert.Equal(byUmlaut.Histamine.Class, byFolded.Histamine.Class);
        Assert.Equal(byUmlaut.Histamine.Mechanisms, byFolded.Histamine.Mechanisms);
    }

    [Fact]
    public void UmlautFolding_ExactMatchTakesPrecedence()
    {
        // "tomate" is exactly in the index — umlaut logic must not alter it
        var direct = _sut.LookupProfile("tomate");
        Assert.NotNull(direct);
        Assert.Equal(ToleranceClass.Avoid, direct.Histamine.Class);
    }

    [Fact]
    public void UmlautFolding_UnknownFoldedForm_ReturnsNull()
    {
        // "xyzfantasie" exists neither exactly nor umlaut-folded
        var result = _sut.LookupProfile("xyzfantasie");
        Assert.Null(result);
    }

    // -----------------------------------------------------------------------
    // Integration: load real sighi-cache.json via path
    // This test validates the path-based factory call against real data.
    // Deliberately data-agnostic (checks only non-null and structure)
    // so data edits do not break it.
    // -----------------------------------------------------------------------

    [Fact]
    public void LoadFromFiles_RealData_Tomato_IsAvoid()
    {
        // Determine repo root relative to assembly output (robust for CI and local)
        var assemblyDir = Path.GetDirectoryName(
            System.Reflection.Assembly.GetExecutingAssembly().Location)!;
        // Output is in: tests/DAOlicious.Knowledge.Tests/bin/Debug/net11.0/
        var repoRoot = Path.GetFullPath(Path.Combine(assemblyDir, "..", "..", "..", "..", ".."));
        var sighiPath = Path.Combine(repoRoot, "data", "sighi-cache.json");
        var lactosePath = Path.Combine(repoRoot, "src", "DAOlicious.Knowledge", "data", "lactose.json");

        // Skip if files do not exist (e.g. gitignored sighi-cache.json absent in CI)
        if (!File.Exists(sighiPath) || !File.Exists(lactosePath))
        {
            return;
        }

        var repo = SighiProfileRepository.LoadFromFiles(sighiPath, lactosePath);

        var tomato = repo.LookupProfile("tomate");
        Assert.NotNull(tomato);
        Assert.Equal(ToleranceClass.Avoid, tomato.Histamine.Class);
    }
}
