using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class TenantsRequestHandler(IRegistrationBroker broker)
    : IQueryHandler<TenantGetAllQuery, AppResult<IReadOnlyList<TenantModel>>>,
        IQueryHandler<GetTenantQuery, AppResult<TenantModel>>,
        IQueryHandler<TenantApiKeyGetAllQuery, AppResult<IReadOnlyList<ApiKeyModel>>>,
        ICommandHandler<RevokeTenantApiKeyCommand, AppResult<ApiKeyModel>>,
        ICommandHandler<RegisterTenantCommand, AppResult<TenantModel>>,
        ICommandHandler<IssueTenantApiKeyCommand, AppResult<IssuedApiKeyModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<TenantModel>>> HandleAsync(TenantGetAllQuery message, CancellationToken ct)
    {
        var resolvedCaller = message.Caller;

        if (resolvedCaller is not { } caller)
            return AppResult<IReadOnlyList<TenantModel>>.Fail(AppErrorFactory.Unauthorized());
        if (caller.IsOperator)
            return (await broker.GetAllTenantsAsync(ct)).ToAppResult();

        return (await broker.GetTenantAsync(caller.TenantId!.Value, ct)).Match<AppResult<IReadOnlyList<TenantModel>>>(
            tenant => AppResult<IReadOnlyList<TenantModel>>.Ok([tenant]), appFailure => AppResult<IReadOnlyList<TenantModel>>.Fail(appFailure));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<TenantModel>> HandleAsync(GetTenantQuery message, CancellationToken ct)
    {
        var (tenantId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<TenantModel>.Fail(AppErrorFactory.Unauthorized());
        if (!caller.IsOperator && caller.TenantId != tenantId)
            return AppResult<TenantModel>.Fail(RegistrationErrors.TenantNotFound(tenantId));

        return (await broker.GetTenantAsync(tenantId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<ApiKeyModel>>> HandleAsync(TenantApiKeyGetAllQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;

        return (await broker.GetAllApiKeysAsync(tenantId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ApiKeyModel>> HandleAsync(RevokeTenantApiKeyCommand message, CancellationToken ct)
    {
        var (tenantId, keyId) = message;

        return (await broker.RevokeApiKeyAsync(tenantId, keyId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<TenantModel>> HandleAsync(RegisterTenantCommand message, CancellationToken ct)
    {
        var registration = message.Registration;

        return (await broker.RegisterTenantAsync(registration, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IssuedApiKeyModel>> HandleAsync(IssueTenantApiKeyCommand message, CancellationToken ct)
    {
        var (tenantId, issue) = message;

        return (await broker.IssueApiKeyAsync(tenantId, issue, ct)).ToAppResult();
    }
}
