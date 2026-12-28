using System.Reflection;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Loads the solution's production assemblies.</summary>
internal static class SolutionAssemblies
{
    private static readonly string[] ProjectFolders = ["packages", "sources", "delivery", "service", "to-extract/ai/packages"];

    /// <summary>Loads every project in the production folders.</summary>
    // The list comes from disk, so a project this one does not reference fails to load instead of dropping out.
    internal static IReadOnlyList<Assembly> Read()
    {
        var root = SolutionFolder();

        return ProjectFolders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.csproj", SearchOption.AllDirectories))
            .Select(project => Assembly.Load(Path.GetFileNameWithoutExtension(project)))
            .ToList();
    }

    /// <summary>Finds the folder that holds the solution file.</summary>
    internal static string SolutionFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "Scfd.BackendServices.slnx")))
                return folder.FullName;

        throw new InvalidOperationException("Scfd.BackendServices.slnx was not found above the test assembly.");
    }
}
