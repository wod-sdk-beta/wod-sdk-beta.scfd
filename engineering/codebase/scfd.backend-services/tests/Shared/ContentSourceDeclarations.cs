using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Shared;

/// <summary>Holds the extension that reaches a registry's code declarations.</summary>
public static class ContentSourceDeclarations
{
    /// <summary>Returns the declarations behind a registry, whether it is the fake or the module.</summary>
    /// <param name="registry">The registry the test holds.</param>
    public static IContentSourceDeclarer Declarer(this IRegistrationBroker registry)
    {
        return DeclarerOn(registry, null);
    }

    /// <summary>Returns the declarations behind a registry and makes each source it declares eligible on its host.</summary>
    /// <param name="registry">The registry the test holds.</param>
    /// <param name="host">The services of the host that runs the engine over the registry's store.</param>
    public static IContentSourceDeclarer Declarer(this IRegistrationBroker registry, IServiceProvider host)
    {
        return DeclarerOn(registry, host);
    }

    private static IContentSourceDeclarer DeclarerOn(IRegistrationBroker registry, IServiceProvider? host)
    {
        return registry switch
        {
            IContentSourceDeclarer declarer => declarer,
            _ when ModuleBrokerScope.TryRead(registry) is { } scope => new ModuleSourceDeclarer(scope, host),
            _ => throw new InvalidOperationException($"{registry.GetType().Name} declares no sources: only the module and the fake do."),
        };
    }
}
