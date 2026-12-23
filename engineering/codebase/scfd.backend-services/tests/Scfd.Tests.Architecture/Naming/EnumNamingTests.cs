namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every SCFD enum ends with <c>Type</c>, <c>Status</c>, <c>Level</c> or <c>Method</c>.</summary>
/// <remarks>Reads every project in <c>packages</c>, <c>sources</c>, <c>delivery</c> and <c>service</c>.</remarks>
public sealed class EnumNamingTests
{
    private static readonly string[] Suffixes = ["Type", "Status", "Level", "Method"];

    [Fact]
    public void Enums_ShouldEndInTypeStatusLevelOrMethod()
    {
        var assemblies = SolutionAssemblies.Read();
        Assert.NotEmpty(assemblies);

        var offenders = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsEnum)
            .Where(type => !Suffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal)))
            .Select(type => type.FullName ?? type.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Empty(offenders);
    }
}
