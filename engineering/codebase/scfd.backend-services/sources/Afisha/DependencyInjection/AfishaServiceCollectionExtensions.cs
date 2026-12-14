using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;

/// <summary>Adds Afisha.uz's declaration to a service collection.</summary>
public static class AfishaServiceCollectionExtensions
{
    /// <summary>Registers Afisha's <see cref="ContentPackageDeclaration"/>, one of the set a consumer resolves.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    /// <remarks>A second call adds nothing.</remarks>
    public static IServiceCollection AddAfishaContentPackage(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var declaration = AfishaContentPackage.Declaration;

        if (!services.Any(item => item.ServiceType == typeof(ContentPackageDeclaration) && ReferenceEquals(item.ImplementationInstance, declaration)))
            services.AddSingleton(declaration);

        return services;
    }
}
