using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DAOlicious.Domain.Tests;

/// <summary>
/// Every public static entry point of the domain rejects a null argument it does not declare as
/// nullable with an <see cref="ArgumentNullException"/> naming that parameter. Callers outside C#
/// nullability (JSON stores, reflection, the native app) would otherwise get a wrong verdict or a
/// <see cref="NullReferenceException"/> deep inside the rating, and the mutation run would not
/// notice a guard that went missing.
/// </summary>
public class NullGuardTests
{
    private static readonly NullabilityInfoContext Nullability = new();

    private static readonly IReadOnlyDictionary<string, (MethodBase Method, int Index)> Cases = BuildCases();

    public static TheoryData<string> GuardedParameters() => [.. Cases.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(GuardedParameters))]
    public void NullArgument_IsRejectedByName(string key)
    {
        var (method, index) = Cases[key];
        var parameters = method.GetParameters();
        var args = parameters.Select((p, i) => i == index ? null : Sample(p.ParameterType)).ToArray();

        var thrown = Record.Exception(() => Run(method, args));

        var guard = Assert.IsType<ArgumentNullException>(thrown, exactMatch: false);
        Assert.Equal(parameters[index].Name, guard.ParamName);
    }

    [Fact]
    public void TheCoreRatingRulesAreCovered()
    {
        Assert.Contains(Cases.Keys, k => k.StartsWith("VerdictRule.Evaluate(", StringComparison.Ordinal));
        Assert.Contains(Cases.Keys, k => k.StartsWith("TasteRule.", StringComparison.Ordinal));
        Assert.Contains(Cases.Keys, k => k.StartsWith("DiaryPatterns.", StringComparison.Ordinal));
    }

    private static void Run(MethodBase method, object?[] args)
    {
        try
        {
            var result = method.Invoke(null, args);
            // Lazy sequences only run their guards when enumerated.
            if (result is IEnumerable sequence and not string)
            {
                foreach (var _ in sequence)
                {
                }
            }
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            throw e.InnerException;
        }
    }

    private static Dictionary<string, (MethodBase, int)> BuildCases()
    {
        var cases = new Dictionary<string, (MethodBase, int)>(StringComparer.Ordinal);
        var types = typeof(VerdictRule).Assembly.GetExportedTypes()
            .Where(t => t is { IsAbstract: true, IsSealed: true } && !t.IsGenericTypeDefinition);
        foreach (var type in types)
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (method.IsGenericMethodDefinition || method.IsSpecialName)
                {
                    continue;
                }

                var parameters = method.GetParameters();
                if (!parameters.All(p => CanSample(p.ParameterType)))
                {
                    continue;
                }

                for (var i = 0; i < parameters.Length; i++)
                {
                    if (MustNotBeNull(parameters[i]))
                    {
                        var signature = string.Join(",", parameters.Select(p => p.ParameterType.Name));
                        cases[$"{type.Name}.{method.Name}({signature}) {parameters[i].Name}"] = (method, i);
                    }
                }
            }
        }

        return cases;
    }

    private static bool MustNotBeNull(ParameterInfo parameter) =>
        !parameter.ParameterType.IsValueType
        && !parameter.IsOut
        && !parameter.ParameterType.IsByRef
        && Nullability.Create(parameter).WriteState == NullabilityState.NotNull;

    private static bool CanSample(Type type) =>
        type.IsValueType || type == typeof(string) || type.IsArray || typeof(Delegate).IsAssignableFrom(type)
        || (type.IsInterface && Collection(type) is not null)
        || (type is { IsClass: true, IsAbstract: false });

    /// <summary>A harmless non-null value: guards only check for null, so its contents do not matter.</summary>
    private static object? Sample(Type type)
    {
        if (type.IsValueType)
        {
            return Activator.CreateInstance(type);
        }

        if (type == typeof(string))
        {
            return "";
        }

        if (type.IsArray)
        {
            return Array.CreateInstance(type.GetElementType()!, 0);
        }

        if (typeof(Delegate).IsAssignableFrom(type))
        {
            var invoke = type.GetMethod("Invoke")!;
            var inputs = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
            return Expression.Lambda(type, Expression.Default(invoke.ReturnType), inputs).Compile();
        }

        return type.IsInterface
            ? Activator.CreateInstance(Collection(type)!)
            : RuntimeHelpers.GetUninitializedObject(type);
    }

    /// <summary>An empty concrete collection for a collection interface, or null.</summary>
    private static Type? Collection(Type type)
    {
        if (!type.IsGenericType)
        {
            return null;
        }

        var definition = type.GetGenericTypeDefinition();
        Type? concrete = definition switch
        {
            _ when definition == typeof(IEnumerable<>) || definition == typeof(IReadOnlyList<>)
                || definition == typeof(IReadOnlyCollection<>) || definition == typeof(IList<>)
                || definition == typeof(ICollection<>) => typeof(List<>),
            _ when definition == typeof(ISet<>) || definition == typeof(IReadOnlySet<>) => typeof(HashSet<>),
            _ when definition == typeof(IReadOnlyDictionary<,>) || definition == typeof(IDictionary<,>) => typeof(Dictionary<,>),
            _ => null,
        };
        return concrete?.MakeGenericType(type.GetGenericArguments());
    }
}
