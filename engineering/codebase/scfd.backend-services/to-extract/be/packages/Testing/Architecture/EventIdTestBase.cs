using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Architecture;

/// <summary>Provides the test of a product's log event ids against the allocation table of its lead document.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Testing/README.md</c> § Event ids.</remarks>
public abstract partial class EventIdTestBase
{
    private const string Heading = "Event ids";

    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>Gets the assemblies whose <c>[LoggerMessage]</c> methods are read.</summary>
    protected abstract IEnumerable<Assembly> Assemblies { get; }

    /// <summary>Gets the text of the Markdown document that holds the table, under its heading "Event ids".</summary>
    protected abstract string AllocationDocument { get; }

    /// <summary>Every event states its id: a generated id moves with the method's name.</summary>
    [Fact]
    public void Events_ShouldEachHaveAnExplicitId()
    {
        Holds("An event states its EventId", ReadEvents().Where(logged => logged.Id < 0).Select(logged => logged.Name));
    }

    /// <summary>No two events share an id.</summary>
    [Fact]
    public void EventIds_ShouldBeUnique()
    {
        Holds("One id names one event", ReadEvents()
            .Where(logged => logged.Id >= 0)
            .GroupBy(logged => logged.Id)
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key}: {string.Join(", ", group.Select(logged => logged.Name))}"));
    }

    /// <summary>Every id lies in a range of the table.</summary>
    [Fact]
    public void EventIds_ShouldFallInAnAllocatedRange()
    {
        var allocations = ReadAllocations();

        Holds("A range enters the table before its first id", ReadEvents()
            .Where(logged => logged.Id >= 0 && !allocations.Any(allocation => allocation.Range.Contains(logged.Id)))
            .Select(logged => $"{logged.Id}: {logged.Name}"));
    }

    /// <summary>No event has an id that the table lists as retired.</summary>
    [Fact]
    public void EventIds_ShouldNotReuseARetiredId()
    {
        var retired = ReadAllocations().SelectMany(allocation => allocation.Retired).ToList();

        Holds("A retired id stays reserved", ReadEvents()
            .Where(logged => retired.Any(range => range.Contains(logged.Id)))
            .Select(logged => $"{logged.Id}: {logged.Name}"));
    }

    /// <summary>No id belongs to two ranges of the table.</summary>
    [Fact]
    public void AllocatedRanges_ShouldNotOverlap()
    {
        var ranges = ReadAllocations().ConvertAll(allocation => allocation.Range);

        Holds("One range owns an id", ranges.SelectMany((range, index) => ranges.Skip(index + 1)
            .Where(other => range.First <= other.Last && other.First <= range.Last)
            .Select(other => $"{range.First}-{range.Last} and {other.First}-{other.Last}")));
    }

    private static void Holds(string rule, IEnumerable<string> offenders)
    {
        var lines = offenders.Order(StringComparer.Ordinal).ToList();
        if (lines.Count > 0)
            Assert.Fail($"{rule}:{Environment.NewLine}{string.Join(Environment.NewLine, lines)}");
    }

    private List<(string Name, int Id)> ReadEvents()
    {
        var events = Assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMethods(Declared))
            .Select(method => (Method: method, Attribute: method.GetCustomAttribute<LoggerMessageAttribute>()))
            .Where(found => found.Attribute is not null)
            .Select(found => ($"{found.Method.DeclaringType!.FullName}.{found.Method.Name}", found.Attribute!.EventId))
            .ToList();
        Assert.True(events.Count > 0, $"{GetType().Name}.{nameof(Assemblies)} holds no [LoggerMessage] method, so nothing was checked.");

        return events;
    }

    /// <summary>Reads the table's rows: the range in the first cell, the retired ids in the last.</summary>
    private List<(IdRange Range, List<IdRange> Retired)> ReadAllocations()
    {
        var allocations = AllocationDocument.Split('\n')
            .SkipWhile(line => !(line.StartsWith('#') && line.Trim('#', ' ', '\r') == Heading))
            .Skip(1)
            .TakeWhile(line => !line.StartsWith('#'))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries))
            .Where(cells => cells.Length > 3 && RangeCell().IsMatch(cells[1]))
            .Select(cells => (ReadRanges(cells[1]).Single(), ReadRanges(cells[^2]).ToList()))
            .ToList();
        Assert.True(allocations.Count > 0, $"{GetType().Name}.{nameof(AllocationDocument)} has no table row with an id range under \"{Heading}\".");

        return allocations;
    }

    private static IEnumerable<IdRange> ReadRanges(string cell)
    {
        return IdOrRange().Matches(cell).Select(match =>
        {
            int first = int.Parse(match.Groups["first"].Value, CultureInfo.InvariantCulture);

            return new IdRange(first, match.Groups["last"] is { Success: true } last ? int.Parse(last.Value, CultureInfo.InvariantCulture) : first);
        });
    }

    [GeneratedRegex(@"^\d+(\s*-\s*\d+)?$")]
    private static partial Regex RangeCell();

    [GeneratedRegex(@"(?<first>\d+)(\s*-\s*(?<last>\d+))?")]
    private static partial Regex IdOrRange();

    private readonly record struct IdRange(int First, int Last)
    {
        internal bool Contains(int id)
        {
            return id >= First && id <= Last;
        }
    }
}
