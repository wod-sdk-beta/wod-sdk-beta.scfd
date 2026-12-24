using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Scfd.Tests.Architecture.Time;

/// <summary>No SCFD type reads time from .NET or from the database; it reads it from <see cref="IUtcClock"/>.</summary>
/// <remarks>Reads the compiled code and string literals of every product project, not migration SQL files.</remarks>
public sealed class ClockReadTests
{
    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Regex DatabaseClock = new(
        @"\b(?:(now|clock_timestamp|statement_timestamp|transaction_timestamp)\s*\(\s*\)|(current_timestamp|current_date|localtimestamp)\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>The reads that stay: the start of a type's full name, what it reads and why.</summary>
    private static readonly (string Type, string What, string Reason)[] Exempt =
    [
        ("WoD.Sdk.Beta.Be.Scfd.Testing.", "Stopwatch.StartNew", "a conformance case's timeout must expire in real time"),
        ("Scfd.Api.Sources.Upgrade.PublisherLogoBackfill", "now()", "a one-off upgrade verb; nothing compares the time it stamps"),
        ("WoD.Sdk.Beta.Be.Scfd.Module.ScfdStoreStartupExtensions", "now()",
            "judges the month scfd.ensure_capture_partitions (migration 096) makes partitions for on the database's clock"),
        ("WoD.Sdk.Beta.Be.Scfd.Module.Subjects.PostgresEventMatchRepository", "current_date",
            "only orders a candidate's dates when the post names none; its caller passes no date yet"),
    ];

    [Fact]
    public void ProductionTypes_ShouldReadTheInstantAndElapsedTimeFromTheClock()
    {
        // The clock itself reads .NET, so a scan that finds nothing in it is not reading method bodies.
        Assert.NotEmpty(Reads(typeof(UtcClock)));

        var reads = SolutionAssemblies.Read()
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(Reads)
            .ToList();
        var offenders = reads.Where(read => !Exempt.Any(exempt => Covers(exempt, read)))
            .Select(read => $"{read.Type}.{read.Method} reads {read.What}")
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert.Empty cuts each line short, and the line names the method to fix.
        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
        // An exemption nothing needs would let the next such read pass unseen.
        Assert.All(Exempt, exempt => Assert.Contains(reads, read => Covers(exempt, read)));
    }

    [Fact]
    public void Reads_ShouldNameEveryRefusedForm()
    {
        var found = Reads(typeof(RefusedForms)).Select(read => read.What).Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "DateTime.get_Now", "DateTimeOffset.get_UtcNow", "Environment.get_TickCount", "Environment.get_TickCount64",
                "Guid.CreateVersion7", "Stopwatch.GetTimestamp", "Stopwatch.StartNew", "TimeProvider.GetUtcNow",
                "clock_timestamp()", "current_date", "current_timestamp", "localtimestamp", "now()",
                "statement_timestamp()", "transaction_timestamp()",
            ],
            found);
    }

    private static bool Covers((string Type, string What, string Reason) exempt, (string Type, string Method, string What) read) =>
        read.What == exempt.What && read.Type.StartsWith(exempt.Type, StringComparison.Ordinal);

    private static IEnumerable<(string Type, string Method, string What)> Reads(Type type) =>
        from method in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared))
        from what in ReadsOf(method)
        select (type.FullName!, method.Name, what);

    private static IEnumerable<string> ReadsOf(MethodBase method)
    {
        foreach (var operand in MethodBodies.Operands(method))
        {
            if (operand is MethodBase called && IsTimeRead(called))
                yield return $"{called.DeclaringType!.Name}.{called.Name}";

            if (operand is string text)
                foreach (Match match in DatabaseClock.Matches(text))
                    yield return (match.Groups[1].Success ? match.Groups[1].Value + "()" : match.Groups[2].Value).ToLowerInvariant();
        }
    }

    private static bool IsTimeRead(MethodBase called) => called.DeclaringType switch
    {
        var owner when owner == typeof(DateTimeOffset) => called.Name is "get_UtcNow" or "get_Now",
        var owner when owner == typeof(DateTime) => called.Name is "get_UtcNow" or "get_Now" or "get_Today",
        var owner when owner == typeof(Stopwatch) => called.Name is "GetTimestamp" or "StartNew",
        var owner when owner == typeof(Environment) => called.Name is "get_TickCount" or "get_TickCount64",
        // Without an argument the id takes its instant from the system clock.
        var owner when owner == typeof(Guid) => called.Name is "CreateVersion7" && called.GetParameters().Length == 0,
        var owner => typeof(TimeProvider).IsAssignableFrom(owner)
            && called.Name is "GetUtcNow" or "GetLocalNow" or "GetTimestamp" or "GetElapsedTime",
    };

    /// <summary>Holds one of each refused form, for the guard to find.</summary>
    private static class RefusedForms
    {
        internal static object[] Calls(TimeProvider time) =>
        [
            DateTime.Now, DateTimeOffset.UtcNow, time.GetUtcNow(), Stopwatch.GetTimestamp(), Stopwatch.StartNew(),
            Environment.TickCount, Environment.TickCount64, Guid.CreateVersion7(),
        ];

        internal static string[] Sql() =>
        [
            "SELECT NOW ()", "SELECT CURRENT_TIMESTAMP", "SELECT current_date", "SELECT localtimestamp",
            "SELECT clock_timestamp()", "SELECT statement_timestamp()", "SELECT transaction_timestamp()",
        ];
    }
}
