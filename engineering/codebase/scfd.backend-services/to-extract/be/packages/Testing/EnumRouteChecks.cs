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

    /// <summary>Checks that every member declares a route with <see cref="EnumRouteAttribute"/>.</summary>
    /// <typeparam name="TEnum">The routed enum.</typeparam>
    /// <param name="memberLabel">What a member is, for the message, such as <c>external category</c>.</param>
    /// <returns>One failure per member that carries no route.</returns>
    public static IReadOnlyList<string> RoutesDeclared<TEnum>(string memberLabel)
        where TEnum : struct, Enum
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberLabel);

        return EnumCheck.Collect(() => EnumCheck.MembersOf<TEnum>()
            .Where(member => !EnumRoutes<TEnum>.Routes.ContainsKey(member))
            .Select(member => $"Give {memberLabel} {member} a route: [EnumRoute(\"/section/\")]."));
    }

    /// <summary>Checks that the enum declares exactly the expected route pattern.</summary>
    /// <typeparam name="TEnum">The routed enum.</typeparam>
    /// <param name="expected">The pattern the enum must declare.</param>
    /// <param name="expectedName">The constant that holds it, for the message.</param>
    /// <param name="enumLabel">What the enum is, for the message, such as <c>external category</c>.</param>
    /// <returns>One failure when the enum declares no pattern or another one.</returns>
    public static IReadOnlyList<string> PatternIs<TEnum>(
        string expected,
        string expectedName,
        string enumLabel)
        where TEnum : struct, Enum
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expected);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedName);
        ArgumentException.ThrowIfNullOrWhiteSpace(enumLabel);

        return EnumCheck.Collect(() => ExpectedPatternFailures<TEnum>(expected, expectedName, enumLabel));
    }

    private static IEnumerable<string> ExpectedPatternFailures<TEnum>(
        string expected,
        string expectedName,
        string enumLabel)
        where TEnum : struct, Enum
    {
        var name = typeof(TEnum).Name;

        if (EnumRoutes<TEnum>.Pattern is not { } pattern)
            yield return $"Give {enumLabel} enum {name} [EnumRoutePattern({expectedName})]: it declares no route pattern.";
        else if (!string.Equals(pattern, expected, StringComparison.Ordinal))
            yield return $"Give {enumLabel} enum {name} [EnumRoutePattern({expectedName})], not '{pattern}': its route format is not the enum's to change.";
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
