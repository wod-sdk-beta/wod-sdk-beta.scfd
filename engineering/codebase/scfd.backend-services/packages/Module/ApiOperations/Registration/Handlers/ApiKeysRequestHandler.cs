using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Handlers;

internal sealed class ApiKeysRequestHandler(IRegistrationBroker broker)
    : IQueryHandler<GetApiKeyQuery, AppResult<ApiKeyModel>>
{
    public async ValueTask<AppResult<ApiKeyModel>> HandleAsync(GetApiKeyQuery message, CancellationToken ct)
    {
        var keyId = message.KeyId;

        return (await broker.GetApiKeyAsync(keyId, ct)).ToAppResult();
    }
}
