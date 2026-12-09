using System.Reflection;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>
/// Every enum the SCFD production assemblies hold ends with <c>Type</c>, <c>Status</c>, <c>Level</c> or <c>Method</c>
/// (naming convention § Classification names). The assemblies are the <c>WoW.Two.Sdk.Beta.Be.Scfd*</c> ones this tier's
/// output folder holds, so a project this tier references joins by reference.
/// </summary>
public sealed class EnumNamingTests
{
    private const string ScfdAssemblyPattern = "WoW.Two.Sdk.Beta.Be.Scfd*.dll";

    private static readonly string[] Suffixes = ["Type", "Status", "Level", "Method"];

    // The entity layer removes these three enums, so they are not renamed here.
    private static readonly string[] Allowed = ["PostSourceFamily", "PostSourcePermission", "PostSourcePosture"];

    [Fact]
    public void Enums_ShouldEndInTypeStatusLevelOrMethod()
    {
        var assemblies = ScfdAssemblies();
        Assert.NotEmpty(assemblies);

        var offenders = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsEnum)
            .Where(type => !Allowed.Contains(type.Name))
            .Where(type => !Suffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal)))
            .Select(type => type.FullName ?? type.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Empty(offenders);
    }

    private static IReadOnlyList<Assembly> ScfdAssemblies() =>
        Directory.EnumerateFiles(AppContext.BaseDirectory, ScfdAssemblyPattern)
            .Select(path => Assembly.Load(AssemblyName.GetAssemblyName(path)))
            .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
            .ToList();
}
