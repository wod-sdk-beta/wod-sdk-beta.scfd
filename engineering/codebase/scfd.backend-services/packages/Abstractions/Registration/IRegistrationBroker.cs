using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Integrates SCFD's registry of tenants, API keys, sources and pipelines, in process or over HTTP.</summary>
/// <remarks>Every form implements this contract, checked by <c>RegistrationBrokerConformance</c>.</remarks>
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
    /// <returns>The key with its secret, or <c>NotFound</c> or <c>Validation</c>.</returns>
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
    /// <remarks>The access mode and its boolean alias must agree when both are supplied.</remarks>
    /// <param name="postSourceId">The source to change.</param>
    /// <param name="update">The values to set; an omitted value keeps what is stored.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, or <c>NotFound</c>, <c>Validation</c> or <c>Conflict</c>.</returns>
    Task<Result<PostSourceModel>> UpdatePostSourceAsync(Guid postSourceId, PostSourceUpdate update, CancellationToken cancellationToken = default);

    /// <summary>Lists the post publishers, by name.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publishers.</returns>
    Task<Result<IReadOnlyList<PostPublisherModel>>> ListPostPublishersAsync(CancellationToken cancellationToken = default);

    /// <summary>Declares a pipeline for a source.</summary>
    /// <remarks>Omit the scope to collect the whole source; supply at most one schedule per work kind.</remarks>
    /// <param name="declaration">The pipeline to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The pipeline, or <c>NotFound</c>, <c>Validation</c> or <c>Conflict</c>.</returns>
    Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default);

    /// <summary>Replaces a pipeline's scope and schedules; kinds left out are disabled.</summary>
    /// <remarks>Omit a limit to retain its stored value. Schedule validation follows declaration.</remarks>
    /// <param name="pipelineId">The pipeline to edit.</param>
    /// <param name="update">The complete name, scope and cadence configuration, and any limits to set.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The pipeline; failures follow declaration, and <c>NotFound</c> for an unknown pipeline.</returns>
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
