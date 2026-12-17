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

    /// <summary>Gets or sets the sources a succeeding sync accepts and publishes as eligible.</summary>
    internal IReadOnlyList<Guid> Accepted { get; set; } = [];

    /// <summary>Makes every sync of the host answer as this script.</summary>
    /// <param name="services">The host's service collection, after <c>Configure</c>.</param>
    internal void ReplaceSyncIn(IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Scoped<IContentPackageSyncService>(provider =>
            new Service(this, provider.GetRequiredService<EligibleContentSources>())));

    private sealed class Service(FakeContentPackageSync script, EligibleContentSources eligible) : IContentPackageSyncService
    {
        public Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default)
        {
            script.Calls++;

            if (script.FailureText is { } text)
                return Task.FromResult(Result<ContentPackageSyncSummary>.Fail(AppErrorFactory.Conflict(text)));

            eligible.Publish(script.Accepted);

            return Task.FromResult(Result<ContentPackageSyncSummary>.Ok(new ContentPackageSyncSummary { AcceptedContentSourceIds = script.Accepted }));
        }
    }
}
