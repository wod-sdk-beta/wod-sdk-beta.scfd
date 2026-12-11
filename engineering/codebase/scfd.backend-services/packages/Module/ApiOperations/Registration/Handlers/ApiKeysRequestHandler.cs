using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class ApiKeysRequestHandler(IRegistrationBroker broker)
    : IQueryHandler<GetApiKeyQuery, AppResult<ApiKeyModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<ApiKeyModel>> HandleAsync(GetApiKeyQuery message, CancellationToken ct)
    {
        var keyId = message.KeyId;

        return (await broker.GetApiKeyAsync(keyId, ct)).ToAppResult();
    }
}
