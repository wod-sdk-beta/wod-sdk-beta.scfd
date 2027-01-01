using System.Data.Common;
using System.Reflection;
using Npgsql;
using Scfd.Tests.Architecture.Naming;

namespace Scfd.Tests.Architecture.Persistence;

/// <summary>No SCFD type closes a connection by hand; it leaves the scope that opened it.</summary>
/// <remarks>A transaction disposed after its connection closed rolls back the transaction of the next taker.</remarks>
public sealed class ConnectionScopeTests
{
    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Fact]
    public void ProductionTypes_ShouldLeaveAConnectionToItsScope()
    {
        // A scan that misses a close it is shown would pass everything.
        Assert.NotEmpty(ClosesOf(typeof(Closing)));

        var offenders = SolutionAssemblies.Read().SelectMany(assembly => assembly.GetTypes()).SelectMany(ClosesOf)
            .Order(StringComparer.Ordinal).ToList();

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    private static IEnumerable<string> ClosesOf(Type type)
    {
        return from method in type.GetMethods(Declared)
               where MethodBodies.Operands(method).OfType<MethodBase>().Any(called =>
                   typeof(DbConnection).IsAssignableFrom(called.DeclaringType)
                       && called.Name is "Close" or "CloseAsync")
               select $"{type.FullName}.{method.Name} closes its connection";
    }

    private static class Closing
    {
        internal static Task CloseAsync(NpgsqlConnection connection)
        {
            return connection.CloseAsync();
        }
    }
}
