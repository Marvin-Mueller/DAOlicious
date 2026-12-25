using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>The scorer starts anew for every import on a server with 461 MB (ADR 0003).</summary>
public sealed class RegexMemoryTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    /// <summary>The first regex with this option adds 10 MB to every start. A loop protects against backtracking too.</summary>
    [Fact]
    public void NoRegex_UsesTheNonBacktrackingEngine()
    {
        const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var regexes = typeof(TraitMatcher).Assembly.GetTypes()
            .Where(type => !type.ContainsGenericParameters)
            .SelectMany(type => type.GetFields(AnyStatic))
            .Where(field => typeof(Regex).IsAssignableFrom(field.FieldType))
            .Select(field =>
            {
                RuntimeHelpers.RunClassConstructor(field.DeclaringType!.TypeHandle);
                return (Name: $"{field.DeclaringType.Name}.{field.Name}", Regex: (Regex)field.GetValue(null)!);
            })
            .ToList();

        Assert.NotEmpty(regexes);
        Assert.Empty(regexes.Where(r => r.Regex.Options.HasFlag(RegexOptions.NonBacktracking)).Select(r => r.Name));
    }

    [Theory]
    [InlineData("Mangokonfitüre", false)]
    [InlineData("Wildheidelbeerkonfitüre", false)]
    [InlineData("Feigenmangokonfitüre", false)]
    [InlineData("Mangoxkonfitüre", true)]
    [InlineData("Wildkonfitüre", true)]
    public void Jam_MayHoldPeach_UnlessItsNameIsAChainOfOtherFruit(string name, bool open) =>
        Assert.Equal(open, Matcher.Match(name, name).MayContain.HasFlag(FoodTraits.LtpFoods));

    /// <summary>Imported lines are foreign text and may be of any length.</summary>
    [Fact]
    public void ALongChainOfFruit_IsReadQuickly()
    {
        var name = string.Concat(Enumerable.Repeat("mangonmango", 200)) + "xkonfitüre";
        var watch = Stopwatch.StartNew();

        Assert.True(Matcher.Match(name, name).MayContain.HasFlag(FoodTraits.LtpFoods));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"took {watch.Elapsed}");
    }
}
