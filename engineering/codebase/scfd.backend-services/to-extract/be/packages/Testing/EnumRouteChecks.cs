using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Checks the routes a routed enum declares and the format it holds them to.</summary>
public static class EnumRouteChecks
{
    /// <summary>Checks that the enum declares a route pattern that is a regular expression.</summary>
    /// <typeparam name="TEnum">The routed enum.</typeparam>
    /// <returns>One failure when the enum declares no pattern, or one that does not compile.</returns>
    public static IReadOnlyList<string> PatternDeclared<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(PatternFailures<TEnum>);
    }

    /// <summary>Checks that every declared route matches the enum's <see cref="EnumRoutePatternAttribute"/>.</summary>
    /// <typeparam name="TEnum">The routed enum.</typeparam>
    /// <returns>One failure per route that breaks the pattern, in member order; none without a usable pattern.</returns>
    public static IReadOnlyList<string> RoutesMatchPattern<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(MatchFailures<TEnum>);
    }

    /// <summary>Checks that no two members declare the same route, compared as written.</summary>
    /// <typeparam name="TEnum">The routed enum.</typeparam>
    /// <returns>One failure per route that several members declare, naming them.</returns>
    public static IReadOnlyList<string> RoutesUnique<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(UniqueFailures<TEnum>);
    }

    private static IEnumerable<string> PatternFailures<TEnum>()
        where TEnum : struct, Enum
    {
        var name = typeof(TEnum).Name;

        if (EnumRoutes<TEnum>.Pattern is not { } pattern)
            yield return $"Give enum {name} [EnumRoutePattern(\"^/...$\")], the format its routes follow: it declares no route pattern.";
        else if (!IsValidPattern(pattern))
            yield return $"Give enum {name} an [EnumRoutePattern] that is a regular expression, not '{pattern}'.";
    }

    private static IEnumerable<string> MatchFailures<TEnum>()
        where TEnum : struct, Enum
    {
        // An enum with no pattern, or one that does not compile, has nothing to hold its routes to: PatternDeclared reports it.
        if (EnumRoutes<TEnum>.Pattern is not { } pattern || !IsValidPattern(pattern))
            yield break;

        var name = typeof(TEnum).Name;
        var broken = EnumRoutes<TEnum>.Routes
            .Where(row => !Regex.IsMatch(row.Value, pattern, RegexOptions.CultureInvariant))
            .OrderBy(row => row.Key);

        foreach (var (member, route) in broken)
            yield return $"Give {name}.{member} an [EnumRoute] that matches the [EnumRoutePattern] of its enum, {pattern}, not '{route}'.";
    }

    private static IEnumerable<string> UniqueFailures<TEnum>()
        where TEnum : struct, Enum
    {
        var name = typeof(TEnum).Name;
        var shared = EnumRoutes<TEnum>.Routes
            .GroupBy(row => row.Value, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key, StringComparer.Ordinal);

        foreach (var group in shared)
            yield return $"Give {name} members {EnumCheck.Names(group.Select(row => row.Key).Order())} [EnumRoute] routes that differ: all read {group.Key}.";
    }

    private static bool IsValidPattern(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant);

            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
