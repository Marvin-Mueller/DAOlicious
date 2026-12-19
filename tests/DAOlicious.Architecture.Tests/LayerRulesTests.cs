using System.Reflection;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Knowledge;
using DAOlicious.Web.Security;
using NetArchTest.Rules;

namespace DAOlicious.Architecture.Tests;

/// <summary>
/// Executable architecture rules (docs/architecture.md, ADR 0001). They keep the
/// cut "ingest is expensive and offline, runtime is cheap and read-only" from
/// eroding: the runtime projects must not reach the knowledge base or the scorer,
/// and the domain stays free of infrastructure.
/// </summary>
public sealed class LayerRulesTests
{
    private static readonly Assembly DomainAssembly = typeof(VerdictRule).Assembly;
    private static readonly Assembly KnowledgeAssembly = typeof(SubstitutionRepository).Assembly;
    private static readonly Assembly DataAssembly = typeof(SqliteRecipeQuery).Assembly;
    private static readonly Assembly WebAssembly = typeof(SiteCredentials).Assembly;
    private static readonly Assembly RuntimeAssembly = typeof(RecipeEvaluation).Assembly;
    private static readonly Assembly UiAssembly = typeof(DAOlicious.Web.Localization.Texts).Assembly;

    private static void AssertNoDependency(Assembly assembly, params string[] forbidden)
    {
        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        var offenders = result.FailingTypeNames ?? [];
        Assert.True(
            result.IsSuccessful,
            $"{assembly.GetName().Name} hängt verbotenerweise ab von {string.Join(", ", forbidden)}: "
            + string.Join(", ", offenders));
    }

    [Fact]
    public void DomainIsFreeOfInfrastructure() =>
        AssertNoDependency(
            DomainAssembly,
            "DAOlicious.Knowledge",
            "DAOlicious.Data",
            "DAOlicious.Web",
            "Microsoft.Data.Sqlite",
            "Microsoft.AspNetCore",
            "System.Net.Http",
            "System.IO.File",
            "System.Diagnostics.Process");

    [Fact]
    public void KnowledgeDependsOnlyOnDomain() =>
        AssertNoDependency(
            KnowledgeAssembly,
            "DAOlicious.Data",
            "DAOlicious.Web",
            "Microsoft.Data.Sqlite",
            "Microsoft.AspNetCore",
            "System.Net.Http");

    [Fact]
    public void RuntimeReadPathDoesNotScoreOrLookUpKnowledge() =>
        AssertNoDependency(
            DataAssembly,
            "DAOlicious.Knowledge",
            "DAOlicious.Web",
            "DAOlicious.Domain.RecipeScorer",
            "System.Net.Http");

    /// <summary>
    /// The runtime library runs on the server and in the native app (ADR 0072): pure, no
    /// storage, no network, no knowledge base, no scorer.
    /// </summary>
    [Fact]
    public void RuntimeLibraryIsPure()
    {
        AssertReferencesOnly(RuntimeAssembly, "DAOlicious.Domain");
        AssertNoDependency(
            RuntimeAssembly,
            "DAOlicious.Knowledge",
            "DAOlicious.Domain.RecipeScorer",
            "Microsoft.Data.Sqlite",
            "Microsoft.AspNetCore",
            "System.Net.Http",
            "System.IO.File",
            "System.Diagnostics.Process");
    }

    /// <summary>
    /// The shared components run in the web app and in the native app's web view (ADR 0084):
    /// components only, no storage, no ASP.NET Core hosting, no HTTP, no knowledge base.
    /// </summary>
    [Fact]
    public void SharedUiDependsOnlyOnDomainRuntimeAndComponents()
    {
        AssertReferencesOnly(UiAssembly, "DAOlicious.Domain", "DAOlicious.Runtime");
        AssertNoDependency(
            UiAssembly,
            "DAOlicious.Knowledge",
            "DAOlicious.Domain.RecipeScorer",
            "Microsoft.Data.Sqlite",
            "Microsoft.AspNetCore.Http",
            "Microsoft.AspNetCore.Hosting",
            "Microsoft.AspNetCore.Builder",
            "Microsoft.AspNetCore.Routing",
            "Microsoft.AspNetCore.Mvc",
            "Microsoft.Extensions.Configuration",
            "System.Net.Http",
            "System.IO.File",
            "System.Diagnostics.Process");
    }

    /// <summary>
    /// The moved types keep their <c>DAOlicious.Data</c> and <c>DAOlicious.Web</c> namespaces
    /// (ADR 0072, ADR 0084), so the boundary is the assembly: of this project's own assemblies,
    /// only the allowed ones may be referenced.
    /// </summary>
    private static void AssertReferencesOnly(Assembly assembly, params string[] allowed)
    {
        var own = assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => n.StartsWith("DAOlicious.", StringComparison.Ordinal))
            .Except(allowed)
            .ToList();
        Assert.True(own.Count == 0, $"{assembly.GetName().Name} references {string.Join(", ", own)}");
    }

    [Fact]
    public void WebDoesNotScoreOrLookUpKnowledge() =>
        AssertNoDependency(
            WebAssembly,
            "DAOlicious.Knowledge",
            "DAOlicious.Domain.RecipeScorer");

    /// <summary>
    /// Known debt, listed in docs/automation/ideas.md: Home.razor catches
    /// SqliteException instead of a storage-neutral exception from DAOlicious.Data.
    /// Remove the entry once fixed; never add new ones.
    /// </summary>
    private static readonly string[] KnownSqliteLeaks = ["DAOlicious.Web.Components.Pages.Home"];

    [Fact]
    public void WebDoesNotAccessSqliteDirectlyOutsideHealthCheck()
    {
        var result = Types.InAssembly(WebAssembly)
            .That()
            .DoNotResideInNamespace("DAOlicious.Web.Health")
            .ShouldNot()
            .HaveDependencyOn("Microsoft.Data.Sqlite")
            .GetResult();

        var offenders = (result.FailingTypeNames ?? []).Except(KnownSqliteLeaks).ToList();
        Assert.True(
            offenders.Count == 0,
            "Web reads the DB only through IRecipeQuery (DAOlicious.Data): " + string.Join(", ", offenders));
    }
}
