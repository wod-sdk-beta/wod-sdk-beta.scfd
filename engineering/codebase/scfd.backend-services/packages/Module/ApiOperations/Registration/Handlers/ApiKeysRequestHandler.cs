using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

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
