using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace Scfd.Tests.Shared;

/// <summary>Makes the sources a test creates eligible for collection, as a package sync does in a deployed host.</summary>
public static class EligibleContentSourceExtensions
{
    private static readonly Lock Gate = new();

    /// <summary>Adds a source to its host's eligible set and keeps the sources already there.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="contentSourceId">The source's id.</param>
    public static void MakeContentSourceEligible(this IServiceProvider services, Guid contentSourceId)
    {
        services.SetContentSourceEligible(contentSourceId, isEligible: true);
    }

    /// <summary>Adds a source to its host's eligible set or takes it out, and keeps every other source there.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="contentSourceId">The source's id.</param>
    /// <param name="isEligible">Whether the host may collect from the source.</param>
    public static void SetContentSourceEligible(
        this IServiceProvider services,
        Guid contentSourceId,
        bool isEligible)
    {
        var eligible = services.GetRequiredService<EligibleContentSources>();

        lock (Gate)
            eligible.Publish(isEligible ? [.. eligible.Ids, contentSourceId] : [.. eligible.Ids.Where(id => id != contentSourceId)]);
    }
}
