using AwesomeAssertions;

namespace Eca.Tests.Architecture.Naming;

/// <summary>Every ECA enum ends with <c>Type</c>, <c>Status</c>, <c>Level</c> or <c>Method</c>.</summary>
public sealed class EnumNamingTests
{
    private static readonly string[] Suffixes = ["Type", "Status", "Level", "Method"];

    [Fact]
    public void Enums_ShouldEndInTypeStatusLevelOrMethod()
    {
        var offenders = EcaAssemblies.Contracts
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsEnum)
            .Where(type => !Suffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal)))
            .Select(type => type.FullName ?? type.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        offenders.Should().BeEmpty("every enum ends in Type, Status, Level or Method (naming convention § Classification names)");
    }
}
