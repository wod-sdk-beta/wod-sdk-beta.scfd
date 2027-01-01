using System.Xml.Linq;
using Scfd.Tests.Architecture.Naming;

namespace Scfd.Tests.Architecture.References;

/// <summary>The layer rules over each library project's whole reference graph, read from the project files.</summary>
/// <remarks><c>Directory.Build.targets</c> reads direct project and package references, and not of staged Core.</remarks>
public sealed class ReferenceGraphTests
{
    private const string Module = "packages/Module/WoD.Sdk.Beta.Be.Scfd.Module.csproj";
    private const string StagedCore = "to-extract/be/packages/Core/";
    private const string ScfdPrefix = "WoD.Sdk.Beta.Be.Scfd";

    // The families that come before the engine carry the SCFD name and are no part of it.
    private static readonly string[] FamilyPackages = [$"{ScfdPrefix}.Sources.", $"{ScfdPrefix}.Collection", $"{ScfdPrefix}.Delivery."];

    // The staged folders each staged target may reach besides its own; a new target is registered here.
    private static readonly string[] BelowOmd = ["to-extract/countries/", "to-extract/be/packages/Abstractions/"];
    private static readonly string[] BelowPlatforms = [.. BelowOmd, "to-extract/omd/", "to-extract/eca/packages/Domain/"];
    private static readonly Dictionary<string, string[]> Below = new(StringComparer.Ordinal)
    {
        ["ai"] = ["to-extract/be/packages/Abstractions/", "to-extract/be/packages/Core/", "to-extract/be/packages/Data.Abstractions/"],
        ["be"] = [],
        ["countries"] = [],
        ["omd"] = [.. BelowOmd, "to-extract/be/packages/Testing/"],
        ["ore"] = [],
        ["platforms"] = BelowPlatforms,
        ["posts"] = [.. BelowPlatforms, "to-extract/platforms/"],
        ["eca"] = [.. BelowPlatforms, "to-extract/platforms/", "to-extract/be/packages/Testing/", "to-extract/ore/packages/Testing/"],
    };

    private static readonly string Root = SolutionAssemblies.SolutionFolder();

    [Fact]
    public void Reached_ShouldFollowReferencesPastTheFirst()
    {
        // Module takes staged Core only through other projects, so a scan of direct references would miss it.
        Assert.DoesNotContain(Direct(Module), project => project.StartsWith(StagedCore, StringComparison.Ordinal));
        Assert.Contains(Reached(Module), project => project.StartsWith(StagedCore, StringComparison.Ordinal));
    }

    [Fact]
    public void StagedProjects_ShouldReachOnlyTheirOwnTargetAndThoseBelowIt()
    {
        var offenders = Projects("to-extract").SelectMany(project =>
        {
            var target = project.Split('/')[1];
            string[] allowed = [$"to-extract/{target}/", .. Below[target]];

            return Reached(project)
                .Where(reached => !allowed.Any(folder => reached.StartsWith(folder, StringComparison.Ordinal)))
                .Concat(ScfdPackages(project))
                .Select(found => $"{project} reaches {found}");
        });

        AssertNone(offenders);
    }

    [Fact]
    public void SourcesCollectionAndDelivery_ShouldReachNoEngineProjectOrPackage()
    {
        string[] sources = [.. Projects("sources").Where(IsSourcesFamily)];
        string[] delivery = [.. Projects("delivery")];
        Assert.NotEmpty(sources);
        Assert.NotEmpty(delivery);

        var offenders = sources.Concat(delivery).SelectMany(project =>
        {
            var earlier = delivery.Contains(project) ? sources.Concat(delivery) : sources;

            return Reached(project)
                .Where(reached => !reached.StartsWith("to-extract/", StringComparison.Ordinal) && !earlier.Contains(reached))
                .Concat(ScfdPackages(project).Where(package => !FamilyPackages.Any(family =>
                    package.StartsWith(family, StringComparison.Ordinal))))
                .Select(found => $"{project} reaches {found}");
        });

        AssertNone(offenders);
    }

