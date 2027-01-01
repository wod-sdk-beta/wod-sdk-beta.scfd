using System.Reflection;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace Scfd.Tests.Shared;

/// <summary>Reaches the service scope a module broker was resolved in.</summary>
internal static class ModuleBrokerScope
{
    private static readonly FieldInfo? ScopeField = typeof(ModuleRegistrationBroker)
        .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
        .SingleOrDefault(field => field.FieldType == typeof(IServiceProvider));

    /// <summary>Reads the scope of a module broker.</summary>
    /// <param name="registry">The registry the test holds.</param>
    /// <returns>The scope's services, or none when the registry is not the module's broker.</returns>
    internal static IServiceProvider? TryRead(IRegistrationBroker registry)
    {
        return registry is ModuleRegistrationBroker ? ScopeField?.GetValue(registry) as IServiceProvider : null;
    }
}
