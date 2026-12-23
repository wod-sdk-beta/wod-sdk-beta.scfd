using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every SCFD log event has its own id, inside one range of the allocation table and not retired.</summary>
/// <remarks>Reads every project in <c>packages</c>, <c>sources</c>, <c>delivery</c> and <c>service</c>.</remarks>
public sealed partial class EventIdTests
{
    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Fact]
    public void EventIds_ShouldBeUniqueAndAllocated()
    {
        var events = SolutionAssemblies.Read()
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMethods(Declared))
            .Select(method => (Name: $"{method.DeclaringType?.FullName}.{method.Name}",
                Id: method.GetCustomAttribute<LoggerMessageAttribute>()?.EventId))
            .Where(declared => declared.Id is not null)
            .Select(declared => (declared.Name, Id: declared.Id!.Value))
            .ToList();
        var ranges = AllocatedRanges();

        Assert.NotEmpty(events);
        Assert.NotEmpty(ranges);
        Assert.Empty(events.GroupBy(declared => declared.Id).Where(group => group.Count() > 1)
            .Select(group => $"{group.Key}: {string.Join(", ", group.Select(declared => declared.Name))}"));
        // An id left out of the attribute reads -1, which no range holds.
        Assert.Empty(events.Where(declared => !ranges.Any(range => declared.Id >= range.First && declared.Id <= range.Last
                && !range.Retired.Contains(declared.Id)))
            .Select(declared => $"{declared.Id}: {declared.Name}"));
    }

    [Fact]
    public void AllocatedRanges_ShouldNotOverlap()
    {
        var ranges = AllocatedRanges();

        Assert.NotEmpty(ranges);
        Assert.Empty(ranges.SelectMany((range, index) => ranges.Skip(index + 1)
            .Where(other => range.First <= other.Last && other.First <= range.Last)
            .Select(other => $"{range.First}-{range.Last} and {other.First}-{other.Last}")));
    }

    /// <summary>Reads the rows of the allocation table: the range, then the retired ids in the last cell.</summary>
    private static IReadOnlyList<(int First, int Last, int[] Retired)> AllocatedRanges() =>
        File.ReadLines(Path.Combine(SolutionAssemblies.SolutionFolder(), "..", "..", "engineering.md"))
            .Select(line => RangeRow().Match(line))
            .Where(row => row.Success)
            .Select(row => (
                int.Parse(row.Groups["first"].Value, CultureInfo.InvariantCulture),
                int.Parse(row.Groups["last"].Value, CultureInfo.InvariantCulture),
                Number().Matches(row.Groups["retired"].Value)
                    .Select(id => int.Parse(id.Value, CultureInfo.InvariantCulture))
                    .ToArray()))
            .ToList();

    [GeneratedRegex(@"^\| (?<first>\d+)-(?<last>\d+) \|[^|]*\|(?<retired>[^|]*)\|$")]
    private static partial Regex RangeRow();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Number();
}
