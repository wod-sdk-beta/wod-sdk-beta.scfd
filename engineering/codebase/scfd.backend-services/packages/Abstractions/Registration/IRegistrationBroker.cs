using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Integrates SCFD's registry — tenants, their API keys, sources and pipelines — in process or
/// over the running service.</summary>
/// <remarks>
/// Every form implements this one contract, and <c>RegistrationBrokerConformance</c> runs against each. Failures are
/// <c>Validation</c> for a malformed request, <c>NotFound</c> for an unknown reference and <c>Conflict</c> for a
/// duplicate identity; the HTTP form adds <c>Unauthorized</c>, <c>Forbidden</c> and <c>ExternalUnavailable</c>.
/// </remarks>
public interface IRegistrationBroker
{
    /// <summary>Registers a tenant under a slug no other tenant holds.</summary>
    /// <remarks>Registration trims and lowercases slugs made of letters, digits and inner hyphens.</remarks>
    /// <param name="registration">The tenant to register.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The tenant; <c>Validation</c> for a malformed slug or name, <c>Conflict</c> for a taken slug.</returns>
    Task<Result<TenantModel>> RegisterTenantAsync(TenantRegistration registration, CancellationToken cancellationToken = default);

    /// <summary>Reads a tenant.</summary>
    /// <param name="tenantId">The tenant's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The tenant; <c>NotFound</c> when no tenant has the identifier.</returns>
    Task<Result<TenantModel>> GetTenantAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>Lists every tenant, by slug.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The tenants.</returns>
    Task<Result<IReadOnlyList<TenantModel>>> ListTenantsAsync(CancellationToken cancellationToken = default);

    /// <summary>Issues an API key to a tenant; the secret is returned this once and only its hash is kept.</summary>
    /// <remarks>Choose scopes from <see cref="ScfdScopeConstants.TenantScopes"/>.</remarks>
    /// <param name="tenantId">The tenant the key acts for.</param>
    /// <param name="issue">The key's name, scopes and expiry.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The key with its secret; <c>NotFound</c> for an unknown tenant, <c>Validation</c> for a blank name, an
    /// unknown or operator scope, or an expiry in the past.</returns>
    Task<Result<IssuedApiKeyModel>> IssueApiKeyAsync(Guid tenantId, ApiKeyIssue issue, CancellationToken cancellationToken = default);

    /// <summary>Reads an API key's metadata.</summary>
    /// <param name="keyId">The key's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The key; <c>NotFound</c> when no key has the identifier.</returns>
    Task<Result<ApiKeyModel>> GetApiKeyAsync(Guid keyId, CancellationToken cancellationToken = default);

    /// <summary>Lists a tenant's API keys, oldest first, revoked ones included.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The keys; <c>NotFound</c> for an unknown tenant.</returns>
    Task<Result<IReadOnlyList<ApiKeyModel>>> ListApiKeysAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>Revokes a tenant's API key; revoking a revoked key returns it unchanged.</summary>
    /// <param name="tenantId">The tenant the key acts for.</param>
    /// <param name="keyId">The key's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The revoked key; <c>NotFound</c> when the tenant holds no key with the identifier.</returns>
    Task<Result<ApiKeyModel>> RevokeApiKeyAsync(Guid tenantId, Guid keyId, CancellationToken cancellationToken = default);

    /// <summary>Reads a source.</summary>
    /// <param name="postSourceId">The source's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source; <c>NotFound</c> when no source has the identifier.</returns>
    Task<Result<PostSourceModel>> GetPostSourceAsync(Guid postSourceId, CancellationToken cancellationToken = default);

    /// <summary>Lists a container's sources, by family and handle.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The sources; <c>NotFound</c> for an unknown container.</returns>
    Task<Result<IReadOnlyList<PostSourceModel>>> ListPostSourcesAsync(CancellationToken cancellationToken = default);

    /// <summary>Sets a source's display name, publisher, master pause and model access.</summary>
    /// <remarks>
    /// Send a blank display name to clear it. The master pause applies to active and operator-paused sources
    /// and preserves pipeline schedules. The access mode and its boolean alias must agree if supplied together.
    /// </remarks>
    /// <param name="postSourceId">The source to change.</param>
    /// <param name="update">The values to set; an omitted value keeps what is stored.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, <c>NotFound</c> for an unknown source or publisher, <c>Validation</c> for malformed values,
    /// or <c>Conflict</c> if the source's current state prevents a pause change.</returns>
    Task<Result<PostSourceModel>> UpdatePostSourceAsync(Guid postSourceId, PostSourceUpdate update, CancellationToken cancellationToken = default);

    /// <summary>Lists the post publishers, by name.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publishers.</returns>
    Task<Result<IReadOnlyList<PostPublisherModel>>> ListPostPublishersAsync(CancellationToken cancellationToken = default);

    /// <summary>Declares a pipeline for a source.</summary>
    /// <remarks>
    /// Omit the scope to collect the whole source. Request 1 to 1,000 items per provider page, subject to the source's
    /// supported page size. The adapter supplies defaults for omitted limits.
    /// Supply at most one schedule per work kind. Intervals must meet the minimum for that work kind
    /// (<see cref="PipelineConstants.MinIntervalFor"/>). Cron schedules accept a five- or six-field expression.
    /// A sweep combines Post Preview Capture, refresh and check schedules.
    /// </remarks>
    /// <param name="declaration">The pipeline to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>
    /// The pipeline or <c>NotFound</c> for an unknown source. A denied source or invalid configuration yields
    /// <c>Validation</c>. An existing pipeline with the same source and scope yields <c>Conflict</c>.
    /// </returns>
    Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default);

    /// <summary>Replaces the saved scope and schedules without changing queued runs or the source, and sets the limits
    /// the update states. Missing cadence kinds are disabled; schedule identifiers and run history are retained.</summary>
    /// <remarks>Omit a limit to retain its stored value. Schedule validation follows declaration.</remarks>
    /// <param name="pipelineId">The pipeline to edit.</param>
    /// <param name="update">The complete name, scope and cadence configuration, and any limits to set.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The pipeline; validation and identity conflicts follow declaration, <c>Validation</c> for a maximum of
    /// pages outside 1–<see cref="PipelineConstants.MaxPagesOnUpdate"/>, or NotFound for an unknown pipeline.</returns>
    Task<Result<PipelineModel>> UpdatePipelineAsync(Guid pipelineId, PipelineUpdate update, CancellationToken cancellationToken = default);

    /// <summary>Reads a pipeline with its schedule rows.</summary>
    /// <param name="pipelineId">The pipeline's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The pipeline; <c>NotFound</c> when no pipeline has the identifier.</returns>
    Task<Result<PipelineModel>> GetPipelineAsync(Guid pipelineId, CancellationToken cancellationToken = default);

    /// <summary>Lists a container's pipelines, oldest first.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The pipelines; <c>NotFound</c> for an unknown container.</returns>
    Task<Result<IReadOnlyList<PipelineModel>>> ListPipelinesAsync(CancellationToken cancellationToken = default);
}
