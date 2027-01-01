using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Registration;

/// <summary>Integrates the running SCFD service's registration API.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/packages/Client/README.md</c>.</remarks>
internal sealed class ApiRegistrationBroker(HttpClient http) : IRegistrationBroker
{
    /// <inheritdoc />
    public Task<Result<TenantModel>> RegisterTenantAsync(TenantRegistration registration, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<TenantModel>(http, HttpMethod.Post, RegistrationRouteConstants.Tenants, registration, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<TenantModel>> GetTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<TenantModel>(http, HttpMethod.Get, $"{RegistrationRouteConstants.Tenants}/{tenantId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<TenantModel>>> GetAllTenantsAsync(CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<TenantModel>>(http, HttpMethod.Get, RegistrationRouteConstants.Tenants, null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IssuedApiKeyModel>> IssueApiKeyAsync(
        Guid tenantId,
        ApiKeyIssue issue,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IssuedApiKeyModel>(http, HttpMethod.Post, TenantKeys(tenantId), issue, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ApiKeyModel>> GetApiKeyAsync(Guid keyId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<ApiKeyModel>(http, HttpMethod.Get, $"{RegistrationRouteConstants.ApiKeys}/{keyId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ApiKeyModel>>> GetAllApiKeysAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<ApiKeyModel>>(http, HttpMethod.Get, TenantKeys(tenantId), null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ApiKeyModel>> RevokeApiKeyAsync(
        Guid tenantId,
        Guid keyId,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<ApiKeyModel>(http, HttpMethod.Delete, $"{TenantKeys(tenantId)}/{keyId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceModel>> GetContentSourceAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<ContentSourceModel>(http, HttpMethod.Get, $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentSourceModel>>> GetAllContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<ContentSourceModel>>(http, HttpMethod.Get, RegistrationRouteConstants.ContentSources, null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentPublisherDto>>> GetAllContentPublishersAsync(CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<ContentPublisherDto>>(http, HttpMethod.Get, ContentSourceRouteConstants.ContentPublishers, null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PipelineModel>(http, HttpMethod.Post, RegistrationRouteConstants.Pipelines, declaration, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> UpdatePipelineAsync(
        Guid pipelineId,
        PipelineUpdate update,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PipelineModel>(http, HttpMethod.Put, $"{RegistrationRouteConstants.Pipelines}/{pipelineId}", update, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> GetPipelineAsync(Guid pipelineId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PipelineModel>(http, HttpMethod.Get, $"{RegistrationRouteConstants.Pipelines}/{pipelineId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PipelineModel>>> GetAllPipelinesAsync(CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<PipelineModel>>(http, HttpMethod.Get, RegistrationRouteConstants.Pipelines, null, cancellationToken);
    }

    private static string TenantKeys(Guid tenantId)
    {
        return $"{RegistrationRouteConstants.Tenants}/{tenantId}/{RegistrationRouteConstants.TenantApiKeys}";
    }
}
