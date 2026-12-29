using System.Reflection;
using WoD.Sdk.Beta.Be.Testing.Architecture;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every SCFD log event has its own id, inside one range of the allocation table and not retired.</summary>
/// <remarks>Reads the projects of the production folders and the staged AI packages.</remarks>
public sealed class EventIdTests : EventIdTestBase
{
    protected override IEnumerable<Assembly> Assemblies => SolutionAssemblies.Read();

    protected override string AllocationDocument =>
        File.ReadAllText(Path.Combine(SolutionAssemblies.SolutionFolder(), "..", "..", "engineering.md"));
}
