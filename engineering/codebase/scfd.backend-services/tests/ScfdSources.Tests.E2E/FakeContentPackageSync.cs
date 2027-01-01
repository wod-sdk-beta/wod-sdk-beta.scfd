using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace ScfdSources.Tests.E2E;

/// <summary>A content package sync a test scripts: it counts its calls and publishes what the real sync does.</summary>
internal sealed class FakeContentPackageSync
{
    /// <summary>Gets how many times a host ran the sync.</summary>
    internal int Calls { get; private set; }

    /// <summary>Gets or sets the raw error text of a failing sync; null makes the sync succeed.</summary>
    internal string? FailureText { get; set; }

    /// <summary>Gets or sets the exception a sync throws after its work, as a lost acknowledgement does.</summary>
    internal Exception? Thrown { get; set; }

    /// <summary>Gets or sets the sources a succeeding sync accepts and publishes as eligible.</summary>
    internal IReadOnlyList<Guid> Accepted { get; set; } = [];

    /// <summary>Gets or sets whether a succeeding sync is the host's own: it stores the packages and accepts them.</summary>
    internal bool RunsHostSync { get; set; }

    /// <summary>Makes every sync of the host answer as this script.</summary>
    /// <param name="services">The host's service collection, after <c>Configure</c>.</param>
    internal void ReplaceSyncIn(IServiceCollection services)
    {
        var host = services.Last(item => item.ServiceType == typeof(IContentPackageSyncService));

        services.Replace(ServiceDescriptor.Scoped<IContentPackageSyncService>(provider => new Service(this,
            provider.GetRequiredService<EligibleContentSources>(), new Lazy<IContentPackageSyncService>(() => HostSync(provider, host)))));
    }

    private static IContentPackageSyncService HostSync(IServiceProvider provider, ServiceDescriptor host)
    {
        return host switch
        {
            { ImplementationFactory: { } factory } => (IContentPackageSyncService)factory(provider),
            { ImplementationType: { } type } => (IContentPackageSyncService)ActivatorUtilities.CreateInstance(provider, type),
            _ => throw new InvalidOperationException("The host's content package sync has no implementation to run."),
        };
    }

    private sealed class Service(
        FakeContentPackageSync script,
        EligibleContentSources eligible,
        Lazy<IContentPackageSyncService> host)
        : IContentPackageSyncService
    {
        public async Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default)
        {
            script.Calls++;

            if (script.Thrown is null && script.FailureText is { } text)
                return Result<ContentPackageSyncSummary>.Fail(AppErrorFactory.Conflict(text));

            Result<ContentPackageSyncSummary> result;
            if (script.RunsHostSync)
                result = await host.Value.SyncAsync(cancellationToken);
            else
            {
                eligible.Publish(script.Accepted);
                result = Result<ContentPackageSyncSummary>.Ok(new ContentPackageSyncSummary { AcceptedContentSourceIds = script.Accepted });
            }

            // The work stays done and published: a thrown sync is no proof that nothing was committed.
            return script.Thrown is { } thrown ? throw thrown : result;
        }
    }
}
