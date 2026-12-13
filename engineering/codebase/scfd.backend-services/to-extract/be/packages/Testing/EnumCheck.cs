using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Runs an enum check and fails a conformance fact on what it finds.</summary>
public static class EnumCheck
{
    /// <summary>Collects the failures a check finds, and turns a kernel reader's refusal into the one failure.</summary>
    /// <param name="check">The check, which yields one failure per broken declaration.</param>
    /// <returns>The failures, in the order the check yields them; empty when the declarations hold.</returns>
    public static IReadOnlyList<string> Collect(Func<IEnumerable<string>> check)
    {
        ArgumentNullException.ThrowIfNull(check);

        try
        {
            return check().ToArray();
        }
        catch (InvalidOperationException exception)
        {
            return [exception.Message];
        }
    }

    /// <summary>Fails the running fact on a check's failures: the rule first, then each failure on its own line.</summary>
    /// <param name="rule">The rule the fact holds, such as <c>RouteUnique</c>.</param>
    /// <param name="failures">The check's failures.</param>
    public static void Holds(string rule, IReadOnlyList<string> failures)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rule);
        ArgumentNullException.ThrowIfNull(failures);

        if (failures.Count > 0)
            Assert.Fail($"{rule} fails {failures.Count} time(s):{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    /// <summary>Lists the values of an enum's members, each once, in value order.</summary>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <returns>The defined values; two members that share a value give it once.</returns>
    public static IReadOnlyList<TEnum> MembersOf<TEnum>()
        where TEnum : struct, Enum
    {
        return Enum.GetValues<TEnum>().Distinct().ToArray();
    }

    /// <summary>Joins members for a failure message.</summary>
    /// <typeparam name="T">The member type.</typeparam>
    /// <param name="members">The members, in the order to name them.</param>
    /// <returns>The members, joined by a comma and a space.</returns>
    public static string Names<T>(IEnumerable<T> members)
    {
        return string.Join(", ", members);
    }
}
