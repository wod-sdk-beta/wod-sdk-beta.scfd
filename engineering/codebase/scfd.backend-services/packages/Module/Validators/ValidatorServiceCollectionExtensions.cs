using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Validators;

/// <summary>Registers the validators of the module and its hosts.</summary>
internal static class ValidatorServiceCollectionExtensions
{
    /// <summary>Registers the assemblies' validators as singletons, so no request builds their rules.</summary>
    /// <remarks>A validator may hold no scoped service.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="assemblies">The assemblies to scan for validators.</param>
    internal static IServiceCollection AddSingletonValidatorsFromAssemblies(this IServiceCollection services, params Assembly[] assemblies)
    {
        foreach (var assembly in assemblies)
            services.AddValidatorsFromAssembly(assembly, ServiceLifetime.Singleton, includeInternalTypes: true);

        // Adds the SDK's wrapper and options; its own scan finds every validator registered already.
        return services.AddFluentValidatorsFromAssemblies(assemblies);
    }
}
