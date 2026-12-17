using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace Scfd.Tests.Shared;

/// <summary>Makes the sources a test creates eligible for collection, as a package sync does in a deployed host.</summary>
public static class EligibleContentSourceExtensions
{
    private static readonly Lock Gate = new();

    /// <summary>Makes every source the host's in-process declarations create eligible, provisioners' included.</summary>
    /// <param name="services">The host's service collection, after <c>AddScfd</c>.</param>
    public static IServiceCollection MakeDeclaredContentSourcesEligible(this IServiceCollection services) =>
        services.AddScoped<IContentSourceDeclarations>(provider =>
            new EligibleContentSourceDeclarations(ActivatorUtilities.CreateInstance<ModuleRegistrationBroker>(provider), provider));

    /// <summary>Adds a source to its host's eligible set and keeps the sources already there.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="contentSourceId">The source's id.</param>
    public static void MakeContentSourceEligible(this IServiceProvider services, Guid contentSourceId)
    {
        var eligible = services.GetRequiredService<EligibleContentSources>();

        lock (Gate)
            eligible.Publish([.. eligible.Ids, contentSourceId]);
    }
}
