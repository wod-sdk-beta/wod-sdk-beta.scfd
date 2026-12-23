using System.Reflection;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every SCFD enum ends with <c>Type</c>, <c>Status</c>, <c>Level</c> or <c>Method</c>.</summary>
/// <remarks>Reads every project in <c>packages</c>, <c>sources</c>, <c>delivery</c> and <c>service</c>.</remarks>
public sealed class EnumNamingTests
{
    private static readonly string[] ProjectFolders = ["packages", "sources", "delivery", "service"];

    private static readonly string[] Suffixes = ["Type", "Status", "Level", "Method"];

    [Fact]
    public void Enums_ShouldEndInTypeStatusLevelOrMethod()
    {
        var assemblies = ScfdAssemblies();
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

    // The list comes from disk, so a project this one does not reference fails to load instead of dropping out.
    private static IReadOnlyList<Assembly> ScfdAssemblies()
    {
        var root = SolutionFolder();

        return ProjectFolders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.csproj", SearchOption.AllDirectories))
            .Select(project => Assembly.Load(Path.GetFileNameWithoutExtension(project)))
            .ToList();
    }

    private static string SolutionFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "Scfd.BackendServices.slnx")))
                return folder.FullName;

        throw new InvalidOperationException("Scfd.BackendServices.slnx was not found above the test assembly.");
    }
}
