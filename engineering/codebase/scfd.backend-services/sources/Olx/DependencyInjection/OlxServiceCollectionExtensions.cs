using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;

/// <summary>Adds OLX.uz's declaration to a service collection.</summary>
public static class OlxServiceCollectionExtensions
{
    /// <summary>Registers OLX's <see cref="ContentPackageDeclaration"/>, one of the set a consumer resolves.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    /// <remarks>A second call adds nothing.</remarks>
    public static IServiceCollection AddOlxContentPackage(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var declaration = OlxContentPackage.Declaration;

        if (!services.Any(item => item.ServiceType == typeof(ContentPackageDeclaration) && ReferenceEquals(item.ImplementationInstance, declaration)))
            services.AddSingleton(declaration);

        return services;
    }
}