    [Fact]
    public void ContractsClientAndTestKit_ShouldReachNeitherTheEngineNorAHost()
    {
        string[] engine = ["packages/Module/", "packages/Hosting/", "packages/Client/", "service/"];

        var offenders = Projects("packages")
            .Where(project => !project.StartsWith("packages/Module/", StringComparison.Ordinal)
                && !project.StartsWith("packages/Hosting/", StringComparison.Ordinal))
            .SelectMany(project => Reached(project)
                .Where(reached => engine.Any(folder => reached.StartsWith(folder, StringComparison.Ordinal)))
                .Select(reached => $"{project} reaches {reached}"));

        AssertNone(offenders);
    }

    [Fact]
    public void LibraryProjects_ShouldReferenceNoAssemblyByPath()
    {
        // An assembly reference passes every project and package rule, whatever it points at. The analyzers build against the
        // compiler that will load them, which no package pins.
        var offenders = new[] { "packages", "sources", "delivery", "to-extract" }
            .SelectMany(Projects)
            .SelectMany(project => Items(project, "Reference")
                .Where(include => !(project.StartsWith("to-extract/be/", StringComparison.Ordinal) && project.Contains("Analyzers", StringComparison.Ordinal)
                    && include.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal)))
                .Select(include => $"{project} references {include}"));

        AssertNone(offenders);
    }

    // Assert.Empty cuts each line short, and the line names the project to fix.
    private static void AssertNone(IEnumerable<string> offenders)
    {
        var lines = offenders.Order(StringComparer.Ordinal).ToList();

        Assert.True(lines.Count == 0, string.Join(Environment.NewLine, lines));
    }

    private static bool IsSourcesFamily(string project)
    {
        var name = Path.GetFileNameWithoutExtension(project);

        return name.StartsWith("WoD.Sdk.Beta.Be.Scfd.Sources.", StringComparison.Ordinal)
            || name == "WoD.Sdk.Beta.Be.Scfd.Collection"
            || name.StartsWith("WoD.Sdk.Beta.Be.Scfd.Collection.", StringComparison.Ordinal);
    }

    /// <summary>Lists the project files under a folder of the solution, as paths from the solution folder.</summary>
    private static IEnumerable<string> Projects(string folder)
    {
        return Directory.EnumerateFiles(Path.Combine(Root, folder), "*.csproj", SearchOption.AllDirectories)
            .Select(Relative);
    }

    /// <summary>Lists every project a project reaches through its references, itself left out.</summary>
    private static IReadOnlyCollection<string> Reached(string project)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        var next = new Stack<string>([project]);
        while (next.TryPop(out var current))
            foreach (var reference in Direct(current))
                if (found.Add(reference))
                    next.Push(reference);

        return found;
    }

    private static IEnumerable<string> Direct(string project)
    {
        return Items(project, "ProjectReference").Select(include =>
            Relative(Path.GetFullPath(include.Replace('\\', '/'), Path.GetDirectoryName(Path.Combine(Root, project))!)));
    }

    /// <summary>Lists the SCFD-named packages a project or one it reaches takes.</summary>
    private static IEnumerable<string> ScfdPackages(string project)
    {
        return Reached(project).Append(project)
            .SelectMany(reached => Items(reached, "PackageReference"))
            .Where(package => package.StartsWith(ScfdPrefix, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>Reads what a project file includes under an item name; an analyzer reference is no reference.</summary>
    private static IEnumerable<string> Items(string project, string name)
    {
        return XDocument.Load(Path.Combine(Root, project)).Descendants()
            .Where(item => item.Name.LocalName == name && (string?)item.Attribute("ReferenceOutputAssembly") != "false")
            .Select(item => (string?)item.Attribute("Include"))
            .OfType<string>();
    }

    private static string Relative(string path)
    {
        return Path.GetRelativePath(Root, path).Replace('\\', '/');
    }
}
