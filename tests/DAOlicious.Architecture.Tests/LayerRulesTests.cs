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
