using System.Reflection;
using AwesomeAssertions;

namespace Eca.Tests.Architecture.Naming;

/// <summary>Every ECA enum ends with <c>Type</c>, <c>Status</c>, <c>Level</c> or <c>Method</c>.</summary>
public sealed class EnumNamingTests
{
    private const string SourcesAssemblyPattern = "WoD.Sdk.Beta.Be.Eca*.dll";

    private static readonly string[] Suffixes = ["Type", "Status", "Level", "Method"];

    // The entity layer removes these three enums, so they are not renamed here.
    private static readonly string[] Allowed = ["PostSourcePermission"];

    [Fact]
    public void Enums_ShouldEndInTypeStatusLevelOrMethod()
    {
        var assemblies = SourcesAssemblies();
        assemblies.Should().NotBeEmpty();

        var offenders = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsEnum)
            .Where(type => !Allowed.Contains(type.Name))
            .Where(type => !Suffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal)))
            .Select(type => type.FullName ?? type.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        offenders.Should().BeEmpty("every enum ends in Type, Status, Level or Method (naming convention § Classification names)");
    }

    private static IReadOnlyList<Assembly> SourcesAssemblies() =>
        Directory.EnumerateFiles(AppContext.BaseDirectory, SourcesAssemblyPattern)
            .Select(path => Assembly.Load(AssemblyName.GetAssemblyName(path)))
            .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
            .ToList();
}
