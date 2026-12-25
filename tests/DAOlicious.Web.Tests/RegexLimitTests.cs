using System.Reflection;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

public class RegexLimitTests
{
    private const BindingFlags AnyMethod =
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>A tight limit turns a pause of the machine into a failed page, whatever the text.</summary>
    [Fact]
    public void NoPatternOfThePagesCanTimeOutBecauseTheMachinePauses()
    {
        Assembly[] runtime =
        [
            typeof(StepTimers).Assembly, typeof(Program).Assembly, typeof(Portions).Assembly,
            typeof(RecipeFilter).Assembly, typeof(Verdict).Assembly,
        ];
        var patterns = runtime.Distinct()
            .SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetMethods(AnyMethod))
            .Select(m => (Method: m, Pattern: m.GetCustomAttribute<GeneratedRegexAttribute>()))
            .Where(p => p.Pattern is not null)
            .ToList();

        Assert.NotEmpty(patterns);
        Assert.Empty(patterns
            .Where(p => p.Pattern!.MatchTimeoutMilliseconds is not (Timeout.Infinite or 0) and < 5000)
            .Select(p => $"{p.Method.DeclaringType!.Name}.{p.Method.Name}: {p.Pattern!.MatchTimeoutMilliseconds} ms"));
    }
}
